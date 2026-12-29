// The lights' own key handling against the real speakers window. The lights' window is made but never shown, so nothing opens on a screen.
// Start speakers\RaveSpeakers.exe first, with one speaker ticked and turned down: P plays, N and E make test sounds.
// Build: csc /unsafe /platform:x64 /main:RaveScreen.KeysLive /resource:logo-lights.ico /out:<folder>\KeysLive.exe *.cs tests\KeysLive.cs speakers\Brand.cs      Run: KeysLive.exe     Returns the number of failures.
using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace RaveScreen {
  static class KeysLive {
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr w, out int process);
    static MainForm form; static readonly SpeakerKeys state = new SpeakerKeys(); static int failed;

    // As Windows hands a key to the window; held = the repeats that follow while it stays down.
    static bool Key(Keys k, bool held) {
      Message m = new Message(); m.LParam = (IntPtr)(held ? 0x40000001 : 1);
      return (bool)typeof(MainForm).GetMethod("ProcessCmdKey", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(form, new object[] { m, k });
    }
    static object Get(string field) { return typeof(MainForm).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(form); }

    static bool Until(int ms, Func<bool> done) {
      Stopwatch w = Stopwatch.StartNew();
      while (w.ElapsedMilliseconds < ms) {
        state.Look(Environment.TickCount);
        if (done()) return true;
        Thread.Sleep(20);
      }
      return false;
    }
    static void Check(string what, bool ok) { if (!ok) failed++; Console.WriteLine((ok ? "ok    " : "FAIL  ") + what); }

    [STAThread] static int Main() {
      form = new MainForm(new Settings(), 0, null);
      Check("the speakers window is there", Until(3000, delegate { return state.Open; }));
      if (!state.Open) return failed;
      bool playing = state.Playing, limited = state.Limited; int volume = state.Volume;
      Console.WriteLine("      " + state.Ticked + " ticked, volume " + volume + "%, limiter " + limited);

      Key(Keys.P, false); Check("P plays", Until(4000, delegate { return state.Playing != playing; }));
      Key(Keys.P, true); Check("P held down does not stop it again", !Until(700, delegate { return state.Playing == playing; }));
      Key(Keys.OemMinus, false); Check("- turns down", Until(1500, delegate { return state.Volume < volume; })); int low = state.Volume;
      for (int i = 0; i < 4; i++) { Key(Keys.OemMinus, true); Thread.Sleep(120); }
      Check("- held down goes on", Until(1500, delegate { return state.Volume < low - 3; })); low = state.Volume;
      for (int i = 0; i < 5; i++) { Key(Keys.Oemplus | Keys.Shift, i > 0); Thread.Sleep(120); }
      Check("+ brings it back: " + low + "% to " + volume + "%", Until(1500, delegate { return Math.Abs(state.Volume - volume) <= 1; }));
      Key(Keys.O, false); Check("O switches the limiter", Until(1500, delegate { return state.Limited != limited; }));
      Key(Keys.O, false); Check("O switches it back", Until(1500, delegate { return state.Limited == limited; }));

      Overlay overlay = (Overlay)Get("overlay"); overlay.Menu = new string[] { "0   Foggy hall" };
      Key(Keys.P, false); Check("with the list of looks open P picks a look and the music goes on", !Until(700, delegate { return state.Playing == playing; }));
      SourcePicker picker = (SourcePicker)Get("picker"); picker.Toggle();
      Key(Keys.P, false); Check("with the source panel open P does nothing", !Until(700, delegate { return state.Playing == playing; })); picker.Close();

      Key(Keys.W, false);
      Check("W brings the speakers window to the front", Until(2000, delegate { int id; GetWindowThreadProcessId(GetForegroundWindow(), out id); try { return Process.GetProcessById(id).ProcessName == "RaveSpeakers"; } catch (ArgumentException) { return false; } }));
      Key(Keys.P, false); Check("P stops", Until(4000, delegate { return state.Playing == playing; }));
      Console.WriteLine(failed + " failed"); state.Dispose(); return failed;
    }
  }
}
