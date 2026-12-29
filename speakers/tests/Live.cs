// The real engine on the real speakers, without the window. Makes sound. Run it from a normal terminal.
//   Live list
//   Live sync  <part of a name>[,<name>...]              test sounds only, no music
//   Live eq    <names>                                   Auto EQ
//   Live play  <names> <seconds> [only:<output name>]    plays what the PC plays, prints a line a second
//   Live steps <names>                                the - and + keys on the real volumes, from 10%; no sound
//   Live untick <names>                               times them, and unticks the first one while it is being tested
//   Live come <one>,<two>,<three>                       while one plays: ticks two, ticks three, switches three off in
//                                                        Windows (like pulling its plug) and on again, unticks two
//   Live apps                                            how loud every program stands; no sound
//   Live volume <part of a name> [<0 to 1>]              prints the speaker's Windows volume, or sets it; no sound
//   Live repeat <names> <times> <rounds>                 times the speakers again and again, stream reopened each round
//   Live check <names> <seconds> [sync]                  music must be playing: compares the room with what the PC played, one speaker
//                                                        at a time; with "sync" the speakers are timed first, in the same streams
// Build: csc /unsafe /platform:x64 /main:RaveSpeakers.Live /out:tests\bin\Live.exe tests\Live.cs *.cs
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;

namespace RaveSpeakers
{
    static class Live
    {
        static Engine engine;

