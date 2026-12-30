// Runs everything behind the window. The window calls the public members, which only note what he wants and return at once.
// One control thread does all the work with Windows, a second one runs the test sounds.
//
// Two ways to play "everything". Direct: the slowest speaker becomes the Windows output, so the programs play into it as if we
// were not there; we listen to that output and play it on the faster ones, which have the time to catch up. We add no delay
// then, and never write to that speaker. Otherwise (it needs its equalizer, another one is too slow, a test runs: see Choose)
// the programs are turned down and every speaker is played by us, a little later than the slowest.
//
// Every ticked speaker stays open all the time, also the direct one (silent), so that changing over, or going on without a
// speaker that dropped out, is only a short gap.
//
// The test by ear is for when no microphone can time a speaker: two speakers, on the same path as the music, click once a second.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

namespace RaveSpeakers
{
    sealed class Engine : IDisposable
    {
        const double Safety = 0.010;           // seconds between a frame arriving and the last moment to use it
        const double Step = 0.005, MostExtra = 0.1;     // added for a speaker that turns out to need more, and its limit
        const float LoudestTest = 0.25f;       // the test sound never goes above this: he may be wearing the earphones
        const double UsualNeed = 0.040;        // Line.Need of a speaker that was not opened yet
        const double Patience = 6;             // seconds the others wait for one that will not open, at the start
        const float UsualOverheadMs = 45;      // Windows' own buffers, for the estimate before the first Play
        const double Steady = 3;               // seconds a reason to change between the two ways must last, if no speaker came or went

        public volatile List<Speaker> Speakers = new List<Speaker>();
        public volatile List<SoundSource> Sources = new List<SoundSource>();
        public volatile string SourceId = "";
        public volatile bool Playing;
        public volatile string Testing = "";
        public volatile float TestProgress;
        public volatile float TotalMs;
        public volatile bool TotalMeasured;
        public volatile string Message = "";
        public volatile bool MessageIsProblem;
        public volatile Speaker EarTest, EarWith;     // the test by ear: this one, heard against that one. Null = off

        // One open speaker.
        sealed class Line
        {
            public Output Out;
            public double Need = double.MinValue;      // shortest delay it can work with, without its own lateness
            public double ReadyAt;                     // 0 = clock not known yet
            public bool Ready;
            public bool Reminded;                      // of its volume, now that it gets sound
            public double AskedAt;                     // since when our add-on inside Windows has been asked to work there, 0 = not yet
            public int Starved, Glitches;
            public double More, LateAt, Added;         // it came close to running dry: by how much, when seen, added so far
            public volatile bool Clicks;               // it plays the clicks of the test by ear, not the source
        }

        // A Bluetooth speaker's connection.
        sealed class Radio
        {
            public volatile string Why;                // what happened that can leave it silent, until it has a new connection
            public volatile bool Away;                 // we are making it a new one: for all else it is not there
            public volatile bool Stayed;               // the last try failed with it still there, as far as we know
            public double Last = double.MinValue;      // when it last got one
            public float Was;                          // the volume to go back to once it plays again, 0 = none
            public double Held;                        // when a new connection would last have cut something
        }

        readonly Settings settings = Settings.Load();
        readonly ConcurrentDictionary<string, Volume> volumes = new ConcurrentDictionary<string, Volume>();
        readonly ConcurrentDictionary<string, Line> lines = new ConcurrentDictionary<string, Line>();
        readonly Dictionary<string, double> retryAt = new Dictionary<string, double>();
        readonly ConcurrentDictionary<string, bool> tried = new ConcurrentDictionary<string, bool>();   // not heard; not tested again unless he asks
        readonly Dictionary<string, float> levels = new Dictionary<string, float>();                    // how loud the test sound was best heard
        readonly ConcurrentDictionary<string, Radio> radios = new ConcurrentDictionary<string, Radio>();
        readonly Func<string, string, string, bool> remake = Devices.Reconnect;
        readonly Func<bool, bool> sounding;    // looks, turning programs down or up as told: does any sound?
        readonly Func<int, List<KeyValuePair<string, uint>>> streams = QuietApps.Streams;
        readonly Func<string, string> body = Devices.Body;
        double soundAt;                        // when a program was last heard past our source
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        readonly Plan plan = new Plan();
        readonly QuietApps quiet;
        readonly Thread control;
        static readonly float[] oneClick = Measure.Click();
        Ring clicks;                           // the test by ear, fed as the source feeds its sound
        volatile Speaker earSet;               // set by ear, for the control thread to take over
        volatile Speaker earAgainst;           // the one it was set against
        int earNudge;                          // EarTest's nudge when its test began

        List<Device> outs = new List<Device>();
        Source source;
        volatile Speaker direct;               // the one the programs play straight into, or null
        readonly Dictionary<string, float> loud = new Dictionary<string, float>();                      // the volume of a speaker that dropped out
        readonly Dictionary<string, double> needs = new Dictionary<string, double>();                   // the most each speaker needed since Play
        string borrowed = "";
        readonly HashSet<string> inside = new HashSet<string>();      // outputs where our add-on in Windows works
        double insideGone;                     // since when the direct speaker's does not
        uint stray;                            // a program that plays on another output than the direct one
        int strays;                            // times in a row it was seen
        double turnAt, notDirectUntil, failedAt;
        string ticked = "";                    // which speakers were ticked and connected at the last look
        bool wasBusy, soon;                    // soon: change over without waiting
        int pauses;
        bool active, planned, rekordbox, retrying, guarding;
        double beganAt, loudAt, idleAt, beginAgainAt, listAt, volumesAt, appsAt, quietAt, saveAt;
        float overheadMs = UsualOverheadMs;
        volatile bool quit, replan, restart, dirty, newSession, cancel, curve, look = true;
        volatile Thread test;
        volatile List<Speaker> testing = new List<Speaker>();

        public Engine()
        {
            SourceId = settings.SourceId;
            quiet = new QuietApps(delegate { newSession = true; wake.Set(); });
            sounding = delegate(bool down) { quiet.Poll(down); return quiet.Sounding.Count > 0; };
            control = new Thread(Control); control.IsBackground = true; control.Name = "control";
            control.Start();
        }

        // ---- what the window calls ----

        public void Play()
        {
            if (!Speakers.Exists(delegate(Speaker s) { return s.On && s.Id != SourceId; })) { Say("Add a speaker first, then press Speakers.", true); return; }
            Say("", false);
            EarOff();
            retrying = false;
            Playing = true;
            wake.Set();
        }

        public void Stop() { Playing = false; cancel = true; EarOff(); Say("", false); wake.Set(); }

        public void SetSource(string id)
        {
            if (id == SourceId) return;
            SourceId = settings.SourceId = id;
            restart = dirty = true;
            wake.Set();
        }

        public void SetOn(Speaker s, bool on)
        {
            s.On = on;
            if (!on) { s.Problem = ""; testing = testing.FindAll(delegate(Speaker t) { return t != s; }); }    // out of a running test too
            Forget(s); Changed();
        }
        void Forget(Speaker s) { bool b; tried.TryRemove(s.Id, out b); }
        public void SetEq(Speaker s, float[] db)
        {
            s.Eq = (float[])db.Clone();
            Player p = PlayerOf(s);
            if (p != null) p.Eq.SetGains(s.Eq);
            curve = true; Changed();
        }
        public void SetLimiter(Speaker s, bool on) { s.LimiterOn = on; Player p = PlayerOf(s); if (p != null) p.Limit.On = on; curve = true; Changed(); }
        public void SetNudge(Speaker s, int ms) { s.NudgeMs = Math.Max(-200, Math.Min(200, ms)); replan = true; Changed(); }

