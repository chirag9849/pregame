// DJ start: on a computer he marked Laptop, On gives his Bluetooth speakers new connections, writes down what it is about to
// change, switches to a performance power plan (USB never sleeps, Intel graphics at full speed) and power mode, asks the
// programs on his list to close and opens rekordbox. Off puts it all back from that file, also after a crash or a restart.
// Only Wispr Flow is ever ended, when it stays after being asked. Nothing needs an administrator, nothing stays running.
// No command line is read or kept: they can hold sign-in tokens.
// Every method that can take time returns a Task; the sentences in it are for the screen.
// csc /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace RaveSpeakers
{
    sealed class DjProc { public int Id; public string Name, Path, Store; public bool Window; }

    // Running: was it open when On was pressed. Store: a Store app's id, which is how one is started again. Part: some of
    // its windows closed but the program stayed, so Off starts it again all the same. Failed: Off could not start it once.
    sealed class DjProgram { public string Name, Path, Store; public bool Running, Part, Failed; }

    // Mode: the power mode to go back to, null when On left it alone.
    sealed class DjState { public string Plan, Mode; public List<DjProgram> Programs; }

    sealed class DjCheck { public string Text; public bool? Ok; }    // Ok null: could not tell

    sealed class DjStart
    {
        // His rule, from his own icon: this one closes without a question and is ended if it stays. It holds no unsaved work.
        public const string Flow = "Wispr Flow";
        // Ticked from the start: what the research names and what his icon closed. No browser: half-typed forms would be lost.
        public static readonly string[] Defaults = { Flow, "OneDrive", "ms-teams", "Teams", "PowerToys", "Zoom" };
        public static readonly string[] Offered = { "brave" };      // on his list too, his to tick
        public const string CloseWarning = "A sampler sequence you recorded but did not save is lost when rekordbox closes.";

        // never closed, even when on his list; a name that starts like one of these counts (python: pythonw, python3.11).
        // The last five run whatever script they are given: a tick for one would close another, and Off would open it bare.
        static readonly string[] Never = { "explorer", "audiodg", "rekordbox", "rbinit", "upmgr", "pregame", "rave",
            "rclone", "claude", "voicemeeter", "powertoys.",      // PowerToys itself may be ticked, its parts not on their own
            "java", "python", "pwsh", "node", "electron" };
        // nor anything from a maker of sound, graphics, touchpad, keyboard and mouse, Bluetooth, antivirus or DJ hardware
        static readonly Regex Makers = new Regex(@"\b(Realtek|Conexant|Cirrus|Dolby|DTS|Waves|Nahimic|A-Volute|VB-Audio|NVIDIA|AMD|"
            + @"Advanced Micro Devices|Intel|Synaptics|ELAN|Alps|Qualcomm|MediaTek|Broadcom|McAfee|Norton\w*|Symantec|Gen Digital|Avast|"
            + @"AVG|Avira|Kaspersky|Bitdefender|ESET|Trend Micro|Sophos|Malwarebytes|F-Secure|WithSecure|Webroot|Comodo|Razer|Logitech|Logi|"
            + @"SteelSeries|Corsair|Elgato|FxSound|Creative Technology|Pioneer|AlphaTheta)\b",
            RegexOptions.IgnoreCase);
        // laptop makers' Fn key tools (their other programs may be closed), and whatever calls itself a sound, Bluetooth,
        // security or driver tool, by name or by what the file says it is
        static readonly Regex Tools = new Regex(@"hot.?key|fn.?key|function.?key|\bATK|AsusOSD|HControl|tphk|TPONSCR|QLBController|"
            + @"Quick ?Set|Quick Launch Button|\b(audio|sound|equali[sz]er|bluetooth|antivirus|anti-?malware|security|firewall|driver)\b",
            RegexOptions.IgnoreCase);
        const string Plan = "7d1a9c52-3f0e-4b8a-9d64-5b2c8e1f4a30",      // ours, made by On and removed by Off
            Fast = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c", Balanced = "381b4222-f694-41f0-9685-ff5b260df2ee",
            UsbSleep = " 2a737441-1930-4402-8d77-b2bebba308a3 48e6b7a6-50f5-4782-a5d4-53bb8f07e226 ",
            Graphics = " 44f3beca-a7c0-460e-9df2-bb8b99e0cba6 3619c3f2-afb2-4afc-b0e9-e7fef372de36 ",      // only with Intel's driver
            BestMode = "ded574b5-45a0-4f42-8737-46345c09c238", NoMode = "00000000-0000-0000-0000-000000000000";
        static readonly string[] Rb = { "rekordbox" };
        internal static int CloseWait = 5000, RekordboxWait = 30000, CheckWait = 2000, WriteWait = 120000;

        // everything that touches the computer
        public static Func<bool> IsLaptop = () =>
            (SystemInformation.PowerStatus.BatteryChargeStatus & BatteryChargeStatus.NoSystemBattery) == 0;
        internal static Func<ICollection<string>, List<DjProc>> Running = Processes;
        internal static Func<string[]> Titled = Windowed;                   // the names of the programs with a window
        internal static Func<int, IntPtr[]> OpenWindows = VisibleWindows;   // of one process
        internal static Action<DjProc> Ask = AskToClose;
        // Wispr Flow and nothing else: name and path are read again from the very process that is ended.
        internal static Action<DjProc> End = p =>
        {
            try { using (Process q = Process.GetProcessById(p.Id)) if (Same(q.ProcessName, Flow) && Same(q.MainModule.FileName, p.Path)) q.Kill(); }
            catch (ArgumentException) { }                                    // ended meanwhile
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }                 // refused: it is named as still open
        };
        // New connections for the Bluetooth speakers in use, or with rekordbox open only what to do; the engine's, set by Program.
        internal static Func<bool, List<string>> Speakers = rekordboxOpen => new List<string>();
        // Music's, set by Program: is it changing rekordbox's files now, and the sentence that says not to open rekordbox, or "".
        internal static Func<bool> Writing = () => false;
        internal static Func<string> Warning = () => "";
        internal static Func<string, string[]> About = path =>              // { company, file description }
        {
            var v = FileVersionInfo.GetVersionInfo(path);
            return new[] { v.CompanyName, v.FileDescription };
        };
        internal static Func<string, bool> There = File.Exists;
        internal static Action<string, string> Start = Launch;               // program or shortcut, arguments
        internal static Func<string, string> Power = PowerCfg;              // what powercfg said, null when it failed
        internal static Func<string> Mode = () =>                            // the power mode for when it is plugged in
        {
            using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes"))
                return ("" + key.GetValue("ActiveOverlayAcPowerScheme", NoMode)).ToLowerInvariant();
        };
        internal static Func<bool?> Charger = () =>
        {
            PowerLineStatus line = SystemInformation.PowerStatus.PowerLineStatus;
            return line == PowerLineStatus.Unknown ? (bool?)null : line == PowerLineStatus.Online;
        };
        internal static Func<long> FreeMemory = () =>
        {
            var all = new ulong[8];                                          // MEMORYSTATUSEX, all as 64 bit
            all[0] = 64;
            if (!GlobalMemoryStatusEx(all)) throw new IOException();
            return (long)all[2];
        };
        // what a program holds in memory, its helpers with it (PowerToys.FancyZones is a part of PowerToys)
        internal static Func<string, long> Uses = name =>
        {
            long bytes = 0;
            foreach (Process p in Process.GetProcesses())
                using (p)
                    if (Same(p.ProcessName, name) || p.ProcessName.StartsWith(name + ".", StringComparison.OrdinalIgnoreCase))
                        bytes += p.WorkingSet64;
            return bytes;
        };
        internal static Func<string> RekordboxSettings = () => File.ReadAllText(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Pioneer\rekordbox6\rekordbox3.settings"));
        internal static Func<long> FreeDisk = () => new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)).AvailableFreeSpace;
        internal static Func<bool> Controller = () =>
        {
            var caps = new byte[76];                                         // MIDIINCAPSW, the name starts at 8
            for (int i = 0; i < midiInGetNumDevs(); i++)
                if (midiInGetDevCaps((IntPtr)i, caps, caps.Length) == 0
                    && Encoding.Unicode.GetString(caps, 8, 64).Contains("DDJ-FLX4")) return true;
            return false;
        };
        internal static Func<bool> Sound = () => waveOutGetNumDevs() > 0;
        internal static Func<string[]> Rekordbox = Installed;               // { exe or shortcut, version }, null: not there

        readonly string file;
        readonly object gate = new object();

        public DjStart(string folder) { file = Path.Combine(folder, "dj-undo.json"); }

        public bool IsOn { get { return File.Exists(file); } }

        // What is open with a window and On would close, for him to tick. It asks Windows about every process: not for the
        // window's thread.
        public static List<string> Closable()
        {
            return Running(Titled().Where(Allowed).ToArray()).Where(p => p.Window && MayClose(p)).Select(p => p.Name)
                .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
        }

        // what people call it: what its file says it is, the process name when that says nothing
        public static string Title(string name, string path)
        {
            try
            {
                string said = path == null ? null : About(path)[1];
                if (!string.IsNullOrWhiteSpace(said)) return said.Trim().Replace("PowerToys.Runner", "PowerToys");
            }
            catch (Exception) { }                                            // the file is gone or cannot be read
            return name.Replace("ms-teams", "Teams");                        // the new Teams has a name of its own
        }

        public Task<List<string>> On(bool laptop, IEnumerable<string> names)
        {
            string[] list = names.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            return Later(said =>
            {
                if (!laptop) said.Add("This computer is marked as PC, so nothing was changed.");
                else if (IsOn) said.Add("DJ mode is already on. Press Off first.");
                else TurnOn(list, said);
            });
        }

        public Task<List<string>> Off() { return Later(TurnOff); }

        public Task<List<string>> OpenRekordbox()
        {
            return Later(said =>
            {
                if (Running(Rb).Count > 0) said.Add("rekordbox is already open.");
                else StartRekordbox(said);
            });
        }

        static void StartRekordbox(List<string> said)
        {
            // Open in the middle of a write, rekordbox reads half of it, and a write that failed can then not be put back.
            bool writing;
            for (var clock = Stopwatch.StartNew(); (writing = Writing()) && clock.ElapsedMilliseconds < WriteWait; ) Thread.Sleep(100);
            string not = writing ? "Music is still changing rekordbox's library, so rekordbox was not opened. Open it when Music is done." : Warning();
            if (not != "") { said.Add(not); return; }
            string[] found = Rekordbox();
            if (found != null) Start(found[0], "");
            said.Add(found == null ? "rekordbox is not installed." : "rekordbox is starting. If it asks you to sign in or update, answer it yourself.");
        }

        // only on his click, after CloseWarning
        public Task<List<string>> CloseRekordbox()
        {
            return Later(said =>
            {
                List<DjProc> open = Running(Rb);
                if (open.Count == 0) { said.Add("rekordbox is not open."); return; }
                foreach (DjProc p in open.Where(p => p.Window)) AskIfSame(p);
                said.Add(Left(Rb, o => true, RekordboxWait).Count == 0 ? "rekordbox is closed." : "rekordbox is waiting for your answer.");
            });
        }

        // all at once; one that is not back in time is "could not tell"
        public Task<List<DjCheck>> Checks()
        {
            return Task.Run(() =>
            {
                var checks = new[]
                {
                    Look("whether the charger is plugged in", () =>
                    {
                        bool? on = Charger();
                        return on == null ? null : Say(on.Value, on.Value ? "The charger is plugged in." : "The charger is not plugged in.");
                    }),
                    Look("how much memory is free", () =>
                    {
                        long free = FreeMemory();
                        bool ok = free >= 6L << 30;                          // a guess
                        // measured on the laptop, 29 Dec 2026: stems failed at 1.5 to 1.7 GB, worked at 2.1
                        return Say(ok, Gb(free) + " of memory is free" + (ok ? "." : free < 5L << 29 ? ": too little for stems. Close other programs." : ", under 6 GB: rekordbox may lag."));
                    }),
                    Look("whether the controller is connected", () =>
                    {
                        bool on = Controller();
                        return Say(on, on ? "The DDJ-FLX4 is connected." : "The DDJ-FLX4 is not connected.");
                    }),
                    Look("whether rekordbox is installed", () =>
                    {
                        string[] found = Rekordbox();
                        return Say(found != null, found == null ? "rekordbox is not installed." : "rekordbox " + found[1] + " is installed.");
                    }),
                    Look("how much disk space is free", () =>
                    {
                        long free = FreeDisk();
                        bool ok = free >= 2L << 30;
                        return Say(ok, Gb(free) + " of disk space is free" + (ok ? "." : ", under 2 GB."));
                    }),
                    Look("whether there is a sound output", () =>
                    {
                        bool on = Sound();
                        return Say(on, on ? "A sound output is there." : "No sound output was found.");
                    })
                };
                try { Task.WaitAll(checks.Select(c => c.Value).ToArray(), CheckWait); }
                catch (AggregateException) { }
                return checks.Select(c => c.Value.Status == TaskStatus.RanToCompletion && c.Value.Result != null
                    ? c.Value.Result : new DjCheck { Text = "Could not tell " + c.Key + "." }).Concat(OneTime()).ToList();
            });
        }

        static KeyValuePair<string, Task<DjCheck>> Look(string what, Func<DjCheck> look)
        {
            // its own thread: a busy thread pool must not turn a good check into "could not tell"
            return new KeyValuePair<string, Task<DjCheck>>(what,
                Task.Factory.StartNew(look, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default));
        }

        static DjCheck Say(bool ok, string text) { return new DjCheck { Ok = ok, Text = text }; }

        // What he sets once in rekordbox: one line for each that can be read, none for the rest. Never written here.
        // That 2 means Power saving rests on one look at his laptop.
        static readonly string[][] Once = {
            new[] { "AudioBufferSize", "512", "Audio buffer 512." },
            new[] { "StemWaveformDisplay", "0", "Stem waveform off." },
            new[] { "trackAnalysisProcessMode", "2", "Analysis: Power saving." } };

        static IEnumerable<DjCheck> OneTime()
        {
            string text;
            try { text = RekordboxSettings(); }
            catch (Exception) { return new DjCheck[0]; }
            return from one in Once
                   let found = Regex.Match(text, "name=\"" + one[0] + "\"\\s+val=\"([^\"]*)\"")
                   where found.Success
                   select Say(found.Groups[1].Value == one[1], one[2]);
        }

        static string Gb(long bytes) { return (bytes / 1073741824.0).ToString("0.0") + " GB"; }

        public static string Size(long bytes) { return bytes < 1L << 30 ? (bytes >> 20) + " MB" : Gb(bytes); }

        Task<List<string>> Later(Action<List<string>> work)
        {
            return Task.Run(() =>
            {
                var said = new List<string>();
                lock (gate)
                    try { work(said); }
                    catch (Exception e) { said.Add("Something went wrong: " + e.Message + (IsOn ? " Press Off to put things back." : "")); }
                return said;
            });
        }

        static string Free()
        {
            try { return Gb(FreeMemory()); }
            catch (Exception) { return null; }
        }

        void TurnOn(string[] names, List<string> said)
        {
            // first of all: rekordbox must find them connected. A speaker never stops the rest.
            try { said.AddRange(Speakers(Running(Rb).Count > 0)); }
            catch (Exception e) { said.Add("The speakers could not be connected anew: " + e.Message); }
            string free = Free();
            string[] allowed = names.Where(Allowed).ToArray();
            List<DjProc> all = Running(allowed), open = all.Where(MayClose).ToList();
            // no path: most likely it runs as administrator, and we could not open it again
            foreach (string name in allowed.Where(n => all.Any(p => Same(p.Name, n)) && !open.Any(p => Same(p.Name, n))))
                said.Add(Title(name, all.First(p => Same(p.Name, name)).Path) + " cannot be closed from here, so it is left open.");
            string was = ActivePlan(2);
            var state = new DjState { Plan = ActivePlan(), Programs = new List<DjProgram>() };
            if (state.Plan == Plan) { state.Plan = Balanced; was = "Balanced"; }    // ours was left behind without its file
            foreach (string name in allowed)
            {
                // of several processes of this name, the one with a window; only its path is closed and opened again
                DjProc p = open.Where(o => Same(o.Name, name)).OrderByDescending(o => o.Window).FirstOrDefault();
                state.Programs.Add(p == null ? new DjProgram { Name = name }
                    : new DjProgram { Name = name, Path = p.Path, Store = p.Store, Running = true });
            }
            bool charged = Charger() == true;
            string mode = charged ? Mode() : null;
            if (mode != BestMode) state.Mode = mode;
            Save(state, true);                                               // on disk before the first change

            if (!charged) said.Add("The charger is not plugged in, so the laptop is not at its fastest. Plug it in, then turn DJ start off and on again.");
            else if (state.Mode != null)
            {
                // before the plan: on a High performance plan Windows has no power modes
                bool set = Power("/overlaysetactive " + BestMode) != null && Mode() == BestMode;
                said.Add(set ? "The power mode is now Best performance." : "Windows did not take the power mode Best performance.");
            }
            string[] refused = state.Plan != null ? FastPlan(state.Plan) : null;
            bool fast = refused != null && ActivePlan() == Plan;
            said.Add(fast ? "The power plan is now Pregame DJ (it was " + was + ")." : "The power plan could not be changed.");
            if (fast) said.AddRange(refused);

            DjProgram[] closing = state.Programs.Where(p => p.Running).ToArray();
            var had = closing.ToDictionary(p => p, p => open.Where(o => Is(o, p)).SelectMany(o => OpenWindows(o.Id)).ToArray());
            foreach (DjProgram program in closing)
            {
                if (Same(program.Name, "OneDrive")) Start(program.Path, "/shutdown");    // its own way to quit
                else foreach (DjProc p in open.Where(o => o.Window && Is(o, program))) AskIfSame(p);
            }
            string[] asked = closing.Select(p => p.Name).ToArray();
            Func<DjProc, bool> ours = o => closing.Any(p => Is(o, p));
            List<DjProc> left = Left(asked, ours, CloseWait), flow = left.Where(o => Same(o.Name, Flow) && o.Path != null).ToList();
            if (flow.Count > 0) { flow.ForEach(End); left = Left(asked, ours, 1000); }
            string[] gone = closing.Where(p => !left.Any(o => Is(o, p))).Select(p => Title(p.Name, p.Path)).ToArray();
            if (gone.Length > 0) said.Add("Closed: " + string.Join(", ", gone) + ".");
            foreach (DjProgram p in closing.Where(p => left.Any(o => Is(o, p))))
            {
                p.Part = had[p].Except(left.Where(o => Is(o, p)).SelectMany(o => OpenWindows(o.Id))).Any();
                if (p.Part) Save(state, false);
                said.Add(Title(p.Name, p.Path) + (p.Part ? " is still open, so it is left as it is. Part of it closed, and Off opens it again."
                    : " did not close, so it is left open.") + " Quit it from its icon near the clock if you want it closed.");
            }
            string now = Free();
            if (free != null && now != null) said.Add("Free memory: " + free + " before, " + now + " now.");
            if (Running(Rb).Count == 0) StartRekordbox(said);
        }

        void TurnOff(List<string> said)
        {
            if (!IsOn) { said.Add("DJ mode is not on."); return; }
            DjState state = null;
            string text = File.ReadAllText(file);
            try { state = new JavaScriptSerializer().Deserialize<DjState>(text); }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            bool damaged = state == null || state.Programs == null
                || state.Programs.Any(p => p == null || p.Name == null || p.Running && p.Path == null);
            if (damaged)
            {
                said.Add("The saved file is damaged, so no program could be opened again. Open the ones you need yourself.");
                said.Add("Check the Windows power mode yourself too.");
                state = new DjState { Plan = Balanced, Programs = new List<DjProgram>() };
            }

            if (state.Plan != null)
            {
                string now = ActivePlan();
                string plans = Power("/list");
                bool lost = now == Plan && plans != null && plans.IndexOf(state.Plan, StringComparison.OrdinalIgnoreCase) < 0;
                if (lost) state.Plan = Balanced;                             // his old one has been deleted since
                if (now == null || now == Plan && Power("/setactive " + state.Plan) == null)
                    said.Add("The power plan could not be put back yet.");
                else
                {
                    Power("/delete " + Plan);
                    if (now == Plan) said.Add(damaged ? "Your old power plan is not known, so Balanced is set now."
                        : lost ? "Your old power plan is gone, so Balanced is set now." : "The power plan is back.");
                    else if (now != state.Plan && !damaged) said.Add("The power plan was changed since On, so it stays.");
                    state.Plan = null;
                    Save(state, false);
                }
            }

            if (state.Mode != null)
            {
                bool still = Mode() == BestMode;
                if (still && Charger() != true)                              // Windows would change the one for the battery
                    said.Add("The power mode can go back only with the charger in. Plug it in and turn DJ start off once more.");
                else if (still && (Power("/overlaysetactive " + state.Mode) == null || Mode() != state.Mode))
                    said.Add("The power mode could not be put back yet.");
                else
                {
                    if (still) said.Add("The power mode is back.");
                    else if (Mode() != state.Mode) said.Add("The power mode was changed since On, so it stays.");      // else On never changed it
                    state.Mode = null;
                    Save(state, false);
                }
            }

            List<DjProc> open = Running(state.Programs.Select(p => p.Name).ToArray());
            foreach (DjProgram p in state.Programs.ToArray())
            {
                // open already: at its path, as the same Store app, or moved by an update and running from its new place
                if (p.Running && (p.Part || !open.Any(o => Is(o, p)
                    || Same(o.Name, p.Name) && (p.Store != null ? Same(o.Store, p.Store) : !There(p.Path)))))
                    try
                    {
                        if (p.Store != null) Start("explorer.exe", "shell:AppsFolder\\" + p.Store);
                        else Start(p.Path, Same(p.Name, "OneDrive") ? "/background" : "");
                        said.Add("Opened " + Title(p.Name, p.Path) + " again.");
                    }
                    catch (FileNotFoundException) { said.Add(Title(p.Name, p.Path) + " is no longer at " + p.Path + ", so it was not opened."); }
                    catch (Exception e)
                    {
                        // tried once more on the next Off; after that the line goes, or one program keeps DJ mode on for good
                        said.Add(Title(p.Name, p.Path) + (p.Failed ? " could not be opened twice, so open it yourself: "
                            : " could not be opened: ") + e.Message);
                        if (!p.Failed) { p.Failed = true; Save(state, false); continue; }
                    }
                state.Programs.Remove(p);                                    // a line goes only once it is done
                Save(state, false);
            }
            if (state.Plan == null && state.Mode == null && state.Programs.Count == 0)
            {
                File.Delete(file);
                said.Add("DJ mode is off.");
            }
        }

        void Save(DjState state, bool first)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string part = file + ".new";
            byte[] bytes = Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(state));
            using (var s = new FileStream(part, FileMode.Create))
            {
                s.Write(bytes, 0, bytes.Length);
                s.Flush(true);
            }
            if (first) File.Move(part, file);                                // fails rather than overwrite a saved state
            else File.Replace(part, file, null);
        }

        static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

        // the saved program, or one of its name whose path cannot be read
        static bool Is(DjProc o, DjProgram p) { return Same(o.Name, p.Name) && (o.Path == null || Same(o.Path, p.Path)); }

        internal static bool Allowed(string name) { return !Never.Any(x => name.StartsWith(x, StringComparison.OrdinalIgnoreCase)); }

        // false: no path, part of Windows, its maker or what it is says leave it, or its file cannot be read (an update just
        // removed it)
        static bool MayClose(DjProc p)
        {
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\";
            if (p.Path == null || p.Path.StartsWith(windows, StringComparison.OrdinalIgnoreCase)) return false;
            try
            {
                string[] about = About(p.Path);
                return !Makers.IsMatch("" + about[0]) && !Tools.IsMatch(p.Name + " " + about[1]);
            }
            catch (Exception) { return false; }
        }

        // the id may have passed to another program since it was listed, so name and path are read again first
        static void AskIfSame(DjProc p)
        {
            if (Running(new[] { p.Name }).Any(o => o.Id == p.Id && Same(o.Path, p.Path))) Ask(p);
        }

        // waits, at most this long, until none of these is running; gives back the ones that still are
        static List<DjProc> Left(string[] names, Func<DjProc, bool> ours, int wait)
        {
            var clock = Stopwatch.StartNew();
            while (true)
            {
                List<DjProc> left = Running(names).Where(ours).ToList();
                if (left.Count == 0 || clock.ElapsedMilliseconds >= wait) return left;
                Thread.Sleep(100);
            }
        }

        // the id of the plan in use, or with 2 its name; null when it cannot be read
        static string ActivePlan(int part = 1)
        {
            Match m = Regex.Match(Power("/getactivescheme") ?? "", @"([0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12})(?:\s+\((.*)\))?",
                RegexOptions.IgnoreCase);
            return !m.Success ? null : part == 1 ? m.Groups[1].Value.ToLowerInvariant() : m.Groups[2].Value;
        }

        // his plans are never edited: ours is a copy of High performance, or of his own where there is none. Gives back what was refused.
        static string[] FastPlan(string old)
        {
            if (Power("/duplicatescheme " + Fast + " " + Plan) == null) Power("/duplicatescheme " + old + " " + Plan);
            Power("/changename " + Plan + " \"Pregame DJ\"");
            Power("/setacvalueindex " + Plan + " SUB_PROCESSOR PROCTHROTTLEMIN 100");
            var refused = new List<string>();
            if (new[] { "/setacvalueindex ", "/setdcvalueindex " }.Count(set => Power(set + Plan + UsbSleep + "0") != null) < 2)
                refused.Add("Windows did not let USB sleep be switched off, so the controller may drop out.");
            if (Power("/query " + Plan + Graphics) != null && Power("/setacvalueindex " + Plan + Graphics + "2") == null)
                refused.Add("The graphics could not be set to full speed.");
            Power("/setactive " + Plan);
            return refused.ToArray();
        }

        // ---- the real computer ----

        static List<DjProc> Processes(ICollection<string> names)
        {
            var list = new List<DjProc>();
            int session = Process.GetCurrentProcess().SessionId;
            foreach (string name in names)
                foreach (Process p in Process.GetProcessesByName(name))
                    using (p)
                        try
                        {
                            if (p.SessionId != session) continue;
                            var found = new DjProc { Id = p.Id, Name = name, Window = p.MainWindowHandle != IntPtr.Zero };
                            list.Add(found);                                  // counts as running even if the rest is refused
                            found.Path = p.MainModule.FileName;
                            int length = 256;
                            var id = new StringBuilder(length);
                            if (GetApplicationUserModelId(p.Handle, ref length, id) == 0) found.Store = id.ToString();
                        }
                        // one that ended meanwhile, or runs as administrator: without a path it is never closed
                        catch (System.ComponentModel.Win32Exception) { }
                        catch (InvalidOperationException) { }
            return list;
        }

        static string[] Windowed()
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int session = Process.GetCurrentProcess().SessionId;
            foreach (Process p in Process.GetProcesses())
                using (p)
                    try { if (p.SessionId == session && p.MainWindowHandle != IntPtr.Zero) names.Add(p.ProcessName); }
                    catch (System.ComponentModel.Win32Exception) { }
                    catch (InvalidOperationException) { }                    // ended meanwhile
            return names.ToArray();
        }

        // every window of its own, as a click on each one's X; never a kill. One that is waiting behind its own question
        // (greyed) is left alone, and so is the question, which belongs to it: to close that would be to answer it.
        static void AskToClose(DjProc program)
        {
            foreach (IntPtr window in OpenWindows(program.Id))
                if (IsWindowEnabled(window)) PostMessage(window, 0x10, IntPtr.Zero, IntPtr.Zero);      // WM_CLOSE
        }

        static IntPtr[] VisibleWindows(int process)
        {
            var found = new List<IntPtr>();
            EnumWindows((window, more) =>
            {
                int id;
                GetWindowThreadProcessId(window, out id);
                if (id == process && IsWindowVisible(window) && GetWindow(window, 4) == IntPtr.Zero) found.Add(window);      // 4: owner
                return true;
            }, IntPtr.Zero);
            return found.ToArray();
        }

        static void Launch(string path, string arguments)
        {
            if (Path.IsPathRooted(path) && !File.Exists(path)) throw new FileNotFoundException("not found", path);
            var start = new ProcessStartInfo(path, arguments);
            if (Path.IsPathRooted(path)) start.WorkingDirectory = Path.GetDirectoryName(path);
            using (Process.Start(start)) { }
        }

        static string PowerCfg(string arguments)
        {
            var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "powercfg.exe"), arguments)
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using (Process p = Process.Start(start))
                return p.WaitForExit(5000) && p.ExitCode == 0 ? p.StandardOutput.ReadToEnd() : null;
        }

        static string[] Installed()
        {
            string[] best = null;
            foreach (RegistryView view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
                using (RegistryKey root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view))
                using (RegistryKey all = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"))
                    foreach (string name in all.GetSubKeyNames())
                        using (RegistryKey key = all.OpenSubKey(name))
                        {
                            if (key == null || !Regex.IsMatch("" + key.GetValue("DisplayName"), @"^rekordbox \d")) continue;
                            string exe = ("" + key.GetValue("DisplayIcon")).Split(',')[0].Trim('"');
                            string version = "" + key.GetValue("DisplayVersion");
                            if (!exe.EndsWith("rekordbox.exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(exe))
                                exe = Shortcut();
                            if (exe != null && (best == null || Number(version) > Number(best[1])))
                                best = new[] { exe, version };
                        }
            return best;
        }

        static string Shortcut()
        {
            string menu = Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms);
            return Directory.EnumerateFiles(menu, "rekordbox ?*.lnk", SearchOption.AllDirectories)
                .Where(f => Regex.IsMatch(Path.GetFileName(f), @"^rekordbox \d"))
                .OrderByDescending(f => Number(Path.GetFileName(f))).FirstOrDefault();
        }

        // the version in the text, as numbers: 7.2.14 is newer than 7.2.9; none there counts as oldest
        internal static Version Number(string text)
        {
            Version found;
            return Version.TryParse(Regex.Match(text, @"\d+(\.\d+){1,3}").Value, out found) ? found : new Version();
        }

        [DllImport("kernel32.dll")]
        static extern bool GlobalMemoryStatusEx([In, Out] ulong[] status);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern int GetApplicationUserModelId(IntPtr process, ref int length, StringBuilder id);
        [DllImport("winmm.dll")]
        static extern int midiInGetNumDevs();
        [DllImport("winmm.dll", EntryPoint = "midiInGetDevCapsW")]
        static extern int midiInGetDevCaps(IntPtr device, byte[] caps, int size);
        [DllImport("winmm.dll")]
        static extern int waveOutGetNumDevs();
        delegate bool EachWindow(IntPtr window, IntPtr more);
        [DllImport("user32.dll")]
        static extern bool EnumWindows(EachWindow each, IntPtr more);
        [DllImport("user32.dll")]
        static extern int GetWindowThreadProcessId(IntPtr window, out int process);
        [DllImport("user32.dll")]
        static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")]
        static extern bool IsWindowEnabled(IntPtr window);
        [DllImport("user32.dll")]
        static extern IntPtr GetWindow(IntPtr window, int which);
        [DllImport("user32.dll", EntryPoint = "PostMessageW")]
        static extern bool PostMessage(IntPtr window, int message, IntPtr w, IntPtr l);
    }
}
