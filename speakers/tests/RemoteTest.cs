// The keys, the lights window's commands, the shared State block, the Lights switch and the message line. Stub engine, no sound,
// nothing started. Prints one line per check and returns the number of failures.
using System;
using System.Drawing;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using RaveSpeakers;

static class RemoteTest
{
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr window, int message, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window, int message, IntPtr w, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string name);

    static int fails;
    static Engine engine;
    static FakeLights lights;
    static FakeMicrophone mic;
    static MainWindow window;
    static MemoryMappedViewAccessor block;

    static void Check(bool ok, string text)
    {
        if (!ok) fails++;
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + text);
    }

    static Speaker S(string id) { return engine.Speakers.Find(delegate(Speaker s) { return s.Id == id; }); }
    static float V(string id) { return engine.GetVolume(S(id)); }
    static void Set(string id, float v) { engine.SetVolume(S(id), v); }
    static bool Near(float a, double b) { return Math.Abs(a - b) < 0.0005; }
    static int Int(int at) { return block.ReadInt32(at); }

    static string Text()
    {
        foreach (Control c in window.Controls[0].Controls) if (c is MessageLine) return c.AccessibleName;
        return "";
    }

    static void Command(int n)
    {
        SendMessage(window.Handle, RegisterWindowMessage("RaveSpeakers.Command"), (IntPtr)n, IntPtr.Zero);
        Application.DoEvents();
    }

    static void Key(Keys key, bool held)
    {
        PostMessage(window.Handle, 0x100, (IntPtr)(int)key, (IntPtr)(held ? 0x40000001 : 1));
        Application.DoEvents();
    }
    static void Key(Keys key) { Key(key, false); }

    // A second later, so the lights are looked at again.
    static void Later(int ms) { lights.Clock += ms; window.Poll(); }

    static Control Find(Control from, string name)
    {
        foreach (Control c in from.Controls)
        {
            if (c.AccessibleName == name) return c;
            Control d = Find(c, name);
            if (d != null) return d;
        }
        return null;
    }

    [STAThread]
    static int Main()
    {
        engine = new Engine();
        lights = new FakeLights();
        Leaving.Memory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "close.txt");
        File.WriteAllText(Leaving.Memory, "quit");
        Check(!Remote.Listening, "no window yet: nobody listens");
        Open();
        using (MemoryMappedFile file = MemoryMappedFile.OpenExisting("Local\\RaveSpeakers.State"))
        using (block = file.CreateViewAccessor())
        {
            Check(window.Text == "Pregame" && window.Tray.Text == "Pregame", "title");
            Volumes();
            State();
            Commands();
            Away();
            Keyboard();
            LightsSwitch();
            Notices();
            MicrophoneMode();
            Closing();
            Hiding();
            Ending();
            Check(Int(0) == 0, "closed: the block says nobody is there");
        }
        Console.WriteLine(fails + " failures");
        return fails;
    }

    static void Open()
    {
        window = new MainWindow(engine, lights, mic = new FakeMicrophone(lights), new FakeSending(), new News());
        window.StartPosition = FormStartPosition.Manual;
        window.Location = new Point(-12000, -12000);
        window.ShowInTaskbar = false;
        window.Show();
        Application.DoEvents();
    }

    static void Volumes()
    {
        Set("tv", 0.55f); Set("phones", 0.4f); Set("jbl", 0.72f); Set("buds", 0.3f); Set("boat", 0.8f); Set("cable", 1);
        Remote.Scale(engine, true);
        Check(Near(V("tv"), 0.605) && Near(V("phones"), 0.44) && Near(V("jbl"), 0.792) && Near(V("buds"), 0.33), "louder: all by 1.1");
        Check(V("boat") == 0.8f && V("cable") == 1, "unplugged and unticked stay");
        Remote.Scale(engine, false);
        Check(Near(V("tv"), 0.55) && Near(V("jbl"), 0.72), "quieter: back again");

        Set("jbl", 0.95f);
        Remote.Scale(engine, true);
        Check(V("jbl") <= 1 && Near(V("jbl"), 1) && Near(V("tv") / V("jbl"), 0.55 / 0.95), "the loudest stops at 100% and the balance stays");
        float tv = V("tv");
        Remote.Scale(engine, true);
        Check(Near(V("tv"), tv) && Near(V("jbl"), 1), "louder at 100% changes nothing");

        Set("tv", 0); Set("phones", 0.5f); Set("jbl", 0.72f);
        Remote.Scale(engine, true);
        Check(V("tv") == 0 && Near(V("phones"), 0.55), "one at 0 stays at 0");
        Set("tv", 0); Set("phones", 0); Set("jbl", 0); Set("buds", 0);
        Remote.Scale(engine, false);
        Check(V("tv") == 0 && V("jbl") == 0, "quieter at 0 stays 0");
        Remote.Scale(engine, true);
        Check(Near(V("tv"), 0.05) && Near(V("jbl"), 0.05), "louder from all silent brings them back");
        Set("tv", 0.55f); Set("phones", 0.4f); Set("jbl", 0.72f); Set("buds", 0.3f);
    }

    static void State()
    {
        window.Poll();
        byte[] head = new byte[8];
        block.ReadArray(0, head, 0, 8);
        Check(BitConverter.ToString(head) == "52-4C-53-54-01-00-00-00", "magic and version: " + BitConverter.ToString(head));
        Check(Int(8) == 0 && Int(12) == 5 && Int(16) == 72 && Int(20) == 0, "stopped, 5 ticked, loudest 72, limiter not on for all: "
              + Int(8) + " " + Int(12) + " " + Int(16) + " " + Int(20));
    }

    static void Commands()
    {
        engine.Playing = true;
        window.Poll();
        Check(Text() == "boAt Stone 1200F is not connected. Switch it on.", "a speaker gone while playing: red");
        Command(3);
        Check(Text().StartsWith("Speakers "), "one that is away does not swallow the short notices: " + Text());
        Command(2);
        Thread.Sleep(2100);
        window.Poll();
        Check(Text() == "boAt Stone 1200F is not connected. Switch it on.", "then the red is there again");
        S("boat").Connected = true;
        Set("boat", 0.6f);
        S("buds").Problem = "";
        window.Poll();
        Check(Text() == "boAt Stone 1200F is back", "it comes back: said for a moment: " + Text());
        Thread.Sleep(2100);
        window.Poll();
        Check(!Text().StartsWith("boAt"), "back again: the red goes");
        engine.Playing = false;
        Command(1);
        Check(engine.Playing && Int(8) == 1 && Text() == "Speakers on", "1 plays");
        Command(1);
        Check(!engine.Playing && Int(8) == 0 && Text() == "Speakers off", "1 stops");
        Command(2);
        Check(Near(V("jbl"), 0.72 / 1.1) && Text() == "Speakers 65%" && Int(16) == 65, "2 quieter: " + Text());
        Command(3);
        Check(Near(V("jbl"), 0.72) && Text() == "Speakers 72%", "3 louder");
        Command(4);
        Check(engine.Testing.Length > 0 && Text() == engine.Testing, "4 syncs");
        Command(4);
        Check(engine.Testing == "", "4 again cancels");
        Command(5);
        Check(engine.Testing == "Listening to every ticked speaker", "5 Auto EQ for all ticked");
        engine.CancelTest();
        Command(6);
        Check(S("tv").LimiterOn && S("jbl").LimiterOn && Int(20) == 1 && Text() == "Limiter on", "6 some were off: all on");
        Command(6);
        Check(!S("tv").LimiterOn && !S("jbl").LimiterOn && S("cable").LimiterOn && Int(20) == 0 && Text() == "Limiter off", "6 again: all ticked off");
        window.WindowState = FormWindowState.Minimized;
        Command(2);
        Check(Int(16) == 65, "the block is written while minimised");
        Command(7);
        Check(window.WindowState == FormWindowState.Normal, "7 brings the window up");
        Command(99);
        Check(!engine.Playing && engine.Testing == "", "an unknown number does nothing");
    }

    // Every ticked speaker away: it waits, and says so. Coming back is said, adding is not.
    static void Away()
    {
        foreach (Speaker s in engine.Speakers) s.Connected = false;
        window.Poll();
        Command(1);
        Switch speakers = (Switch)Find(window, "Speakers, play or stop");
        Check(engine.Playing && Text().StartsWith("Waiting for your speakers") && speakers.Under == "Waiting",
              "all away: it says it waits, not that it plays: " + Text() + " / " + speakers.Under);
        S("jbl").Connected = true;
        window.Poll();
        Check(Text() == "JBL Charge 5 is back" && speakers.Under == "On", "the first one is back: " + Text() + " / " + speakers.Under);
        S("tv").On = false;
        window.Poll();
        S("tv").Connected = true;
        window.Poll();
        S("tv").On = true;
        window.Poll();
        Check(!Text().StartsWith("SONY"), "adding a speaker is not a return: " + Text());
        engine.Playing = false;
        foreach (Speaker s in engine.Speakers) s.Connected = true;
        window.Poll();

        float was = V("tv");
        window.WindowState = FormWindowState.Minimized;
        S("tv").Connected = false;
        Command(2);
        S("tv").Connected = true;
        window.Poll();
        Check(Near(V("tv"), was / 1.1), "- from the lights while it was away: it is back turned down too: " + V("tv") + " from " + was);
        Command(7);
    }

    static void Keyboard()
    {
        Key(Keys.P);
        Check(engine.Playing, "P plays");
        Key(Keys.P, true);
        Check(engine.Playing, "a held P does not stop it again");
        Key(Keys.P);
        float v = V("jbl");
        Key(Keys.Add); Key(Keys.Oemplus, true);
        Check(Near(V("jbl"), v * 1.21), "numpad + and main +, which repeats");
        Key(Keys.Subtract); Key(Keys.OemMinus);
        Check(Near(V("jbl"), v), "numpad - and main -");
        Key(Keys.N);
        Check(engine.Testing.Length > 0, "N syncs");
        Key(Keys.N);
        Check(engine.Testing == "", "N cancels");
        Key(Keys.E);
        Check(engine.Testing.Length > 0, "E is Auto EQ");
        engine.CancelTest();
        Key(Keys.O);
        Check(S("jbl").LimiterOn, "O is the limiter");

        Shortcuts table = (Shortcuts)Find(window, "Shortcuts");
        Key(Keys.H);
        Check(table.Visible && table.Open == -1, "H opens the table, drop-downs closed");
        Key(Keys.Tab);
        Check(table.Open == 0, "Tab opens the first drop-down");
        Key(Keys.Tab);
        Check(table.Open == 1, "then the second, alone");
        Key(Keys.Tab);
        Check(table.Open == -1, "then none");
        SendMessage(table.Handle, 0x201, (IntPtr)1, (IntPtr)((138 << 16) | 40));      // the first section row
        Check(table.Open == 0, "a click opens one");
        Key(Keys.Escape);
        Check(!table.Visible, "Esc closes");
        Key(Keys.F1);
        Check(table.Visible && table.Open == -1, "F1 opens");
        table.Tick(Environment.TickCount + 29000);
        Check(table.Visible, "open after 29 s");
        table.Tick(Environment.TickCount + 30000);
        Check(!table.Visible, "closed after 30 s without use");
    }

    static void LightsSwitch()
    {
        Switch s = (Switch)Find(window, "Lights, on or off");
        Key(Keys.L);
        Check(lights.Starts == 1 && s.Checked && s.Under == "Starting" && Text() == "Starting the lights", "L starts the lights");
        s.Press();
        Check(lights.Starts == 1 && lights.Closes == 0, "a second click while starting does nothing");
        lights.Up = true;
        Later(1000);
        Check(s.Under == "On" && Text() == "Lights on", "they appear");
        lights.Up = false;
        Later(500);
        Check(s.Checked, "looked at once a second at most");
        Later(500);
        Check(!s.Checked && s.Under == "Off", "gone by themselves: the switch shows off");

        s.Press();
        Later(20000);
        Check(!s.Checked && Text() == "The lights did not start.", "20 s and nothing: red");
        s.Press();
        lights.Up = true;
        Later(1000);
        s.Press();
        Check(lights.Closes == 1 && s.Under == "Closing" && Text() == "Closing the lights", "off asks them to close");
        Later(19000);
        Check(s.Under == "Closing", "still waiting at 19 s");
        Later(1000);
        Check(s.Checked && s.Under == "On" && Text() == "The lights did not close.", "20 s and still there: red");
        lights.Up = false;
        Later(1000);
        Check(Text() != "The lights did not close.", "it went after all: the red goes");

        lights.Installed = false;
        Later(1000);
        Check(!s.Enabled && s.Under == "Not found", "no RaveScreen.exe: greyed, and says so");
        Key(Keys.L);
        Check(lights.Starts == 3 && Text() == "The lights are missing. Install Pregame again.", "L says it too");
        lights.Installed = true;
        Later(1000);
    }

    static void Notices()
    {
        Command(3);
        Check(Text().StartsWith("Speakers "), "a done notice");
        Thread.Sleep(2100);
        window.Poll();
        Check(!Text().StartsWith("Speakers "), "gone after 2 s");
        engine.Message = "Speakers are in step.";
        window.Poll();
        Check(Text() == "Speakers are in step.", "the engine's good news is a done notice");
        engine.Message = "No sound.";
        engine.MessageIsProblem = true;
        window.Poll();
        Command(3);
        Check(Text() == "No sound.", "a done notice never hides a red one");
        engine.Message = "";
        engine.MessageIsProblem = false;
        window.Poll();
    }

    static void Closing()
    {
        int asked = 0;
        bool answer = false;
        window.Confirm = delegate { asked++; return answer; };
        lights.Up = true;
        Later(1000);
        engine.Playing = true;
        window.Close();
        Check(asked == 1 && window.Visible && lights.Closes == 1, "no: it stays, lights untouched");
        answer = true;
        window.Close();
        Check(asked == 2 && !window.Visible && lights.Closes == 2, "yes: lights off, window closed");
        window.Dispose();

        Open();
        window.Confirm = delegate { asked++; return false; };
        engine.Playing = true;
        Command(8);
        Check(asked == 2 && window.IsDisposed && window.Tray.Icon == null, "the installer's close: no question, and the icon is gone");
    }

    static void Mic(int ms) { mic.Clock += ms; window.Poll(); }

    static void MicrophoneMode()
    {
        Switch s = (Switch)Find(window, "Microphone mode, on or off");
        lights.Up = engine.Playing = false;
        Later(1000);
        Check(!s.Checked && s.Enabled && s.Under == "Off", "no file: off");
        s.Press();
        Check(s.Checked && s.Under == "On" && File.ReadAllText(FakeMicrophone.Ini) == "Mic=True\r\n" && mic.Orders.Count == 0, "lights off: the file is made, nobody is told");
        Check(Text() == "Microphone mode on" && s.AccessibleDescription.StartsWith("The lights hear the room"), "it says so: " + Text());

        File.WriteAllText(FakeMicrophone.Ini, "Screen=2\r\nMonitor=B\u00fchne = 1\r\nMic=True\r\nMicDevice=x\r\nIntensity=1.5\r\n");
        s.Press();
        Check(!s.Checked && File.ReadAllText(FakeMicrophone.Ini) == "Screen=2\r\nMonitor=B\u00fchne = 1\r\nMic=False\r\nMicDevice=x\r\nIntensity=1.5\r\n", "only that one line changes");
        File.WriteAllText(FakeMicrophone.Ini, "Screen=2\r\nMicDevice=True\r\n");
        Mic(1000);
        Check(!s.Checked, "no such line: off");
        s.Press();
        Check(s.Checked && File.ReadAllText(FakeMicrophone.Ini) == "Screen=2\r\nMicDevice=True\r\nMic=True\r\n", "a missing line is added");
        Check(!File.Exists(FakeMicrophone.Ini + ".new"), "nothing else is left lying about");

        using (new FileStream(FakeMicrophone.Ini, FileMode.Open, FileAccess.Write, FileShare.None)) Mic(1000);
        Check(s.Checked, "held by the lights: it stays as it was");
        using (new FileStream(FakeMicrophone.Ini, FileMode.Create, FileAccess.Write, FileShare.ReadWrite)) Mic(1000);
        Check(s.Checked, "empty, being written: it stays as it was");
        File.Delete(FakeMicrophone.Ini);
        Mic(1000);
        Check(!s.Checked, "gone: off");
        FileStream busy = new FileStream(FakeMicrophone.Ini, FileMode.Create, FileAccess.Write, FileShare.None);
        s.Press();
        busy.Dispose();
        Check(!s.Checked && Text() == "Microphone mode did not change", "it cannot be written: said, and still off");
        File.Delete(FakeMicrophone.Ini);

        Key(Keys.L);
        Check(!s.Enabled, "grey while the lights start");
        lights.Up = true;
        Later(1000);
        Check(s.Enabled, "and back when they are there");
        s.Press();
        Check(mic.Orders.Count == 1 && mic.Orders[0] == 1 && !File.Exists(FakeMicrophone.Ini) && s.Under == "Wait", "lights on: they are told 1, the file is theirs");
        s.Press();
        Check(mic.Orders.Count == 1, "a second click while waiting does nothing");
        File.WriteAllText(FakeMicrophone.Ini, "Mic=True\r\n");
        Mic(1000);
        Check(s.Checked && s.Under == "On" && Text() == "Microphone mode on", "they did it");
        engine.Playing = true;
        window.Poll();
        Check(s.AccessibleDescription.StartsWith("Waits while Speakers is on"), "with Speakers on: " + s.AccessibleDescription);
        engine.Playing = false;
        window.Tray.ContextMenuStrip.Items[3].PerformClick();
        Check(mic.Orders.Count == 2 && mic.Orders[1] == 2, "the menu at the icon goes the same way: told 2");
        File.WriteAllText(FakeMicrophone.Ini, "Mic=False\r\n");
        Mic(1000);
        Check(!s.Checked, "off");
        s.Press();
        Mic(3999);
        Check(s.Under == "Wait", "waits up to 4 s");
        Mic(1);
        Check(!s.Checked && s.AccessibleDescription == "No microphone found" && Text() == "No microphone found", "4 s and nothing: " + Text());
        File.WriteAllText(FakeMicrophone.Ini, "Mic=True\r\n");      // key I in the lights
        Mic(1000);
        Check(s.Checked && mic.Failed == "", "switched on in the lights: it shows here, and the fault goes");
    }

    // X leaves everything on; only the ways that mean it end the app.
    static void Hiding()
    {
        int asked = 0, told = 0;
        string said = "";
        bool answer = false;
        engine.Testing = "";
        File.Delete(Leaving.Memory);
        lights = new FakeLights();
        lights.Up = true;
        Open();
        Later(1000);
        window.Confirm = delegate { asked++; answer |= !window.Visible; return false; };
        window.Tell = delegate { told++; };
        engine.Playing = true;
        lights.Closes = 0;
        window.Close();
        Check(!window.Visible && !window.IsDisposed && engine.Playing && lights.Closes == 0 && asked == 0, "X: hidden, everything goes on, no question");
        Check(told == 1 && File.ReadAllText(Leaving.Memory) == "keep" && window.Tray.Icon != null, "the first time it says where it is");
        Command(2);
        Check(Int(16) == (int)Math.Round(Remote.Loudest(engine) * 100) && Text().StartsWith("Speakers ") && Remote.Listening, "hidden, it still takes commands and writes the block");
        Command(7);
        Check(window.Visible, "7 brings it up from hidden");
        window.WindowState = FormWindowState.Minimized;
        window.Close();
        Command(7);
        Check(window.Visible && window.WindowState == FormWindowState.Normal, "also when it was minimised before");
        window.Close();
        Check(!window.Visible && told == 1, "the notice comes once");

        ToolStripItemCollection menu = window.Tray.ContextMenuStrip.Items;
        menu[2].PerformClick();
        Check(!engine.Playing && !((ToolStripMenuItem)menu[2]).Checked && ((ToolStripMenuItem)menu[1]).Checked, "Speakers in the menu stops them, the marks follow");
        menu[1].PerformClick();
        Check(lights.Closes == 1, "Lights in the menu closes them");
        lights.Up = false;
        Later(1000);
        lights.Up = true;
        Later(1000);
        menu[0].PerformClick();
        Check(window.Visible, "Open opens");
        window.Close();
        menu[4].PerformClick();
        Check(asked == 1 && !answer && window.Visible && !window.IsDisposed && lights.Closes == 1, "Quit with something on: brought up first, then asked; no keeps it");
        window.Close();
        Check(!window.Visible && !window.IsDisposed, "after that no, X hides again");
        window.Confirm = delegate { return true; };
        menu[4].PerformClick();
        Check(window.IsDisposed && window.Tray.Icon == null && lights.Closes == 2, "yes: lights off, window and icon gone");
        lights.Up = false;

        Open();
        window.Tell = delegate { told++; };
        window.Close();
        Check(!window.Visible && !window.IsDisposed && told == 1, "the next start does not say it again");

        // a fault from the menu at the icon
        window.Tell = delegate(string title, string text) { told++; said = title + ": " + text; };
        menu = window.Tray.ContextMenuStrip.Items;
        for (int i = 2; i < 4; i++)
        {
            menu[1].PerformClick();
            Later(20000);
            Check(told == i && said == "Pregame: The lights did not start.", "hidden, the lights do not start: said at the icon, every time: " + told + " " + said);
        }
        using (new FileStream(FakeMicrophone.Ini, FileMode.Create, FileAccess.Write, FileShare.None)) menu[3].PerformClick();
        File.Delete(FakeMicrophone.Ini);
        Check(told == 4 && said == "Pregame: Microphone mode did not change", "the same for microphone mode: " + told + " " + said);
        lights.Installed = false;
        menu[1].PerformClick();
        Later(1000);
        lights.Up = false;
        lights.Installed = true;
        Command(7);
        Later(1000);
        told = 0;
        menu[1].PerformClick();
        Later(20000);
        Check(told == 0 && Text() == "The lights did not start.", "with the window there only its line says it: " + told + " " + Text());
        window.Confirm = delegate { asked++; return true; };
        window.Tray.ContextMenuStrip.Items[4].PerformClick();
        Check(window.IsDisposed && asked == 1, "Quit with nothing on: no question");
    }

    static void Ending()
    {
        Open();
        engine.Playing = true;
        window.Confirm = delegate { Check(false, "nobody may be asked"); return false; };
        window.Close();
        Command(8);
        Check(window.IsDisposed && window.Tray.Icon == null && !Remote.Listening, "the installer's close ends a hidden one, unasked");
        engine.Playing = true;
        foreach (bool hidden in new bool[] { false, true })
        {
            Open();
            window.Confirm = delegate { Check(false, "nobody may be asked"); return false; };
            if (hidden) window.Close();
            IntPtr handle = window.Handle;
            IntPtr may = SendMessage(handle, 0x11, IntPtr.Zero, IntPtr.Zero);
            SendMessage(handle, 0x16, (IntPtr)1, IntPtr.Zero);
            Check(may != IntPtr.Zero && window.IsDisposed && window.Tray.Icon == null, "Windows shuts down" + (hidden ? " while it is hidden" : "") + ": it ends");
        }
        engine.Playing = false;
    }
}