        public float GetVolume(Speaker s) { Volume v; return volumes.TryGetValue(s.Id, out v) ? v.Level : 0; }
        public void SetVolume(Speaker s, float level) { Volume v; if (volumes.TryGetValue(s.Id, out v)) { RadioOf(s).Was = 0; v.Want(level); wake.Set(); } }

        // For a Bluetooth speaker he does not hear although all looks well. Takes about 8 s, also with rekordbox open: he asked for it.
        public void Again(Speaker s)
        {
            if (test == null && !Reconnecting(s)) Apart(delegate { if (Renew(s, "he asked for it") == true) Say(s.Name + " has a new connection.", false); });
        }
        public bool Reconnecting(Speaker s) { return RadioOf(s).Away; }

        // For DJ start, which waits for it: every set begins on new connections. What it says is for the screen.
        public List<string> Fresh(bool rekordboxOpen)
        {
            List<string> said = new List<string>();
            if (test != null || EarTest != null) { said.Add("A speaker test is running, so the Bluetooth speakers kept their connections."); return said; }
            string main = Devices.DefaultId(Native.Render, 0);
            foreach (Speaker s in Speakers)
                if (s.Kind == SpeakerKind.Bluetooth && s.Connected && (s.On || s.Id == main))
                {
                    if (rekordboxOpen) { said.Add("If you do not hear " + s.Name + ", close rekordbox and turn DJ start off and on again."); continue; }
                    bool? done = Renew(s, "DJ start");
                    if (done != null) said.Add(done == true ? s.Name + " has a new connection." : NotBack(s));
                }
            return said;
        }

        public void Sync() { Test(Ticked(), true, false); }
        public void AutoEq(Speaker s) { Test(s == null ? Ticked() : new List<Speaker> { s }, false, true); }
        public void CancelTest() { cancel = true; }

        // Clicks from s and from one it is compared with, until s is moved into step. The same s again, or null, ends it.
        public void ByEar(Speaker s)
        {
            if (s == null || s == EarTest) { EarOff(); return; }
            if (test != null || earSet != null) return;
            EarOff();                                     // one that was being tested gets its nudge back
            Speaker with = Against(Ticked(), s);
            if (with == null) { Say("Tick a second speaker first.", true); return; }
            Say("", false);
            earNudge = s.NudgeMs; EarWith = with; EarTest = s;
            wake.Set();
        }

        // Set by ear: its time now counts as known, the nudge being part of it. See Ear.
        public void EarDone()
        {
            Speaker s = EarTest, with = EarWith;
            if (s == null || with == null) return;
            earAgainst = with; earSet = s;
            EarOff();
        }

        // Every end but Done puts the nudge back to what it was.
        void EarOff()
        {
            Speaker s = EarTest;
            if (s != null && s != earSet && s.NudgeMs != earNudge) SetNudge(s, earNudge);      // before EarTest goes: see Ear
            EarTest = null; EarWith = null; wake.Set();
        }

        // A timed one if there is any, a screen before wired before Bluetooth, else the first other one; one with a problem last. Null: s and one more are not there.
        internal static Speaker Against(List<Speaker> on, Speaker s)
        {
            if (!on.Contains(s)) return null;
            Speaker best = null;
            foreach (Speaker o in on) if (o != s && (best == null || Rank(o) < Rank(best))) best = o;
            return best;
        }

        static readonly SpeakerKind[] surest = { SpeakerKind.Screen, SpeakerKind.Wired, SpeakerKind.Bluetooth, SpeakerKind.Virtual };
        static int Rank(Speaker s) { return s.Problem != "" ? 16 : !s.Measured ? 8 : (s.NotSure || s.ByEar ? 4 : 0) + Array.IndexOf(surest, s.Kind); }

        void Changed() { dirty = true; wake.Set(); }
        void Say(string text, bool problem) { MessageIsProblem = problem; Message = text; if (text != "") Log.Write(text); }
        static double Late(Speaker s) { return (s.LateMs - s.NudgeMs) / 1000.0; }
        Player PlayerOf(Speaker s) { Line l; return lines.TryGetValue(s.Id, out l) ? l.Out.Player : null; }

        List<Speaker> Ticked()
        {
            List<Speaker> l = new List<Speaker>();
            foreach (Speaker s in Speakers) if (s.On && s.Connected && s.Id != SourceId) l.Add(s);
            return l;
        }

        // ---- new Bluetooth connections ----

        // His Bluetooth headset went silent twice (29 Dec 2026) while Windows and we saw it play. A new connection cured it both times; what
        // sets it off is not proven. So it gets one when he asks, when the microphone does not hear it, before a DJ set, and in the
        // next pause after something that can have done it.

        static void Apart(ThreadStart job) { Thread t = new Thread(job); t.IsBackground = true; t.Name = "reconnect"; t.Start(); }      // Dispose waits for it
        string NotBack(Speaker s) { return s.Name + (RadioOf(s).Stayed ? " could not be reconnected. If you do not hear it, switch it off and on." : " did not come back. Switch it off and on."); }
        Radio RadioOf(Speaker s) { return radios.GetOrAdd(s.Id, delegate { return new Radio(); }); }

        // Waits until it is done. For the control thread the speaker is gone meanwhile, so the others go on as when one drops out.
        // Null: it did not try (one is under way, we are closing, or Windows offers none for it), so nothing is said of it.
        bool? Renew(Speaker s, string why)
        {
            Radio r = RadioOf(s);
            lock (r) { if (r.Away || quit) return null; r.Away = true; r.Stayed = false; }
            bool? done = false;
            try
            {
                r.Was = GetVolume(s);                     // exactly as before: we took it away
                look = true; wake.Set();
                for (int i = 0; i < 100 && (s.Connected || direct == s || lines.ContainsKey(s.Id)); i++) Thread.Sleep(30);
                lock (radios) done = quit ? (bool?)null : remake(s.Id, s.Name, why);      // one at a time
            }
            catch (NotSupportedException e) { done = null; Log.Write(s.Name + ": " + e.Message); }
            catch (Exception e) { r.Stayed = true; Log.Write(s.Name + ": no new connection: " + e.Message); }
            r.Why = null; r.Last = Clock.Now();
            r.Away = false;
            look = true; wake.Set();
            if (done == false) Say(NotBack(s), true);
            return done;
        }

        void Doubt(Speaker s, string why)
        {
            if (s.Kind != SpeakerKind.Bluetooth) return;
            Radio r = RadioOf(s);
            if (r.Why == null) Log.Write(s.Name + ": " + why + ", so it gets a new connection in the next pause");
            r.Why = r.Why ?? why;
        }

        // why: what happened since its last connection, or null. silent, since: seconds without any sound, and since that connection.
        internal static bool Due(string why, double silent, double since, bool rekordbox, bool testing)
        {
            return why != null && silent >= 20 && since >= 600 && !rekordbox && !testing;
        }

