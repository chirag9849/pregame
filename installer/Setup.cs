// Pregame-Setup.exe and Uninstall-Pregame.exe: one small window. With a pack inside (PregamePack.zip) it installs or updates,
// without one it removes. The scripts do the work; this runs them hidden and shows what they said. build_pack.py compiles it.
//   -Silent             no window, the exit code says how it went; other switches go on to the script
//   --picture <folder>  draws every page into PNG files at 100% and 150%; no window is shown
// Any other word is refused with exit code 2, so a mistyped switch never opens the window that installs or removes.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using RaveSpeakers;

// What one run of a script came to.
sealed class Outcome { public int Code = 1, Windows; public string Why = ""; public readonly List<string> Notes = new List<string>(); }

static class Setup {
  const string Uninstall = "HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\";

  [STAThread]
  static int Main(string[] args) {
    bool removing = Assembly.GetExecutingAssembly().GetManifestResourceInfo("pack.zip") == null;
    if (args.Length == 2 && args[0] == "--picture") return SetupWindow.Pictures(args[1]);
    string folder = null;                                       // of the install being removed
    int parent = 0;
    if (removing && args.Length >= 3 && args[0] == "--from" && int.TryParse(args[2], out parent)) {      // the copy in Temp
      folder = args[1];
      string[] rest = new string[args.Length - 3];
      Array.Copy(args, 3, rest, 0, rest.Length);
      args = rest;
    }
    if (!Known(removing, args)) return 2;
    bool silent = Array.Exists(args, IsSilent);
    if (removing) {
      if (folder == null) return GoOnFromTemp(args, silent);
      try { Process.GetProcessById(parent).WaitForExit(10000); } catch (Exception) { }      // already gone
    }
    if (silent) return Work(folder, args, delegate { }).Code;
    bool first;
    using (Mutex one = new Mutex(true, "Local\\PregameSetup", out first)) {
      string title = removing ? "Remove " + Ui.App : Ui.App + " Setup";
      if (!first) { SetForegroundWindow(FindWindow(null, title)); return 0; }
      Application.EnableVisualStyles();
      SetupWindow window = new SetupWindow(title, folder, args);
      window.Start(removing, !removing && File.Exists(Path.Combine(InstallFolder(), "RaveScreen.exe")));
      Application.Run(window);
      return window.Code;
    }
  }

  static bool IsSilent(string a) { return a.Equals("-Silent", StringComparison.OrdinalIgnoreCase); }

  // The switches: -Silent, and while installing -NoDesktopIcon and -Target <folder>.
  static bool Known(bool removing, string[] args) {
    for (int i = 0; i < args.Length; i++) {
      if (IsSilent(args[i])) continue;
      if (!removing && args[i].Equals("-NoDesktopIcon", StringComparison.OrdinalIgnoreCase)) continue;
      if (!removing && args[i].Equals("-Target", StringComparison.OrdinalIgnoreCase) && ++i < args.Length) continue;
      return false;
    }
    return true;
  }

  // The uninstaller deletes its own folder, so a copy in Temp does the work and this one ends.
  static int GoOnFromTemp(string[] args, bool silent) {
    try {
      // shortcut: the copy stays in Temp, for Windows' own cleaning; delete it on the next start if it ever bothers
      string copy = Path.Combine(Path.GetTempPath(), "Pregame-uninstall-" + Guid.NewGuid().ToString("N") + ".exe");
      File.Copy(Application.ExecutablePath, copy);
      string line = "--from " + Quote(Path.GetDirectoryName(Application.ExecutablePath)) + " " + Process.GetCurrentProcess().Id;
      foreach (string a in args) line += " " + Quote(a);
      ProcessStartInfo i = new ProcessStartInfo(copy, line);
      i.UseShellExecute = false;
      i.WorkingDirectory = Path.GetTempPath();
      Process.Start(i);
      return 0;
    } catch (Exception e) {
      if (!silent) MessageBox.Show(Ui.App + " was not removed. " + e.Message, Ui.App);
      return 1;
    }
  }

