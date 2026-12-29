// Opens the window off screen with the stub engine, checks the controls and saves pictures into design\shots (app-*.png).
// Prints one line per check and returns the number of failures. "cpu" as argument only measures what it costs while playing.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using RaveSpeakers;

// Music without songs, Google or files. Asked: whether anybody wanted to know anything yet.
sealed class FakeMusic : MusicWork
{
    public static bool There = true;
    public bool Asked, OnLaptop, Ran;
    public override bool Here { get { return There; } }
    public volatile bool Hold, HoldRun;      // a count, or a sync, goes on until this is false, or it is stopped
    public volatile bool Late;      // writing: that cannot be stopped
    public FakeMusic() : base(new Drive("none", "none"), "none", "none", "none") { }
    public override bool SignedIn { get { return Asked = true; } }
    public override bool Laptop { get { Asked = true; return OnLaptop; } set { OnLaptop = value; } }
    public override List<MusicLink> Links { get { Asked = true; return new List<MusicLink> { new MusicLink { Name = "House", Pc = "D:\\example\\Songs\\House", Laptop = "C:\\example\\Songs\\House" } }; } }
    public override string Last { get { return ""; } }
    public string Lists = "";
    public override string Brought { get { return Lists; } }
    public override string Taken { get { return ""; } }
    void Wait(Func<int, int, bool> progress, bool ran) { while (progress(5, 20) && (ran ? HoldRun : Hold)) Thread.Sleep(5); }
    public override MusicFound Count(Func<int, int, bool> progress) { Wait(progress, false); return new MusicFound { New = Ran ? 0 : 20, OnLaptop = OnLaptop }; }
    public override MusicFound Run(IDictionary<string, bool> answers, Func<int, int, bool> progress) { Write(); Ran = true; Wait(progress, true); return new MusicFound(); }
    public void Write() { Writing = Late; while (Late) Thread.Sleep(5); Writing = false; }
}