        // Would a new connection of this output cut off a recording: from its own microphone, or a call that is also played on it? One
        // that only records elsewhere (dictation, an assistant) loses nothing. Throws when it cannot tell.
        bool InUse(string id)
        {
            List<KeyValuePair<string, uint>> records = streams(Native.Capture);
            if (records.Count == 0) return false;
            string own = body(id);                      // a headset's call side is another output of the same device
            if (records.Exists(delegate(KeyValuePair<string, uint> r) { return body(r.Key) == own; })) return true;
            List<KeyValuePair<string, uint>> plays = streams(Native.Render);
            return records.Exists(delegate(KeyValuePair<string, uint> r)
            {
                // A stream on every output, of two or more, is listening to the PC, as a voice assistant does: no call does that.
                if (outs.Count > 1 && outs.TrueForAll(delegate(Device d) { return plays.Contains(new KeyValuePair<string, uint>(d.Id, r.Value)); })) return false;
                return plays.Exists(delegate(KeyValuePair<string, uint> p) { return p.Value == r.Value && body(p.Key) == own; });
            });
        }

        void Mend(double now)
        {
            foreach (Speaker s in Ticked())
            {
                Radio r = RadioOf(s);
                string why = r.Why;
                if (!Due(why, now - Math.Max(Math.Max(source.HeardAt, soundAt), r.Held), now - r.Last, rekordbox, test != null || EarTest != null)) continue;
                // The source does not hear every output, and these looks can be some seconds old.
                bool held = true;
                try
                {
                    if (sounding(direct == null && SourceId == "")) { soundAt = now; return; }
                    held = InUse(s.Id);
                }
                catch (Exception e) { Log.Write(s.Name + ": could not look who uses the sound, so no new connection yet: " + e.Message); }
                if (held) { r.Held = now; continue; }      // another speaker may still get its own
                if (rekordbox = RekordboxOpen()) return;
                r.Why = null;
                Apart(delegate { Renew(s, why); });
                return;
            }
        }

        static bool RekordboxOpen()
        {
            Process[] p = Process.GetProcessesByName("rekordbox");
            foreach (Process q in p) q.Dispose();
            return p.Length > 0;
        }

        // While we play, a busy PC must not hold up the control thread (the one that calls this; the sound threads are "Pro Audio"), and
        // Windows must not slow us down for having no window in sight. Not the whole process: our other work must not outrank rekordbox.
        internal static void Hurry(bool on)
        {
            Thread.CurrentThread.Priority = on ? ThreadPriority.AboveNormal : ThreadPriority.Normal;
            using (Process me = Process.GetCurrentProcess())
            {
                // ProcessPowerThrottling, version 1, EXECUTION_SPEED: ours to say, and never. Or Windows' own choice again.
                if (!Native.SetProcessInformation(me.Handle, 4, new uint[] { 1, on ? 1u : 0, 0 }, 12)) Log.Write("Windows kept its power throttling");
            }
        }

        // ---- control thread ----

        void Control()
        {
            // An earlier run may have ended without putting things back.
            Try(QuietApps.Restore);
            Try(delegate { Devices.Tell(delegate { look = true; wake.Set(); }); });
            bool hurry = false;
            while (!quit)
            {
                Try(Tick);
                if (hurry != active) { hurry = active; Try(delegate { Hurry(hurry); }); }
                double asleep = Clock.Now();
                wake.WaitOne(EarTest != null ? 20 : Playing ? 100 : 500);
                if (Clock.Now() > asleep + 5) foreach (Speaker s in Ticked()) Doubt(s, "the PC slept");
            }
            Try(delegate { End(false); });
            Try(Ear);                                     // set by ear just before closing
            Try(delegate { settings.Save(); });
        }

        internal static void Try(Action a)
        {
            try { a(); }
            catch (Exception e) { Log.Write("control: " + e); }
        }

        void Tick()
        {
            double now = Clock.Now();
            bool poll = now >= volumesAt;
            int had = volumes.Count;
            foreach (KeyValuePair<string, Volume> v in volumes) if ((poll || v.Value.Waiting) && !v.Value.Poll(lines.ContainsKey(v.Key))) { Forget(v.Key); look = true; }
            if (had > 1 && volumes.Count == 0) foreach (Speaker s in Ticked()) Doubt(s, "Windows' sound service restarted");
            if (look || now >= listAt) { look = false; ListDevices(); listAt = now + 10; }      // Windows tells; the 10 s are only to be sure
            if (poll) volumesAt = now + 0.5;
            foreach (KeyValuePair<string, Line> l in lines) if (l.Value.Out.Running && !l.Value.Reminded) Remind(l.Key, l.Value);
            if (Playing && now >= appsAt)
            {
                rekordbox = RekordboxOpen();
                appsAt = now + 5;
            }

            if (curve) { curve = false; if (direct != null) Curve(direct); }
            if (restart) { restart = false; End(false); beginAgainAt = 0; }
            Ear();
            if (test == null && EarTest == null) Unmoor();
            // With no speaker left to play on, the programs go back to normal, or the PC would be silent.
            bool want = Playing && Ticked().Count > 0 || test != null || EarTest != null, busy = test != null || EarTest != null || Untimed().Count > 0;
            string set = string.Join(" ", Ticked().ConvertAll(delegate(Speaker s) { return s.Id; }));
            soon |= set != ticked || busy != wasBusy;
            ticked = set; wasBusy = busy;
            Speaker to = Pick(busy, now);
            if (!want) { End(false); if (!Playing) { needs.Clear(); loud.Clear(); foreach (Radio r in radios.Values) if (!r.Away) r.Was = 0; foreach (Speaker s in settings.Speakers.Values) s.InsideFailed = false; notDirectUntil = 0; } }
            else
            {
                if (to == direct) { turnAt = 0; soon = false; } else if (turnAt == 0) turnAt = now;
                // Changing over is a short gap in the music, so only for a test, when a speaker came or went, or when the reason
                // lasts. And not before the new one is open, and as loud as it was: it may have just come back.
                Line l;
                if (active && to != direct && (soon || now > turnAt + Steady) && (to == null || lines.TryGetValue(to.Id, out l) && l.Reminded)) End(true, to);
                if (!active && now >= beginAgainAt) Begin(now, to);
            }
            if (active) Run(now);
            else Estimate();

            if (dirty && saveAt == 0) saveAt = now + 1;
            if (saveAt != 0 && now >= saveAt && EarTest == null)      // a test's nudge is not his until Done
            {
                dirty = false; saveAt = 0;
                foreach (Speaker s in Speakers) settings.Speakers[s.Id] = s;
                if (!settings.Save()) saveAt = now + 5;
            }
        }

        // The first time a speaker is used, find out how late it is. Those timed by ear are then timed with it.
        List<Speaker> Untimed()
        {
            List<Speaker> l = Ticked().FindAll(delegate(Speaker s) { return !s.Measured && s.Problem == "" && !tried.ContainsKey(s.Id); });
            if (l.Count > 0) l.AddRange(Ticked().FindAll(delegate(Speaker s) { return s.ByEar && s.Problem == ""; }));
            return l;
        }

