using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Reflection;

[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyProduct("BigLetter")]

public class Editor : Form
{
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();

    internal readonly TextBox Input = new TextBox();
    readonly Label status = new Label();
    readonly Timer timer = new Timer { Interval = 40 };
    bool updating, registered, copying;
    IntPtr target;
    uint sequence;
    int ticks;

    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        using (var instance = new System.Threading.Mutex(false, @"Local\BigLetter.1.1"))
        {
            try { if (!instance.WaitOne(0)) return; }
            catch (System.Threading.AbandonedMutexException) { }
            using (var tray = new Tray()) Application.Run(tray);
        }
    }

    public Editor(bool hotkey)
    {
        Text = "BigLetter";
        Font = new Font("Segoe UI", 10);
        BackColor = Color.FromArgb(244, 247, 251);
        ForeColor = Color.FromArgb(30, 45, 70);
        ClientSize = new Size(690, 440);
        MinimumSize = new Size(585, 345);
        StartPosition = FormStartPosition.CenterScreen;
        var title = new Label { Text = "BigLetter", AutoSize = true, Left = 20, Top = 14,
                                Font = new Font(Font.FontFamily, 18, FontStyle.Bold) };
        var hint = new Label { Text = "Введите или вставьте текст. Первые буквы предложений станут заглавными.",
                                AutoSize = true, Left = 22, Top = 58 };
        Input.SetBounds(24, 94, 642, 258);
        Input.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        Input.Multiline = true;
        Input.MaxLength = 0;
        Input.ScrollBars = ScrollBars.Vertical;
        Input.Font = new Font(Font.FontFamily, 13);
        Input.TextChanged += CorrectInput;
        var copy = new Button { Text = "Копировать", BackColor = Color.FromArgb(31, 92, 197),
            ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Anchor = AnchorStyles.Bottom | AnchorStyles.Right };
        copy.SetBounds(526, 374, 140, 42);
        copy.Click += delegate {
            if (Input.TextLength == 0) return;
            try { Clipboard.SetText(Input.Text); status.Text = "Текст скопирован"; }
            catch (ExternalException) { status.Text = "Буфер обмена занят. Повторите попытку."; }
        };
        status.SetBounds(21, 365, 485, 58);
        status.TextAlign = ContentAlignment.MiddleLeft;
        status.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        Controls.AddRange(new Control[] { title, hint, Input, copy, status });
        ActiveControl = Input;
        if (hotkey) registered = RegisterHotKey(Handle, 1, 0x4003, (uint)Keys.B);
        status.Text = registered ? "Ctrl + Alt + B   Исправить выделение в другом окне\r\nИсправленный текст останется в буфере обмена."
                                 : "Сочетание Ctrl + Alt + B недоступно";
        timer.Tick += ProcessSelection;
        FormClosed += delegate {
            timer.Dispose();
            if (registered) UnregisterHotKey(Handle, 1);
        };
    }

    void CorrectInput(object sender, EventArgs e)
    {
        if (updating) return;
        string original = Input.Text;
        string result = Capitalizer.Fix(original);
        if (original == result) return;
        int pos = Input.SelectionStart, length = Input.SelectionLength;
        updating = true;
        try
        {
            Input.Text = result;
            Input.Select(pos, length);
            Input.ScrollToCaret();
        }
        finally { updating = false; }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x312 && registered && !timer.Enabled)
        {
            target = GetForegroundWindow();
            if (target != Handle)
            {
                copying = false;
                ticks = 0;
                timer.Start();
            }
        }
        base.WndProc(ref m);
    }

    [DllImport("user32.dll")]
    static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);

    static void SendShortcut(Keys key)
    {
        keybd_event(17, 0, 0, UIntPtr.Zero);
        keybd_event((byte)key, 0, 0, UIntPtr.Zero);
        keybd_event((byte)key, 0, 2, UIntPtr.Zero);
        keybd_event(17, 0, 2, UIntPtr.Zero);
    }

    void ProcessSelection(object sender, EventArgs e)
    {
        if (++ticks > 45 || target != GetForegroundWindow()) { timer.Stop(); return; }
        if (GetAsyncKeyState(17) < 0 || GetAsyncKeyState(18) < 0 ||
            GetAsyncKeyState(16) < 0 || GetAsyncKeyState(66) < 0) return;
        try
        {
            if (!copying)
            {
                sequence = GetClipboardSequenceNumber();
                copying = true;
                SendShortcut(Keys.C);
                return;
            }
            if (sequence == GetClipboardSequenceNumber()) return;
            timer.Stop();
            if (!Clipboard.ContainsText()) return;
            string original = Clipboard.GetText();
            string result = Capitalizer.Fix(original);
            if (original == result || target != GetForegroundWindow()) return;
            Clipboard.SetText(result);
            if (target == GetForegroundWindow()) SendShortcut(Keys.V);
        }
        catch (ExternalException) { timer.Stop(); status.Text = "Буфер обмена занят"; }
        catch (InvalidOperationException) { timer.Stop(); status.Text = "Не удалось заменить выделение"; }
    }
}


