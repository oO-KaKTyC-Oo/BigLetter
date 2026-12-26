using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using System.Windows.Automation.Text;
using System.Windows.Forms;
using System.Threading;

sealed class Tray : ApplicationContext
{
    readonly Typing typing = new Typing();
    readonly NotifyIcon icon = new NotifyIcon();
    readonly ContextMenuStrip menu = new ContextMenuStrip();
    Editor editor;

    public Tray()
    {
        var enabled = new ToolStripMenuItem("Автозаглавные буквы") { Checked = true, CheckOnClick = true };
        enabled.CheckedChanged += delegate {
            typing.Enabled = enabled.Checked;
            icon.Text = enabled.Checked ? "BigLetter • Включено" : "BigLetter • Пауза";
        };
        menu.Items.Add(enabled);
        menu.Items.Add("Открыть редактор", null, Open);
        menu.Items.Add("Выход", null, delegate { ExitThread(); });
        using (var bmp = new Bitmap(32,32))
        using (var g = Graphics.FromImage(bmp))
        using (var font = new Font("Segoe UI", 19, FontStyle.Bold))
        {
            g.Clear(Color.RoyalBlue);
            g.DrawString("B",font,Brushes.White,3,-2);
            IntPtr h = bmp.GetHicon();
            icon.Icon = (Icon)Icon.FromHandle(h).Clone();
            DestroyIcon(h);
        }
        icon.ContextMenuStrip = menu;
        icon.Text = "BigLetter • Включено";
        icon.DoubleClick += Open;
        icon.Visible = true;
    }
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    void Open(object sender, EventArgs e)
    {
        if (editor == null || editor.IsDisposed) editor = new Editor(true);
        editor.Show();
        editor.WindowState = FormWindowState.Normal;
        editor.Activate();
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) {
            typing.Dispose();
            if (editor != null) editor.Dispose();
            icon.Visible = false;
            icon.Icon.Dispose();
            icon.Dispose();
            menu.Dispose();
        }
        base.Dispose(disposing);
    }
}