        // The speaker the programs can play straight into: the slowest, if all others can still be in time with it. A nudge that
        // moves the slowest later moves the others earlier instead, as long as they can. Its equalizer then has to run inside Windows.
        internal static Speaker Choose(string sourceId, bool testing, List<Speaker> on, Func<Speaker, double> need, Predicate<Speaker> inside)
        {
            if (sourceId != "" || testing) return null;
            Speaker last = null;
            foreach (Speaker s in on) if (last == null || Late(s) > Late(last)) last = s;
            if (last == null || last.Kind == SpeakerKind.Virtual || Array.Exists(last.Eq, delegate(float db) { return db != 0; }) && !inside(last)) return null;
            foreach (Speaker s in on) if (s != last && need(s) + Late(s) + Safety > Late(last) - Source.DirectLagMs / 1000) return null;
            return last;
        }

        Speaker Pick(bool testing, double now)
        {
            Speaker s = now < notDirectUntil ? null : Choose(SourceId, testing, Ticked(), delegate(Speaker t) { double n; return needs.TryGetValue(t.Id, out n) ? n : UsualNeed; }, delegate(Speaker t) { return Within(t, now); });
            Volume v;
            return s == null || volumes.TryGetValue(s.Id, out v) && v.Lift() > Source.MostLift ? null : s;
        }

        // Does our add-on inside Windows do this speaker's equalizer? It may be there and never be used, so it first has to show that it
        // works, passing everything through unchanged while we still play there ourselves.
        bool Within(Speaker s, double now)
        {
            // Where it did the direct speaker's curve and is gone now, he hears the curve missing: over to the other way at once, below.
            if (s.InsideFailed || !Inside.Attached(s.Id) && (s != direct || !inside.Contains(s.Id))) return false;
            if (s != direct)
            {
                Line l;
                if (inside.Contains(s.Id) || !lines.TryGetValue(s.Id, out l) || !l.Out.Running) return inside.Contains(s.Id);
                if (Inside.Working(s.Id)) return inside.Add(s.Id);
                if (l.AskedAt == 0) l.AskedAt = now;
                if (now < l.AskedAt + 5) { Inside.Set(s.Id, new float[Equalizer.Bands], false, l.Out.Rate); return false; }
                Inside.Off(s.Id);
            }
            else
            {
                if (Inside.Working(s.Id)) { insideGone = 0; inside.Add(s.Id); return true; }
                if (insideGone == 0) insideGone = now;
                if (now < insideGone + 1 && Inside.Attached(s.Id)) return true;
                soon = true;
            }
            Log.Write(s.Name + ": Windows does not use the equalizer inside it, state " + Inside.State(s.Id));
            inside.Remove(s.Id);
            s.InsideFailed = Inside.Attached(s.Id);       // taken out is not failed: put back, it may show again that it works
            return false;
        }

        // A boost is not cut, as in our own way: the limiter catches what is too much.
        void Curve(Speaker s)
        {
            Line l;
            Inside.Set(s.Id, s.Eq, s.LimiterOn, lines.TryGetValue(s.Id, out l) && l.Out.Rate > 0 ? l.Out.Rate : 48000);
        }

        // Our own stream does the equalizer there again, or nobody plays there.
        void Loose()
        {
            direct.Direct = false; direct.Level = direct.ReductionDb = 0;
            Inside.Off(direct.Id);
        }

        void Forget(string id)
        {
            Volume v; float was; Radio r;
            if (!volumes.TryRemove(id, out v)) return;
            // Gone again before its stream ran: what it says of itself does not count yet.
            // Taken away by us while muted: nothing to hold it to, or it would come back at 0.
            if (Playing && !(v.Level == 0 && radios.TryGetValue(id, out r) && r.Away)) loud[id] = loud.TryGetValue(id, out was) ? Math.Min(was, v.Level) : v.Level;
            v.Close();
        }

        void Found(string id, Volume v)
        {
            float was;
            volumes[id] = v;
            if (loud.TryGetValue(id, out was)) v.Remind(was);
        }

        // Many Bluetooth speakers keep a volume of their own, which can be another one than Windows shows once they come back.
        void Remind(string id, Line l)
        {
            Volume v; float was;
            if (!volumes.TryGetValue(id, out v)) return;
            bool back = loud.TryGetValue(id, out was);
            if (back) Log.Write(string.Format("{0} is back at volume {1:0.00}, was {2:0.00}", l.Out.Speaker.Name, v.Level, was));
            Radio r = RadioOf(l.Out.Speaker);
            if (r.Was > 0 && Clock.Now() < r.Last + 30) v.Want(r.Was);      // later he may have turned it down elsewhere
            else v.Remind(back ? was : 1);
            r.Was = 0;
            loud.Remove(id);
            l.Reminded = true;
        }

        void ListDevices()
        {
            outs = Devices.List(Native.Render).FindAll(delegate(Device d) { Radio r; return !radios.TryGetValue(d.Id, out r) || !r.Away; });
            List<Speaker> now = new List<Speaker>();
            HashSet<string> names = new HashSet<string>();
            foreach (Device d in outs)
            {
                Speaker s;
                if (!settings.Speakers.TryGetValue(d.Id, out s))
                {
                    s = new Speaker();
                    s.Id = d.Id;
                    s.LateMs = d.Kind == SpeakerKind.Bluetooth ? 250 : d.Kind == SpeakerKind.Screen ? 60 : 5;
                    settings.Speakers[d.Id] = s;
                }
                s.Kind = d.Kind;
                if (s.Key == null) s.Key = SpeakerKey.Of(d.Id);      // null: that failed, so again next time
                string name = d.Name;                       // two of the same speaker: "Flip 6", "Flip 6 (2)"
                for (int i = 2; !names.Add(name); i++) name = d.Name + " (" + i + ")";
                s.Name = name;
                now.Add(s);
                if (!volumes.ContainsKey(d.Id)) try { Found(d.Id, new Volume(d.Id)); } catch (AudioException) { }
            }
            foreach (Speaker s in settings.Speakers.Values)
            {
                bool here = now.Contains(s);
                s.Connected = here;
                if (!here) { Forget(s.Id); s.Problem = ""; RadioOf(s).Why = null; }      // back by itself, its connection is new anyway
                if (!here && s.On) now.Add(s);
            }
            if (!Same(now, Speakers)) Speakers = now;

            List<SoundSource> from = new List<SoundSource>();
            from.Add(new SoundSource { Id = "", Name = "Everything this PC plays" });
            foreach (Device d in outs) from.Add(new SoundSource { Id = d.Id, Name = "Only " + settings.Speakers[d.Id].Name });
            foreach (Device d in Devices.List(Native.Capture)) from.Add(new SoundSource { Id = d.Id, Name = d.Name + " (input)", IsInput = true });
            bool same = from.Count == Sources.Count;
            for (int i = 0; same && i < from.Count; i++) same = from[i].Id == Sources[i].Id && from[i].Name == Sources[i].Name;
            if (!same) Sources = from;
            if (source != null) return;
            // An output that was gone when we stopped may have come back with its programs still turned down.
            if (!same) { quiet.End(); beginAgainAt = 0; }
            QuietApps.GiveBack();
        }

        static bool Same(List<Speaker> a, List<Speaker> b)
        {
            if (a.Count != b.Count) return false;
            foreach (Speaker s in a) if (!b.Contains(s)) return false;
            return true;
        }