  // Installs (folder is null) or removes, with no questions. 'bar' gets 0 to 100.
  public static Outcome Work(string folder, string[] args, Action<int> bar) {
    Outcome o = new Outcome();
    string temp = null;
    try {
      List<string> more = new List<string>(args);
      more.RemoveAll(IsSilent);
      more.Add("-Silent");
      string script;
      if (folder == null) {
        temp = Path.Combine(Path.GetTempPath(), "RaveScreen-setup-" + Guid.NewGuid().ToString("N"));
        bar(5);
        using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("pack.zip"))
        using (ZipArchive z = new ZipArchive(s)) z.ExtractToDirectory(temp);
        script = Path.Combine(temp, "PregamePack\\Install-RaveScreen.ps1");
        bar(30);
      } else {
        script = Path.Combine(folder, "Uninstall-RaveScreen.ps1");
        more.InsertRange(0, new[] { "-Target", folder });
      }
      Run(o, script, more, delegate(int percent) { bar(folder == null ? 30 + percent * 7 / 10 : percent); });
    }
    catch (InvalidDataException) { o.Why = "damaged"; }
    catch (System.ComponentModel.Win32Exception) { o.Why = ""; }       // Windows would not start PowerShell
    catch (Exception e) { o.Why = e.Message; o.Windows = Marshal.GetHRForException(e) & 0xFFFF; }
    finally { if (temp != null) try { Directory.Delete(temp, true); } catch (Exception) { } }
    return o;
  }

  static void Run(Outcome o, string script, List<string> args, Action<int> bar) {
    string line = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File " + Quote(script);
    foreach (string a in args) line += " " + Quote(a);
    ProcessStartInfo i = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "WindowsPowerShell\\v1.0\\powershell.exe"), line);
    i.UseShellExecute = false;
    i.CreateNoWindow = true;
    i.RedirectStandardOutput = true;
    i.StandardOutputEncoding = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage);
    i.WorkingDirectory = Path.GetTempPath();
    using (Process p = Process.Start(i)) {
      for (string s; (s = p.StandardOutput.ReadLine()) != null; ) {
        s = s.Trim();
        int n, colon = s.IndexOf(": ", StringComparison.Ordinal);
        if (s.StartsWith("PROGRESS ") && int.TryParse(s.Substring(9), out n)) bar(n);
        else if (s.StartsWith("CODE ") && int.TryParse(s.Substring(5), out n)) o.Windows = n;
        else if (s.StartsWith("NOTE: ")) o.Notes.Add(s.Substring(6));
        else if (colon > 0 && (s.StartsWith("Pregame is NOT installed") || s.StartsWith("Pregame was not removed"))) o.Why = s.Substring(colon + 2);
      }
      p.WaitForExit();
      o.Code = p.ExitCode;
    }
  }

  // Why it stopped, as one sentence and what to do about it.
  public static string[] Explain(bool removing, Outcome o) {
    string why = o.Why;
    if (why.Contains("RaveSpeakers is still running")) return new[] { Ui.App + " is still open.", "Close its window, then press Try again." };
    if (why.Contains("is running") || why.Contains("is still running")) return new[] { Ui.App + " is running.", "Close the lights, then press Try again." };
    if (why.Contains("equalizer is still inside")) return new[] { "The sound equalizer is still in Windows, so nothing was removed.", "Press Try again, and answer Yes when Windows asks." };
    if (why.Contains("damaged")) return new[] { "The download is damaged.", "Download " + Ui.App + "-Setup.exe again and open the new one." };
    if (why.Contains("64-bit")) return new[] { Ui.App + " needs a 64-bit Windows.", "It cannot be installed on this PC." };
    if (o.Windows == 112 || o.Windows == 39) return new[] { "This PC's disk is full.", "Free some space, then press Try again." };
    if (why == "") return new[] { "This PC does not allow " + Ui.App + (removing ? " to be removed." : " to be installed."), "If it is a work or school PC, ask the person who looks after it." };
    return new[] { Ui.App + (removing ? " was not removed." : " was not installed."), why.Contains("Try again") ? why : why.TrimEnd('.') + ". Restart the PC, then press Try again." };
  }

  public static string InstallFolder() {
    string had = Registry.GetValue(Uninstall + "RaveScreen", "InstallLocation", null) as string;
    if (!string.IsNullOrEmpty(had) && File.Exists(Path.Combine(had, "RaveScreen.exe"))) return had;
    string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    string now = Path.Combine(local, "Pregame"), before = Path.Combine(local, "RaveScreen");      // before: up to 2.x
    return File.Exists(Path.Combine(now, "RaveScreen.exe")) || !File.Exists(Path.Combine(before, "RaveScreen.exe")) ? now : before;
  }

  // Removing the equalizer needs an administrator; a RaveSpeakers installed on its own keeps it.
  public static bool WindowsWillAsk() {
    string files = Environment.GetEnvironmentVariable("ProgramW6432");
    return files != null && (File.Exists(Path.Combine(files, "Pregame\\RaveEq.dll")) || File.Exists(Path.Combine(files, "RaveScreen\\RaveEq.dll")))
      && Registry.GetValue(Uninstall + "RaveSpeakers", "DisplayName", null) == null;
  }

  // A backslash just before the closing quote would be read as part of the text, so those are doubled.
  static string Quote(string a) { int n = a.Length - a.TrimEnd('\\').Length; return "\"" + a + new string('\\', n) + "\""; }

  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string title);
  [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
}

