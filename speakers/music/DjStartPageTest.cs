// The DJ start screen off screen on a made-up computer: what it says in each state, what a press does, and pictures of each into the
// folder of the exe. Nothing real is closed, started or changed: every way DjStart touches the computer is replaced. One line per check;
// returns the number of failures. Run from the project folder (the fonts are read from there). Compile with all *.cs, /main:DjStartPageTest,
// and music\DjStart, DjStartPage, MusicPage, Music, Library, Prefs.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using RaveSpeakers;

static class DjStartPageTest
{
    sealed class Quiet : Form      // never on his screen, never in front
    {
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= 0x08000080; return p; } }
    }

    static int fails, asked, powered;
    static Quiet form;
    static DjStartPage page;
    static DjStart dj;
    static bool isLaptop;
    static string shots, plan;
    static List<DjProc> open;
    static readonly ManualResetEvent go = new ManualResetEvent(true);
    const string Mine = "381b4222-f694-41f0-9685-ff5b260df2ee";

    static void Check(bool ok, string text)
    {
        if (!ok) fails++;
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + text);
    }

    static DjProc Proc(string name) { return new DjProc { Id = name.GetHashCode(), Name = name, Window = true, Path = @"X:\example\apps\" + name + ".exe" }; }

    static void Fake()
    {
        DjStart.CloseWait = DjStart.RekordboxWait = 200;
        DjStart.Running = names => { lock (open) return open.Where(p => names.Contains(p.Name, StringComparer.OrdinalIgnoreCase)).ToList(); };
        DjStart.Titled = () => { lock (open) return open.Select(p => p.Name).ToArray(); };
        DjStart.About = path => new[] { "", path.Contains("chrome") ? "Google Chrome" : "" };
        DjStart.OpenWindows = id => new IntPtr[0];
        // Wispr Flow takes no notice of being asked, so it is ended; asked counts the others
        DjStart.Ask = p => { if (p.Name == DjStart.Flow) return; asked++; lock (open) open.RemoveAll(o => o.Name == p.Name); };
        DjStart.End = p => { lock (open) open.RemoveAll(o => o.Name == p.Name); };
        DjStart.Start = (path, args) =>
        {
            lock (open)
                if (args == "/shutdown") open.RemoveAll(o => o.Name == "OneDrive");
                else open.Add(Proc(Path.GetFileNameWithoutExtension(path)));
        };
        DjStart.Power = line =>
        {
            go.WaitOne();
            string[] a = line.Split(' ');
            if (a[0] == "/getactivescheme") return "Power Scheme GUID: " + plan + "  (" + (plan == Mine ? "Balanced" : "Pregame DJ") + ")";
            if (a[0] == "/setactive") { plan = a[1]; powered++; }
            return "";
        };
        DjStart.Rekordbox = () => new[] { @"X:\example\rb\rekordbox.exe", "7.2.14" };
        DjStart.Charger = () => false;
        DjStart.FreeMemory = () => 9L << 30;
        DjStart.FreeDisk = () => 120L << 30;
        DjStart.Controller = () => { throw new IOException(); };
        DjStart.Sound = () => true;
        DjStart.Mode = () => "00000000-0000-0000-0000-000000000000";
        DjStart.Uses = name => name == "chrome" ? 1536L << 20 : 200L << 20;
        DjStart.RekordboxSettings = () => "<VALUE name=\"AudioBufferSize\" val=\"256\"/><VALUE name=\"StemWaveformDisplay\" val=\"0\"/>"
            + "<VALUE name=\"trackAnalysisProcessMode\" val=\"2\"/>";
        DjStart.Speakers = rekordboxOpen => new List<string> { "Sound Slick IV is connected anew." };
    }

    static void Pump(int ms = 150)
    {
        for (DateTime end = DateTime.Now.AddMilliseconds(ms); DateTime.Now < end; Thread.Sleep(5)) Application.DoEvents();
    }

    static IEnumerable<Control> All() { return page.Controls.Cast<Control>(); }
    static Control Find(string words) { return All().FirstOrDefault(c => c.Visible && (c.Text == words || c.AccessibleName == words)); }
    static void Press(string words) { Find(words).AccessibilityObject.DoDefaultAction(); Pump(10); }
    static bool Reads(string part) { return All().Any(c => c.Visible && c is DjLine && c.AccessibleName.Contains(part)); }
    static Switch Toggle { get { return All().OfType<Switch>().First(); } }
    static void Until(string state) { for (int i = 0; i < 200 && page.State != state; i++) Pump(20); Pump(200); }

    static void Open()
    {
        if (form != null) form.Dispose();
        Ui.SetDpi(96);
        form = new Quiet { StartPosition = FormStartPosition.Manual, Location = new Point(-12000, -12000), FormBorderStyle = FormBorderStyle.None, ClientSize = new Size(1920, 1080), ShowInTaskbar = false };
        page = new DjStartPage(dj, () => isLaptop, v => isLaptop = v) { Size = new Size(1920, 1080) };
        form.Controls.Add(page);
        form.Show();
        page.Start();
        Pump(300);
    }

    static void Resize(int w, int h, int dpi)
    {
        Ui.SetDpi(dpi);
        page.Size = new Size(w, h);
        page.PerformLayout();
        foreach (Control c in All()) c.Invalidate();
    }

    // h 0: as long as all of it. name null: only the checks.
    static void Save(string state, string name, int w, int h, int dpi)
    {
        Resize(w, h == 0 ? 420 * dpi / 96 : h, dpi);
        if (h == 0) Resize(w, Math.Max(page.Height, page.DisplayRectangle.Height), dpi);
        string bad = "";
        List<Control> seen = All().Where(c => c.Visible).ToList();
        foreach (Control c in seen)
        {
            if (c.Left < 0 || c.Right > page.ClientSize.Width) bad += " outside:" + c.Text;
            if (c is Pressable && c.Height < Ui.S(44)) bad += " low:" + c.Text;
            if (string.IsNullOrEmpty(c.AccessibleName)) bad += " unnamed:" + c.GetType().Name;
            foreach (Control d in seen) if (c != d && c.Bounds.IntersectsWith(d.Bounds)) bad += " over:" + c.Text + "+" + d.Text;
        }
        if (page.HorizontalScroll.Visible) bad += " sideways";
        if (bad != "") Check(false, state + " " + w + " at " + dpi + bad);
        if (name == null) return;
        using (Bitmap b = new Bitmap(page.Width, page.Height))
        {
            page.DrawToBitmap(b, new Rectangle(Point.Empty, page.Size));
            b.Save(Path.Combine(shots, state + "-" + name + ".png"), ImageFormat.Png);
        }
    }

    static void Shot(string state)
    {
        Save(state, "1920-100", 1920, 1080, 96);
        Save(state, "1920-150", 1920, 1080, 144);
        Save(state, "390-100", 390, 0, 96);
        Save(state, "390-150", 585, 0, 144);
        Save(state, null, 360, 420, 96);
        Save(state, null, 1200, 760, 96);
        Resize(1920, 1080, 96);
    }

    [STAThread]
    static int Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        WindowsFormsSynchronizationContext.AutoInstall = false;      // as under Application.Run: every answer comes back on this thread
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        shots = AppDomain.CurrentDomain.BaseDirectory;
        string made = Directory.CreateDirectory(Path.Combine(shots, "made-up", Guid.NewGuid().ToString("N"))).FullName;
        DjStartPage.Memory = Path.Combine(made, "dj-programs.txt");
        dj = new DjStart(made);
        plan = Mine;
        open = new List<DjProc> { Proc(DjStart.Flow), Proc("OneDrive"), Proc("ms-teams") };
        isLaptop = true;
        Fake();

        Open();
        Check(page.State == "Off" && Toggle.Visible && !Toggle.Checked, "off on a laptop: " + page.State);
        Check(Reads("Closes Wispr Flow, OneDrive and 3 more, sets the laptop to full power and opens rekordbox."), "says what happens");
        Check(Reads("Audio buffer 512. Not done") && Reads("Stem waveform off. Done") && Reads("Analysis: Power saving. Done"), "the one-time settings");
        Check(Find("PowerToys").AccessibilityObject.Value == "Ticked" && Find("Zoom").AccessibilityObject.Value == "Ticked"
            && Find("Brave").AccessibilityObject.Value == "Not ticked" && Find("Brave").AccessibleDescription == "Half-typed forms are lost Not open",
            "PowerToys and Zoom are ticked, a browser is not");
        Check(Reads("not plugged in. Not done") && Reads("Could not tell whether the controller is connected. Could not tell") && Reads("installed. Done"), "the check, in words");
        Check(Find("Teams").AccessibilityObject.Value == "Ticked" && !File.Exists(DjStartPage.Memory), "the defaults are ticked, nothing saved yet");
        Shot("1-off");
        Press("Teams");
        Check(Reads("Closes Wispr Flow, OneDrive and 2 more, sets")
            && File.ReadAllLines(DjStartPage.Memory).SequenceEqual(new[] { DjStart.Flow, "OneDrive", "PowerToys", "Zoom" }),
            "a tick taken out is saved");
        Open();
        Check(Find("Teams").AccessibilityObject.Value == "Not ticked", "and remembered");
        Press("Teams");

        lock (open) { open.Add(Proc("chrome")); open.Add(Proc("Player")); open.Add(Proc("rekordbox")); }
        Press("Check again");
        Pump(300);
        Control chrome = Find("Google Chrome");
        Check(chrome != null && chrome.AccessibilityObject.Value == "Not ticked" && chrome.AccessibleDescription == "Half-typed forms are lost Open now, 1.5 GB"
            && Find("Player").AccessibleDescription == "Open now, 200 MB" && Find("rekordbox") == null, "what else is open is offered, unticked, by what its file calls it; a browser warns");
        Check(Find("Teams").TabIndex < chrome.TabIndex && chrome.TabIndex < Find("It is my PC").TabIndex, "Tab goes through them in turn");
        Shot("7-programs");
        Press("Google Chrome");
        Check(Reads("Closes Wispr Flow, OneDrive and 4 more, sets") && File.ReadAllLines(DjStartPage.Memory).Contains("chrome"), "a ticked one is named and saved");
        Press("DJ start, on or off");
        Check(page.AccessibleName == "Close OneDrive (200 MB), Teams (200 MB) and Google Chrome (1.5 GB)? Half-typed forms are lost.",
            "each with its memory, and the browser's warning: " + page.AccessibleName);
        Shot("9-close-browser");
        page.Stop();
        Check(!dj.IsOn && asked == 0, "hidden with that question up: nothing is done");
        lock (open) open.RemoveAll(p => p.Name == "chrome" || p.Name == "Player" || p.Name == "rekordbox");
        Press("Check again");
        Pump(300);
        Check(Find("Google Chrome") != null && Find("Player") == null, "once closed: the ticked one stays in sight, the other goes");
        Press("Google Chrome");
        Press("Check again");
        Pump(300);

        Press("DJ start, on or off");
        Check(page.AccessibleName == "Close OneDrive (200 MB) and Teams (200 MB)?" && !Toggle.Visible && !dj.IsOn && asked == 0,
            "what is open is asked about: " + page.AccessibleName);
        Shot("8-close");
        go.Reset();
        Press("Close");
        Pump(300);
        Check(page.State == "Turning on" && !Toggle.Enabled && Reads("Getting the laptop ready"), "working, and the window goes on: " + page.State);
        Check(!Find("Open rekordbox").Enabled && !Find("Teams").Enabled, "nothing else can be pressed meanwhile");
        Toggle.Press();
        Shot("2-working");
        go.Set();
        Until("On");
        Check(dj.IsOn && Toggle.Checked && Toggle.Enabled && powered == 1, "on, pressed once");
        Check(Reads("Sound Slick IV is connected anew.") && Reads("The power plan is now Pregame DJ") && Reads("Closed: Wispr Flow, OneDrive, Teams."), "what On said, line by line");
        Shot("3-on");

        Open();
        Check(page.State == "Still on" && page.AccessibleName == "DJ start is still on. Off puts it back.", "on from before: " + page.AccessibleName);
        Shot("4-still-on");
        Press("DJ start, on or off");
        Until("Off");
        Check(!dj.IsOn && page.AccessibleName == "Get ready to play" && Reads("Opened Teams again.") && Reads("DJ mode is off."), "Off puts it back and says so");

        asked = 0;
        lock (open) open.RemoveAll(p => p.Name == "ms-teams");
        Press("Check again");
        Pump(300);
        lock (open) open.Add(Proc("ms-teams"));
        Press("DJ start, on or off");
        Check(page.AccessibleName.Contains("Teams"), "one opened since the page looked is asked about too: " + page.AccessibleName);
        Press("Leave open");
        Until("On");
        Check(dj.IsOn && asked == 0 && open.Any(p => p.Name == "OneDrive") && open.Any(p => p.Name == "ms-teams"), "Leave open: on, and what was asked about stays");
        Press("DJ start, on or off");
        Until("Off");

        lock (open) if (!open.Any(p => p.Name == "rekordbox")) open.Add(Proc("rekordbox"));
        asked = 0;
        Press("Close rekordbox");
        Check(page.AccessibleName == DjStart.CloseWarning && Find("Keep it open").TabIndex < Find("Close it").TabIndex && !Toggle.Visible && asked == 0, "closing asks first");
        Shot("5-question");
        Press("Keep it open");
        Check(asked == 0 && Toggle.Visible && Find("Close it") == null, "Keep it open: nothing is asked of rekordbox");
        Press("Close rekordbox");
        page.Stop();
        Check(Find("Close it") == null && asked == 0, "hidden with the question up: it stays open");
        Press("Close rekordbox");
        Press("Close it");
        Pump(600);
        Check(asked == 1 && Reads("rekordbox is closed."), "Close it");
        Press("Open rekordbox");
        Pump(600);
        Check(Reads("rekordbox is starting.") && open.Any(p => p.Name == "rekordbox"), "Open rekordbox");

        isLaptop = false;
        Open();
        Check(page.AccessibleName == "DJ start is for your laptop" && Find("DJ start, on or off") == null && Find("Teams") == null, "a PC: no switch, nothing to tick");
        Check(Find("Open rekordbox") != null && Reads("installed. Done"), "rekordbox and the check stay");
        Shot("6-pc");
        int told = 0;
        page.Changed = delegate { told++; };
        Press("It is my laptop");
        Check(isLaptop && Find("DJ start, on or off") != null && told == 1, "he says it is the laptop: the switch is there, the window is told");
        Press("DJ start, on or off");
        Press("Leave open");
        Until("On");
        told = 0;
        Press("It is my PC");
        Check(page.State == "On" && told == 1, "told though it stays On");

        form.Dispose();
        Console.WriteLine(fails + " failures");
        return fails;
    }
}
