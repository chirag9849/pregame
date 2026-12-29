// DjStartTest.cs: DjStart on a made-up computer. First one read-only look at the real one (the checks, the power
// plan's id, this test's own process), then nothing real is closed, started or changed. It writes only inside its
// own folder beside the exe, deleted at the end. One line per check; the exit code is the number of failures.
// csc /out:DjStartTest.exe /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll music\DjStart.cs music\DjStartTest.cs
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using RaveSpeakers;

static class DjStartTest
{
    static int failures, nextId;
    static string root, folder, plan;
    static List<DjProc> open;
    static List<string> plans, done;          // done: everything that was asked, started or set
    static HashSet<string> refuses, broken;
    static bool stuck;                        // the power plan stays whatever is asked
    static string mode;                       // the power mode
    static bool charger, graphics;            // graphics: Intel's setting is there
    static List<string> lines;                // every powercfg line, in full
    const string Older = "961cc777-2547-4f9d-8174-7d86181b8a7a", Best = "ded574b5-45a0-4f42-8737-46345c09c238",
        Usb = "48e6b7a6-50f5-4782-a5d4-53bb8f07e226", Intel = "3619c3f2-afb2-4afc-b0e9-e7fef372de36";
    const string Mine = "381b4222-f694-41f0-9685-ff5b260df2ee", Ours = "7d1a9c52-3f0e-4b8a-9d64-5b2c8e1f4a30";
    static readonly string[] List = { "OneDrive", "Chat", "Player", "Absent" };
    static Action acting;