sealed class Typing : IDisposable
{
    delegate IntPtr Callback(int code, IntPtr msg, IntPtr data);
    [DllImport("user32.dll", SetLastError=true)] static extern IntPtr SetWindowsHookEx(int type, Callback cb, IntPtr module, int thread);
    [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string name);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h,int code,IntPtr msg,IntPtr data);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("user32.dll")] static extern IntPtr GetKeyboardLayout(uint thread);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern short GetKeyState(int key);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int ToUnicodeEx(int key,int scan,byte[] state,[Out] char[] chars,int count,int flags,IntPtr layout);
    [DllImport("user32.dll")] static extern uint SendInput(uint count, Input[] input, int size);

    // Native INPUT includes a union whose largest member is MOUSEINPUT.
    [StructLayout(LayoutKind.Sequential)]
    struct Input { public int type; public Payload payload; }
    [StructLayout(LayoutKind.Sequential)]
    struct Payload { public ushort key, scan; public int flags, time; public IntPtr extra; public int padding; }
    [StructLayout(LayoutKind.Sequential)]
    struct KeyData { public int key, scan, flags, time; public IntPtr extra; }

    [StructLayout(LayoutKind.Sequential)]
    struct GuiInfo
    {
        public int size, flags;
        public IntPtr active, focus, capture, menu, move, caret;
        public Rectangle rect;
    }
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread, ref GuiInfo info);
    static IntPtr Focus()
    {
        GuiInfo info = new GuiInfo { size = Marshal.SizeOf(typeof(GuiInfo)) };
        return GetGUIThreadInfo(0, ref info) ? info.focus : IntPtr.Zero;
    }

    readonly Callback callback;
    readonly IntPtr hook;
    readonly uint own = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
    readonly AutoResetEvent refresh = new AutoResetEvent(false);
    volatile bool stopped;
    public volatile bool Enabled = true;
    volatile int generation;
    volatile Context context;
    sealed class Context { public IntPtr Window, Field; public int Stamp; public bool Start; public int Version; }

    public Typing()
    {
        callback = OnKey;
        hook = SetWindowsHookEx(13, callback, GetModuleHandle(null), 0);
        if (hook == IntPtr.Zero) throw new System.ComponentModel.Win32Exception();
        new Thread(Observe) { IsBackground = true }.Start();
    }

    // Keep accessibility calls off the keyboard message thread.
    void Observe()
    {
        while (!stopped)
        {
            int version = generation;
            Context next = null;
            try
            {
                IntPtr window = GetForegroundWindow(), field = Focus();
                uint pid;
                GetWindowThreadProcessId(window, out pid);
                if (Enabled && field != IntPtr.Zero && window != IntPtr.Zero && pid != own)
                {
                    var el = AutomationElement.FocusedElement;
                    if (el != null && !el.Current.IsPassword && el.Current.ProcessId == pid)
                    {
                        object pattern;
                        if (el.TryGetCurrentPattern(TextPattern.Pattern, out pattern))
                        {
                            var ranges = ((TextPattern)pattern).GetSelection();
                            if (ranges.Length == 1)
                            {
                                var r = ranges[0];
                                r.MoveEndpointByRange(TextPatternRangeEndpoint.End,r,TextPatternRangeEndpoint.Start);
                                int moved = r.MoveEndpointByUnit(TextPatternRangeEndpoint.Start,TextUnit.Character,-24);
                                string before = r.GetText(32);
                                bool start = (moved == 0 || before.Length > 0) &&
                                    Capitalizer.Fix(before + "a").EndsWith("A",StringComparison.Ordinal);
                                next = new Context { Window=window, Field=field, Stamp=Environment.TickCount, Start=start, Version=version };
                            }
                        }
                    }
                }
            }
            catch (Exception) { /* Focus can disappear during a cross-process query. */ }
            if (generation == version) context = next;
            if (refresh.WaitOne(Enabled ? 130 : 300)) Thread.Sleep(6);
        }
    }

    IntPtr OnKey(int code, IntPtr msg, IntPtr data)
    {
        if (code == 0 && Enabled && msg.ToInt32() == 0x100)
        {
            var k = (KeyData)Marshal.PtrToStructure(data,typeof(KeyData));
            if (k.key != 231 && k.key != 160 && k.key != 161)
            {
                var ctx = context;
                int previous = generation++;
                refresh.Set();
                if (ctx != null && ctx.Version == previous && ctx.Start &&
                    unchecked((uint)(Environment.TickCount - ctx.Stamp)) < 400 &&
                    ctx.Window == GetForegroundWindow() && ctx.Field == Focus() && GetAsyncKeyState(17)>=0 &&
                    GetAsyncKeyState(18)>=0 && GetAsyncKeyState(91)>=0 && GetAsyncKeyState(92)>=0)
                {
                    uint pid;
                    var layout = GetKeyboardLayout(GetWindowThreadProcessId(ctx.Window,out pid));
                    byte[] state = new byte[256];
                    if (GetAsyncKeyState(16)<0) state[16]=128;
                    state[20]=(byte)(GetKeyState(20)&1);
                    char[] letters = new char[4];
                    if (ToUnicodeEx(k.key,k.scan,state,letters,4,4,layout)==1 && Char.IsLower(letters[0]))
                    {
                        char upper = Char.ToUpperInvariant(letters[0]);
                        if (upper != letters[0] && TypeUpper(upper)) return new IntPtr(1);
                    }
                }
            }
        }
        return CallNextHookEx(hook,code,msg,data);
    }

    static bool TypeUpper(char c)
    {
        var down = new Input { type=1, payload=new Payload { scan=c, flags=4 } };
        var up = down;
        up.payload.flags = 6;
        return SendInput(2,new[]{down,up},Marshal.SizeOf(typeof(Input))) > 0;
    }
    public void Dispose()
    {
        stopped = true;
        UnhookWindowsHookEx(hook);
        refresh.Set();
    }
}