// A button and a tick in the look of the app. Real ones underneath, so Enter, Space, Tab and screen readers work.
sealed class Push : Button {
  public bool Main;
  bool hover;
  protected override void OnMouseEnter(EventArgs e) { hover = true; base.OnMouseEnter(e); }
  protected override void OnMouseLeave(EventArgs e) { hover = false; base.OnMouseLeave(e); }
  protected override void OnPaint(PaintEventArgs e) { Ui.Begin(e.Graphics); Draw(e.Graphics, ClientRectangle, Focused && ShowFocusCues); }

  public void Draw(Graphics g, Rectangle r, bool marked) {
    g.FillRectangle(Main ? (hover ? Ui.White : Ui.Paper) : Ui.Black, r);
    g.TranslateTransform(r.X, r.Y);
    if (marked) Ui.Frame(g, Ui.Red, Ui.S(4), r.Width, r.Height);
    else if (!Main) Ui.Frame(g, hover ? Ui.White : Ui.Grey, Ui.S(2), r.Width, r.Height);
    float size = Ui.F(17);
    Ui.Write(g, Text, Cut.Bold, size, Main ? Ui.Black : Ui.White, (r.Width - Ui.Width(Text, Cut.Bold, size)) / 2, r.Height / 2f);
    g.TranslateTransform(-r.X, -r.Y);
  }
}

sealed class Tick : CheckBox {
  protected override void OnPaint(PaintEventArgs e) { Ui.Begin(e.Graphics); Draw(e.Graphics, ClientRectangle, Focused && ShowFocusCues); }

  public void Draw(Graphics g, Rectangle r, bool marked) {
    g.FillRectangle(Ui.Black, r);
    g.TranslateTransform(r.X, r.Y);
    int side = Ui.S(20), top = (r.Height - side) / 2, edge = Ui.S(5);
    if (Checked) {
      g.FillRectangle(Ui.Paper, 0, top, side, side);
      using (Pen pen = new Pen(Ui.Black, Ui.F(3)))
        g.DrawLines(pen, new[] { new PointF(edge, top + side / 2f), new PointF(side * 0.42f, top + side - edge), new PointF(side - edge * 0.8f, top + edge) });
    }
    g.TranslateTransform(0, top);
    Ui.Frame(g, marked ? Ui.Red : Checked ? Ui.Paper : Ui.Grey, Ui.S(2), side, side);
    g.TranslateTransform(0, -top);
    Ui.Write(g, Text, Cut.Text, Ui.F(16), Ui.White, side + Ui.S(12), r.Height / 2f);
    g.TranslateTransform(-r.X, -r.Y);
  }
}

