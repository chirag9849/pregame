// The real engine playing straight into the slowest speaker, on the real outputs, without a sound anybody can hear: noise at
// -100 dB, and every volume Windows does itself goes down to 2 % and back. A speaker that does its own volume may miss a change, so
// its volume is left alone. Does nothing if a program is making sound, and ends itself as soon as one starts.
// Changes the Windows output for a minute or two and puts it back. Settings and borrowed.txt are a copy in the temp folder, with
// every speaker marked as timed, so no test sound can start.
// Run it only through tests\live.ps1, which pauses his music and plays it again:
//   live.ps1 <headphones> <TV over HDMI> <slowest speaker>       parts of their names
//   live.ps1 <headphones> <TV over HDMI> <slowest speaker> drop  only: speakers that go and come back (Windows' own "disable")
//   live.ps1 <headphones> <TV over HDMI> <slowest speaker> dry   only turns down and puts back
//   DirectTest state                                             prints the outputs, changes nothing
//   DirectTest heard <output>                                    is a program heard there? Sends that speaker its volume again
//   DirectTest state <file>, DirectTest put <file>               notes how all stands, puts it back
// A second process puts everything back as well, also if this one is killed: see keeper.txt in the folder of the log.
// test.bat DirectTest Ring.cs Player.cs Equalizer.cs Limiter.cs Measure.cs Model.cs Engine.cs Source.cs Output.cs Devices.cs Wasapi.cs QuietApps.cs Settings.cs RaveLink.cs Mic.cs Inside.cs Brand.cs tests\InsideLive.cs
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;

namespace RaveSpeakers
{
    static unsafe partial class DirectTest
    {
        const string FolderName = "RAVESPEAKERS_TEST", StopName = "Local\\RaveSpeakers.DirectTest";
        const float Amp = 1e-5f;
        const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        static int failures;
        static Engine engine;

        static readonly List<string> said = new List<string>();
        static void Check(bool ok, string text) { said.Add((ok ? "ok    " : "FAIL  ") + text); Console.WriteLine(said[said.Count - 1]); if (!ok) failures++; }
        static string N(double v) { return v.ToString("0.0", Settings.Plain); }
        static object Field(object o, string name) { return o.GetType().GetField(name, Any).GetValue(o); }

        [MTAThread]
        static int Main(string[] a)
        {
            string folder = Environment.GetEnvironmentVariable(FolderName);
            bool first = folder == null;
            string mine = Path.Combine(Settings.Folder, "settings.txt");
            if (!File.Exists(mine)) mine = Path.Combine(Path.GetDirectoryName(Settings.Folder), Place.OldSpeakers, "settings.txt");     // the app has not moved it yet
            if (first)
            {
                folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ravespeakers-direct-" + Guid.NewGuid().ToString("N"))).FullName;
                Environment.SetEnvironmentVariable(FolderName, folder);
            }
            typeof(Settings).GetField("file", Any).SetValue(null, Path.Combine(folder, "settings.txt"));
            typeof(Log).GetField("file", Any).SetValue(null, Path.Combine(folder, "log.txt"));
            typeof(QuietApps).GetField("file", Any).SetValue(null, Path.Combine(folder, "borrowed.txt"));

            string what = a.Length > 0 ? a[0] : "";
            if (what == "--guard") { QuietApps.Launch("--watch " + a[1]); return 0; }
            if (what == "--watch") { QuietApps.Watch(int.Parse(a[1])); return 0; }
            if (what == "--restore") { QuietApps.Restore(); return 0; }
            if (what == "--start") { QuietApps.Launch("--noise " + a[1] + " " + a[2] + " " + a[3]); return 0; }     // not our own child: those are never captured
            if (what == "--noise") { Noise(a[1], float.Parse(a[2], Settings.Plain), float.Parse(a[3], Settings.Plain)); return 0; }
            if (what == "--play") { using (engine = new Engine()) { Thread.Sleep(2500); Tick(a[1]); engine.Play(); Thread.Sleep(30000); } return 0; }
            if (what == "--hold") { QuietApps.Launch("--keep " + a[1]); return 0; }
            if (what == "--keep") { Keep(int.Parse(a[1])); return 0; }
            if (what == "state") { if (a.Length > 1) File.WriteAllLines(a[1], State("R")); Console.WriteLine(string.Join("\n", State())); return 0; }
            if (what == "put") return PutAll(File.ReadAllLines(a[1]));
            if (what == "inside") { int good = 1; Probe(a[1], double.Parse(a[2], Settings.Plain), ref good); return good; }
            if (what == "again")
            {
                Device d = Devices.List(Native.Render).Find(delegate(Device o) { return Has(o.Name, a[1]); });
                try { return Devices.Reconnect(d.Id, d.Name, "asked by DirectTest") ? 0 : 1; }
                catch (NotSupportedException e) { Console.WriteLine(d.Name + ": " + e.Message); return 1; }
            }
            if (what == "heard") return Heard(Devices.List(Native.Render).Find(delegate(Device d) { return Has(d.Name, a[1]); }).Id);
            if (a.Length != 3 && !(a.Length == 4 && (a[3] == "drop" || a[3] == "sink" || a[3] == "dry"))) { Console.WriteLine("DirectTest <headphones> <TV> <slowest>"); return 1; }

            for (int i = 0; i < 20; i++)
            {
                if (Loudest() > 0) { Console.WriteLine("Something is playing. Nothing was tested."); return 2; }
                Thread.Sleep(100);
            }
            List<string> lines = new List<string>();
            foreach (string line in File.ReadAllLines(mine))
            {
                string[] f = line.Split('\t');
                if (f[0] == "speaker") { f[4] = "0"; f[6] = "0"; f[8] = "1"; for (int i = 9; i < f.Length; i++) f[i] = "0.0"; }
                else if (f[0] == "source") f[1] = "";
                lines.Add(string.Join("\t", f));
            }
            File.WriteAllLines(Path.Combine(folder, "settings.txt"), lines);
            string before = Defaults();
            string[] state = State("R");
            string asBefore = string.Join("\n", State());
            Console.WriteLine(asBefore);
            File.WriteAllLines(Path.Combine(folder, "state.txt"), state);
            QuietApps.Launch("--hold " + Process.GetCurrentProcess().Id);
            Thread.Sleep(1000);                                            // it notes for itself how all stood
            using (EventWaitHandle stop = new EventWaitHandle(false, EventResetMode.ManualReset, StopName))
                try
                {
                    Thread watch = new Thread(StopIfHePlays); watch.IsBackground = true; watch.Start();
                    foreach (Device d in Devices.List(Native.Render)) FullInMixer(d.Id);
                    foreach (string line in state)
                    {
                        string[] f = line.Split('\t');
                        if (f[0] == "volume" && !OwnVolume(f[1]) && float.Parse(f[3], Settings.Plain) > 0.02f) SetVolume(f[1], 0.02f);
                    }
                    if (a.Length == 4 && a[3] == "dry") Thread.Sleep(3000);
                    else {
                    IAudioEndpointVolume tv = Wasapi.Activate<IAudioEndpointVolume>(Devices.Open(Devices.List(Native.Render).Find(delegate(Device d) { return Has(d.Name, a[1]); }).Id));
                    using (engine = new Engine())
                    {
                        Thread.Sleep(2500);
                        QuietApps.Launch("--start default " + Amp.ToString("R", Settings.Plain) + " 1");
                        if (a.Length == 4 && a[3] == "sink") Sink(a); else if (a.Length == 4) Drop(a, before); else Run(a, before, tv);
                    }
                    if (a.Length == 3) Crash(a, before);
                    }
                }
                finally
                {
                    stop.Set();
                    Thread.Sleep(500);
                    Put(state);
                }
            Check(string.Join("\n", State()) == asBefore, "outputs, volumes, mutes and the Windows output are as before");
            Console.WriteLine("log: " + Path.Combine(folder, "log.txt"));
            Console.WriteLine(failures + " failures");
            return failures;
        }