        void Begin(double now, Speaker to)
        {
            SoundSource from = Sources.Find(delegate(SoundSource s) { return s.Id == SourceId; });
            if (from == null) { Failed("The chosen sound source is not connected. Pick another one."); return; }
            try
            {
                QuietApps.Guard(guarding = true);
                Volume own;
                if (to != null)
                {
                    // It has just come back and has no stream yet that could tell it its volume.
                    if (loud.ContainsKey(to.Id) && volumes.TryGetValue(to.Id, out own)) { own.Want(own.Level); own.Poll(false); }
                    Curve(to); insideGone = 0;
                    QuietApps.Borrow(to.Id, false);
                    if (source != null && direct == null) Release(to.Id);
                }
                else if (from.Id == "") { quiet.Poll(true); QuietApps.GiveBack(); quiet.Poll(true); }
                else if (!from.IsInput) { QuietApps.Borrow(from.Id, true); borrowed = from.Id; }
                double late = 0;
                foreach (Speaker s in Ticked()) late = Math.Max(late, Late(s));
                plan.Delay = late + 0.060;                  // until the speakers have said what they need
                Source old = source;
                source = new Source(to != null ? to.Id : from.Id, from.IsInput, to, plan, delegate { wake.Set(); });
                foreach (Line l in lines.Values) Hears(l, source.Ring);
                if (old != null) old.Dispose();
                active = replan = true; planned = soon = false; pauses = strays = 0; idleAt = now; quietAt = now + 1; turnAt = failedAt = 0;
                beganAt = old == null ? now : now - Patience;
                if (direct != null && direct != to) Loose();
                direct = to;                                // last: a test waits for this
                Log.Write(to != null ? "the PC plays straight into " + to.Name : "we play every speaker");
                if (to != null) { to.Direct = true; to.Problem = ""; stray = 0; }
                if (retrying) { retrying = false; Say("", false); }        // it said "trying again"
            }
            catch (Exception e)
            {
                if (!(e is AudioException)) Log.Write("start: " + e);
                if (to != null)
                {
                    Inside.Off(to.Id);
                    // Most likely it is just going, and Windows has not said so yet.
                    if (failedAt == 0) failedAt = now;
                    if (now < failedAt + 1) { beginAgainAt = now + 0.1; look = true; return; }
                    failedAt = 0; notDirectUntil = now + 60;
                    Log.Write("not straight into " + to.Name + ": " + e.Message);
                    return;
                }
                End(false);
                Failed("Could not listen to " + from.Name + ": " + e.Message + ".");
            }
        }

        // The programs come back up only once they have moved to the new output, or the old one would play them for a moment.
        void Release(string to)
        {
            for (int i = 0; i < 15; i++, Thread.Sleep(20))
            {
                quiet.Poll(true);
                if (!quiet.Sounding.Exists(delegate(KeyValuePair<string, uint> p) { return p.Key != to; })) break;
            }
            quiet.End();
        }

        // Once music has played, keep trying until he stops it: Windows restarts its audio now and then, and a cable can come out.
        void Failed(string why)
        {
            if (Playing && retrying) { beginAgainAt = Clock.Now() + 2; return; }
            Say(why, true);
            Playing = false; cancel = true; EarOff();
        }

        void PutBack()
        {
            borrowed = ""; guarding = false;
            Try(quiet.End);
            Try(QuietApps.GiveBack);
            Try(delegate { QuietApps.Guard(false); });
        }

        // To change over, the speakers stay open and wait for the next Begin, which also sees to the Windows output.
        void End(bool over, Speaker to = null)
        {
            if (active)
            {
                foreach (Line l in lines.Values) if (l.Out.Player != null) l.Out.Player.Music = false;
                Thread.Sleep(60);                           // fades out in 30 ms, and two blocks are on their way
                // The capture has to end before the programs come back up, and they come first: closing a speaker may hang.
                Try(source.Halt);
                active = false;
                if (to != null) Curve(to);                  // before the programs are heard there
            }
            if (over) return;
            if (guarding) PutBack();
            foreach (string id in new List<string>(lines.Keys)) Close(id);
            if (source != null) { source.Dispose(); source = null; }
            if (direct != null) { Loose(); direct = null; }     // last: a test waits for this
            Inside.OffAll();
        }

        void Close(string id)
        {
            Line l;
            if (lines.TryRemove(id, out l)) l.Out.Close();
            replan = true;
        }

        void Run(double now)
        {
            if (source.Error != null)
            {
                retrying = look = true;                     // with a fresh look at what is still connected
                // The window itself says it when a speaker is gone, and the others go on at once.
                if (direct == null) { Say("The sound source stopped: " + source.Error + ". Trying again.", true); beginAgainAt = now + 1; }
                End(direct != null);
                wake.Set();
                return;
            }
            if (borrowed == "" && SourceId == "" && (direct == null && (newSession || source.TooLoud) || now >= quietAt))
            {
                newSession = false;
                quiet.Poll(direct == null);
                Strays(now);
                if (!source.TooLoud) loudAt = 0;
                else if (loudAt == 0) loudAt = now;
                else if (now > loudAt + 2) { loudAt = now; Say("One program could not be turned down, so the rest is silent. Close it, or press Change at the bottom left and choose \"Only\" one output.", true); }
                source.TooLoud = false;
                quietAt = now + 1;
            }
            Volume own;
            if (borrowed != "" && volumes.TryGetValue(borrowed, out own)) own.Hush();
            if (!Playing || (direct == null ? !source.Ring.Idle : quiet.AnyOpen)) idleAt = now;
            else if (rekordbox && now > idleAt + 6 && Message == "")
                Say("rekordbox plays only on the controller. In rekordbox open Preferences, Audio and switch PC MASTER OUT on.", true);

            foreach (Speaker s in Speakers)
            {
                bool want = s.Connected && s.Id != SourceId && (s.On && Playing || s == EarTest || s == EarWith || test != null && testing.Contains(s));
                Line l;
                bool have = lines.TryGetValue(s.Id, out l);
                double again;
                if (have && l.Out.Ended)
                {
                    // One that played has most likely gone, or come back already; only one that does not get that far has a problem.
                    string why = Sentence(l.Out.Error);
                    if (want && (l.Ready || s.Problem != why)) Log.Write(s.Name + ": " + why);
                    if (want && !l.Ready) s.Problem = why;
                    retryAt[s.Id] = l.Ready ? 0 : now + 0.5;
                    look = true;
                    Close(s.Id);
                    wake.Set();
                }
                else if (have && !want)
                {
                    if (l.Out.Player != null) l.Out.Player.Music = false;
                    Thread.Sleep(60);
                    Close(s.Id);
                }
                else if (!have && want && !(retryAt.TryGetValue(s.Id, out again) && now < again))
                {
                    l = new Line();
                    double known;
                    if (needs.TryGetValue(s.Id, out known)) l.Need = known;
                    l.Out = new Output(s, source.Ring, plan, delegate { wake.Set(); });
                    lines[s.Id] = l;
                }
            }

            if (EarTest != null && direct == null) Clicks(now);
            Schedule(now);
            Mend(now);
            if (direct != null && Inside.Working(direct.Id)) direct.ReductionDb = Math.Max(direct.ReductionDb, Inside.ReductionDb(direct.Id));

            if (Playing && planned && test == null && EarTest == null && direct == null)
            {
                List<Speaker> unknown = Untimed().FindAll(delegate(Speaker s) { return lines.ContainsKey(s.Id); });
                if (unknown.Exists(delegate(Speaker s) { return !s.Measured; })) { Test(unknown, true, false); if (!Playing) cancel = true; }
            }

            bool music = Playing && test == null && EarTest == null && planned;
            foreach (Line l in lines.Values) if (l.Out.Player != null) l.Out.Player.Music = Sounds(l, music);
            source.ToRaveScreen = music;
        }

