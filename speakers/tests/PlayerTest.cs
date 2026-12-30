// Ring + Player with made-up clocks: one writer, three speakers, events in time order, seeded. One line per check;
// the exit code is the number of failures. Then the engine's choice of the way to play, and the queue at the card.
// test.bat PlayerTest Ring.cs Player.cs Equalizer.cs Limiter.cs Measure.cs Model.cs Engine.cs Source.cs Output.cs Devices.cs Wasapi.cs QuietApps.cs Settings.cs RaveLink.cs Mic.cs Inside.cs Brand.cs SpeakerKey.cs
using System;
using System.Reflection;
using System.Collections.Generic;
using System.Diagnostics;
using RaveSpeakers;

static unsafe class PlayerTest
{
    const int Source = 48000, Packet = 480, Blend = 240;   // Blend as in Player
    const double T0 = 100, WriterRate = Source * (1 + 3e-6), Amp = 0.5;
    const int FirstBurst = 12345, BurstEvery = 24000;
    const double Margin = 0.010;                            // on top of the largest need, as Engine.Safety
    const double Grow = 0.005, MostExtra = 0.1;             // as Engine.Step and Engine.MostExtra
    static int failures;

    static void Check(bool ok, string text)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + text);
        if (!ok) failures++;
    }

    static string F(double v) { return v.ToString("0.000"); }
    static string D(double v) { return v.ToString("0.0"); }

    // 2 ms Hann-windowed 3 kHz burst, u seconds from its middle.
    static double Burst(double u)
    {
        return Math.Abs(u) >= 0.001 ? 0 : (0.5 + 0.5 * Math.Cos(Math.PI * u / 0.001)) * Math.Cos(2 * Math.PI * 3000 * u);
    }

    static double Clicks(long n)
    {
        long m = n - FirstBurst, d = m - BurstEvery * (long)Math.Floor(m / (double)BurstEvery + 0.5);
        return Amp * Burst(d / (double)Source);
    }

    static Func<long, double> Sine(double hz) { return n => Amp * Math.Sin(2 * Math.PI * hz * n / Source); }

    // What a block was made with.
    struct Used { public double Late, Delay, Nudge; }

    sealed class Dev
    {
        public string Name;
        public int Rate, Block;
        public double CardRate, Start, Wake, Zero;
        public int Reads, Sent;
        public Speaker S;
        public Player P;
        public float[] Out, Buffer;              // Out: left channel, index = card frame
        public List<Used> Blocks = new List<Used>();
        public double Need, More, LateAt, Added;  // as Engine.Line
        public int Starved;

        public double Late { get { return (S.LateMs - S.NudgeMs) / 1000.0; } }
        public double PlayTime(double j) { return Start + j / CardRate; }
        public double IndexAt(double time) { return (time - Start) * CardRate; }
    }

    sealed class Sim : IDisposable
    {
        public readonly Ring Ring = new Ring(Source);
        public readonly Plan Plan = new Plan();
        public readonly Dev[] Devs;                                  // 0 Bluetooth, 1 USB, 2 HDMI
        public readonly List<double> GapTimes = new List<double>();  // writer delivers nothing for GapLength from here
        public readonly List<long> GapFrames = new List<long>();     // first frame of each silent stretch
        public const double GapLength = 0.060;
        public bool LateAudio;                                       // the held-back frames arrive as sound, not silence
        public double PlannedDelay, Now = T0;
        public double PauseAt = double.PositiveInfinity;             // the PC plays nothing for PauseLength from here
        public const double PauseLength = 2;
        public int StarvedAtIdle = -1;
        public double[] Needs = new double[3];
        public double GrownAt;                                       // last growth of the delay, seconds after the start
        public double LateBack;                                      // how late the first packet after the pause came
        readonly List<KeyValuePair<double, Action>> actions = new List<KeyValuePair<double, Action>>();
        readonly Random writerNoise, cardNoise;
        readonly Func<long, double> source;
        readonly float[] packet = new float[Packet * 2];
        long packets;
        double writerWake;

        public Sim(Func<long, double> signal, bool limiter, int seed)
        {
            source = signal;
            writerNoise = new Random(seed);
            cardNoise = new Random(seed + 1);
            Plan.Delay = 0.35;
            Ring.StartAt(T0);
            Devs = new[] {
                Make("Bluetooth", 44100, 441, 80, 252, limiter),
                Make("USB", 48000, 480, -120, 6, limiter),
                Make("HDMI", 48000, 480, 30, 60, limiter) };
            writerWake = NextPacketWake();
            At(2, delegate
            {
                double most = double.MinValue;
                for (int i = 0; i < 3; i++)
                {
                    Dev d = Devs[i];
                    Needs[i] = d.P.TakeNeed(); most = Math.Max(most, Needs[i]);
                    d.Need = Needs[i] - d.Late; d.Starved = d.P.Starved;
                }
                Plan.Delay = PlannedDelay = most + Margin;
            });
        }

        // Engine.Schedule's rule for a speaker that needs more, every 100 ms like its control thread. It does not skip
        // pauses, so only for sims without one.
        public Sim Grows()
        {
            for (int k = 21; k <= 1200; k++) At(k * 0.1, Watch);
            return this;
        }

        void Watch()
        {
            bool replan = false;
            foreach (Dev d in Devs)
            {
                double need = d.P.TakeNeed();
                if (need > double.MinValue) d.More = Math.Max(d.More, need - d.Late - d.Need);
                bool dry = d.P.Starved != d.Starved;
                if (d.LateAt == 0) { if (dry || d.More > 0.002) d.LateAt = Now; else d.More = 0; }
                else if (Now > d.LateAt + 0.06)
                {
                    double add = Math.Min(Math.Min(Grow, dry ? Grow : d.More), MostExtra - d.Added);
                    d.Need += add; d.Added += add;
                    replan |= add > 0 && d.Need + d.Late + 0.002 > Plan.Delay;
                    d.LateAt = d.More = 0; d.Starved = d.P.Starved;
                }
            }
            if (!replan) return;
            double most = double.MinValue;
            foreach (Dev d in Devs) most = Math.Max(most, d.Need + d.Late);
            Plan.Delay = PlannedDelay = most + Margin;
            GrownAt = Now - T0;
        }

        Dev Make(string name, int rate, int block, double ppm, float lateMs, bool limiter)
        {
            Dev d = new Dev();
            d.Name = name; d.Rate = rate; d.Block = block;
            d.CardRate = rate * (1 + ppm * 1e-6);
            d.Start = T0 + cardNoise.NextDouble() * 0.010;
            d.S = new Speaker(); d.S.LateMs = lateMs; d.S.LimiterOn = limiter;
            d.P = new Player(d.S, Ring, Plan, rate); d.P.Music = true;
            d.Buffer = new float[block * 2];
            d.Out = new float[rate * 125];
            d.Sent = 2 * block;                                     // two blocks of silence are queued at the start
            d.Blocks.Add(new Used()); d.Blocks.Add(new Used());
            d.Wake = d.PlayTime(block) + cardNoise.NextDouble() * 0.001;
            return d;
        }

        public void At(double seconds, Action what) { actions.Add(new KeyValuePair<double, Action>(T0 + seconds, what)); }

        // A thread wakes 0..2 ms late, rarely 6 ms.
        double NextPacketWake()
        {
            double late = writerNoise.NextDouble() < 0.005 ? 0.006 : writerNoise.NextDouble() * 0.002;
            return T0 + (packets + 1) * Packet / WriterRate + late;
        }

        void WritePacket()
        {
            double ideal = T0 + (packets + 1) * Packet / WriterRate;
            foreach (double g in GapTimes)
                if (ideal >= T0 + g && ideal < T0 + g + GapLength) { packets++; writerWake = NextPacketWake(); return; }
            // While nothing plays, and when packets return, the ring is kept in step the way Source does it.
            double behind = Ring.FrameAt(Now) - Ring.Written;
            if (ideal >= T0 + PauseAt && ideal < T0 + PauseAt + PauseLength)
            {
                if (!Ring.Idle && behind > Source / 25) { Ring.Idle = true; StarvedAtIdle = Devs[0].P.Starved + Devs[1].P.Starved + Devs[2].P.Starved; }
                behind -= Ring.IdleGap * Source;
                if (Ring.Idle && behind >= 1) Ring.Write(null, (int)behind);
                packets++; writerWake = NextPacketWake(); return;
            }
            bool paused = ideal >= T0 + PauseAt;
            if (paused && behind - Packet >= (Ring.Idle ? 1 : Source / 25)) Ring.Write(null, (int)(behind - Packet));
            long missing = paused ? 0 : packets * Packet - Ring.Written;
            if (missing > 0)
            {
                GapFrames.Add(Ring.Written);
                float[] held = new float[missing * 2];
                if (LateAudio) for (int i = 0; i < missing; i++) held[2 * i] = held[2 * i + 1] = (float)source(Ring.Written + i);
                fixed (float* p = held) Ring.Write(p, (int)missing);
            }
            long first = packets * Packet;                           // the sound follows real time, whatever the ring counts
            for (int i = 0; i < Packet; i++) packet[2 * i] = packet[2 * i + 1] = (float)source(first + i);
            fixed (float* p = packet) Ring.Write(p, Packet);
            Ring.Stamp(Now);
            if (Ring.Idle) LateBack = Now - ideal;
            Ring.Idle = false;
            packets++;
            writerWake = NextPacketWake();
        }

        void FillOne(Dev d)
        {
            double played = (Now - d.Start) * d.CardRate;
            double seen = Now - played / d.Rate + (cardNoise.NextDouble() * 2 - 1) * 0.0003;
            d.Reads++;
            d.Zero += (seen - d.Zero) * Math.Max(1.0 / d.Reads, 0.005);
            Used u = new Used();
            u.Late = d.S.LateMs / 1000.0; u.Delay = Plan.Delay; u.Nudge = d.S.NudgeMs / 1000.0;
            d.Blocks.Add(u);
            fixed (float* p = d.Buffer) d.P.Fill(p, d.Block, d.Zero + d.Sent / (double)d.Rate);
            for (int i = 0; i < d.Block; i++) d.Out[d.Sent + i] = d.Buffer[2 * i];
            d.Sent += d.Block;
            d.Wake = d.PlayTime(d.Sent - d.Block) + cardNoise.NextDouble() * 0.001;
        }

        public Sim Run(double seconds)
        {
            actions.Sort((a, b) => a.Key.CompareTo(b.Key));
            int next = 0;
            while (true)
            {
                Dev dev = null;
                double t = writerWake;
                foreach (Dev d in Devs) if (d.Wake < t) { t = d.Wake; dev = d; }
                if (next < actions.Count && actions[next].Key <= t) { Now = actions[next].Key; actions[next++].Value(); continue; }
                if (t > T0 + seconds) return this;
                Now = t;
                if (dev == null) WritePacket(); else FillOne(dev);
            }
        }

        public void Dispose() { foreach (Dev d in Devs) d.P.Dispose(); Ring.Dispose(); }
    }

    // Where the burst is, in samples with a fraction: best match near 'around', +-40 ms.
    static double FindBurst(float[] x, int rate, double around, out double height)
    {
        int half = rate / 1000, reach = rate / 25, mid = (int)Math.Round(around);
        double[] h = new double[2 * half + 1], c = new double[2 * reach + 1];
        double norm = 0;
        for (int m = -half; m <= half; m++) { h[m + half] = Burst(m / (double)rate); norm += h[m + half] * h[m + half]; }
        int top = 0;
        for (int s = -reach; s <= reach; s++)
        {
            double sum = 0;
            for (int m = -half; m <= half; m++) sum += x[mid + s + m] * h[m + half];
            c[s + reach] = sum / norm;
            if (c[s + reach] > c[top]) top = s + reach;
        }
        height = c[top];
        double frac = 0;
        if (top > 0 && top < 2 * reach)
        {
            double bend = c[top - 1] - 2 * c[top] + c[top + 1];
            if (bend < 0) frac = 0.5 * (c[top - 1] - c[top + 1]) / bend;
        }
        return mid + top - reach + frac;
    }

    sealed class Heard { public int Count, Missing; public double Spread, Error; }

    // Every burst expected to be heard between 'from' and 'to' (seconds after the start): how far from arrival + Delay
    // (+ nudge) each speaker is, and how far the speakers are apart.
    static void Align(Sim sim, double from, double to, Heard h)
    {
        for (int k = 0; ; k++)
        {
            long frame = FirstBurst + (long)k * BurstEvery;
            double arrived = T0 + frame / WriterRate;
            if (arrived + sim.PlannedDelay > T0 + to + 0.1) break;
            bool silenced = false;
            foreach (long g in sim.GapFrames) if (frame > g - 200 && frame < g + Sim.GapLength * Source + 200) silenced = true;
            if (silenced) continue;
            double low = double.MaxValue, high = double.MinValue;
            bool counted = false;
            foreach (Dev d in sim.Devs)
            {
                // guess from the newest settings, then use those of the block the guess falls in
                Used u = d.Blocks[d.Blocks.Count - 1];
                double j = 0;
                for (int pass = 0; pass < 2; pass++)
                {
                    j = d.IndexAt(arrived + u.Delay + u.Nudge - u.Late) + d.P.Limit.DelayFrames;
                    int block = (int)(j / d.Block);
                    if (block < 0 || block >= d.Blocks.Count) break;
                    u = d.Blocks[block];
                }
                double expected = arrived + u.Delay + u.Nudge;
                if (expected < T0 + from || expected >= T0 + to || j + d.Rate / 10 >= d.Sent) continue;
                double height, at = FindBurst(d.Out, d.Rate, j, out height);
                double error = d.PlayTime(at - d.P.Limit.DelayFrames) + u.Late - expected;
                if (height < 0.5 * Amp) { h.Missing++; continue; }
                h.Error = Math.Max(h.Error, Math.Abs(error));
                low = Math.Min(low, error); high = Math.Max(high, error);
                counted = true;
            }
            if (!counted) continue;
            h.Count++;
            h.Spread = Math.Max(h.Spread, high - low);
        }
    }

    static bool Good(Heard h) { return h.Count > 0 && h.Missing == 0 && h.Spread <= 0.001 && h.Error <= 0.003; }

    static string Say(Heard h)
    {
        return h.Count + " clicks, speakers apart at most " + F(h.Spread * 1000) + " ms (limit 1), off arrival + Delay at most " +
            F(h.Error * 1000) + " ms (limit 3), " + h.Missing + " not found";
    }

    // Biggest sample-to-sample step from 'from' seconds to the end, and where.
    static double Step(Dev d, double from, out double when)
    {
        double worst = 0;
        when = 0;
        for (int j = (int)d.IndexAt(T0 + from); j < d.Sent; j++)
        {
            double step = Math.Abs(d.Out[j] - d.Out[j - 1]);
            if (step > worst) { worst = step; when = d.PlayTime(j) - T0; }
        }
        return worst;
    }

    static double SineStep(double hz, int rate) { return Amp * 2 * Math.Sin(Math.PI * hz / rate); }

    static void Alignment()
    {
        // 120 s: the Bluetooth card drifts through almost every phase against the writer's packets.
        using (Sim sim = new Sim(Clicks, true, 1).Grows())
        {
            Dev[] d = sim.Devs;
            int[] early = new int[3];
            sim.At(60, delegate { for (int i = 0; i < 3; i++) early[i] = d[i].P.Starved; });
            sim.Run(120);
            Console.WriteLine("      need ms: " + D(sim.Needs[0] * 1000) + " / " + D(sim.Needs[1] * 1000) + " / " + D(sim.Needs[2] * 1000) +
                ", Delay " + D(sim.PlannedDelay * 1000) + " ms");
            Heard h = new Heard();
            Align(sim, 15, 119, h);
            Check(Good(h), "1 alignment 15..119 s: " + Say(h));
            Check(d[0].P.Starved <= 3 && d[1].P.Starved <= 3 && d[2].P.Starved <= 3, "2a starved blocks in 120 s (limit 3 each): " +
                d[0].P.Starved + " / " + d[1].P.Starved + " / " + d[2].P.Starved + ", last growth of the delay at " + D(sim.GrownAt) + " s");
            int[] last = { d[0].P.Starved - early[0], d[1].P.Starved - early[1], d[2].P.Starved - early[2] };
            Check(last[0] + last[1] + last[2] == 0, "2a starved blocks in the last 60 s: " + last[0] + " / " + last[1] + " / " + last[2]);
        }
    }

    static void Continuity()
    {
        using (Sim sim = new Sim(Sine(997), true, 1).Grows().Run(120))
        {
            double from = Math.Max(15, sim.GrownAt + 0.1);
            foreach (Dev d in sim.Devs)
            {
                // A clean sine obeys x[j] = 2 cos(w) x[j-1] - x[j-2]; a slip of a hundredth of a sample shows.
                double two = 2 * Math.Cos(2 * Math.PI * 997 / d.Rate), residue = 0, when, step = Step(d, from, out when);
                for (int j = (int)d.IndexAt(T0 + from); j < d.Sent; j++)
                    residue = Math.Max(residue, Math.Abs(d.Out[j] - two * d.Out[j - 1] + d.Out[j - 2]));
                double limit = SineStep(997, d.Rate) * 1.002 + 0.0005;
                Check(from < 110 && step <= limit && residue <= 0.001, "2b steady 997 Hz " + d.Name + " from " + D(from) + " s: biggest step " + step.ToString("0.00000") +
                    " (limit " + limit.ToString("0.00000") + "), break in the curve " + residue.ToString("0.000000") + " (limit 0.001)");
            }
        }
    }

    // Fits a*cos + b*sin + c, with the frequency, to n samples. Returns what is left over against the sine, in dB.
    static double Fit(float[] x, int from, int n, double w, out double amplitude)
    {
        double a = 0, b = 0, c = 0;
        for (int pass = 0; pass < 6; pass++)
        {
            int size = pass == 0 ? 3 : 4;                  // the first pass only finds a and b, to steer the frequency
            double[,] m = new double[size, size + 1];
            double[] v = new double[4];
            for (int i = 0; i < n; i++)
            {
                double t = i - n / 2, co = Math.Cos(w * t), si = Math.Sin(w * t);
                v[0] = co; v[1] = si; v[2] = 1; v[3] = t / n * (b * co - a * si);
                for (int r = 0; r < size; r++)
                {
                    for (int k = 0; k < size; k++) m[r, k] += v[r] * v[k];
                    m[r, size] += v[r] * x[from + i];
                }
            }
            for (int k = 0; k < size; k++)
                for (int r = 0; r < size; r++)
                {
                    if (r == k) continue;
                    double q = m[r, k] / m[k, k];
                    for (int j = k; j <= size; j++) m[r, j] -= q * m[k, j];
                }
            a = m[0, size] / m[0, 0]; b = m[1, size] / m[1, 1]; c = m[2, size] / m[2, 2];
            if (size == 4) w += m[3, size] / m[3, 3] / n;
        }
        double rest = 0;
        for (int i = 0; i < n; i++)
        {
            double t = i - n / 2, e = x[from + i] - a * Math.Cos(w * t) - b * Math.Sin(w * t) - c;
            rest += e * e;
        }
        amplitude = Math.Sqrt(a * a + b * b);
        return 10 * Math.Log10(rest / n / (amplitude * amplitude / 2) + 1e-30);
    }

    static void Quality()
    {
        using (Sim sim = new Sim(Sine(997), false, 1).Grows().Run(40))
            for (int s = 0; s < 2; s++)
            {
                Dev d = sim.Devs[s];
                const int n = 2048;
                double worst = -300, power = 0, amplitude;
                int windows = 0;
                double from = Math.Max(15, sim.GrownAt + 0.1);
                for (int at = (int)d.IndexAt(T0 + from); at + n <= d.Sent; at += n, windows++)
                {
                    double db = Fit(d.Out, at, n, 2 * Math.PI * 997 * (WriterRate / Source) / d.CardRate, out amplitude);
                    worst = Math.Max(worst, db);
                    power += Math.Pow(10, db / 10);
                }
                Check(windows >= 100 && worst < -80, "3a 997 Hz 48000 -> " + d.Rate + " from " + D(from) + " s: distortion + noise worst " + D(worst) + " dB, average " +
                    D(10 * Math.Log10(power / windows)) + " dB (limit -80, " + windows + " windows of " + n + ")");
            }

        string[] lines = { "", "" };
        bool[] ok = { true, true };
        foreach (double hz in new double[] { 100, 1000, 10000, 16000 })
            using (Sim sim = new Sim(Sine(hz), false, 1).Run(5))
                for (int s = 0; s < 2; s++)
                {
                    Dev d = sim.Devs[s];
                    double amplitude;
                    Fit(d.Out, (int)d.IndexAt(T0 + 3), 16384, 2 * Math.PI * hz / d.Rate, out amplitude);
                    double db = 20 * Math.Log10(amplitude / Amp);
                    ok[s] &= Math.Abs(db) <= 0.5;
                    lines[s] += "  " + hz + " Hz " + db.ToString("+0.000;-0.000") + " dB";
                }
        for (int s = 0; s < 2; s++) Check(ok[s], "3b level 48000 -> " + (s == 0 ? 44100 : 48000) + " (limit 0.5):" + lines[s]);
    }

    // Delay + 20 ms at 20 s, USB LateMs + 15 at 30 s, HDMI nudge +30 at 40 s, Bluetooth nudge +25 at 50 s.
    static Sim Changes(Func<long, double> signal)
    {
        Sim sim = new Sim(signal, true, 1);
        sim.At(20, delegate { sim.Plan.Delay = sim.PlannedDelay + 0.020; });
        sim.At(30, delegate { sim.Devs[1].S.LateMs += 15; });
        sim.At(40, delegate { sim.Devs[2].S.NudgeMs = 30; });
        sim.At(50, delegate { sim.Devs[0].S.NudgeMs = 25; });
        return sim.Run(60);
    }

    static void ChangedSettings()
    {
        using (Sim sim = Changes(Clicks))
        {
            string[] names = { "Delay + 20 ms", "LateMs + 15", "NudgeMs +30", "NudgeMs +25 (Bluetooth)" };
            for (int c = 0; c < 4; c++)
            {
                Heard h = new Heard();
                Align(sim, 21 + 10 * c, 30 + 10 * c, h);
                Check(Good(h), "4a " + names[c] + ", from 1 s after: " + Say(h));
            }
        }
        // 1025 Hz: every change is a good part of a cycle off a whole number, so a hard cut would show.
        // A blend of two sines can step at most one sine step plus their difference shared over the blend.
        using (Sim sim = Changes(Sine(1025)))
            foreach (Dev d in sim.Devs)
            {
                double when, step = Step(d, 15, out when), limit = SineStep(1025, d.Rate) + 2 * Amp / Blend + 0.001;
                Check(step <= limit, "4b changes, " + d.Name + ": biggest step " + F(step) + " at " + D(when) +
                    " s (limit " + F(limit) + " = sine + 2 x " + Amp + " / " + Blend + " blend)");
            }
    }

    static Sim Gaps(Func<long, double> signal, bool lateAudio)
    {
        Sim sim = new Sim(signal, true, 1);
        sim.LateAudio = lateAudio;
        for (int g = 0; g < 8; g++) sim.GapTimes.Add(20 + 10.0037 * g);
        return sim.Run(100);
    }

    static void WriterGap()
    {
        // 200 Hz: a zero crossing where each silent stretch starts and ends, and low enough that this edge itself stays
        // inside the limit, so only the player can click.
        using (Sim sim = Gaps(Sine(200), false))
        {
            foreach (Dev d in sim.Devs)
            {
                // quiet: the longest run under -54 dB around each gap
                double shortest = double.MaxValue;
                foreach (double g in sim.GapTimes)
                {
                    int run = 0, longest = 0;
                    for (int j = (int)d.IndexAt(T0 + g); j < (int)d.IndexAt(T0 + g + 0.6); j++)
                    {
                        run = Math.Abs(d.Out[j]) < 0.001 ? run + 1 : 0;
                        longest = Math.Max(longest, run);
                    }
                    shortest = Math.Min(shortest, longest * 1000.0 / d.Rate);
                }
                double when, step = Step(d, 15, out when), limit = SineStep(200, d.Rate) + Amp / Blend + 0.001;
                Check(shortest > 20 && step <= limit, "5a gap, " + d.Name + ": quiet for at least " + D(shortest) +
                    " ms, biggest step " + F(step) + " at " + F(when) + " s (limit " + F(limit) + " = sine + fade)");
            }
            Check(sim.Devs[0].P.Starved >= sim.GapTimes.Count, "5b starved blocks in 8 gaps: " + sim.Devs[0].P.Starved + " / " +
                sim.Devs[1].P.Starved + " / " + sim.Devs[2].P.Starved + " (Bluetooth has the least in hand)");
        }
        using (Sim sim = Gaps(Clicks, false))
        {
            Heard h = new Heard();
            for (int g = 0; g < sim.GapTimes.Count; g++)
                Align(sim, sim.GapTimes[g] + Sim.GapLength + 5, g + 1 < sim.GapTimes.Count ? sim.GapTimes[g + 1] : 99, h);
            Check(Good(h), "5c from 5 s after each gap: " + Say(h));
        }
        // The same stalls, but the frames then arrive with sound in them: the player's own fade back in is all there is.
        using (Sim sim = Gaps(Sine(200), true))
        {
            Dev d = sim.Devs[0];
            double when, step = Step(d, 15, out when), limit = SineStep(200, d.Rate) + Amp / Blend + 0.001;
            Check(step <= limit, "5d late sound, " + d.Name + ": biggest step " + F(step) + " at " + F(when) + " s (limit " + F(limit) + ")");
        }
    }

    // The PC stops playing for 2 s at 16 s; packets then return.
    static void Pause()
    {
        using (Sim sim = new Sim(Clicks, true, 1))
        {
            double[] live = new double[3], idle = new double[3];
            int before = 0;
            sim.PauseAt = 16;
            sim.At(14, delegate { foreach (Dev d in sim.Devs) d.P.TakeNeed(); });
            sim.At(16, delegate
            {
                for (int i = 0; i < 3; i++) { live[i] = sim.Devs[i].P.TakeNeed(); before += sim.Devs[i].P.Starved; }
            });
            sim.At(16.2, delegate { foreach (Dev d in sim.Devs) d.P.TakeNeed(); });
            sim.At(18, delegate { for (int i = 0; i < 3; i++) idle[i] = sim.Devs[i].P.TakeNeed(); });
            sim.Run(22);
            int end = sim.Devs[0].P.Starved + sim.Devs[1].P.Starved + sim.Devs[2].P.Starved;
            Check(sim.StarvedAtIdle >= 0 && end == sim.StarvedAtIdle, "8a starved blocks: " + before + " before the pause, " +
                sim.StarvedAtIdle + " when Idle was set, " + end + " at the end (must not rise after Idle)");
            bool near = true;
            string needs = "";
            for (int i = 0; i < 3; i++)
            {
                near &= Math.Abs(idle[i] - live[i]) <= 0.012;
                needs += "  " + sim.Devs[i].Name + " " + D(live[i] * 1000) + " / " + D(idle[i] * 1000);
            }
            Check(near, "8b need in ms, live / idle (within 12):" + needs);
            Heard h = new Heard();
            double back = 18 + sim.PlannedDelay;
            Align(sim, back, back + 3, h);
            // The ring can only date the first packet back by when it came, so its lateness shows on every speaker alike.
            Check(h.Count > 0 && h.Missing == 0 && h.Spread <= 0.0005 && h.Error <= sim.LateBack + 0.0005, "8c first " + h.Count +
                " clicks after the pause: speakers apart " + F(h.Spread * 1000) + " ms (limit 0.5), off arrival + Delay at most " +
                F(h.Error * 1000) + " ms (limit 0.5 + " + F(sim.LateBack * 1000) + " the first packet back was late), " + h.Missing + " not found");
        }
    }

    static void TestSoundPlays()
    {
        const int rate = 44100, block = 441, length = 48000, click1 = 200, click2 = 47000;
        double ratio = rate / (double)Source;
        float[] sound = new float[length * 2], music = new float[Source * 2 * 2], buffer = new float[block * 2];
        for (int i = 0; i < length; i++)
        {
            double v = 0.5 * Burst((i - click1) / (double)Source) + 0.5 * Burst((i - click2) / (double)Source);
            if (i >= 4800 && i < 43200) v += 0.2 * Math.Sin(2 * Math.PI * 1000 * i / Source);
            sound[2 * i] = sound[2 * i + 1] = (float)v;
        }
        Random random = new Random(7);
        for (int i = 0; i < music.Length; i++) music[i] = (float)(random.NextDouble() - 0.5);

        using (Ring ring = new Ring(Source))
        using (Ring own = new Ring(Source))
        {
            fixed (float* p = sound) own.Write(p, length);
            fixed (float* p = music) ring.Write(p, music.Length / 2);
            ring.StartAt(T0 + 2);
            Speaker s = new Speaker();
            s.Eq = new float[] { 12, 12, 12, 12, 12, 12, 12, 12, 12, 12 };
            Plan plan = new Plan();
            plan.Delay = 0.35;
            using (Player player = new Player(s, ring, plan, rate))
            {
                float[] o = new float[block * 400];
                TestSound test = new TestSound(own);
                double asked = double.NaN, began = 0;
                for (int b = 0; b < 400; b++)
                {
                    double playAt = T0 + 1 + b * block / (double)rate;
                    if (b == 5) { asked = test.StartedAt; player.Test = test; began = playAt; }
                    fixed (float* p = buffer) player.Fill(p, block, playAt);
                    for (int i = 0; i < block; i++) o[b * block + i] = buffer[2 * i];
                }
                int start = 5 * block, look = player.Limit.DelayFrames, end = start + (int)Math.Ceiling(length * ratio) + look + 20;
                double h1, h2, amplitude;
                double at1 = FindBurst(o, rate, start + look + click1 * ratio, out h1);
                double at2 = FindBurst(o, rate, start + look + click2 * ratio, out h2);
                double first = at1 - start - look, apart = at2 - at1;
                bool quiet = true;
                for (int i = 0; i < o.Length; i++) if ((i < start || i >= end) && o[i] != 0) quiet = false;
                Fit(o, start + rate / 5, 16384, 2 * Math.PI * 1000 / rate, out amplitude);
                double level = 20 * Math.Log10(amplitude / 0.2);
                Check(double.IsNaN(asked) && test.StartedAt == began, "6a test sound StartedAt = playAt of its first block, off by " +
                    ((test.StartedAt - began) * 1000).ToString("0.000000") + " ms");
                Check(Math.Abs(first - click1 * ratio) < 0.5 && Math.Abs(apart - (click2 - click1) * ratio) < 1 && quiet,
                    "6b plays once, from frame 0: first click at " + D(first) + " (want " + D(click1 * ratio) + "), clicks " +
                    D(apart) + " apart (want " + D((click2 - click1) * ratio) + " at 44100), silent before and after: " + quiet);
                Check(Math.Abs(level) <= 0.5, "6c not through the +12 dB equalizer, music off: level " + level.ToString("+0.000;-0.000") +
                    " dB (limit 0.5)");
            }
        }
    }

    static void Speed()
    {
        const int block = 441, seconds = 60;
        float[] packet = new float[Packet * 2], buffer = new float[block * 2];
        Random random = new Random(3);
        using (Ring ring = new Ring(Source))
        {
            Speaker s = new Speaker();
            s.Eq = new float[] { 6, -6, 5, -5, 4, -4, 6, -6, 5, -5 };
            Plan plan = new Plan();
            plan.Delay = 0.1;
            ring.StartAt(T0);
            using (Player player = new Player(s, ring, plan, 44100))
            {
                player.Music = true;
                Stopwatch watch = new Stopwatch();
                for (int b = 0; b < seconds * 100; b++)
                {
                    for (int i = 0; i < packet.Length; i++) packet[i] = (float)(random.NextDouble() * 1.2 - 0.6);
                    fixed (float* p = packet) ring.Write(p, Packet);
                    ring.Stamp(T0 + (b + 1) * 0.01);
                    fixed (float* p = buffer)
                    {
                        watch.Start();
                        player.Fill(p, block, T0 + (b + 2) * 0.01);
                        watch.Stop();
                    }
                }
                double percent = watch.Elapsed.TotalSeconds / seconds * 100;
                Check(percent < 5 && player.Starved == 0, "7 one speaker, 60 s of resample + 10 bands + limiter: " +
                    percent.ToString("0.00") + " % of one core (limit 5), starved " + player.Starved);
            }
        }
    }

    // Which speaker the programs play straight into. No devices: only the choice itself.
    static void Direct()
    {
        Speaker slick = Set("Sound Slick", SpeakerKind.Bluetooth, 246), tv = Set("SONY TV", SpeakerKind.Screen, 156), ifi = Set("iFi", SpeakerKind.Wired, 5);
        List<Speaker> his = new List<Speaker> { ifi, slick, tv };
        Func<Speaker, double> need = delegate { return 0.040; };
        Predicate<Speaker> no = delegate { return false; };
        Check(Engine.Choose("", false, his, need, no) == slick, "9a his three speakers: straight into the slowest");
        Check(Engine.Choose("", true, his, need, no) == null, "9b not while a test runs");
        Check(Engine.Choose("some output", false, his, need, no) == null, "9c not with one output as the source");
        tv.Eq = new float[] { 0, 0, 3, 0, 0, 0, 0, 0, 0, 0 };
        Check(Engine.Choose("", false, his, need, no) == slick, "9d an equalizer on a faster one is fine");
        slick.Eq = tv.Eq;
        Check(Engine.Choose("", false, his, need, no) == null, "9e not when the slowest needs its equalizer");
        Check(Engine.Choose("", false, his, need, delegate(Speaker s) { return s == slick; }) == slick, "9n but then too, when our add-on inside Windows does it there");
        Check(Engine.Choose("", false, his, need, delegate(Speaker s) { return s != slick; }) == null, "9o an add-on on the others does not help");
        slick.Eq = new float[10];
        Check(Engine.Choose("", false, new List<Speaker> { ifi }, need, no) == ifi, "9f one speaker alone, also a fast one");
        ifi.Kind = SpeakerKind.Virtual;
        Check(Engine.Choose("", false, new List<Speaker> { ifi }, need, no) == null, "9g not into a virtual output");
        Check(Engine.Choose("", false, new List<Speaker>(), need, no) == null, "9h none ticked");
        // 246 + 18.5 to the room; 40 of its own and 10 to spare: up to 214.5 ms late can keep up.
        tv.LateMs = 214;
        Check(Engine.Choose("", false, his, need, no) == slick, "9i a follower that is just fast enough");
        tv.LateMs = 215;
        Check(Engine.Choose("", false, his, need, no) == null, "9j not when a follower would come late");
        tv.LateMs = 156;
        Check(Engine.Choose("", false, his, delegate(Speaker s) { return s == tv ? 0.100 : 0.040; }, no) == null, "9k not when a follower turned out to need more");
        slick.NudgeMs = 40;
        Check(Engine.Choose("", false, his, need, no) == slick, "9l slowest nudged later: the others can go earlier instead");
        slick.NudgeMs = 60;
        Check(Engine.Choose("", false, his, need, no) == null, "9m nudged later than they can make up for");
    }

    static void Elsewhere()
    {
        List<KeyValuePair<string, uint>> on = new List<KeyValuePair<string, uint>>();
        on.Add(new KeyValuePair<string, uint>("slick", 11));
        on.Add(new KeyValuePair<string, uint>("tv", 12)); on.Add(new KeyValuePair<string, uint>("slick", 12));
        Check(Engine.Elsewhere(on, "slick").Count == 0, "11a a program that listens to every output is not one that plays elsewhere");
        on.Add(new KeyValuePair<string, uint>("tv", 13));
        on.Add(new KeyValuePair<string, uint>("tv", 14)); on.Add(new KeyValuePair<string, uint>("tv", 0));
        Check(string.Join(" ", Engine.Elsewhere(on, "slick")) == "13 14", "11b all that sound only on another output are, without Windows' own dings");
    }

    // The Windows output from Play to after Stop, on a PC that is only a list and a name.
    static void WindowsOutput()
    {
        List<string> there = new List<string> { "ifi", "slick", "tv", "other" };
        string now = "ifi";
        Func<int, string> windows = delegate(int role) { return now; };
        Predicate<string> here = there.Contains;
        Func<string, int, bool> set = delegate(string id, int role) { now = id; return true; };
        List<string> told = new List<string>();
        Action<string[]> volume = delegate(string[] a) { told.Add(a[0] + " " + a[1]); a[1] = a[2] = ""; };

        QuietApps.Taken l = new QuietApps.Taken();
        l.Take("slick", windows, here); now = "slick";
        l.Return(windows, here, set, volume);
        Check(now == "ifi" && l.Outputs.Count == 0, "12a Play took it, Stop: as before");

        l.Take("slick", windows, here); now = "other";
        l.Return(windows, here, set, volume);
        Check(now == "other" && l.Outputs.Count == 0, "12b his own choice while playing stays");

        now = "ifi"; l.Take("slick", windows, here);
        there.Remove("slick"); now = "tv";                          // Windows takes another
        l.Return(windows, here, set, volume);
        Check(now == "ifi" && l.Outputs.Count == 1, "12c ours is gone at Stop: as before Play, and still on the list");
        now = "other";
        for (int i = 0; i < 3; i++) l.Return(windows, here, set, volume);
        Check(now == "other", "12d what he chooses after that stays, however often we look");
        there.Add("slick"); now = "slick";                          // it returns, and Windows goes over to it
        l.Return(windows, here, set, volume);
        Check(now == "other" && l.Outputs.Count == 0, "12e it returns: back to his choice, and the list is empty");

        now = "slick"; l.Take("slick", windows, here);
        there.Remove("slick"); now = "tv"; l.Take("tv", windows, here);
        l.Return(windows, here, set, volume);
        bool waits = l.Outputs.Count == 2;
        there.Add("slick"); l.Return(windows, here, set, volume);
        Check(waits && now == "slick" && l.Outputs.Count == 0, "12f the one from before Play is gone at Stop: it is waited for");

        now = "ifi"; string[] own = l.Take("tv", windows, here); own[1] = "0.3"; own[2] = "0"; now = "tv";
        there.Remove("tv"); now = "other";
        l.Return(windows, here, set, volume);
        now = "slick"; l.Take("slick", windows, here);
        Check(l.Before[0] == "slick" && l.Outputs.Count == 2 && told.Count == 0, "12g Play again after his own choice: that one is noted, and the volume of the lost one is not forgotten");
        there.Add("tv"); l.Return(windows, here, set, volume);
        Check(string.Join(",", told) == "tv 0.3" && l.Outputs.Count == 0, "12h it returns: its volume too, once");
    }

    // A Windows volume that only notes what it was told.
    sealed class Dial : IAudioEndpointVolume
    {
        public float At; public int Mute; public uint Own; public float Loudest;
        public int SetMasterVolumeLevelScalar(float v, IntPtr c) { At = v; if (Mute == 0) Loudest = Math.Max(Loudest, v); return 0; }
        public int GetMasterVolumeLevelScalar(out float v) { v = At; return 0; }
        public int SetMute(int m, IntPtr c) { Mute = m; if (m == 0) Loudest = Math.Max(Loudest, At); return 0; }
        public int GetMute(out int m) { m = Mute; return 0; }
        public int QueryHardwareSupport(out uint m) { m = Own; return 0; }
        public int RegisterControlChangeNotify(IntPtr n) { return 0; }
        public int UnregisterControlChangeNotify(IntPtr n) { return 0; }
        public int GetChannelCount(out uint n) { n = 2; return 0; }
        public int SetMasterVolumeLevel(float db, IntPtr c) { return 0; }
        public int GetMasterVolumeLevel(out float db) { db = 0; return 0; }
        public int SetChannelVolumeLevel(uint ch, float db, IntPtr c) { return 0; }
        public int SetChannelVolumeLevelScalar(uint ch, float v, IntPtr c) { return 0; }
        public int GetChannelVolumeLevel(uint ch, out float db) { db = 0; return 0; }
        public int GetChannelVolumeLevelScalar(uint ch, out float v) { v = 0; return 0; }
        public int GetVolumeStepInfo(out uint s, out uint c) { s = c = 0; return 0; }
        public int VolumeStepUp(IntPtr c) { return 0; }
        public int VolumeStepDown(IntPtr c) { return 0; }
        public int GetVolumeRange(out float a, out float b, out float c) { a = b = c = 0; return 0; }
    }

    // A speaker drops out, comes back as loud as it can and says so. How loud is it then?
    static void ComesBack()
    {
        const BindingFlags any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        foreach (uint own in new uint[] { 3, 2 })
            foreach (float was in new[] { 0.3f, 0f })
            {
                Engine e = (Engine)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Engine));
                foreach (string f in new[] { "volumes", "loud", "radios" }) { FieldInfo i = typeof(Engine).GetField(f, any); i.SetValue(e, Activator.CreateInstance(i.FieldType)); }
                e.Playing = true;
                Action<Dial> found = delegate(Dial d)
                {
                    Volume v = (Volume)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Volume));
                    typeof(Volume).GetField("v", any).SetValue(v, d); typeof(Volume).GetField("own", any).SetValue(v, d.Own);
                    v.Poll();
                    typeof(Engine).GetMethod("Found", any).Invoke(e, new object[] { "x", v });
                };
                Action gone = delegate { typeof(Engine).GetMethod("Forget", any, null, new[] { typeof(string) }, null).Invoke(e, new object[] { "x" }); };
                string which = (own == 3 ? "a speaker with its own volume" : "a TV") + (was == 0 ? ", muted at 0.8" : " at 0.3");
                Dial first = new Dial { At = was == 0 ? 0.8f : was, Mute = was == 0 ? 1 : 0, Own = own }, second = new Dial { At = 1, Own = own }, third = new Dial { At = 1, Own = own };
                found(first); gone(); found(second);
                bool right = second.At == was && second.Loudest <= was + 0.001f;
                // Before its stream runs it drops out again, and has just told Windows it is at full volume.
                second.At = 1; second.Mute = 0;
                ((System.Collections.Concurrent.ConcurrentDictionary<string, Volume>)typeof(Engine).GetField("volumes", any).GetValue(e))["x"].Poll();
                gone(); found(third);
                Check(right && third.At == was && third.Loudest <= was + 0.001f && (third.Mute != 0) == (was == 0), "13 " + which + " drops out twice: comes back at " + third.At.ToString("0.00") + (third.Mute != 0 ? ", muted" : ""));
            }
    }

    // Taken away by us for a new connection it comes back exactly as loud as it was, also if it says it is softer; and at his new volume if he set one.
    static void ComesBackToUs()
    {
        const BindingFlags any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        Func<Type, object> bare = System.Runtime.Serialization.FormatterServices.GetUninitializedObject;
        foreach (string then in new[] { "0.24", "0.10 by him", "muted", "0.19 much later" })
        {
            Engine e = (Engine)bare(typeof(Engine));
            foreach (string f in new[] { "volumes", "loud", "radios", "lines" }) { FieldInfo i = typeof(Engine).GetField(f, any); i.SetValue(e, Activator.CreateInstance(i.FieldType)); }
            typeof(Engine).GetField("wake", any).SetValue(e, new System.Threading.AutoResetEvent(false));
            e.Playing = true;
            Speaker s = new Speaker { Id = "x", Name = "x", Kind = SpeakerKind.Bluetooth };
            Func<float, int, Dial> found = delegate(float at, int mute)
            {
                Dial d = new Dial { At = at, Mute = mute, Own = 3 };
                Volume v = (Volume)bare(typeof(Volume));
                typeof(Volume).GetField("v", any).SetValue(v, d); typeof(Volume).GetField("own", any).SetValue(v, d.Own);
                v.Poll();
                typeof(Engine).GetMethod("Found", any).Invoke(e, new object[] { "x", v });
                return d;
            };
            int muted = then == "muted" ? 1 : 0;
            found(0.24f, muted);
            Dial back = null;
            typeof(Engine).GetField("remake", any).SetValue(e, new Func<string, string, string, bool>(delegate
            {
                typeof(Engine).GetMethod("Forget", any, null, new[] { typeof(string) }, null).Invoke(e, new object[] { "x" });
                back = found(muted == 1 ? 0.24f : 0.19f, muted);
                return true;
            }));
            typeof(Engine).GetMethod("Renew", any).Invoke(e, new object[] { s, "test" });
            if (then == "0.10 by him") e.SetVolume(s, 0.1f);
            if (then == "0.19 much later")                    // it was not ticked meanwhile, and he may have turned it down
            {
                object radio = typeof(Engine).GetMethod("RadioOf", any).Invoke(e, new object[] { s });
                radio.GetType().GetField("Last", any).SetValue(radio, Clock.Now() - 60);
            }
            Type line = typeof(Engine).GetNestedType("Line", any);
            object l = Activator.CreateInstance(line, true), o = bare(typeof(Output));
            typeof(Output).GetField("Speaker").SetValue(o, s); line.GetField("Out").SetValue(l, o);
            typeof(Engine).GetMethod("Remind", any).Invoke(e, new[] { "x", l });
            ((System.Collections.Concurrent.ConcurrentDictionary<string, Volume>)typeof(Engine).GetField("volumes", any).GetValue(e))["x"].Poll();
            float want = then == "0.10 by him" ? 0.1f : then == "0.19 much later" ? 0.19f : 0.24f;
            Check(back.At == want && back.Mute == muted && back.Loudest <= 0.241f, "13 a new connection by us at 0.24, then " + then + ": plays at " + back.At.ToString("0.00") + (back.Mute != 0 ? ", muted" : ""));
        }
    }

    // Windows puts 10 ms more between us and the card, and leaves it there.
    static void CardClock()
    {
        Output.Steady at = new Output.Steady();
        Random random = new Random(3);
        double worst = 0, start = 0;
        for (int i = 0; i < 1000; i++)
        {
            double real = i < 500 ? 7 : 7.010, seen = real + (random.NextDouble() - 0.5) * 0.0004 + (i % 97 == 50 ? 0.008 : 0);      // now and then one odd reading
            at.Add(seen);
            if (i > 100 && i < 500) start = Math.Max(start, Math.Abs(at.At - real));
            if (i >= 502) worst = Math.Max(worst, Math.Abs(at.At - real));
        }
        Check(start < 0.0002 && worst < 0.0003, "14 the card's clock jumps 10 ms: off by " + (worst * 1000).ToString("0.00") + " ms at most from the third block on");
    }

    // The equalizer inside Windows is in what we record of the direct speaker. The others get it without: noise through the filters
    // as the add-on does them, then through the capture's undo, must be what it was at every frequency.
    static void CurveUndone()
    {
        const BindingFlags any = BindingFlags.Instance | BindingFlags.NonPublic;
        const int block = 9600, blocks = 40;
        float[] hard = new float[10];
        for (int i = 0; i < 10; i++) hard[i] = i % 2 == 0 ? 12 : -12;
        foreach (int rate in new[] { 44100, 48000 })
        {
            Random random = new Random(1);
            float[] sound = new float[2 * block * blocks];
            for (int i = 0; i < sound.Length; i++) sound[i] = (float)(random.NextDouble() - 0.5) * 0.1f;
            float[] heard = (float[])sound.Clone();
            double[] f = Equalizer.Filters(hard, rate);
            for (int j = 0; j < f.Length; j += 5)
                for (int side = 0; side < 2; side++)
                {
                    double m1 = 0, m2 = 0;
                    for (int i = side; i < heard.Length; i += 2)
                    {
                        double x = heard[i], y = f[j] * x + m1;
                        m1 = f[j + 1] * x - f[j + 3] * y + m2;
                        m2 = f[j + 2] * x - f[j + 4] * y;
                        heard[i] = (float)y;
                    }
                }
            double curve = Farthest(sound, heard, rate, block);
            Source source = (Source)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Source));
            Equalizer undo = new Equalizer(rate);
            typeof(Source).GetField("undo", any).SetValue(source, undo);
            source.Undo(hard);
            fixed (float* p = heard) for (int i = 0; i < blocks; i++) undo.Process(p + 2 * block * i, block);
            double left = Farthest(sound, heard, rate, block);
            source.Undo(null);
            float[] flat = new float[2 * block * blocks];
            fixed (float* p = flat) undo.Process(p, block * blocks);           // the glide, and what still rings
            flat = (float[])sound.Clone();
            fixed (float* p = flat) undo.Process(p, block * blocks);
            bool same = true;
            for (int i = 0; i < flat.Length; i++) same &= flat[i] == sound[i];
            Check(curve > 10 && left < 0.1 && same, "15 " + rate + " Hz: the direct speaker's curve is up to " + D(curve) + " dB in what we record, " + left.ToString("0.0000") +
                " dB after the undo; " + (same ? "untouched" : "NOT untouched") + " without a curve");
        }
    }

    // The largest difference in dB at any third of an octave from 31 Hz to 16 kHz. Not the first block, where the undo glides in.
    static double Farthest(float[] was, float[] now, int rate, int block)
    {
        double most = 0;
        for (int k = 0; k <= 27; k++)
        {
            double turn = 2 * Math.PI * 31.25 * Math.Pow(2, k / 3.0) / rate, power = 0, re = 0, im = 0;
            for (int from = block; from < was.Length / 2; from += block)
            {
                double a = 0, b = 0, c = 0, d = 0;
                for (int i = 0; i < block; i++)
                {
                    double w = 1 - Math.Cos(2 * Math.PI * i / block), cos = w * Math.Cos(turn * i), sin = w * Math.Sin(turn * i);
                    float x = was[2 * (from + i)], y = now[2 * (from + i)];
                    a += x * cos; b += x * sin; c += y * cos; d += y * sin;
                }
                power += a * a + b * b; re += a * c + b * d; im += a * d - b * c;
            }
            most = Math.Max(most, Math.Abs(20 * Math.Log10(Math.Sqrt(re * re + im * im) / power)));
        }
        return most;
    }

    // An add-on file, and what the add-on does with it (CONTRACT.md): nothing until it has seen a beat, then the filters in it.
    sealed class AddOn
    {
        public readonly Speaker S;
        readonly System.IO.MemoryMappedFiles.MemoryMappedFile map;
        readonly System.IO.MemoryMappedFiles.MemoryMappedViewAccessor view;
        double[] memory; uint beat; bool started, moved;

        public AddOn(string folder, string name, float late, float[] curve)
        {
            Guid id = Guid.NewGuid();
            S = Set(name, SpeakerKind.Bluetooth, late);
            S.Id = "{0.0.0.00000000}." + id.ToString("B"); S.Eq = curve;
            byte[] b = new byte[1024];
            BitConverter.GetBytes(0x51455352).CopyTo(b, 0); b[4] = 1;
            string file = System.IO.Path.Combine(folder, "eq-" + id.ToString("B") + ".bin");
            System.IO.File.WriteAllBytes(file, b);
            map = System.IO.MemoryMappedFiles.MemoryMappedFile.CreateFromFile(new System.IO.FileStream(file, System.IO.FileMode.Open, System.IO.FileAccess.ReadWrite,
                System.IO.FileShare.ReadWrite | System.IO.FileShare.Delete), null, 0, System.IO.MemoryMappedFiles.MemoryMappedFileAccess.ReadWrite, null, System.IO.HandleInheritability.None, false);
            view = map.CreateViewAccessor(0, 1024);
        }

        // Windows loads it anew each time the speaker comes.
        public void Comes() { memory = new double[40]; started = moved = false; }

        // One block through it. False: untouched.
        public bool Block(float* p, int frames)
        {
            if (!started) { beat = view.ReadUInt32(12); started = true; }        // as RaveEq.cpp: the first one read is only the starting point
            moved |= view.ReadUInt32(12) != beat;
            bool on = moved && view.ReadUInt32(16) == 1;
            if (on) Filter(view, memory, p, frames);
            view.Write(524, on ? 1u : 0u);
            view.Write(512, view.ReadUInt32(512) + 1);
            return on;
        }

        static void Filter(System.IO.MemoryMappedFiles.MemoryMappedViewAccessor from, double[] m, float* p, int frames)
        {
            double[] f = new double[5 * from.ReadUInt32(36)];
            from.ReadArray(64, f, 0, f.Length);
            for (int j = 0; j < f.Length; j += 5)
                for (int i = 0; i < 2 * frames; i++)
                {
                    int k = 4 * (j / 5) + 2 * (i & 1);
                    double x = p[i], y = f[j] * x + m[k];
                    m[k] = f[j + 1] * x - f[j + 3] * y + m[k + 1];
                    m[k + 1] = f[j + 2] * x - f[j + 4] * y;
                    p[i] = (float)y;
                }
        }

        public void Close() { view.Dispose(); map.Dispose(); }
    }

    static object Bare(Type t, params string[] fields)
    {
        object o = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(t);
        foreach (string f in fields) { FieldInfo i = t.GetField(f, Any); i.SetValue(o, Activator.CreateInstance(i.FieldType)); }
        return o;
    }

    const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static object Call(object o, string name, params object[] with) { return o.GetType().GetMethod(name, Any).Invoke(o, with); }
    static object Field(object o, string name) { return o.GetType().GetField(name, Any).GetValue(o); }

    // The slowest plays with its curve, is gone, is back: each time straight into the slowest that is there. What the others get
    // must be the sound without any curve, and the direct one must have its own from the second block on.
    static void OwnCurve(string folder)
    {
        AddOn slick = new AddOn(folder, "slick", 246, new float[] { 12, 0, 6, 0, 0, 12, 0, 0, 12, 0 }), tv = new AddOn(folder, "tv", 156, new float[] { 0, -9, 0, 0, 9, 0, 0, -9, 0, 9 });
        Engine e = (Engine)Bare(typeof(Engine), "lines", "inside");
        HashSet<string> inside = (HashSet<string>)Field(e, "inside");
        inside.Add(slick.S.Id); inside.Add(tv.S.Id);
        FieldInfo direct = typeof(Engine).GetField("direct", Any);
        Random random = new Random(4);
        AddOn before = null;
        string all = "";
        int without = 0; double worst = -300, start = 0;
        foreach (AddOn a in new[] { slick, tv, slick })
        {
            Call(e, "Curve", a.S);                              // as Engine.End and Begin do it, before Windows loads it
            a.Comes();
            if (before != null) Call(e, "Loose");
            direct.SetValue(e, a.S); before = a;
            Source source = (Source)Bare(typeof(Source));
            Equalizer undo = new Equalizer(Source);
            typeof(Source).GetField("undo", Any).SetValue(source, undo);
            float[] was = new float[2 * Packet], now = new float[2 * Packet];
            double last = -300;
            for (int k = 0; k < 100; k++)
            {
                for (int i = 0; i < now.Length; i++) was[i] = now[i] = (float)(random.NextDouble() - 0.5) * 0.1f;
                fixed (float* p = now)
                {
                    if (!a.Block(p, Packet)) without++;
                    source.Undo(Inside.Doing(a.S.Id));          // as the capture asks, once per packet
                    undo.Process(p, Packet);
                }
                double off = 0, power = 0;
                for (int i = 0; i < now.Length; i++) { off += (now[i] - was[i]) * (now[i] - was[i]); power += was[i] * was[i]; }
                off = 10 * Math.Log10(off / power + 1e-20);
                if (k >= 20) last = Math.Max(last, off); else if (off > -20) start = Math.Max(start, (k + 1) * 10);
            }
            worst = Math.Max(worst, last);
            all += (all == "" ? "" : ", ") + a.S.Name + " " + D(last) + " dB";
            Check(Inside.Working(a.S.Id) && !Inside.Working((a == slick ? tv : slick).S.Id), "15 only the add-on of " + a.S.Name + ", which is played into, does a curve");
        }
        Check(without <= 3 && worst < -60 && start <= 60, "15 slowest there, gone, back: " + without + " blocks of 10 ms without its own curve (limit 3, one each time); what the others get differs from the sound without a curve by " + all +
            " (limit -60), after " + start + " ms at most (limit 60)");
        Inside.OffAll(); slick.Close(); tv.Close();
    }

    // The add-on did the direct speaker's curve and does not any more. Its file is there: a second. Its file is gone: at once.
    // One that never worked there is not waited for.
    static void AddOnGone(string folder)
    {
        foreach (string what in new[] { "still", "gone", "never" })
        {
            Engine e = (Engine)Bare(typeof(Engine), "inside");
            AddOn a = new AddOn(folder, "slick", 246, new float[10]);
            if (what != "still") a.S.Id = "{0.0.0.00000000}." + Guid.NewGuid().ToString("B");
            if (what != "never") ((HashSet<string>)Field(e, "inside")).Add(a.S.Id);
            typeof(Engine).GetField("direct", Any).SetValue(e, a.S);
            bool at100 = (bool)Call(e, "Within", a.S, 100.0), later = (bool)Call(e, "Within", a.S, 100.9);
            bool wait = what == "still", soonBefore = (bool)Field(e, "soon"), after = (bool)Call(e, "Within", a.S, 101.1);
            Check(at100 == wait && later == wait && soonBefore == (what == "gone") && !after && (bool)Field(e, "soon") == (what != "never") && a.S.InsideFailed == wait, "16 the add-on " +
                (what == "still" ? "stands still: one second, then the other way at once" : what == "gone" ? "did the curve and its file is gone: the other way at once" : "never did anything there: not waited for"));
            a.Close();
        }
    }

    // Windows loses 10 ms of a recording as an output returns (or hands them over twice), and all packets after that come on time.
    static void BlockLost()
    {
        const int hole = 1000;
        FieldInfo reading = typeof(Player).GetField("read", BindingFlags.Instance | BindingFlags.NonPublic);
        foreach (bool lost in new[] { true, false })
        {
            Random random = new Random(2);
            Plan plan = new Plan(); plan.Delay = 0.1;
            Speaker s = new Speaker(); s.LateMs = 5; s.LimiterOn = false;
            using (Ring ring = new Ring(Source))
            using (Player player = new Player(s, ring, plan, Source))
            {
                player.Music = true;
                ring.StartAt(0);
                float[] packet = new float[2 * Packet], o = new float[2 * Packet];
                double off = 0, inStep = 0, step = 0, last = 0;
                int jumps = 0;
                for (int k = 0; k < 2000; k++)
                {
                    double now = (k + 1) * 0.01 + random.NextDouble() * 0.0004, zero = ring.TimeOf(0);
                    for (int i = 0; i < Packet; i++) packet[2 * i] = packet[2 * i + 1] = (float)(Amp * Math.Sin(2 * Math.PI * 1050 * (k * Packet + i) / Source));
                    fixed (float* f = packet)
                    {
                        if (k != hole || !lost) ring.Write(f, Packet);
                        if (k == hole && !lost) ring.Write(f, Packet);
                    }
                    if (k != hole || !lost) ring.Stamp(now);
                    if (Math.Abs(ring.TimeOf(0) - zero) > 0.003) jumps++;
                    double playAt = (k + 1) * 0.01 + 0.012;
                    fixed (float* f = o) player.Fill(f, Packet, playAt);
                    double at = (double)reading.GetValue(player) - Packet;                          // of the first frame just played
                    if (at > hole * Packet) at += lost ? Packet : -Packet;
                    off = Math.Abs(playAt + 0.005 - plan.Delay - at / Source);
                    if (k >= hole && off >= 0.004) inStep = (k - hole + 1) * 0.01;
                    // The missing sound itself has been heard by then; this is the way back.
                    for (int i = 0; i < Packet; i++) { if (lost && k > hole + 15 && k < hole + 50) step = Math.Max(step, Math.Abs(o[2 * i] - last)); last = o[2 * i]; }
                }
                Check(inStep > 0 && inStep < 0.3 && off < 0.001 && jumps == (lost ? 1 : 0) && step < SineStep(1050, Source) + 2 * Amp / Blend + 0.001, "17 10 ms of the recording " + (lost ? "lost" : "twice") + ": in step again after " +
                    F(inStep) + " s (limit 0.3" + (lost ? ", was 8.4" : "") + "), " + F(off * 1000) + " ms off at the end, " + jumps + " jumps of the clock" + (lost ? ", biggest step " + F(step) + " (limit " + F(SineStep(1050, Source) + 2 * Amp / Blend + 0.001) + ")" : ""));
            }
        }

        // One hour of packets that come 23 ms at a time, up to 3 ms late, from a card 100 ppm slow: nothing is lost, so never a jump.
        using (Ring ring = new Ring(Source))
        {
            Random random = new Random(7);
            int jumps = 0;
            ring.StartAt(0);
            for (int k = 1; k <= 360000; k++)
            {
                double zero = ring.TimeOf(0);
                ring.Write(null, Packet);
                ring.Stamp(Math.Ceiling(k * 0.010001 / 0.023) * 0.023 + 0.003 * random.NextDouble());
                if (ring.TimeOf(0) - zero > 0.001) jumps++;
            }
            Check(jumps == 0, "17 an hour of 23 ms bursts, 3 ms jitter, 100 ppm: " + jumps + " jumps of the clock");
        }
    }

    static Speaker Set(string name, SpeakerKind kind, float late)
    {
        Speaker s = new Speaker();
        s.Name = name; s.Kind = kind; s.LateMs = late;
        return s;
    }

    static void CardQueue()
    {
        int queue = 576;                                            // 10 ms and 2 ms
        for (int i = 0; i < 100; i++) queue = Output.Queue(queue, 96, 480, 1056);
        int once = Output.Queue(queue, 0, 480, 1056), twice = Output.Queue(once, 0, 480, 1056);
        Check(queue == 576 && once == 1056 && twice == 1056, "10 frames waiting at the card: " + queue + " while well, " + once + " after a dry run, " + twice +
            " after another (no more than it holds)");
    }

    static int Main()
    {
        Direct();
        CardQueue();
        Elsewhere();
        WindowsOutput();
        ComesBack();
        CardClock();
        CurveUndone();
        // The log and the add-ons' files go to a temp folder.
        string folder = System.IO.Directory.CreateDirectory(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RavePlayerTest-" + Guid.NewGuid().ToString("N"))).FullName;
        typeof(Log).GetField("file", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, System.IO.Path.Combine(folder, "log.txt"));
        Inside.Folder = folder;
        ComesBackToUs();
        OwnCurve(folder);
        AddOnGone(folder);
        System.IO.Directory.Delete(folder, true);
        BlockLost();
        Alignment();
        Continuity();
        Quality();
        ChangedSettings();
        WriterGap();
        Pause();
        TestSoundPlays();
        Speed();
        Console.WriteLine(failures + " failures");
        return failures;
    }
}
