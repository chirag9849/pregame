// When a Bluetooth speaker gets a new connection, and when it must not. A bare Engine (no control thread), made-up speakers and
// connections: no sound card, no Bluetooth, no window. The volume afterwards: PlayerTest, 13.
// test.bat ReconnectTest Ring.cs Player.cs Equalizer.cs Limiter.cs Measure.cs Model.cs Engine.cs Source.cs Output.cs Devices.cs Wasapi.cs QuietApps.cs Settings.cs RaveLink.cs Mic.cs Inside.cs Brand.cs SpeakerKey.cs
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.Serialization;
using System.Threading;
using RaveSpeakers;

static class ReconnectTest
{
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    static int failures;
    static readonly List<string> made = new List<string>();      // the new connections, "speaker, why"
    static bool works, sounds, unlisted;                         // unlisted: Windows cannot list the streams
    // The running streams of other programs, (output or microphone, program). "bt-mic" is part of the same device as "bt".
    static readonly List<KeyValuePair<string, uint>> records = new List<KeyValuePair<string, uint>>(), plays = new List<KeyValuePair<string, uint>>();
    static KeyValuePair<string, uint> On(string where, uint program) { return new KeyValuePair<string, uint>(where, program); }
    static readonly List<Device> outputs = new List<Device>();   // the PC's outputs, as the engine last listed them