        // In the test by ear only its two are heard, each once its card's clock is known.
        bool Sounds(Line l, bool music)
        {
            Speaker s = l.Out.Speaker;
            if (EarTest != null) return l.Clicks && l.Out.Settled && (s == EarTest || s == EarWith);
            return !l.Clicks && music && l.Ready && s != direct && (direct == null || l.Need + Late(s) <= plan.Delay);
        }

        void Hears(Line l, Ring ring) { l.Out.Listen(ring); l.Clicks = ring == clicks; l.Starved = 0; l.LateAt = l.More = 0; }

        // Feeds the clicks up to now and puts every open speaker on them.
        unsafe void Clicks(double now)
        {
            Speaker a = EarTest, b = EarWith;
            if (a == null || b == null) return;
            if (clicks == null) clicks = new Ring(Measure.Rate);
            if (clicks.FrameAt(now) - clicks.Written > 2 * Measure.Rate) clicks.StartAt(now - 1);      // new, or the PC slept
            // The click goes through his equalizer: quieter by the most it boosts, so it is never louder than a test sound.
            float boost = 0;
            foreach (float db in a.Eq) boost = Math.Max(boost, db);
            foreach (float db in b.Eq) boost = Math.Max(boost, db);
            float level = LoudestTest / (float)Math.Pow(10, boost / 20);
            float* two = stackalloc float[2];
            for (long n = clicks.Written; n < clicks.FrameAt(now); n++) { two[0] = two[1] = oneClick[n % oneClick.Length] * level; clicks.Write(two, 1); }
            // Loud music is faded out first, as in End: cut off it pops.
            bool fade = false;
            foreach (Line l in lines.Values) if (!l.Clicks && l.Out.Player != null && l.Out.Player.Music) { l.Out.Player.Music = false; fade = true; }
            if (fade) Thread.Sleep(60);
            // How late the clicks come does not matter, only that both have the same moment: one delay that any nudge (0.2 s) fits under.
            plan.Delay = Math.Max(a.LateMs, b.LateMs) / 1000.0 + 0.4;
            foreach (Line l in lines.Values) if (!l.Clicks) Hears(l, clicks);
        }

        // Ends the test by ear when one of the two is gone, and once it is over puts the speakers back on the source. A speaker set by
        // ear gets its nudge folded into its time only then: the players are new and silent, so none can sound from half of the change.
        void Ear()
        {
            Speaker a = EarTest, b = EarWith;
            if (a != null) { List<Speaker> on = Ticked(); if (test != null || !on.Contains(a) || !on.Contains(b)) EarOff(); }
            if (EarTest != null) return;
            if (clicks != null)
            {
                foreach (Line l in lines.Values) if (l.Clicks) Hears(l, source.Ring);
                clicks.Dispose(); clicks = null;
                replan = true;                            // the delay was the test's own
            }
            Speaker s = earSet;
            if (s == null) return;
            Speaker o = earAgainst;
            s.LateMs -= s.NudgeMs; s.NudgeMs = 0;         // may go below 0: every reader goes by the difference, or does not mind
            s.NotSure = false; s.Measured = true;
            // Against one with no time of its own, only the two agree: both count as timed, by ear.
            s.ByEar = !o.Measured || o.ByEar || o.NotSure;
            if (s.ByEar) { o.Measured = o.ByEar = true; o.NotSure = false; }
            earSet = null;                                // last: ByEar waits for it
            Changed();
        }

        // Direct: a program that goes on playing on another output is not in what we hear, so then the other way it is, until that
        // program has been silent for a minute. Not while a change is due anyway: a speaker that comes back takes the programs along.
        void Strays(double now)
        {
            if (direct == null)
            {
                if (stray != 0 && quiet.Sounding.Exists(delegate(KeyValuePair<string, uint> p) { return p.Value == stray; })) notDirectUntil = now + 60;
                return;
            }
            List<uint> pids = Elsewhere(quiet.Sounding, direct.Id);
            strays = pids.Count == 0 || turnAt != 0 ? 0 : strays + 1;
            if (strays < 3) return;
            strays = 0;
            uint pid = pids.Find(QuietApps.Plays);
            if (pid == 0) return;
            stray = pid; notDirectUntil = now + 60;
            Log.Write("program " + stray + " plays on another output");
        }

        // The programs that seem to sound on another output only, without 0 (Windows' own dings).
        internal static List<uint> Elsewhere(List<KeyValuePair<string, uint>> sounding, string here)
        {
            return sounding.FindAll(delegate(KeyValuePair<string, uint> p)
            {
                return p.Value != 0 && p.Key != here && !sounding.Exists(delegate(KeyValuePair<string, uint> q) { return q.Key == here && q.Value == p.Value; });
            }).ConvertAll(delegate(KeyValuePair<string, uint> p) { return p.Value; });
        }

