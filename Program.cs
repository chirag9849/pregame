using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
[assembly: AssemblyTitle(RaveSpeakers.Ui.App)]
[assembly: AssemblyVersion("3.0.0.0")]
namespace RaveScreen {
static class Win {
  [StructLayout(LayoutKind.Sequential)] public struct Rect { public int L, T, R, B; }
  [DllImport("user32.dll")] public static extern int GetClientRect(IntPtr h, ref Rect r);
  [DllImport("user32.dll")] public static extern int IsIconic(IntPtr h);
  [DllImport("user32.dll")] public static extern IntPtr SetCursor(IntPtr c);
  [DllImport("user32.dll")] public static extern int SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, int flags);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int EnumDisplaySettingsW(string dev, int mode, byte[] dm);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int EnumDisplayDevicesW(string dev, int i, byte[] dd, int flags);
  [DllImport("kernel32.dll")] public static extern uint SetThreadExecutionState(uint f);
  [DllImport("winmm.dll")] public static extern uint timeBeginPeriod(uint ms);
  [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern int SetCurrentProcessExplicitAppUserModelID(string id);
}

public sealed class MainForm : Form {
  static readonly int[] QW = { 640, 1280, 1920 }, QH = { 360, 720, 1080 }, QFps = { 30, 60, 60 };
  static readonly string[] QName = { "Low", "Medium", "High" };
  readonly Settings set; readonly Director director = new Director(); readonly Beats engine = new Beats(); readonly Mood mood = new Mood(); readonly Sustain sustain = new Sustain(); readonly Sync sync = new Sync(); string beatNote = ""; bool beatTimed;
  readonly AudioCapture audio = new AudioCapture(); readonly Receiver other = new Receiver(Log.Dir); readonly Overlay overlay = new Overlay(); readonly Corner corner = new Corner(); readonly Stats stats = new Stats(); readonly SourcePicker picker = new SourcePicker(); readonly SpeakerKeys speakers = new SpeakerKeys();
  readonly double bench; readonly string wav; readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
  readonly Spectrum spec = new Spectrum(); volatile Theme theme; volatile bool viewKey; readonly LookMix mix = new LookMix(); List<Theme> looks = Theme.All(ThemeRoot);
  Thread render; volatile bool running = true, dropKey, fogKey, clearFog, blackout, full, placing; volatile int hz = 60;
  bool dirty, cursorHidden, menuOpen; int lastMove, replaceIn; string heard = ""; IntPtr hwnd; Point lastPos; Screen windowScreen; Rectangle windowRect;
  bool moved; string placedOn; Rectangle placed;   // where Place put the window: Windows may move it (Win+Shift+arrows)

  public MainForm(Settings s, double benchSeconds, string wavFile) {
    Win.SetCurrentProcessExplicitAppUserModelID("Pregame.Lights");   // our own taskbar button: not grouped with, or named after, Pregame Send
    set = s; bench = benchSeconds; wav = wavFile; foreach (Theme t in Theme.All(ThemeRoot)) if (t.Key == set.Theme) theme = t;
    Text = RaveSpeakers.Ui.App + " Lights"; using (Stream logo = GetType().Assembly.GetManifestResourceStream("logo-lights.ico")) Icon = new Icon(logo); BackColor = Color.Black; AutoScaleMode = AutoScaleMode.None; StartPosition = FormStartPosition.Manual;
    SetStyle(ControlStyles.Opaque | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint, true);
    MinimumSize = new Size(320, 200);
    Place(true, Pick(set.Screen));
  }
  // CS_OWNDC; WS_SYSMENU and WS_MINIMIZEBOX, which a borderless window lacks: the taskbar button then minimises it
  protected override CreateParams CreateParams { get { CreateParams c = base.CreateParams; c.ClassStyle |= 0x20; c.Style |= 0x000A0000; return c; } }
  protected override void OnPaint(PaintEventArgs e) { }

  // ---- screens -------------------------------------------------------------------------------------------------
  static int Number(Screen s) { int n = 0; foreach (char c in s.DeviceName) if (c >= '0' && c <= '9') n = n * 10 + c - '0'; return n; }
  static Screen[] Screens() { Screen[] a = Screen.AllScreens; Array.Sort(a, delegate(Screen x, Screen y) { return Number(x).CompareTo(Number(y)); }); return a; }
  static string Monitor(Screen s) { // the name printed on the screen or projector, such as "SGD SX8"
    byte[] d = new byte[840]; d[0] = 840 & 255; d[1] = 840 >> 8; if (Win.EnumDisplayDevicesW(s.DeviceName, 0, d, 0) == 0) return "";
    string id = System.Text.Encoding.Unicode.GetString(d, 328, 256); string[] part = id.Split('\\'); if (part.Length < 2) return "";
    try {
      using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey("SYSTEM\\CurrentControlSet\\Enum\\DISPLAY\\" + part[1]))
        foreach (string sub in k.GetSubKeyNames()) using (Microsoft.Win32.RegistryKey q = k.OpenSubKey(sub + "\\Device Parameters")) {
          byte[] e = q == null ? null : q.GetValue("EDID") as byte[]; if (e == null || e.Length < 128) continue;
          for (int o = 54; o <= 108; o += 18) if (e[o] == 0 && e[o + 1] == 0 && e[o + 3] == 0xFC) return System.Text.Encoding.ASCII.GetString(e, o + 5, 13).Split((char)10)[0].Trim();
        }
    } catch (Exception) { }
    return part[1];
  }
  Screen Pick(int n) { Screen[] a = Screens(); if (set.Monitor != "") foreach (Screen x in a) if (Monitor(x) == set.Monitor) return x; if (n < 1) n = 3; return a[Math.Min(n, a.Length) - 1]; }
  static int IndexOf(Screen s) { Screen[] a = Screens(); for (int i = 0; i < a.Length; i++) if (a[i].DeviceName == s.DeviceName) return i + 1; return 1; }