        [STAThread]
        static int Main(string[] a)
        {
            if (a.Length == 2 && a[0] == "--guard") { QuietApps.Launch("--watch " + a[1]); return 0; }
            if (a.Length == 2 && a[0] == "--watch") { Mta(delegate { QuietApps.Watch(int.Parse(a[1])); }); return 0; }
            if (a.Length == 1 && a[0] == "--restore") { Mta(QuietApps.Restore); return 0; }
            string what = a.Length > 0 ? a[0] : "list";
            if (what == "apps") { Mta(Apps); return 0; }
            if (what == "volume")
            {
                Mta(delegate
                {
                    Volume v = new Volume(Devices.List(Native.Render).Find(delegate(Device d) { return d.Name.IndexOf(a[1], StringComparison.OrdinalIgnoreCase) >= 0; }).Id);
                    if (a.Length > 2) { v.Want(float.Parse(a[2], Settings.Plain)); v.Poll(); v.Poll(); }
                    Console.WriteLine(v.Level.ToString(Settings.Plain));
                });
                return 0;
            }
            using (engine = new Engine())
            {
                Thread.Sleep(2500);
                foreach (Speaker s in engine.Speakers)
                    Console.WriteLine("{0,-34} {1,-9} volume {2:0.00} on {3} late {4:0.0} measured {5}", s.Name, s.Kind, engine.GetVolume(s), s.On, s.LateMs, s.Measured);
                if (what == "list") { foreach (SoundSource f in engine.Sources) Console.WriteLine("source: " + f.Name); return 0; }

                string[] names = a[1].Split(',');
                foreach (Speaker s in engine.Speakers)
                    engine.SetOn(s, Array.Exists(names, delegate(string n) { return s.Name.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0; }));
                string only = a.Length > 3 && a[3].StartsWith("only:") ? a[3].Substring(5) : null;
                SoundSource from = engine.Sources.Find(delegate(SoundSource f) { return only == null ? f.Id == "" : f.Name.IndexOf("Only " + only, StringComparison.OrdinalIgnoreCase) >= 0; });
                if (from == null) { Console.WriteLine("no such source"); return 1; }
                engine.SetSource(from.Id);
                Thread.Sleep(300);
                Speaker[] on = engine.Speakers.FindAll(delegate(Speaker s) { return s.On && s.Connected; }).ToArray();
                float[] was = Array.ConvertAll(on, delegate(Speaker s) { return engine.GetVolume(s); });
                bool[] limited = Array.ConvertAll(on, delegate(Speaker s) { return s.LimiterOn; });
                Console.CancelKeyPress += delegate { for (int i = 0; i < on.Length; i++) engine.SetVolume(on[i], was[i]); Thread.Sleep(700); };
                foreach (Speaker s in on) { engine.SetLimiter(s, true); engine.SetVolume(s, Math.Min(engine.GetVolume(s), Cap)); }
                Thread.Sleep(700);
                try
                {

                if (what == "sync") { engine.Sync(); Follow(); }
                else if (what == "eq") { engine.AutoEq(null); Follow(); }
                else if (what == "steps")
                {
                    foreach (Speaker s in on) engine.SetVolume(s, 0.1f);
                    for (int i = 0; i < 14; i++)
                    {
                        Thread.Sleep(700);
                        string t = i == 0 ? "start  " : i < 7 ? "quieter" : "louder ";
                        foreach (Speaker s in on) t += "  " + s.Name + " " + engine.GetVolume(s).ToString("0.000");
                        Console.WriteLine(t);
                        Remote.Scale(engine, i >= 6);
                    }
                }
                else if (what == "untick")
                {
                    engine.Sync();
                    string wait = "Listening to ";
                    for (int i = 0; i < 300 && !engine.Testing.StartsWith(wait); i++) Thread.Sleep(50);
                    Speaker first = on[0];
                    float late = first.LateMs;
                    Thread.Sleep(700);
                    Console.WriteLine("testing: " + engine.Testing + ", unticking " + first.Name);
                    Stopwatch w = Stopwatch.StartNew();
                    engine.SetOn(first, false);
                    while (engine.Testing.Contains(first.Name) && w.ElapsedMilliseconds < 10000) Thread.Sleep(10);
                    Console.WriteLine("moved on after {0} ms, its delay {1}", w.ElapsedMilliseconds, first.LateMs == late ? "untouched" : "CHANGED");
                    Follow();
                }
                else if (what == "come")
                {
                    Speaker two = Named(names[1]), three = Named(names[2]);
                    if (three.Kind == SpeakerKind.Bluetooth) { Console.WriteLine("Not with a Bluetooth speaker: it can stay silent afterwards. DirectTest can."); return 1; }
                    engine.SetOn(two, false); engine.SetOn(three, false);
                    two.Measured = three.Measured = true;      // or the first use would start a test
                    engine.Play();
                    Watch("one alone", 8);
                    engine.SetOn(two, true); Watch("ticked " + two.Name, 8);
                    engine.SetOn(three, true); Watch("ticked " + three.Name, 8);
                    try { Mta(delegate { Show(three.Id, 0); }); Watch("unplugged " + three.Name, 8); }
                    finally { Mta(delegate { Show(three.Id, 1); }); }
                    Watch("plugged in " + three.Name, 10);
                    engine.SetOn(two, false); Watch("unticked " + two.Name, 6);
                    engine.Stop();
                }
                else if (what == "repeat")
                    for (int round = 0; round < int.Parse(a[3]); round++)
                    {
                        engine.Play();
                        Thread.Sleep(3500);
                        for (int i = 0; i < int.Parse(a[2]); i++)
                        {
                            engine.Sync(); Follow(true);
                            string t = "round " + (round + 1) + ": ";
                            foreach (Speaker s in engine.Speakers) if (s.On) t += s.Name + " " + s.LateMs.ToString("0.0") + "  ";
                            Console.WriteLine(t);
                        }
                        engine.Stop();
                        Thread.Sleep(1500);
                    }
                else if (what == "check") { engine.Play(); Thread.Sleep(5000); if (a.Length > 3) { engine.Sync(); Follow(true); Thread.Sleep(3000); } CheckEach(int.Parse(a[2])); engine.Stop(); }
                else
                {
                    engine.Play();
                    TimeSpan cpu = Process.GetCurrentProcess().TotalProcessorTime;
                    Stopwatch w = Stopwatch.StartNew();
                    int seconds = int.Parse(a[2]);
                    for (int i = 0; i < seconds && engine.Playing; i++) { Thread.Sleep(1000); Line(); }
                    Process me = Process.GetCurrentProcess();
                    Console.WriteLine("processor {0:0.00}% of one core, memory {1} MB, handles {2}",
                        (me.TotalProcessorTime - cpu).TotalSeconds / w.Elapsed.TotalSeconds * 100, me.WorkingSet64 >> 20, me.HandleCount);
                    engine.Stop();
                }
                }
                finally
                {
                    engine.Stop(); Thread.Sleep(700);
                    for (int i = 0; i < on.Length; i++) { engine.SetVolume(on[i], was[i]); engine.SetLimiter(on[i], limited[i]); }
                    Thread.Sleep(700);
                    for (int i = 0; i < on.Length; i++) Console.WriteLine("{0}: volume was {1:0.00}, is {2:0.00}", on[i].Name, was[i], engine.GetVolume(on[i]));
                }
                foreach (Speaker s in engine.Speakers) if (s.On)
                    Console.WriteLine("{0}: late {1:0.0} ms, measured {2}, eq {3}", s.Name, s.LateMs, s.Measured, string.Join(" ", Array.ConvertAll(s.Eq, delegate(float v) { return v.ToString("0.0"); })));
                Console.WriteLine("message: " + engine.Message);
            }
            Console.WriteLine("ended");
            return 0;
        }