        // ---- the outputs as they were ----

        static string[] State(string digits = "0.000")
        {
            List<string> l = new List<string>();
            foreach (Device d in Devices.List(Native.Render, true))
            {
                IAudioEndpointVolume v = Wasapi.Activate<IAudioEndpointVolume>(Devices.Open(d.Id));
                float level; int mute; v.GetMasterVolumeLevelScalar(out level); v.GetMute(out mute);
                l.Add("volume\t" + d.Id + "\t" + d.Name + "\t" + level.ToString(digits, Settings.Plain) + "\t" + mute);
            }
            l.Sort();
            for (int role = 0; role < 3; role++) l.Add("default\t" + Devices.DefaultId(Native.Render, role) + "\t" + role);
            return l.ToArray();
        }

        static bool OwnVolume(string id) { uint own; Wasapi.Activate<IAudioEndpointVolume>(Devices.Open(id)).QueryHardwareSupport(out own); return (own & 1) != 0; }
        // Windows remembers for each output how loud this program was in the mixer, and starts with that again: the noise would be too
        // quiet for the ears. Not the volume of the output.
        static void FullInMixer(string id)
        {
            IAudioSessionManager2 m = Wasapi.Activate<IAudioSessionManager2>(Devices.Open(id));
            ISimpleAudioVolume v;
            Wasapi.Check(m.GetSimpleAudioVolume(IntPtr.Zero, 0, out v), "mixer");
            Wasapi.Check(v.SetMasterVolume(1, IntPtr.Zero), "mixer");
            Wasapi.Check(v.SetMute(0, IntPtr.Zero), "mixer");
            Wasapi.Release(v); Wasapi.Release(m);
        }
        static void SetVolume(string id, float level) { Wasapi.Activate<IAudioEndpointVolume>(Devices.Open(id)).SetMasterVolumeLevelScalar(level, IntPtr.Zero); }

        static void Put(string[] state)
        {
            foreach (string line in state) if (line.StartsWith("volume")) Show(line.Split('\t')[1], 1);
            Wait(5, delegate { return State().Length == state.Length; });
            foreach (string line in state)
            {
                string[] f = line.Split('\t');
                try
                {
                    if (f[0] == "default") { if (Devices.DefaultId(Native.Render, int.Parse(f[2])) != f[1]) Devices.SetDefault(f[1], int.Parse(f[2])); continue; }
                    if (!OwnVolume(f[1]) || File.Exists(Hidden) && File.ReadAllText(Hidden).Contains(f[1])) Devices.SetVolume(f[1], float.Parse(f[3], Settings.Plain), f[4] != "0");
                }
                catch (AudioException e) { Console.WriteLine(f[2] + ": " + e.Message); }
            }
        }

        // After the sound service has restarted: every volume is sent again, also to the speakers that do their own.
        static int PutAll(string[] state)
        {
            File.WriteAllLines(Hidden, state);
            Put(state);
            string was = string.Join("\n", Array.ConvertAll(state, delegate(string line) { string[] f = line.Split('\t'); if (f[0] == "volume") f[3] = float.Parse(f[3], Settings.Plain).ToString("0.000", Settings.Plain); return string.Join("\t", f); }));
            bool same = string.Join("\n", State()) == was;
            if (!same) Console.WriteLine(string.Join("\n", State()));
            Console.WriteLine(same ? "volumes, mutes and the Windows output are as before" : "NOT as before");
            return same ? 0 : 1;
        }

