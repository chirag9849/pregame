using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
namespace RaveScreen {
public sealed class Settings {
  public int Screen = 0;              // 1-based display number, 0 = automatic (third, else last)
  public string Monitor = "";         // name of the chosen screen; wins over the number
  public int Quality = 2;             // 0 low, 1 medium, 2 high
  public float Intensity = 1.5f, StrobeMaxHz = 10f, ColorBoost = 1f, ShakeAmt = 1f;
  public int DelayLead = 130;          // linked to RaveSpeakers, the lights wait the room's delay less this
  public int DelayBluetooth = 130, DelayWired = 0;   // how long after the PC the speaker plays, in ms; the lights wait as long
  public bool Mic = false;            // listen to the room through a microphone instead of Device
  public string MicDevice = "";      // which one, empty = the best there is
  public int DelayMic = -160;         // as above for the microphone; below zero the lights run ahead: the sound is already in the room, a light shows 135 to 150 ms after we get its sound (measured, SX8 projector), and a microphone hands it over about 20 ms late
  public bool UseOther = false;       // listen to the paired computer ("Other computer" on D) instead of Device
  // The other computer's sound arrives 30 ms after it played it (measured on one PC: 10 ms to fill a packet, 20 ms held for late ones; network and
  // sound card not measured), and a light shows 135 to 150 ms after we get its sound: so the lights run ahead by both.
  public int DelayOther = -170;
  public string Theme = "";           // folder name of the look in shaders/themes, empty = the foggy hall
  public bool LookChange = false;     // looks change by themselves during the show
  public string Liked = "";           // looks he marked with L, comma between them, "hall" = the foggy hall
  public string Device = "";          // audio output or input id, empty = Windows default
  public static Settings Current;     // the one the show runs on (static, so it is not saved)

  // Back to the values above. The screen, the liked looks, the other computer and the waits for the sound stay as they are.
  public void Reset() {
    Settings d = new Settings(); d.Screen = Screen; d.Monitor = Monitor; d.Liked = Liked; d.DelayBluetooth = DelayBluetooth; d.DelayWired = DelayWired; d.DelayMic = DelayMic; d.DelayLead = DelayLead; d.DelayOther = DelayOther; d.UseOther = UseOther;
    foreach (FieldInfo f in typeof(Settings).GetFields(BindingFlags.Instance | BindingFlags.Public)) f.SetValue(this, f.GetValue(d));
  }
  public string Shake { get { return Math.Abs(ShakeAmt - 1) < 0.01f ? "default" : ShakeAmt.ToString("0.0"); } }
  static string PathName { get { return Path.Combine(Log.Dir, "ravescreen.ini"); } }
  public static Settings Load() {
    Settings s = new Settings(); Current = s;
    try {
      if (File.Exists(PathName)) foreach (string line in File.ReadAllLines(PathName)) {
        int e = line.IndexOf('='); if (e < 1) continue;
        FieldInfo f = typeof(Settings).GetField(line.Substring(0, e).Trim()); if (f == null) continue;
        try { f.SetValue(s, Convert.ChangeType(line.Substring(e + 1).Trim(), f.FieldType, CultureInfo.InvariantCulture)); } catch (Exception) { }
      }
    } catch (Exception ex) { Log.Write("settings load: " + ex.Message); }
    s.Quality = Math.Max(0, Math.Min(2, s.Quality)); s.Intensity = Clamp(s.Intensity, 0.3f, 1.5f); s.StrobeMaxHz = Clamp(s.StrobeMaxHz, 0, 16);
    s.ColorBoost = Clamp(s.ColorBoost, 0, 2); s.ShakeAmt = Clamp(s.ShakeAmt, 0, 2);
    s.DelayBluetooth = Math.Max(0, Math.Min(800, s.DelayBluetooth)); s.DelayWired = Math.Max(0, Math.Min(800, s.DelayWired));
    s.DelayLead = Math.Max(-200, Math.Min(400, s.DelayLead));
    s.DelayMic = Math.Max(-300, Math.Min(400, s.DelayMic)); s.DelayOther = Math.Max(-300, Math.Min(400, s.DelayOther));
    return s;
  }
  public static float Clamp(float v, float a, float b) { return v >= a ? (v <= b ? v : b) : a; }
  public void Save() {
    try {
      List<string> l = new List<string>();
      foreach (FieldInfo f in typeof(Settings).GetFields(BindingFlags.Instance | BindingFlags.Public))
        l.Add(f.Name + "=" + Convert.ToString(f.GetValue(this), CultureInfo.InvariantCulture));
      File.WriteAllLines(PathName, l.ToArray());
    } catch (Exception ex) { Log.Write("settings save: " + ex.Message); }
  }
}
public static class Log {
  public static readonly string Dir;   // exe folder if writable, else %APPDATA%\Pregame
  static readonly string file; static readonly object gate = new object(); static int lines;
  static Log() {
    string name = Array.IndexOf(Environment.GetCommandLineArgs(), "--send") >= 0 ? "send.log" : "ravescreen.log";   // the sender must not wipe the show's log
    Dir = Application.StartupPath; file = Path.Combine(Dir, name);
    try { File.WriteAllText(file, ""); }
    catch (Exception) {
      Dir = RaveSpeakers.Place.Open(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)); file = Path.Combine(Dir, name);
      try { Directory.CreateDirectory(Dir); File.WriteAllText(file, ""); } catch (Exception) { }
    }
  }
  public static void Write(string s) {
    lock (gate) {
      if (++lines > 500) return;
      try { File.AppendAllText(file, DateTime.Now.ToString("HH:mm:ss.fff ") + s + "\r\n"); } catch (Exception) { }
    }
  }
}
}