        // The level each program stands at, on every output: 1 is normal, 0.0000123 is turned down by us.
        static void Apps()
        {
            MethodInfo manager = typeof(QuietApps).GetMethod("Manager", BindingFlags.Static | BindingFlags.NonPublic), each = typeof(QuietApps).GetMethod("Each", BindingFlags.Static | BindingFlags.NonPublic);
            foreach (Device d in Devices.List(Native.Render, true))
            {
                string name = d.Name;
                Action<IAudioSessionControl2> show = delegate(IAudioSessionControl2 s)
                {
                    uint pid; float v = -1; string who = "?";
                    s.GetProcessId(out pid);
                    try { who = Process.GetProcessById((int)pid).ProcessName; } catch (ArgumentException) { }
                    ((IChannelAudioVolume)s).GetChannelVolume(0, out v);
                    Console.WriteLine("{0,-28} {1,-24} {2}", name, who, v);
                };
                try { each.Invoke(null, new object[] { manager.Invoke(null, new object[] { d.Id }), show }); }
                catch (TargetInvocationException) { }       // an output that is not there now
            }
        }

        static object Field(object o, string name) { return o.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).GetValue(o); }

        // No test plays a speaker louder than this, whatever its own volume is; the limiter is always on. (Owner's rule.)
        const float Cap = 0.3f;

        // One speaker at a time, the others at volume 0, all in the same open streams. Each starts quiet and goes up only until
        // the microphone hears it well. Main puts the volumes back.
        static void CheckEach(int seconds)
        {
            Speaker[] on = engine.Speakers.FindAll(delegate(Speaker s) { return s.On; }).ToArray();
            for (int i = 0; i < on.Length; i++)
            {
                foreach (Speaker s in on) engine.SetVolume(s, 0);
                float volume = 0.08f;
                for (; ; volume = Math.Min(Cap, volume * 1.6f))
                {
                    engine.SetVolume(on[i], volume);
                    Thread.Sleep(900);
                    float heard = 0;
                    using (Mic mic = new Mic(Devices.Microphone()))
                    {
                        mic.Restart();
                        for (int k = 0; k < 40; k++) { Thread.Sleep(20); mic.Read(); }
                        foreach (float v in mic.Take()) heard = Math.Max(heard, Math.Abs(v));
                    }
                    if (heard > 0.25f || volume >= Cap) break;
                }
                Console.WriteLine("== only {0}, volume {1:0.00}", on[i].Name, volume);
                Check(seconds);
            }
        }

