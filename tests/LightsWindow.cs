// The show's window as Windows sees it: taskbar, Alt+Tab, Win+Shift+arrows, close. The real window on a desktop of its own
// that is never switched to: nothing appears on the screen and no sound. OpenGL gives no picture there, so the drawing
// is left off (the log says so) and the window's own timer tick is called from here.
// Build (PowerShell, from the repository root), with a folder of your own for $o:
//   & $env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /optimize /unsafe /platform:x64 /main:RaveScreen.LightsWindowTest `
//     /win32manifest:app.manifest /win32icon:logo.ico /resource:logo-lights.ico /out:$o\LightsWindow.exe /r:System.Security.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll `
//     $(Get-ChildItem shaders\*.frag, speakers\fonts\*.ttf | % { "/resource:$($_.FullName),$($_.Name)" }) `
//     tests\LightsWindow.cs *.cs speakers\RaveLink.cs speakers\Brand.cs
// Run: LightsWindow.exe     Returns the number of failures.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace RaveScreen {
  static class LightsWindowTest {
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateDesktop(string name, IntPtr device, IntPtr mode, int flags, uint access, IntPtr security);
    [DllImport("user32.dll")] static extern bool SetThreadDesktop(IntPtr desktop);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int index);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, int which);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int GetCurrentProcessExplicitAppUserModelID(out string id);

    static int failed;

    static void Check(string what, bool ok) { Console.WriteLine((ok ? "ok    " : "FAIL  ") + what); if (!ok) failed++; }
    static MainForm form;
    static object Field(string name) { return typeof(MainForm).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(form); }
    static void Call(string name, params object[] args) { typeof(MainForm).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(form, args); }

    static void Pump(int ms) {
      Stopwatch w = Stopwatch.StartNew();
      for (long tick = 250; w.ElapsedMilliseconds < ms; Thread.Sleep(15)) {
        Application.DoEvents();
        if (w.ElapsedMilliseconds >= tick && !form.IsDisposed) { tick += 250; Call("Tick", null, EventArgs.Empty); }
      }
    }

    static int Main() {
      IntPtr desktop = CreateDesktop("PregameLightsTest", IntPtr.Zero, IntPtr.Zero, 0, 0x10000000, IntPtr.Zero);
      Thread t = new Thread(delegate() {
        // before any window: without this nothing is made, or it would open on the screen
        if (desktop == IntPtr.Zero || !SetThreadDesktop(desktop)) { Check("a hidden desktop", false); return; }
        try { Run(); } catch (Exception ex) { Check(ex.ToString(), false); }
      });
      t.IsBackground = true; t.Start();   // not STA: that thread has a COM window from birth, and could not change desktop
      if (!t.Join(60000)) Check("done within a minute (a menu or a message box is waiting?)", false);
      Console.WriteLine(failed == 0 ? "all passed" : failed + " FAILED"); return failed;
    }

    static void Run() {
      Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal;
      Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
      Application.ThreadException += delegate(object o, ThreadExceptionEventArgs e) { Check("no error in the window: " + e.Exception.Message, false); };
      Settings set = Settings.Current = new Settings();
      form = new MainForm(set, 600, null);
      bool closed = false; form.FormClosed += delegate { closed = true; };
      // no drawing: not "running", so that the failed start of OpenGL does not close the window
      typeof(MainForm).GetField("running", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(form, false);
      form.Show(); Pump(1500);
      IntPtr h = form.Handle; Screen first = Screen.FromControl(form); Rectangle full = form.Bounds;

      // ---- taskbar and Alt+Tab
      int style = GetWindowLong(h, -16), ex = GetWindowLong(h, -20); string id;
      Check("visible, no owner", IsWindowVisible(h) && GetWindow(h, 4) == IntPtr.Zero);   // what the Lights switch finds it by (MainWindowHandle)
      Check("not a tool window, not no-activate (ex style " + ex.ToString("X") + ")", (ex & 0x08000080) == 0);
      Check("not always on top", (ex & 8) == 0);
      Check("can be minimised from the taskbar (style " + style.ToString("X") + ")", (style & 0x000A0000) == 0x000A0000);
      Check("title: " + form.Text, form.Text == "Pregame Lights");
      Check("has its icon", SendMessage(h, 0x7F, (IntPtr)1, IntPtr.Zero) != IntPtr.Zero);
      GetCurrentProcessExplicitAppUserModelID(out id);
      Check("its own taskbar button: " + id, id == "Pregame.Lights");
      Check("fills " + first.DeviceName + ": " + full, full.Location == first.Bounds.Location && full.Width == first.Bounds.Width && full.Height - first.Bounds.Height <= 1);
      SendMessage(h, 0x112, (IntPtr)0xF100, IntPtr.Zero);      // would sit in a menu if it got through
      Check("Alt alone opens no menu", true);

      // ---- Windows moves it, as with Win+Shift+arrows
      form.Bounds = new Rectangle(first.Bounds.X + 40, first.Bounds.Y + 40, 800, 450); Pump(800);
      Check("made small from outside, it fills the screen again: " + form.Bounds, form.Bounds == full);
      Screen other = Array.Find(Screen.AllScreens, delegate(Screen s) { return s.DeviceName != first.DeviceName; });
      if (other == null) Console.WriteLine("skip  one screen only: the move to another screen was not tried");
      else {
        form.Location = new Point(other.Bounds.X, other.Bounds.Y); Pump(800);
        Rectangle b = form.Bounds;
        Check("moved to " + other.DeviceName + ", it fills that one: " + b, b.Location == other.Bounds.Location && b.Width == other.Bounds.Width && b.Height - other.Bounds.Height >= 0 && b.Height - other.Bounds.Height <= 1);
        Check("and that screen is the chosen one now: " + set.Screen, set.Screen > 0 && Screen.FromControl(form).DeviceName == other.DeviceName);
        int chosen = set.Screen; SendMessage(h, 0x7E, IntPtr.Zero, IntPtr.Zero); Pump(2000);
        Check("a display change keeps it there", set.Screen == chosen && form.Bounds == b);
        full = b;
      }

      // ---- another program in front, on the same screen
      using (Form program = new Form()) {
        program.StartPosition = FormStartPosition.Manual; program.Bounds = new Rectangle(full.X + 100, full.Y + 100, 600, 400); program.Show(); program.Activate(); Pump(500);
        bool above = false; for (IntPtr w = GetWindow(h, 3); w != IntPtr.Zero; w = GetWindow(w, 3)) above |= w == program.Handle;
        Check("another window is in front of it", above);
        Check("and it stays up, full size", IsWindowVisible(h) && form.WindowState == FormWindowState.Normal && form.Bounds == full);
      }

      // ---- the taskbar button
      SendMessage(h, 0x112, (IntPtr)0xF020, IntPtr.Zero); Pump(600);
      Check("minimises", form.WindowState == FormWindowState.Minimized);
      SendMessage(h, 0x7E, IntPtr.Zero, IntPtr.Zero); Pump(2000);
      Check("a display change leaves it minimised", form.WindowState == FormWindowState.Minimized);
      SendMessage(h, 0x112, (IntPtr)0xF120, IntPtr.Zero); Pump(600);
      Check("comes back full size: " + form.Bounds, form.WindowState == FormWindowState.Normal && form.Bounds == full);

      // ---- in a window it is left where it is put
      Call("ToggleFull"); Pump(300);
      Rectangle small = new Rectangle(full.X + 60, full.Y + 60, 900, 500); form.Bounds = small; Pump(800);
      Check("in a window it stays as moved: " + form.Bounds, form.Bounds == small);
      Call("ToggleFull"); Pump(300);

      // ---- close from the taskbar, while minimised
      SendMessage(h, 0x112, (IntPtr)0xF020, IntPtr.Zero); Pump(300);
      PostMessage(h, 0x112, (IntPtr)0xF060, IntPtr.Zero);
      Stopwatch wait = Stopwatch.StartNew(); while (!closed && wait.ElapsedMilliseconds < 5000) Pump(50);
      Check("closes, the same way as with its X", closed && !((System.Windows.Forms.Timer)Field("timer")).Enabled);
    }
  }
}