        // The second process: whatever became of the first, everything is put back, last of all.
        static void Keep(int pid)
        {
            string folder = Environment.GetEnvironmentVariable(FolderName);
            string[] state = File.ReadAllLines(Path.Combine(folder, "state.txt"));
            string asBefore = string.Join("\n", State());
            try { using (Process p = Process.GetProcessById(pid)) p.WaitForExit(); } catch (ArgumentException) { }
            EventWaitHandle stop;
            if (EventWaitHandle.TryOpenExisting(StopName, out stop)) stop.Set();          // the noise ends too
            CurvesOff(state);                                              // first: his video would have the test's curve for 3 s more
            foreach (string line in state) if (line.StartsWith("volume")) Show(line.Split('\t')[1], 1);
            Put(state);                                                    // at once: he is waiting for his video
            if (string.Join("\n", State()) == asBefore) File.WriteAllText(Path.Combine(folder, "back.txt"), "");
            Wait(10, delegate { return !File.Exists(Path.Combine(folder, "borrowed.txt")); });
            Thread.Sleep(1000);
            Put(state);
            string now = string.Join("\n", State());
            File.WriteAllText(Path.Combine(folder, "keeper.txt"), (now == asBefore ? "as before" : "NOT as before") + "\n" + now + "\n");
        }

        static void CurvesOff(string[] state)
        {
            foreach (string folder in new[] { Inside.Folder, Inside.OldFolder })
            {
                Inside.Folder = folder;
                foreach (string line in state) if (line.StartsWith("volume")) Inside.Off(line.Split('\t')[1]);
            }
        }

        // Takes an output away and brings it back. A Bluetooth one really: its connection ends and is made again. Windows' own "disable"
        // and "enable" left his headset silent although Windows went on playing to it (29 Dec 2026), and no program can notice that.
        static string Hidden { get { return Path.Combine(Environment.GetEnvironmentVariable(FolderName), "hidden.txt"); } }
        static void Show(string id, int visible)
        {
            if (visible == 0) File.AppendAllText(Hidden, id + "\n");
            IKsControl radio = Devices.Radio(id);
            if (radio == null) ((IShowEndpoint)new PolicyConfigClass()).SetEndpointVisibility(id, visible);
            else Devices.Connect(radio, id, visible == 1);
        }

