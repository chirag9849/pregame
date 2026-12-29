// Equalizer checks on made-up signals. Prints one line per check, returns the number of failures.
using System;
using System.Diagnostics;
using RaveSpeakers;

static unsafe class EqualizerTest
{
    static int fails;
    static readonly float[] Mixed = { 6, -3, 2, 0, -6, 4, 1, -2, 5, -4 };

    static void Check(bool ok, string text)
    {
        if (!ok) fails++;
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + text);
    }

    static float[] All(float db)
    {
        float[] g = new float[Equalizer.Bands];
        for (int i = 0; i < g.Length; i++) g[i] = db;
        return g;
    }

    static float[] Noise(int frames)
    {
        Random random = new Random(1);
        float[] b = new float[frames * 2];
        for (int i = 0; i < b.Length; i++) b[i] = (float)(random.NextDouble() - 0.5) * 0.5f;
        return b;
    }

    static float[] Sine(int rate, double hz, double amp, int frames)
    {
        float[] b = new float[frames * 2];
        for (int i = 0; i < frames; i++) b[i * 2] = b[i * 2 + 1] = (float)(amp * Math.Sin(2 * Math.PI * hz * i / rate));
        return b;
    }

    // In place, in blocks like a sound card's.
    static void Run(Equalizer eq, float[] b, int from, int frames)
    {
        fixed (float* p = b)
            for (int done = 0; done < frames; done += 480)
                eq.Process(p + (from + done) * 2, Math.Min(480, frames - done));
    }

    static void Run(Equalizer eq, float[] b) { Run(eq, b, 0, b.Length / 2); }

    static bool Same(float[] a, float[] b)
    {
        fixed (float* x = a, y = b)
            for (int i = 0; i < a.Length; i++)
                if (((int*)x)[i] != ((int*)y)[i]) return false;
        return true;
    }

    // Gain in dB at one frequency: 1 s to settle, then the level over the next 2 s.
    static double Measure(Equalizer eq, int rate, double hz)
    {
        float[] input = Sine(rate, hz, 0.05, rate * 3);
        float[] output = (float[])input.Clone();
        Run(eq, output);
        double a = 0, b = 0;
        for (int i = rate * 2; i < input.Length; i++) { a += (double)input[i] * input[i]; b += (double)output[i] * output[i]; }
        return 10 * Math.Log10(b / a);
    }

    static int Main()
    {
        Flat();
        SingleBands();
        AllBands();
        Curve();
        Clicks();
        BadInput();
        Speed();
        Allocation();
        Console.WriteLine(fails == 0 ? "all passed" : fails + " failed");
        return fails;
    }

    static void Flat()
    {
        float[] noise = Noise(48000), copy = (float[])noise.Clone();
        Equalizer eq = new Equalizer(48000);
        Run(eq, copy);
        eq.SetGains(All(0));
        Run(eq, copy);
        Check(Same(noise, copy), "flat is bit-exact");

        eq.SetGains(Mixed);
        Run(eq, copy);
        eq.SetGains(All(0));
        Run(eq, copy);                       // glide back and ring out
        copy = (float[])noise.Clone();
        Run(eq, copy);
        Check(Same(noise, copy), "bit-exact again 1 s after returning to flat");

        eq.SetGains(All(6));
        for (int i = 0; i < copy.Length; i += 2) copy[i + 1] = 0;
        Run(eq, copy);
        bool quiet = true;
        for (int i = 1; i < copy.Length; i += 2) quiet &= copy[i] == 0;
        Check(quiet, "left does not leak into right");
    }

    static void SingleBands()
    {
        foreach (int rate in new int[] { 44100, 48000 })
            foreach (float db in new float[] { 6, -6 })
            {
                double worst = 0, at = 0;
                for (int band = 0; band < Equalizer.Bands; band++)
                {
                    float[] g = All(0);
                    g[band] = db;
                    Equalizer eq = new Equalizer(rate);
                    eq.SetGains(g);
                    double off = Math.Abs(Measure(eq, rate, Equalizer.Centres[band]) - db);
                    if (off >= worst) { worst = off; at = Equalizer.Centres[band]; }
                }
                Check(worst <= 0.5, "each single band at " + db + " dB, " + rate + " Hz: worst " + worst.ToString("0.000") + " dB off (at " + at + ")");
            }
    }

    static void AllBands()
    {
        foreach (int rate in new int[] { 44100, 48000, 96000 })
        {
            Equalizer eq = new Equalizer(rate);
            eq.SetGains(All(6));
            double worst = 0;
            foreach (float hz in Equalizer.Centres) worst = Math.Max(worst, Math.Abs(Measure(eq, rate, hz) - 6));
            Check(worst <= 1, "all ten at +6 dB, " + rate + " Hz: worst " + worst.ToString("0.000") + " dB off");
        }

        float[][] presets = { Mixed, new float[] { 9, 7, 5, 2, 0, 0, 0, 0, 0, 0 }, new float[] { 8, 5, 2, -2, -4, -4, -2, 2, 5, 8 }, All(12), All(-12) };
        double far = 0;
        foreach (int rate in new int[] { 44100, 48000, 96000 })
            foreach (float[] g in presets)
                for (int i = 0; i < Equalizer.Bands; i++)
                    far = Math.Max(far, Math.Abs(Equalizer.ResponseDb(g, rate, Equalizer.Centres[i]) - g[i]));
        Check(far <= 0.5, "usual shapes and all +-12: every centre within " + far.ToString("0.000") + " dB of its slider");

        float[] top = All(0);
        top[9] = 12;
        Equalizer low = new Equalizer(32000);
        low.SetGains(top);
        float[] noise = Noise(3200), copy = (float[])noise.Clone();
        Run(low, copy);
        Check(Same(noise, copy), "16 kHz band is ignored at 32000 Hz");
    }

    static void Curve()
    {
        foreach (int rate in new int[] { 44100, 48000 })
        {
            Equalizer eq = new Equalizer(rate);
            eq.SetGains(Mixed);
            double worst = 0;
            foreach (double hz in new double[] { 20, 45, 90, 180, 700, 1400, 3000, 6000, 12000, 18000 })
                worst = Math.Max(worst, Math.Abs(Measure(eq, rate, hz) - Equalizer.ResponseDb(Mixed, rate, hz)));
            Check(worst <= 0.1, "ResponseDb against measured, " + rate + " Hz: worst " + worst.ToString("0.000") + " dB apart");
        }
    }

    // A click is a step much bigger than the slope of the sine itself. Switching 12 dB at a crest with no glide would
    // step by about 0.46, some 50 times that slope; the glide's own rise adds only a few percent, so the limit is 1.2
    // times the largest step of the loudest steady sine.
    static void Clicks()
    {
        const int rate = 48000, part = 24000;
        float[] b = Sine(rate, 100, 0.2, part * 5);
        Equalizer eq = new Equalizer(rate);
        Run(eq, b, 0, part + 120);                       // every change lands on a crest
        eq.SetGains(All(12));
        Run(eq, b, part + 120, part);
        eq.SetGains(All(-12));
        Run(eq, b, part * 2 + 120, part);
        eq.SetGains(All(0));
        Run(eq, b, part * 3 + 120, part * 2 - 120);
        double peak = 0, jump = 0;
        for (int i = part * 2 - 4800; i < part * 2; i++) peak = Math.Max(peak, Math.Abs(b[i * 2]));
        for (int i = 1; i < part * 5; i++) jump = Math.Max(jump, Math.Abs(b[i * 2] - b[i * 2 - 2]));
        double own = peak * 2 * Math.PI * 100 / rate;
        double want = 0.2 * Math.Pow(10, Equalizer.ResponseDb(All(12), rate, 100) / 20);    // the boost really happened
        Check(Math.Abs(peak / want - 1) < 0.05 && jump <= 1.2 * own, "0 to +12 to -12 to 0 dB on 100 Hz: biggest step " + (jump / own).ToString("0.00") + " x the loud sine's own (limit 1.20)");
    }

    static void BadInput()
    {
        Equalizer a = new Equalizer(48000), b = new Equalizer(48000);
        a.SetGains(Mixed);
        b.SetGains(Mixed);
        b.SetGains(All(float.NaN));
        float[] x = Noise(4800), y = (float[])x.Clone();
        Run(a, x);
        Run(b, y);
        bool same = Same(x, y);
        float[] holes = All(float.NaN);
        holes[1] = 100;                                  // only this one changes, clamped to +12
        float[] expect = (float[])Mixed.Clone();
        expect[1] = 12;
        a.SetGains(expect);
        b.SetGains(holes);
        Run(a, x);
        Run(b, y);
        same &= Same(x, y) && Equalizer.ResponseDb(All(float.NaN), 48000, 1000) == 0;
        Check(same, "NaN settings are ignored, too big ones are clamped");

        y[100] = float.NaN;
        y[201] = float.PositiveInfinity;
        Run(b, y);
        Run(b, y, 0, 4800);
        y = Noise(4800);
        Run(b, y);
        bool finite = true;
        foreach (float v in y) finite &= !float.IsNaN(v) && !float.IsInfinity(v);
        Check(finite, "recovers after a NaN or infinite audio sample");
    }

    static void Speed()
    {
        Equalizer eq = new Equalizer(48000);
        eq.SetGains(All(6));
        Run(eq, Noise(48000));                           // glide done, code compiled
        float[] ten = Noise(480000), silence = new float[960000];

        Stopwatch watch = Stopwatch.StartNew();
        Run(eq, ten);
        double busy = watch.Elapsed.TotalSeconds / 10 * 100;
        Check(busy < 0.5, "10 s of stereo at 48 kHz, all bands: " + busy.ToString("0.000") + " % of real time (limit 0.5)");

        watch = Stopwatch.StartNew();
        Run(eq, silence);
        double idle = watch.Elapsed.TotalSeconds / 10 * 100;
        bool zero = silence[silence.Length - 1] == 0 && silence[silence.Length - 2] == 0;
        Check(idle < 0.5 && zero, "10 s of silence after it: " + idle.ToString("0.000") + " %, ends at exact zero (no denormals)");

        eq = new Equalizer(48000);
        watch = Stopwatch.StartNew();
        Run(eq, ten);
        Console.WriteLine("      flat costs " + (watch.Elapsed.TotalSeconds / 10 * 100).ToString("0.0000") + " %");
    }

    static void Allocation()
    {
        Equalizer eq = new Equalizer(48000);
        float[] noise = Noise(32), block = new float[64];
        float[] up = All(6), flat = All(0);
        int collections = 0;
        fixed (float* p = block)
            for (int turn = 0; turn < 100; turn++)
            {
                eq.SetGains(turn % 2 == 0 ? up : flat);  // so gliding is measured too; SetGains itself may allocate
                int before = GC.CollectionCount(0);
                for (int i = 0; i < 5000; i++)
                {
                    for (int k = 0; k < 64; k++) block[k] = noise[k];
                    eq.Process(p, 32);
                }
                collections += GC.CollectionCount(0) - before;
            }
        Check(collections == 0, "500000 Process calls, gliding included: " + collections + " garbage collections");
    }
}