  void Place(bool fullscreen, Screen s) {
    placing = true;
    if (IsHandleCreated && !full && WindowState == FormWindowState.Normal) { windowRect = Bounds; windowScreen = Screen.FromControl(this); }
    if (WindowState != FormWindowState.Normal) WindowState = FormWindowState.Normal;
    Rectangle b = s.Bounds;
    if (fullscreen) {
      FormBorderStyle = FormBorderStyle.None;
      // One pixel taller than the screen: stops drivers switching to exclusive fullscreen, which goes black on every focus change.
      Rectangle more = new Rectangle(b.X, b.Y, b.Width, b.Height + 1); bool free = true;
      foreach (Screen o in Screen.AllScreens) if (o.DeviceName != s.DeviceName && o.Bounds.IntersectsWith(more)) free = false;
      if (free) b = more;
    } else {
      FormBorderStyle = FormBorderStyle.Sizable;
      if (windowScreen != null && windowScreen.DeviceName == s.DeviceName) b = windowRect;
      else { Rectangle w = s.WorkingArea; b = new Rectangle(w.X + w.Width / 5, w.Y + w.Height / 5, w.Width * 3 / 5, w.Height * 3 / 5); }
    }
    full = fullscreen; placedOn = s.DeviceName; placed = b;   // never TopMost: a program he switches to shows in front
    if (IsHandleCreated) Win.SetWindowPos(Handle, IntPtr.Zero, b.X, b.Y, b.Width, b.Height, 0x34); else Bounds = b; // no z-order, no activate, frame changed
    placing = false; lastMove = Environment.TickCount; ReadRefresh();
  }
  // Windows moved or resized the window: full screen fills the screen it is on now. A new screen is then the chosen one.
  void Moved() {
    if (WindowState != FormWindowState.Normal) return;
    if (!full) { ReadRefresh(); return; }
    if (Bounds == placed) return;
    Screen s = Screen.FromControl(this);
    if (s.DeviceName != placedOn) { set.Screen = IndexOf(s); set.Monitor = Monitor(s); dirty = true; }
    Place(true, s);
  }
  void ReadRefresh() {
    byte[] dm = new byte[220]; dm[68] = 220; int v = 0; // DEVMODEW: size at 68, refresh rate at 184
    if (Win.EnumDisplaySettingsW((IsHandleCreated ? Screen.FromControl(this) : Screen.FromRectangle(Bounds)).DeviceName, -1, dm) != 0) v = BitConverter.ToInt32(dm, 184);
    v = v < 20 ? 60 : v == 59 ? 60 : v; if (v != hz) Log.Write("refresh " + v + " Hz"); hz = v;
  }
  void GoTo(int n) {
    Screen[] a = Screens(); if (n > a.Length) { Say("Screen " + n + " is not connected"); return; }
    set.Screen = n; set.Monitor = Monitor(a[n - 1]); dirty = true; Place(full, a[n - 1]); Say("Screen " + n + "  " + set.Monitor);
  }
  void ToggleFull() {
    Screen s = Screen.FromControl(this); if (!full) { set.Screen = IndexOf(s); set.Monitor = Monitor(s); dirty = true; }
    Place(!full, s);
  }