sealed class SetupWindow : Form {
  enum Page { First, Update, Working, Ready, Remove, Removed, Stopped }

  struct Line { public string Text; public Cut Cut; public float Size, Middle; public Brush Ink; }

  readonly string folder;                  // of the install being removed; null while installing
  readonly string[] args;
  readonly Push main = new Push { Main = true }, other = new Push();
  readonly Tick tick = new Tick { Checked = true };      // the desktop icon, or while removing the Google sign-in
  readonly List<Line> lines = new List<Line>();
  readonly Image logo;
  Page page;
  string head, body;
  List<string> notes;
  int percent, y;
  public int Code;

  public SetupWindow(string title, string folder, string[] args) {
    this.folder = folder;
    this.args = args;
    Text = title;
    BackColor = Color.Black;
    FormBorderStyle = FormBorderStyle.FixedSingle;
    MaximizeBox = false;
    StartPosition = FormStartPosition.CenterScreen;
    AutoScaleMode = AutoScaleMode.None;
    DoubleBuffered = true;
    Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
    using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png")) logo = new Bitmap(Image.FromStream(s));
    main.TabIndex = 0;
    other.TabIndex = 1;
    tick.TabIndex = 2;
    Controls.AddRange(new Control[] { tick, main, other });
    AcceptButton = main;
    main.Click += delegate { Press(); };
    other.Click += delegate { Close(); };
  }

  public void Start(bool removing, bool update) {
    if (removing) Turn(Page.Remove, "Remove " + Ui.App + "?", "Its settings go too. Files you added stay."
      + (Setup.WindowsWillAsk() ? " Windows will ask for permission once." : ""));
    else if (update) Turn(Page.Update, "Update to " + Label() + ". Your settings stay.", "");
    else Turn(Page.First, "Lights and speakers for your party.", "No administrator password needed.");
  }

  static string Label() {
    AssemblyInformationalVersionAttribute v = (AssemblyInformationalVersionAttribute)Attribute.GetCustomAttribute(
      Assembly.GetExecutingAssembly(), typeof(AssemblyInformationalVersionAttribute));
    return v == null ? "this version" : v.InformationalVersion;
  }

  // ---- one page: words, then at most the tick or the bar, then the buttons

  void Turn(Page to, string headline, string under, List<string> more = null) {
    page = to;
    head = headline;
    body = under;
    notes = more;
    lines.Clear();
    int width = Ui.S(480), room = width - Ui.S(64);
    y = Ui.S(120);
    Say(head, Cut.Bold, Ui.F(20), Ui.White, Ui.S(28), room);
    if (body != "") { y += Ui.S(6); Say(body, Cut.Text, Ui.F(16), Ui.Grey, Ui.S(24), room); }
    if (notes != null) foreach (string note in notes) { y += Ui.S(10); Say(note, Cut.Narrow, Ui.F(15), Ui.White, Ui.S(21), room); }
    bool ticked = to == Page.First || to == Page.Remove;
    tick.Text = to == Page.Remove ? "Also sign out of Google Drive" : "Put an icon on the Desktop";
    if (ticked) { tick.SetBounds(Ui.S(32), y + Ui.S(16), room, Ui.S(32)); y += Ui.S(48); }
    if (to == Page.Working) y += Ui.S(34);
    y += Ui.S(28);

    main.Text = to == Page.First ? "Install" : to == Page.Update ? "Update" : to == Page.Ready ? "Open " + Ui.App
      : to == Page.Remove ? "Remove" : to == Page.Removed ? "Close" : to == Page.Stopped ? "Try again" : "";
    other.Text = to == Page.Ready || to == Page.Stopped ? "Close" : to == Page.Remove ? "Keep it" : "";
    int right = width - Ui.S(32), tall = Ui.S(44);
    foreach (Push b in new[] { main, other }) {
      int wide = Math.Max(Ui.S(120), (int)Ui.Width(b.Text, Cut.Bold, Ui.F(17)) + Ui.S(48));
      b.SetBounds(right - wide, y, wide, tall);
      right -= wide + Ui.S(12);
      b.Visible = b.Text != "";
      b.Invalidate();
    }
    tick.Visible = ticked;
    ClientSize = new Size(width, to == Page.Working ? y : y + tall + Ui.S(28));
    if (IsHandleCreated && main.Text != "") main.Focus();
    Invalidate();
  }

