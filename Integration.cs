using System;
using System.Windows.Forms;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
class Check {
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr handle);
 [DllImport("user32.dll")] static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
 static void Wait(int count) { var s=Stopwatch.StartNew(); while(s.ElapsedMilliseconds<count){ Application.DoEvents(); Thread.Yield(); } }
 static Form f;
 static int failures;
 static void Run(TextBoxBase box,string lang,string keys,string expected,int delay){
   f.Controls.Clear(); f.Controls.Add(box); box.Dock=DockStyle.Fill;
   foreach(InputLanguage l in InputLanguage.InstalledInputLanguages)if(l.Culture.Name==lang)InputLanguage.CurrentInputLanguage=l;
   box.Focus(); Wait(600);
   foreach(char c in keys){
     if(GetForegroundWindow()!=f.Handle || !box.Focused) throw new Exception("Test focus lost");
     byte key=(byte)c;
     keybd_event(key,0,0,UIntPtr.Zero); keybd_event(key,0,2,UIntPtr.Zero);
     Wait(delay);
   }
   Wait(180);
   Console.WriteLine(box.GetType().Name+" "+lang+" "+delay+" "+box.Text+" "+(box.Text==expected));
   if(box.Text!=expected) failures++;
   box.Dispose();
 }
 [STAThread] static int Main(){
 if(Process.GetProcessesByName("BigLetter").Length>0) return 10;
 var p=Process.Start("bin\\BigLetter.exe");
 try{
 f=new Form{Text="BigLetter UI test"}; f.Show(); f.Activate(); SetForegroundWindow(f.Handle); Wait(600);
 Run(new TextBox(),"en-US","HI\u00be OK","Hi. Ok",100);
 Run(new RichTextBox(),"en-US","HI\u00be OK","Hi. Ok",85);
 Run(new TextBox(),"ru-RU","GHBDTN\u00bf VBH","Привет. Мир",80);
 Run(new TextBox{UseSystemPasswordChar=true},"en-US","ABC","abc",60);
 Run(new TextBox(),"en-US","HI\u00be OK","Hi. Ok",25);
 Run(new TextBox{Multiline=true},"en-US","HI\rOK","Hi\r\nOk",80);
 Run(new TextBox{Text="one ",SelectionStart=4},"en-US","TWO","one two",80);
 return failures;
 }finally{if(!p.HasExited)p.Kill();}
 }
}


