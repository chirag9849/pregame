// The Music screen off screen with a made-up MusicWork: what the big block says in every state, what a press does, and pictures of each
// into the folder "shots" beside the exe. With the path of rclone.exe as argument also the real MusicWork, on made-up songs and settings,
// a plain folder as the cloud. Never real songs, Drive or rekordbox. One line per check; returns the number of failures.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using RaveSpeakers;

namespace RaveSpeakers
{
    // Stands in for music\Drive.cs, which must not be compiled into this test: no Google here.
    sealed class Drive
    {
        public static bool In = true;
        public static string Wrong;
        public static long Free = 1L << 40;
        public Drive() : this("none", "none") { }
        public Drive(string app, string home) { Rclone = Path.Combine(app, "rclone.exe"); Config = Path.Combine(home, "rclone.conf"); }
        public string Rclone { get; private set; }
        public string Config { get; private set; }
        public bool Here { get { return true; } }
        public bool CarrySounds(string mine, Func<string, bool> merge) { return false; }      // Program.cs calls it
        public bool SignedIn { get { return In; } }
        public string SignIn(CancellationToken stop) { In = true; return null; }
        public string Space(out long free, out long total) { free = Free; total = Free < 0 ? -1 : 1L << 40; return Wrong; }
        public string SignOut() { return null; }
        internal int Run(string words, Action go, int seconds, StringBuilder said, StringBuilder error, ProcessPriorityClass priority)
        {
            go();
            return Music.Rclone(Rclone, words + " --config \"" + Config + "\"", go, said, line => error.AppendLine(line), seconds, priority);
        }
    }
}

sealed class FakeMusic : MusicWork
{
    public bool OnLaptop, Hold, HoldRun;           // Hold: a call goes on until it is false, or it is stopped. HoldRun: only the sync itself
    public List<MusicLink> Saved = new List<MusicLink>();
    public string When = "";
    public MusicFound Next = new MusicFound(), Then;      // what a count finds; and after a run
    public Queue<MusicFound> Runs = new Queue<MusicFound>();
    public Dictionary<string, bool> Answers;
    public int Counts, Done, Of;
    public string Refused;
    public long Dropped = -1;
    public override string DropKept(long bytes) { Dropped = bytes; Next = Then; return null; }

    public string Grid, No;                // Grid null: no rekordbox, and no choice on the page
    public string[] Can = { "Normal", "Dynamic" };
    public int Switched;
    bool picked;
    public override string Analysis(out string[] can) { can = Can; return Grid; }
    public override void Pick(string mode) { Grid = mode; picked = true; }
    public override bool Picked { get { return picked; } }
    public override string Switch() { Switched++; picked = false; return No; }

    public string Came = "", Own = "";
    public override string Aside { get { return Own; } }
    public int Asked;
    public override string Taken { get { return Came; } }
    public override string UndoSettings() { Came = Refused == null ? "The settings from before are back. Undo again to swap them again." : Came; return Refused; }
    public override string SignOut() { In = false; return null; }
    public override void Permissions() { Asked++; }
    public bool In;
    public string Lists = "";
    public bool There, Alone;
    public override bool ByItself { get { return Alone; } set { Alone = value; } }
    public override string Brought { get { return Lists; } }
    public override bool CanTakeOut { get { return There; } }
    public override string TakeOut() { There = false; Lists = "The songs from your PC are out of rekordbox again. The next sync brings them back."; return null; }

    public FakeMusic() : base(new Drive("none", "none"), "none", "none", "none") { }
    public override bool SignedIn { get { return In; } }
    public override bool Laptop { get { return OnLaptop; } set { OnLaptop = value; } }
    public override List<MusicLink> Links { get { return Saved.ToList(); } }
    public override string Save(List<MusicLink> links) { Saved = links; return null; }
    public override string Last { get { return When; } }

    bool Wait(Func<int, int, bool> progress, bool ran = false)
    {
        while (Hold || HoldRun && ran) { if (!progress(Done, Of)) return false; Thread.Sleep(10); }
        return progress(Done, Of);
    }

    public override MusicFound Count(Func<int, int, bool> progress)
    {
        Counts++;
        Songs = Saved.ToDictionary(l => l.Name, l => l.Name.Length * 97);
        return Wait(progress) ? Next : new MusicFound { Stop = "Stopped. Press Sync again to finish." };
    }

    public override MusicFound Run(IDictionary<string, bool> answers, Func<int, int, bool> progress)
    {
        Answers = new Dictionary<string, bool>(answers);
        Writing = Late;
        while (Late) Thread.Sleep(10);      // it cannot be stopped now
        Writing = false;
        if (Broken()) return Runs.Dequeue();
        if (!Wait(progress, true)) return new MusicFound { Stop = "Stopped. Press Sync again to finish." };
        if (Then != null) Next = Then;
        return Runs.Count > 0 ? Runs.Dequeue() : new MusicFound();
    }

    public volatile bool Late;
    bool Broken() { return Runs.Count > 0 && Runs.Peek().Broken; }

    public override string SignIn(CancellationToken stop)
    {
        if (!Wait((d, t) => !stop.IsCancellationRequested)) return "Cancelled.";
        In = Refused == null;
        return Refused;
    }
}

sealed class Computer : MusicWork      // two of them on one machine
{
    readonly string name;
    public Dictionary<string, long> Rooms;      // made-up disks
    protected override Dictionary<string, long> Disks() { return Rooms ?? base.Disks(); }
    public Computer(string name, Drive drive, string root) : base(drive, Path.Combine(root, "cloud"), Path.Combine(root, name + "-state"), Path.Combine(root, name + "-rekordbox")) { this.name = name; }
    public override MusicFound Run(IDictionary<string, bool> answers, Func<int, int, bool> progress)
    {
        Prefs.Computer = () => name;
        return base.Run(answers, progress);
    }
}

sealed class Quiet : Form      // never on his screen, never in front
{
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= 0x08000080; return p; } }
}

static class MusicPageTest
{
    static int fails;
    static Quiet form;
    static FakeMusic fake;
    static MusicPage page;
    static string shots;

