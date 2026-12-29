// Limiter checks on made-up signals only. One line per check; the exit code is the number of failures.
using System;
using System.Diagnostics;
using RaveSpeakers;

static unsafe class LimiterTest
{
    const int Rate = 48000;
    static readonly float Ceil = (float)Math.Pow(10, Limiter.CeilingDb / 20.0);
    static int failures;

    static void Check(bool ok, string text)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + text);
        if (!ok) failures++;
    }

    // Runs a copy of `input` through the limiter in blocks of `block` frames.
    static float[] Run(Limiter lim, float[] input, int block)
    {
        float[] data = (float[])input.Clone();
        fixed (float* p = data)
            for (int at = 0; at < data.Length / 2; at += block)
                lim.Process(p + 2 * at, Math.Min(block, data.Length / 2 - at));
        return data;
    }

    static float[] Make(int frames, Func<int, double> left, Func<int, double> right)
    {
        float[] s = new float[frames * 2];
        for (int i = 0; i < frames; i++) { s[2 * i] = (float)left(i); s[2 * i + 1] = (float)right(i); }
        return s;
    }

    static double Sine(int i, double hz, int rate) { return Math.Sin(2 * Math.PI * hz * i / rate); }
    static double Db(double gain) { return 20 * Math.Log10(gain); }

    static float[] Noise(int frames, double peak, int seed)
    {
        Random random = new Random(seed);
        double low = 0;
        float[] s = new float[frames * 2];
        for (int i = 0; i < s.Length; i++)
        {
            low = 0.9 * low + 0.1 * (random.NextDouble() * 2 - 1);
            double swell = 0.6 + 0.4 * Math.Sin(i * 0.0007);
            s[i] = (float)(peak * swell * Math.Max(-1, Math.Min(1, low * 4)));
        }
        return s;
    }

    static bool DelayedExactly(float[] input, float[] output, int delay, int fromFrame)
    {
        for (int i = fromFrame * 2; i < output.Length; i++)
            if (output[i] != (i < delay * 2 ? 0f : input[i - delay * 2])) return false;
        return true;
    }

    static float Max(float[] s)
    {
        float m = 0;
        foreach (float v in s) { if (float.IsNaN(v)) return float.NaN; m = Math.Max(m, Math.Abs(v)); }
        return m;
    }

    static int Main()
    {
        Quiet();
        NeverOver();
        StereoLink();
        Toggle();
        BlockSizes();
        Kick();
        Bass();
        BadInput();
        Speed();
        NoGarbage();
        Console.WriteLine(failures + " failures");
        return failures;
    }

    static void Quiet()
    {
        Limiter lim = new Limiter(Rate);
        float[] input = Noise(Rate * 2, Ceil * 0.98, 1);
        float[] output = Run(lim, input, 480);
        Check(DelayedExactly(input, output, lim.DelayFrames, 0) && lim.ReductionDb == 0f,
            "quiet noise (peak " + Max(input).ToString("0.000") + ") is bit-exact, delayed " + lim.DelayFrames + " frames");

        // And bit-exact again once a loud moment is over.
        lim = new Limiter(Rate);
        float[] both = new float[Rate * 2 * 12];
        Array.Copy(Noise(Rate, 4, 2), both, Rate * 2);
        Array.Copy(Noise(Rate * 11, Ceil * 0.98, 3), 0, both, Rate * 2, Rate * 2 * 11);
        output = Run(lim, both, 480);
        Check(DelayedExactly(both, output, lim.DelayFrames, Rate * 11), "bit-exact again within 10 s after a loud second");
    }

    static void NeverOver()
    {
        int[] rates = { 44100, 48000, 96000 };
        foreach (int rate in rates)
        {
            int n = rate * 2;
            Random random = new Random(4);
            string[] names = { "+12 dB sine", "spike of 8.0", "square wave", "bursts", "wild random" };
            float[][] signals =
            {
                Make(n, i => 4 * Sine(i, 997, rate), i => 4 * Sine(i, 61, rate)),
                Make(n, i => i == 5000 ? 8.0 : 0.1 * Sine(i, 300, rate), i => i == 9001 ? -8.0 : 0),
                Make(n, i => (i / 240) % 2 == 0 ? 3 : -3, i => (i / 7) % 2 == 0 ? 1 : -1),
                Make(n, i => (i / 3000) % 3 == 0 ? 6 * Sine(i, 2000, rate) : 0.2 * Sine(i, 2000, rate), i => (i % 4111) < 3 ? 5 : 0),
                Make(n, i => Math.Pow(random.NextDouble() * 2 - 1, 5) * 30, i => (random.NextDouble() * 2 - 1) * (i % 997) / 100.0)
            };
            for (int k = 0; k < signals.Length; k++)
            {
                Limiter lim = new Limiter(rate);
                float max = Max(Run(lim, signals[k], 441));
                Check(max <= Ceil && lim.ClampHits == 0, names[k] + " at " + rate + ": peak " + max.ToString("0.000000")
                    + " <= " + Ceil.ToString("0.000000") + ", clamp used " + lim.ClampHits + " times");
            }
        }
    }

    static void StereoLink()
    {
        Limiter lim = new Limiter(Rate);
        float[] input = Make(Rate, i => 3 * Sine(i, 100, Rate), i => 0.25);
        float[] output = Run(lim, input, 480);
        int d = lim.DelayFrames;
        double worst = 0, lowest = 1;
        for (int i = d; i < Rate; i++)
        {
            double gain = output[2 * i + 1] / 0.25;
            lowest = Math.Min(lowest, gain);
            worst = Math.Max(worst, Math.Abs(output[2 * i] - input[2 * (i - d)] * gain));
        }
        Check(worst < 1e-6 && lowest < 0.31, "stereo link: quiet side turned down like the loud side, difference " + worst.ToString("0.0e0"));
        Check(Math.Abs(lim.ReductionDb + Db(lowest)) < 0.01, "meter reads " + lim.ReductionDb.ToString("0.00") + " dB");
    }

    static void Toggle()
    {
        Limiter lim = new Limiter(Rate);
        // Left is loud, right is a steady probe that shows the gain frame by frame.
        float[] input = Make(Rate * 3, i => 2 * Sine(i, 220, Rate), i => 0.5);
        float[] output = (float[])input.Clone();
        fixed (float* p = output)
        {
            lim.Process(p, Rate);
            lim.On = false;
            lim.ReductionDb = 0f;
            lim.Process(p + 2 * Rate, Rate);
            Check(lim.ReductionDb < 8f, "meter during the switch off reads " + lim.ReductionDb.ToString("0.00") + " dB");
            lim.ReductionDb = 0f;
            lim.On = true;
            lim.Process(p + 4 * Rate, Rate);
        }
        int d = lim.DelayFrames;
        double step = 0;
        for (int i = d + 1; i < Rate * 3; i++) step = Math.Max(step, Math.Abs(output[2 * i + 1] - output[2 * i - 1]) / 0.5);
        Check(step < 0.02, "toggling during loud audio: largest gain step per frame " + step.ToString("0.0000") + " (no click)");

        bool offExact = true, onDelay = true;
        for (int i = Rate + 1000; i < Rate * 2; i++)
            offExact &= output[2 * i] == Math.Max(-1f, Math.Min(1f, input[2 * (i - d)])) && output[2 * i + 1] == 0.5f;
        for (int i = Rate * 2 + 1000; i < Rate * 3; i++)
            onDelay &= Math.Abs(output[2 * i] - input[2 * (i - d)] * output[2 * i + 1] / 0.5) < 1e-6 && Math.Abs(output[2 * i]) <= Ceil;
        Check(offExact, "off: input unchanged, only delayed and clamped to -1..+1");
        Check(onDelay, "on again: same delay, under the ceiling");

        lim = new Limiter(Rate);
        lim.On = false;
        lim.Reset();
        float[] quiet = Noise(Rate, 0.99, 5);
        Check(DelayedExactly(quiet, Run(lim, quiet, 480), lim.DelayFrames, 0) && lim.ReductionDb == 0f,
            "off from the start: 0.99 peaks pass bit-exact, meter 0");
    }

    static void BlockSizes()
    {
        float[] input = Noise(Rate * 2, 3, 6);
        float[] first = Run(new Limiter(Rate), input, 1);
        int[] blocks = { 37, 480, 4096 };
        bool same = true;
        foreach (int block in blocks)
        {
            float[] other = Run(new Limiter(Rate), input, block);
            for (int i = 0; i < first.Length; i++) same &= first[i] == other[i];
        }
        Check(same, "blocks of 1, 37, 480 and 4096 frames give identical output");

        Limiter lim = new Limiter(Rate);
        Run(lim, input, 480);
        lim.Reset();
        float[] again = Run(lim, input, 480);
        bool fresh = true;
        for (int i = 0; i < first.Length; i++) fresh &= first[i] == again[i];
        Check(fresh, "after Reset it behaves like a new one");
    }

    static void Kick()
    {
        const int Beat = Rate * 60 / 125;
        Limiter lim = new Limiter(Rate);
        double over = Ceil * Math.Pow(10, 6 / 20.0);
        // Left: a 55 Hz kick 6 dB over the ceiling plus the pad. Right: the pad alone (a steady level as probe).
        float[] input = Make(Beat * 16,
            i => over * Math.Exp(-(i % Beat) / (0.070 * Rate)) * Math.Sin(2 * Math.PI * 55 * (i % Beat) / Rate) + 0.05,
            i => 0.05);
        float[] output = Run(lim, input, 480);

        // Look at the last beat, when the slow stage has settled.
        int start = Beat * 15, back1 = 0, deepestAt = 0;
        double low = 1, high = 0;
        for (int i = 0; i < Beat; i++)
        {
            double gain = output[2 * (start + i) + 1] / 0.05;
            if (gain < low) { low = gain; deepestAt = i; }
            high = Math.Max(high, gain);
        }
        for (int i = deepestAt; i < Beat; i++)
            if (output[2 * (start + i) + 1] / 0.05 < high * Math.Pow(10, -1 / 20.0)) back1 = i;
        double at240 = output[2 * (start + Beat / 2) + 1] / 0.05;
        Console.WriteLine("      kick 125 BPM, 6 dB over: pad dips to " + Db(low).ToString("0.0") + " dB, comes back to " + Db(high).ToString("0.0")
            + " dB; swing " + (Db(high) - Db(low)).ToString("0.0") + " dB; within 1 dB of the top after " + (back1 * 1000 / Rate)
            + " ms; half a beat in: " + Db(at240).ToString("0.0") + " dB");
        Check(Max(output) <= Ceil && lim.ClampHits == 0 && back1 * 1000 / Rate < 300 && Db(high) > -2.5,
            "pad is back well before the next kick");
    }

    static void Bass()
    {
        double[] notes = { 30, 40, 80 };
        foreach (double hz in notes)
        {
            Limiter lim = new Limiter(Rate);
            float[] output = Run(lim, Make(Rate * 4, i => 2 * Sine(i, hz, Rate), i => 0.05), 480);
            double low = 1, high = 0;
            for (int i = Rate * 3; i < Rate * 4; i++)
            {
                double gain = output[2 * i + 1] / 0.05;
                low = Math.Min(low, gain);
                high = Math.Max(high, gain);
            }
            double ripple = Db(high) - Db(low);
            Check(ripple < 0.1, hz + " Hz bass 7 dB over: gain ripple " + ripple.ToString("0.000") + " dB (no crackle)");
        }
    }

    static void BadInput()
    {
        Limiter lim = new Limiter(Rate);
        float[] input = Noise(Rate, 0.5, 7);
        float[] clean = (float[])input.Clone();
        float[] bad = { float.NaN, float.PositiveInfinity, float.NegativeInfinity, 1e-40f };
        for (int i = 0; i < 400; i++) { input[1000 + i] = bad[i % 4]; clean[1000 + i] = 0f; }
        float[] output = Run(lim, input, 480);
        Check(DelayedExactly(clean, output, lim.DelayFrames, 0), "NaN and infinity become 0, later audio is bit-exact");

        input[50] = float.MaxValue;
        float max = Max(Run(new Limiter(Rate), input, 480));
        Check(max <= Ceil, "a sample of 3.4e38 stays under the ceiling");
    }

    static double Time(float[] input)
    {
        Limiter lim = new Limiter(Rate);
        float[] data = (float[])input.Clone();
        Stopwatch watch = new Stopwatch();
        fixed (float* p = data)
        {
            watch.Start();
            for (int at = 0; at < data.Length / 2; at += 480) lim.Process(p + 2 * at, 480);
            watch.Stop();
        }
        return watch.Elapsed.TotalSeconds;
    }

    static void Speed()
    {
        float[] loud = Noise(Rate * 10, 3, 8);
        float[] tiny = Make(Rate * 10, i => 1e-40, i => -1e-40);
        Time(loud);   // warm up
        double a = Time(loud) / 10 * 100, b = Time(tiny) / 10 * 100;
        Check(a < 0.5, "10 s of loud stereo at 48 kHz: " + a.ToString("0.000") + " % of real time");
        Check(b < 0.5, "10 s of denormal silence: " + b.ToString("0.000") + " % of real time");
    }

    static void NoGarbage()
    {
        Limiter lim = new Limiter(Rate);
        float[] data = Noise(64, 2, 9);
        fixed (float* p = data)
        {
            lim.Process(p, 64);
            GC.Collect();
            int before = GC.CollectionCount(0);
            for (int i = 0; i < 200000; i++) { if (i % 500 == 0) lim.On = !lim.On; lim.Process(p, 64); }
            Check(GC.CollectionCount(0) == before, "200000 Process calls: no garbage collection");
        }
    }
}
