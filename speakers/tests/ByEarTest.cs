// The test by ear and what the engine does when the microphone is no help. A bare Engine (no control thread, no Windows), made-up
// speakers and clocks, the real Player: no sound card, no mic, no window.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using System.Threading;
using RaveSpeakers;

static unsafe class ByEarTest
{
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    static int failures;
    static string folder;

    static void Check(bool ok, string text)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + text);
        if (!ok) failures++;
    }

    static object Bare(Type t) { return FormatterServices.GetUninitializedObject(t); }
    static void Set(object o, string name, object v) { o.GetType().GetField(name, Any).SetValue(o, v); }
    static object Get(object o, string name) { return o.GetType().GetField(name, Any).GetValue(o); }
    static object Call(object o, string name, params object[] with) { return o.GetType().GetMethod(name, Any).Invoke(o, with); }

    static Speaker Make(string id, SpeakerKind kind, float late, bool measured)
    {
        Speaker s = new Speaker();
        s.Id = s.Name = id; s.Kind = kind; s.LateMs = late; s.Measured = measured; s.On = true; s.Connected = true;
        return s;
    }

    // An engine with these speakers open on a made-up source.
    sealed class Rig
    {
        public readonly Engine E = (Engine)Bare(typeof(Engine));
        public readonly Ring Source = new Ring(48000);
        public readonly Plan Plan = new Plan();
        public readonly List<object> Lines = new List<object>();

        public Rig(params Speaker[] speakers)
        {
            foreach (string f in new[] { "lines", "volumes", "tried", "needs", "loud", "inside", "retryAt", "radios" }) Set(E, f, Activator.CreateInstance(typeof(Engine).GetField(f, Any).FieldType));
            foreach (string f in new[] { "listAt", "volumesAt", "appsAt", "beginAgainAt" }) Set(E, f, 1e18);     // for Tick: nothing is looked up or opened
            Set(E, "settings", new Settings());
            Set(E, "ticked", "");
            Set(E, "wake", new AutoResetEvent(false));
            Set(E, "plan", Plan);
            Set(E, "SourceId", "");
            Set(E, "Message", "");
            E.Speakers = new List<Speaker>(speakers);
            object source = Bare(typeof(Engine).Assembly.GetType("RaveSpeakers.Source"));
            Set(source, "Ring", Source);
            Set(E, "source", source);
            foreach (Speaker s in speakers)
            {
                object output = Bare(typeof(Engine).Assembly.GetType("RaveSpeakers.Output"));
                Set(output, "Speaker", s); Set(output, "swap", new object()); Set(output, "ring", Source); Set(output, "Settled", true);
                object line = Activator.CreateInstance(typeof(Engine).GetNestedType("Line", Any), true);
                Set(line, "Out", output);
                ((IDictionary)Get(E, "lines"))[s.Id] = line;
                Lines.Add(line);
            }
        }

        public Ring Clicks { get { return (Ring)Get(E, "clicks"); } }
        public bool All(Ring ring) { return Lines.TrueForAll(delegate(object l) { return Get(Get(l, "Out"), "ring") == ring && (bool)Get(l, "Clicks") == (ring != Source); }); }
        public bool Sounds(int i) { return (bool)Call(E, "Sounds", Lines[i], false); }
        public void Tick() { E.Playing = true; Call(E, "Tick"); }      // one real pass of the control thread
    }

    static void Choice()
    {
        Speaker a = Make("a", SpeakerKind.Bluetooth, 250, false), bt = Make("bt", SpeakerKind.Bluetooth, 240, true), wired = Make("wired", SpeakerKind.Wired, 6, true),
            tv = Make("tv", SpeakerKind.Screen, 150, false);
        Check(Engine.Against(new List<Speaker> { a, bt, wired }, a) == wired, "compared with a timed one, wired before Bluetooth");
        Check(Engine.Against(new List<Speaker> { a, tv, bt }, a) == bt, "a timed Bluetooth one before one that is not timed");
        Check(Engine.Against(new List<Speaker> { a, tv }, a) == tv && Engine.Against(new List<Speaker> { a, tv }, tv) == a, "none timed: the first other one");
        Check(Engine.Against(new List<Speaker> { a }, a) == null && Engine.Against(new List<Speaker> { bt, wired }, a) == null, "one alone, or not ticked: none");

        Rig r = new Rig(a, tv);
        tv.On = false;
        r.E.ByEar(a);
        Check(r.E.EarTest == null && r.E.Message == "Tick a second speaker first." && r.E.MessageIsProblem, "one ticked: nothing starts, \"" + r.E.Message + "\"");
        tv.On = true;
        Set(r.E, "test", new Thread(delegate() { }));
        r.E.ByEar(a);
        Check(r.E.EarTest == null, "while the microphone test runs: nothing starts");
    }

    static void NoMicrophone()
    {
        Speaker a = Make("a", SpeakerKind.Bluetooth, 250, false), b = Make("b", SpeakerKind.Wired, 6, true), off = Make("off", SpeakerKind.Screen, 60, false);
        off.On = false;
        Rig r = new Rig(a, b, off);
        Call(r.E, "NoHelp", "No microphone found.");
        Check(a.NotSure && !b.NotSure && !off.NotSure && !a.Measured && a.LateMs == 250, "no microphone: only the ticked one without a time of its own is NotSure");
        Check(r.E.MessageIsProblem && r.E.Message == "No microphone found. Set the speakers by ear: open one and press Test by ear.", "\"" + r.E.Message + "\"");
        r.E.ByEar(a);
        r.E.SetNudge(a, 35);
        r.E.EarDone();
        Check(a.NudgeMs == 35 && a.LateMs == 250 && r.E.EarTest == null && r.E.EarWith == null, "Done: the test over, the time not touched while its players still run");
        Call(r.E, "Ear");
        Check(!a.NotSure && a.Measured && a.NudgeMs == 0 && a.LateMs == 215, "then: timed, not NotSure, the 35 ms nudge folded into the time (250 to " + a.LateMs + ")");

        Speaker s = Make("s", SpeakerKind.Screen, 60, false);
        Engine.Took(s, double.NaN);
        Check(s.NotSure && !s.Measured && s.LateMs == 60, "no two timings agree: the old time stays, not marked as timed");
        Engine.Took(s, 155.5);
        Check(!s.NotSure && s.Measured && s.LateMs == 155.5f, "a good timing: kept, NotSure off");
        Speaker old = Make("old", SpeakerKind.Screen, 155, true);
        Engine.Took(old, double.NaN);
        Check(old.NotSure && old.Measured && old.LateMs == 155, "a timed one that fails later keeps its time");

        List<string> one = new List<string> { "SONY TV" }, two = new List<string> { "SONY TV", "JBL" }, none = new List<string>();
        foreach (string m in new[] { Engine.Failures(one, none, true, "Mic"), Engine.Failures(two, none, true, "Mic"), Engine.Failures(none, one, true, "Mic"),
            Engine.Failures(none, two, true, "Mic"), Engine.Failures(none, one, false, "Mic") }) Console.WriteLine("      message: " + m);
        Check(Engine.Failures(one, none, true, "Mic") == "This microphone cannot time SONY TV. Set it by ear: open the speaker and press Test by ear.", "the message for one that cannot be timed");
    }

    // What the engine plans for the music: one delay, and how long each speaker is held.
    static string Planned(Rig r)
    {
        Set(r.E, "planned", true); Set(r.E, "replan", true);
        foreach (object l in r.Lines) { Set(l, "Ready", true); Set(l, "Need", 0.040); }
        Call(r.E, "Schedule", 100.0);
        return r.Plan.Delay.ToString("0.000000") + " s, held " + string.Join(" and ", r.E.Speakers.ConvertAll(delegate(Speaker s) { return s.HoldMs.ToString("0.000"); })) + " ms";
    }

    // Done folds the nudge into the time: for the music nothing moves, and the time can go below 0.
    static void Folded()
    {
        Speaker a = Make("a", SpeakerKind.Wired, 5, false), b = Make("b", SpeakerKind.Bluetooth, 240, true);
        Rig r = new Rig(a, b);
        r.E.SetNudge(a, 60);
        string before = Planned(r);
        r.E.ByEar(a);
        Call(r.E, "Clicks", 100.0);
        r.E.EarDone(); Call(r.E, "Ear");
        string after = Planned(r);
        Check(before == after, "after Done the plan is as before it: " + after);
        Check(a.NudgeMs == 0 && a.LateMs == -55 && b.LateMs == 240 && b.NudgeMs == 0, "nudge 0, time " + a.LateMs + " ms (below 0: it was never timed)");

        // The saved file, in a temp folder.
        string file = System.IO.Path.Combine(folder, "settings.txt");
        typeof(Settings).GetField("file", Any).SetValue(null, file);
        Settings saved = new Settings();
        saved.Speakers[a.Id] = a;
        Speaker read = saved.Save() ? Settings.Load().Speakers[a.Id] : null;
        Check(read != null && read.LateMs == -55 && read.NudgeMs == 0 && read.Measured, "saved and read back below 0");

        Engine.Took(a, 31);
        Check(a.LateMs == 31 && a.NudgeMs == 0, "a later timing is used alone: " + (a.LateMs - a.NudgeMs) + " ms");
        r.E.SetNudge(b, 15);
        Engine.Took(b, 236);
        Check(b.NudgeMs == 15 && b.LateMs == 236, "a nudge set outside the test stays");
    }

    // The clicks as the engine feeds them, through two real Players on made-up card clocks.
    static void SameMoment()
    {
        const double Start = 100, Ahead = 0.012;
        Speaker slow = Make("slow", SpeakerKind.Bluetooth, 250, false), fast = Make("fast", SpeakerKind.Wired, 6, true), third = Make("third", SpeakerKind.Bluetooth, 150, true);
        Rig r = new Rig(slow, fast, third);
        r.E.ByEar(slow);
        Check(r.E.EarWith == fast, "the clicks come from " + r.E.EarTest.Name + " and " + r.E.EarWith.Name);
        Call(r.E, "Clicks", Start);
        int[] rates = { 44100, 48000, 48000 };
        Speaker[] all = { slow, fast, third };
        Player[] players = new Player[3];
        List<double>[] clicks = { new List<double>(), new List<double>(), new List<double>() };
        double[] top = new double[3], at = new double[3], loudest = new double[3];
        for (int p = 0; p < 3; p++) players[p] = new Player(all[p], r.Clicks, r.Plan, rates[p]);
        double delay = r.Plan.Delay;
        bool steady = true;
        for (int k = 0; k < 1000; k++)
        {
            if (k == 500) r.E.SetNudge(slow, 20);
            Call(r.E, "Clicks", Start + k * 0.01);
            steady &= r.Plan.Delay == delay;
            for (int p = 0; p < 3; p++)
            {
                int frames = rates[p] / 100;
                double playAt = Start + Ahead + k * 0.01;
                float[] o = new float[2 * frames];
                players[p].Music = r.Sounds(p);
                fixed (float* f = o) players[p].Fill(f, frames, playAt);
                for (int i = 0; i < frames; i++)
                {
                    double v = Math.Abs(o[2 * i]), heard = playAt + i / (double)rates[p] + all[p].LateMs / 1000.0;
                    loudest[p] = Math.Max(loudest[p], v);
                    if (v > 0.15) { if (v > top[p]) { top[p] = v; at[p] = heard; } }
                    else if (top[p] > 0 && heard > at[p] + 0.02) { clicks[p].Add(at[p]); top[p] = 0; }
                }
            }
        }
        // Clicks of the same second, paired by their moment.
        double before = 0, after = 0, moved = 0;
        int n = 0, m = 0;
        foreach (double b in clicks[1])
        {
            double a = clicks[0].Find(delegate(double t) { return Math.Abs(t - b) < 0.5; });
            if (a == 0) continue;
            if (b < Start + 4.9) { before = Math.Max(before, Math.Abs(a - b)); n++; }
            else if (b > Start + 6.1) { after = Math.Max(after, Math.Abs(a - b - 0.020)); m++; }
        }
        for (int i = 1; i < clicks[1].Count; i++) moved = Math.Max(moved, Math.Abs(clicks[1][i] - clicks[1][i - 1] - 1));
        Check(n >= 3 && before < 0.00005, n + " clicks: 250 ms and 6 ms speaker heard at the same moment, " + (before * 1000).ToString("0.000") + " ms apart at most");
        Check(m >= 2 && after < 0.00005, m + " clicks after Play it Later 20 ms: apart by 20 ms, " + (after * 1000).ToString("0.000") + " ms off at most");
        Check(steady && moved < 0.00005, "the other one's clicks stay once a second while this one is moved");
        Check(clicks[0].Count >= 9 && clicks[1].Count >= 9 && clicks[2].Count == 0 && loudest[2] == 0, "a click a second: " + clicks[0].Count + " and " + clicks[1].Count + " in 10 s, the third speaker silent");
        Check(loudest[0] <= 0.26 && loudest[1] <= 0.26, "level " + Math.Max(loudest[0], loudest[1]).ToString("0.000") + " of full scale at most (test sounds: 0.25)");
        Check(players[0].Starved == 0 && players[1].Starved == 0, "no click came too late for its speaker");
        foreach (Player p in players) p.Dispose();
    }

    static void PutBack()
    {
        string[] ways = { "the same button again", "ByEar(null)", "Done", "Stop", "Speakers pressed", "Sync starts", "the app closes", "it is unplugged", "the other is unplugged", "it is unticked" };
        for (int way = 0; way < ways.Length; way++)
        {
            Speaker a = Make("a", SpeakerKind.Bluetooth, 250, way == 0), b = Make("b", SpeakerKind.Wired, 6, true);
            a.NudgeMs = 7;
            Rig r = new Rig(a, b);
            Set(r.E, "control", Started());
            r.E.ByEar(a);
            Call(r.E, "Ear");
            Call(r.E, "Clicks", 100.0);
            r.E.SetNudge(a, 40);
            bool on = r.Clicks != null && r.All(r.Clicks) && r.Sounds(0) && r.Sounds(1) && !(bool)Call(r.E, "Open", a) && r.Plan.Delay == 0.65;
            bool atOnce = true;
            if (way == 0) r.E.ByEar(a);
            if (way == 1) r.E.ByEar(null);
            if (way == 2) r.E.EarDone();
            if (way == 3) r.E.Stop();
            if (way == 4) { r.E.Play(); atOnce = r.E.Playing; }
            if (way == 5) { a.On = b.On = false; r.E.Sync(); atOnce = r.E.EarTest == null; a.On = b.On = true; }
            if (way == 6) r.E.Dispose();
            if (way == 7) a.Connected = false;
            if (way == 8) b.Connected = false;
            if (way == 9) a.On = false;
            Call(r.E, "Ear");
            a.Connected = b.Connected = true;
            bool back = r.E.EarTest == null && r.E.EarWith == null && r.Clicks == null && r.All(r.Source) && (bool)Get(r.E, "replan") && (bool)Call(r.E, "Open", a);
            bool same = a.LateMs == (way == 2 ? 210 : 250) && a.NudgeMs == (way == 2 ? 0 : 7) && a.Measured == (way == 0 || way == 2) && b.Measured && b.LateMs == 6 && a.LimiterOn && (way == 9 || a.On) && b.On;
            Check(on && atOnce && back && same, "over when " + ways[way] + (way == 2 ? ": back on the source, the nudge part of the time" : ": back on the source, the nudge and the rest as before") + (on ? "" : " (did not start)"));
        }
    }

    static Speaker Headset() { return Make("headset", SpeakerKind.Bluetooth, 250, false); }
    static Speaker Tv() { return Make("TV", SpeakerKind.Screen, 60, false); }
    static void Done(Rig r, Speaker s, int nudge) { r.E.ByEar(s); r.E.SetNudge(s, nudge); r.E.EarDone(); Call(r.E, "Ear"); }
    static int ToTime(Rig r) { return ((List<Speaker>)Call(r.E, "Untimed")).Count; }

    // Set by ear against one that has no time either: only the two agree.
    static void Guesses()
    {
        Speaker h = Headset(), tv = Tv(), third = Make("third", SpeakerKind.Wired, 6, false);
        third.On = false;
        Rig r = new Rig(h, tv, third);
        Done(r, h, 95);
        Check(h.Measured && tv.Measured && h.ByEar && tv.ByEar && ToTime(r) == 0, "set against a guess: both by ear, no test sounds at the next start");
        third.On = true;
        Check(ToTime(r) == 3, "a new speaker comes: the two are timed with it");

        // A new speaker the microphone times, while it fails the pair.
        Speaker w = Make("wired", SpeakerKind.Wired, 5, false);
        h = Headset(); tv = Tv(); w.On = false;
        r = new Rig(h, tv, w);
        Done(r, h, 105);
        w.On = true;
        Engine.Took(h, double.NaN); Engine.Took(tv, double.NaN); Engine.Took(w, 6);
        Check(h.ByEar && h.Measured && !h.NotSure && h.LateMs == 145, "a microphone that fails one set by ear: it stays by ear");
        Set(r.E, "test", new Thread(delegate() { }));
        r.Tick();
        Check(h.ByEar && tv.ByEar, "nothing changes while a test runs");
        Set(r.E, "test", null);
        r.Tick();
        Check(!h.ByEar && !h.Measured && h.NotSure && h.LateMs == 145 && !tv.ByEar && !tv.Measured && w.Measured && ToTime(r) == 0,
            "beside an exact one the two are not timed, their old time playing on, and not tested again at once");
        Check(r.E.Message == "headset and TV need a new test by ear: wired now has an exact time.", "\"" + r.E.Message + "\"");
        Set(r.E, "Message", "");
        r.Tick();
        Check(r.E.Message == "", "said once");

        Speaker s = Headset(), timed = Make("timed", SpeakerKind.Wired, 6, true);
        r = new Rig(s, timed);
        Done(r, s, 10);
        r.Tick();
        Check(s.Measured && !s.ByEar && !timed.ByEar, "set against a timed one: timed, not by ear");

        h = Headset(); tv = Tv(); timed.On = false;
        r = new Rig(h, tv, timed);
        Done(r, h, 95);
        timed.On = true;
        Done(r, h, 5);
        r.Tick();
        Check(h.Measured && !h.ByEar && !tv.ByEar && !tv.Measured && tv.LateMs == 60 && r.E.Message == "TV needs a new test by ear: headset now has an exact time.",
            "one of a pair set against a timed one: the other needs a new test, \"" + r.E.Message + "\"");

        h = Make("headset", SpeakerKind.Bluetooth, 240, true); tv = Make("TV", SpeakerKind.Screen, 215, true);
        Engine.Took(tv, double.NaN);
        Done(new Rig(h, tv), h, -60);
        Check(h.ByEar && tv.ByEar && !tv.NotSure, "set against a doubted one: only the two agree");

        // Three timed before, and now a microphone that can time none of them.
        h = Make("headset", SpeakerKind.Bluetooth, 240, true); tv = Make("TV", SpeakerKind.Screen, 155, true); w = Make("wired", SpeakerKind.Wired, 6, true);
        foreach (Speaker one in new[] { h, tv, w }) Engine.Took(one, double.NaN);
        r = new Rig(h, tv, w);
        Done(r, h, 10);
        r.Tick();
        Check(h.ByEar && tv.ByEar && w.NotSure && r.E.Message == "", "a doubted third one is not exact: the two set by ear stay");
        Done(r, w, 0);
        r.Tick();
        Check(h.ByEar && tv.ByEar && w.ByEar && !w.NotSure && r.E.Message == "", "the third one set by ear too: all three agree");
    }

    // A crash in the middle of a test must not leave its nudge in the file.
    static void NotSaved()
    {
        string file = System.IO.Path.Combine(folder, "during.txt");
        typeof(Settings).GetField("file", Any).SetValue(null, file);
        Speaker h = Headset(), tv = Tv();
        h.NudgeMs = 7;
        Rig r = new Rig(h, tv);
        r.E.ByEar(h);
        r.E.SetNudge(h, 60);
        Set(r.E, "saveAt", 1.0);
        r.Tick();
        bool during = System.IO.File.Exists(file);
        r.E.ByEar(null);
        Set(r.E, "saveAt", 1.0);
        r.Tick();
        Check(!during && Settings.Load().Speakers["headset"].NudgeMs == 7, "nothing is saved during the test, the old nudge after it");
    }

    // The saved file: a doubted time is tested again, by ear is kept.
    static void Restart()
    {
        Speaker doubted = Make("doubted", SpeakerKind.Screen, 155, true), h = Headset(), tv = Tv();
        Engine.Took(doubted, double.NaN);
        Done(new Rig(h, tv), h, 95);
        typeof(Settings).GetField("file", Any).SetValue(null, System.IO.Path.Combine(folder, "restart.txt"));
        Settings saved = new Settings();
        foreach (Speaker s in new[] { doubted, h, tv }) saved.Speakers[s.Id] = s;
        Dictionary<string, Speaker> read = saved.Save() ? Settings.Load().Speakers : null;
        Check(!read["doubted"].Measured && read["doubted"].LateMs == 155, "after a restart a doubted time is tested again, and kept till then");
        Check(read["headset"].Measured && read["headset"].ByEar && read["TV"].ByEar && read["headset"].LateMs == 155, "by ear is still by ear");
    }

    // The click goes through his equalizer and is still no louder than a test sound.
    static void Loud()
    {
        Speaker x = Make("x", SpeakerKind.Wired, 6, true), y = Make("y", SpeakerKind.Bluetooth, 250, true);
        x.LimiterOn = false;
        float[] eq = new float[10];
        eq[5] = eq[6] = eq[7] = 12;
        x.Eq = eq;
        Rig r = new Rig(x, y);
        r.E.ByEar(x);
        Call(r.E, "Clicks", 100.0);
        Player p = new Player(x, r.Clicks, r.Plan, 48000);
        p.Music = true;
        float top = 0;
        float[] o = new float[960];
        for (int k = 0; k < 400; k++)
        {
            Call(r.E, "Clicks", 100 + k * 0.01);
            fixed (float* f = o) p.Fill(f, 480, 100.012 + k * 0.01);
            foreach (float v in o) top = Math.Max(top, Math.Abs(v));
        }
        p.Dispose();
        Check(top > 0.05 && top <= 0.26, "with 12 dB of boost the click peaks at " + top.ToString("0.00"));
    }

    // Music that plays is faded out before the clicks take its place.
    static void Fade()
    {
        Speaker a = Make("a", SpeakerKind.Wired, 6, true), b = Make("b", SpeakerKind.Bluetooth, 250, true);
        Rig r = new Rig(a, b);
        object output = Get(r.Lines[0], "Out");
        Set(output, "plan", r.Plan); Set(output, "Rate", 48000);
        Player music = new Player(a, r.Source, r.Plan, 48000);
        Set(output, "Player", music);
        music.Music = true;
        bool first = false;
        Thread watch = new Thread(delegate()
        {
            for (int i = 0; i < 200 && music.Music; i++) Thread.Sleep(1);
            first = !music.Music && Get(output, "ring") == r.Source;
        });
        watch.Start();
        r.E.ByEar(a);
        Call(r.E, "Clicks", 100.0);
        watch.Join();
        Check(first && Get(output, "ring") == r.Clicks, "the music is off while still on its own sound, then the clicks");
    }

    static void Rest()
    {
        Speaker a = Make("a", SpeakerKind.Bluetooth, 250, false), wired = Make("wired", SpeakerKind.Wired, 6, true), tv = Make("tv", SpeakerKind.Screen, 150, true);
        List<Speaker> all = new List<Speaker> { a, wired, tv };
        Check(Engine.Against(all, a) == tv, "a screen before wired");
        tv.Problem = "Gone.";
        Check(Engine.Against(all, a) == wired, "one with a problem last");

        Speaker alone = Headset();
        Rig r = new Rig(alone);
        Call(r.E, "NoHelp", "No microphone found.");
        Check(r.E.Message == "No microphone found.", "one speaker: no word of Test by ear");

        Speaker h = Headset(), other = Tv();
        r = new Rig(h, other);
        r.E.ByEar(h);
        r.E.EarDone();
        r.E.ByEar(other);
        Check(r.E.EarTest == null, "Done not yet taken over: no new test");
        Call(r.E, "Ear");
        r.E.ByEar(h);
        Set(r.E, "test", new Thread(delegate() { }));
        Call(r.E, "Ear");
        Check(r.E.EarTest == null, "a microphone test ends the test by ear");
        Set(r.E, "test", null);
        r.E.ByEar(h);
        r.E.SetNudge(h, h.NudgeMs + 30);
        r.E.ByEar(other);
        Check(h.NudgeMs == 0 && r.E.EarTest == other, "over to another speaker: the first gets its nudge back");
    }

    static Thread Started() { Thread t = new Thread(delegate() { }); t.Start(); return t; }

    static int Main()
    {
        // The log goes to a temp folder.
        folder = System.IO.Directory.CreateDirectory(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RaveByEarTest-" + Guid.NewGuid().ToString("N"))).FullName;
        typeof(Log).GetField("file", Any).SetValue(null, System.IO.Path.Combine(folder, "log.txt"));
        Choice();
        NoMicrophone();
        Folded();
        SameMoment();
        PutBack();
        Guesses();
        Restart();
        NotSaved();
        Loud();
        Fade();
        Rest();
        System.IO.Directory.Delete(folder, true);
        Console.WriteLine(failures + " failures");
        return failures;
    }
}