  // ---- lifetime ------------------------------------------------------------------------------------------------
  protected override void OnLoad(EventArgs e) {
    base.OnLoad(e);
    try { Start(); } catch (Exception ex) { Fail(ex); } // Windows swallows exceptions thrown from inside this callback
  }
  void Start() {
    Place(true, Pick(set.Screen)); hwnd = Handle;
    Win.SetThreadExecutionState(0x80000003); // keep the display and the PC awake while we run
    foreach (Screen x in Screens()) Log.Write("found " + x.DeviceName + " " + Monitor(x) + " " + x.Bounds + (x.Primary ? " primary" : ""));
    Log.Write("screen " + Screen.FromControl(this).DeviceName + " " + Bounds + " quality " + QName[set.Quality]);
    Gl.Create(Handle); Gl.MakeCurrent(false); if (bench <= 0) engine.Net.Start(Application.StartupPath);
    if (wav != null) { stats.Extra = "wav"; Thread t = new Thread(PlayWav); t.IsBackground = true; t.Start(); }
    else if (bench <= 0) { audio.OnSamples = other.Own; other.To = delegate(float[] m, int n, int sr) { engine.Push(m, n, sr); if (sync.On) { sync.Push(m, n, sr, engine.Heard); return; } mood.Push(m, n, sr); sustain.Push(m, n, sr); spec.Push(m, n, sr); }; StartAudio(); }
    if (bench <= 0) overlay.Tip(8000);
    render = new Thread(RenderLoop); render.IsBackground = true; render.Priority = ThreadPriority.AboveNormal; render.Start();
    timer.Interval = 250; timer.Tick += Tick; timer.Start();
  }
  protected override void OnFormClosing(FormClosingEventArgs e) {
    running = false; timer.Stop(); if (render != null) render.Join(1500);
    audio.Dispose(); speakers.Dispose(); other.Dispose(); engine.Net.Stop(); if (bench <= 0) set.Save(); Win.SetThreadExecutionState(0x80000000); base.OnFormClosing(e);
  }
  void Tick(object o, EventArgs e) {
    if (dirty) { dirty = false; set.Save(); }
    if (engine.Net.Note != beatNote) { beatNote = engine.Net.Note; Log.Write(beatNote); }
    if (!beatTimed && engine.Net.Cost > 0) { beatTimed = true; Log.Write("beat model: first reading took " + (1000 * engine.Net.Cost).ToString("0") + " ms"); }
    if (replaceIn > 0 && WindowState != FormWindowState.Minimized && --replaceIn == 0) { if (full) Place(true, Pick(set.Screen)); else ReadRefresh(); }
    if (moved && replaceIn == 0) { moved = false; Moved(); }   // not while displays change: that is not his choice of screen
    string news = other.Changed(); if (news != null) Log.Write("other computer: " + news);
    SyncDelay(); stats.Device = other.Using ? "the other computer" : audio.CurrentName ?? ""; stats.Error = wav != null || bench > 0 || other.Using ? "" : audio.LastError ?? "";
    if (full && !cursorHidden && unchecked(Environment.TickCount - lastMove) > 2000 && !menuOpen && !overlay.Visible && !picker.Open) {
      cursorHidden = true; if (Bounds.Contains(Cursor.Position) && Form.ActiveForm == this) Win.SetCursor(IntPtr.Zero);
    }
  }
  protected override void WndProc(ref Message m) {
    if (m.Msg == 0x20 && cursorHidden && full && ((int)m.LParam.ToInt64() & 0xFFFF) == 1) { Win.SetCursor(IntPtr.Zero); m.Result = (IntPtr)1; return; } // WM_SETCURSOR
    if (m.Msg == 0x02E0) { m.Result = IntPtr.Zero; return; } // WM_DPICHANGED: we always work in physical pixels
    if (m.Msg == SpeakerKeys.MicOrder) { if (SpeakerKeys.MicFlips(m.WParam, set.Mic)) ToggleMic(); return; }
    // a tap on Alt alone would now open the system menu and take the next key of the show
    if (m.Msg == 0x112 && full && ((int)m.WParam.ToInt64() & 0xFFF0) == 0xF100 && m.LParam == IntPtr.Zero) return; // WM_SYSCOMMAND, SC_KEYMENU
    base.WndProc(ref m);
    if (m.Msg == 0x47 && IsHandleCreated && !placing) moved = true; // WM_WINDOWPOSCHANGED: acted on in Tick, once settled
    if (m.Msg == 0x7E && IsHandleCreated && !placing) replaceIn = 5; // display plugged or unplugged: act once Windows has settled
  }
  protected override void OnResizeEnd(EventArgs e) { base.OnResizeEnd(e); ReadRefresh(); }
  protected override void OnMouseMove(MouseEventArgs e) {
    if (e.Location != lastPos) { lastPos = e.Location; lastMove = Environment.TickCount; if (cursorHidden) { cursorHidden = false; Win.SetCursor(Cursors.Default.Handle); } overlay.Move(e.Location); }
    picker.Move(e.X, e.Y);
  }
  bool clickUsed;   // the first click of a double-click was for a panel, so the double-click is not for full screen
  protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left && e.Clicks == 1) clickUsed = picker.Click(e.X, e.Y) || overlay.Click(e.Location); }
  protected override void OnMouseDoubleClick(MouseEventArgs e) { if (e.Button == MouseButtons.Left && !clickUsed) ToggleFull(); }
  protected override void OnMouseUp(MouseEventArgs e) { if (e.Button == MouseButtons.Right) OpenMenu(e.Location); }

  // ---- controls ------------------------------------------------------------------------------------------------
  void Say(string s) { corner.Say(s, 2000); }
  // The pointer is hidden during the show: a panel brings it back, and Tick hides it again once the panel is closed.
  void ShowPointer() {
    if (!overlay.Visible && !picker.Open) return;
    lastMove = Environment.TickCount; if (cursorHidden) { cursorHidden = false; Win.SetCursor(Cursors.Default.Handle); }
  }
  void StartAudio() { string line = SoundSources.Listen(); if (line != "") Log.Write(line); }
  void SetDevice(string id, string name) { if (wav == null && bench <= 0) SoundSources.Choose(id); Say("Audio: " + name); }
  void ToggleMic() { if (wav == null && bench <= 0) Say(SoundSources.ToggleMic()); }
  bool linked;
  // While RaveSpeakers feeds us it says how late the room hears the sound, and the lights' wait is worked out from that (SpeakerLink.cs).
  bool LinkSync() {
    bool on = audio.Linked && !other.Using; if (on) { engine.DelayMs = stats.DelayMs = SpeakerLink.LightsWait(audio.LinkDelayMs, set.DelayLead); mood.Extra = 0; }      // the other computer's sound comes first
    if (on != linked) { linked = on; heard = ""; Log.Write("RaveSpeakers link " + (on ? "started" : "ended") + ": room " + audio.LinkDelayMs.ToString("0") + " ms, lights wait " + engine.DelayMs + " ms"); }
    return on;
  }
  // The PC hands us the sound before a Bluetooth speaker has played it. The lights wait as long as that speaker does.
  void SyncDelay() {
    if (LinkSync()) return;
    int ms = other.Using ? Math.Min(800, set.DelayOther + other.SpeakerMs) : audio.Room ? set.DelayMic : audio.Wireless ? set.DelayBluetooth : set.DelayWired; engine.DelayMs = stats.DelayMs = ms; mood.Extra = audio.Room && !other.Using ? 2f : 0;      // measured on ten songs from a TV into a microphone: 1.1 to 3.2 too low. In doubt it is a party
    string now = other.Using ? "the other computer" : audio.CurrentName + (audio.Room ? audio.Raw ? " (microphone, raw)" : " (microphone, processed)" : audio.Wireless ? " (Bluetooth)" : ""); if ((other.Using || audio.CurrentName != "") && now != heard) { heard = now; Log.Write("listening to " + now + ", lights wait " + ms + " ms"); }
  }
  void Nudge(int ms) {
    if (audio.Linked && !other.Using) { set.DelayLead = SpeakerLink.LeadAfter(audio.LinkDelayMs, set.DelayLead, ms); dirty = true; SyncDelay(); if (sync.On) SyncHelp(); else Say(Wait(engine.DelayMs)); return; }
    bool ahead = audio.Room || other.Using; ms = Math.Max(ahead ? -300 : 0, Math.Min(ahead && (!other.Using || other.SpeakerMs == 0) ? 400 : 800, engine.DelayMs + ms));
    if (other.Using) set.DelayOther = Math.Max(-300, Math.Min(400, ms - other.SpeakerMs)); else if (audio.Room) set.DelayMic = ms; else if (audio.Wireless) set.DelayBluetooth = ms; else set.DelayWired = ms;
    dirty = true; SyncDelay(); if (sync.On) SyncHelp(); else Say(Wait(engine.DelayMs));
  }
  static string Wait(int ms) { return ms < 0 ? "Lights run " + -ms + " ms ahead of the room" : ms == 0 ? "Lights run with the sound" : "Lights wait " + ms + " ms for the speaker"; }
  // Y: a click and a flash once a second, to set the wait by eye and ear. The keys move it in half steps then.
  void SyncTest() { sync.Toggle(); if (sync.On) SyncHelp(); else Say("Sync test off. " + Wait(engine.DelayMs)); }
  void SyncHelp() { corner.Say("Sync test: the flash should land with the click   \u00b7   too late: press  ,   too early: press  .   \u00b7   " + (engine.DelayMs < 0 ? "lights " + -engine.DelayMs + " ms ahead" : "lights wait " + engine.DelayMs + " ms") + "   \u00b7   Y ends the test", 600000); }
  void SetQuality(int q) { set.Quality = q; dirty = true; Say("Quality " + QName[q] + " (" + QW[q] + "x" + QH[q] + ")"); }
  // One key out of any misclick: the show follows the song, every setting is back to normal and the sound comes from the Windows default again.
  void ResetAll() {
    blackout = false; clearFog = true; director.Mellow = false; director.Auto = true; director.HuePick = 0;
    bool moved = set.Device != "" || set.Mic; set.Reset(); theme = null; mix.Restart(); dirty = true; if (moved && wav == null && bench <= 0) SoundSources.Listen();
    SyncDelay(); Say("Reset: everything back to normal, follows the song");
  }
  static string ThemeRoot { get { return Path.Combine(Application.StartupPath, "shaders\\themes"); } }
  void Show(Theme t) { theme = t; set.Theme = t == null ? "" : t.Key; dirty = true; mix.Restart(); }
  void SetLook(Theme t) { Show(t); looks = Theme.All(ThemeRoot); int i = 0; for (int k = 0; k < looks.Count; k++) if (looks[k].Key == set.Theme) i = k + 1; Say("Look " + (i + 1) + " of " + (looks.Count + 1) + ": " + (t == null ? "Foggy hall" : t.Name) + (Likes() ? "  (liked)" : "")); }
  string LookKey { get { return set.Theme == "" ? "hall" : set.Theme; } }
  bool Likes() { return ("," + set.Liked + ",").Contains("," + LookKey + ","); }
  void Like() { List<string> l = new List<string>(set.Liked.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries)); bool on = !l.Remove(LookKey); if (on) l.Add(LookKey); set.Liked = string.Join(",", l.ToArray()); dirty = true; Say(on ? "Liked. " + l.Count + " so far" : "Not liked any more"); }
  void MixLook() { string k = mix.Pick(looks, set.Liked, set.Theme); Theme t = null; foreach (Theme x in looks) if (x.Key == k) t = x; Show(t); Log.Write("look changed to " + (k == "" ? "hall" : k)); }
  void NextLook(int by) { List<Theme> l = Theme.All(ThemeRoot); int i = 0; for (int k = 0; k < l.Count; k++) if (l[k].Key == set.Theme) i = k + 1; i = (i + by + l.Count + 1) % (l.Count + 1); SetLook(i == 0 ? null : l[i - 1]); }
  static float Next(float v, float[] a) { for (int i = 0; i < a.Length; i++) if (Math.Abs(a[i] - v) < 0.01f) return a[(i + 1) % a.Length]; return a[0]; }

  protected override bool ProcessCmdKey(ref Message m, Keys k) {
    bool repeat = (m.LParam.ToInt64() & 0x40000000) != 0;
    if (repeat && k != Keys.Up && k != Keys.Down && k != Keys.Left && k != Keys.Right && k != Keys.Oemcomma && k != Keys.OemPeriod && SpeakerKeys.Command(k) != SpeakerKeys.Quieter && SpeakerKeys.Command(k) != SpeakerKeys.Louder) return base.ProcessCmdKey(ref m, k);
    return Press(k) || base.ProcessCmdKey(ref m, k);
  }
  void ToggleKeys() { picker.Close(); overlay.Toggle(); ShowPointer(); }
  // K shows the looks with a letter each; the next key picks one: 0 the hall, A to Z, then 1 to 9.
  const string Letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ123456789";
  void ListLooks() {
    List<Theme> l = Theme.All(ThemeRoot); string[] s = new string[Math.Min(l.Count, Letters.Length) + 1]; s[0] = "0   Foggy hall";
    for (int i = 1; i < s.Length; i++) s[i] = Letters[i - 1] + "   " + l[i - 1].Name + (l[i - 1].Key == set.Theme ? "   (now)" : ""); overlay.List(s);
  }
  bool PickLook(Keys k) {
    overlay.Menu = null; Keys c = k & Keys.KeyCode; if (c >= Keys.NumPad0 && c <= Keys.NumPad9) c = c - Keys.NumPad0 + Keys.D0; if (c == Keys.D0) { SetLook(null); return true; }
    int i = c >= Keys.D1 && c <= Keys.D9 || c >= Keys.A && c <= Keys.Z ? Letters.IndexOf((char)c) : -1; List<Theme> l = Theme.All(ThemeRoot); if (i >= 0 && i < l.Count) SetLook(l[i]); return true;
  }
  bool Press(Keys k) {
    if (picker.Key(k)) return true;   // only while it is open: Up, Down, Enter, Esc and D. Never open together with the looks list or the shortcut window.
    if (overlay.Menu != null) return PickLook(k);
    overlay.Touch();   // the shortcut window stays open while keys are in use
    switch (k) {
      case Keys.F: ToggleFull(); break;
      case Keys.Escape: if (overlay.Visible) overlay.Close(); else if (sync.On) SyncTest(); else if (full) Place(false, Screen.FromControl(this)); break;
      case Keys.D1: case Keys.NumPad1: GoTo(1); break;
      case Keys.D2: case Keys.NumPad2: GoTo(2); break;
      case Keys.D3: case Keys.NumPad3: GoTo(3); break;
      case Keys.Space: dropKey = true; break;
      case Keys.G: fogKey = true; Say("More fog"); break;
      case Keys.M:    // follow the song, always mellow, always party
        if (director.Mellow) { director.Mellow = false; director.Auto = true; } else if (director.Auto) director.Auto = false; else director.Mellow = true;
        Say(director.Auto ? "Follow the song" : director.Mellow ? "Mellow" : "Party"); break;
      case Keys.U: Say("Hue: " + director.NextHue()); break;
      case Keys.Oemcomma: Nudge(sync.On ? -10 : -20); break;
      case Keys.OemPeriod: Nudge(sync.On ? 10 : 20); break;
      case Keys.Y: SyncTest(); break;
      case Keys.B: blackout = !blackout; break;
      case Keys.H: case Keys.F1: case Keys.OemQuestion: case Keys.OemQuestion | Keys.Shift: ToggleKeys(); break;
      case Keys.Tab: case Keys.Tab | Keys.Shift: if (!overlay.Visible) return false; overlay.Step(k == Keys.Tab ? 1 : -1); break;
      case Keys.R: ResetAll(); break;
      case Keys.D: overlay.Close(); picker.Toggle(); ShowPointer(); break;
      case Keys.I: ToggleMic(); break;
      case Keys.T: NextLook(1); break;
      case Keys.T | Keys.Shift: NextLook(-1); break;
      case Keys.A: set.LookChange = !set.LookChange; dirty = true; mix.Restart(); Say(set.LookChange ? "Looks change by themselves" : "The look stays"); break;
      case Keys.L: Like(); break;
      case Keys.K: picker.Close(); ListLooks(); break;
      case Keys.V: viewKey = true; if (theme == null) Say("The foggy hall picks its own cameras"); break;
      case Keys.Q: SetQuality((set.Quality + 1) % 3); break;
      case Keys.C: set.ColorBoost = Next(set.ColorBoost, new float[] { 1, 1.5f, 2, 0, 0.5f }); dirty = true; Say("Colour " + set.ColorBoost.ToString("0.0")); break;
      case Keys.S: set.ShakeAmt = Next(set.ShakeAmt, new float[] { 1, 1.5f, 0, 0.5f }); dirty = true; Say("Camera shake " + set.Shake); break;
      case Keys.Up: case Keys.Down:
        set.Intensity = Settings.Clamp((float)Math.Round(set.Intensity + (k == Keys.Up ? 0.1 : -0.1), 1), 0.3f, 1.5f); dirty = true; Say("Intensity " + set.Intensity.ToString("0.0")); break;
      case Keys.Left: case Keys.Right:
        set.StrobeMaxHz = Settings.Clamp(set.StrobeMaxHz + (k == Keys.Right ? 1 : -1), 0, 16); dirty = true;
        Say(set.StrobeMaxHz < 0.5f ? "Strobe off" : "Strobe up to " + set.StrobeMaxHz.ToString("0") + " flashes a second"); break;
      default:    // the speakers' keys; not while the source panel is up (the list of looks has taken its key above)
        int command = SpeakerKeys.Command(k); if (command == 0 || picker.Open) return false; if (!speakers.Send(command, Environment.TickCount)) Say(SpeakerKeys.Closed); break;
    }
    return true;
  }
  static void Item(ToolStripItemCollection to, string text, bool on, MethodInvoker act) {
    ToolStripMenuItem i = new ToolStripMenuItem(text); i.Checked = on; i.Click += delegate { act(); }; to.Add(i);
  }
  void OpenMenu(Point at) {
    lastMove = Environment.TickCount;
    ContextMenuStrip c = new ContextMenuStrip(); c.Font = RaveSpeakers.Ui.MenuFont(); ToolStripMenuItem a = new ToolStripMenuItem("Sound source"), s = new ToolStripMenuItem("Screen"), q = new ToolStripMenuItem("Quality");
    string chosen = SoundSources.Chosen;
    Item(a.DropDownItems, "Automatic", chosen == "", delegate { SetDevice(null, "Automatic"); });
    foreach (SoundSource d in SoundSources.List()) { SoundSource dd = d; Item(a.DropDownItems, d.Name + (d.IsMic ? "  (microphone)" : d.IsInput ? "  (input)" : ""), d.Id == chosen, delegate { SetDevice(dd.Id, dd.Name); }); }
    Screen[] all = Screens(); int here = IndexOf(Screen.FromControl(this));
    for (int i = 1; i <= all.Length; i++) { int n = i; Item(s.DropDownItems, "Screen " + i + "  " + Monitor(all[i - 1]) + "  (" + all[i - 1].Bounds.Width + "x" + all[i - 1].Bounds.Height + ")", i == here, delegate { GoTo(n); }); }
    for (int i = 0; i < 3; i++) { int n = i; Item(q.DropDownItems, QName[i] + "  (" + QW[i] + "x" + QH[i] + ", " + QFps[i] + " fps)", i == set.Quality, delegate { SetQuality(n); }); }
    ToolStripMenuItem lk = new ToolStripMenuItem("Look"); Item(lk.DropDownItems, "Foggy hall", set.Theme == "", delegate { SetLook(null); });
    foreach (Theme t in Theme.All(ThemeRoot)) { Theme tt = t; Item(lk.DropDownItems, t.Name, t.Key == set.Theme, delegate { SetLook(tt); }); }
    c.Items.Add(lk); c.Items.Add(a); Item(c.Items, "Listen with microphone", set.Mic, ToggleMic); c.Items.Add(s); c.Items.Add(q);
    Item(c.Items, "Fullscreen", full, ToggleFull); Item(c.Items, "Show status and keys", overlay.Visible, ToggleKeys); Item(c.Items, "Reset everything", false, ResetAll); Item(c.Items, "Quit", false, Close);
    menuOpen = true;
    c.Closed += delegate { menuOpen = false; lastMove = Environment.TickCount; BeginInvoke(new MethodInvoker(c.Dispose)); };
    c.Show(this, at);
  }

  // ---- render thread -------------------------------------------------------------------------------------------
  void Fail(Exception ex) {
    Log.Write("render: " + ex);
    if (running) BeginInvoke(new MethodInvoker(delegate { if (bench <= 0) MessageBox.Show(this, ex.Message, RaveSpeakers.Ui.App); Close(); }));
  }
  void RenderLoop() { try { Loop(); } catch (Exception ex) { Fail(ex); } finally { try { Gl.MakeCurrent(false); } catch (Exception) { } } }
  void Loop() {
    Gl.MakeCurrent(true);
    Renderer r = new Renderer(spec); r.LoadAhead(looks); Look look = new Look(); AudioFrame a = new AudioFrame(); Synth synth = bench > 0 && wav == null ? new Synth() : null;
    Stopwatch sw = Stopwatch.StartNew(); Win.Rect rc = new Win.Rect();
    double last = 0, lastSwap = 0, next = 0, shaderAt = 1, fpsAt = 0, cpu = 0.002, interval = 0; int interv = -1, frames = 0, fast = 0; bool vsync = true, collected = false;
    double[] times = bench > 0 ? new double[(int)(bench * 300)] : null; int nt = 0; double gpuSum = 0, benchFrom = 0; TimeSpan cpu0 = TimeSpan.Zero;
    while (running) {
      if (Win.IsIconic(hwnd) != 0) { Thread.Sleep(100); last = sw.Elapsed.TotalSeconds; continue; }
      int q = set.Quality, hzNow = hz, n = Math.Max(1, (int)Math.Round((double)hzNow / QFps[q])); double period = (double)n / hzNow;
      if (n * 1000 + hzNow != interv) { interv = n * 1000 + hzNow; vsync = Gl.SwapInterval(1); next = 0; fast = 0; interval = period; if (!vsync) Log.Write("no vsync control, using timer"); }

      // Sleep until just before the frame is needed, so neither we nor the driver spin while waiting for vsync.
      double now = sw.Elapsed.TotalSeconds, target;
      if (vsync && n == 1) target = lastSwap + period - Math.Min(period * 0.7, 0.004 + cpu + r.GpuMs * 0.0013);
      else { next += period; if (next < now - period) next = now; target = next; }
      int ms = (int)((target - now) * 1000); if (ms > 0) Thread.Sleep(Math.Min(ms, 100));

      double t0 = sw.Elapsed.TotalSeconds, dt = t0 - last; last = t0;
      if (synth != null) synth.Step((float)Math.Min(dt, 0.1), ref a); else a = engine.Read(dt);
      director.Intensity = set.Intensity; director.StrobeMaxHz = set.StrobeMaxHz; director.ColorBoost = set.ColorBoost; director.ShakeAmt = set.ShakeAmt;
      if (dropKey) { dropKey = false; director.ForceDrop(); }
      if (fogKey) { fogKey = false; director.MoreFog(); }
      if (clearFog) { clearFog = false; director.ClearFog(); }
      sustain.Read(director.Note, Math.Max(0, engine.DelayMs)); if (mood.Known) { director.Dance = mood.Dance; director.Drive = mood.Drive; } stats.Gentle = director.Gentle; stats.Beat = engine.Source; stats.Hue = Director.HueName[director.HuePick]; Theme th = theme; stats.Look = th == null ? "" : th.Name; stats.Feel = director.Auto ? "follows the song" : director.Mellow ? "mellow" : "party";
      director.Update(a, (float)Math.Min(dt, 0.1), look); if (mix.Step(look, (float)Math.Min(dt, 0.1)) && set.LookChange) MixLook();

      Win.GetClientRect(hwnd, ref rc); int w = Math.Max(1, rc.R), h = Math.Max(1, rc.B);
      int sw0 = full ? Math.Max(QH[q] / 2, Math.Min(QH[q] * 3, (QH[q] * w / h + 4) / 8 * 8)) : QW[q]; // follow the projector's shape, 16:9 in a window
      r.SetSize(sw0, QH[q]);
      string note = r.Use(th); if (note != null) Log.Write(note); if (viewKey) { viewKey = false; if (th != null) r.Cam.Next(th.Views); }
      if (th != null) { if (synth != null) spec.Fake(ref a, look.Time); spec.Upload(engine.DelayMs); }
      r.BeginFrame();
      if (sync.On) r.Plain(w, h, sync.Lit(engine.Playing, engine.DelayMs < 0) ? 1 : 0); else if (blackout) r.Black(w, h); else { r.RenderScene(look, (float)dt); r.RenderFinal(0, w, h); }
      speakers.Look(Environment.TickCount); stats.SpeakerPlay = speakers.PlayNow; stats.SpeakerVolume = speakers.VolumeNow; stats.SpeakerLimiter = speakers.LimiterNow;
      corner.Render(r, w, h, ref a, set, stats, blackout); overlay.Render(r, w, h, ref a, set, stats); picker.Render(r, w, h, a.Level);
      r.EndFrame();
      cpu += (sw.Elapsed.TotalSeconds - t0 - cpu) * 0.1;
      Gl.Swap();

      double end = sw.Elapsed.TotalSeconds, frame = end - lastSwap; lastSwap = end; frames++;
      interval += (Math.Min(frame, 0.1) - interval) * 0.05;
      if (vsync && interval < period * 0.8) { if (++fast > 60) { vsync = false; next = end; Log.Write("vsync is not holding, using timer"); } } else fast = 0;
      if (end - fpsAt >= 0.5) { stats.Fps = (float)(frames / (end - fpsAt)); stats.CpuMs = (float)cpu * 1000; stats.GpuMs = r.GpuMs; stats.Quality = QName[q]; frames = 0; fpsAt = end; }
      if (end > shaderAt) { shaderAt = end + 1; string msg = r.CheckShaders(); if (msg != null) Log.Write(msg); }
      if (!collected && end > 3) { collected = true; GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); }

      if (bench > 0 && end > 4) { // 4 s warm-up is not measured
        if (benchFrom == 0) { benchFrom = end; cpu0 = Process.GetCurrentProcess().TotalProcessorTime; continue; }
        if (nt < times.Length) { times[nt++] = frame * 1000; gpuSum += r.GpuMs; }
        if (end - benchFrom >= bench) { WriteBench(times, nt, gpuSum / nt, end - benchFrom, cpu0, r.Gpu, w, h, sw0, QH[q], hzNow, vsync); BeginInvoke(new MethodInvoker(Close)); return; }
      }
    }
  }
  static void WriteBench(double[] t, int n, double gpu, double secs, TimeSpan cpu0, string name, int w, int h, int sw, int sh, int hz, bool vsync) {
    Process p = Process.GetCurrentProcess(); double cpu = (p.TotalProcessorTime - cpu0).TotalSeconds / secs * 100, sum = 0;
    for (int i = 0; i < n; i++) sum += t[i]; Array.Sort(t, 0, n);
    string s = string.Format(CultureInfo.InvariantCulture, "gpu {0}\r\noutput {1}x{2} @ {3} Hz, scene {4}x{5}, vsync {6}\r\nframes {7}, fps {8:0.0}\r\nframe ms avg {9:0.00}, p99 {10:0.00}, max {11:0.00}\r\ngpu ms avg {12:0.00}\r\ncpu {13:0.0}% of one core, {14:0.00}% of the PC\r\nworking set {15:0} MB, private {16:0} MB\r\ngc collections {17}\r\n",
      name, w, h, hz, sw, sh, vsync ? "on" : "off (timer)", n, n / secs, sum / n, t[(int)(n * 0.99)], t[n - 1], gpu, cpu, cpu / Environment.ProcessorCount, p.WorkingSet64 / 1048576.0, p.PrivateMemorySize64 / 1048576.0, GC.CollectionCount(0));
    File.WriteAllText(Path.Combine(Log.Dir, "bench.txt"), s); Log.Write("bench done");
  }

  // ---- test modes ----------------------------------------------------------------------------------------------
  void PlayWav() { try { Wav.Play(wav, engine, mood, sustain, spec, delegate { return running; }); } catch (Exception ex) { Log.Write("wav: " + ex.Message); stats.Extra = "wav: " + ex.Message; } }
  public static void Shots(string dir) {
    Directory.CreateDirectory(dir);
    using (Form f = new Form()) {
      Gl.Create(f.Handle); Renderer r = new Renderer(); r.SetSize(1920, 1080); Target o = new Target(1920, 1080, false);
      double[] at = { 6, 14.46, 20, 21.03, 21.1, 22, 43 }; string[] name = { "1_calm", "2_groove_kick", "3_buildup", "4_drop_0.03s", "5_drop_0.1s", "6_drop_1s", "7_breakdown" };
      Synth s = new Synth(); Director d = new Director(); Look l = new Look(); AudioFrame a = new AudioFrame(); int k = 0; bool flashed = false;
      for (int i = 1; k < at.Length; i++) {
        s.Step(1 / 60f, ref a); d.Update(a, 1 / 60f, l);
        if (i / 60.0 > at[k] - 2) r.RenderScene(l, 1 / 60f); // only the frames that can still be seen in the trail
        if (!flashed && i / 60.0 > 8 && l.Flash > 0.7f) { flashed = true; for (int m = 0; m < 3; m++) r.RenderScene(l, 1 / 60f); r.RenderFinal(o.Fbo, o.W, o.H); Renderer.SavePng(o, Path.Combine(dir, "beat_flash.png")); }
        if (i / 60.0 < at[k] - 0.001) continue;
        r.RenderFinal(o.Fbo, o.W, o.H); Renderer.SavePng(o, Path.Combine(dir, name[k] + ".png"));
        if (k == 5) for (int v = 0; v < 23; v++) { // the hall, the long shot and three crowds, in thin air and in full fog, then the other far places, with their cost on this graphics card
          float gpu = 0; int c = v % 5; l.Cut = c == 0 ? 0 : c == 1 ? 2 : 1; l.Type = Math.Max(0, c - 2); l.Fog = v < 5 ? 0.1f : 1f; if (v > 9) { l.Cut = 3; l.Fog = 0.5f; l.Angle = new float[] { 1, 2, -2, 3, 6, -6, 4, 7, 8, 9, 10, 11, 12 }[v - 10]; } l.White = l.Red = l.Blue = l.Sat = 0; l.CutSeed = 14; l.Zoom = 1.03f; l.MoveX = l.MoveY = l.Spin = l.Motion = 0;
          for (int m = 0; m < 120; m++) { l.Time += 1 / 60f; l.ShakeX = l.ShakeY = 0; r.BeginFrame(); r.RenderScene(l, 1 / 60f); r.RenderFinal(o.Fbo, o.W, o.H); r.EndFrame(); if (m >= 60) gpu += r.GpuMs / 60; }
          Renderer.SavePng(o, Path.Combine(dir, "angle" + v + ".png")); Log.Write("angle " + v + " gpu ms " + gpu.ToString("0.00"));
          if (v > 16) for (int q = 0; q < 3; q++) { // the newer places again in quiet light: a slow swell from behind, one from the roof and a side, and nearly dark
            Look n = new Look(); n.Time = l.Time; n.CutSeed = 14; n.Angle = l.Angle; n.Cut = 3; n.Fog = 0.4f; n.Haze = 0.45f; n.Energy = 0.4f; n.ClothPhase = l.ClothPhase; n.Slow = 1; n.StreakSeed = 3; n.CrowdLift = 0.2f; n.Grain = 0.4f; n.Zoom = 1.03f; n.Seed = 0.3f; n.Calm = q == 2 ? 1 : 0.3f; n.Wash = q == 2 ? 0.03f : 0.13f; n.Beams = q == 2 ? 0.08f : 0.18f; n.Blur = 0.06f;
            if (q == 0) { n.Back = 0.6f; n.Stage = 0.35f; n.Flash = 0.45f; } if (q == 1) { n.Top = 0.6f; n.Left = 0.5f; n.Flash = 0.35f; }
            for (int m = 0; m < 60; m++) { n.Time += 1 / 60f; r.RenderScene(n, 1 / 60f); } r.RenderFinal(o.Fbo, o.W, o.H); Renderer.SavePng(o, Path.Combine(dir, "angle" + v + "_" + "abc"[q] + ".png"));
          }
        }
        Log.Write("shot " + name[k++] + " calm " + l.Calm.ToString("0.00") + " drop " + l.Drop.ToString("0.00") + " flash " + l.Flash.ToString("0.00") + " glerror " + Gl.glGetError());
      }
    }
  }
}