  void Say(string text, Cut cut, float size, Brush ink, int step, int room) {
    foreach (string l in Ui.Wrap(text, cut, size, room, 6)) {
      Line line = new Line { Text = l, Cut = cut, Size = size, Ink = ink, Middle = y + step / 2f };
      lines.Add(line);
      y += step;
    }
  }

  void Draw(Graphics g) {
    Ui.Begin(g);
    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
    g.DrawImage(logo, Ui.S(32), Ui.S(32), Ui.S(64), Ui.S(64));
    Ui.Write(g, Ui.App, Cut.Expanded, Ui.F(34), Ui.White, Ui.S(116), Ui.S(64));
    foreach (Line l in lines) Ui.Write(g, l.Text, l.Cut, l.Size, l.Ink, Ui.S(32), l.Middle);
    if (page != Page.Working) return;
    int wide = ClientSize.Width - Ui.S(64), top = y - Ui.S(52);
    g.FillRectangle(Ui.Rule, Ui.S(32), top, wide, Ui.S(8));
    g.FillRectangle(Ui.Paper, Ui.S(32), top, wide * percent / 100, Ui.S(8));
  }

  protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); Draw(e.Graphics); }

  // ---- what the buttons do

  void Press() {
    if (page == Page.Removed) { Close(); return; }
    if (page == Page.Ready) { Open(); return; }
    bool removing = folder != null;
    List<string> more = new List<string>(args);
    if (!tick.Checked) more.Add(removing ? "-KeepDrive" : "-NoDesktopIcon");      // an update ignores the second
    percent = 0;
    Turn(Page.Working, removing ? "Removing " + Ui.App + "..." : "Installing " + Ui.App + "...", "");
    Thread work = new Thread((ThreadStart)delegate {
      Outcome o = Setup.Work(folder, more.ToArray(), delegate(int p) { BeginInvoke((Action)delegate { percent = Math.Min(100, p); Invalidate(); }); });
      BeginInvoke((Action)delegate { Done(o); });
    });
    work.IsBackground = true;
    work.Start();
  }

  void Done(Outcome o) {
    Code = o.Code;
    if (o.Code != 0) { string[] why = Setup.Explain(folder != null, o); Turn(Page.Stopped, why[0], why[1]); }
    else if (folder != null) Turn(Page.Removed, Ui.App + " is removed.", "", o.Notes);
    else Turn(Page.Ready, Ui.App + " is ready.", "It is in the Start menu.", o.Notes);
  }

  void Open() {
    try {
      string speakers = Path.Combine(Setup.InstallFolder(), "speakers");
      ProcessStartInfo i = new ProcessStartInfo(Path.Combine(speakers, "RaveSpeakers.exe"));
      i.UseShellExecute = false;
      i.WorkingDirectory = speakers;
      Process.Start(i);
      Close();
    } catch (Exception) { Turn(Page.Ready, "Open " + Ui.App + " from the Start menu.", "It did not open from here."); }
  }

  protected override bool ProcessCmdKey(ref Message m, Keys key) {
    if (key == Keys.Escape) { Close(); return true; }
    return base.ProcessCmdKey(ref m, key);
  }

  // half done is worse than a short wait
  protected override void OnFormClosing(FormClosingEventArgs e) {
    if (page == Page.Working && e.CloseReason == CloseReason.UserClosing) e.Cancel = true;
    base.OnFormClosing(e);
  }

  // ---- sharp on any screen: sizes follow the DPI of the screen the window is on

  [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr window);
  [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int what, ref int value, int size);

  protected override void OnHandleCreated(EventArgs e) {
    base.OnHandleCreated(e);
    int dark = 1;
    try { DwmSetWindowAttribute(Handle, 20, ref dark, 4); } catch (Exception) { }
    try { Rescale((int)GetDpiForWindow(Handle)); } catch (EntryPointNotFoundException) { }      // an old Windows 10
  }

  protected override void WndProc(ref Message m) {
    if (m.Msg == 0x02E0) Rescale((int)(m.WParam.ToInt64() & 0xFFFF));      // WM_DPICHANGED
    base.WndProc(ref m);
  }

  void Rescale(int dpi) {
    if (dpi <= 0 || dpi == Ui.Dpi) return;
    Ui.SetDpi(dpi);
    Turn(page, head, body, notes);
  }

  // the size may have changed for the screen's DPI, so it is centred once more
  protected override void OnLoad(EventArgs e) { base.OnLoad(e); CenterToScreen(); }

  // ---- /picture

  public static int Pictures(string to) {
    Directory.CreateDirectory(to);
    Outcome running = new Outcome { Why = "Pregame is running. Close it, then run this again." }, open = new Outcome { Why = "RaveSpeakers is still running." },
      damaged = new Outcome { Why = "damaged" }, full = new Outcome { Windows = 112, Why = "There is not enough space on the disk." }, blocked = new Outcome(),
      odd = new Outcome { Why = "Access to the path 'RaveScreen\\shaders\\themes\\a-look-with-a-long-name\\scene.frag' is denied." },
      equalizer = new Outcome { Why = "the sound equalizer is still inside Windows" };
    List<string> old = new List<string> { "The speakers need Windows 10 version 2004 or newer, so they will not work on this PC. The lights will." };
    List<string> left = new List<string> { "The sound equalizer is out. Restart the PC to finish that.", "Files that are not Pregame's own were left in its folder." };
    foreach (int dpi in new[] { 96, 144 }) {
      Ui.SetDpi(dpi);
      using (SetupWindow w = new SetupWindow(Ui.App, null, new string[0])) {
        int count = 0;
        Action<string> shot = delegate(string name) {
          using (Bitmap b = new Bitmap(w.ClientSize.Width, w.ClientSize.Height))
          using (Graphics g = Graphics.FromImage(b)) {
            g.Clear(Color.Black);
            w.Draw(g);
            if (w.page == Page.First || w.page == Page.Remove) w.tick.Draw(g, w.tick.Bounds, false);
            foreach (Push p in new[] { w.main, w.other }) if (p.Text != "") p.Draw(g, p.Bounds, false);
            b.Save(Path.Combine(to, (dpi * 100 / 96) + "-" + (++count).ToString("00") + "-" + name + ".png"));
          }
        };
        w.Turn(Page.First, "Lights and speakers for your party.", "No administrator password needed."); shot("first");
        w.Turn(Page.Update, "Update to " + Label() + ". Your settings stay.", ""); shot("update");
        w.percent = 55; w.Turn(Page.Working, "Installing " + Ui.App + "...", ""); shot("working");
        w.Turn(Page.Ready, Ui.App + " is ready.", "It is in the Start menu.", old); shot("ready");
        foreach (Outcome o in new[] { running, open, damaged, full, blocked, odd }) {
          string[] why = Setup.Explain(false, o);
          w.Turn(Page.Stopped, why[0], why[1]); shot("stopped");
        }
        w.Turn(Page.Remove, "Remove " + Ui.App + "?", "Its settings go too. Files you added stay. Windows will ask for permission once."); shot("remove");
        w.Turn(Page.Removed, Ui.App + " is removed.", "", left); shot("removed");
        string[] no = Setup.Explain(true, equalizer);
        w.Turn(Page.Stopped, no[0], no[1]); shot("stopped-remove");
      }
    }
    return 0;
  }
}