static class WindowShot
{
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr window, int message, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window, int message, IntPtr w, IntPtr l);

    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr window, int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr window, int index, int value);

    const int KeyDown = 0x100, Move = 0x200, Down = 0x201, Up = 0x202, DoubleClick = 0x203, RightDown = 0x204, RightUp = 0x205, Wheel = 0x20A;

    static int fails;
    static Engine engine;
    static MainWindow window;
    static Control root;
    static FakeLights lights;
    static FakeMicrophone mic;
    static FakeSending sending;
    static FakeInside setup;
    static FakeMusic music;
    static News news = new News();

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
        // Without Application.Run DoEvents takes this away, and what a page awaits then goes on beside the window's thread.
        WindowsFormsSynchronizationContext.AutoInstall = false;
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        File.Delete(FakeSending.Memory);
        Aside();
        Leaving.Memory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "close.txt");
        File.WriteAllText(Leaving.Memory, "quit");
        if (args.Length > 0 && args[0] == "cpu") return Cpu();

        Pictures();
        Again(Volumes);
        Again(Careful);
        Again(Twice);
        Again(Comings);
        Again(Missed);
        Again(Readout);
        Again(Reach);
        Again(NothingCut);
        Again(Clear);
        Again(First);
        Again(Tuning);
        Again(Footer);
        SoundPictures();
        Again(ByEar);
        MicPictures();
        InsidePictures();
        Again(InsideQuestions);
        Again(InsideResults);
        Again(InsideStates);
        NoSound();
        Again(Other);
        Again(Messages);
        Again(Scrolling);
        Again(DpiChange);
        Again(QuietTicks);
        Again(Pages);
        Again(PagesWithTheApp);
        NoMusic();
        news = new News { Newer = "3.0.1", Site = "https://example.com/" };
        Again(Update);
        Early();
        window.Close();
        Console.WriteLine(fails + " failures");
        return fails;
    }

    static void Again(Action part)
    {
        window.Close();
        window.Dispose();
        Open();
        part();
    }

    static void Open()
    {
        Start();
        root.Dock = DockStyle.None;
        Ui.SetDpi(96);
        Size(1200, 760);
    }

    static void Start()
    {
        Ui.SetDpi(96);
        Ctl.Keyboard = false;
        engine = new Engine();
        lights = new FakeLights();
        sending = new FakeSending();
        setup = new FakeInside();
        window = new MainWindow(engine, lights, mic = new FakeMicrophone(lights), sending, news, setup, music = new FakeMusic(), new DjStart(DjFolder));
        window.Confirm = delegate { return true; };
        window.WindowState = FormWindowState.Normal;
        window.StartPosition = FormStartPosition.Manual;
        window.Location = new Point(-12000, -12000);
        window.ShowInTaskbar = false;
        window.Show();
        root = window.Controls[0];
    }

    // The window's inside at exactly this size, whatever the screen is.
    static void Size(int w, int h)
    {
        root.Size = new Size(w, h);
        root.PerformLayout();
        Find("Speakers").PerformLayout();
        Settle();
    }

    static void Settle()
    {
        for (int i = 0; i < 12; i++)
        {
            foreach (Speaker s in engine.Speakers)
            {
                if (!s.On || !s.Connected) continue;
                s.Level = s.Kind == SpeakerKind.Screen ? 0.25f : 0.12f;
                s.ReductionDb = s.Id == "jbl" ? 3.2f : s.Id == "slick" ? 1.4f : 0;      // as the player does, on and on
            }
            window.Poll();
            Application.DoEvents();
        }
    }

    static Speaker S(string id) { return engine.Speakers.Find(delegate(Speaker s) { return s.Id == id; }); }
    static float V(string id) { return engine.GetVolume(S(id)); }
    static bool Near(float a, double b) { return Math.Abs(a - b) < 0.006; }
    static IntPtr At(int x, int y) { return (IntPtr)(y << 16 | (x & 0xFFFF)); }
    static void Press(string name, Control on = null) { Find(name, on).AccessibilityObject.DoDefaultAction(); Settle(); }

    static void Key(Control c, Keys key)
    {
        PostMessage(c.Handle, KeyDown, (IntPtr)(int)key, (IntPtr)1);
        Application.DoEvents();
    }

    static void Drag(Control c, Point from, Point to)
    {
        SendMessage(c.Handle, Down, (IntPtr)1, At(from.X, from.Y));
        SendMessage(c.Handle, Move, (IntPtr)1, At(to.X, to.Y));
    }

    static void Drop(Control c, Point at) { SendMessage(c.Handle, Up, IntPtr.Zero, At(at.X, at.Y)); }

    static IEnumerable<Control> All(Control from)
    {
        foreach (Control c in from.Controls)
        {
            yield return c;
            foreach (Control d in All(c)) yield return d;
        }
    }

    static Control Find(string name, Control on = null)
    {
        foreach (Control c in All(on ?? root))
            if (c.AccessibleName == name) return c;
        throw new Exception("no control named " + name);
    }

    static bool Missing(string name)
    {
        foreach (Control c in All(root)) if (c.AccessibleName == name) return false;
        return true;
    }

    // The rows from top to bottom.
    static string Rows()
    {
        List<Control> rows = new List<Control>();
        foreach (Control c in All(root)) if (c is Row && c.Visible) rows.Add(c);
        rows.Sort(delegate(Control a, Control b) { return a.Top - b.Top; });
        string names = "";
        foreach (Control c in rows) names += (names.Length > 0 ? "|" : "") + c.AccessibleName.Replace(" volume", "");
        return names;
    }

    static int Bar(Control row) { return ((Row)row).Fill.Width; }
    static string Words(string row) { return Find(row + " volume").AccessibleDescription; }
    static string Line()
    {
        foreach (Control c in root.Controls) if (c is MessageLine) return c.AccessibleName;
        return null;
    }

    // ---- pictures ----

    static void Shot(string file)
    {
        using (Bitmap b = new Bitmap(root.Width, root.Height))
        {
            root.DrawToBitmap(b, new Rectangle(0, 0, root.Width, root.Height));
            // DrawToBitmap paints the children in the wrong order, so what lies on top is put there again
            foreach (string name in new string[] { "MessageLine", "ScrollStrip", "Shortcuts" })
                foreach (Control c in root.Controls)
                    if (c.Visible && c.GetType().Name == name) c.DrawToBitmap(b, c.Bounds);
            b.Save(Path.Combine("design\\shots", file), ImageFormat.Png);
        }
        Console.WriteLine("saved " + file);
    }

    static bool Over(Control c) { return c is Shortcuts || c is ScrollStrip || c is MessageLine; }

    // Nothing sticks out sideways, nothing overlaps its neighbour, no sideways scroll bar.
    static void Layout(string at)
    {
        string bad = "", unnamed = "";
        foreach (Control c in All(root))
        {
            if (!c.Visible || Over(c)) continue;
            if (c.Left < 0 || c.Right > c.Parent.ClientSize.Width || (!(c.Parent is Panel && ((Panel)c.Parent).AutoScroll) && (c.Top < 0 || c.Bottom > c.Parent.Height)))
                bad += " outside:" + c.GetType().Name + " " + c.AccessibleName + " " + c.Bounds + " in " + c.Parent.ClientSize;
            foreach (Control d in c.Parent.Controls)
                if (d != c && d.Visible && !Over(d) && d.Bounds.IntersectsWith(c.Bounds))
                    bad += " overlap:" + c.AccessibleName + "/" + d.AccessibleName;
            if (c.TabStop && !(c is Page) && string.IsNullOrEmpty(c.AccessibleName)) unnamed += " " + c.GetType().Name;
            if (c is Ctl && !(c is NudgeSlider) && c.Height < Ui.S(44) && !(c.Parent is MessageLine)) bad += " too low:" + c.AccessibleName;
            ScrollableControl s = c as ScrollableControl;
            if (s != null && s.AutoScroll && s.HorizontalScroll.Visible) bad += " sideways scroll bar";
        }
        Check(bad.Length == 0, at + ": everything inside, nothing overlapping" + bad);
        Check(unnamed.Length == 0, at + ": every control has a name" + unnamed);
    }

    // What the approved design shows: the same speakers, volumes and delays.
    static void Mock(int count)
    {
        engine.Speakers = new List<Speaker>();
        Speaker slick = engine.Add("slick", "Sound Slick IV", SpeakerKind.Bluetooth, true, 0.42f, 246, 0);
        slick.Eq = new float[] { 5, 4, 2, 0, -2, -1, 1, 3, 4, 2 };
        engine.Add("tv", "SONY TV", SpeakerKind.Screen, count > 1, 0.6f, 156, 90);
        engine.Add("ifi", "iFi HD+", SpeakerKind.Wired, count > 1, 0.55f, 60, 186);
        if (count > 3)
        {
            engine.Add("long", "Speakers (Realtek High Definition Audio)", SpeakerKind.Wired, true, 0.8f, 40, 206);
            engine.Add("boat", "boAt Stone 1200F", SpeakerKind.Bluetooth, true, 1f, 232, 14);
            engine.Add("cable", "Voicemeeter Input", SpeakerKind.Virtual, true, 0f, 20, 226);
        }
        else engine.Add("cable", "Voicemeeter Input", SpeakerKind.Virtual, false, 0.3f, 20, 0);
        engine.TotalMs = 246;
        engine.TotalMeasured = true;
        engine.Playing = lights.Up = true;
        lights.Clock += 1000;
        sending.Clock += 1000;
        Settle();
    }

    static void Pictures()
    {
        foreach (int width in new int[] { 1920, 1518, 1100, 390 })
        {
            if (window != null) window.Dispose();
            Open();
            string w = "-" + width + ".png";
            Ui.SetDpi(width > 1100 ? 120 : 96);      // his screen is at 125 %
            Mock(3);
            Size(width, width == 1920 ? 1000 : width == 1518 ? 960 : width == 390 ? 844 : 760);
            Take("main", w);
            Check(Line() == "Playing in sync", width + ": at rest it says so: " + Line());

            Press("Sound Slick IV equalizer");
            Check(Find("Sound Slick IV 31 Hz").Height >= Ui.S(220), width + ": bands high enough to set exactly: " + Find("Sound Slick IV 31 Hz").Height);
            Take("eq", w);
            S("slick").Direct = true;
            S("slick").Eq = new float[Equalizer.Bands];
            Settle();
            Take("eq-direct", w);
            Press("Close the equalizer");
            S("slick").Direct = false;

            foreach (Speaker s in engine.Speakers) s.On = false;
            engine.Playing = lights.Up = false;
            lights.Clock += 1000;
            Settle();
            Take("start", w);
            Mock(3);

            engine.Sync();
            Settle();
            Take("test", w);
            engine.CancelTest();

            engine.Playing = lights.Up = false;
            lights.Clock += 1000;
            Settle();
            Key(Find("Speakers"), Keys.H);
            Take("off-keys", w);
            Key(Find("Speakers"), Keys.H);
            Take("off", w);

            S("ifi").Measured = engine.TotalMeasured = false;
            Settle();
            Take("off-new", w);

            Mock(1);
            Take("one", w);
            Mock(6);
            Take("six", w);
            engine.Speakers = new List<Speaker>();
            Settle();
            Take("none", w);
            Mock(3);
            S("tv").Connected = false;
            Settle();
            Take("gone", w);
        }
        foreach (int dpi in new int[] { 96, 144 })
        {
            Ui.SetDpi(dpi);
            Mock(3);
            Size(1280 * dpi / 96, 720 * dpi / 96);
            Ctl.Keyboard = true;
            Find("SONY TV volume").Focus();
            Take("dpi" + dpi, ".png");
            Ctl.Keyboard = false;
        }
    }

    static void Take(string state, string end)
    {
        Shot("app-" + state + end);
        Layout(state + end.Replace(".png", ""));
    }

    // ---- checks ----

    static void Volumes()
    {
        Check(Rows() == "All speakers|JBL Charge 5|boAt Stone 1200F|OnePlus Buds|Speakers (Realtek(R) Audio)|SONY TV *30 (NVIDIA High Definition Audio)",
              "one row per ticked speaker, Bluetooth, wired, screen: " + Rows());
        Control page = Find("Speakers"), volume = Find("JBL Charge 5 volume");
        Key(page, Keys.Space);
        Check(engine.Playing, "Space starts playing");
        Key(page, Keys.Space);
        Check(!engine.Playing, "Space stops");

        engine.SetVolume(S("jbl"), 0.5f);
        Settle();
        Check(volume.AccessibilityObject.Value == "50%", "volume follows the speaker's own buttons");
        Key(volume, Keys.Right);
        Check(Near(V("jbl"), 0.52), "arrow key turns it up 2%");
        SendMessage(volume.Handle, Wheel, (IntPtr)(-120 << 16), IntPtr.Zero);
        Check(Near(V("jbl"), 0.50), "wheel turns it down 2%");
        for (int i = 0; i < 3; i++) SendMessage(volume.Handle, Wheel, (IntPtr)(30 << 16), IntPtr.Zero);
        Check(Near(V("jbl"), 0.50), "small touchpad moves wait for a whole notch");
        SendMessage(volume.Handle, Wheel, (IntPtr)(30 << 16), IntPtr.Zero);
        Check(Near(V("jbl"), 0.52), "four of them are one step");
        volume.AccessibilityObject.Value = "50%";
        Check(Near(V("jbl"), 0.5), "a screen reader can set it");

        // a tenth of the bar is ten percent, wherever he takes hold
        int tenth = Bar(volume) / 10;
        Point a = new Point(tenth * 2, 5), b = new Point(tenth * 5, 5);
        Drag(volume, a, b);
        Check(Near(V("jbl"), 0.8), "a drag moves the volume from where it was: " + V("jbl"));
        Drop(volume, b);
        SendMessage(volume.Handle, Move, IntPtr.Zero, At(0, 5));
        Check(Near(V("jbl"), 0.8), "letting go lets go");
        SendMessage(volume.Handle, Down, (IntPtr)1, At(tenth * 3, 5));
        Check(Near(V("jbl"), 0.8), "pressing alone changes nothing");
        Drop(volume, new Point(tenth * 3, 5));
        Check(Near(V("jbl"), 0.3), "a click goes to that place");
        Control link = Find("JBL Charge 5 equalizer");
        Drag(link, new Point(20, 20), new Point(20 + tenth, 20));
        Drop(link, new Point(20 + tenth, 20));
        Click(volume, volume.Width - 40, 20);
        Drag(volume, new Point(volume.Width - 40, 20), new Point(volume.Width - 40 - tenth, 20));
        Drop(volume, new Point(volume.Width - 40 - tenth, 20));
        Check(Near(V("jbl"), 0.3), "neither the link nor the number beside the bar moves the volume: " + V("jbl"));

        Control gone = Find("boAt Stone 1200F volume");
        SendMessage(gone.Handle, Down, (IntPtr)1, At(tenth, 5));
        Drop(gone, new Point(tenth, 5));
        Key(gone, Keys.Right);
        Check(V("boat") == 0.8f, "the volume of a lost speaker stays");

        // All speakers: the loudest one's volume, and the balance stays
        engine.SetVolume(S("jbl"), 0.4f);
        engine.SetVolume(S("tv"), 0.8f);
        engine.SetVolume(S("phones"), 0.2f);
        engine.SetVolume(S("buds"), 0.6f);
        Settle();
        Control all = Find("All speakers volume");
        Check(all.AccessibilityObject.Value == "80%", "All speakers shows the loudest: " + all.AccessibilityObject.Value);
        a = new Point(tenth * 8, 5);
        Drag(all, a, new Point(tenth * 4, 5));
        Check(Near(V("tv"), 0.4) && Near(V("jbl"), 0.2) && Near(V("phones"), 0.1), "half as loud, all of them");
        Check(Find("JBL Charge 5 volume").AccessibilityObject.Value == "20%", "their rows move along at once");
        SendMessage(all.Handle, Move, (IntPtr)1, At(0, 5));
        Check(V("tv") == 0 && V("jbl") == 0, "down to nothing");
        Settle();
        SendMessage(all.Handle, Move, (IntPtr)1, At(tenth * 8, 5));
        Check(Near(V("tv"), 0.8) && Near(V("jbl"), 0.4) && Near(V("phones"), 0.2), "and up again in the same drag: the same balance");
        Drop(all, new Point(tenth * 8, 5));
        engine.SetVolume(S("phones"), 0.8f);
        Settle();
        Drag(all, new Point(tenth * 8, 5), new Point(tenth * 4, 5));
        Check(Near(V("phones"), 0.4) && Near(V("jbl"), 0.2), "one he changed between two drags keeps his new part");
        SendMessage(all.Handle, Move, (IntPtr)1, At(tenth * 8, 5));
        Drop(all, new Point(tenth * 8, 5));
        engine.SetVolume(S("phones"), 0.2f);
        Settle();
        Key(all, Keys.Home);
        Settle();
        Check(V("tv") == 0 && V("jbl") == 0 && all.AccessibilityObject.Value == "0%", "silent by key");
        Key(all, Keys.End);
        Check(Near(V("tv"), 1) && Near(V("jbl"), 0.5) && Near(V("phones"), 0.25) && Near(V("buds"), 0.75), "from silence the balance comes back");
        Key(all, Keys.Home);
        Settle();
        Key(page, Keys.Add);
        Check(Near(V("tv"), 0.05) && Near(V("jbl"), 0.025), "also with the + key");
        Key(all, Keys.End);
        engine.SetVolume(S("jbl"), 1);
        Settle();
        Key(all, Keys.PageDown);
        Check(Near(V("tv"), 0.9) && Near(V("jbl"), 0.9), "a balance he changed himself is the new one");
        Check(V("boat") == 0.8f && V("cable") == 1, "unplugged and unticked speakers stay");

        // the facts
        Check(Words("SONY TV *30 (NVIDIA High Definition Audio)").StartsWith("Delay 86 ms. Waits 1"), "a wired one waits: " + Words("SONY TV *30 (NVIDIA High Definition Audio)"));
        Check(Words("JBL Charge 5") == "Delay 252 ms. Bluetooth, the slowest", "the slowest: " + Words("JBL Charge 5"));
        Check(Words("Speakers (Realtek(R) Audio)") == "Delay about 40 ms. Not measured, press Sync", "not measured: " + Words("Speakers (Realtek(R) Audio)"));
        Check(Words("boAt Stone 1200F") == "Not connected. Comes back by itself", "lost: " + Words("boAt Stone 1200F"));
        Check(Words("OnePlus Buds").StartsWith("Does not play. Windows could not"), "a problem: " + Words("OnePlus Buds"));
    }

    static void Click(Control c, int x, int y)
    {
        SendMessage(c.Handle, Down, (IntPtr)1, At(x, y));
        Drop(c, new Point(x, y));
    }

    static float[] Now() { return new float[] { V("tv"), V("phones"), V("jbl"), V("buds") }; }

    // Nothing he does by accident may make anything much louder.
    static void Careful()
    {
        Control jbl = Find("JBL Charge 5 volume"), all = Find("All speakers volume"), link = Find("JBL Charge 5 equalizer");
        engine.SetVolume(S("jbl"), 0.3f);
        Settle();
        int far = Bar(jbl) - 30;
        Click(jbl, far, 10);
        Check(Near(V("jbl"), 0.35), "a click far to the right raises 5 points, no more: " + V("jbl"));
        SendMessage(jbl.Handle, DoubleClick, (IntPtr)1, At(far, 10));
        Drop(jbl, new Point(far, 10));
        Check(Near(V("jbl"), 0.35), "the second click of a double click raises nothing: " + V("jbl"));
        Click(jbl, Bar(jbl) / 10, 10);
        Check(Near(V("jbl"), 0.1), "a click to the left of the end of the red goes there: " + V("jbl"));
        float[] was = Now();
        Click(all, far, 10);
        float[] after = Now();
        bool small = true;
        for (int i = 0; i < was.Length; i++) small &= after[i] >= was[i] && after[i] - was[i] < 0.0501f;
        Check(small && after[0] > was[0], "a click on All speakers raises each by 5 points at most: " + after[0] + " " + after[1] + " " + after[2]);
        engine.SetVolume(S("jbl"), 0.3f);
        Settle();
        SendMessage(jbl.Handle, Down, (IntPtr)1, At(far, 10));
        Drop(jbl, new Point(far, 410));
        Check(Near(V("jbl"), 0.3), "a press let go far below the row is no click: " + V("jbl"));

        SendMessage(link.Handle, Down, (IntPtr)1, At(10, 20));
        SendMessage(link.Handle, Move, (IntPtr)1, At(16, 20));
        Drop(jbl, new Point(link.Left + 16, link.Top + 20));
        Check(Near(V("jbl"), 0.3), "a slip on the Equalizer link sets nothing: " + V("jbl"));
        Click(link, 10, 10);        // opens the equalizer, the rows move
        Settle();
        Click(jbl, far, 10);
        Check(Near(V("jbl"), 0.3), "the second click of a double click on a link sets nothing on the row under it: " + V("jbl"));
        Thread.Sleep(SystemInformation.DoubleClickTime + 50);
        Click(jbl, far, 10);
        Check(Near(V("jbl"), 0.35), "a moment later a click counts again: " + V("jbl"));
        Press("Close the equalizer");

        Control buds = Find("OnePlus Buds volume");
        engine.SetVolume(S("buds"), 0.3f);
        Settle();
        Click(buds, 20, 10);
        Check(Near(V("buds"), 0.3), "a click on its name, where no bar is, sets nothing: " + V("buds"));
        Key(buds, Keys.Left);
        Check(Near(V("buds"), 0.28) && Words("OnePlus Buds").StartsWith("Does not play"), "one with a problem can be turned down, and still says so: " + V("buds"));

        foreach (Speaker s in engine.Speakers) engine.SetVolume(s, 0.5f);
        engine.SetVolume(S("boat"), 0.1f);
        Settle();
        Drag(all, new Point(all.Width / 2, 10), new Point(all.Width / 2 + 40, 10));
        S("boat").Connected = true;
        SendMessage(all.Handle, Move, (IntPtr)1, At(all.Width / 2 + 80, 10));
        Check(Near(V("boat"), 0.1), "one that comes back in the middle of a drag keeps its volume: " + V("boat"));
        Drop(all, new Point(all.Width / 2 + 80, 10));

        foreach (Speaker s in engine.Speakers) engine.SetVolume(s, 0.5f);
        engine.SetVolume(S("phones"), 0);
        Settle();
        Key(all, Keys.Right);       // All speakers set while this one is at nothing
        foreach (Speaker s in engine.Speakers) s.On = s.Id == "phones";
        Settle();
        Key(Find("Speakers"), Keys.Add);
        Check(V("phones") > 0, "left alone at 0%, + still turns it up: " + V("phones"));
    }

    // The names below close up when one goes: the second click of a double click must not take the next one too.
    static void Twice()
    {
        Control one = Find("Remove SONY TV *30 (NVIDIA High Definition Audio)");
        Point at = one.PointToScreen(new Point(20, 20));
        Click(one, 20, 20);
        Settle();
        Control next = one.Parent.GetChildAtPoint(one.Parent.PointToClient(at), GetChildAtPointSkip.Invisible);
        string name = next.AccessibleName;
        at = next.PointToClient(at);
        Click(next, at.X, at.Y);
        Settle();
        Check(!S("tv").On && name.StartsWith("Remove ") && next.AccessibleName == name, "a double click takes out one speaker, not the next as well: " + name);
        Thread.Sleep(SystemInformation.DoubleClickTime + 50);
        Click(next, at.X, at.Y);
        Settle();
        Check(next.AccessibleName == name.Replace("Remove ", "Add "), "a moment later a click there counts: " + next.AccessibleName);
    }

    // One drops out, in the middle of an All speakers drag too, and comes back; then all are away.
    static void Comings()
    {
        foreach (int width in new int[] { 1920, 390 })
        {
            string w = "-" + width + ".png";
            Ui.SetDpi(width == 1920 ? 120 : 96);
            Mock(3);
            Size(width, width == 1920 ? 1000 : 844);
            Control all = Find("All speakers volume");
            Drag(all, new Point(all.Width / 2, 10), new Point(all.Width / 2 + 40, 10));
            S("tv").Connected = false;
            SendMessage(all.Handle, Move, (IntPtr)1, At(all.Width / 2 + 60, 10));
            Settle();
            Take("drop-drag", w);
            Check(Line() == "SONY TV is not connected. Switch it on or check the cable.", width + ": the drop is said during the drag: " + Line());
            S("tv").Connected = true;
            Settle();
            Take("back", w);
            Check(Line() == "SONY TV is back", width + ": the return is said: " + Line());
            Drop(all, new Point(all.Width / 2 + 60, 10));
            foreach (Speaker s in engine.Speakers) s.Connected = false;
            Settle();
            Take("waiting", w);
            Check(Line().StartsWith("Waiting for your speakers"), width + ": all away, it waits: " + Line());
            Check(Delay() == "Total delay: no speaker connected", width + ": and shows no delay: " + Delay());
            engine.Playing = false;
            Settle();
            Check(Delay() == "Total delay: no speaker connected", width + ": nor with Speakers off: " + Delay());
        }
    }

    static string Delay()
    {
        foreach (Control c in All(root)) if (c is Stage) return c.AccessibleName;
        return null;
    }

    // Turned down while one is away: it comes back turned down by as much. Turned up: it comes back as it left.
    static void Missed()
    {
        foreach (Speaker s in engine.Speakers) engine.SetVolume(s, 0.8f);
        engine.SetVolume(S("tv"), 0.6f);
        S("tv").Connected = false;
        Settle();
        Control all = Find("All speakers volume");
        Key(all, Keys.PageDown);
        Key(all, Keys.PageDown);
        engine.SetVolume(S("jbl"), 0.3f);        // one row by itself is not All speakers
        Settle();
        S("tv").Connected = true;
        Settle();
        Check(Near(V("tv"), 0.45), "All speakers down by a quarter while it was away: it is back a quarter down: " + V("tv"));
        S("tv").Connected = false;
        Settle();
        Key(all, Keys.PageUp);
        S("tv").Connected = true;
        Settle();
        Check(Near(V("tv"), 0.45), "turned up meanwhile: it keeps its volume: " + V("tv"));

        // what a row did in between is not "All speakers" again
        foreach (Speaker s in engine.Speakers) engine.SetVolume(s, 0.8f);
        S("tv").Connected = false;
        Settle();
        for (int i = 0; i < 4; i++) Key(all, Keys.PageDown);
        engine.SetVolume(S("jbl"), 0.8f);
        Settle();
        for (int i = 0; i < 4; i++) Key(all, Keys.PageDown);
        S("tv").Connected = true;
        Settle();
        Check(Near(V("tv"), 0.2), "All speakers halved twice while it was away: a quarter of what it had: " + V("tv"));

        // the loudest one leaves and the rest are turned down: it is back as far down as they are
        foreach (Speaker s in engine.Speakers) engine.SetVolume(s, 0.4f);
        engine.SetVolume(S("jbl"), 0.8f);
        Settle();
        Key(all, Keys.PageUp);        // jbl 0.9, tv half of that
        S("jbl").Connected = false;
        Settle();
        Key(all, Keys.PageDown);
        Key(all, Keys.PageDown);
        S("jbl").Connected = true;
        Settle();
        Check(V("tv") < 0.3f && Near(V("jbl"), 2 * V("tv")), "the loudest one stands to the others as before: " + V("jbl") + " " + V("tv"));

        // without the loudest one, the slider still says where the others go
        foreach (Speaker s in engine.Speakers) engine.SetVolume(s, 0.5f);
        engine.SetVolume(S("jbl"), 1);
        Settle();
        Key(all, Keys.PageDown);      // jbl 90%, the others 45%
        S("jbl").Connected = false;
        Settle();
        Key(all, Keys.PageDown);
        Settle();
        Check(Near(V("tv"), 0.35), "the loudest left: 45 to 35 gives 35: " + V("tv"));
        Key(all, Keys.PageUp);
        Settle();
        Key(all, Keys.PageUp);
        Check(Near(V("tv"), 0.55), "and up to 55 gives 55: " + V("tv"));
    }

    static string Limits() { return Find("JBL Charge 5 limiter").AccessibleDescription; }

    // The limiter's number can be read and then goes, and a new reason for not playing is shown.
    static void Readout()
    {
        engine.Playing = true;
        Press("JBL Charge 5 equalizer");
        Check(Limits() == "softens loud peaks, now 3.2 dB", "the limiter at work: " + Limits());
        Speaker jbl = S("jbl");
        jbl.ReductionDb = 6;          // one loud moment; the player only ever raises it
        window.Poll();
        for (int i = 0; i < 5; i++)
        {
            jbl.ReductionDb = Math.Max(jbl.ReductionDb, 1);
            window.Poll();
        }
        Check(Limits().EndsWith("now 6.0 dB"), "the highest stays long enough to be read: " + Limits());
        for (int i = 0; i < 20; i++) window.Poll();
        Check(Limits() == "softens loud peaks", "and then goes: " + Limits());
        jbl.Direct = true;
        Settle();
        Check(Limits().StartsWith("No limiter"), "played straight into it: no limiter there: " + Limits());
        S("buds").Problem = "Other words.";
        Settle();
        Check(Words("OnePlus Buds") == "Does not play. Other words.", "a new reason replaces the old one: " + Words("OnePlus Buds"));
    }

    static void Reach()
    {
        // wider than a phone, but with the scroll bar the rows alone are not
        Size(768, 500);
        ScrollableControl page = (ScrollableControl)Find("Speakers");
        Row jbl = (Row)Find("JBL Charge 5 volume");
        Check(page.VerticalScroll.Visible && jbl.Width < Ui.S(Page.Phone), "768 has a scroll bar beside narrower rows: " + jbl.Width);
        Check(jbl.Link.Top == (jbl.Height - jbl.Link.Height) / 2, "768: the rows are laid out as the page is: " + jbl.Link.Top + " in " + jbl.Height);
        Check(jbl.Height >= Ui.S(44), "no row is lower than a finger needs: " + jbl.Height);

        engine.SetVolume(S("jbl"), 0.3f);
        Settle();
        SendMessage(jbl.Link.Handle, RightDown, (IntPtr)2, At(10, 20));
        SendMessage(jbl.Link.Handle, Move, (IntPtr)2, At(40, 20));
        SendMessage(jbl.Handle, Move, (IntPtr)2, At(jbl.Link.Left + 80, jbl.Link.Top + 20));      // where a grab would take it
        SendMessage(jbl.Handle, RightUp, IntPtr.Zero, At(jbl.Link.Left + 80, jbl.Link.Top + 20));
        Check(Near(V("jbl"), 0.3), "a drag from Equalizer with the right button sets nothing: " + V("jbl"));

        Size(1200, 500);
        S("boat").Connected = true;
        S("buds").Problem = "";
        engine.Playing = true;
        Settle();
        Control line = null;
        foreach (Control c in root.Controls) if (c is MessageLine) line = c;
        page.AutoScrollPosition = new Point(0, 100);
        Check(page.AutoScrollPosition.Y == -100 && line.Top == -100, "calm words go with the page: " + line.Top);
        Settle();
        Check(line.Top == -100, "and stay with it: " + line.Top + " " + Line());
        S("boat").Connected = false;
        Settle();
        Check(line.Top == 0 && Line().Contains("is not connected"), "what he must act on stays in sight: " + line.Top + " " + Line());
        S("boat").Connected = true;
        Settle();
        Check(line.Top == -100, "and calm again it is back with the page: " + line.Top);
        engine.Sync();
        Settle();
        Check(line.Top == 0 && Find("Cancel the test").Visible, "a test and its Cancel stay in sight: " + line.Top);
        Check(line.Right == page.ClientSize.Width, "and they cover the page beside them: " + line.Bounds);
        Shot("app-test-scrolled.png");
        page.AutoScrollPosition = Point.Empty;
        Settle();
        Check(line.Right < page.ClientSize.Width, "at the top the ring shows beside them again: " + line.Bounds);
    }

    // Wherever the grip stands, every letter of the name is there in the colour that shows: black on red and on the grip, white on the
    // dark red and on the empty track.
    static void NothingCut()
    {
        foreach (int width in new int[] { 390, 1200 })
        {
            Mock(3);
            Size(width, 844);
            S("tv").Name = "Speakers (Realtek High Definition Audio) in the living room upstairs";      // too long for any bar
            Settle();
            foreach (string id in new string[] { "slick", "tv" })
                foreach (bool playing in new bool[] { true, false })
                {
                    engine.Playing = playing;
                    Row row = (Row)Find(S(id).Name + " volume");
                    string bad = "";
                    foreach (float v in new float[] { 0, 0.25f, 0.42f, 0.6f, 0.75f, 1 })
                    {
                        Bitmap now = Picture(row, v);
                        S(id).Problem = "x";              // the same words without a bar, black on white
                        Bitmap plain = Picture(row, v);
                        S(id).Problem = "";
                        int grip = Ui.S(12), end = Math.Max(grip, Math.Min(row.Fill.Width, (int)Math.Round(v * row.Fill.Width) + grip / 2)), wrong = 0;
                        for (int y = 0; y < row.Fill.Height; y++)
                            for (int x = 0; x < row.Fill.Width; x++)
                            {
                                int ink = 255 - plain.GetPixel(x, y).R;
                                bool lightGround = x < end && (playing || x >= end - grip);
                                if (ink > 28 && ink < 227) continue;      // the soft edge of a letter
                                if ((now.GetPixel(x, y).R > 127) == (lightGround ? ink >= 227 : ink <= 28)) wrong++;
                            }
                        if (wrong > 0) bad += " " + v + ": " + wrong + " wrong pixels;";
                    }
                    Check(bad.Length == 0, width + ", " + row.AccessibleName + (playing ? ", playing" : ", silent") + ": no letter is cut from 0 to 100%" + bad);
                }
        }
    }

    // What a new user has to see: a name over every number, a red bar also while nothing plays, adding and removing apart.
    static void Clear()
    {
        foreach (int width in new int[] { 1200, 390 })
        {
            Mock(3);
            Size(width, 844);
            Page page = (Page)Find("Speakers");
            Row row = (Row)Find("SONY TV volume");
            string names = page.Print.ToString(), want = "Speaker|" + (width == 390 ? "" : "Delay|Sound|") + "Volume";
            Check(names.StartsWith("Drag a bar to change its volume.") && names.Contains("|Volume|" + want), width + ": the columns have names: " + names);
            Check(names.Contains("moves with the music") == (width > 390), width + ": the bright part is explained where there is room");
            Check(row.AccessibleDescription == "Delay 156 ms. Waits 90 ms to match", width + ": a row's delay says so: " + row.AccessibleDescription);
            foreach (bool playing in new bool[] { true, false })
            {
                engine.Playing = playing;
                foreach (Control c in All(root))
                {
                    if (!(c is Row)) continue;
                    Bitmap b = new Bitmap(c.Width, c.Height);
                    Settle();
                    c.DrawToBitmap(b, new Rectangle(0, 0, c.Width, c.Height));
                    Color fill = b.GetPixel(4, 4), empty = b.GetPixel(Bar(c) - 4, 4);
                    Check(playing ? fill.R > 200 && fill.G < 60 : fill.ToArgb() == Color.FromArgb(0x6E, 0x15, 0x0B).ToArgb(), width + ", " + c.AccessibleName + (playing ? ", playing" : ", silent") + ": the bar is red: " + fill);
                    Check(empty.ToArgb() == Color.FromArgb(0x1C, 0x1C, 0x1C).ToArgb(), "and what is left of it dark grey: " + empty);
                }
            }
            int adds = 0, removes = 10000;
            foreach (Control c in All(Find("Send my sound to the other computer").Parent))
            {
                if (!c.Visible) continue;
                if (c.AccessibleName.StartsWith("Add ")) adds = Math.Max(adds, c.Bottom);
                if (c.AccessibleName.StartsWith("Remove ")) removes = Math.Min(removes, c.Top);
            }
            string foot = ((Foot)Find("Send my sound to the other computer").Parent).Print.ToString();
            Check(adds > 0 && adds <= removes && foot.Contains("Add a speaker") && foot.Contains("Remove a speaker"), width + ": adding and removing on lines of their own: " + adds + " " + removes + " " + foot);
        }
        // at 390 px nothing but a bar, a line or a whole block reaches into the margins
        S("tv").Connected = false;
        engine.SetVolume(S("slick"), 1);
        engine.TotalMeasured = S("ifi").Measured = false;
        setup.Installed = true;
        foreach (bool open in new bool[] { false, true })
        {
            if (open) Press("Sound Slick IV equalizer");
            else Settle();
            foreach (Control c in All(root))
            {
                Row row = c as Row;
                if (!(c is Row || c is Stage && !open || c is Tune && open || c is Foot) || row != null && row.Speaker == S("tv")) continue;
                Bitmap b = new Bitmap(c.Width, c.Height);
                c.DrawToBitmap(b, new Rectangle(0, 0, c.Width, c.Height));
                int over = 0;
                for (int y = c is Tune ? Find("Sound Slick IV 31 Hz").Bottom : 0; y < c.Height; y++)
                    for (int x = 0; x < c.Width; x++)
                    {
                        if (row != null && row.Link != null && row.Link.Open && row.Link.Bounds.Contains(x, y)) continue;
                        if ((x < 14 && !(row != null && y < row.Fill.Height) || x >= c.Width - 13) && b.GetPixel(x, y).R > 0x44) over++;
                    }
                Check(over == 0, "390: " + c.GetType().Name + " " + c.AccessibleName + " keeps the margins: " + over);
            }
        }
    }

    // Nobody added yet: the speakers themselves are the list, programs stay below, and one press adds.
    static void First()
    {
        foreach (Speaker s in engine.Speakers) s.On = false;
        Settle();
        Control tv = Big("SONY TV *30 (NVIDIA High Definition Audio)");
        Check(tv != null && Big("CABLE Input (VB-Audio Virtual Cable)") == null, "real speakers big, programs below");
        Check(Rows() == "" && Line() == "Add a speaker to start" && !Find("Sync speakers").Visible, "no volume and no Sync yet: " + Rows() + " " + Line());
        Ctl.Keyboard = true;
        tv.Focus();
        S("phones").Name = "Headphones";
        Settle();
        tv = Big("SONY TV *30 (NVIDIA High Definition Audio)");
        Check(tv.Focused, "a new list keeps the keyboard on the same speaker");
        Key(tv, Keys.Enter);
        Settle();
        Check(S("tv").On && Rows() == "All speakers|SONY TV *30 (NVIDIA High Definition Audio)" && Line() == "Press Speakers to start", "Enter adds it, then says what comes next: " + Rows() + " " + Line());
        Check(Find("Speakers, play or stop").Focused, "and the keyboard is on that switch");
        Ctl.Keyboard = false;
        Press("Remove SONY TV *30 (NVIDIA High Definition Audio)");
        Check(Rows() == "" && Big("SONY TV *30 (NVIDIA High Definition Audio)") != null, "removed again, it is back in the list");
        engine.Speakers = engine.Speakers.FindAll(delegate(Speaker s) { return s.Kind == SpeakerKind.Virtual; });
        Settle();
        Check(Big("CABLE Input (VB-Audio Virtual Cable)") != null, "with programs only, they are the list");
        foreach (int ms in new int[] { 5, 40, 100, 246, 500 }) Console.WriteLine("      " + ms + " ms: " + Heard(ms));
    }

    static Control Big(string name)
    {
        foreach (Control c in All(root)) if (c is Pick && c.Text == name) return c;
        return null;
    }

    static string Heard(int ms)
    {
        engine.Speakers[0].On = true;
        engine.TotalMs = ms;
        Settle();
        foreach (Control c in All(root)) if (c is Stage) return ((Stage)c).Sentence;
        return null;
    }

    static Bitmap Picture(Control c, float volume)
    {
        engine.SetVolume(((Row)c).Speaker, volume);
        Settle();
        Bitmap b = new Bitmap(c.Width, c.Height);
        c.DrawToBitmap(b, new Rectangle(0, 0, c.Width, c.Height));
        return b;
    }

    static void Tuning()
    {
        engine.Playing = true;
        Speaker jbl = S("jbl");
        Press("JBL Charge 5 equalizer");
        Control band = Find("JBL Charge 5 31 Hz");
        Check(band.AccessibilityObject.Value == "+6 dB", "band shows the speaker's equalizer");
        Key(band, Keys.Up);
        Check(jbl.Eq[0] == 7 && jbl.Eq[1] == 4, "arrow up raises one band only");
        int one = (band.Height - Ui.S(BandSlider.Above + BandSlider.Below)) / 24;
        Check(one >= 8, "a band is at least 8 px per dB: " + one);
        Drag(band, new Point(8, 100), new Point(8, 100 + one * 5));
        Check(jbl.Eq[0] == 2, "a drag of five steps is five dB: " + jbl.Eq[0]);
        Drop(band, new Point(8, 100 + one * 5));
        SendMessage(band.Handle, Down, (IntPtr)1, At(8, Ui.S(BandSlider.Above) + 1));
        Drop(band, new Point(8, Ui.S(BandSlider.Above) + 1));
        Check(jbl.Eq[0] == 12, "a click goes to that place");
        Click(band, 8, band.Height - 5);
        Check(jbl.Eq[0] == 12, "a click on the 31 under the bar changes nothing: " + jbl.Eq[0]);
        Drag(band, new Point(8, 100), new Point(8, 2000));
        float low = jbl.Eq[0];
        SendMessage(band.Handle, Move, (IntPtr)1, At(8, -2000));
        Check(low == -12 && jbl.Eq[0] == 12, "a drag that leaves the bar goes to its end: " + low + " " + jbl.Eq[0]);
        SendMessage(band.Handle, Move, (IntPtr)1, At(8, 2000));
        Drop(band, new Point(8, 2000));
        Click(band, 8, 5);
        Check(jbl.Eq[0] == -12, "a click on the number above it changes nothing: " + jbl.Eq[0]);
        SendMessage(band.Handle, DoubleClick, (IntPtr)1, At(8, 60));
        SendMessage(band.Handle, Up, IntPtr.Zero, At(8, 60));
        Check(jbl.Eq[0] == 0, "double click puts the band back to 0 dB");
        band.Focus();
        Key(band, Keys.Right);
        Check(Find("JBL Charge 5 63 Hz").Focused, "right goes to the next band");
        Key(Find("JBL Charge 5 63 Hz"), Keys.Left);
        Check(band.Focused, "left goes back");

        Control nudge = Find("JBL Charge 5 fine-tune timing");
        Key(nudge, Keys.Down);
        Check(jbl.NudgeMs == 11, "an arrow takes 1 ms off");
        Press("JBL Charge 5 later");
        Check(jbl.NudgeMs == 12, "Later adds 1 ms");
        Press("JBL Charge 5 earlier");
        Check(jbl.NudgeMs == 11 && nudge.AccessibilityObject.Value == "+11 ms", "Earlier takes it off");

        Check(Chosen("JBL Charge 5") == " Manual", "a moved bar is Manual:" + Chosen("JBL Charge 5"));
        float own = jbl.Eq[1];
        Check(!Find("JBL Charge 5 bring back my bars").Visible, "nothing to bring back");
        Press("JBL Charge 5 sound: Movie");
        Check(Chosen("JBL Charge 5") == " Movie" && Find("JBL Charge 5 31 Hz").AccessibilityObject.Value == "+5 dB", "Movie sets the bars:" + Chosen("JBL Charge 5"));
        Press("JBL Charge 5 sound: Manual");
        Check(Chosen("JBL Charge 5") == " Manual" && jbl.Eq[1] == own && own != 5, "Manual brings his own back");
        Size(1200, 1400);      // nothing to scroll, so the wheel is the bar's
        Press("JBL Charge 5 sound: Movie");
        band.Focus();
        SendMessage(band.Handle, Wheel, (IntPtr)(120 << 16), IntPtr.Zero);
        Settle();
        Check(Chosen("JBL Charge 5") == " Manual" && jbl.Eq[0] == 6 && Find("JBL Charge 5 bring back my bars").Visible, "one notch over Movie: Manual, and the link is there: " + jbl.Eq[0]);
        Press("JBL Charge 5 bring back my bars");
        Check(jbl.Eq[1] == own && jbl.Eq[0] == 0 && band.AccessibilityObject.Value == "0 dB", "it brings his bars back: " + band.AccessibilityObject.Value);
        Size(1200, 760);
        Press("JBL Charge 5 sound: Flat");
        Check(Array.TrueForAll(jbl.Eq, delegate(float v) { return v == 0; }), "Flat clears every band");
        Press("JBL Charge 5 auto EQ");
        Check(engine.Testing == "Listening to JBL Charge 5" && !Find("JBL Charge 5 auto EQ").Enabled, "Auto EQ listens to this one");
        engine.CancelTest();
        Settle();

        Control limiter = Find("JBL Charge 5 limiter");
        Press("JBL Charge 5 limiter");
        Check(!jbl.LimiterOn && limiter.Text == "Limiter off", "limiter switches off");
        Press("JBL Charge 5 limiter");
        Check(jbl.LimiterOn && limiter.Text == "Limiter on", "and on");
        jbl.Direct = true;
        Settle();
        Check(!limiter.Visible, "played straight into it: no limiter to switch");

        limiter.Parent.Controls[0].Focus();
        Key(band, Keys.Escape);
        Settle();
        Check(!band.Visible && Find("JBL Charge 5 equalizer").Focused, "Esc closes it and goes back to its link");
        Press("JBL Charge 5 equalizer");
        Press("Speakers (Realtek(R) Audio) equalizer");
        Check(Find("Speakers (Realtek(R) Audio) 31 Hz").Visible && Missing("JBL Charge 5 31 Hz"), "another one takes its place");
        S("phones").On = false;
        Settle();
        Check(!Find("Speakers (Realtek(R) Audio) 31 Hz").Visible, "a speaker he takes out takes its equalizer along");
    }

    static string Chosen(string speaker)
    {
        string on = "";
        foreach (Control c in All(root)) if (c is Choice && (c.AccessibilityObject.State & AccessibleStates.Checked) != 0) on += c.AccessibleName.Replace(speaker + " sound:", "");
        return on;
    }

    // Every choice, and the test by ear, on his screen and in the narrowest window.
    static void SoundPictures()
    {
        foreach (int width in new int[] { 1920, 1200, 360 })
        {
            window.Dispose();
            Open();
            string w = "-" + width + ".png";
            Ui.SetDpi(width == 1920 ? 120 : 96);
            Mock(3);
            Size(width, width == 1920 ? 1000 : width == 360 ? 844 : 760);
            Press("Sound Slick IV equalizer");
            foreach (string name in Sounds.Names)
            {
                Press("Sound Slick IV sound: " + name);
                Check(Chosen("Sound Slick IV") == " " + name, width + ": chosen:" + Chosen("Sound Slick IV"));
                Take("sound-" + name.Replace(" boost", "").ToLowerInvariant(), w);
            }
            Key(Find("Sound Slick IV 250 Hz"), Keys.Up);      // his own from here
            Press("Sound Slick IV sound: Movie");
            Key(Find("Sound Slick IV 250 Hz"), Keys.Up);
            Settle();
            Check(Find("Sound Slick IV bring back my bars").Visible, width + ": the link to bring them back");
            Take("bring-back", w);
            Press("Sound Slick IV bring back my bars");
            Press("Sound Slick IV test by ear");
            Take("ear", w);
            Press("Close the equalizer");
            S("tv").NotSure = true;
            S("tv").Measured = engine.TotalMeasured = false;
            Settle();
            Take("ear-list", w);
        }
    }

    static void ByEar()
    {
        engine.Playing = true;
        Speaker jbl = S("jbl");
        foreach (Control c in All(root)) if (c.AccessibleName != null && c.AccessibleName.EndsWith("set by ear")) Check(!c.Visible, "all timed: no " + c.AccessibleName);
        jbl.NotSure = true;
        jbl.Measured = false;
        S("phones").Measured = true;
        S("boat").On = false;
        S("buds").Problem = "";
        Settle();
        Check(Words("JBL Charge 5").StartsWith("Not timed") && Find("JBL Charge 5 set by ear").Visible, "in the list: " + Words("JBL Charge 5"));
        Check(Line() == "Set JBL Charge 5 by ear", "the message says what to do: " + Line());
        Press("JBL Charge 5 set by ear");
        Control sheet = Find("JBL Charge 5, equalizer panel"), later = Find("JBL Charge 5 later");
        Check(engine.EarTest == jbl && sheet.Visible && Find("JBL Charge 5 is one click").Visible && !Find("JBL Charge 5 limiter").Visible, "it opens the sheet with the test running");
        int was = jbl.NudgeMs;
        Press("JBL Charge 5 later");
        Check(jbl.NudgeMs == was + 5, "Later is 5 ms now");
        SendMessage(later.Handle, Down, (IntPtr)1, At(5, 5));
        for (int i = 0; i < 14; i++) window.Poll();
        int held = jbl.NudgeMs;
        SendMessage(later.Handle, Up, IntPtr.Zero, At(5, 5));
        for (int i = 0; i < 14; i++) window.Poll();
        Check(held == was + 15 && jbl.NudgeMs == held, "held down it goes on, and ends with the button: " + held + " " + jbl.NudgeMs);
        jbl.LateMs = 5;      // less than he moved it
        Press("JBL Charge 5 is one click");
        Check(engine.EarTest == null && !Find("JBL Charge 5 is one click").Visible && Words("JBL Charge 5").StartsWith("Delay ") && !Find("JBL Charge 5 set by ear").Visible, "done: like any other speaker: " + Words("JBL Charge 5"));
        Check(Find("JBL Charge 5 fine-tune timing").AccessibilityObject.Value.StartsWith("0 ") && Words("JBL Charge 5").StartsWith("Delay 0 ms"), "the correction is in its time now, and that is never shown below 0: "
            + Find("JBL Charge 5 fine-tune timing").AccessibilityObject.Value + ", " + Words("JBL Charge 5"));
        Press("JBL Charge 5 later");
        Check(jbl.NudgeMs == 1, "and Later is 1 ms again");

        Press("JBL Charge 5 test by ear");
        Check(engine.EarTest == jbl, "the link in the sheet starts it");
        Press("JBL Charge 5 test by ear");
        Check(engine.EarTest == null, "and ends it");
        foreach (string end in new string[] { "Stop the test by ear", "Close the equalizer", "JBL Charge 5 equalizer", "Speakers (Realtek(R) Audio) equalizer" })
        {
            if (!sheet.Visible) Press("JBL Charge 5 equalizer");
            int before = jbl.NudgeMs;
            Press("JBL Charge 5 test by ear");
            Press("JBL Charge 5 later");
            bool ran = engine.EarTest == jbl && jbl.NudgeMs == before + 5;
            Press(end);
            string shows = !sheet.Visible || Missing("JBL Charge 5 fine-tune timing") ? "" : Find("JBL Charge 5 fine-tune timing").AccessibilityObject.Value;
            Check(ran && engine.EarTest == null && jbl.NudgeMs == before && (shows == "" || shows == "+" + before + " ms"), "it ends with: " + end + ", and the time is the old one: " + shows);
        }
        Press("JBL Charge 5 equalizer");
        foreach (Speaker s in engine.Speakers) if (s != jbl) s.Connected = false;
        Settle();
        Check(!Find("JBL Charge 5 test by ear").Visible, "nobody to compare it with: no test");
        foreach (Speaker s in engine.Speakers) s.Connected = true;
        Settle();
        Press("JBL Charge 5 test by ear");
        File.WriteAllText(Leaving.Memory, "keep");
        window.Close();
        File.WriteAllText(Leaving.Memory, "quit");
        Check(engine.EarTest == null, "closing the window ends it");
    }

    static void Footer()
    {
        Control name = Find("Remove JBL Charge 5");
        name.Focus();
        Press("Remove JBL Charge 5");
        Check(!S("jbl").On && !Rows().Contains("JBL") && name.Focused && name.AccessibleName == "Add JBL Charge 5", "Remove takes a speaker out, and the keyboard stays there");
        Press("Add JBL Charge 5");
        Check(S("jbl").On && Rows().EndsWith("|JBL Charge 5"), "Add brings it back, below the others: " + Rows());

        engine.SetSource("out-virtual");
        S("cable").Id = "out-virtual";
        engine.Speakers = new List<Speaker>(engine.Speakers);
        Settle();
        Check(!Find("Add CABLE Input (VB-Audio Virtual Cable)").Enabled, "the sound source cannot be ticked");
        Check(Find("Sound from").AccessibilityObject.Value == "CABLE Input (VB-Audio Virtual Cable)", "and the source says where the sound comes from");
        Check(Find("Add CABLE Input (VB-Audio Virtual Cable)").Text.EndsWith(" (source)"), "and why it is grey: " + Find("Add CABLE Input (VB-Audio Virtual Cable)").Text);

        // a new speaker while playing goes to the end, a lost one goes
        engine.Playing = true;
        Speaker extra = new Speaker();
        extra.Id = "new";
        extra.Name = "New speaker";
        extra.Kind = SpeakerKind.Bluetooth;
        extra.On = extra.Connected = true;
        engine.SetVolume(extra, 0.5f);
        List<Speaker> list = new List<Speaker>(engine.Speakers);
        list.Add(extra);
        list.RemoveAll(delegate(Speaker s) { return s.Id == "boat"; });
        engine.Speakers = list;
        Settle();
        string rows = "All speakers|OnePlus Buds|Speakers (Realtek(R) Audio)|SONY TV *30 (NVIDIA High Definition Audio)|JBL Charge 5|New speaker";
        Check(Rows() == rows && Missing("Add boAt Stone 1200F") && Missing("Remove boAt Stone 1200F"), "a new list keeps the order, drops the gone one and adds the new one last: " + Rows());
        engine.Playing = false;
        Settle();
        Check(Rows() == rows, "nothing moves when it stops either");

        extra.Name = "Renamed speaker";
        Settle();
        Check(!Missing("Renamed speaker volume") && !Missing("Remove Renamed speaker"), "a new name shows on its row and below");
        engine.SetSource("unplugged");
        Settle();
        Check(Find("Sound from").AccessibilityObject.Value == "Not connected" && Find("Sound from").Width > Ui.S(60), "a source that is gone says so");
    }

    // The switch under Lights in all it can say, both choices for X, and the menu at the icon.
    static void MicPictures()
    {
        foreach (int width in new int[] { 1920, 1200, 390 })
        {
            Again(delegate { });
            string w = "-" + width + ".png";
            Ui.SetDpi(width == 1920 ? 120 : 96);
            Mock(3);
            engine.Playing = lights.Up = false;
            lights.Clock += 1000;
            Size(width, width == 1920 ? 1000 : width == 1200 ? 760 : 844);
            Control show = Find("Lights, on or off"), play = Find("Speakers, play or stop"), low = Find("Microphone mode, on or off");
            Check(low.Top == show.Bottom && low.Left == show.Left && low.Bottom < root.Height && play.Bottom != low.Top, width + ": it hangs on Lights and is seen without scrolling: " + low.Bounds);
            Take("mic-off", w);
            Press(low.AccessibleName);
            Check(((RaveSpeakers.Switch)low).Checked, width + ": on");
            Take("mic-on", w);
            engine.Playing = lights.Up = true;
            lights.Clock += 1000;
            Settle();
            Take("mic-waits", w);
            Check(low.AccessibleDescription.StartsWith("Waits while Speakers is on"), width + ": waits for Speakers");
            engine.Playing = false;
            File.WriteAllText(FakeMicrophone.Ini, "Mic=False");
            mic.Clock += 1000;
            Settle();
            Press(low.AccessibleName);
            mic.Clock += 4000;
            Settle();
            Take("mic-none", w);
            Check(low.AccessibleDescription == "No microphone found", width + ": none found");

            Page page = (Page)Find("Speakers");
            Control close = Find("Keep it running when this window is closed");
            page.AutoScrollPosition = new Point(0, 5000);
            Settle();
            Take("close-quits", w);
            Press(close.AccessibleName);
            Check(File.ReadAllText(Leaving.Memory) == "keep" && close.AccessibleName == "Quit when this window is closed", width + ": closing keeps it running from now on");
            page.AutoScrollPosition = new Point(0, 5000);
            Settle();
            Take("close-keeps", w);
            Press(close.AccessibleName);
            Check(File.ReadAllText(Leaving.Memory) == "quit", width + ": and quits again");
        }
        ContextMenuStrip menu = window.Tray.ContextMenuStrip;
        menu.CreateControl();
        menu.Size = menu.PreferredSize;
        menu.PerformLayout();
        using (Bitmap b = new Bitmap(menu.Width, menu.Height))
        {
            menu.DrawToBitmap(b, new Rectangle(Point.Empty, menu.Size));
            b.Save("design\\shots\\app-tray-menu.png", ImageFormat.Png);
        }
    }

    // ---- the equalizer inside Windows ----

    static void Tick(int ms)
    {
        setup.Clock += ms;
        Settle();
    }

    static Control Offer(string what) { return Find("JBL Charge 5 " + what); }
    static string Said(string what) { return Offer(what).AccessibleDescription; }

    static readonly List<string> questions = new List<string>();

    // Answers the questions in turn and writes them down.
    static void Answer(params bool[] answers)
    {
        Queue<bool> next = new Queue<bool>(answers);
        questions.Clear();
        window.Ask = delegate(string text, bool risky)
        {
            questions.Add((window.Visible ? "" : "Unseen: ") + (risky ? "No first: " : "") + text);
            return next.Dequeue();
        };
    }

    static void Finish(int code)
    {
        setup.Finish(code);
        Settle();
    }

    static void Panel()
    {
        setup.Installed = true;
        Press("JBL Charge 5 equalizer");
    }

    // A Bluetooth speaker he does not hear: the line under the limiter.
    static void NoSound()
    {
        foreach (int width in new int[] { 1920, 390 })
        {
            window.Dispose();
            Open();
            Ui.SetDpi(width == 1920 ? 120 : 96);
            Mock(3);
            Size(width, width == 1920 ? 1032 : 780);
            Press("SONY TV equalizer");
            Check(!Find("SONY TV no sound, reconnect").Visible, width + ": not for a TV");
            Press("SONY TV equalizer");
            Press("Sound Slick IV equalizer");
            Control again = Find("Sound Slick IV no sound, reconnect"), limiter = Find("Sound Slick IV limiter");
            Check(again.Text == "No sound? Reconnect" && again.Enabled && again.Top >= limiter.Bottom && again.Right <= again.Parent.Width && again.Bottom <= again.Parent.Height, width + ": a line of its own: " + again.Bounds);
            if (width == 390) { ((Page)Find("Speakers")).AutoScrollPosition = new Point(0, 500); Settle(); }      // the line stands lower there
            Shot("app-reconnect-" + width + ".png");
            Press("Sound Slick IV no sound, reconnect");
            Check(engine.Renewing == S("slick") && again.Text == "Reconnecting..." && !again.Enabled, width + ": pressed, it says so and cannot be pressed twice");
            engine.Renewing = null;
            Settle();
            Check(again.Text == "No sound? Reconnect" && again.Enabled, width + ": done, it can be pressed again");
        }
    }

    static void InsidePictures()
    {
        foreach (int width in new int[] { 1920, 390 })
        {
            window.Dispose();
            Open();
            string w = "-" + width + ".png";
            Ui.SetDpi(width == 1920 ? 120 : 96);
            Mock(3);
            Size(width, width == 1920 ? 1000 : 844);
            setup.Installed = true;
            S("slick").Direct = true;
            Press("Sound Slick IV equalizer");
            Take("inside-add", w);
            setup.Aged = true;
            Tick(1000);
            Check(!Missing("Sound Slick IV Switch it on again"), width + ": still in the old folder, to be switched on again");
            Take("inside-old", w);
            setup.Aged = false;
            setup.There = setup.Works = true;
            Tick(1000);
            Check(!Missing("Sound Slick IV limiter") && Find("Sound Slick IV limiter").Visible, width + ": working inside Windows, its limiter can be switched");
            Take("inside-on", w);
            setup.Works = false;
            S("slick").InsideFailed = true;
            S("slick").Direct = false;      // so the engine goes the slower way
            Tick(1000);
            Take("inside-unused", w);
            S("slick").InsideFailed = setup.There = false;
            S("slick").Direct = true;
            S("slick").Eq = new float[Equalizer.Bands];
            Tick(1000);
            Take("inside-flat", w);
            setup.Busy = true;
            Tick(1000);
            Take("inside-busy", w);
        }
    }

    static void InsideQuestions()
    {
        Press("JBL Charge 5 equalizer");
        Check(Missing("JBL Charge 5 Remove that delay"), "without the two files nothing of it shows");
        Check(!new InsideSetup().Present, "and next to this test there are none");
        Press("Close the equalizer");
        Panel();
        Check(Said("Remove that delay") == "On your slowest speaker the equalizer adds about 75 ms of delay.", "not attached: " + Said("Remove that delay"));
        Press("SONY TV *30 (NVIDIA High Definition Audio) equalizer");
        Check(!Missing("SONY TV *30 (NVIDIA High Definition Audio) Remove that delay"), "the next speaker's link has that speaker's name");
        Press("JBL Charge 5 equalizer");

        engine.Playing = true;
        Answer(false);
        Press("JBL Charge 5 Remove that delay");
        Check(questions.Count == 1 && questions[0] == "Pregame can run the equalizer inside Windows, so it adds no delay. Windows asks for permission once, and all sound stops for a few seconds.",
              "it asks first");
        Check(setup.Asked.Count == 0 && engine.Playing && !setup.Busy, "Cancel changes nothing and the music plays on");

        // a second press while the question is up, and while it runs
        int asked = 0;
        Control link = Offer("Remove that delay");
        window.Ask = delegate
        {
            asked++;
            if (asked == 1) link.AccessibilityObject.DoDefaultAction();
            return true;
        };
        link.AccessibilityObject.DoDefaultAction();
        Settle();
        Check(asked == 1 && setup.Asked.Count == 1, "one question and one run, however often it is pressed: " + asked + " " + setup.Asked.Count);
        Check(setup.Asked[0] == "add tv,phones,jbl,buds -Restart", "every ticked speaker that is there: " + setup.Asked[0]);
        Check(!engine.Playing, "the music stops for it");
        Check(link.Text == "Working..." && !link.Enabled, "the link says Working and cannot be pressed: " + link.Text);
        link.AccessibilityObject.DoDefaultAction();
        Key(link, Keys.Enter);
        Check(asked == 1 && setup.Asked.Count == 1, "not by key or screen reader either");
        setup.There = setup.Works = true;
        Finish(0);
        Check(engine.Playing && !setup.Busy, "and it plays again, because it was playing");

        engine.Playing = false;
        Tick(1000);
        Check(Said("Take it out of Windows") == "Adds no delay", "attached: " + Said("Take it out of Windows"));
        Answer(true);
        Press("JBL Charge 5 Take it out of Windows");
        Check(questions[0].StartsWith("Take the equalizer out of Windows?") && questions[0].Contains("sound stops for a few seconds"), "taking it out is asked too");
        Check(setup.Asked[1] == "remove -Restart", "and takes all of it out: " + setup.Asked[1]);
        setup.There = setup.Works = false;
        List<Speaker> radio = engine.Speakers.FindAll(delegate(Speaker s) { return s.Kind == SpeakerKind.Bluetooth && s.Connected; });
        foreach (Speaker s in radio) s.Kind = SpeakerKind.Wired;
        Finish(0);
        Check(!engine.Playing && Line() == "Done. The equalizer is out of Windows.", "it was off, so it stays off: " + Line());
        foreach (Speaker s in radio) s.Kind = SpeakerKind.Bluetooth;
        Settle();

        // closing in the middle
        Answer(true);
        Press("JBL Charge 5 Remove that delay");
        engine.Playing = false;
        window.Close();
        setup.Finish(0);
        Check(window.IsDisposed, "closing in the middle of it is no trouble");
    }

    static void InsideResults()
    {
        Panel();
        setup.Aged = true;
        Tick(1000);
        Answer(true);
        Press("JBL Charge 5 Switch it on again");
        Check(Said("Working...") == "After the update the equalizer has to be switched on again." && questions.Count == 1 && setup.Asked[setup.Asked.Count - 1].StartsWith("add "),
              "in the old folder: said, one question, then it is added: " + Said("Working..."));
        setup.Aged = false;
        Finish(0);
        string[] texts = { "0", "Done. Is a Bluetooth speaker silent? Switch it off and on.", "1", "It did not work. Everything is as before.",
            "2", "It did not work.", "4", "It did not work.", "5", "Another program already changes the sound of a speaker. It was left alone.",
            "6", "It is not possible on one of the speakers.", "1223", "You said no to Windows. Nothing was changed.",
            "3010", "Restart the PC to finish.", "-1", "It did not work.", "7", "Not everything was put back. Please try again." };
        for (int i = 0; i < texts.Length; i += 2)
        {
            engine.Playing = i % 4 == 0;
            bool was = engine.Playing;
            Answer(true);
            Press("JBL Charge 5 Remove that delay");
            Finish(int.Parse(texts[i]));
            Check(Line() == texts[i + 1] && questions.Count == 1 && engine.Playing == was && !setup.Busy, "exit code " + texts[i] + ": " + Line());
        }
        // after 7 the settings file may be gone already, so it is offered all the same
        Check(Said("Take it out of Windows") == "A part of the equalizer is still in Windows.", "after 7 it can be tried again");
        Answer(true);
        Press("JBL Charge 5 Take it out of Windows");
        Finish(0);
        Check(!Missing("JBL Charge 5 Remove that delay"), "and once it is out, the offer to add is back");

        foreach (bool yes in new bool[] { false, true })
        {
            engine.Playing = true;
            int before = setup.Asked.Count;
            Answer(true, yes);
            Press("JBL Charge 5 Remove that delay");
            window.Hide();
            Finish(3);
            Check(questions.Count == 2 && questions[1] == "No first: Windows only accepts sound add-ons signed by Microsoft unless a setting is changed. Allow it for this PC? Other programs could then add unsigned sound add-ons too. You can undo this by removing the equalizer.",
                  "code 3 brings the hidden window back with the second question, No first");
            if (!yes)
            {
                Check(setup.Asked.Count == before + 1 && engine.Playing && !setup.Busy && Line() == "Nothing was changed.", "No: nothing more runs: " + Line());
                continue;
            }
            Check(setup.Asked.Count == before + 2 && setup.Asked[before + 1] == setup.Asked[before] + " -AllowUnsigned" && !engine.Playing && setup.Busy,
                  "Yes: the same again with -AllowUnsigned: " + setup.Asked[setup.Asked.Count - 1]);
            Finish(0);
            Check(engine.Playing && Line() == "Done. Is a Bluetooth speaker silent? Switch it off and on.", "then it plays again: " + Line());
        }
    }

    static void InsideStates()
    {
        Panel();
        const string Good = "Adds no delay", Out = "Take it out of Windows";
        setup.There = true;
        engine.Playing = true;
        Tick(6000);
        Check(Said(Out) == Good, "attached: " + Said(Out));
        S("jbl").InsideFailed = true;      // the engine says so
        Tick(1000);
        Check(Said(Out) == "Windows is not using this equalizer, so it adds the delay again." && !Line().Contains("Windows"), "Windows does not use it: said here, no headline: " + Said(Out) + " " + Line());
        S("jbl").InsideFailed = false;
        Tick(1000);
        Check(Said(Out) == Good, "after Stop it gets another chance: " + Said(Out));

        // the limiter reading of the speaker played straight into
        S("jbl").Direct = true;
        Settle();
        Check(!Find("JBL Charge 5 limiter").Visible, "played straight into it, nothing in Windows: " + Limits());
        setup.Works = true;
        Tick(1000);
        Check(Limits().EndsWith("now 3.2 dB") && Find("JBL Charge 5 limiter").Visible, "working inside Windows: " + Limits());

        S("jbl").Connected = false;
        setup.There = false;
        Tick(1000);
        Check(!Offer("Remove that delay").Enabled, "nothing to add to a speaker that is not there");
    }

    // The sound for the lights on another computer.
    static void Other()
    {
        Control send = Find("Send my sound to the other computer");
        sending.Clock += 1000;
        Press(send.AccessibleName);
        Check(sending.Starts == 1 && send.Text == "Stop" && send.AccessibleDescription == "Starting" && File.Exists(FakeSending.Memory), "Send my sound starts it");
        sending.Up = true;
        sending.Clock += 1000;
        Thread.Sleep(1000);
        Settle();
        Check(send.AccessibleDescription == "On" && Line() == "Sending on", "it is on");
        string status = Path.Combine(Path.GetDirectoryName(Part.Exe), "send-status.txt");
        File.WriteAllText(status, "text=Looking for the other computer. Start RaveScreen on it, press D and choose Other computer.\n");
        Thread.Sleep(1000);
        Settle();
        File.Delete(status);
        Check(send.AccessibleDescription.StartsWith("Looking for the other"), "it says what it is doing");
        foreach (int width in new int[] { 1200, 390 })
        {
            Size(width, 844);
            Take("send", "-" + width + ".png");
        }
        ((Page)Find("Speakers")).AutoScrollPosition = new Point(0, 5000);
        Settle();
        Take("send-end", "-390.png");

        window.Close();
        Check(sending.Closes == 1 && File.Exists(FakeSending.Memory), "closing the window rests it and keeps that he wanted it");
        Open();
        Check(sending.Starts == 1, "the next start goes on sending");
        sending.Clock += 20000;
        Settle();
        Check(Line() == "The sender did not start.", "a sender that does not start is said: " + Line());
        Press("Send my sound to the other computer");
        sending.Up = true;
        sending.Clock += 1000;
        Settle();
        Press("Stop sending my sound to the other computer");
        Check(sending.Closes == 1 && !File.Exists(FakeSending.Memory), "Stop asks it to close and forgets it");
        sending.Up = false;
        sending.Clock += 1000;
        Settle();
        Check(Line() == "Sending off", "it is off");
        window.Close();
        Open();
        Check(sending.Starts == 0, "then the next start does not send");
        sending.Installed = false;
        sending.Clock += 1000;
        Settle();
        Check(!Find("Send my sound to the other computer").Visible, "no lights program, no such line");
    }

    static void Messages()
    {
        foreach (Speaker s in engine.Speakers) { s.Connected = s.Measured = true; s.Problem = ""; }
        Check(Line() == "Press Speakers to start", "at rest, nothing playing: " + Line());
        Settle();
        engine.Playing = true;
        Settle();
        Check(Line() == "Playing in sync", "playing: " + Line());
        S("tv").Measured = false;
        Settle();
        Check(Line() == "Press Sync to line up SONY TV *30 (NVIDIA High Definition Audio)", "one was never measured: " + Line());
        S("jbl").Connected = false;
        Settle();
        Check(Line() == "JBL Charge 5 is not connected. Switch it on.", "a lost Bluetooth speaker: " + Line());
        S("jbl").Connected = true;
        S("tv").Connected = false;
        Settle();
        Check(Line().EndsWith("is not connected. Switch it on or check the cable."), "a lost screen: " + Line());
        engine.Message = "No sound is coming in. Check the source.";
        engine.MessageIsProblem = true;
        Settle();
        Check(Line() == engine.Message, "a problem comes first");
        engine.Message = "";
        engine.MessageIsProblem = false;
        Settle();
        Check(Line().EndsWith("is not connected. Switch it on or check the cable."), "solved, the next one shows");

        Press("Sync speakers");
        Check(Line() == engine.Testing && engine.Testing.Length > 0 && !Find("Sync speakers").Enabled, "Sync starts a test and greys the test buttons");
        Press("Cancel the test");
        Check(engine.Testing.Length == 0 && !Find("Cancel the test").Visible, "Cancel ends it");
        if (!Missing("Auto EQ all speakers")) Press("Auto EQ all speakers");
        Check(engine.Testing == "Listening to every ticked speaker", "Auto EQ all does them all");
        engine.CancelTest();
        Settle();
        foreach (Speaker s in engine.Speakers) s.On = false;
        Settle();
        Check(Line() == "Add a speaker to start" && Rows() == "", "nobody ticked: " + Line());
        engine.Speakers = new List<Speaker>();
        Settle();
        Check(Line() == "No speaker found. Connect one and it shows up here.", "nothing connected: " + Line());
        engine.SetSource("only");
        engine.Add("only", "Only one", SpeakerKind.Wired, false, 0.5f, 40, 0);
        Settle();
        Check(Line().StartsWith("No speaker found."), "the sound source alone cannot be added either");
        engine.SetSource("");
        Settle();
        Check(Line() == "Add a speaker to start", "one to add: " + Line());
    }

    // Never pressed here: it opens the browser.
    static void Update()
    {
        Mock(3);
        Control get = Find("Get the new version");
        Check(Line() == "Playing in sync" && !get.Visible, "a newer version waits while music plays");
        engine.Playing = lights.Up = false;
        lights.Clock += 1000;
        Size(390, 844);
        Take("update", "-390.png");
        Size(1920, 1000);
        Take("update", ".png");
        Check(Line() == "Version 3.0.1 is out" && get.Visible && get.TabStop, "stopped, as on opening, it is offered: " + Line());
        engine.Sync();
        Settle();
        Check(!get.Visible && Find("Cancel the test").Visible, "a test comes first");
        engine.CancelTest();
        engine.Speakers = new List<Speaker>();
        Settle();
        Check(!get.Visible, "so does having no speaker");
    }

    // The speakers can be listed before the window is there; showing it then arranges the line once more.
    // ---- Music and DJ start ----

    static string DjFolder { get { return AppDomain.CurrentDomain.BaseDirectory; } }

    // DJ start sees a made-up computer.
    static void Aside()
    {
        File.Delete(Path.Combine(DjFolder, "dj-undo.json"));
        DjStartPage.Memory = Path.Combine(DjFolder, "dj-programs.txt");
        DjStart.Running = delegate { return new List<DjProc>(); };
        DjStart.Titled = delegate { return new string[0]; };
        DjStart.About = delegate { return new string[] { "", "" }; };
        DjStart.OpenWindows = delegate { return new IntPtr[0]; };
        DjStart.Ask = delegate { };
        DjStart.Start = delegate { };
        DjStart.Power = delegate { return ""; };
        DjStart.Rekordbox = delegate { return new string[] { "none", "7.2.14" }; };
        DjStart.Charger = delegate { return true; };
        DjStart.Sound = delegate { return true; };
        DjStart.FreeMemory = DjStart.FreeDisk = delegate { return 9L << 30; };
        DjStart.Controller = delegate { throw new IOException(); };
    }

    static T One<T>() where T : Control
    {
        foreach (Control c in root.Controls) if (c is T) return (T)c;
        return null;
    }

    static string Says(string way) { return Find(way).AccessibleDescription; }

    static void Until(string way, string state)
    {
        for (int i = 0; i < 100 && Says(way) != state; i++) { Settle(); Thread.Sleep(20); }
        Check(Says(way) == state, way + " says \"" + state + "\": " + Says(way));
    }

    static void Pages()
    {
        Page main = One<Page>();
        Check(One<MusicPage>() == null && One<DjStartPage>() == null && !music.Asked, "nothing of Music or DJ start is built or read before it is needed");
        Check(Says("Music") == "Syncs your songs" && Says("DJ start") == "For the laptop", "what they say then: " + Says("Music") + ", " + Says("DJ start"));

        music.Hold = true;
        Press("Music");
        MusicPage songs = One<MusicPage>();
        Check(songs.Visible && !main.Visible && !One<MessageLine>().Visible && songs.Bounds == root.ClientRectangle, "Music stands in place of all the rest: " + songs.Bounds);
        Check(Says("Music") == "Counting", "it looks for new songs at once: " + Says("Music"));
        engine.Sync();
        Settle();
        Check(One<MessageLine>().Visible && songs.Top == One<MessageLine>().Height && Find("Cancel the test").Visible, "a test and its Cancel stay in sight there: " + songs.Top);
        engine.CancelTest();
        Settle();
        Check(!One<MessageLine>().Visible && songs.Top == 0, "and go again");
        Press("Back to lights and speakers");
        Check(main.Visible && !songs.Visible && Find("Music").Focused, "Back: the keyboard is on Music again");
        Until("Music", "Songs for your laptop");      // nobody waits for that count: it ended

        music.Hold = false;
        Press("Music");
        Check(One<MusicPage>() == songs, "opened again it is the same page");
        Until("Music", "20 new songs");
        music.HoldRun = true;
        Press("Sync");
        Until("Music", "Sending 5 of 20");
        Key(songs.Controls[0], Keys.Escape);
        Settle();
        Check(main.Visible && Says("Music") == "Sending 5 of 20" && Find("Music").AccessibilityObject.Value == "25%", "Escape goes back too, and the songs travel on: " + Says("Music"));
        window.Hide();
        music.HoldRun = false;
        Until("Music", "Sent");      // also with the window away
        window.Show();

        Press("DJ start");
        DjStartPage dj = One<DjStartPage>();
        Check(dj.Visible && !main.Visible && !songs.Visible, "DJ start stands in place of all the rest");
        Press("This computer is my PC. Change: It is my laptop", dj);      // Music has one of that name too
        Press("Back to lights and speakers", dj);
        Check(main.Visible && !dj.Visible && Find("DJ start").Focused && Says("DJ start") == "Off", "Back: " + Says("DJ start"));
        Check(music.OnLaptop && Says("Music") == "Syncs your songs", "Music says nothing old after he chose the other computer: " + Says("Music"));
        Press("Music");
        Check(songs.AccessibleName == "Music from your PC", "and knows it when it comes up: " + songs.AccessibleName);
        Until("Music", "All on your laptop");
        Press("Back to lights and speakers");
        music.OnLaptop = false;

        foreach (int dpi in new int[] { 96, 144 })
            foreach (int width in new int[] { 1920, 420, 360 })      // 360: as narrow as it gets
            {
                Ui.SetDpi(dpi);
                Size(width == 1920 ? 1920 : width * dpi / 96, width == 1920 ? 1010 : 900 * dpi / 96);
                foreach (string way in new string[] { "", "Music", "DJ start" })
                {
                    music.OnLaptop = way == "DJ start";      // there it has all its parts
                    if (way != "") { Press(way); Thread.Sleep(100); Settle(); }
                    string at = "joined-" + (way == "" ? "main" : way.Replace(" ", "")) + "-" + width + "-" + dpi * 100 / 96;
                    Shot(at + ".png");
                    Layout(at);
                    if (way != "") Press("Back to lights and speakers", way == "Music" ? (Control)songs : dj);
                }
            }
    }

    // A copy without the Google key: no Music, and DJ start has its place.
    static void NoMusic()
    {
        FakeMusic.There = false;
        foreach (int width in new int[] { 1920, 390 })
        {
            window.Dispose();
            Open();
            Ui.SetDpi(width == 1920 ? 120 : 96);
            Mock(3);
            Size(width, width == 1920 ? 1032 : 780);
            window.StartAuto();
            Control dj = Find("DJ start"), lights = Find("Lights, on or off"), play = Find("Speakers, play or stop");
            Check(Missing("Music") && typeof(MusicWork).GetField("auto", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(music) == null, width + ": without the key no Music, and nothing by itself");
            Check(dj.Left == lights.Left && dj.Right == play.Right, width + ": DJ start fills the row: " + dj.Bounds);
            Shot("app-nomusic-" + width + ".png");
            Layout("no music " + width);
            Press("DJ start");
            Press("Back to lights and speakers");
            Check(dj.Focused, width + ": DJ start opens and closes as before");
        }
        FakeMusic.There = true;
    }

    static void PagesWithTheApp()
    {
        Press("Music");
        Until("Music", "20 new songs");
        music.HoldRun = true;
        Press("Sync");
        Until("Music", "Sending 5 of 20");
        Stopwatch time = Stopwatch.StartNew();
        window.Close();
        Check(music.Ran && time.ElapsedMilliseconds < 1000, "quitting in the middle of a sync ends it and does not hang: " + time.ElapsedMilliseconds + " ms");

        // In the middle of a slow write into rekordbox: he quits, the write being Auto's and the page never opened; then Windows shuts down.
        foreach (bool shutdown in new bool[] { false, true })
        {
            string how = shutdown ? "shutdown: " : "quitting: ", said = "";
            Open();
            music.Late = true;
            if (shutdown) { Press("Music"); Until("Music", "20 new songs"); Press("Sync"); window.Hide(); }
            else new Thread(delegate() { Auto.ByHand(music.Write); }) { IsBackground = true }.Start();
            while (!music.Writing) Thread.Sleep(5);
            IntPtr handle = window.Handle;
            Control way = Find("Music");
            // At the end of the write, from another thread: the window's own waits. 4 s: longer than what only stops may take.
            using (new System.Threading.Timer(delegate { said = window.Visible + " " + way.AccessibleDescription; music.Late = false; }, null, 4000, -1))
            {
                time.Restart();
                if (shutdown) Check(SendMessage(handle, 0x11, IntPtr.Zero, IntPtr.Zero) != IntPtr.Zero, how + "Windows may go on afterwards");
                else window.Close();
            }
            Check(time.ElapsedMilliseconds >= 3500 && time.ElapsedMilliseconds < 6000 && !music.Writing, how + "the write ends first: " + time.ElapsedMilliseconds + " ms");
            Check(said == "True Finishing rekordbox, a few seconds", how + "the window says so: " + said);
        }
        Settle();
        Check(Says("Music") != MusicPage.Finishing, "the shutdown was called off: " + Says("Music"));

        File.WriteAllText(Path.Combine(DjFolder, "dj-undo.json"), "{}");
        Open();
        music.OnLaptop = true;
        music.Lists = "Do not open rekordbox now. It could not be put back.";
        Until("Music", "Do not open rekordbox now");
        music.Lists = "";
        Until("Music", "Syncs your songs");
        Check(Says("DJ start") == "Still on" && One<DjStartPage>() == null, "left on last time, it says so at the start: " + Says("DJ start"));
        File.Delete(Path.Combine(DjFolder, "dj-undo.json"));
    }

    static void Early()
    {
        window.Close();
        window.Dispose();
        Start();      // as in the app: nothing lays it out again once it shows
        Settle();
        Control get = Find("Get the new version");
        Check(Line() == "Version 3.0.1 is out" && get.Visible && get.Parent.Width - get.Right == Ui.S(4),
              "offered from the start, it stands after the words: " + get.Bounds + " in " + get.Parent.Width + " " + Line());
    }

    static void Scrolling()
    {
        Size(390, 600);
        ScrollableControl page = (ScrollableControl)Find("Speakers");
        Press("JBL Charge 5 equalizer");
        foreach (string part in new string[] { "31 Hz", "fine-tune timing" })
        {
            Control c = Find("JBL Charge 5 " + part);
            string value = c.AccessibilityObject.Value;
            page.AutoScrollPosition = new Point(0, 100);
            SendMessage(c.Handle, Wheel, (IntPtr)(-120 << 16), IntPtr.Zero);
            Check(c.AccessibilityObject.Value == value && page.AutoScrollPosition.Y < -100, "the wheel over " + part + " scrolls: " + c.AccessibilityObject.Value + " " + page.AutoScrollPosition.Y);
        }
        Press("Close the equalizer");
        page.AutoScrollPosition = new Point(0, 0);
        Control volume = Find("JBL Charge 5 volume");
        int top = volume.Top;
        page.AutoScrollPosition = new Point(0, 300);
        page.PerformLayout();
        Settle();
        Check(page.AutoScrollPosition.Y == -300 && volume.Top == top - 300, "laying out again keeps the scroll position");
        float before = V("jbl");
        SendMessage(page.Handle, Wheel, (IntPtr)(-120 << 16), IntPtr.Zero);
        SendMessage(volume.Handle, Wheel, (IntPtr)(-120 << 16), IntPtr.Zero);
        Check(V("jbl") == before, "a slider passing under the mouse while the page scrolls stays put");
        page.AutoScrollPosition = new Point(0, 300);
        Settle();
        SendMessage(volume.Handle, Wheel, (IntPtr)(120 << 16), IntPtr.Zero);
        Check(V("jbl") == before && page.AutoScrollPosition.Y > -300, "on a page that scrolls, the wheel over a row scrolls: " + V("jbl") + " " + page.AutoScrollPosition.Y);

        page.AutoScrollPosition = new Point(0, 0);
        Control last = Find("Remove OnePlus Buds");
        last.Focus();
        Check(page.AutoScrollPosition.Y == 0, "a click does not scroll the page under the mouse");
        volume.Focus();
        Ctl.Keyboard = true;
        last.Focus();
        Point at = page.PointToClient(last.PointToScreen(Point.Empty));
        Check(at.Y >= 0 && at.Y + last.Height <= page.Height, "the keyboard brings its control into view");
        Ctl.Keyboard = false;

        Control strip = Find("Scroll");
        window.Poll();
        Check(strip.Visible && strip.Right == page.Right && strip.Width == page.Width - page.ClientSize.Width && strip.Height == page.Height,
              "the scroll bar lies exactly over the grey one");
        page.AutoScrollPosition = new Point(0, 0);
        window.Poll();
        SendMessage(strip.Handle, Down, (IntPtr)1, At(4, strip.Height - 2));      // below the thumb: a page down
        SendMessage(strip.Handle, Up, IntPtr.Zero, At(4, strip.Height - 2));
        int far = page.AutoScrollPosition.Y;
        Check(far < -300, "a click under the thumb scrolls down");
        SendMessage(strip.Handle, Wheel, (IntPtr)(120 << 16), IntPtr.Zero);
        Check(page.AutoScrollPosition.Y == far + 120, "the wheel works over the scroll bar");
        page.AutoScrollPosition = new Point(0, 0);
        window.Poll();
        int end = page.ClientSize.Height - page.DisplayRectangle.Height;
        SendMessage(strip.Handle, Down, (IntPtr)1, At(4, 12));                    // hold the thumb and pull it to the end
        SendMessage(strip.Handle, Move, (IntPtr)1, At(4, strip.Height));
        SendMessage(strip.Handle, Up, IntPtr.Zero, At(4, strip.Height));
        Check(page.AutoScrollPosition.Y == end, "pulling the thumb down reaches the end");
        SendMessage(strip.Handle, Move, IntPtr.Zero, At(4, 12));
        Check(page.AutoScrollPosition.Y == end, "letting go lets go");
        Size(1200, 900);
        Check(!strip.Visible, "a big window does not scroll");
    }

    // What Windows sends when the window is dragged to a screen at 200 %.
    static void DpiChange()
    {
        root.Dock = DockStyle.Fill;
        Rectangle want = new Rectangle(-12000, -12000, 1440, 960);
        GCHandle rect = GCHandle.Alloc(new int[] { want.Left, want.Top, want.Right, want.Bottom }, GCHandleType.Pinned);
        SendMessage(window.Handle, 0x02E0, (IntPtr)(192 << 16 | 192), rect.AddrOfPinnedObject());
        rect.Free();
        Settle();
        Check(window.Bounds == want && Ui.Dpi == 192 && Find("Remove JBL Charge 5").Height == 88, "192 dpi: bounds " + window.Bounds + ", a link is 88 px high");
        Layout("192 dpi");
        Shot("app-dpi192.png");
    }

    // They must not keep making garbage.
    static void QuietTicks()
    {
        engine.Playing = true;
        Press("JBL Charge 5 equalizer");
        for (int i = 0; i < 40; i++) window.Poll();
        AppDomain.MonitoringIsEnabled = true;
        long before = AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize;
        for (int i = 0; i < 5000; i++) window.Poll();
        long made = AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize - before;
        Check(made < 100000, "5000 quiet ticks allocated " + made + " bytes");
    }

    // Ten seconds of music on his screen's size, painted by the window's own timer.
    static int Cpu()
    {
        Open();
        Ui.SetDpi(120);
        Mock(3);
        Size(1920, 1000);
        // Windows does not paint what is off the screen, so it lies on it, unseen and out of the mouse's way
        window.Opacity = 0;
        SetWindowLong(window.Handle, -20, GetWindowLong(window.Handle, -20) | 0x20);
        window.Bounds = new Rectangle(0, 0, 1920, 1040);
        int paints = 0;
        Find("SONY TV volume").Paint += delegate { paints++; };
        Random r = new Random(1);
        Stopwatch time = Stopwatch.StartNew();
        TimeSpan before = Process.GetCurrentProcess().TotalProcessorTime;
        while (time.ElapsedMilliseconds < 10000)
        {
            foreach (Speaker s in engine.Speakers) s.Level = (float)Math.Pow(10, -r.NextDouble() * 1.5);
            Application.DoEvents();
            Thread.Sleep(10);
        }
        double used = (Process.GetCurrentProcess().TotalProcessorTime - before).TotalMilliseconds / time.ElapsedMilliseconds;
        Console.WriteLine("playing: " + (used * 100).ToString("0.0") + " % of one core, " + paints + " paints of one row in 10 s");
        window.Close();
        return 0;
    }
}