/// Scripted 44 s track at 128 BPM: calm, groove from 8 s, build-up from 16 s, drop at 21 s, breakdown from 31 s.
public sealed class Synth {
  double t; int beat = -1, half = -1; bool dropped; float sinceDrop = 999, sinceKick = 9;
  public void Step(float dt, ref AudioFrame a) {
    t += dt; if (t >= 44) { t -= 44; beat = half = -1; dropped = false; }
    sinceDrop += dt; sinceKick += dt;
    bool groove = t >= 8 && t < 16, build = t >= 16 && t < 21, drop = t >= 21 && t < 31, beats = groove || drop || (build && t < 19);
    double b = (t - 21) * 128 / 60 + 1000; int n = (int)Math.Floor(b); float ph = (float)(b - n), up = build ? (float)(t - 16) / 5 : 0; // the drop is on a beat
    if (drop && !dropped) { dropped = true; a.DropCount++; a.DropPower = 0.95f; sinceDrop = 0; }
    if (n != beat) { beat = n; if (beats) { a.KickCount++; a.KickStrength = drop ? 1f : 0.75f; sinceKick = 0; } if (drop && (n & 1) == 1) a.SnareCount++; }
    int h = (int)Math.Floor(b * (up > 0.7f ? 4 : 2)); if (h != half) { half = h; if (build) a.SnareCount++; }
    float env = (float)Math.Exp(-sinceKick * 9), hats = (float)Math.Exp(-(b * 2 % 1) * 4);
    a.Sub = beats ? env * (drop ? 1f : 0.7f) : 0.02f; a.Bass = beats ? 0.25f + 0.6f * env : 0.08f;
    a.Mid = drop ? 0.8f : groove ? 0.5f : 0.3f + 0.4f * up; a.High = drop ? 0.8f : groove ? 0.4f : 0.15f + 0.7f * up; a.Hat = beats || build ? hats : 0.05f;
    a.Level = drop ? 0.95f : groove ? 0.6f : 0.3f + 0.4f * up; a.Energy = drop ? 0.95f : groove ? 0.55f : build ? 0.6f : 0.15f;
    a.Bpm = 128; a.BeatPhase = ph; a.BeatIndex = n; a.BeatConfidence = beats || build ? 0.9f : 0.2f;
    a.BuildUp = up; a.DropAge = sinceDrop; a.Breakdown = t >= 31; a.Silent = false;
  }
}