    static void Check(bool ok, string text)
    {
        if (!ok) fails++;
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + text);
    }

    [STAThread]
    static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        shots = Directory.CreateDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "shots")).FullName;
        Prefs.Running = () => false;
        Library.Blockers = new string[0];      // these libraries are copies, his own rekordbox may be open
        DjStart.Rekordbox = () => null;      // and it is never opened
        Analyse.Name = "no such program";
        Check(MusicPage.Remaining(4, 100, 60000) == "" && MusicPage.Remaining(50, 100, 9000) == "" && MusicPage.Remaining(9, 9, 60000) == "", "no guess of the time too early, or at the end");
        Check(MusicPage.Remaining(12, 23, 130000) == "About 2 minutes left" && MusicPage.Remaining(20, 23, 60000) == "About a minute left", "minutes left");
        Pc();
        Laptop();
        Questions();
        Faults();
        Alone();
        Analysis();
        if (args.Length > 0) { Real(args[0]); Playlists(args[0]); }
        Console.WriteLine(fails + " failures");
        return fails;
    }

    // ---- the screen ----

    static void Open(bool laptop, bool signedIn, string last, params string[] folders)
    {
        if (form != null) form.Dispose();
        Ui.SetDpi(96);
        fake = new FakeMusic { In = signedIn, OnLaptop = laptop, When = last };
        foreach (string f in folders) fake.Saved.Add(new MusicLink { Name = f, Pc = @"D:\example\Music\" + f, Laptop = @"C:\Users\example\Music\Pregame\" + f });
        form = new Quiet { StartPosition = FormStartPosition.Manual, Location = new Point(-12000, -12000), FormBorderStyle = FormBorderStyle.None, ClientSize = new Size(1200, 760), ShowInTaskbar = false };
        page = new MusicPage(fake) { Size = new Size(1200, 760) };
        form.Controls.Add(page);
        form.Show();
    }

    static void Pump(int ms = 60)
    {
        for (DateTime end = DateTime.Now.AddMilliseconds(ms); DateTime.Now < end; Thread.Sleep(5)) Application.DoEvents();
    }

    static T Field<T>(string name) { return (T)typeof(MusicPage).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(page); }
    static Pressable Big { get { return Field<Block>("main"); } }
    static string Line { get { return Big.AccessibleDescription; } }      // under the big word
    static bool Busy { get { return Field<Thread>("worker") != null; } }

    static void Ended()
    {
        for (int i = 0; i < 3000 && Busy; i++) Pump(20);
        if (Busy) Check(false, "it never ended");
    }

    static void Until(string words) { for (int i = 0; i < 100 && Big.Text != words; i++) Pump(20); }

    static Control Find(string words) { return All(page).First(c => c.Visible && (c.Text == words || c.AccessibleName == words)); }
    static bool Shown(string words) { return All(page).Any(c => c.Visible && c.Text == words); }
    static void Press(string words) { Find(words).AccessibilityObject.DoDefaultAction(); Pump(10); }
    static IEnumerable<Control> All(Control c) { return c.Controls.Cast<Control>().SelectMany(x => new[] { x }.Concat(All(x))); }

    static void Says(string words, string what = null)
    {
        Check(Big.Text == words || Big.Text == "Sync" && Line == words, (what ?? "says") + ": " + Big.Text + " / " + Line + " / " + page.State);
    }

    static void Shot(string name)
    {
        Save(name + "-1200", 1200, 760, 96);
        Save(name + "-360", 360, 420, 96);
        Save(name + "-360-whole", 360, 0, 96);
        Save(name + "-150", 1800, 1140, 144);
        Save(name + "-150-small", 540, 0, 144);
        Save(name + "-390", 390, 844, 96);
        Save(name + "-1920", 1920, 1040, 120);
        Resize(1200, 760, 96);
    }

    static void Resize(int w, int h, int dpi)
    {
        Ui.SetDpi(dpi);
        page.Size = new Size(w, h);
        page.PerformLayout();
        foreach (Control c in All(page)) { c.PerformLayout(); c.Invalidate(); }
    }

    static void Save(string name, int w, int h, int dpi)
    {
        Resize(w, h == 0 ? 420 * dpi / 96 : h, dpi);
        if (h == 0) Resize(w, Math.Max(page.Height, page.DisplayRectangle.Height), dpi);      // as long as all of it
        string bad = "";
        foreach (Control parent in new[] { (Control)page }.Concat(All(page).Where(c => c is FolderRow)))
        {
            List<Control> seen = parent.Controls.Cast<Control>().Where(c => c.Visible).ToList();
            foreach (Control c in seen)
            {
                if (c.Left < 0 || c.Right > parent.ClientSize.Width || h == 0 && c.Bottom > parent.Height) bad += " outside:" + c.Text;
                if (c is Pressable && c.Height < Ui.S(44)) bad += " low:" + c.Text;
                if (string.IsNullOrEmpty(c.AccessibleName)) bad += " unnamed:" + c.GetType().Name;
                foreach (Control d in seen) if (c != d && c.Bounds.IntersectsWith(d.Bounds)) bad += " over:" + c.Text + "+" + d.Text;
            }
        }
        if (page.HorizontalScroll.Visible) bad += " sideways";
        if (bad != "") Check(false, name + bad);
        using (Bitmap b = new Bitmap(page.Width, page.Height))
        {
            page.DrawToBitmap(b, new Rectangle(Point.Empty, page.Size));
            b.Save(Path.Combine(shots, name + ".png"), ImageFormat.Png);
        }
    }

    static void Ago(int ms) { typeof(MusicPage).GetField("began", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(page, Environment.TickCount - ms); }

    static List<Pair> Twice()
    {
        return new List<Pair> {
            new Pair { First = "Set 1/Artist One - First song.mp3", Second = "Bollywood/First song (Extended mix).mp3", SameAudio = true },
            new Pair { First = "Set 1/Artist Two - A very long name of a song with a remix and more (Somebody's Peak Time Remix) [2024 master].mp3", Second = "Set 1/Second song.mp3" } };
    }

    static void Pc()
    {
        int told = 0;
        Open(false, false, "");
        page.Changed = delegate { told++; };
        page.Start();
        Ended();
        Says("Add a folder", "first time");
        Shot("01-first-time");

        fake.Next = new MusicFound { New = 23, Pairs = Twice() };
        page.Pick = () => @"D:\example\Music\Set 1\";
        Press("Add a folder");
        Ended();
        Check(fake.Saved.Count == 1 && fake.Saved[0].Name == "Set 1" && Path.IsPathRooted(fake.Saved[0].Laptop), "the folder is in the list");
        Says("Google asks you to sign in first", "then");
        page.Pick = () => @"E:\example\Old\Set 1";
        Press("Add a folder");      // the link under the list
        Ended();
        Check(fake.Saved.Count == 2 && fake.Saved[1].Name == "Set 1 2", "two folders of one name");
        page.Pick = () => @"d:\example\music\set 1\";
        Press("Add a folder");
        Ended();
        Check(fake.Saved.Count == 2 && page.AccessibleName == "That folder is already in the list.", "not twice: " + page.AccessibleName);
        page.Pick = () => @"D:\";
        Press("Add a folder");
        Check(fake.Saved.Count == 2 && page.AccessibleName == "Pick a folder, not a whole disk.", "no whole disk");
        page.Pick = () => null;
        Press("Add a folder");
        Press("Remove: Set 1 2");
        Ended();
        Check(fake.Saved.Count == 1, "and one out of the list");
        Shot("02-sign-in");

        fake.Hold = true;
        ((Block)Big).AccessibilityObject.DoDefaultAction();
        Until("Press Allow in your browser");
        Says("Press Allow in your browser", "sign-in");
        Shot("03-waiting");
        Press("Cancel");
        Ended();
        Check(Big.Text == "Sync" && page.AccessibleName == "Music for your laptop", "Cancel: back, and no fault");
        fake.Hold = false;
        fake.Then = new MusicFound();
        Press("Sync");
        Ended();
        Says("Everything is sent", "one press: signed in, counted and sent");
        Check(fake.In && fake.Answers != null, "all three");
        Check(told > 3, "the switch is told of each change");

        Open(false, true, "", "Set 1", "Bollywood", "Party songs that people ask for");
        fake.Hold = true;
        fake.Next = new MusicFound { New = 23, Pairs = Twice() };
        page.Start();
        Until("Counting your songs");
        Pump(300);
        Says("Counting your songs", "at work");
        Shot("04-counting");
        page.Pick = () => @"D:\example\Music\Four";
        Press("Add a folder");
        fake.Hold = false;
        Ended();
        Check(fake.Counts == 2 && fake.Saved.Count == 4, "a folder during a count: it counts again");
        Press("Remove: Four");
        Ended();
        Shot("05-send");
        Press("Show them");
        Shot("06-two-versions");
        Press("Hide them");

        fake.HoldRun = true;
        fake.Then = new MusicFound();
        Press("Sync");
        Pump(300);
        Says("Getting ready", "pressed");
        fake.Of = 23;
        fake.Done = 12;
        Pump(500);
        Ago(130000);
        Pump(300);
        Says("Sending 12 of 23", "on its way");
        Check(Big.AccessibleDescription == "About 2 minutes left" && Math.Abs(page.Part - 12 / 23f) < 0.001, "with the time: " + Big.AccessibleDescription);
        Check(!Find("It is my laptop").Enabled && !Find("Remove: Set 1").Enabled, "the list keeps still while songs travel");
        Shot("07-sending");
        page.Stop();
        Pump(300);
        Check(Busy && !Field<bool>("halt"), "hidden: the songs go on");
        MusicFound after = fake.Then;
        fake.Then = null;
        fake.Hold = true;
        Press("Stop");
        Until("Counting your songs");
        fake.Hold = fake.HoldRun = false;
        Ended();
        fake.Then = after;
        Says("23 new songs", "Stop");
        Check(page.AccessibleName != "Stopped. Press Sync again to finish.", "a Stop is no fault");
        fake.When = "Last sync today at 14:05. Ready: songs, settings.";
        Press("Sync");
        Ended();
        Says("Everything is sent", "sent");
        Shot("08-sent");
        fake.Next = new MusicFound { OnLaptop = true };
        page.Start();
        Ended();
        Says("Everything is on your laptop", "all there");
        Shot("09-all-there");
        fake.Own = "Too long for Windows and not sent (3): D:\\example\\Music\\Set 1\\a long name.mp3. ";
        fake.Next = new MusicFound { OnLaptop = true, Missed = true };
        page.Start();
        Ended();
        Says("Only the part for rekordbox is missing", "the part for rekordbox did not go");
        Check(Field<string>("note").StartsWith(fake.Own), "and what the PC could not send");
        Shot("11-no-settings");
        fake.Own = "";
        fake.Next = new MusicFound { New = 1 };
        page.Start();
        Ended();
        Says("1 new song", "one");
        Press("Sign out");
        Check(page.AccessibleName == "Sign this computer out of Google? Your laptop stays signed in." && fake.In, "asks first: " + page.AccessibleName);
        Shot("12-sign-out");
        Press("Both");
        Check(fake.Asked == 1 && fake.In, "Google's own page, and nothing else happens");
        Press("Stay signed in");
        Check(fake.In && Big.Visible, "Stay: still signed in");
        Press("Sign out");
                Press("Sign out");
        Ended();
        Says("Google asks you to sign in first", "signed out here");
        fake.In = true;

        fake.Hold = true;
        page.Start();
        Pump(50);
        page.Stop();
        page.Start();
        fake.Hold = false;
        Ended();
        Says("1 new song", "hidden and shown again");

        Open(false, true, "", Enumerable.Range(1, 9).Select(i => "Folder number " + i).ToArray());
        fake.Next = new MusicFound { New = 12345, Pairs = Twice() };
        page.Start();
        Ended();
        Shot("10-many-folders");
    }

    static void Laptop()
    {
        Open(true, true, "");
        page.Start();
        Ended();
        Says("No songs yet. Press Sync on your PC first", "laptop before the PC");
        Press("Sync");
        Ended();
        Check(fake.Answers == null && page.AccessibleName == "Music from your PC", "a press then only looks again");
        Shot("20-laptop-empty");
        fake.Saved = new List<MusicLink> { new MusicLink { Name = "Set 1", Laptop = @"C:\Users\example\Music\Pregame\Set 1" }, new MusicLink { Name = "Bollywood", Laptop = @"C:\Users\example\Music\Pregame\Bollywood" } };
        fake.Next = new MusicFound { New = 1364 };
        page.Start();
        Ended();
        Says("1,364 new songs", "laptop");
        Check(!Shown("Add a folder"), "folders are picked on the PC only");
        Shot("21-laptop-get");
        page.Pick = () => @"D:\example\Songs";
        Press("Change place: Set 1");
        Ended();
        Check(fake.Saved[0].Laptop == @"D:\example\Songs", "another place on the laptop");
        fake.HoldRun = true;
        fake.Done = 1100;
        fake.Of = 1364;
        Press("Sync");
        Pump(500);
        Shot("22-laptop-getting");
        fake.Step = "Playlists and hot cues";
        fake.Done = 0;
        fake.Of = 6215;
        Pump(500);
        Says("Now rekordbox", "after the songs");
        typeof(MusicPage).GetField("began", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(page, Environment.TickCount - 60000);
        fake.Done = 1204;
        Pump(500);
        Check(Big.AccessibleDescription == "About 5 minutes left" && Math.Abs(page.Part - 1204 / 6215f) < 0.001, "how long still: " + Big.AccessibleDescription);
        Shot("22-laptop-rekordbox");
        fake.Step = "";
        fake.Then = new MusicFound { OnLaptop = true };
        fake.When = "Last sync yesterday at 23:40. Ready: songs, settings, playlists, hot cues.";
        fake.HoldRun = false;
        Ended();
        Says("Everything is on your laptop", "got");
        Check(!Shown("Change place"), "the songs stay where rekordbox knows them");
        Shot("23-laptop-all");
        fake.Came = "12 settings came from your PC, the first time without asking. The sampler sound \"Airhorn\" is missing or is not a WAV file, so it was left out. The sampler sound \"Siren\" is too big to carry, so it was left out.";
        fake.Lists = "1,236 songs came into rekordbox, with playlists and hot cues. Left out: Set 1/Somebody - Another long name (Extended mix).mp3: the song has not arrived yet; Bollywood/First song.mp3: not in the PC's rekordbox yet; Warm up: a playlist that fills itself; and 9 more.";
        fake.There = true;
        fake.Next = new MusicFound { OnLaptop = true, Kept = 8, KeptBytes = 120 << 20 };
        page.Start();
        Ended();
        Shot("25-kept");
        Press("Delete the songs kept for undo");
        Check(page.AccessibleName == "Delete 8 songs, 120 MB, for good? They cannot be brought back." && fake.Dropped == -1, "asks first: " + page.AccessibleName);
        Shot("26-delete");
        Press("Keep");
        Check(fake.Dropped == -1 && Shown("Delete them") && Big.Visible, "Keep: nothing is deleted");
        Press("Delete them");
        Press("Delete");
        Ended();
        Check(fake.Dropped == 120 << 20 && !Shown("Delete them"), "Delete: what he was shown, and the line is gone");
        Press("Take the songs from your PC out of rekordbox");
        Check(fake.There && page.AccessibleName == "Take the songs from your PC out of rekordbox?", "asks first");
        Shot("27-take-out");
        Press("Leave them");
        Check(fake.There, "Leave them: nothing happens");
        Press("Take the songs from your PC out of rekordbox");
        Press("Take out");
        Ended();
        Check(!fake.There && Field<string>("brought").StartsWith("The songs from your PC are out") && !Shown("Take the songs from your PC out of rekordbox"), "they are out, and nothing is left to take out");
        fake.Next = new MusicFound { OnLaptop = true };
        fake.Runs.Enqueue(new MusicFound { Stop = "Do not open rekordbox now. The library could not be put back.", Broken = true });
        fake.HoldRun = true;
        fake.Late = true;
        Press("Sync");
        Pump(300);
        Press("Stop");
        fake.Late = false;
        fake.HoldRun = false;
        Ended();
        Check(page.AccessibleName.StartsWith("Do not open rekordbox now."), "a library that is not whole is told even after a Stop: " + page.AccessibleName);
        string lists = fake.Lists;
        fake.Lists = "Do not open rekordbox now. The library could not be put back.";      // by Auto, or before the app was started again
        page.Start();
        Ended();
        Check(page.AccessibleName == fake.Lists, "and it stays the headline: " + page.AccessibleName);
        Shot("28-not-whole");
        fake.Lists = lists;
        page.Start();
        Ended();
        fake.Own = "Moved to Removed songs, because a song from the PC has the same name: Set 1/Artist One - First song.mp3, Set 1/Somebody - Another long name (Extended mix).mp3. ";
        page.Start();
        Ended();
        Check(Field<string>("note").StartsWith(fake.Own + "Last sync"), "his own songs that were moved");
        Shot("28-own-songs");
        fake.Own = "";
        fake.Refused = "rekordbox is open. Close it, then try again.";
        Press("Undo settings");
        Ended();
        Check(page.AccessibleName == fake.Refused && fake.Came.StartsWith("12") && Line == "Everything is on your laptop", "Undo says why not");
        fake.Refused = null;
        Press("Undo settings");
        Ended();
        Check(Field<string>("taken").StartsWith("The settings from before are back.") && page.AccessibleName == "Music from your PC", "Undo, and its answer");
        Shot("27-undone");
        fake.Next = new MusicFound();
        page.Start();
        Ended();
        Says("Your PC has sent changes", "only something else was sent");
        Shot("24-laptop-changes");
        Press("It is my PC");
        Ended();
        Check(!fake.OnLaptop && Shown("It is my laptop"), "this computer is the PC");
        fake.Runs.Enqueue(Asks(Gone("Set 1")));
        fake.Next = fake.Then = new MusicFound { New = 2 };
        page.Start();
        Ended();
        Press("Sync");
        Ended();
        Check(Shown("Keep them"), "the PC asks");
        page.Stop();
        fake.Laptop = true;      // on the DJ start page
        page.Start();
        Ended();
        Check(Shown("It is my PC") && !Shown("Keep them") && Line == "2 new songs", "chosen anew on another page: this one knows, and drops the PC's question");
    }

    static MusicQuestion Gone(string link)
    {
        return new MusicQuestion { Id = "gone/" + link, Text = "214 songs are gone from " + link + " on your PC", Keep = "Keep them", KeepNote = "They stay on your laptop",
            Change = "Remove them", ChangeNote = "Your laptop moves them to Removed songs" };
    }

    static MusicFound Asks(params MusicQuestion[] all)
    {
        MusicFound f = new MusicFound();
        f.Questions.AddRange(all);
        return f;
    }

    static void Questions()
    {
        Open(false, true, "", "Set 1", "Bollywood");
        fake.Next = new MusicFound { New = 2 };
        fake.Runs.Enqueue(Asks(Gone("Set 1")));
        page.Start();
        Ended();
        Press("Sync");
        Ended();
        Check(page.State == "Needs an answer" && !Big.Visible && Find("Keep them").TabIndex < Find("Remove them").TabIndex, "songs are gone: it asks, the safe answer first");
        Shot("30-gone");
        page.Stop();
        page.Start();
        Check(Shown("Keep them"), "a question waits when the page was hidden");
        Press("Keep them");
        Ended();
        Check(fake.Answers.Count == 1 && !fake.Answers["gone/Set 1"] && Big.Visible, "Keep, and it goes on");

        fake.Runs.Enqueue(Asks(new MusicQuestion { Id = "settings/6", Text = "6 rekordbox settings were changed on both computers", Keep = "Keep the laptop's settings", Change = "Take the PC's settings" }));
        Press("Sync");
        Ended();
        Check(fake.Answers.Count == 0, "an old answer is not used again");
        Press("Take the PC's settings");
        Ended();
        Check(fake.Answers.Count == 1 && fake.Answers["settings/6"], "one answer for all settings");

        fake.Runs.Enqueue(Asks(Enumerable.Range(1, 4).Select(i => new MusicQuestion { Id = "cue " + i, Text = "Hot cues are not the same on both computers: Somebody - A long name of song " + i + " (Extended mix)",
            Keep = "Keep the laptop's", KeepNote = "4 hot cues, changed 12 December", Change = "Take the PC's", ChangeNote = "6 hot cues, changed 20 December" }).ToArray()));
        Press("Sync");
        Ended();
        Press("Take the PC's");
        Shot("32-hot-cues");
        Press("Same answer for all 3");
        Press("Keep the laptop's");
        Ended();
        Check(fake.Answers.Count == 4 && fake.Answers["cue 1"] && fake.Answers.Count(a => !a.Value) == 3, "one answer for the rest");

        fake.Runs.Enqueue(Asks(Gone("Set 1"), Gone("Bollywood")));
        Press("Sync");
        Ended();
        Press("Remove them");
        Check(page.AccessibleName.Contains("Bollywood") && Field<string>("note") == "Question 2 of 2. Everything else is done.", "each folder is asked for itself");
        Press("Keep them");
        Ended();
        Check(fake.Answers.Count == 2 && fake.Answers["gone/Set 1"] && !fake.Answers["gone/Bollywood"], "and has its own answer");

        MusicQuestion settings = new MusicQuestion { Id = "settings/2", Text = "2 rekordbox settings were changed on both computers", Keep = "Keep the laptop's settings", Change = "Take the PC's settings" };
        fake.Runs.Enqueue(Asks(new[] { Gone("Set 1"), settings }.Concat(Enumerable.Range(1, 3).Select(i => new MusicQuestion { Id = "cue " + i, Text = "Hot cues are not the same on both computers: song " + i, Keep = "Keep the laptop's", Change = "Take the PC's" })).ToArray()));
        Press("Sync");
        Ended();
        Check(!Shown("Same answer for all 5") && !Find("Remove them").Text.Contains("all"), "songs that are gone share no answer with the rest");
        Press("Remove them");
        Check(!Field<Link>("every").Visible, "nor do the settings");
        Shot("31-setting");
        Press("Keep the laptop's settings");
        Press("Same answer for all 3");
        Press("Take the PC's");
        Ended();
        Check(string.Join(" ", fake.Answers.OrderBy(a => a.Key).Select(a => a.Key + "=" + a.Value)) == "cue 1=True cue 2=True cue 3=True gone/Set 1=True settings/2=False", "each kind has its own answer");
    }

    static void Alone()
    {
        Open(false, true, "", "Hindi songs", "House");
        page.Start();
        Ended();
        Check(!Shown("Switch on") && !Shown("Switch off"), "before the first sync there is no switch");
        Open(false, true, "Last synced today, 14:32.", "Hindi songs", "House");
        fake.Alone = true;
        page.Start();
        Ended();
        Check(!Field<string>("note").Contains("Press Sync"), "what goes by itself needs no press");
        Shot("34-by-itself");
        Press("Switch off");
        Check(!fake.Alone && Shown("Switch on") && Field<string>("note").Contains("Press Sync"), "one press stops it");
        Shot("35-switched-off");
        Press("Switch on the automatic transfer");
        Check(fake.Alone && Shown("Switch off"), "and one brings it back");

        Open(true, true, "Last synced today, 14:32.", "Hindi songs");
        fake.Alone = fake.There = true;
        fake.Lists = "340 songs came into rekordbox, with playlists and hot cues.";
        page.Start();
        Ended();
        Shot("36-laptop-by-itself");
        fake.Own = "Your songs are here. They go into rekordbox by themselves when you close it. ";
        fake.Next = new MusicFound { Missed = true };
        page.Start();
        Ended();
        Says("Only the part for rekordbox is missing", "rekordbox is open");
        Shot("29-waits");
        fake.Next = new MusicFound();
        page.Start();
        Ended();
        page.Ending = true;      // which the window does; WindowShot looks at that
        Shot("33-finishing");
        Says("Finishing rekordbox", "while the app ends");
        page.Ending = false;
        int counts = fake.Counts;
        Pump(2500);
        Check(fake.Counts == counts, "nothing new: no count");
        fake.Own = "rekordbox is analysing: 12 left. ";
        Pump(2500);
        Check(fake.Counts == counts && Field<string>("note").StartsWith(fake.Own), "what goes on by itself is said while the page is open");
        fake.Own = "";
        fake.When = "Last sync today at 14:40. Ready: songs, playlists, hot cues.";
        Pump(2500);
        Check(fake.Counts == counts + 1, "a transfer by itself while the page is open: it counts again");
        Says("Your PC has sent changes", "the shutdown was called off");
    }

    static bool Chosen(string words) { return Shown(words) && ((Choice)Find(words)).Open; }

    static void Analysis()
    {
        Open(false, true, "", "Hindi songs", "House");
        page.Start();
        Ended();
        Check(!Shown("Normal") && !Shown("Dynamic"), "without rekordbox there is no choice of analysis");
        fake.Grid = "";
        fake.Can = new[] { "Normal" };
        page.Start();
        Ended();
        Check(!Chosen("Normal") && !Chosen("Dynamic") && !Find("Dynamic").Enabled && Find("Normal").Enabled && Field<string>("analysis").StartsWith("Pregame cannot tell") && Field<string>("analysis").EndsWith("in rekordbox's Preferences, under Analysis."), "an unknown number: neither is claimed. " + Field<string>("analysis"));
        Shot("13-analysis-unknown");
        fake.Grid = "Auto";
        fake.Can = new[] { "Normal", "Dynamic", "Auto" };
        page.Start();
        Ended();
        Check(!Chosen("Normal") && !Chosen("Dynamic") && Field<string>("analysis").StartsWith("rekordbox is set to Auto here. "), "Auto is shown as Auto. " + Field<string>("analysis"));
        Shot("14-analysis-auto");
        fake.Grid = "Dynamic";
        page.Start();
        Ended();
        Check(Chosen("Dynamic") && !Chosen("Normal") && Find("Dynamic").AccessibleName == "Analysis on this computer: Dynamic", "the PC has Dynamic");
        Shot("48-analysis-pc");
        Press("Dynamic");
        Check(!fake.Picked, "a press on what is chosen changes nothing");

        Prefs.Running = () => true;
        int counts = fake.Counts;
        Press("Normal");
        Pump(2300);
        Check(Chosen("Normal") && fake.Switched == 0 && Field<string>("analysis").EndsWith(" It waits until rekordbox is closed."), "rekordbox is open: chosen, and it waits. " + Field<string>("analysis"));
        Shot("49-analysis-waits");
        page.Visible = false;
        Pump(2300);
        Prefs.Running = () => false;
        Pump(2500);
        Ended();
        Check(fake.Switched == 1 && !fake.Picked && fake.Counts == counts, "closed: it switches, also while another page is open, and counts nothing");
        page.Visible = true;
        page.Start();
        Ended();
        Prefs.Running = () => true;
        Press("Dynamic");
        Press("Normal");
        Check(Field<string>("analysis").Contains("waits"), "picked again");
        fake.Switch();      // as Auto does it
        Pump(2300);
        Prefs.Running = () => false;
        Check(Chosen("Normal") && !Field<string>("analysis").Contains("waits"), "and waits no more");

        fake.No = "rekordbox3.settings is damaged, so nothing was changed. Open rekordbox once, close it, then try again.";
        Press("Dynamic");
        Ended();
        Check(fake.Switched == 3 && page.AccessibleName == fake.No && Line == "Everything is sent", "it did not work: says why, and still knows the count");

        Open(true, true, "Last synced today, 14:32.", "Hindi songs", "House");
        fake.Grid = "Normal";
        fake.Alone = fake.There = true;
        fake.Lists = "340 songs came into rekordbox, with playlists and hot cues.";
        fake.Came = "3 settings came from your PC.";
        page.Start();
        Ended();
        Check(Chosen("Normal"), "the laptop shows what it has");
        Shot("50-analysis-laptop");
    }

    static void Faults()
    {
        string[] words = { "No internet. Connect this computer, then press again.", "Your Google Drive is full. Make room there, then press again.",
            @"The folder D:\example\Music\Set 1 is not there, so nothing was changed. Is its disk plugged in?", "Close rekordbox, then press again.",
            "Not everything was sent (1,204 of 1,364 songs). Check the internet and free space, then press Music again.",
            "Everything else was sent. Too long for Windows and not sent (3): D:\\example\\Music\\Set 1\\" + string.Join(" ", Enumerable.Repeat("very long name", 12)) + ".mp3" };
        for (int i = 0; i < words.Length; i++)
        {
            Open(i == 3, true, "Last sync today at 14:05. Ready: songs, settings.", "Set 1", "Bollywood");
            fake.Next = new MusicFound { New = 23 };
            page.Start();
            Ended();
            fake.Runs.Enqueue(new MusicFound { Stop = words[i] });
            Press("Sync");
            Ended();
            Check(page.AccessibleName == words[i] && Line == "23 new songs", "says it, and one press tries again: " + page.AccessibleName.Substring(0, 24));
            Check(Shown("Sign in again"), "and Google can be signed in again");
            Shot("4" + i + "-fault");
        }
        fake.Next = new MusicFound { Stop = words[0] };
        page.Start();
        Ended();
        Check(Big.Text == "Sync" && page.AccessibleName == words[0] && page.State == "Did not work", "the count failed: " + page.State);
        Shot("46-no-count");
        fake.In = false;
        fake.Next = new MusicFound { Stop = "Google has signed this computer out. Sign in again." };
        page.Start();
        Ended();
        Says("Google asks you to sign in first", "signed out");
        Shot("47-signed-out");
        fake.Refused = "Google did not sign you in. Press again, then press Allow in your browser.";
        ((Block)Big).AccessibilityObject.DoDefaultAction();
        Ended();
        Check(page.AccessibleName == fake.Refused, "and when Google says no");

        fake.In = true;
        fake.Next = new MusicFound { New = 23 };
        page.Start();
        Ended();
        fake.Hold = true;
        Press("Sync");
        Pump(300);
        DateTime t = DateTime.Now;
        form.Dispose();
        form = null;
        Check((DateTime.Now - t).TotalSeconds < 2, "closing in the middle does not wait");
    }

    // ---- the real MusicWork ----

    static string Xml(string quantize)
    {
        return "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\r\n\r\n<PROPERTIES>\r\n  <VALUE name=\"LaunchedVersion\" val=\"70300\"/>\r\n  <VALUE name=\"DeckQuantize\" val=\"" + quantize + "\"/>\r\n  <VALUE name=\"HighPrecisionBeatAnalyze\" val=\"1\"/>\r\n  <VALUE name=\"trackHiPrecisionBeatAnalysisMode\" val=\"0\"/>\r\n</PROPERTIES>\r\n";
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint state);      // gives the state before

    const string Theirs = @"pc-rekordbox\Pioneer\rekordbox6", Mine = @"laptop-rekordbox\Pioneer\rekordbox6";

    static object Ask(string dir, string sql, params object[] args) { using (Db db = new Db(Path.Combine(dir, "master.db"))) return db.Value(sql, args); }

    // Playlists, hot cues and analysis, between two copies of a library: the PC's with three songs of ours, the laptop's empty.
    static void Playlists(string rclone)
    {
        const string old = @"C:\temp\pregame-tests\music\rekordbox\orig", analysis = @"C:\temp\pregame-tests\music\library-test\pc-share";
        Drive.In = true;
        Drive.Wrong = null;
        Drive.Free = 1L << 40;
        string root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "made-up", DateTime.Now.ToString("HHmmss") + " lists"), songs = Path.Combine(root, "Set 1"), here = Path.Combine(root, "on the laptop", "Set 1");
        string theirs = Path.Combine(root, @"pc-rekordbox\Pioneer\rekordbox"), mine = Path.Combine(root, @"laptop-rekordbox\Pioneer\rekordbox"), agent = Path.Combine(root, @"pc-rekordbox\Pioneer\rekordboxAgent\storage");
        foreach (string d in new[] { songs, theirs, Path.Combine(mine, "share"), agent }) Directory.CreateDirectory(d);
        foreach (string to in new[] { theirs, mine }) foreach (string x in new[] { "master.db", "masterPlaylists6.xml" }) File.Copy(Path.Combine(old, x), Path.Combine(to, x));
        File.WriteAllText(Path.Combine(agent, "options.json"), "{\"options\":[[\"analysis-data-root-path\",\"" + analysis.Replace("\\", "\\\\") + "\"]]}");
        List<string> ids;
        using (Db db = new Db(Path.Combine(theirs, "master.db")))
        {
            ids = db.Rows("select ID from djmdContent c where rb_local_deleted=0 and (select count(*) from djmdCue q where q.ContentID=c.ID)>1 order by ID").Select(x => (string)x["ID"]).ToList()
                .Where(id => db.Rows("select Path from contentFile where ContentID=?", id).All(x => File.Exists(analysis + x["Path"]))).Take(3).ToList();
            for (int i = 0; i < 3; i++)
            {
                string file = Path.Combine(songs, "song " + i + ".mp3");
                File.WriteAllText(file, "made up song " + i);
                db.Run("update djmdContent set FolderPath=?, FileNameL=? where ID=?", file.Replace('\\', '/'), Path.GetFileName(file), ids[i]);
            }
        }
        const string NewList = "insert into djmdPlaylist (ID,Seq,Name,Attribute,ParentID,UUID,created_at,updated_at) values (?,?,?,?,'root','x','x','x')",
            Into = "insert into djmdSongPlaylist (ID,PlaylistID,ContentID,TrackNo,UUID,created_at,updated_at) values (?,?,?,?,'x','x','x')";
        using (Db db = new Db(Path.Combine(theirs, "master.db")))
        {
            for (int i = 0; i < 4; i++) db.Run(NewList, "90" + i, 900 + i, "Fills itself " + i, 4);
            db.Run(NewList, "910", 910, "Twice", 0);
            db.Run(NewList, "911", 911, "Twice", 0);
            db.Run(NewList, "912", 912, "Mix", 0);
            for (int i = 0; i < 2; i++) db.Run(Into, "mix" + i, "912", ids[i], i + 1);
        }
        using (Db db = new Db(Path.Combine(mine, "master.db")))
        {
            foreach (string t in "djmdContent djmdCue contentCue contentFile djmdSongPlaylist djmdPlaylist djmdArtist djmdAlbum djmdKey djmdSongHistory djmdHistory djmdMixerParam".Split(' ')) db.Run("delete from " + t);
            db.Run("update djmdDevice set ID='laptop-device', MasterDBID='4711'");
            db.Run("update djmdProperty set DeviceID='laptop-device', DBID='4711'");
        }
        string list = Path.Combine(mine, "masterPlaylists6.xml");
        File.WriteAllText(list, System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(list), "[ \t]*<NODE [^>]*/>\r?\n", ""));

        Drive drive = new Drive(Path.GetDirectoryName(rclone), root);
        File.WriteAllText(drive.Config, "");
        MusicWork pc = new Computer("pc", drive, root) { Laptop = false }, laptop = new Computer("laptop", drive, root) { Laptop = true };
        Dictionary<string, bool> none = new Dictionary<string, bool>();
        Func<int, int, bool> go = (d, t) => true;
        pc.Save(new List<MusicLink> { new MusicLink { Name = "Set 1", Pc = songs, Laptop = @"C:\Users\Public\Music\Pregame\Set 1" } });
        int most = 0;
        List<string> steps = new List<string>();
        MusicFound f = pc.Run(none, (d, t) => { if (pc.Step != "") most = Math.Max(most, t); if (!steps.Contains(pc.Step)) steps.Add(pc.Step); return true; });
        string carried = Path.Combine(root, "cloud", ".rekordbox");
        int files = Directory.GetFiles(Path.Combine(carried, "share"), "*", SearchOption.AllDirectories).Length;
        Check(f.Stop == null && pc.Last.EndsWith("Ready: songs, playlists, hot cues.") && files >= 9 && pc.Step == "", "the PC sends them: " + files + " files. " + f.Stop + pc.Last);
        Check(most == files, "and says how many, from rclone: " + most + " of " + files + " in " + string.Join(" / ", steps));
        Check(pc.Aside.StartsWith("Not sent for rekordbox: Twice: two playlists have this name in the same place, so neither is carried. Rename one; ") && pc.Aside.EndsWith(" more. "), "what he can put right stands first, and it stays short");
        Check(!pc.Aside.Contains("no linked folder"), "no word about playlists he did not pick: " + pc.Aside);
        Func<string, int> copies = d => Directory.GetFiles(Path.Combine(root, d), "master.db*", SearchOption.AllDirectories).Length;
        Check(copies("cloud") == 0 && copies("pc-state") == 0, "no copy of his library in the cloud or left on the PC");
        f = pc.Count(go);
        Check(f.Stop == null && f.New == 0 && !f.Missed && !pc.Songs.ContainsKey(".rekordbox"), "all is sent " + f.Stop);

        f = laptop.Count(go);
        List<MusicLink> links = laptop.Links;
        links[0].Laptop = here;
        laptop.Save(links);
        if (laptop.Links[0].Laptop != here) { Check(false, "the test folder was not taken"); return; }
        string extra = Path.Combine(root, "cloud", ".rekordbox");
        Directory.Move(extra, extra + "-away");      // a PC that has sent only songs so far
        f = laptop.Run(none, go);
        Check(f.Stop == null && f.Questions.Count == 0 && laptop.Last.EndsWith("Ready: songs.") && Directory.GetFiles(here).Length == 3 && laptop.Brought == "", "without the rekordbox folder the songs come all the same: " + f.Stop + laptop.Last);
        Directory.Move(extra + "-away", extra);
        string ask = Path.Combine(root, @"laptop-state\asked.txt");
        Library.Blockers = new[] { "MusicPageTest" };
        string third = Path.Combine(root, @"third-rekordbox\Pioneer\rekordbox");
        Directory.CreateDirectory(Path.Combine(third, "share"));
        foreach (string x in new[] { "master.db", "masterPlaylists6.xml" }) File.Copy(Path.Combine(mine, x), Path.Combine(third, x));
        string untouched = Library.Md5(File.ReadAllBytes(Path.Combine(mine, "master.db")));
        laptop.ByItself = false;
        f = laptop.Run(none, go);
        Check(f.Stop.StartsWith("Close rekordbox and press Sync again.") && !File.Exists(ask) && !laptop.ByItself, "rekordbox is open and nothing goes by itself: " + f.Stop);
        laptop.ByItself = true;
        f = laptop.Run(none, go);
        Check(f.Stop == null && File.Exists(ask) && laptop.Aside == "Your songs are here. They go into rekordbox by themselves when you close it. " && laptop.Last.EndsWith("Ready: songs, but not all for rekordbox.") && laptop.Count(go).Missed,
            "rekordbox is open: it waits, and says so: " + f.Stop + laptop.Aside + laptop.Last);
        Check(Library.Md5(File.ReadAllBytes(Path.Combine(mine, "master.db"))) == untouched && Directory.GetFiles(Path.Combine(root, @"laptop-state\rekordbox\share"), "*", SearchOption.AllDirectories).Length == files, "the library is untouched, the analysis is there");
        // A new laptop, rekordbox open at its first press: Auto does the rest once that is closed.
        MusicWork fresh = new Computer("third", drive, root) { Laptop = true };
        fresh.Count(go);
        links = fresh.Links;
        links[0].Laptop = Path.Combine(root, "on the third", "Set 1");
        fresh.Save(links);
        if (fresh.Links[0].Laptop != links[0].Laptop) { Check(false, "the test folder was not taken"); return; }
        Check(fresh.Run(none, go).Stop == null && fresh.ByItself && fresh.Waits != "" && Directory.GetFiles(links[0].Laptop).Length == 3, "a first press with rekordbox open: the songs are there, and it goes by itself from now on");
        Library.Blockers = new string[0];
        string whole = Path.Combine(third, "master.db"), empty = Path.Combine(root, "empty.db");
        File.Copy(whole, empty);
        List<string> tells = new List<string>();
        fresh.Auto.Log = tells.Add;
        DateTime at = DateTime.UtcNow;
        fresh.Auto.Running = () => "rekordbox";
        fresh.Auto.Step(at);
        Check((long)Ask(third, "select count(*) from djmdContent") == 0 && fresh.Waits != "", "nothing while it is open");
        fresh.Auto.Running = () => null;
        fresh.Auto.Step(at.AddSeconds(5));
        fresh.Auto.Step(at.AddSeconds(900));
        Check((long)Ask(third, "select count(*) from djmdContent") == 3 && fresh.Waits == "" && !fresh.Last.Contains("not all") && fresh.Count(go).OnLaptop && fresh.Brought.StartsWith("3 songs came into rekordbox"), "closed: the first playlists came without a second press. " + fresh.Brought + fresh.Last + fresh.Aside + string.Join(" / ", tells));
        // He puts an old copy of his library back: all three are gone from it.
        Func<long> has = () => (long)Ask(third, "select count(*) from djmdContent");
        foreach (bool back in new[] { true, false })
        {
            foreach (string left in new[] { "-wal", "-shm" }) File.Delete(whole + left);
            File.Copy(empty, whole, true);
            f = fresh.Run(none, go);
            Check(f.Stop == null && f.Questions.Count == 1 && f.Questions[0].Text == "All 3 songs from the PC are gone from rekordbox here" && f.Questions[0].Keep == "Leave them out" && f.Questions[0].Change == "Bring them back" && has() == 0,
                "all gone at once: it asks first " + f.Stop + string.Join("", f.Questions.Select(q => q.Text)));
            f = fresh.Run(f.Questions.ToDictionary(q => q.Id, q => back), go);
            Check(f.Stop == null && f.Questions.Count == 0 && has() == (back ? 3 : 0), (back ? "Bring them back: " : "Leave them out: ") + has() + " " + f.Stop + fresh.Brought);
        }
        f = fresh.Run(none, go);
        Check(f.Stop == null && f.Questions.Count == 0 && has() == 0, "left out, and not asked again " + f.Stop + fresh.Brought);
        f = laptop.Run(none, go);
        Check(!File.Exists(ask) && laptop.Aside == "", "closed: nothing waits any more");
        Check(f.Stop == null && f.Questions.Count == 0 && laptop.Brought.StartsWith("3 songs came into rekordbox, with playlists and hot cues.") && laptop.CanTakeOut, "the laptop has them: " + f.Stop + laptop.Brought);
        Func<string, string, long> cues = (d, id) => (long)Ask(d, "select count(*) from djmdCue where ContentID=? and rb_local_deleted=0", id);
        Check((long)Ask(mine, "select count(*) from djmdContent") == 3 && cues(mine, ids[0]) == cues(theirs, ids[0]) && Directory.GetFiles(Path.Combine(mine, "share"), "*", SearchOption.AllDirectories).Length == files, "with their hot cues and analysis");
        Check(Ask(mine, "select 1 from djmdPlaylist where Name='Set 1'") != null && laptop.Last.EndsWith("Ready: songs, playlists, hot cues.") && laptop.Count(go).OnLaptop && pc.Count(go).OnLaptop, "in their playlist, and both computers know");
        Check(laptop.Run(none, go).Stop == null && laptop.Brought.StartsWith("rekordbox has the songs and playlists from your PC."), "again: nothing to do. " + laptop.Brought);
        DateTime was = File.GetLastWriteTimeUtc(Path.Combine(carried, "library.songs"));
        Check(pc.Run(none, go).Stop == null && File.GetLastWriteTimeUtc(Path.Combine(carried, "library.songs")) == was, "the same list is not sent twice");
        f = pc.Run(none, (d, t) => pc.Step == "");
        Check(f.Stop != null && pc.Last.EndsWith("Ready: songs, but not all for rekordbox.") && copies("pc-state") == 0 && pc.Count(go).Missed, "stopped in the middle: " + f.Stop);

        foreach (string d in new[] { theirs, mine }) using (Db db = new Db(Path.Combine(d, "master.db"))) db.Run("update djmdCue set InMsec=InMsec+? where ContentID=?", d == mine ? 7 : 9, ids[0]);
        // By itself, with the real Auto on both sides: a hot cue changed on the PC only.
        Check(pc.ByItself && laptop.ByItself, "the first whole sync switched it on");
        pc.ByItself = false;
        Check(pc.Run(none, go).Stop == null && !pc.ByItself, "a press does not switch it on again");
        pc.ByItself = true;
        Func<string, object> cue = d => Ask(d, "select sum(InMsec) from djmdCue where ContentID=?", ids[1]);
        using (Db db = new Db(Path.Combine(theirs, "master.db"))) db.Run("update djmdCue set InMsec=InMsec+5 where ContentID=?", ids[1]);
        List<string> log = new List<string>();
        pc.Auto.Log = laptop.Auto.Log = log.Add;
        bool wrote = false;
        Func<string, string, IDictionary<string, string>, LibraryResult> import = laptop.Auto.Import;
        laptop.Auto.Import = (a, b, c) => { LibraryResult r = import(a, b, c); wrote = r.Stop == null; return r; };
        DateTime clock = DateTime.UtcNow;
        pc.Auto.Step(clock);
        pc.Auto.Step(clock.AddSeconds(20));
        laptop.Auto.Running = () => "rekordbox";
        laptop.Auto.Step(clock);
        Check(!cue(mine).Equals(cue(theirs)), "rekordbox is open: nothing is written");
        laptop.Auto.Running = () => null;
        laptop.Auto.Step(clock.AddSeconds(900));
        Check(wrote && cue(mine).Equals(cue(theirs)) && !laptop.Writing, "closed: the hot cue came by itself. " + string.Join(" / ", log));
        Check(laptop.Aside.EndsWith("Music has a question for you. Press Sync. ") && !Ask(mine, "select sum(InMsec) from djmdCue where ContentID=?", ids[0]).Equals(Ask(theirs, "select sum(InMsec) from djmdCue where ContentID=?", ids[0])), "a question waits for him: " + laptop.Aside);

        using (Db db = new Db(Path.Combine(theirs, "master.db"))) db.Run("delete from djmdSongPlaylist where ID='mix1'");
        Check(pc.Run(none, go).Stop == null, "hot cues changed on both");
        f = laptop.Run(none, go);
        Check(f.Stop == null && f.Questions.Count == 1 && f.Questions[0].Text == "Hot cues are not the same on both computers: song 0", "it asks: " + f.Stop + string.Join("", f.Questions.Select(q => q.Text + " | " + q.KeepNote + " | " + q.ChangeNote)));
        Check(laptop.Last.EndsWith(", but not all for rekordbox.") && !pc.Count(go).OnLaptop && laptop.Brought.Contains("Mix, "), "and has done the rest meanwhile: " + laptop.Last);
        f = laptop.Run(f.Questions.ToDictionary(q => q.Id, q => true), go);
        Check(f.Stop == null && f.Questions.Count == 0 && laptop.Brought.StartsWith("1 song took the PC's hot cues or beat grid.")
            && Ask(mine, "select sum(InMsec) from djmdCue where ContentID=?", ids[0]).Equals(Ask(theirs, "select sum(InMsec) from djmdCue where ContentID=?", ids[0])), "and takes them: " + f.Stop + laptop.Brought);
        Check(laptop.Brought.Contains(" Not the same as on your PC: Mix, ") && laptop.Brought.EndsWith(": no longer in this playlist on the PC, still in it here."), "a song taken out of a playlist on the PC is named");

        Library.Blockers = new[] { "MusicPageTest" };
        File.WriteAllText(ask, "");
        Check(laptop.TakeOut().Contains("still running") && laptop.CanTakeOut && File.Exists(ask), "not while rekordbox is open, and what waited still waits");
        Library.Blockers = new string[0];
        using (Db db = new Db(Path.Combine(mine, "master.db")))
        {
            db.Run(NewList, "77", 77, "My own", 0);
            db.Run(Into, "own", "77", ids[1], 1);
            db.Run("update djmdCue set InMsec=InMsec+3 where ContentID=?", ids[2]);
        }
        Func<string, long> free = Library.Free;
        bool watched = false, waiting = false;
        Library.Free = disk => { watched = true; waiting |= File.Exists(ask); return free(disk); };      // asked before anything is written
        string not = laptop.TakeOut();
        Library.Free = free;
        Check(watched && !waiting && !File.Exists(ask), "nothing waits any more before the first one is taken out: cut off there, Auto brings none back");
        Check(not == null && !laptop.CanTakeOut && (long)Ask(mine, "select count(*) from djmdContent") == 2 && Directory.GetFiles(here).Length == 3, "taken out, the song files stay");
        Check(laptop.Brought == "The songs from your PC are out of rekordbox again. The next sync brings them back. Not all of them: song 2.mp3: stays, because you changed its hot cues or beat grid here; song 1.mp3: stays, because it is in a playlist of yours.", "and it names what stays, and why: " + laptop.Brought);

        File.Move(list, list + ".away");      // the import cannot go on without it
        f = laptop.Run(none, go);
        Check(f.Stop != null && f.Stop.StartsWith("The songs arrived, but not the playlists and hot cues. ") && !f.Broken && laptop.Count(go).Missed, "when rekordbox's part does not work: " + f.Stop);

        // A laptop whose own rekordbox has the same songs, each with another beat grid: its first sync, on the screen.
        string own = Path.Combine(root, @"other-rekordbox\Pioneer\rekordbox"), there = Path.Combine(root, "on the other laptop");
        foreach (string d in new[] { own, there }) Directory.CreateDirectory(d);
        foreach (string x in new[] { "master.db", "masterPlaylists6.xml" }) File.Copy(Path.Combine(theirs, x), Path.Combine(own, x));
        using (Db db = new Db(Path.Combine(own, "master.db")))
        {
            db.Run("update djmdDevice set ID='other-device', MasterDBID='4712'");
            db.Run("update djmdProperty set DeviceID='other-device', DBID='4712'");
            for (int i = 0; i < 3; i++)
            {
                string file = Path.Combine(there, "song " + i + ".mp3");
                File.Copy(Path.Combine(songs, "song " + i + ".mp3"), file);
                db.Run("update djmdContent set FolderPath=? where ID=?", file.Replace('\\', '/'), ids[i]);
                foreach (var row in db.Rows("select Path from contentFile where ContentID=?", ids[i]))
                {
                    string to = own + @"\share" + row["Path"];
                    Directory.CreateDirectory(Path.GetDirectoryName(to));
                    byte[] bytes = File.ReadAllBytes(analysis + row["Path"]);
                    if (to.EndsWith(".DAT")) bytes[Encoding.GetEncoding(28591).GetString(bytes).IndexOf("PQTZ") + 31] ^= 1;      // the first beat, a millisecond off
                    File.WriteAllBytes(to, bytes);
                }
            }
        }
        MusicWork other = new Computer("other", drive, root) { Laptop = true };
        other.Count(go);
        links = other.Links;
        links[0].Laptop = there;
        other.Save(links);
        if (other.Links[0].Laptop != there) { Check(false, "the test folder was not taken"); return; }
        Open(true, true, "");
        Real(other);
        Check(Field<List<MusicQuestion>>("questions").Count == 3 && page.AccessibleName.StartsWith("Hot cues or beat grid are not the same on both computers: song "), "one question for each song: " + page.AccessibleName);
        Check(Shown("Same answer for all 3"), "one answer can do for all of them");
        Shot("37-beat-grids");
        Func<string, string> beats = share => string.Join(" ", ids.SelectMany(id => Rows(own, "select Path from contentFile where ContentID=? and Path like '%.DAT'", id)).Select(x => Beats(File.ReadAllBytes(share + x))));
        Check(beats(own + @"\share") != beats(analysis), "and nothing is changed before he answers");
        Press("Same answer for all 3");
        Press("Take the PC's");
        Ended();
        Check(Field<List<MusicQuestion>>("questions").Count == 0 && other.Brought.Contains("3 songs took the PC's hot cues or beat grid.") && beats(own + @"\share") == beats(analysis), "one press took all three: " + page.AccessibleName + " " + other.Brought);
        Shot("38-beat-grids-taken");

        File.WriteAllText(Path.Combine(songs, "song 3.mp3"), "made up song 3");
        Real(pc);
        Says("Everything is sent", "the PC, one press from signed out to finished");
        Real(other);
        Says("Everything is on your laptop", "the laptop, one press from signed out to finished");
        Check(File.Exists(Path.Combine(there, "song 3.mp3")) && page.AccessibleName == "Music from your PC", "with the new song: " + page.AccessibleName);
        Shot("39-one-press");

        using (Db db = new Db(Path.Combine(theirs, "master.db"))) db.Run("update djmdContent set Analysed=0, AnalysisDataPath=null where ID=?", ids[2]);
        Check(pc.Run(none, go).Stop == null && pc.Aside.EndsWith(" Not analysed on your PC yet: 1 song. ") && !pc.Aside.Contains("song 2"), "what is sent without analysis stands apart");

        // The app gets those two into rekordbox. Here this program stands for the one he has open, and none is installed.
        string prefs = Path.Combine(root, "pc-rekordbox", "Pioneer", "rekordbox6"), leftover = Path.Combine(root, "pc-state", "library", "analysing");
        foreach (string d in new[] { prefs, leftover }) Directory.CreateDirectory(d);
        File.WriteAllText(prefs + "\\rekordbox3.settings", Xml("0"));
        File.WriteAllText(leftover + "\\master.db", "from a crash");
        int asked = 0;
        string then = "";
        DjStart.Rekordbox = () => { asked++; then = File.ReadAllText(prefs + "\\rekordbox3.settings"); return null; };
        Analyse.Look = 100;
        Analyse.Name = Process.GetCurrentProcess().ProcessName;
        pc.AnalyseNew();
        laptop.AnalyseNew();
        Check(!Directory.Exists(leftover) && pc.Aside.IndexOf("analysed when") < 0, "at the app's start only what a crash left goes");
        Check(pc.Run(none, go).Stop == null && !pc.Aside.Contains("Not analysed on your PC yet"), "a sync with rekordbox open, and no old count beside the analysis: " + pc.Aside);
        for (int i = 0; i < 100 && !pc.Aside.Contains("when you close"); i++) Thread.Sleep(50);
        Thread.Sleep(500);
        Check(pc.Aside.Contains("2 new songs will be analysed when you close rekordbox.") && asked == 0, "only waits: " + pc.Aside);
        pc.Pick("Dynamic");
        Analyse.Name = "no such program";
        for (int i = 0; i < 100 && !pc.Aside.Contains("not installed"); i++) Thread.Sleep(50);
        Check(pc.Aside.Contains("2 new songs cannot be analysed: rekordbox is not installed here.") && asked == 1, "closed: then it would open it. " + pc.Aside);
        Check(!pc.Picked && then == Xml("0").Replace("Mode\" val=\"0", "Mode\" val=\"1"), "and the analysis he picked is in it before that");
        Check(!Directory.Exists(leftover), "no copy of the library stays");
        laptop.Run(none, go);
        Thread.Sleep(500);
        Check(asked == 1 && !laptop.Aside.Contains("analysed"), "the laptop never does this " + laptop.Aside);
    }

    // The page on the real work, signed out, and one press.
    static void Real(MusicWork work)
    {
        Drive.In = false;
        form.Controls.Remove(page);
        page.Dispose();
        form.Controls.Add(page = new MusicPage(work) { Size = new Size(1200, 760) });
        page.Start();
        Ended();
        Says("Google asks you to sign in first", "signed out");
        Press("Sync");
        Ended();
    }

    // The part of an analysis file with the beats. The rest names its own folder, which is another on each computer.
    static string Beats(byte[] file)
    {
        int at = Encoding.GetEncoding(28591).GetString(file).IndexOf("PQTZ");
        return BitConverter.ToString(file, at, file[at + 9] << 16 | file[at + 10] << 8 | file[at + 11]);
    }

    static List<string> Rows(string library, string sql, string id)
    {
        using (Db db = new Db(Path.Combine(library, "master.db"))) return db.Rows(sql, id).Select(x => (string)x["Path"]).ToList();
    }

    static void Real(string rclone)
    {
        string root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "made-up", DateTime.Now.ToString("HHmmss")), songs = Path.Combine(root, "Set 1"), here = Path.Combine(root, "on the laptop");
        foreach (string d in new[] { songs, Path.Combine(root, Theirs), Path.Combine(root, Mine) }) Directory.CreateDirectory(d);
        Drive drive = new Drive(Path.GetDirectoryName(rclone), root);
        File.WriteAllText(drive.Config, "");
        File.WriteAllText(Path.Combine(root, Theirs, "rekordbox3.settings"), Xml("5"));
        File.WriteAllText(Path.Combine(root, Mine, "rekordbox3.settings"), Xml("0"));
        foreach (string s in new[] { "one.mp3", "two; three.mp3", "गाना.mp3" }) File.WriteAllText(Path.Combine(songs, s), "made up " + s);
        MusicWork pc = new Computer("pc", drive, root) { Laptop = false };
        string windows = Path.GetPathRoot(Environment.SystemDirectory);
        MusicWork laptop = new Computer("laptop", drive, root) { Laptop = true, Rooms = new Dictionary<string, long> { { windows, 5 }, { @"Q:\", 9 }, { @"R:\", 7 } } };
        Func<int, int, bool> go = (d, t) => true;
        Dictionary<string, bool> none = new Dictionary<string, bool>();

        MusicFound f = laptop.Count(go);
        Check(f.Stop == null && f.New == 0 && laptop.Links.Count == 0, "laptop, nothing sent yet " + f.Stop);
        Check(pc.Save(new List<MusicLink> { new MusicLink { Name = "Set 1", Pc = songs, Laptop = @"C:\Users\Public\Music\Pregame\Set 1" } }) == null, "the link is saved");
        f = pc.Count(go);
        Check(f.Stop == null && f.New == 3 && !f.OnLaptop && pc.Songs["Set 1"] == 3, "PC: 3 new " + f.Stop);
        string refused = null;
        f = pc.Run(none, (d, t) => { try { pc.Laptop = true; } catch (IOException e) { refused = e.Message; } return true; });
        Check(refused == "Music is syncing. Press Stop there first." && !pc.Laptop, "no other computer in the middle of a sync");
        pc.Laptop = false;      // and afterwards it can be chosen
        string mine = Path.Combine(root, Mine, "rekordbox3.settings"), theirs = Path.Combine(root, Theirs, "rekordbox3.settings");
        string[] can;
        Check(pc.Analysis(out can) == "Normal" && !pc.Picked && pc.Switch() == null && File.ReadAllText(theirs) == Xml("5"), "the PC's first sync leaves its analysis as it is");
        Check(f.Stop == null && f.Questions.Count == 0 && pc.Last.EndsWith("Ready: songs, settings."), "sent. " + f.Stop + pc.Last);
        f = pc.Count(go);
        Check(f.Stop == null && f.New == 0 && !f.OnLaptop, "PC: nothing new, and not on the laptop " + f.Stop + f.New);

        f = laptop.Count(go);
        Check(f.Stop == null && f.New == 3 && laptop.Links.Count == 1 && laptop.Songs["Set 1"] == 3, "laptop: 3 new, its folder is known " + f.Stop);
        Check(laptop.Links[0].Laptop == Path.Combine(@"Q:\", @"Pregame\Music\Set 1"), "on the disk with the most room: " + laptop.Links[0].Laptop);
        Computer full = new Computer("another", drive, root) { Laptop = true, Rooms = new Dictionary<string, long> { { @"Q:\", 5 }, { windows, 9 } } };
        full.Count(go);
        Check(full.Links[0].Laptop == Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), @"Pregame\Set 1"), "on the Windows disk in his Music: " + full.Links[0].Laptop);
        List<MusicLink> links = laptop.Links;
        links[0].Laptop = Path.Combine(here, "Set 1");      // before anything is fetched: never his Music folder
        laptop.Save(links);
        if (laptop.Links[0].Laptop != links[0].Laptop) { Check(false, "the test folder was not taken"); return; }
        Library.Blockers = new[] { "MusicPageTest" };
        f = laptop.Run(none, go);
        Check(f.Stop == null && laptop.Waits != "" && Directory.GetFiles(here, "*.mp3", SearchOption.AllDirectories).Length == 3 && File.ReadAllText(Path.Combine(root, Mine, "rekordbox3.settings")) == Xml("0"), "rekordbox is open: the songs come, its settings stay " + f.Stop);
        Library.Blockers = new string[0];
        int done = 0, of = 0;
        f = laptop.Run(none, (d, t) => { done = d; of = t; return true; });
        Check(f.Stop == null && Directory.Exists(here) && Directory.GetFiles(here, "*.mp3", SearchOption.AllDirectories).Length == 3, "got them " + f.Stop);
        foreach (MusicQuestion q in f.Questions) Console.WriteLine("      asks: " + q.Text + " | " + q.KeepNote + " | " + q.ChangeNote);
        if (f.Questions.Count > 0) f = laptop.Run(f.Questions.ToDictionary(q => q.Id, q => true), go);
        Check(f.Stop == null && f.Questions.Count == 0 && File.ReadAllText(Path.Combine(root, Mine, "rekordbox3.settings")).Contains("\"DeckQuantize\" val=\"5\""), "with the PC's setting " + f.Stop);
        Check(laptop.Taken == "1 setting came from your PC, the first time without asking.", "says what came: " + laptop.Taken);
        Check(laptop.UndoSettings() == null && File.ReadAllText(mine) == Xml("0") && laptop.Taken.StartsWith("The settings from before are back."), "Undo: " + laptop.Taken);
        Check(laptop.UndoSettings() == null && File.ReadAllText(mine).Contains("val=\"5\""), "and Undo again");
        string open = File.ReadAllText(mine);
        laptop.Pick("Dynamic");
        Prefs.Running = () => true;
        Check(laptop.Switch() == null && laptop.Picked && laptop.Analysis(out can) == "Dynamic" && File.ReadAllText(mine) == open, "Dynamic on the laptop waits while rekordbox is open");
        Prefs.Running = () => false;
        string dynamic = open.Replace("Mode\" val=\"0", "Mode\" val=\"1");
        Check(laptop.Switch() == null && !laptop.Picked && File.ReadAllText(mine) == dynamic, "then rekordbox has it");
        Check(laptop.Switch() == null && File.ReadAllText(mine) == dynamic, "a second switch without a pick changes nothing");
        laptop.Pick("Normal");
        laptop.Pick("Dynamic");
        Check(!laptop.Picked, "picked back before it was written: nothing to do");
        File.WriteAllText(mine, open);      // set in rekordbox itself
        Check(laptop.Analysis(out can) == "Normal" && !laptop.Picked, "what he sets in rekordbox itself is not set back");
        f = laptop.Count(go);
        Check(f.Stop == null && f.New == 0 && f.OnLaptop, "laptop: everything is there " + f.Stop + f.New);
        f = pc.Count(go);
        Check(f.Stop == null && f.New == 0 && f.OnLaptop, "and the PC knows " + f.Stop + f.New);

        File.WriteAllText(Directory.GetFiles(here, "one.mp3", SearchOption.AllDirectories)[0], "rekordbox wrote a tag into it");
        Check(laptop.Count(go).New == 0, "a tag that rekordbox wrote on the laptop is no new song");
        File.WriteAllText(Path.Combine(root, Theirs, "rekordbox3.settings"), Xml("6"));
        Thread.Sleep(1100);      // rclone lists whole seconds
        f = pc.Run(none, go);
        Check(f.Stop == null && !pc.Count(go).OnLaptop, "only a setting was sent " + f.Stop);
        f = laptop.Count(go);
        Check(f.New == 0 && !f.OnLaptop, "the laptop sees that");
        f = laptop.Run(none, go);
        Check(f.Stop == null && f.Questions.Count == 0 && laptop.Count(go).OnLaptop, "and takes it " + f.Stop);
        Check(File.ReadAllText(Directory.GetFiles(here, "one.mp3", SearchOption.AllDirectories)[0]).StartsWith("rekordbox"), "the tag is still there");

        File.WriteAllText(mine, Xml("3"));
        File.WriteAllText(theirs, Xml("7").Replace("</PROP", "  <VALUE name=\"AutoGain\" val=\"1\"/>\r\n</PROP"));      // that one only on the PC
        Check(pc.Run(none, go).Stop == null, "a setting changed on both");
        f = laptop.Run(none, go);
        Check(f.Questions.Count == 1 && f.Questions[0].Text == "1 rekordbox setting was changed on both computers" && File.ReadAllText(mine).Contains("\"DeckQuantize\" val=\"3\"")
            && File.ReadAllText(mine).Contains("\"AutoGain\" val=\"1\"") && laptop.Taken == "1 setting came from your PC.", "it asks about that one, and the other is in: " + laptop.Taken);
        f = laptop.Run(f.Questions.ToDictionary(q => q.Id, q => true), go);
        Check(f.Stop == null && f.Questions.Count == 0 && File.ReadAllText(mine).Contains("val=\"7\"") && laptop.Taken == "1 setting came from your PC.", "then once, with the answer: " + laptop.Taken);

        string pack = Path.Combine(root, "pc-state", "rekordbox", "settings.json");
        File.Delete(pack);
        uint awake = 0;
        f = pc.Run(none, (d, t) => { awake = SetThreadExecutionState(0x80000001); return !File.Exists(pack); });
        Check(awake == 0x80000001 && SetThreadExecutionState(0x80000000) == 0x80000000, "no sleep during a sync, and as before after it");
        Check(f.Stop != null && pc.Last == "", "stopped while the settings travel " + f.Stop);
        f = pc.Count(go);
        Check(f.New == 0 && f.Missed, "then not everything is sent");
        Check(pc.Run(none, go).Stop == null && !pc.Count(go).Missed, "until it is");

        File.WriteAllText(theirs, "<PROPERTIES/>");
        f = pc.Run(none, go);
        Check(f.Stop != null && pc.Last.EndsWith("Ready: songs, but not all for rekordbox.") && pc.Count(go).Missed, "settings that cannot be read: " + f.Stop + " / " + pc.Last);
        File.Delete(theirs);
        f = pc.Run(none, go);
        Check(f.Stop == null && pc.Last.EndsWith("Ready: songs.") && !pc.Count(go).Missed, "no rekordbox on the PC: no word about it " + f.Stop);

        Check(laptop.Count(go).Kept == 0, "nothing kept for undo");
        File.Delete(Path.Combine(songs, "two; three.mp3"));      // not the one with a tag: that is his now, and never offered for deletion
        f = pc.Run(none, go);
        Check(f.Stop == null && laptop.Run(none, go).Stop == null, "a song is gone from the PC " + f.Stop);
        f = laptop.Count(go);
        Check(f.Kept == 1 && f.KeptBytes > 0, "the laptop keeps it for undo: " + f.Kept + ", " + f.KeptBytes);
        Check(laptop.DropKept(f.KeptBytes + 1) != null && laptop.Count(go).Kept == 1, "not when it is no longer what he was shown");
        string no = laptop.DropKept(f.KeptBytes);
        Check(no == null && laptop.Count(go).Kept == 0 && Directory.GetFiles(Path.Combine(here, "Set 1"), "*.mp3").Length == 2, "deleted, and nothing else " + no);

        for (int i = 0; i < 20; i++) File.WriteAllText(Path.Combine(songs, "many " + i + ".mp3"), "many " + i);
        Check(pc.Run(none, go).Stop == null && laptop.Run(none, go).Stop == null, "20 more songs");
        for (int i = 0; i < 12; i++) File.Delete(Path.Combine(songs, "many " + i + ".mp3"));
        File.WriteAllText(Path.Combine(songs, "meanwhile.mp3"), "made up meanwhile");
        File.WriteAllText(theirs, Xml("8"));
        f = pc.Run(none, go);
        string cloudSet = Path.Combine(root, "cloud", "Set 1");
        Check(f.Questions.Count == 1 && f.Questions[0].Text.StartsWith("12 songs are gone") && Directory.GetFiles(cloudSet, "many*").Length == 20, "12 are gone: it asks, and they stay");
        Check(f.Stop == null && File.Exists(Path.Combine(cloudSet, "meanwhile.mp3")) && pc.Last.EndsWith("Ready: songs, settings."), "and all the rest is sent meanwhile: " + f.Stop + pc.Last);
        Dictionary<string, bool> yes = f.Questions.ToDictionary(q => q.Id, q => true);
        for (int i = 12; i < 17; i++) File.Delete(Path.Combine(songs, "many " + i + ".mp3"));
        f = pc.Run(yes, go);
        Check(f.Questions.Count == 1 && f.Questions[0].Text.StartsWith("17 songs are gone") && Directory.GetFiles(cloudSet, "many*").Length == 20, "his yes was for 12: 17 are asked anew, and nothing went");
        f = pc.Run(f.Questions.ToDictionary(q => q.Id, q => true), go);
        Check(f.Stop == null && f.Questions.Count == 0 && Directory.GetFiles(cloudSet, "many*").Length == 3, "with a yes for 17 they go " + f.Stop);
        f = laptop.Run(none, go);
        if (f.Questions.Count > 0) f = laptop.Run(f.Questions.ToDictionary(q => q.Id, q => true), go);
        Check(f.Stop == null && f.Questions.Count == 0 && Directory.GetFiles(Path.Combine(here, "Set 1"), "many*").Length == 3, "on the laptop too " + f.Stop);

        List<MusicLink> before = laptop.Links, picked = laptop.Links;
        picked[0].Laptop = Path.Combine(root, "another place");
        string more = Path.Combine(root, "cloud", "Set 2");
        Directory.CreateDirectory(more);
        File.WriteAllText(Path.Combine(more, "x.mp3"), "x");
        laptop.Count((d, t) => { laptop.Save(picked); return true; });
        Check(laptop.Links.Count == 2 && laptop.Links[0].Laptop == picked[0].Laptop, "a place picked during a count stays");
        laptop.Save(before);
        Directory.Delete(more, true);

        File.WriteAllText(Path.Combine(songs, "four.mp3"), "made up four");
        Check(pc.Count(go).New == 1, "one more song");
        DateTime t0 = DateTime.Now;
        f = pc.Run(none, (d, t) => false);
        Check(f.Stop != null && (DateTime.Now - t0).TotalSeconds < 3 && pc.Count(go).New == 1, "stopped: it is still new. " + f.Stop);
        File.WriteAllText(Path.Combine(here, "Set 1", "four.mp3"), "his own recording");
        Check(pc.Run(none, go).Stop == null, "sent");
        f = laptop.Run(none, go);
        Check(f.Stop == null && laptop.Aside.Contains("four.mp3"), "his own song of that name: " + f.Stop + laptop.Aside);
        Check(laptop.Run(none, go).Stop == null && laptop.Aside == "", "said until the next sync");
        string away = songs + " away";
        Directory.Move(songs, away);
        f = pc.Count(go);
        Check(f.Stop != null && f.Stop.Contains("plugged in"), "no disk: " + f.Stop);
        Directory.Move(away, songs);

        MusicWork broken = new MusicWork(drive, "nowhere:Folder", Path.Combine(root, "new-state"), "none") { Laptop = true };      // the empty config does not know it
        Check(broken.Count(go).Stop == "Your Google Drive could not be read. Try again in a minute.", "the cloud cannot be read");
        Drive.Free = -1;
        Check(broken.Count(go).Stop == "Your Google Drive could not be read. Try again in a minute.", "nor how much space is left: still the first reason");
        Drive.Free = 0;
        Check(new MusicWork(drive, "nowhere:Folder", Path.Combine(root, "pc-state"), "none").Count(go).Stop == "Your Google Drive is full. Make room there, then press Sync again.", "Drive is full");
        Drive.Wrong = "No internet.";
        Check(broken.Count(go).Stop == "No internet.", "Drive knows why");
        Drive.In = false;
        f = pc.Count(go);
        Check(f.Stop == null && f.New == 0 && pc.Songs["Set 1"] == 7, "signed out: only the songs in the folders");
    }
}