        // Finds the shortest delay that every speaker can keep, and holds the faster ones back to it.
        void Schedule(double now)
        {
            if (clicks != null) return;                    // the test by ear has its own delay, and teaches nothing about need
            // When the PC goes silent the sound seems to come late for a moment, until the source has noticed. That is no reason
            // for more delay, so a speaker's complaint only counts once it is sure that this was not it.
            bool waiting = false, paused = source.Ring.Idle || source.Pauses != pauses;
            pauses = source.Pauses;
            foreach (Line l in lines.Values)
            {
                Player p = l.Out.Player;
                Speaker s = l.Out.Speaker;
                if (p == null || !l.Out.Settled) { waiting |= s != direct; continue; }
                double need = p.TakeNeed(), late = Late(s);
                if (l.ReadyAt == 0) { l.ReadyAt = l.Need > double.MinValue ? now : now + 1; waiting |= s != direct; continue; }
                if (!l.Ready)
                {
                    if (need > double.MinValue) l.Need = Math.Max(l.Need, need - late);
                    if (now < l.ReadyAt || l.Need == double.MinValue) { waiting |= s != direct; continue; }
                    l.Ready = replan = true;
                    Keep(l);
                    l.Starved = p.Starved; l.Glitches = l.Out.Glitches;
                    s.Problem = "";
                    Log.Write(string.Format("{0}: {1} Hz, buffer {2}, needs {3:0.0} ms, heard {4:0.0} ms late", s.Name, l.Out.Rate, l.Out.BufferFrames, l.Need * 1000, s.LateMs));
                }
                if (l.Glitches != l.Out.Glitches) { l.Glitches = l.Out.Glitches; Doubt(s, "its card ran dry"); }
                if (paused || direct != null && turnAt != 0 || s == direct) { l.LateAt = l.More = 0; l.Starved = p.Starved; continue; }
                if (need > double.MinValue) l.More = Math.Max(l.More, need - late - l.Need);
                bool dry = p.Starved != l.Starved;
                if (l.LateAt == 0) { if (dry || l.More > 0.002) l.LateAt = now; else l.More = 0; }
                else if (now > l.LateAt + 0.06)
                {
                    double add = Math.Min(Math.Min(Step, dry ? Step : l.More), MostExtra - l.Added);
                    l.Need += add; l.Added += add;
                    Keep(l);
                    if (planned && add > 0 && l.Need + late + 0.002 > plan.Delay)
                    {
                        replan = true;
                        Log.Write(string.Format("{0} {1}, now needs {2:0.0} ms", s.Name, dry ? "ran dry" : "came close to running dry", l.Need * 1000));
                    }
                    if (dry) Doubt(s, "it ran dry");
                    l.LateAt = l.More = 0; l.Starved = p.Starved;
                }
            }
            // Start all together, but do not let one that will not open hold up the party.
            if (!replan && direct == null || !planned && waiting && now < beganAt + Patience) return;

            double most = direct != null ? Late(direct) - source.LagMs / 1000 - Safety : double.MinValue;
            if (direct == null) foreach (Line l in lines.Values) if (l.Ready) most = Math.Max(most, l.Need + Late(l.Out.Speaker));
            if (most == double.MinValue) return;
            replan = false;
            double delay = most + Safety;
            // A little too long is better than a jump for nothing.
            if (!planned || direct != null || delay > plan.Delay || delay < plan.Delay - 0.003) plan.Delay = delay;
            planned = true;

            bool measured = direct == null || direct.Measured;
            double latest = 0;
            foreach (Line l in lines.Values)
            {
                if (!l.Ready) continue;
                Speaker s = l.Out.Speaker;
                s.HoldMs = s == direct ? 0 : (float)Math.Max(0, (most - l.Need - Late(s)) * 1000);
                measured &= s.Measured;
                latest = Math.Max(latest, Late(s));
            }
            TotalMs = (float)(plan.Delay * 1000 + source.LagMs) - (direct == null ? Source.CardMs : 0);
            TotalMeasured = measured;
            if (direct == null) overheadMs = (float)((plan.Delay - latest) * 1000);
        }

        void Keep(Line l) { double n; string id = l.Out.Speaker.Id; needs[id] = needs.TryGetValue(id, out n) ? Math.Max(n, l.Need) : l.Need; }

        void Estimate()
        {
            float late = 0;
            bool measured = true;
            foreach (Speaker s in Ticked()) { late = Math.Max(late, s.LateMs - s.NudgeMs); measured &= s.Measured; }
            TotalMs = Pick(false, Clock.Now()) != null ? late : late + overheadMs + (SourceId == "" ? Source.EverythingLagMs : Source.OutputLagMs) - Source.CardMs;
            TotalMeasured = measured;
        }

        static string Sentence(string s) { return s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1); }

        // ---- test sounds ----

        void Test(List<Speaker> which, bool sync, bool eq)
        {
            if (test != null) return;
            EarOff();
            if (which.Count == 0) { Say("Add a speaker first.", true); return; }
            cancel = false;
            TestProgress = 0;
            Testing = "Getting the speakers ready";
            testing = which;
            Say("", false);
            Thread t = new Thread(delegate() { RunTest(which, sync, eq); });
            t.IsBackground = true; t.Name = "test";
            test = t;
            t.Start();
            wake.Set();
        }

        void RunTest(List<Speaker> which, bool sync, bool eq)
        {
            List<string> silent = new List<string>(), unsure = new List<string>(), kept = new List<string>();
            int done = 0;
            bool byEar = sync;                     // a time was wanted and not got
            string last = "";
            try
            {
                double limit = Clock.Now() + 8;
                while (!cancel && Clock.Now() < limit && !testing.TrueForAll(Open)) Thread.Sleep(30);
                Device ear = Devices.Microphone();
                if (ear == null)
                {
                    foreach (Speaker s in which) tried[s.Id] = true;
                    NoHelp("No microphone found.");
                    return;
                }
                using (Mic mic = new Mic(ear))
                {
                    for (int i = 0; i < which.Count && !cancel; i++)
                    {
                        Speaker s = which[i];
                        if (!testing.Contains(s)) continue;
                        string listening = Testing = "Listening to " + s.Name + (which.Count > 1 ? ", " + (i + 1) + " of " + which.Count : "");
                        bool timing = sync || !s.Measured;
                        float[] part = timing ? new[] { 0, 0.5f, 0.9f, 1 } : new[] { 0f, 1 };     // of its share of the bar
                        float level = 0;
                        Response r = null;                 // the last time it was heard
                        double about = double.NaN;         // and where, ms
                        int go = 0;
                        Func<double> hear = delegate
                        {
                            int k = go++;
                            double ms;
                            // The second recording ends soon after where the first was heard. A third takes the full length again.
                            Response got = Hear(mic, s, (i + part[k]) / which.Count, (i + part[k + 1]) / which.Count, eq, k == 1 ? about : double.NaN, ref level, out ms);
                            if (got == null || !got.Heard) return double.NaN;
                            r = r ?? got;          // Auto EQ goes by the first, the full recording
                            return about = ms;
                        };
                        double at = Heard(delegate
                        {
                            go = 0; about = double.NaN;
                            if (!levels.TryGetValue(s.Id, out level)) level = 0.06f;
                            return timing ? Measure.Agreed(hear) : hear();
                        }, delegate { return r != null || cancel || !sync || s.ByEar || s.Kind != SpeakerKind.Bluetooth || RekordboxOpen(); }, delegate
                        {
                            Testing = "Reconnecting " + s.Name;
                            if (Renew(s, "the microphone did not hear it") != true) return false;
                            for (double until = Clock.Now() + 8; !Open(s) && !cancel && Clock.Now() < until; ) Thread.Sleep(30);
                            Testing = listening;
                            return Open(s) && !cancel;
                        });
                        if (cancel) break;
                        if (!testing.Contains(s)) continue;
                        if (double.IsNaN(at)) { (timing && s.ByEar ? kept : r == null ? silent : unsure).Add(s.Name); tried[s.Id] = true; byEar |= timing; }
                        else { done++; last = s.Name; }
                        if (timing) { Took(s, at); replan = true; }
                        if (eq && r != null) SetEq(s, Measure.AutoEq(r));
                        Changed();
                    }
                }
                if (cancel || done + silent.Count + unsure.Count + kept.Count == 0) Say("Test stopped.", false);
                else if (silent.Count + unsure.Count > 0) Say(Failures(unsure, silent, byEar && EarHelps(), ear.Name), true);
                // Only said when nothing else failed: not again at every start beside a speaker that is never timed.
                else if (kept.Count > 0) Say("The microphone could not time " + string.Join(" or ", kept) + ", so the setting by ear stays.", false);
                else if (eq) Say(done == 1 ? "Equalizer set for " + last + "." : "Equalizer set for " + done + " speakers.", false);
                else Say(done == 1 ? last + " is timed." : done == 2 ? "Both speakers are in step." : "All " + done + " speakers are in step.", false);
            }
            catch (AudioException e)
            {
                foreach (Speaker s in which) tried[s.Id] = true;
                NoHelp("The microphone did not work: " + e.Message + ".");
            }
            catch (Exception e) { Log.Write("test: " + e); Say("The test did not work. The log has the details.", true); }
            finally
            {
                // Stopped half way while playing: go on with the music, not with the same test again.
                if (Playing) foreach (Speaker s in which) if (!s.Measured) tried[s.Id] = true;
                Testing = ""; test = null; wake.Set();
            }
        }