/// Feeds a wav file (16/24/32-bit PCM or float) to the engine in real time, looping, without playing it.
static class Wav {
  public static void Play(string path, Beats e, Mood mood, Sustain sustain, Spectrum spec, Func<bool> go) {
    using (BinaryReader r = new BinaryReader(File.OpenRead(path))) {
      int ch = 2, sr = 44100, bits = 16; bool flt = false; long data = 0, size = 0; r.ReadBytes(12);
      while (size == 0) {
        uint id = r.ReadUInt32(); uint len = r.ReadUInt32(); long at = r.BaseStream.Position;
        if (id == 0x20746D66) { int tag = r.ReadUInt16(); ch = r.ReadUInt16(); sr = r.ReadInt32(); r.ReadBytes(6); bits = r.ReadUInt16(); if (tag == 0xFFFE) { r.ReadBytes(8); tag = r.ReadUInt16(); } flt = tag == 3; }
        if (id == 0x61746164) { data = at; size = Math.Min(len, r.BaseStream.Length - at); } else r.BaseStream.Position = at + len + (len & 1);
      }
      int step = bits / 8, n = sr / 100, chunk = n * ch * step; byte[] b = new byte[chunk]; float[] m = new float[n];
      if (size < chunk) throw new Exception("wav file is too short");
      Stopwatch w = Stopwatch.StartNew(); long pos = 0; r.BaseStream.Position = data;
      for (long k = 1; go(); k++) {
        if (pos + chunk > size) { pos = 0; r.BaseStream.Position = data; }
        r.Read(b, 0, chunk); pos += chunk;
        for (int i = 0, p = 0; i < n; i++) {
          float v = 0;
          for (int c = 0; c < ch; c++, p += step)
            v += flt ? BitConverter.ToSingle(b, p) : step == 2 ? BitConverter.ToInt16(b, p) / 32768f : step == 3 ? (b[p] << 8 | b[p + 1] << 16 | b[p + 2] << 24) / 2147483648f : BitConverter.ToInt32(b, p) / 2147483648f;
          m[i] = v / ch;
        }
        e.Push(m, n, sr); mood.Push(m, n, sr); sustain.Push(m, n, sr); spec.Push(m, n, sr);
        int ms = (int)(k * 10 - w.ElapsedMilliseconds); if (ms > 0) Thread.Sleep(ms);
      }
    }
  }
}

