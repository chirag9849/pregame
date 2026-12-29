// A fake Engine with exactly the members of docs\CONTRACT.md and made-up outputs. No sound, no devices.
using System;
using System.Collections.Generic;
using System.IO;

namespace RaveSpeakers
{
    sealed class Engine : IDisposable
    {
        public List<Speaker> Speakers = new List<Speaker>();
        public List<SoundSource> Sources = new List<SoundSource>();
        public string SourceId = "";

        public bool Playing;
        public string Testing = "";
        public float TestProgress;
        public float TotalMs = 282;
        public bool TotalMeasured;
        public string Message = "";
        public bool MessageIsProblem;

        readonly Dictionary<Speaker, float> volumes = new Dictionary<Speaker, float>();

        public Engine()
        {
            Source("", "Everything this PC plays", false);
            Source("out-virtual", "CABLE Input (VB-Audio Virtual Cable)", false);
            Source("in-line", "Line in from the mixer (USB Audio CODEC)", true);

            Speaker tv = Add("tv", "SONY TV *30 (NVIDIA High Definition Audio)", SpeakerKind.Screen, true, 0.55f, 86, 166);
            Add("cable", "CABLE Input (VB-Audio Virtual Cable)", SpeakerKind.Virtual, false, 1f, 20, 0).Measured = false;
            Speaker phones = Add("phones", "Speakers (Realtek(R) Audio)", SpeakerKind.Wired, true, 0.4f, 40, 212);
            phones.Measured = false;
            Speaker jbl = Add("jbl", "JBL Charge 5", SpeakerKind.Bluetooth, true, 0.72f, 252, 0);
            jbl.Eq = new float[] { 6, 4, 2, 0, -2, -3, 0, 2, 3, 1 };
            jbl.ReductionDb = 3.2f;
            jbl.NudgeMs = 12;
            Speaker boat = Add("boat", "boAt Stone 1200F", SpeakerKind.Bluetooth, true, 0.8f, 232, 0);
            boat.Connected = false;
            Speaker buds = Add("buds", "OnePlus Buds", SpeakerKind.Bluetooth, true, 0.3f, 210, 0);
            buds.Problem = "Windows could not open it. Turn it off and on in Bluetooth settings.";
            tv.LimiterOn = false;
        }

        void Source(string id, string name, bool input)
        {
            SoundSource s = new SoundSource();
            s.Id = id;
            s.Name = name;
            s.IsInput = input;
            Sources.Add(s);
        }

        public Speaker Add(string id, string name, SpeakerKind kind, bool on, float volume, int late, int hold)
        {
            Speaker s = new Speaker();
            s.Id = id;
            s.Name = name;
            s.Kind = kind;
            s.Connected = true;
            s.On = on;
            s.LateMs = late;
            s.HoldMs = hold;
            s.Measured = true;
            Speakers.Add(s);
            volumes[s] = volume;
            return s;
        }

        public void SetSource(string id) { SourceId = id; }

        public void Play()
        {
            if (!Speakers.Exists(delegate(Speaker s) { return s.On; }))
            {
                Message = "Tick at least one speaker first.";
                MessageIsProblem = true;
                return;
            }
            Playing = true;
        }

        public void Stop() { Playing = false; }

        public void SetOn(Speaker s, bool on) { s.On = on; }
        public float GetVolume(Speaker s) { return volumes[s]; }
        public void SetVolume(Speaker s, float v) { volumes[s] = v; }
        public void SetEq(Speaker s, float[] db) { s.Eq = (float[])db.Clone(); }
        public void SetLimiter(Speaker s, bool on) { s.LimiterOn = on; }
        public void SetNudge(Speaker s, int ms) { s.NudgeMs = ms; }

        public void Again(Speaker s) { Renewing = s; }
        public Speaker Renewing;
        public bool Reconnecting(Speaker s) { return Renewing == s; }
        public List<string> Fresh(bool rekordboxOpen) { return new List<string>(); }

        public void Sync()
        {
            Testing = "Listening to JBL Charge 5, 1 of 4";
            TestProgress = 0.25f;
        }

        public void AutoEq(Speaker s)
        {
            Testing = "Listening to " + (s == null ? "every ticked speaker" : s.Name);
            TestProgress = 0;
        }

        public void CancelTest() { Testing = ""; }

        public Speaker EarTest, EarWith;
        int nudged;

        public void ByEar(Speaker s)
        {
            if (EarTest != null) EarTest.NudgeMs = nudged;      // every end but EarDone
            EarWith = s == null || s == EarTest ? null : Speakers.Find(delegate(Speaker t) { return t != s && t.On && t.Connected; });
            EarTest = EarWith == null ? null : s;
            if (EarTest != null) nudged = s.NudgeMs;
        }

        public void EarDone()
        {
            EarTest.LateMs -= EarTest.NudgeMs;
            EarTest.NudgeMs = nudged = 0;
            EarTest.Measured = true;
            EarTest.NotSure = false;
            ByEar(null);
        }

        public void Dispose() { }
    }

    // Lights that start and close nothing: the test says what is running and what time it is.
    sealed class FakeLights : Lights
    {
        public bool Installed = true, Up;
        public int Clock, Starts, Closes;

        protected override bool Present() { return Installed; }
        protected override bool Find() { return Up; }
        protected override int Now { get { return Clock; } }
        protected override void Start() { Starts++; }
        protected override void Close() { Closes++; }
    }

    // The real settings file in a folder of the test's own, and orders that reach nobody.
    sealed class FakeMicrophone : Microphone
    {
        public static readonly string Next = Folder("beside"), Data = Folder("appdata");
        public static string Ini { get { return Path.Combine(Next, "ravescreen.ini"); } }
        public int Clock;
        public readonly List<int> Orders = new List<int>();

        public FakeMicrophone(Lights lights) : base(lights) { File.Delete(Ini); }

        static string Folder(string name) { return Directory.CreateDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "mic-test", name)).FullName; }
        protected override string Beside { get { return Next; } }
        protected override string Home { get { return Data; } }
        protected override bool Present() { return true; }
        protected override int Now { get { return Clock; } }
        protected override void Tell(int order) { Orders.Add(order); }
    }

    // The equalizer inside Windows, never PowerShell or an administrator: the test says what Windows shows and how a run ends.
    sealed class FakeInside : InsideSetup
    {
        public bool Installed, There, Works, Aged;
        public int Clock;
        public readonly List<string> Asked = new List<string>();      // every run, as Inside.ps1 would get it

        public override bool Present { get { return Installed; } }
        public override bool Attached(string id) { return There; }
        public override bool Old(string id) { return Aged; }
        public override bool Working(string id) { return Works; }
        public override int Now { get { return Clock; } }
        public override void Launch(string args) { Asked.Add(args); }
        public void Finish(int code) { End(code); }
    }

    // The same for the sender, with its memory next to the test instead of among his settings.
    sealed class FakeSending : Sending
    {
        public bool Installed = true, Up;
        public int Clock, Starts, Closes;

        public static readonly string Memory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "send.txt");
        protected override string Wanted { get { return Memory; } }
        protected override bool Present() { return Installed; }
        protected override bool Find() { return Up; }
        protected override int Now { get { return Clock; } }
        protected override void Start() { Starts++; }
        protected override void Close() { Closes++; }
    }
}