        // One that is not heard is tested once more, on a new connection.
        internal static double Heard(Func<double> test, Func<bool> enough, Func<bool> renew)
        {
            double at = test();
            return enough() || !renew() ? at : test();
        }

        // What one speaker's timing came to. NaN: the microphone cannot be trusted with it, so the old time stays, and one set by
        // ear stays that.
        internal static void Took(Speaker s, double lateMs)
        {
            if (double.IsNaN(lateMs)) s.NotSure = !s.ByEar;
            else { s.LateMs = (float)lateMs; s.Measured = true; s.NotSure = s.ByEar = false; }
        }

        // Times set by ear only agree with each other, so beside an exact one they are off: not timed any more, their old time
        // playing until there is a new one, and tried, so they are not tested again at once.
        void Unmoor()
        {
            List<Speaker> on = Ticked();
            Speaker exact = on.Find(delegate(Speaker s) { return s.Measured && !s.ByEar && !s.NotSure; });
            if (exact == null || !on.Exists(delegate(Speaker s) { return s.ByEar; })) return;
            List<string> names = new List<string>();
            foreach (Speaker s in Speakers)
                if (s.ByEar)
                {
                    s.ByEar = s.Measured = false;
                    s.NotSure = tried[s.Id] = true;
                    if (on.Contains(s)) names.Add(s.Name);
                }
            Changed();
            Say((MessageIsProblem ? Message + " " : "") + string.Join(" and ", names) + (names.Count == 1 ? " needs" : " need") + " a new test by ear: " + exact.Name + " now has an exact time.", true);
        }

        internal static string Failures(List<string> unsure, List<string> silent, bool byEar, string mic)
        {
            List<string> said = new List<string>();
            if (unsure.Count > 0)
                said.Add("This microphone cannot time " + string.Join(" or ", unsure) + "." + (!byEar ? " Move it closer and try again." : " Set " + (unsure.Count == 1 ? "it by ear: open the speaker" : "them by ear: open each speaker") + " and press Test by ear."));
            if (silent.Count > 0)
                said.Add(byEar ? "This microphone cannot hear " + string.Join(" or ", silent) + ". Turn " + (silent.Count == 1 ? "it up and try again, or open the speaker" : "them up and try again, or open each speaker") + " and press Test by ear."
                    : "Could not hear " + string.Join(" or ", silent) + " with " + mic + ". Turn it up or move the microphone closer, then try again.");
            return string.Join(" ", said);
        }

        // No help from a microphone: what has no time of its own yet is left to be set by ear.
        void NoHelp(string why)
        {
            foreach (Speaker s in Ticked()) if (!s.Measured) s.NotSure = true;
            Say(why + (EarHelps() ? " Set the speakers by ear: open one and press Test by ear." : ""), true);
        }

        // Test by ear needs two, and is only worth saying while one of them has no good time.
        bool EarHelps() { List<Speaker> on = Ticked(); return on.Count > 1 && on.Exists(delegate(Speaker s) { return !s.Measured || s.NotSure; }); }

        bool Open(Speaker s) { Line l; return direct == null && lines.TryGetValue(s.Id, out l) && !l.Clicks && l.Out.Settled; }

        // Plays the sweep on one speaker. Quiet first; louder if that was not heard, softer if it was too much for the mic.
        // about: where it was just heard, ms, or NaN. low and high: its stretch of the progress bar.
        Response Hear(Mic mic, Speaker s, float low, float high, bool eq, double about, ref float level, out double lateMs)
        {
            lateMs = 0;
            float[] sweep = Measure.Sweep();
            bool again = !double.IsNaN(about);
            float played = low + (high - low) * 0.15f;
            Response r = null;
            for (int go = 0; go < 3 && !cancel; go++)
            {
                Player p = PlayerOf(s);
                if (p == null) return null;
                using (Ring ring = new Ring(Measure.Rate))
                {
                    Load(ring, sweep, level);
                    mic.Restart();
                    Listen(mic, Clock.Now() + (again ? 0.2 : 0.5), low, played);
                    TestSound t = new TestSound(ring);
                    double from;
                    try
                    {
                        p.Test = t;
                        for (int i = 0; i < 100 && double.IsNaN(t.StartedAt); i++) Thread.Sleep(10);
                        if (cancel || double.IsNaN(t.StartedAt)) return null;
                        from = t.StartedAt;
                        Listen(mic, from + sweep.Length / (double)Measure.Rate + (again ? Math.Min(1.0, about / 1000 + 0.5) : 1.0), played, high);
                    }
                    finally { p.Test = null; Thread.Sleep(60); }        // the audio thread may still be reading the ring
                    if (cancel) return null;
                    float[] heard = mic.Take();
                    r = Measure.Analyse(sweep, heard, mic.Index(from - 0.03));
                    lateMs = (mic.Start + r.DelaySamples / Measure.Rate - from) * 1000;
                    float peak = 0;
                    foreach (float v in heard) peak = Math.Max(peak, Math.Abs(v));
                    Log.Write(string.Format("{0}: test at {1:0.000}, mic peak {2:0.0000}, {3:0} dB clear, heard {4}, late {5:0.0} ms, bands {6}, clear {7}", s.Name, level, peak,
                        r.PeakToNoiseDb, r.Heard, lateMs, string.Join(" ", Array.ConvertAll(r.BandDb, One)), string.Join(" ", Array.ConvertAll(r.BandSnrDb, One))));
                    if (r.Heard && (lateMs < -30 || lateMs > 1000)) r.Heard = false;
                    if (peak > 0.95f && level > 0.01f) level /= 6;
                    else if (!r.Heard && level < LoudestTest) level = Math.Min(LoudestTest, level * 4);
                    else if (r.Heard && eq && peak < 0.15f && level < LoudestTest) level = Math.Min(LoudestTest, level * 0.5f / peak);    // clearer over the room's own noise
                    else break;
                }
            }
            if (r != null && r.Heard) levels[s.Id] = level;
            return r;
        }

        static string One(float v) { return v.ToString("0.0", Settings.Plain); }

        static unsafe void Load(Ring ring, float[] mono, float level)
        {
            float* two = stackalloc float[2];
            for (int i = 0; i < mono.Length; i++) { two[0] = two[1] = mono[i] * level; ring.Write(two, 1); }
            ring.Write(null, Sinc.Taps);
        }

        void Listen(Mic mic, double until, float from, float to)
        {
            double began = Clock.Now();
            while (!cancel && mic.End < until && Clock.Now() < until + 0.5)
            {
                Thread.Sleep(15);
                mic.Read();
                float part = (float)Math.Min(1, (Clock.Now() - began) / Math.Max(0.1, until - began));
                TestProgress = from + (to - from) * part;
            }
        }

        public void Dispose()
        {
            Playing = false; cancel = true; EarOff();
            Thread t = test;
            if (t != null) t.Join(3000);
            quit = true;
            wake.Set();
            control.Join(8000);
            foreach (Radio r in radios.Values) for (int i = 0; i < 400 && r.Away; i++) Thread.Sleep(100);      // or it stays disconnected
        }
    }
}
