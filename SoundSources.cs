using System;
using System.Collections.Generic;
namespace RaveScreen {
  // What the sound panel needs. Every call is safe at any time and none waits for a sound driver to open or close.
  public static class SoundSources {
    /// Active outputs first, then inputs. Never throws. Ask when the panel opens or once a second, not every frame.
    public static List<SoundSource> List() { return AudioCapture.ListSources(); }
    static volatile string mic = "";   // the microphone picked when listening last started
    /// "" = Automatic, else the endpoint id. The microphone's while that is on.
    public static string Chosen { get { Settings s = Settings.Current; return s == null ? "" : s.Mic ? mic : s.UseOther ? Receiver.Entry : s.Device ?? ""; } }
    /// "" = Automatic. Switches live and saves the choice. A microphone turns Mic on; anything else turns it off. Also the other computer's two rows.
    public static void Choose(string id) {
      Settings s = Settings.Current;
      if (s == null) { AudioCapture a = AudioCapture.Current; if (a != null) a.Start(id); return; }
      if (id == Receiver.ForgetEntry) { if (Receiver.Current != null) Receiver.Current.Forget(); return; }
      s.Mic = false; s.UseOther = id == Receiver.Entry;
      if (!s.UseOther) {
        foreach (SoundSource x in List()) if (x.IsMic && x.Id == id) s.Mic = true;
        if (s.Mic) s.MicDevice = id; else s.Device = id ?? "";   // so the output he had is still there afterwards
      }
      Listen(); s.Save();
    }
    /// Microphone on or off. Returns a plain line for the screen.
    public static string ToggleMic() {
      Settings s = Settings.Current; if (s == null) return "";
      if (!s.Mic && BestMic(List(), s.MicDevice) == null) return "No microphone found";
      s.Mic = !s.Mic; string line = Listen(); s.Save();
      return line == "" ? "Microphone off" : line;
    }
    /// Starts listening to what the settings say. Returns the microphone's line for the screen, "" when none is asked for.
    public static string Listen() {
      Settings s = Settings.Current; if (s == null) return "";
      string line = "";
      if (s.Mic) {
        SoundSource m = BestMic(List(), s.MicDevice);
        if (m == null) { s.Mic = false; s.Save(); line = "No microphone found"; }   // saved: the speakers window reads Mic= in the file
        else { mic = m.Id; line = "Microphone on: " + m.Name; }
      }
      AudioCapture a = AudioCapture.Current; if (a != null) a.Start(s.Mic ? mic : s.Device);     // also this computer's own sound beside the other's
      Receiver r = Receiver.Current; if (r != null) { if (s.UseOther && !s.Mic) r.Start(); else r.Stop(); }
      return line;
    }
    // The saved one if it is there. Else a real one, the Windows default first; a software one only when there is no other
    // (it takes music for noise); never a Bluetooth one by itself, because opening it drops the speaker to call quality.
    static SoundSource BestMic(List<SoundSource> list, string saved) {
      SoundSource best = null; int top = 0;
      foreach (SoundSource x in list) {
        if (!x.IsMic) continue;
        if (x.Id == saved) return x;
        int rank = x.IsBluetooth ? 0 : (x.IsVirtual ? 1 : 3) + (x.IsDefault ? 1 : 0);
        if (rank > top) { top = rank; best = x; }
      }
      return best;
    }
    /// Plain name of what is really being captured, "" if nothing.
    public static string NowHearing { get { AudioCapture a = AudioCapture.Current; if (Receiver.Current != null && Receiver.Current.Using) return "the other computer"; return a == null || !a.Running ? "" : a.CurrentName; } }
    /// One short plain line when the chosen source can't be heard, "" when fine.
    public static string Problem { get { Receiver r = Receiver.Current; if (r != null && r.Started && !r.Using) return r.Status; AudioCapture a = AudioCapture.Current; return a == null ? "" : a.LastError ?? ""; } }
  }
}