    static void Check(bool ok, string text)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + text);
        if (!ok) failures++;
    }

    static DjProc Proc(string name, bool window, string path = null)
    {
        return new DjProc { Id = ++nextId, Name = name, Window = window, Path = path ?? @"X:\example\apps\" + name + ".exe" };
    }

    static string Snap()
    {
        return plan + " | " + mode + " | " + string.Join(",", plans.OrderBy(p => p)) + " | " +
            string.Join(",", open.Where(p => p.Name != "rekordbox").Select(p => p.Name + " " + p.Path).Distinct().OrderBy(p => p));
    }

    static DjStart Fresh()
    {
        folder = Path.Combine(root, Guid.NewGuid().ToString("N"));
        plan = Mine; plans = new List<string> { Mine }; done = new List<string>();
        refuses = new HashSet<string>(); broken = new HashSet<string>(); stuck = false;
        mode = Older; charger = graphics = true; lines = new List<string>();
        open = new List<DjProc>
        {
            Proc("OneDrive", false), Proc("Chat", false), Proc("Chat", true), Proc("Player", true), Proc("Editor", true)
        };
        acting = () => { };
        return new DjStart(folder);
    }

    static void Fake()
    {
        DjStart.CloseWait = DjStart.RekordboxWait = 300;
        DjStart.Running = names => open.Where(p => names.Contains(p.Name, StringComparer.OrdinalIgnoreCase)).ToList();
        DjStart.OpenWindows = id => new IntPtr[0];          // the made-up ids must not meet real ones
        DjStart.Titled = () => open.Where(p => p.Window).Select(p => p.Name).Distinct().ToArray();
        DjStart.Ask = p =>
        {
            acting();
            done.Add("ask " + p.Name);
            if (!refuses.Contains(p.Name)) open.RemoveAll(o => o.Name == p.Name && o.Path == p.Path);
        };
        DjStart.End = p => { done.Add("end " + p.Name); open.RemoveAll(o => o.Id == p.Id); };
        DjStart.Start = (path, args) =>
        {
            done.Add("start " + path + " " + args);
            string name = Path.GetFileNameWithoutExtension(path);
            if (broken.Contains(name)) throw new IOException("no");
            if (!path.Contains(".")) throw new FileNotFoundException();
            if (args == "/shutdown") { if (!refuses.Contains(name)) open.RemoveAll(o => o.Name == name); }
            else open.Add(Proc(name, true, path));
        };
        DjStart.Power = line =>
        {
            string[] a = line.Split(' ');
            if (a[0] == "/getactivescheme") return "Power Scheme GUID: " + plan + "  (" + (plan == Mine ? "Balanced" : "Other") + ")";
            acting();
            done.Add("power " + a[0]);
            lines.Add(line);
            if (a[0] == "/query" && !graphics) return null;
            if (a[0] == "/overlaysetactive") mode = a[1];
            if (a[0] == "/duplicatescheme")
            {
                if (!plans.Contains(a[1]) || plans.Contains(a[2])) return null;     // as on a laptop with no High performance
                plans.Add(a[2]);
            }
            else if (a[0] == "/list") return string.Join(" ", plans);
            else if (a[0] == "/setactive") { if (!plans.Contains(a[1])) return null; if (!stuck) plan = a[1]; }
            else if (a[0] == "/delete") { if (plan == a[1]) return null; plans.Remove(a[1]); }
            return "";
        };
        DjStart.There = path => true;
        DjStart.About = path =>                            // company and description, told by the made-up folder's name
        {
            if (path.Contains("updating")) throw new FileNotFoundException();
            string dir = Path.GetFileName(Path.GetDirectoryName(path));
            return new[] { dir.StartsWith("maker ") ? dir.Substring(6) : null, dir.StartsWith("says ") ? dir.Substring(5) : null };
        };
        DjStart.Rekordbox = () => new[] { @"X:\example\rb\rekordbox.exe", "7.2.14" };
        DjStart.Mode = () => mode;
        DjStart.Charger = () => charger;
        DjStart.FreeMemory = () => 4L << 30;
        DjStart.RekordboxSettings = () => { throw new IOException(); };
    }

    static string Text(IEnumerable<string> lines) { return string.Join(" | ", lines); }

    static void Real()
    {
        var clock = Stopwatch.StartNew();
        List<DjCheck> checks = new DjStart(root).Checks().Result;
        foreach (DjCheck c in checks) Console.WriteLine("      real: {0}  {1}", c.Ok == null ? "unknown" : c.Ok.Value ? "yes" : "no", c.Text);
        Check(checks.Count >= 6 && clock.ElapsedMilliseconds < 3000, "real checks: " + checks.Count + " answers in " + clock.ElapsedMilliseconds + " ms");
        Check(Regex.IsMatch(DjStart.Power("/getactivescheme") ?? "", "[0-9a-f]{8}-[0-9a-f]{4}-"), "real power plan can be read");
        using (Process me = Process.GetCurrentProcess())
        {
            DjProc p = DjStart.Running(new[] { me.ProcessName }).FirstOrDefault(x => x.Id == me.Id);
            Check(p != null && p.Path.EndsWith("DjStartTest.exe") && p.Store == null, "real process reading gives the path");
            Check(("" + DjStart.About(Environment.SystemDirectory + "\\kernel32.dll")[0]).Contains("Microsoft"), "real company name can be read");
        }
        Console.WriteLine("      real: laptop guess " + DjStart.IsLaptop());
    }

    static void OnOff()
    {
        DjStart dj = Fresh();
        string before = Snap(), file = Path.Combine(folder, "dj-undo.json");
        bool early = false;
        acting = () => early |= !File.Exists(file);
        string said = Text(dj.On(true, List).Result);
        Check(!early && dj.IsOn, "the file is written before anything is changed");
        Check(plan == Ours && open.Select(p => p.Name).SequenceEqual(new[] { "Editor", "rekordbox" }) && said.Contains("Closed: OneDrive, Chat, Player."),
            "on: fast plan, listed programs closed, the unlisted one stays, rekordbox opened: " + said);
        Check(done.Contains(@"start X:\example\apps\OneDrive.exe /shutdown"), "OneDrive is asked with its own quit command");
        Check(!File.ReadAllText(file).Contains("Args") && said.Contains("now Pregame DJ (it was Balanced)"), "no arguments on disk, old plan named");

        byte[] saved = File.ReadAllBytes(file);
        done.Clear();
        said = Text(dj.On(true, List).Result);
        Check(said.Contains("already on") && done.Count == 0 && File.ReadAllBytes(file).SequenceEqual(saved), "on twice: nothing done, file kept");

        said = Text(new DjStart(folder).Off().Result);
        Check(Snap() == before && !dj.IsOn, "off after a restart gives back exactly the start: " + said);
        Check(!done.Any(d => d.Contains("Absent") || d.Contains("Editor")), "a program that was not running is not started");
        Check(done.Contains(@"start X:\example\apps\OneDrive.exe /background") && done.Contains(@"start X:\example\apps\Chat.exe "),
            "only OneDrive is started with an argument");
        done.Clear();
        Check(Text(dj.Off().Result).Contains("not on") && done.Count == 0, "off twice does nothing");
    }

    static void Crash()
    {
        DjStart dj = Fresh();
        string before = Snap();
        acting = () => { if (done.Contains("ask Chat")) throw new IOException("power cut"); };
        string said = Text(dj.On(true, List).Result);
        Check(said.Contains("power cut") && open.Any(p => p.Name == "Player") && !open.Any(p => p.Name == "Chat"), "crash half way through on");
        acting = () => { };
        new DjStart(folder).Off().Wait();
        Check(Snap() == before && !dj.IsOn && open.Count(p => p.Name == "Player") == 1, "then off gives back exactly the start");
    }

    static void Refuses()
    {
        DjStart dj = Fresh();
        refuses.Add("Player");
        var clock = Stopwatch.StartNew();
        string said = Text(dj.On(true, List).Result);
        Check(said.Contains("Player did not close") && open.Any(p => p.Name == "Player") && clock.ElapsedMilliseconds < 3000,
            "a program that refuses is left and named: " + said);
        dj.Off().Wait();
        Check(open.Count(p => p.Name == "Player") == 1 && !dj.IsOn && !done.Any(d => d.StartsWith("end")),
            "it is never ended, and off does not open it a second time");

        dj = Fresh();
        dj.On(true, List).Wait();
        broken.Add("Player");
        said = Text(dj.Off().Result);
        Check(dj.IsOn && said.Contains("Player could not be opened") && open.Any(p => p.Name == "Chat") && plan == Mine,
            "one that cannot start: the rest is put back, its line stays");
        broken.Clear();
        done.Clear();
        dj.Off().Wait();
        Check(!dj.IsOn && done.Count == 1 && open.Any(p => p.Name == "Player"), "the next off opens only that one");

        dj = Fresh();
        dj.On(true, List).Wait();
        broken.Add("Player");
        dj.Off().Wait();
        said = Text(dj.Off().Result);
        Check(!dj.IsOn && said.Contains("Player could not be opened twice, so open it yourself") && said.Contains("DJ mode is off."),
            "one that never starts: named the second time, and DJ mode ends: " + said);
    }

    // the two desktop icons' steps: USB sleep, graphics, power mode, and back
    static void FullPower()
    {
        DjStart dj = Fresh();
        string file = Path.Combine(folder, "dj-undo.json");
        dj.On(true, List).Wait();
        string[] set = lines.Where(l => l.Contains("valueindex")).ToArray();
        Check(set.All(l => l.Split(' ')[1] == Ours) && set.Any(l => l.StartsWith("/setacvalueindex") && l.EndsWith(Usb + " 0"))
            && set.Any(l => l.StartsWith("/setdcvalueindex") && l.EndsWith(Usb + " 0")) && set.Any(l => l.EndsWith(Intel + " 2")),
            "USB sleep off plugged in and on battery, Intel graphics at full speed, only in our plan");
        Check(mode == Best && File.ReadAllText(file).Contains(Older), "power mode Best performance, the old one written down");
        charger = false;
        string said = Text(dj.Off().Result);
        Check(dj.IsOn && mode == Best && plan == Mine && said.Contains("only with the charger in"), "off on battery: the mode waits: " + said);
        charger = true;
        dj.Off().Wait();
        Check(!dj.IsOn && mode == Older, "then off puts back the mode that was there, not a fixed Balanced");

        dj = Fresh();
        graphics = false;
        said = Text(dj.On(true, List).Result);
        Check(!lines.Any(l => l.Contains("valueindex") && l.Contains(Intel)) && !said.Contains("graphics")
            && said.Contains("now Pregame DJ"), "a laptop without the Intel setting: not set, nothing said");

        dj = Fresh();
        charger = false;
        said = Text(dj.On(true, List).Result);
        Check(said.Contains("charger is not plugged in") && mode == Older && lines.Any(l => l.StartsWith("/setdcvalueindex")),
            "on battery: the power mode is left alone: " + said);
        dj.Off().Wait();
        Check(!dj.IsOn && !lines.Any(l => l.StartsWith("/overlay")), "and off does not touch it either");

        dj = Fresh();                                     // Windows does not take the mode
        Func<string, string> power = DjStart.Power;
        DjStart.Power = line => line.StartsWith("/overlaysetactive") ? null : power(line);
        said = Text(dj.On(true, List).Result);
        string back = Text(dj.Off().Result);
        DjStart.Power = power;
        Check(said.Contains("did not take") && !dj.IsOn && mode == Older && !back.Contains("power mode"), "a refused power mode: off says nothing of it: " + back);

        dj = Fresh();                                     // it takes it, but cannot be read back
        Func<string> read = DjStart.Mode;
        int reads = 0;
        DjStart.Mode = () => ++reads == 2 ? "" : mode;
        dj.On(true, List).Wait();
        DjStart.Mode = read;
        said = Text(dj.Off().Result);
        Check(!dj.IsOn && mode == Older && said.Contains("The power mode is back."), "a mode that could not be read back is still put back: " + said);

        dj = Fresh();                                     // the file as it was before the power mode was saved
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "dj-undo.json"), "{\"Plan\":\"" + Mine + "\",\"Programs\":[{\"Name\":\"Chat\","
            + "\"Path\":\"X:\example\\\\apps\\\\Chat.exe\",\"Store\":null,\"Running\":true,\"Part\":false,\"Failed\":false}]}");
        plans.Add(Ours); plan = Ours;
        open.RemoveAll(p => p.Name == "Chat");
        said = Text(dj.Off().Result);
        Check(!dj.IsOn && plan == Mine && mode == Older && open.Any(p => p.Name == "Chat") && !said.Contains("damaged"), "an old undo file: " + said);

        dj = Fresh();                                     // his rule for this one: asked, and ended when it stays
        open.Add(Proc(DjStart.Flow, true));
        refuses.Add(DjStart.Flow);
        said = Text(dj.On(true, new[] { DjStart.Flow }).Result);
        Check(done.IndexOf("ask Wispr Flow") >= 0 && done.IndexOf("end Wispr Flow") > done.IndexOf("ask Wispr Flow")
            && said.Contains("Closed: Wispr Flow."), "Wispr Flow is asked, then ended, and said to be closed: " + said);
        dj.Off().Wait();
        Check(open.Count(p => p.Name == DjStart.Flow) == 1 && !dj.IsOn, "and off opens it again");
    }

    static void Bluetooth()
    {
        DjStart dj = Fresh();
        int before = -1;
        bool? rekordbox = null;
        DjStart.Speakers = isOpen => { rekordbox = isOpen; before = done.Count; return new List<string> { "A speaker is connected anew." }; };
        string said = Text(dj.On(true, List).Result);
        Check(rekordbox == false && before == 0 && said.StartsWith("A speaker is connected anew. | "), "speakers before anything else, and said: " + said);
        dj.Off().Wait();
        open.Add(Proc("rekordbox", true));
        dj.On(true, List).Wait();
        Check(rekordbox == true, "and told when rekordbox is open");
        dj.Off().Wait();
        DjStart.Speakers = isOpen => { throw new InvalidOperationException("gone"); };
        said = Text(dj.On(true, List).Result);
        Check(said.Contains("could not be connected anew: gone") && said.Contains("now Pregame DJ"), "a speaker that fails does not stop DJ start");
        DjStart.Speakers = isOpen => new List<string>();
    }

    static void OneTime()
    {
        DjStart dj = Fresh();
        DjStart.RekordboxSettings = () => "<VALUE name=\"AudioBufferSize\" val=\"256\"/>\n<VALUE name=\"StemWaveformDisplay\" val=\"0\"/>";
        List<DjCheck> c = dj.Checks().Result;
        Check(c.Count == 8 && c[6].Text == "Audio buffer 512." && c[6].Ok == false && c[7].Text == "Stem waveform off." && c[7].Ok == true,
            "rekordbox settings: a line for each that can be read, none for the rest");
        DjStart.RekordboxSettings = () => { throw new FileNotFoundException(); };
        Check(dj.Checks().Result.Count == 6, "and none without the file");
    }

    static void Other()
    {
        foreach (string bad in new[] { "{not json", "", "{}", "{\"Programs\":[{\"Running\":true}]}", "[1]" })
        {
            DjStart dj = Fresh();
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, "dj-undo.json");
            File.WriteAllText(file, bad);
            plans.Add(Ours); plan = Ours;
            dj.On(true, List).Wait();
            bool kept = done.Count == 0 && File.ReadAllText(file) == bad;
            string said = Text(dj.Off().Result);
            Check(kept && !done.Any(d => d.StartsWith("start")) && said.Contains("damaged") && said.Contains("Balanced is set") && said.Contains("Check the Windows power mode")
                && plan == Mine && !plans.Contains(Ours) && Directory.GetFiles(folder).Length == 0, "damaged file [" + bad + "]: all of ours gone");
        }

        DjStart pc = Fresh();
        string before = Snap(), answer = Text(pc.On(false, List).Result);
        Check(done.Count == 0 && !pc.IsOn && !Directory.Exists(folder) && Snap() == before, "marked as PC does nothing: " + answer);

        DjStart one = Fresh();
        open = new List<DjProc> { Proc("rekordbox", true), Proc("explorer", true), Proc("Claude", true),
            Proc("Pregame", true), Proc("tool", true, Environment.GetFolderPath(Environment.SpecialFolder.Windows) + @"\tool.exe") };
        one.On(true, open.Select(p => p.Name)).Wait();
        Check(!done.Any(x => x.StartsWith("ask") || x.StartsWith("start")), "protected programs are not closed even when listed");

        one = Fresh();
        open = new List<DjProc> { Proc("ms-teams", true), Proc("Locked", true) };
        open[0].Store = "Maker.Teams_x!App";
        open[1].Path = null;
        answer = Text(one.On(true, new[] { "ms-teams", "Locked" }).Result);
        one.Off().Wait();
        Check(done.Contains(@"start explorer.exe shell:AppsFolder\Maker.Teams_x!App"), "a Store app is opened again by its id");
        Check(answer.Contains("Locked cannot be closed") && !done.Contains("ask Locked"), "one without a readable path is left alone");

        one = Fresh();
        open = new List<DjProc> { Proc("Launcher", true, @"X:\example\a\Launcher.exe"), Proc("Launcher", true, @"X:\example\b\Launcher.exe") };
        answer = Text(one.On(true, new[] { "Launcher" }).Result);
        Check(done.Count(x => x == "ask Launcher") == 1 && open.Single(p => p.Name == "Launcher").Path == @"X:\example\b\Launcher.exe" && answer.Contains("Closed: Launcher"),
            "same name, other program: only the saved path is asked");
        one.Off().Wait();
        Check(open.Count(p => p.Name == "Launcher") == 2 && open.Any(p => p.Path == @"X:\example\a\Launcher.exe"), "and off opens it though the other one runs");

        one = Fresh();
        string[] makers = { "Realtek Semiconductor", "NVIDIA Corporation", "Synaptics", "Intel Corporation", "McAfee, LLC", "AlphaTheta",
            "Intelligent Tools" };
        open = makers.Select((m, i) => Proc("tool" + i, true, @"X:\example\maker " + m + @"\tool" + i + ".exe")).ToList();
        one.On(true, open.Select(p => p.Name)).Wait();
        Check(done.Where(x => x.StartsWith("ask")).SequenceEqual(new[] { "ask tool6" }), "sound, graphics, touchpad, antivirus, DJ makers are left");

        one = Fresh();
        acting = () =>                                     // while powercfg runs, Player's id goes to another program
        {
            int i = open.FindIndex(p => p.Name == "Player");
            open[i] = new DjProc { Id = open[i].Id, Name = "Player", Window = true, Path = @"X:\example\other\Player.exe" };
        };
        one.On(true, List).Wait();
        Check(!done.Contains("ask Player") && done.Contains("ask Chat"), "an id that passed to another program is not asked");

        one = Fresh();
        stuck = true;
        answer = Text(one.On(true, List).Result);
        Check(answer.Contains("could not be changed") && !answer.Contains("now Pregame"), "a plan that did not change is not claimed");

        one = Fresh();
        open = new List<DjProc> { Proc("Moved", true, @"X:\example\old\Moved") };
        one.On(true, new[] { "Moved" }).Wait();
        Check(Text(one.Off().Result).Contains(@"no longer at X:\example\old\Moved") && !one.IsOn, "a moved program: its old path is told");

        one = Fresh();
        open.Add(Proc("Busy", true, @"X:\example\updating\Busy.exe"));
        open.Add(Proc("Keys", true, @"X:\example\says ASUS Hotkey Service\Keys.exe"));
        open.Add(Proc("Extra", true, @"X:\example\maker ASUSTeK\Extra.exe"));
        answer = Text(one.On(true, new[] { "Busy", "Keys", "Extra", "Player" }).Result);
        Check(answer.Contains("Busy cannot be closed") && answer.Contains("Closed: Extra, Player."),
            "a file an update just removed is left alone, the rest goes on: " + answer);
        Check(answer.Contains("ASUS Hotkey Service cannot be closed") && !done.Contains("ask Keys"), "a hotkey tool is left, not its maker's other program");

        one = Fresh();
        open = new List<DjProc> { Proc("ms-teams", true, @"X:\example\apps\1\ms-teams.exe"), Proc("Player", true, @"X:\example\apps\1\Player.exe") };
        open[0].Store = "Maker.Teams_x!App";
        one.On(true, new[] { "ms-teams", "Player" }).Wait();
        open = new List<DjProc> { Proc("ms-teams", true, @"X:\example\apps\2\ms-teams.exe"), Proc("Player", true, @"X:\example\apps\2\Player.exe") };
        open[0].Store = "Maker.Teams_x!App";
        DjStart.There = path => false;
        done.Clear();
        one.Off().Wait();
        Check(!done.Any(x => x.StartsWith("start")) && !one.IsOn, "updated and already open: not opened a second time");
        DjStart.There = path => true;

        one = Fresh();
        plans.Add("11111111-2222-3333-4444-555555555555");
        plan = plans.Last();
        one.On(true, List).Wait();
        plans.Remove("11111111-2222-3333-4444-555555555555");
        answer = Text(one.Off().Result);
        Check(plan == Mine && !plans.Contains(Ours) && !one.IsOn && answer.Contains("old power plan is gone"),
            "old plan deleted meanwhile: Balanced, and DJ mode ends");

        one = Fresh();
        one.OpenRekordbox().Wait();
        Check(done.SequenceEqual(new[] { @"start X:\example\rb\rekordbox.exe " }), "rekordbox is started when asked");
        Check(Text(one.OpenRekordbox().Result).Contains("already open") && done.Count == 1, "and not twice");
        refuses.Add("rekordbox");
        Check(Text(one.CloseRekordbox().Result).Contains("waiting for your answer") && open.Any(p => p.Name == "rekordbox"), "close is only asked");
        refuses.Clear();
        Check(Text(one.CloseRekordbox().Result).Contains("is closed"), "and it closes when it agrees");

        one = Fresh();                                     // Music is at rekordbox's files
        int looks = 0;
        DjStart.Writing = () => ++looks < 4;
        one.OpenRekordbox().Wait();
        Check(looks >= 4 && done.Count == 1, "Music is writing: rekordbox is opened after that");
        DjStart.Writing = () => true;
        DjStart.WriteWait = 200;
        open.Clear(); done.Clear();
        Check(Text(one.OpenRekordbox().Result).Contains("was not opened") && done.Count == 0, "and not at all when that takes too long");
        DjStart.Writing = () => false;
        DjStart.Warning = () => "Do not open rekordbox now. Why.";
        answer = Text(one.On(true, List).Result);
        Check(one.IsOn && answer.Contains(DjStart.Warning()) && !done.Any(d => d.Contains("rekordbox.exe")), "a library that is not whole: DJ start leaves rekordbox closed and says why: " + answer);
        DjStart.Warning = () => "";

        // called from a continuation on the window's scheduler, the work must still run elsewhere
        bool away = true;
        DjStart.Charger = () => { away &= TaskScheduler.Current == TaskScheduler.Default; return true; };
        DjStart.Rekordbox = () => { away &= TaskScheduler.Current == TaskScheduler.Default; return new[] { @"X:\example\rb\rekordbox.exe", "7.2.14" }; };
        open.Clear();
        Task.Factory.StartNew(() => new Task[] { one.OpenRekordbox(), one.Checks() }, CancellationToken.None, TaskCreationOptions.None,
            new ConcurrentExclusiveSchedulerPair().ExclusiveScheduler).ContinueWith(t => Task.WaitAll(t.Result)).Wait();
        Check(away, "never runs on the caller's scheduler");

        DjStart.Charger = () => { Thread.Sleep(5000); return true; };
        DjStart.FreeMemory = () => { throw new IOException(); };
        DjStart.FreeDisk = () => 1L << 30;
        DjStart.Controller = () => false;
        DjStart.Sound = () => true;
        var clock = Stopwatch.StartNew();
        List<DjCheck> c = one.Checks().Result;
        Check(clock.ElapsedMilliseconds < 3000 && c.Select(x => x.Ok).SequenceEqual(new bool?[] { null, null, false, true, false, true }),
            "checks: slow or broken is unknown, within 2 s: " + Text(c.Select(x => x.Text)));
    }

    static void Offered()
    {
        DjStart dj = Fresh();
        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        open = new List<DjProc>
        {
            Proc("chrome", true), Proc("chrome", false), Proc("Player", true), Proc("tray", false),
            Proc("rekordbox", true), Proc("Pregame", true), Proc("RaveSpeakers", true), Proc("Voicemeeter8", true), Proc("explorer", true),
            Proc("tool", true, windows + @"\tool.exe"), Proc("amp", true, @"X:\example\maker Realtek\amp.exe"),
            Proc("av", true, @"X:\example\maker McAfee, LLC\av.exe"), Proc("Keys", true, @"X:\example\says ASUS Hotkey Service\Keys.exe"),
            Proc("fx", true, @"X:\example\says FxSound Audio Enhancer\fx.exe"), Proc("eq", true, @"X:\example\says Equalizer APO Editor\eq.exe"),
            Proc("shield", true, @"X:\example\says Total Security\shield.exe"), Proc("pad", true, @"X:\example\says Pointing device driver\pad.exe"),
            Proc("lghub", true, @"X:\example\maker Logitech, Inc\lghub.exe"), Proc("synapse", true, @"X:\example\maker Razer Inc\synapse.exe"),
            Proc("PowerToys.QuickAccess", true), Proc("PowerToys", true), Proc("pythonw", true), Proc("Busy", true, @"X:\example\updating\Busy.exe"), Proc("Admin", true)
        };
        open.Last().Path = null;
        string offered = string.Join(",", DjStart.Closable());
        Check(offered == "chrome,Player,PowerToys" && done.Count == 0, "offered to tick: " + offered);
        dj.On(true, open.Select(p => p.Name)).Wait();
        Check(done.Where(d => d.StartsWith("ask")).Distinct().OrderBy(d => d).SequenceEqual(new[] { "ask chrome", "ask Player", "ask PowerToys" }),
            "and On, asked for all of them, closes only those: " + Text(done));
    }

    // A window of the stand-in program: far off the screen, never in front, no taskbar button, and no hidden owner.
    sealed class Far : Form
    {
        public Far() { StartPosition = FormStartPosition.Manual; Location = new Point(-12000, -12000); Size = new Size(200, 120); }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= 0x08000080; return p; } }
    }

    // This exe under another name: two windows. "asking": the second is greyed behind a question of its own.
    static int StandIn(string mode, string answered)
    {
        Form one = new Far(), two = new Far(), question = new Far();
        int left = 2;
        FormClosedEventHandler gone = delegate { if (--left == 0) Application.ExitThread(); };
        one.FormClosed += gone;
        two.FormClosed += gone;
        question.FormClosed += delegate { File.WriteAllText(answered, ""); };
        one.Show();
        two.Show();
        if (mode == "asking") { question.Show(two); two.Enabled = false; }
        if (mode == "stays")      // as a program that only hides when its X is pressed
        {
            two.Hide();
            one.FormClosing += (s, e) => { File.WriteAllText(answered, ""); e.Cancel = true; one.Hide(); };
        }
        var end = new System.Windows.Forms.Timer { Interval = 30000, Enabled = true };      // never left behind
        end.Tick += delegate { Application.ExitThread(); };
        Application.Run();
        return 0;
    }

    // The real listing and closing of windows, on the stand-in only. The power plan and every start are made up.
    static void Windows()
    {
        const string name = "DjTwoWindows";
        Directory.CreateDirectory(root);
        string exe = Path.Combine(root, name + ".exe"), answered = Path.Combine(root, "answered");
        using (Process me = Process.GetCurrentProcess()) File.Copy(me.MainModule.FileName, exe);
        var started = new List<string>();
        DjStart.Start = (path, args) => started.Add(path);
        DjStart.Power = line => line == "/getactivescheme" ? "Power Scheme GUID: " + Mine + "  (Balanced)" : "";
        DjStart.Charger = () => false;
        DjStart.Rekordbox = () => null;
        DjStart.CloseWait = 3000;
        foreach (string mode in new[] { "both", "asking" })
        {
            var dj = new DjStart(Path.Combine(root, mode));
            using (Process child = Process.Start(new ProcessStartInfo(exe, mode + " \"" + answered + "\"") { UseShellExecute = false }))
                try
                {
                    int wanted = 2;
                    for (int i = 0; i < 200 && DjStart.OpenWindows(child.Id).Length != wanted; i++) Thread.Sleep(25);
                    Thread.Sleep(200);
                    bool both = DjStart.OpenWindows(child.Id).Length == wanted;
                    started.Clear();
                    string said = Text(dj.On(true, new[] { name }).Result);
                    if (mode == "both")
                        Check(both && said.Contains("Closed: " + name + ".") && child.WaitForExit(3000), "both its windows are asked and it ends: " + said);
                    else
                        Check(both && said.Contains(name + " is still open") && !child.HasExited && DjStart.OpenWindows(child.Id).Length == 1
                            && !File.Exists(answered), "a question: it is left, the question is not answered: " + said);
                    said = Text(dj.Off().Result);
                    Check(started.SequenceEqual(new[] { exe }) && !dj.IsOn, "and Off starts it again: " + said);
                }
                finally
                {
                    if (!child.HasExited) child.Kill();      // the test's own stand-in
                    child.WaitForExit(3000);
                }
        }
        Ended(exe, answered, started);
    }

    // The real ending, on stand-ins only. Every other program of the name, the real Wispr Flow too, is filtered out first.
    static void Ended(string other, string answered, List<string> started)
    {
        string exe = Path.Combine(root, DjStart.Flow + ".exe");
        File.Copy(other, exe);
        Func<ICollection<string>, List<DjProc>> all = DjStart.Running;
        DjStart.Running = names => all(names).Where(p => p.Path != null && p.Path.StartsWith(root, StringComparison.OrdinalIgnoreCase)).ToList();
        var dj = new DjStart(Path.Combine(root, "ended"));
        using (Process flow = Process.Start(new ProcessStartInfo(exe, "stays \"" + answered + "\"") { UseShellExecute = false }))
        using (Process kept = Process.Start(new ProcessStartInfo(other, "both \"" + answered + ".2\"") { UseShellExecute = false }))
            try
            {
                for (int i = 0; i < 200 && DjStart.OpenWindows(flow.Id).Length != 1; i++) Thread.Sleep(25);
                Thread.Sleep(200);
                File.Delete(answered);
                started.Clear();
                string said = Text(dj.On(true, new[] { DjStart.Flow }).Result);
                Check(File.Exists(answered) && said.Contains("Closed: Wispr Flow.") && flow.WaitForExit(3000),
                    "a stand-in Wispr Flow that only hides: asked, then ended: " + said);
                dj.Off().Wait();
                Check(started.SequenceEqual(new[] { exe }) && !dj.IsOn, "and Off starts it again");
                DjStart.End(new DjProc { Id = kept.Id, Name = DjStart.Flow, Path = other });
                Check(!kept.WaitForExit(500), "a program of any other name is never ended");
            }
            finally
            {
                foreach (Process p in new[] { flow, kept })      // the test's own stand-ins
                {
                    if (!p.HasExited) p.Kill();
                    p.WaitForExit(3000);
                }
                DjStart.Running = all;
            }
    }

    static void Versions()
    {
        Check(DjStart.Number("7.2.14") > DjStart.Number("7.2.9") && DjStart.Number("rekordbox 7.3.0.lnk") > DjStart.Number("rekordbox 6.8.5.lnk")
            && DjStart.Number("") < DjStart.Number("1.0"), "versions are compared as numbers");
    }

    static int Main(string[] args)
    {
        if (args.Length == 2) return StandIn(args[0], args[1]);
        root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dj-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            Real();
            Windows();
            Fake();
            OnOff();
            Crash();
            Refuses();
            FullPower();
            Bluetooth();
            OneTime();
            Other();
            Offered();
            Versions();
        }
        catch (Exception e) { Check(false, e.ToString()); }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        Console.WriteLine(failures == 0 ? "all passed" : failures + " failed");
        return failures;
    }
}