        // Every 1.5 s of music: at which moments does the captured sound turn up in the room, against the moment promised?
        static unsafe void Check(int seconds)
        {
            const int N = 1 << 17, Long = 72000, Reach = 24000;        // 1.5 s, half a second either way
            MethodInfo fft = typeof(Measure).GetMethod("Fft", BindingFlags.Static | BindingFlags.NonPublic);
            Plan plan = (Plan)Field(engine, "plan");
            using (Mic mic = new Mic(Devices.Microphone()))
                for (double end = Clock.Now() + seconds; Clock.Now() < end; )
                {
                    while (engine.Testing != "") Thread.Sleep(50);
                    mic.Restart();
                    double began = Clock.Now(), delay = plan.Delay;
                    while (Clock.Now() < began + Long / 48000.0 + 0.1) { Thread.Sleep(20); mic.Read(); }
                    float[] room = mic.Take();
                    Ring ring = ((Source)Field(engine, "source")).Ring;
                    double[] ar = new double[N], ai = new double[N], br = new double[N], bi = new double[N];
                    double at = ring.FrameAt(mic.Start - delay), peak = 0;
                    for (int i = 0; i < Long && i < room.Length; i++) { ar[i] = room[i]; peak = Math.Max(peak, Math.Abs(room[i])); }
                    for (int i = -Reach; i < Long; i++)
                    {
                        long n = (long)Math.Floor(at) + i;
                        if (n < 0 || n > ring.Written - 1 || n < ring.Written - Ring.Size) continue;
                        int k = (int)(n & Ring.Mask);
                        br[(i + N) % N] = ring.Data[2 * k] + ring.Data[2 * k + 1];
                    }
                    fft.Invoke(null, new object[] { ar, ai, false }); fft.Invoke(null, new object[] { br, bi, false });
                    for (int k = 0; k < N; k++)
                    {
                        double hz = Math.Min(k, N - k) * 48000.0 / N, r = ar[k] * br[k] + ai[k] * bi[k], m = ai[k] * br[k] - ar[k] * bi[k];
                        double w = hz < 400 || hz > 8000 ? 0 : 1 / Math.Max(1e-9, Math.Sqrt(r * r + m * m));
                        ar[k] = r * w; ai[k] = m * w;
                    }
                    fft.Invoke(null, new object[] { ar, ai, true });
                    // The clearest arrivals, at least 1 ms apart.
                    string t = string.Format("delay {0:0.0} ms, mic {1:0.00}: ", delay * 1000, peak);
                    double sum = 0, best = 0;
                    for (int i = 0; i < N; i++) sum += Math.Abs(ar[i]);
                    for (int go = 0; go < 4; go++)
                    {
                        int top = 0; double most = 0;
                        for (int i = -Reach; i < Reach; i++) { double v = Math.Abs(ar[(i + N) % N]); if (v > most) { most = v; top = i; } }
                        if (go == 0) best = most;
                        if (most < best * 0.25) break;
                        t += string.Format("{0:+0.0;-0.0} ms ({1:0}x)  ", top / 48.0, most / (sum / N));
                        for (int i = top - 48; i <= top + 48; i++) ar[(i + N) % N] = 0;
                    }
                    Console.WriteLine(t);
                    Line();
                }
        }

        static void Follow(bool quiet = false)
        {
            string last = "";
            for (int i = 0; i < 1200 && (engine.Testing != "" || i < 5); i++)
            {
                if (!quiet && engine.Testing != last) Console.WriteLine(last = engine.Testing);
                Thread.Sleep(50);
            }
        }

        static Speaker Named(string part) { return engine.Speakers.Find(delegate(Speaker s) { return s.Name.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0; }); }

        static void Watch(string what, int seconds)
        {
            Console.WriteLine("-- " + what);
            for (int i = 0; i < seconds; i++) { Thread.Sleep(1000); Line(); }
        }

        // Windows' own "disable" and "enable" of an output.
        static void Show(string id, int visible)
        {
            int hr = ((IShowEndpoint)new PolicyConfigClass()).SetEndpointVisibility(id, visible);
            Console.WriteLine("switched " + (visible == 1 ? "on" : "off") + " in Windows: 0x" + hr.ToString("X8"));
        }

        [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShowEndpoint
        {
            void U1(); void U2(); void U3(); void U4(); void U5(); void U6(); void U7(); void U8(); void U9(); void U10(); void U11();
            [PreserveSig] int SetEndpointVisibility([MarshalAs(UnmanagedType.LPWStr)] string id, int visible);
        }

        static void Line()
        {
            string s = string.Format("total {0:0.0} ms{1} ", engine.TotalMs, engine.TotalMeasured ? "" : "?");
            foreach (Speaker p in engine.Speakers) if (p.On)
            {
                s += string.Format("| {0}: level {1:0.000} hold {2:0.0} cut {3:0.0} {4}", p.Name, p.Level, p.HoldMs, p.ReductionDb, p.Problem);
                p.Level = 0;
            }
            Console.WriteLine(s + (engine.Testing != "" ? " [" + engine.Testing + "]" : "") + (engine.Message != "" ? " (" + engine.Message + ")" : ""));
        }

        static void Mta(ThreadStart job)
        {
            Thread t = new Thread(job); t.SetApartmentState(ApartmentState.MTA); t.Start(); t.Join();
        }
    }
}