static class Program {
  static string Arg(string[] a, string name) { int i = Array.IndexOf(a, name); return i < 0 ? null : i + 1 < a.Length ? a[i + 1] : ""; }
  [STAThread] static int Main(string[] args) {
    AppDomain.CurrentDomain.UnhandledException += delegate(object o, UnhandledExceptionEventArgs e) { Log.Write("fatal: " + e.ExceptionObject); };
    string shots = Arg(args, "--shots"), bench = Arg(args, "--bench"), wav = Arg(args, "--wav"), look = Arg(args, "--theme"), panels = Arg(args, "--panels");
    try {
      Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal; // Rekordbox always wins
      Win.timeBeginPeriod(1); Application.EnableVisualStyles();
      Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException); // log it, keep the show running
      Application.ThreadException += delegate(object o, ThreadExceptionEventArgs e) { Log.Write("ui: " + e.Exception); };
      if (Array.IndexOf(args, "--send") >= 0) return SendMode.Run(args);   // no lights, no full screen: only the sender
      if (panels != null) return Sheet.Panels(panels == "" ? "panels" : panels);
      if (Arg(args, "--looks") != null) return Sheet.Looks(Arg(args, "--looks"));
      if (Array.IndexOf(args, "--film") >= 0) return Film.Make(args, look);
      if (shots != null && look != null) return Sheet.Make(shots == "" ? "shots" : shots, look);
      if (shots != null) { MainForm.Shots(shots == "" ? "shots" : shots); return 0; }
      double secs = 0; if (bench != null && !double.TryParse(bench, NumberStyles.Float, CultureInfo.InvariantCulture, out secs)) secs = 10;
      Settings st = Settings.Load(); if (look != null) st.Theme = look; Application.Run(new MainForm(st, secs, wav)); return 0;
    } catch (Exception ex) {
      Log.Write("fatal: " + ex); if (shots == null && bench == null && panels == null && Array.IndexOf(args, "--hidden") < 0) MessageBox.Show(ex.Message, RaveSpeakers.Ui.App + " could not start"); return 1;
    }
  }
}
}