    static void Check(bool ok, string text)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + text);
        if (!ok) failures++;
    }

    static object Bare(Type t) { return FormatterServices.GetUninitializedObject(t); }
    static void Set(object o, string name, object v) { o.GetType().GetField(name, Any).SetValue(o, v); }
    static object Get(object o, string name) { return o.GetType().GetField(name, Any).GetValue(o); }
    static object Call(object o, string name, params object[] with) { return o.GetType().GetMethod(name, Any).Invoke(o, with); }

    static Speaker Make(string id, SpeakerKind kind) { return new Speaker { Id = id, Name = id, Kind = kind, On = true, Connected = true, Measured = true, LateMs = 200 }; }

    static Engine Rig(params Speaker[] speakers)
    {
        Engine e = (Engine)Bare(typeof(Engine));
        foreach (string f in new[] { "lines", "volumes", "needs", "loud", "radios" }) Set(e, f, Activator.CreateInstance(typeof(Engine).GetField(f, Any).FieldType));
        Set(e, "wake", new AutoResetEvent(false)); Set(e, "plan", new Plan()); Set(e, "SourceId", ""); Set(e, "Message", "");
        Set(e, "remake", new Func<string, string, string, bool>(delegate(string id, string name, string why) { lock (made) made.Add(name + ", " + why); return works; }));
        e.Speakers = new List<Speaker>(speakers);
        // Never the real looks: the first one would turn this PC's programs down.
        Set(e, "sounding", new Func<bool, bool>(delegate { return sounds; }));
        Set(e, "streams", new Func<int, List<KeyValuePair<string, uint>>>(delegate(int flow)
        {
            if (unlisted) throw new InvalidOperationException("no list");
            return flow == Native.Capture ? records : plays;
        }));
        Set(e, "body", new Func<string, string>(delegate(string id) { return id.Split('-')[0]; }));
        object source = Bare(typeof(Engine).Assembly.GetType("RaveSpeakers.Source"));
        Set(source, "Ring", new Ring(48000));
        Set(e, "source", source);
        works = true; sounds = unlisted = false; records.Clear(); plays.Clear(); made.Clear();
        outputs.Clear();
        foreach (string id in new[] { "bt", "tv", "wired" }) outputs.Add(new Device { Id = id });
        Set(e, "outs", outputs);
        return e;
    }

    static string Why(Engine e, Speaker s) { return (string)Get(Call(e, "RadioOf", s), "Why"); }

    static void WhenDue()
    {
        const double ever = double.PositiveInfinity;
        Check(Engine.Due("it ran dry", 20, ever, false, false), "something happened, 20 s of silence: due");
        Check(!Engine.Due(null, 3600, ever, false, false), "nothing happened: never, however long the silence");
        Check(!Engine.Due("it ran dry", 19, ever, false, false), "not while something sounded less than 20 s ago");
        Check(!Engine.Due("it ran dry", 3600, ever, true, false), "not while rekordbox is open");
        Check(!Engine.Due("it ran dry", 3600, ever, false, true), "not during a test");
        Check(!Engine.Due("it ran dry", 3600, 599, false, false) && Engine.Due("it ran dry", 3600, 600, false, false), "once in 10 minutes at most");
        Speaker s = Make("new", SpeakerKind.Bluetooth);
        Check(Engine.Due("x", 20, 5 - (double)Get(Call(Rig(s), "RadioOf", s), "Last"), false, false), "the first one does not wait 10 minutes, also just after the PC started");
    }

    static void WhatHappened()
    {
        Speaker bt = Make("bt", SpeakerKind.Bluetooth), wired = Make("wired", SpeakerKind.Wired);
        Engine e = Rig(bt, wired);
        List<object> outputs = new List<object>();
        foreach (Speaker s in new[] { bt, wired })
        {
            object output = Bare(typeof(Output)), line = Activator.CreateInstance(typeof(Engine).GetNestedType("Line", Any), true);
            Set(output, "Speaker", s); Set(output, "Settled", true); Set(output, "Player", new Player(s, (Ring)Get(Get(e, "source"), "Ring"), (Plan)Get(e, "plan"), 48000));
            Set(line, "Out", output); Set(line, "Need", 0.04); Set(line, "ReadyAt", 1.0);
            Set(output, "Glitches", 3);                             // from before it was ready
            ((IDictionary)Get(e, "lines"))[s.Id] = line;
            outputs.Add(output);
        }
        Call(e, "Schedule", 100.0); Call(e, "Schedule", 100.1);
        Check(Why(e, bt) == null, "running well: nothing noted");
        foreach (object o in outputs) Set(o, "Glitches", 4);
        Call(e, "Schedule", 100.2);
        Check(Why(e, bt) == "its card ran dry" && Why(e, wired) == null, "its card ran dry: noted, and only for the Bluetooth one");
        Call(e, "Renew", bt, "test");
        Call(e, "Schedule", 100.3);
        Check(Why(e, bt) == null, "after its new connection the same cause does not count again");
    }

    static void Once()
    {
        Speaker bt = Make("bt", SpeakerKind.Bluetooth), gone = Make("gone", SpeakerKind.Bluetooth);
        gone.Connected = false;
        Engine e = Rig(bt, gone);
        e.Again(bt);
        Check(SpinWait.SpinUntil(delegate { return e.Reconnecting(bt); }, 2000) && !e.Reconnecting(gone), "pressed: the window can show it");
        e.Again(bt); e.Again(bt);
        bt.Connected = false;                                      // as the control thread sees it
        Check(SpinWait.SpinUntil(delegate { return e.Message != ""; }, 5000) && made.Count == 1 && made[0] == "bt, he asked for it" && !e.Reconnecting(bt), "pressed three times: one new connection, \"" + e.Message + "\"");
        works = false;
        Check(!(bool)Call(e, "Renew", bt, "test") && e.MessageIsProblem && e.Message == "bt did not come back. Switch it off and on." && !e.Reconnecting(bt), "\"" + e.Message + "\"");
        object remake = Get(e, "remake");
        Set(e, "remake", new Func<string, string, string, bool>(delegate { throw new InvalidOperationException("it never went"); }));
        Call(e, "Renew", bt, "test");
        Check(e.MessageIsProblem && e.Message.StartsWith("bt could not be reconnected."), "still connected all the time: \"" + e.Message + "\"");
        Set(e, "remake", remake);
        works = true; bt.Connected = true; made.Clear();
        Set(e, "test", new Thread(delegate() { }));
        e.Again(bt);
        Thread.Sleep(100);
        Check(made.Count == 0 && !e.Reconnecting(bt), "not while a test runs");
    }

    static void Tested()
    {
        int tests = 0, renewed = 0;
        Func<double> deaf = delegate { tests++; return double.NaN; };
        Func<bool> renew = delegate { renewed++; return true; };
        Check(double.IsNaN(Engine.Heard(deaf, delegate { return false; }, renew)) && tests == 2 && renewed == 1, "not heard: one new connection, one more test, no third");
        tests = renewed = 0;
        Check(Engine.Heard(delegate { return ++tests == 1 ? double.NaN : 212; }, delegate { return false; }, renew) == 212, "heard the second time: that time counts");
        tests = renewed = 0;
        Engine.Heard(deaf, delegate { return true; }, renew);
        Check(tests == 1 && renewed == 0, "heard, or nothing to renew: tested once");
        tests = 0;
        Engine.Heard(deaf, delegate { return false; }, delegate { return false; });
        Check(tests == 1, "it did not come back: no second test");
    }

    static void DjStart()
    {
        Speaker bt = Make("bt", SpeakerKind.Bluetooth), wired = Make("wired", SpeakerKind.Wired), off = Make("off", SpeakerKind.Bluetooth), gone = Make("gone", SpeakerKind.Bluetooth);
        off.On = false; gone.Connected = false;
        Engine e = Rig(bt, wired, off, gone);
        string said = string.Join(" | ", e.Fresh(true));
        Check(made.Count == 0 && said == "If you do not hear bt, close rekordbox and turn DJ start off and on again.", "rekordbox open: left alone, \"" + said + "\"");
        said = string.Join(" | ", e.Fresh(false));
        Check(made.Count == 1 && made[0] == "bt, DJ start" && said == "bt has a new connection.", "rekordbox closed: only the ticked Bluetooth one that is there, \"" + said + "\"");
        made.Clear(); Set(e, "test", new Thread(delegate() { }));
        Check(e.Fresh(false).Count == 1 && made.Count == 0, "a speaker test runs: left alone, one sentence");
    }

    // A reconnect is due: something happened, long silence, never one before.
    static bool Cut(Action meanwhile)
    {
        Speaker bt = Make("bt", SpeakerKind.Bluetooth);
        Engine e = Rig(bt);
        Call(e, "Doubt", bt, "test");
        meanwhile();
        Call(e, "Mend", 1000.0);
        bt.Connected = false;                                      // as the control thread sees one that is being reconnected
        bool cut = SpinWait.SpinUntil(delegate { lock (made) return made.Count > 0; }, 1000);
        if (cut) SpinWait.SpinUntil(delegate { return !e.Reconnecting(bt); }, 5000);
        else if (Why(e, bt) != "test") Check(false, "held back, but the reason for a new connection was forgotten");
        return cut;
    }

    static void Mends()
    {
        bool open = Process.GetProcessesByName("rekordbox").Length > 0;      // then nothing is cut here either
        Check(Cut(delegate { }) != open, "due, all silent, no microphone in use: a new connection" + (open ? " (not while rekordbox is open here)" : ""));
        Check(!Cut(delegate { sounds = true; }), "another program sounds: nothing is cut");
        Check(Cut(delegate { records.Add(On("webcam", 7)); plays.Add(On("tv", 7)); plays.Add(On("bt", 8)); }) != open,
            "one only records from the webcam, another has a stream on it: a new connection");
        Check(!Cut(delegate { records.Add(On("webcam", 7)); plays.Add(On("bt", 7)); }), "one records and has a stream on it, a call: nothing is cut");
        Check(!Cut(delegate { records.Add(On("webcam", 7)); plays.Add(On("bt-calls", 7)); }), "the same on the headset's call side: nothing is cut");
        Check(!Cut(delegate { records.Add(On("bt-mic", 7)); }), "one records from the headset's own microphone: nothing is cut");
        Check(!Cut(delegate { unlisted = true; }), "the streams cannot be listed: nothing is cut");
        Action<string[]> listens = delegate(string[] on) { records.Add(On("webcam", 7)); foreach (string id in on) plays.Add(On(id, 7)); };
        Check(Cut(delegate { listens(new[] { "bt", "tv", "wired" }); }) != open, "it has a stream on all three outputs, so it only listens: a new connection");
        Check(!Cut(delegate { listens(new[] { "bt", "tv" }); }), "a stream on two of the three: nothing is cut");
        Check(!Cut(delegate { listens(new[] { "bt" }); outputs.RemoveRange(1, 2); }) && !Cut(delegate { listens(new[] { "bt", "tv", "wired" }); records.Add(On("bt-mic", 7)); }),
            "with one output only, or from the headset's own microphone: nothing is cut all the same");

        Speaker bt = Make("bt", SpeakerKind.Bluetooth), other = Make("other", SpeakerKind.Bluetooth);
        Engine e = Rig(bt, other);
        records.Add(On("bt-mic", 7));
        Call(e, "Doubt", bt, "test"); Call(e, "Doubt", other, "test");
        Call(e, "Mend", 1000.0);
        other.Connected = false;
        SpinWait.SpinUntil(delegate { lock (made) return made.Count > 0; }, 1000);
        SpinWait.SpinUntil(delegate { return !e.Reconnecting(other); }, 5000);
        Check(open || made.Count == 1 && made[0] == "other, test" && Why(e, bt) == "test", "a call on one headset does not hold back another speaker");

        // The real looks at this PC, reading only.
        try
        {
            int running = QuietApps.Streams(Native.Capture).Count + QuietApps.Streams(Native.Render).Count;
            List<Device> outs = Devices.List(Native.Render);
            Check(outs.Count == 0 || outs.Exists(delegate(Device d) { return Devices.Body(d.Id) != ""; }), "the real streams can be listed and an output names its device, " + running + " running now");
        }
        catch (Exception x) { Check(false, "the real streams can be listed: " + x.Message); }
        bool failed = false;
        try { QuietApps.Streams(99); } catch (AudioException) { failed = true; }      // Windows refuses to list a kind there is not
        Check(failed && Devices.List(99).Count == 0, "Windows cannot list: a failed look, not \"nobody records\"");
    }

    // A real look at this PC's list of outputs, reading only: no volume is opened.
    static void Left()
    {
        Speaker bt = Make("bt", SpeakerKind.Bluetooth);
        Engine e = Rig(bt);
        Settings settings = new Settings();
        settings.Speakers[bt.Id] = bt;
        Set(e, "settings", settings); Set(e, "Sources", new List<SoundSource>());
        foreach (Device d in Devices.List(Native.Render)) ((IDictionary)Get(e, "volumes"))[d.Id] = Bare(typeof(Volume));
        Call(e, "Doubt", bt, "test");
        Call(e, "ListDevices");
        Check(!bt.Connected && Why(e, bt) == null, "it left: when it comes back by itself it is not cut again");
    }

    static void NotTried()
    {
        Speaker bt = Make("bt", SpeakerKind.Bluetooth);
        Engine e = Rig(bt);
        Set(e, "remake", new Func<string, string, string, bool>(delegate { throw new NotSupportedException("none"); }));
        Check(e.Fresh(false).Count == 0 && e.Message == "", "Windows offers no reconnect for it: nothing is said, \"" + e.Message + "\"");
        e = Rig(bt);
        Set(Call(e, "RadioOf", bt), "Away", true);
        Check(e.Fresh(false).Count == 0 && e.Message == "" && made.Count == 0, "being reconnected already: nothing is said");
        e = Rig(bt);
        Set(e, "quit", true);
        Check(Call(e, "Renew", bt, "test") == null && made.Count == 0 && e.Message == "" && !e.Reconnecting(bt), "while the app closes: none is started");
    }

    // On this test's own process, for a moment.
    static void Priority()
    {
        using (Process me = Process.GetCurrentProcess())
        {
            ProcessPriorityClass was = me.PriorityClass;
            Engine.Hurry(true); me.Refresh();
            ThreadPriority on = Thread.CurrentThread.Priority;
            ProcessPriorityClass whole = me.PriorityClass;
            Engine.Hurry(false);
            ThreadPriority off = Thread.CurrentThread.Priority;
            Check(on == ThreadPriority.AboveNormal && off == ThreadPriority.Normal && whole == was,
                "while it plays the control thread is " + on + ", then " + off + ", and the process stays " + whole);
        }
    }

    static int Main()
    {
        string folder = System.IO.Directory.CreateDirectory(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RaveReconnectTest-" + Guid.NewGuid().ToString("N"))).FullName, log = System.IO.Path.Combine(folder, "log.txt");
        typeof(Log).GetField("file", Any).SetValue(null, log);
        WhenDue();
        WhatHappened();
        Once();
        Tested();
        DjStart();
        Mends();
        Left();
        NotTried();
        Priority();
        Check(!System.IO.File.ReadAllText(log).Contains("power throttling"), "Windows took both answers about power throttling");
        System.IO.Directory.Delete(folder, true);
        Console.WriteLine(failures + " failures");
        return failures;
    }
}