        [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShowEndpoint
        {
            void U1(); void U2(); void U3(); void U4(); void U5(); void U6(); void U7(); void U8(); void U9(); void U10(); void U11();
            [PreserveSig] int SetEndpointVisibility([MarshalAs(UnmanagedType.LPWStr)] string id, int visible);
        }

        static bool Has(string name, string part) { return name.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0; }
        static string Defaults() { return Devices.DefaultId(Native.Render, 0) + "\n" + Devices.DefaultId(Native.Render, 1) + "\n" + Devices.DefaultId(Native.Render, 2); }
        static Speaker Find(string part) { return engine.Speakers.Find(delegate(Speaker s) { return Has(s.Name, part) && s.Connected; }); }
        static void Tick(string names)
        {
            string[] on = names.Split(',');
            foreach (Speaker s in engine.Speakers) engine.SetOn(s, Array.Exists(on, delegate(string n) { return Has(s.Name, n); }));
        }
        static bool Wait(double seconds, Func<bool> done)
        {
            for (double until = Clock.Now() + seconds; Clock.Now() < until; Thread.Sleep(20)) if (done()) return true;
            return false;
        }

        // The loudest any program is just now, and which one.
        static uint loudest;
        static float Loudest() { return Loudest(out loudest); }
        static float Loudest(out uint who, string only = null)
        {
            float most = 0; uint pid = 0;
            foreach (Device d in Devices.List(Native.Render, true))
            {
                if (only != null && d.Id != only) continue;
                object m;
                try { m = typeof(QuietApps).GetMethod("Manager", Any).Invoke(null, new object[] { d.Id }); } catch (TargetInvocationException) { continue; }     // just gone
                Action<IAudioSessionControl2> look = delegate(IAudioSessionControl2 s)
                {
                    float peak;
                    if (((IAudioMeterInformation)s).GetPeakValue(out peak) >= 0 && peak > most) { most = peak; s.GetProcessId(out pid); }
                };
                typeof(QuietApps).GetMethod("Each", Any).Invoke(null, new object[] { m, look });
                Wasapi.Release(m);
            }
            who = pid;
            return most;
        }

        // He may start a video at any time: then this ends at once, and the second process puts everything back.
        static void StopIfHePlays()
        {
            Dictionary<uint, bool> ours = new Dictionary<uint, bool>();
            for (int heard = 0; ; Thread.Sleep(100))
            {
                bool his; uint pid;
                if (Loudest(out pid) <= 0.0005f) { heard = Math.Max(0, heard - 1); continue; }
                if (!ours.TryGetValue(pid, out his)) try { ours[pid] = his = Process.GetProcessById((int)pid).ProcessName != Process.GetCurrentProcess().ProcessName; } catch (ArgumentException) { continue; }
                if (!his || ++heard < 10) continue;
                Console.WriteLine("STOPPED: program " + pid + " plays sound"); Console.Out.Flush();
                Process.GetCurrentProcess().Kill();
            }
        }

        // After a test: does his music reach that output again? Its volume is sent once more while it does.
        static int Heard(string id)
        {
            float most = 0; uint pid, who = 0;
            for (int i = 0; i < 30; i++, Thread.Sleep(100)) { float l = Loudest(out pid, id); if (l > most) { most = l; who = pid; } }
            Console.WriteLine(most > 0.0005f ? "program " + who + " is heard there, peak " + most.ToString("0.000", Settings.Plain) : "nothing is heard there");
            float level; int mute; IAudioEndpointVolume v = Wasapi.Activate<IAudioEndpointVolume>(Devices.Open(id));
            v.GetMasterVolumeLevelScalar(out level); v.GetMute(out mute);
            Devices.SetVolume(id, level, mute != 0);
            Console.WriteLine("volume " + level.ToString("0.000", Settings.Plain) + " sent again, mute " + mute);
            return most > 0.0005f ? 0 : 1;
        }

        // Plays noise into one output, or into whichever is the Windows one, as a program does. 'volume' is its own in the mixer.
        static void Noise(string to, float amp, float volume)
        {
            EventWaitHandle stop = EventWaitHandle.OpenExisting(StopName);
            Random random = new Random(5);
            double smooth = 0;
            for (double end = Clock.Now() + 900; Clock.Now() < end && !stop.WaitOne(0); )
            {
                string id = to == "default" ? Devices.DefaultId(Native.Render, 1) : to;
                IAudioClient c = null; IAudioRenderClient w = null; IChannelAudioVolume own = null;
                try
                {
                    IMMDevice d = Devices.Open(id);
                    c = Wasapi.Activate<IAudioClient>(d);
                    WaveFormat f = Wasapi.MixFormat(c);
                    Wasapi.Initialize(c, f, 0, 1000000, "open");
                    w = Wasapi.Service<IAudioRenderClient>(c);
                    own = Wasapi.Service<IChannelAudioVolume>(c);
                    uint size, used; IntPtr p; c.GetBufferSize(out size);
                    FullInMixer(id);
                    if (volume != 1) for (uint i = 0; i < f.Channels; i++) own.SetChannelVolume(i, volume, IntPtr.Zero);
                    c.Start();
                    while (!stop.WaitOne(5) && (to != "default" || Devices.DefaultId(Native.Render, 1) == id))
                    {
                        Wasapi.Check(c.GetCurrentPadding(out used), "play");
                        uint n = size / 2 > used ? size / 2 - used : 0;
                        if (n == 0) continue;
                        Wasapi.Check(w.GetBuffer(n, out p), "play");
                        float* o = (float*)p;
                        for (uint i = 0; i < n; i++, o += f.Channels)
                        {
                            smooth += (random.NextDouble() * 2 - 1 - smooth) * 0.5;       // no treble, so that it can be read between two samples
                            for (int k = 0; k < f.Channels; k++) o[k] = k < 2 ? (float)smooth * amp : 0;
                        }
                        w.ReleaseBuffer(n, 0);
                    }
                    c.Stop();
                    if (volume != 1) for (uint i = 0; i < f.Channels; i++) own.SetChannelVolume(i, 1, IntPtr.Zero);
                }
                catch (AudioException) { Thread.Sleep(20); }
                Wasapi.Release(w); Wasapi.Release(own); Wasapi.Release(c);
            }
        }

        static double At(Ring r, double time)
        {
            double at = r.FrameAt(time), whole = Math.Floor(at);
            float* x = r.Data + 2 * ((long)whole & Ring.Mask);
            return x[0] + (at - whole) * (x[2] - x[0]);
        }

        static double Db(Ring r, double from, double seconds)
        {
            double sum = 0; int n = (int)(seconds * 48000);
            for (int i = 0; i < n; i++) { double v = At(r, from + i / 48000.0); sum += v * v; }
            return 20 * Math.Log10(Math.Sqrt(sum / n) + 1e-12);
        }

        // How much later the same sound is in b than in a, in ms; NaN if it is not the same sound.
        static double Later(Ring a, Ring b, int from = 0, int to = 400)
        {
            const int n = 4800;
            double end = Clock.Now() - 0.06, best = 0, at = 0, power = 0, sum;
            double[] x = new double[n];
            for (int i = 0; i < n; i++) { x[i] = At(b, end - (n - i) / 48000.0); power += x[i] * x[i]; }
            double[] y = new double[n + 19200];                            // the 400 ms before
            for (int i = 0; i < y.Length; i++) y[i] = At(a, end - (y.Length - i) / 48000.0);
            for (int s = from * 48; s < to * 48; s++)
            {
                sum = 0; double e = 0;
                for (int i = 0; i < n; i++) { double v = y[i + 19200 - s]; sum += x[i] * v; e += v * v; }
                sum /= Math.Sqrt(e * power) + 1e-30;
                if (sum > best) { best = sum; at = s; }
            }
            return best > 0.5 ? at / 48.0 : double.NaN;
        }

        // Waits for the direct speaker and the others, then checks them against each other.
        static void Follow(string title, Speaker last, Speaker[] others, double seconds)
        {
            bool there = Wait(12, delegate { return last.Direct && PlayerOf(last) != null && Array.TrueForAll(others, delegate(Speaker s) { Player p = PlayerOf(s); return p != null && p.Music; }); });
            Check(there && engine.Playing && Math.Abs(engine.TotalMs - last.LateMs) < 0.1 && last.HoldMs == 0, title + ": straight into " + last.Name + ", total " + N(engine.TotalMs) + " ms (its own " + N(last.LateMs) + ")");
            if (!there) return;
            Thread.Sleep(1500);
            int[] starved = Array.ConvertAll(others, delegate(Speaker s) { return PlayerOf(s).Starved; }), dry = Array.ConvertAll(others, delegate(Speaker s) { return OutputOf(s).Glitches; });
            last.Level = 0;
            float meanwhile = 0;
            for (double until = Clock.Now() + seconds; Clock.Now() < until; Thread.Sleep(20))
            {
                float l = Loudest();
                if (l > meanwhile && l > Amp * 1.5) { meanwhile = l; Console.WriteLine("      a program made a sound meanwhile: pid " + loudest + ", " + l.ToString("0.000000") + ", our level " + last.Level.ToString("0.000000") + ", " + DateTime.Now.ToString("HH:mm:ss")); }
            }
            Check(!PlayerOf(last).Music && (float)Field(PlayerOf(last), "gain") == 0 && Defaults() == last.Id + "\n" + last.Id + "\n" + last.Id, title + ": our stream to it is silent, and it is the Windows output for all three uses");
            Check(last.Level > Amp / 3 && last.Level < Math.Max(Amp, meanwhile) * 1.5, title + ": its level in the window " + last.Level.ToString("0.000000"));
            Source heard = (Source)Field(engine, "source");
            for (int i = 0; i < others.Length; i++)
            {
                Speaker s = others[i];
                double apart;
                // Both are heard some 20 ms before their card plays them, but not always equally long: Source.Lead knows.
                using (Source own2 = new Source(s.Id, false, new Speaker { Name = s.Name }, new Plan(), delegate { })) { Thread.Sleep(2500); apart = Later(heard.Ring, own2.Ring) + heard.LagMs - own2.LagMs; }
                Check(Math.Abs(apart - (last.LateMs - s.LateMs)) < 4, title + ": " + s.Name + " gets it " + N(apart) + " ms later, the difference of their delays is " + N(last.LateMs - s.LateMs));
                Check(PlayerOf(s).Starved == starved[i] && OutputOf(s).Glitches == dry[i], title + ": " + s.Name + " in " + N(seconds) + " s: sound came too late " +
                    (PlayerOf(s).Starved - starved[i]) + " times, card ran dry " + (OutputOf(s).Glitches - dry[i]) + " times; waits " + N(s.HoldMs) + " ms");
            }
        }

        static System.Collections.IDictionary LineTable() { return (System.Collections.IDictionary)Field(engine, "lines"); }
        static Output OutputOf(Speaker s) { object l = LineTable()[s.Id]; return l == null ? null : (Output)Field(l, "Out"); }
        static Player PlayerOf(Speaker s) { Output o = OutputOf(s); return o == null ? null : o.Player; }

        static void Run(string[] a, string before, IAudioEndpointVolume tvVolume)
        {
            Speaker phones = Find(a[0]), tv = Find(a[1]), slow = Find(a[2]);

            Tick(a[0]);
            engine.Play();
            Follow("1 one speaker", phones, new Speaker[0], 2);

            Tick(a[0] + "," + a[1]);
            Wait(8, delegate { return tv.Direct; });
            Follow("2 two speakers", tv, new[] { phones }, 5);
            Source heard = (Source)Field(engine, "source");
            float level, right = heard.LagMs; tvVolume.GetMasterVolumeLevelScalar(out level);
            heard.LagMs = right + 10;                                      // as if Windows had put 10 ms more in between
            Thread.Sleep(2500);
            Check(Math.Abs(heard.LagMs - right) < 3 && Math.Abs(engine.TotalMs - tv.LateMs) < 0.1, "2 the TV's card 10 ms later than thought: found out, now " + N(heard.LagMs) + " ms (was " + N(right) + ")");
            using (Source ear = new Source(phones.Id, false, null, new Plan(), delegate { }))
            {
                Thread.Sleep(1500);
                double usual = Db(ear.Ring, Clock.Now() - 0.6, 0.5);
                foreach (float to in new[] { level / 2, level / 20, 0f, level })
                {
                    double from = Clock.Now();
                    tvVolume.SetMasterVolumeLevelScalar(to, IntPtr.Zero);
                    Thread.Sleep(1200);
                    double loudest = -200, softest = 200;
                    for (double t = from; t < from + 1.0; t += 0.01) { double db = Db(ear.Ring, t, 0.01); loudest = Math.Max(loudest, db); softest = Math.Min(softest, db); }
                    double after = Db(ear.Ring, from + 0.6, 0.5);
                    Check(Math.Abs(after - usual) < 2 && loudest < usual + 6 && tv.Direct, "3 " + tv.Name + " to volume " + to.ToString("0.00") + ": " + phones.Name + " " + N(after - usual) + " dB from before; 10 ms pieces while it changed " +
                        N(softest - usual) + " to " + N(loudest - usual) + " dB");
                }
                tvVolume.SetMute(1, IntPtr.Zero);
                Thread.Sleep(1200);
                Check(Math.Abs(Db(ear.Ring, Clock.Now() - 0.6, 0.5) - usual) < 2, "3 " + tv.Name + " muted: " + phones.Name + " " + N(Db(ear.Ring, Clock.Now() - 0.6, 0.5) - usual) + " dB from before");
                tvVolume.SetMute(0, IntPtr.Zero);
                tvVolume.SetMasterVolumeLevelScalar(level / 10, IntPtr.Zero);
            }

            if (slow == null) Console.WriteLine("      " + a[2] + " is not connected: 4 to 6 not tested");
            else
            {
                Tick(string.Join(",", a));
                Wait(8, delegate { return slow.Direct; });
                Follow("4 all three", slow, new[] { tv, phones }, 35);

                engine.SetEq(slow, new float[] { 0, 0, -1, 0, 0, 0, 0, 0, 0, 0 });
                bool there = Wait(12, delegate { Player p = PlayerOf(slow); return !slow.Direct && p != null && p.Music; });
                int dry = there ? OutputOf(slow).Glitches : 0;
                Thread.Sleep(8000);
                Check(there && Defaults() == before && engine.TotalMs > slow.LateMs + 40, "5 equalizer on " + slow.Name + ": the other way, total " + N(engine.TotalMs) + " ms, Windows output as before; card ran dry " + (OutputOf(slow).Glitches - dry) + " times in 8 s");
                engine.SetEq(slow, new float[10]);
                Check(Wait(8, delegate { return slow.Direct; }), "5 equalizer flat again: straight into it");

                // Loud enough to count, turned down by its own volume to -100 dB. Stopped before we would play it ourselves.
                QuietApps.Launch("--start \"" + phones.Id + "\" 0.001 0.01");
                bool seen = Wait(12, delegate { return (double)Field(engine, "notDirectUntil") > 0; });
                engine.Stop();
                Check(seen, "6 a program on another output is noticed");
            }
            engine.Stop();
            Check(Wait(5, delegate { return Defaults() == before && !phones.Direct && !tv.Direct && (slow == null || !slow.Direct); }), "7 stopped: the Windows output is what it was");
        }

        // ---- speakers that go and come back ----

        // Listens to one output all the time, also after it was away, and notes how loud each 10 ms were.
        sealed class Ear
        {
            public Speaker Of; public Source S; public double Next, Again;
            public readonly List<double> At = new List<double>(), Loud = new List<double>();

            public void Look()
            {
                double now = Clock.Now();
                if (S != null && S.Error != null) { S.Dispose(); S = null; }
                if (S == null && now > Again)
                {
                    Again = now + 0.05;
                    try { S = new Source(Of.Id, false, new Speaker { Name = "ear" }, new Plan(), delegate { }); FullInMixer(Of.Id); } catch (AudioException) { }
                    if (S != null) Next = Math.Max(Next, Clock.Now() + 0.02);
                }
                for (; Next < now - 0.05; Next += 0.01) { At.Add(Next); Loud.Add(S == null ? -200 : Db(S.Ring, Next, 0.01)); }
            }

            public bool On(int i) { return Loud[i] > -135; }

            // Longest and total silence from one time to another, in ms.
            public string Gaps(double from, double to, out double most)
            {
                most = 0; double run = 0, all = 0, first = double.NaN, loudest = -300;
                for (int i = 0; i < At.Count; i++)
                {
                    if (At[i] < from || At[i] > to) continue;
                    loudest = Math.Max(loudest, Loud[i]);
                    if (On(i)) { run = 0; continue; }
                    if (double.IsNaN(first)) first = At[i] - from;
                    run += 10; all += 10; most = Math.Max(most, run);
                }
                return Of.Name + (all == 0 ? " never stopped" : " silent for " + N(all) + " ms in all, " + N(most) + " at a time, from +" + N(first * 1000)) + ", loudest " + N(loudest) + " dB";
            }

            public double FirstSound(double from) { for (int i = 0; i < At.Count; i++) if (At[i] >= from && On(i)) return (At[i] - from) * 1000; return double.NaN; }
        }

        static readonly List<Ear> ears = new List<Ear>();
        static volatile bool earsOff;
        static void Listen() { while (!earsOff) { lock (ears) foreach (Ear e in ears) e.Look(); Thread.Sleep(5); } }
        static bool There(string id) { return Devices.List(Native.Render).Exists(delegate(Device d) { return d.Id == id; }); }

        // Does everyone who is there play the same sound at the right moment? The slowest that is there is the measure. 'off': by how much not.
        static bool InStep(out string off)
        {
            off = "";
            bool all = true;
            lock (ears)
            {
                Ear last = null;
                foreach (Ear e in ears) if (e.S != null && (last == null || e.Of.LateMs > last.Of.LateMs)) last = e;
                foreach (Ear e in ears)
                {
                    if (e == last || e.S == null) continue;
                    double want = last.Of.LateMs - e.Of.LateMs, is_ = Later(last.S.Ring, e.S.Ring, (int)want - 30, (int)want + 30) + last.S.LagMs - e.S.LagMs;
                    all &= Math.Abs(is_ - want) < 4;
                    off += (off == "" ? last.Of.Name + " (heard " + N(Source.SkipMs - last.S.LagMs) + " ms before its card)" : "") + ", " + e.Of.Name + " " +
                        (double.IsNaN(is_) ? "not the same sound" : N(is_ - want) + " ms off") + " (" + N(Source.SkipMs - e.S.LagMs) + ")";
                }
            }
            return all;
        }

        // One event, watched for some seconds. 't0' is when Windows lists it, or no longer does.
        static void Case(string title, Speaker who, bool here, Action act, double seconds, double mostGap, bool others = true)
        {
            double asked = Clock.Now();
            act();
            while (There(who.Id) != here && Clock.Now() < asked + 5) Thread.Sleep(2);
            double t0 = Clock.Now(), step = double.NaN, changed = 0, told = 0;
            string off = "", message = "", testing = "";
            List<string> steps = new List<string>();
            bool good = false;
            while (Clock.Now() < t0 + seconds)
            {
                double now = Clock.Now();
                bool was = good;
                good = InStep(out off);
                if (changed == 0 || good != was) { changed = now; told = 0; }
                if (told == 0 || !good && now > told + 0.5) { told = now; steps.Add("      +" + N((now - t0) * 1000) + " ms " + (good ? "in step: " : "OUT OF STEP: ") + off); }
                // A look takes in 100 ms of sound. Shorter than that nobody hears two speakers as apart: noted, but not judged.
                if (good) { if (double.IsNaN(step)) step = now; } else if (now > changed + 0.1) step = double.NaN;
                message += engine.Message; testing += engine.Testing;
                Thread.Sleep(20);
            }
            Thread.Sleep(100);
            Console.WriteLine("   -- " + title + " (Windows needed " + N((t0 - asked) * 1000) + " ms)");
            foreach (string s in steps) Console.WriteLine(s);
            lock (ears)
                foreach (Ear e in ears)
                {
                    double most;
                    if (e.Of == who) { if (here) Check(e.FirstSound(t0) < 2000, title + ": " + who.Name + " is heard again after " + N(e.FirstSound(t0)) + " ms"); continue; }
                    string gaps = e.Gaps(asked, t0 + seconds, out most);
                    Check(most <= mostGap, title + ": " + gaps + " (limit " + N(mostGap) + ")");
                }
            Check(step - t0 < 2, title + ": all in step from +" + N((step - t0) * 1000) + " ms (limit 2000) " + off);
            Check(engine.Playing && message == "" && testing == "", title + ": still on, no message, no test sound " + message + testing);
        }

        // The same card, asked by several streams at once: do they agree how long after us it plays? All of them are silent.
        static void Clocks(string when)
        {
            lock (ears)
                foreach (Ear e in ears)
                {
                    if (e.S == null) continue;
                    List<Silence> still = new List<Silence>();
                    IMMDevice d = Devices.Open(e.Of.Id);
                    for (int i = 0; i < 3; i++, Thread.Sleep(33)) still.Add(new Silence(d));
                    double[] lead = new double[3];
                    for (int n = 0; n < 60; n++, Thread.Sleep(10)) for (int i = 0; i < 3; i++) lead[i] += still[i].Lead() / 60;
                    Console.WriteLine("      clocks " + when + ", " + e.Of.Name + ": silent streams " + string.Join(" ", Array.ConvertAll(lead, N)));
                    foreach (Silence s in still) s.Dispose();
                    Wasapi.Release(d);
                }
        }

        static void Drop(string[] a, string before)
        {
            Speaker phones = Find(a[0]), tv = Find(a[1]), slow = Find(a[2]);
            if (!Inside.Attached(slow.Id)) Inside.Folder = Inside.OldFolder;         // not switched on again yet since the new name
            if (!Inside.Attached(slow.Id)) { Check(false, "our add-on is not on " + slow.Name + ": nothing was tested"); return; }
            string addOn = Inside.Folder;
            Inside.Folder = Environment.GetEnvironmentVariable(FolderName);          // our add-on is left out until 14
            Tick(a[0] + "," + a[1] + "," + a[2]);
            foreach (Speaker s in new[] { slow, tv, phones }) ears.Add(new Ear { Of = s, Next = Clock.Now() });
            Thread t = new Thread(Listen); t.IsBackground = true; t.Start();
            double began = Clock.Now();
            engine.Play();
            string off = "";
            Check(Wait(12, delegate { return slow.Direct && InStep(out off); }), "0 play: all in step after " + N((Clock.Now() - began) * 1000) + " ms, total " + N(engine.TotalMs) + " " + off);
            Thread.Sleep(3000);
            bool heard = true;
            lock (ears)
                foreach (Ear e in ears)
                {
                    double db = e.S == null ? -200 : Db(e.S.Ring, Clock.Now() - 0.6, 0.5);
                    bool right = Math.Abs(db + 110) < 5;
                    heard &= right;
                    Check(right, "0 " + e.Of.Name + " is heard at " + N(db) + " dB (should be about -110)");
                }
            if (!heard) { Console.WriteLine("STOPPED: the ears do not hear the noise as they should, so nothing after this would mean anything."); earsOff = true; engine.Stop(); return; }
            float loudness = engine.GetVolume(slow);
            Clocks("at the start");

            Case("1 a follower goes", phones, false, delegate { Show(phones.Id, 0); }, 3, 0);
            Case("2 it returns", phones, true, delegate { Show(phones.Id, 1); }, 4, 0);
            Case("3 the direct one goes", slow, false, delegate { Show(slow.Id, 0); }, 4, 1000);
            Check(tv.Direct, "3 the direct one goes: now straight into " + tv.Name + ", total " + N(engine.TotalMs));
            Case("4 it returns", slow, true, delegate { Show(slow.Id, 1); }, 5, 1000);
            Check(slow.Direct, "4 it returns: straight into it again, total " + N(engine.TotalMs));
            Clocks("after all came back");
            Case("5 the direct one is away for a moment", slow, true, delegate { Show(slow.Id, 0); Thread.Sleep(200); Show(slow.Id, 1); }, 5, 1000);
            Case("6 a follower is away for 0.2 s", tv, true, delegate { Show(tv.Id, 0); Thread.Sleep(200); Show(tv.Id, 1); }, 4, 0);
            engine.SetVolume(tv, 0.01f);
            Thread.Sleep(700);
            float level; Wasapi.Activate<IAudioEndpointVolume>(Devices.Open(tv.Id)).GetMasterVolumeLevelScalar(out level);
            Check(Math.Abs(level - 0.01f) < 0.003, "6 a follower is away for 0.2 s: its volume slider still works (" + level.ToString("0.000") + ")");

            // The other way: the slowest one needs its equalizer. An add-on is attached there, but nothing in Windows uses it.
            byte[] unused = new byte[1024];
            BitConverter.GetBytes(0x51455352).CopyTo(unused, 0); unused[4] = 1;
            string attached = (string)typeof(Inside).GetMethod("PathOf", Any).Invoke(null, new object[] { slow.Id });
            File.WriteAllBytes(attached, unused);
            engine.SetEq(slow, new float[] { 0, 0, -1, 0, 0, 0, 0, 0, 0, 0 });
            Check(Wait(12, delegate { return !slow.Direct && PlayerOf(slow) != null && PlayerOf(slow).Music && InStep(out off); }), "9 equalizer on: all in step, total " + N(engine.TotalMs) + " " + off);
            Ear late = ears.Find(delegate(Ear e) { return e.Of == slow; });
            Console.WriteLine("      heard " + N(Source.SkipMs - late.S.LagMs) + " ms before its card plays it");
            Case("10 equalizer on, a follower goes", tv, false, delegate { Show(tv.Id, 0); }, 3, 0);
            Case("11 it returns", tv, true, delegate { Show(tv.Id, 1); }, 4, 0);
            Case("12 equalizer on, the slowest goes", slow, false, delegate { Show(slow.Id, 0); }, 4, 1000);
            Case("13 it returns", slow, true, delegate { Show(slow.Id, 1); }, 5, 1000);
            Check(Math.Abs(engine.GetVolume(slow) - loudness) < 0.01f, "13 its volume in Windows is " + engine.GetVolume(slow).ToString("0.000") + ", was " + loudness.ToString("0.000"));
            Check(slow.InsideFailed, "13 the add-on Windows does not use is given up");
            engine.Stop();
            Check(Wait(3, delegate { return !slow.InsideFailed; }), "13 Stop: it may be tried again");
            File.Delete(attached);
            // The same with the add-on inside Windows: it may not cost any delay.
            Inside.Folder = addOn;
            engine.Play();
            Wait(12, delegate { return PlayerOf(slow) != null && PlayerOf(slow).Music && InStep(out off); });
            float[] less = new float[10]; for (int i = 0; i < 10; i++) less[i] = -12;       // never a boost: he may start a video
            Ear[] others = { ears.Find(delegate(Ear e) { return e.Of == tv; }), ears.Find(delegate(Ear e) { return e.Of == phones; }) };
            Func<Ear, double> lately = delegate(Ear e) { return Db(e.S.Ring, Clock.Now() - 0.6, 0.5); };
            Thread.Sleep(600);
            double raw = lately(late);
            double[] plain = Array.ConvertAll(others, delegate(Ear e) { return lately(e); });
            engine.SetEq(slow, less);
            Check(Wait(8, delegate { return slow.Direct && Inside.Working(slow.Id) && InStep(out off); }), "14 equalizer inside Windows: straight into it, total " + N(engine.TotalMs) + ", state " + Inside.State(slow.Id) + " " + off);
            Thread.Sleep(800);
            raw = lately(late) - raw;
            Check(slow.Direct && raw < -6, "14 12 dB less on " + slow.Name + " makes it " + N(-raw) + " dB softer");
            for (int i = 0; i < 2; i++) { double now = lately(others[i]) - plain[i]; Check(Math.Abs(now) < 1, "14 and " + others[i].Of.Name + " " + N(now) + " dB (limit 1)"); }
            double goes = Clock.Now();
            Case("14 with its curve, it goes", slow, false, delegate { Show(slow.Id, 0); }, 3, 1000);
            Case("14 with its curve, it returns", slow, true, delegate { Show(slow.Id, 1); }, 4, 1000);
            Check(slow.Direct && Inside.Working(slow.Id), "14 straight into it again, its curve inside Windows");
            for (int i = 0; i < 2; i++)
            {
                // Softer by the curve, or louder where it is taken out without being there. A fade is as soft for 10 ms, silence is softer.
                int run = 0, most = 0;
                lock (ears) for (int k = 0; k < others[i].At.Count; k++)
                    most = Math.Max(most, run = others[i].At[k] > goes && Math.Abs(Math.Abs(others[i].Loud[k] - plain[i]) + raw) < 4 ? run + 10 : 0);
                Check(most <= 50, "14 " + others[i].Of.Name + " had that curve, or its opposite, for " + most + " ms at a time since it went (limit 50)");
            }
            // The app's side of an add-on that stops: its file is not there any more.
            Case("15 the add-on is gone", slow, true, delegate { Inside.OffAll(); Inside.Folder = Environment.GetEnvironmentVariable(FolderName); }, 6, 1000);
            Check(!slow.Direct && PlayerOf(slow).Music, "15 the add-on is gone: the other way, total " + N(engine.TotalMs));
            engine.Stop();
            Wait(3, delegate { return LineTable().Count == 0; });
            Inside.Folder = addOn;
            engine.Play();
            Check(Wait(12, delegate { return slow.Direct && Inside.Working(slow.Id) && InStep(out off); }), "16 it is back, Stop and Play: shown to work, then straight into it again " + off);
            engine.SetEq(slow, new float[10]);
            Wait(8, delegate { return slow.Direct; });

            Show(slow.Id, 0);
            Wait(5, delegate { return tv.Direct; });
            engine.Stop();
            Wait(3, delegate { return !tv.Direct; });
            Thread.Sleep(1000);
            Console.WriteLine("      7 gone, then Stop: the Windows output is meanwhile " + NameOf(Devices.DefaultId(Native.Render, 1)));
            double back = Clock.Now();
            Show(slow.Id, 1);
            Check(Wait(5, delegate { return Defaults() == before; }), "7 it returns after Stop: the Windows output is what it was before Play, after " + N((Clock.Now() - back) * 1000) + " ms");

            // The same with a Windows output that is not one of ours, and so is there at Stop.
            string other = Devices.List(Native.Render).Find(delegate(Device d) { return d.Kind != SpeakerKind.Virtual && !engine.Speakers.Exists(delegate(Speaker s) { return s.On && s.Id == d.Id; }); }).Id;
            for (int role = 0; role < 3; role++) Devices.SetDefault(other, role);
            engine.Play();
            Wait(8, delegate { return slow.Direct; });
            Show(slow.Id, 0);
            Wait(5, delegate { return tv.Direct; });
            engine.Stop();
            Check(Wait(3, delegate { return Defaults() == other + "\n" + other + "\n" + other; }), "8 gone, then Stop, " + NameOf(other) + " was the Windows output: it is again");
            Show(slow.Id, 1);
            Thread.Sleep(1500);
            Check(Defaults() == other + "\n" + other + "\n" + other, "8 and still is when the lost one returns");
            // Source.Undo takes the add-on's curve out of what we record, which is right only where the recording has it.
            int code = 0;
            foreach (string name in new[] { a[1], a[0] }) Probe(name, 1, ref code);
            earsOff = true;
            t.Join();
            foreach (Ear e in ears) if (e.S != null) e.S.Dispose();
            Console.WriteLine("---- the three open points: 4 back in step, 14 each its own curve, 15 no long wait");
            foreach (string line in said) if (line.Substring(6).StartsWith("4 ") || line.Substring(6).StartsWith("14") || line.Substring(6).StartsWith("15")) Console.WriteLine(line);
        }

        static string NameOf(string id) { Device d = Devices.List(Native.Render).Find(delegate(Device e) { return e.Id == id; }); return d == null ? id : d.Name; }

        static partial void Sink(string[] a);          // spikes\SinkTest.cs
        static partial void Probe(string output, double seconds, ref int code);      // InsideLive.cs

        static void Crash(string[] a, string before)
        {
            string borrowed = Path.Combine(Environment.GetEnvironmentVariable(FolderName), "borrowed.txt");
            using (Process p = Process.Start(new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName, "--play \"" + a[0] + "," + a[1] + "\"") { UseShellExecute = false }))
            {
                bool changed = Wait(12, delegate { return Defaults() != before; });
                Thread.Sleep(1000);
                p.Kill();
                bool back = Wait(10, delegate { return Defaults() == before && !File.Exists(borrowed); });
                Check(changed && back, "8 killed while playing: the Windows output " + (changed ? "had changed, " : "had NOT changed, ") + (back ? "and is back" : "and is NOT back"));
            }
        }
    }
}
