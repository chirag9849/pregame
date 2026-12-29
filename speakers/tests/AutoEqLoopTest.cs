// The whole Auto EQ loop with the real Equalizer: sweep, made-up speaker, room, Analyse, AutoEq, sweep again.
// No sound card, no mic.
using System;
using System.Collections.Generic;
using RaveSpeakers;

static class AutoEqLoopTest
{
    const int Rate = Measure.Rate, Noise = Rate / 2, Block = 480, Glide = Rate * 3 / 100;
    const int Latency = 7321;          // samples from playing to hearing
    const float Level = 0.25f;         // what the app plays the sweep at
    const double NoiseDb = 40;         // white room noise this far under the sweep
    static readonly float[] Target = { 4, 4, 3, 1, 0, 0, -1, -2, -3, -4 };   // docs\AUTO-EQ.md
    static readonly double[] Echoes = { 0, 1, 5, 0.45, 13, 0.3, 27, 0.2 };   // ms, gain
    static readonly string[] Names = { "31", "62", "125", "250", "500", "1k", "2k", "4k", "8k", "16k" };

    static int failures;
    static float[] sweep;

    sealed class Spk
    {
        public string Name;
        public List<double[]> Filters = new List<double[]>();
        public float[] Colour;         // or a response drawn with a second Equalizer
        public double NoBoostBelow;    // Hz, 0 = goes all the way down
    }

    static void Check(string name, bool ok, string detail)
    {
        if (!ok) failures++;
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + name + ": " + detail);
    }

    // RBJ biquads: b0 b1 b2 a0 a1 a2
    static double[] Peak(double f, double q, double db)
    {
        double a = Math.Pow(10, db / 40), w = 2 * Math.PI * f / Rate, al = Math.Sin(w) / (2 * q), c = Math.Cos(w);
        return new double[] { 1 + al * a, -2 * c, 1 - al * a, 1 + al / a, -2 * c, 1 - al / a };
    }

    static double[] Pass(double f, bool high) // second order Butterworth, 12 dB per octave
    {
        double w = 2 * Math.PI * f / Rate, al = Math.Sin(w) / Math.Sqrt(2), c = Math.Cos(w), s = high ? -1 : 1;
        return new double[] { (1 - s * c) / 2, s * (1 - s * c), (1 - s * c) / 2, 1 + al, -2 * c, 1 - al };
    }

    static double[] LowPass6(double f) // first order, 6 dB per octave
    {
        double k = Math.Tan(Math.PI * f / Rate);
        return new double[] { k, k, 0, k + 1, k - 1, 0 };
    }

    static void Filter(double[] x, double[] k)
    {
        double x1 = 0, x2 = 0, y1 = 0, y2 = 0;
        for (int i = 0; i < x.Length; i++)
        {
            double y = (k[0] * x[i] + k[1] * x1 + k[2] * x2 - k[4] * y1 - k[5] * y2) / k[3];
            x2 = x1; x1 = x[i]; y2 = y1; y1 = y; x[i] = y;
        }
    }

    // The real equalizer, in blocks of 480 frames. It glides over 30 ms of silence first.
    static unsafe double[] Equalize(double[] x, float[] gains)
    {
        Equalizer eq = new Equalizer(Rate);
        eq.SetGains(gains);
        float[] stereo = new float[2 * (Glide + x.Length)];
        for (int i = 0; i < x.Length; i++) stereo[2 * (Glide + i)] = stereo[2 * (Glide + i) + 1] = (float)x[i];
        fixed (float* p = stereo)
            for (int at = 0; at < Glide + x.Length; at += Block)
                eq.Process(p + 2 * at, Math.Min(Block, Glide + x.Length - at));
        double[] y = new double[x.Length];
        for (int i = 0; i < x.Length; i++) y[i] = stereo[2 * (Glide + i)];
        return y;
    }

    // What comes out of the speaker when the app plays the sweep, with or without the equalizer in front.
    static double[] Out(Spk s, float[] gains)
    {
        double[] x = new double[sweep.Length + Rate]; // the app listens a second longer than the sweep
        for (int i = 0; i < sweep.Length; i++) x[i] = sweep[i] * Level;
        if (gains != null) x = Equalize(x, gains);
        if (s.Colour != null) x = Equalize(x, s.Colour);
        foreach (double[] f in s.Filters) Filter(x, f);
        return x;
    }

    static Response Listen(double[] speaker, int seed)
    {
        float[] y = new float[Noise + Latency + speaker.Length];
        for (int p = 0; p < Echoes.Length; p += 2)
        {
            int start = Noise + Latency + (int)Math.Round(Echoes[p] * Rate / 1000);
            for (int j = 0; j < speaker.Length && start + j < y.Length; j++) y[start + j] += (float)(Echoes[p + 1] * speaker[j]);
        }
        Random r = new Random(seed);
        double sigma = Level * Math.Sqrt(0.5) * Math.Pow(10, -NoiseDb / 20);
        for (int i = 0; i < y.Length; i++)
            y[i] += (float)(sigma * Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble()));
        return Measure.Analyse(sweep, y, Noise);
    }

    // "Rolled off" as docs\AUTO-EQ.md words it: walking outwards from the middle, the first band 6 dB under the
    // middle range, or 3 dB under with the next band out 6 dB under, and all beyond it.
    static bool[] Rolled(float[] v)
    {
        List<float> mid = new List<float>(new float[] { v[3], v[4], v[5], v[6], v[7] });
        mid.Sort();
        float floor = mid[2] - 6;
        bool[] rolled = new bool[10];
        for (int way = -1; way <= 1; way += 2)
        {
            bool off = false;
            for (int b = way < 0 ? 3 : 6; b >= 0 && b < 10; b += way)
                rolled[b] = off = off || v[b] < floor || (b + way >= 0 && b + way < 10 && v[b] < floor + 3 && v[b + way] < floor);
        }
        return rolled;
    }

    // Highest (or lowest) point of the real equalizer curve between two frequencies, including between bands.
    static double Curve(float[] g, double from, double to, bool high)
    {
        double best = high ? -99 : 99;
        for (double f = from; f <= to; f *= 1.02)
        {
            double v = Equalizer.ResponseDb(g, Rate, f);
            best = high ? Math.Max(best, v) : Math.Min(best, v);
        }
        return best;
    }

    // Bands minus the overall level (median distance from target over the allowed ones).
    static double[] Level0(Response r, bool[] allowed)
    {
        List<double> d = new List<double>();
        for (int b = 0; b < 10; b++) if (allowed[b]) d.Add(r.BandDb[b] - Target[b]);
        d.Sort();
        double level = (d[(d.Count - 1) / 2] + d[d.Count / 2]) / 2;
        double[] v = new double[10];
        for (int b = 0; b < 10; b++) v[b] = r.BandDb[b] - level;
        return v;
    }

    static void Far(double[] v, bool[] allowed, out double average, out double worst)
    {
        double sum = 0;
        int n = 0;
        worst = 0;
        for (int b = 0; b < 10; b++)
        {
            if (!allowed[b]) continue;
            double d = Math.Abs(v[b] - Target[b]);
            sum += d; n++;
            worst = Math.Max(worst, d);
        }
        average = sum / n;
    }

    static double Power(double[] x)
    {
        double sum = 0;
        foreach (double v in x) sum += v * v;
        return sum;
    }

    static string List(float[] v)
    {
        string s = "";
        foreach (float f in v) s += f.ToString("0.0") + " ";
        return s.Trim();
    }

    static float Most(float[] a, float[] b)
    {
        float most = 0;
        for (int i = 0; i < 10; i++) most = Math.Max(most, Math.Abs(a[i] - b[i]));
        return most;
    }

    static float[] Run(Spk s)
    {
        Console.WriteLine();
        Console.WriteLine("== " + s.Name);
        double[] bare = Out(s, null);
        Response before = Listen(bare, 1);
        float[] g = Measure.AutoEq(before);
        double[] eqd = Out(s, g);
        Response after = Listen(eqd, 4);

        bool[] allowed = new bool[10], rolled = Rolled(before.BandDb);
        for (int b = 1; b < 10; b++) // 31 Hz is left out: the sweep barely reaches it
            allowed[b] = !rolled[b] && before.BandSnrDb[b] >= 10 && after.BandSnrDb[b] >= 10;
        double[] v0 = Level0(before, allowed), v1 = Level0(after, allowed);

        Console.WriteLine("  Hz   before   gain  after  target  (before and after are level-matched to the target; - = not allowed to move)");
        for (int b = 0; b < 10; b++)
            Console.WriteLine(string.Format("  {0,-4} {1,6:0.0} {2,6:0.0} {3,6:0.0} {4,6:0}  {5}", Names[b], v0[b], g[b], v1[b], Target[b], allowed[b] ? "" : "-"));

        double a0, w0, a1, w1;
        Far(v0, allowed, out a0, out w0);
        Far(v1, allowed, out a1, out w1);
        bool onTarget = s.Colour != null;
        Check("heard both passes", before.Heard && after.Heard,
            "peak/noise " + before.PeakToNoiseDb.ToString("0") + " and " + after.PeakToNoiseDb.ToString("0") + " dB");
        // a speaker already on target only has to stay there
        Check("closer to target", onTarget ? a1 < 1.5 : a1 < a0 && w1 <= w0 + 0.1, "average " + a0.ToString("0.00") + " -> " + a1.ToString("0.00")
            + " dB, worst " + w0.ToString("0.00") + " -> " + w1.ToString("0.00") + " dB");
        if (onTarget)
        {
            float big = Most(g, new float[10]);
            Check("on target barely changes", big <= 1.5f, "biggest gain " + big.ToString("0.00") + " dB (limit 1.5)");
        }

        double louder = 10 * Math.Log10(Power(eqd) / Power(bare));
        Check("not louder", louder <= 0.5, "overall " + louder.ToString("+0.00;-0.00") + " dB (limit +0.5)");

        bool inside = true;
        foreach (float f in g) inside &= f <= 4 && f >= -9;
        Check("within +4 and -9", inside, "sliders " + List(g) + "; real curve " + Curve(g, 40, 18000, false).ToString("0.0")
            + " to " + Curve(g, 40, 18000, true).ToString("+0.0;-0.0") + " dB");

        if (s.NoBoostBelow > 0)
        {
            bool none = true;
            for (int b = 0; b < 10; b++) if (Response.Centres[b] < s.NoBoostBelow) none &= g[b] <= 0;
            double top = Curve(g, 20, s.NoBoostBelow, true);
            Check("no boost below roll-off", none && top <= 0.5,
                "curve under " + s.NoBoostBelow + " Hz peaks at " + top.ToString("+0.00;-0.00") + " dB");
        }

        // a second press measures the bare speaker again, because the test sound goes in after the equalizer
        float[] twice = Measure.AutoEq(Listen(bare, 2));
        Check("press twice", Most(g, twice) <= 0.5f, "biggest difference " + Most(g, twice).ToString("0.00") + " dB (limit 0.5)");
        float[] seed = Measure.AutoEq(Listen(bare, 3));
        Check("another noise seed", Most(g, seed) <= 1f, "biggest difference " + Most(g, seed).ToString("0.00") + " dB (limit 1)");

        double moved = (after.DelaySamples - before.DelaySamples) * 1000 / Rate;
        Check("delay stays", Math.Abs(moved) <= 0.3, "moved " + moved.ToString("0.000") + " ms (limit 0.3), found "
            + ((before.DelaySamples - Noise - Latency) * 1000 / Rate).ToString("0.000") + " ms off the truth");
        return g;
    }

    static int Main()
    {
        sweep = Measure.Sweep();

        Spk flat = new Spk(); flat.Name = "flat";
        Spk ideal = new Spk(); ideal.Name = "already on target"; ideal.Colour = Target;
        Spk small = new Spk(); small.Name = "small Bluetooth speaker"; small.NoBoostBelow = 120;
        small.Filters.Add(Pass(120, true)); small.Filters.Add(Peak(3000, 1.41, 5)); small.Filters.Add(Pass(12000, false));
        Spk party = new Spk(); party.Name = "boomy party speaker";
        party.Filters.Add(Peak(90, 1.41, 8));
        Spk tv = new Spk(); tv.Name = "dull TV speaker"; tv.NoBoostBelow = 150;
        tv.Filters.Add(Pass(150, true)); tv.Filters.Add(Pass(150, true)); tv.Filters.Add(LowPass6(4000));
        Spk dip = new Spk(); dip.Name = "deep narrow room dip at 200 Hz";
        dip.Filters.Add(Peak(200, 6, -15));

        foreach (Spk s in new Spk[] { flat, ideal, small, party, tv, dip })
        {
            float[] g = Run(s);
            if (s != dip) continue;
            double top = Curve(g, 150, 280, true);
            Check("dip not chased", top <= 4 && g[2] <= 4 && g[3] <= 4, "boost at 200 Hz " + Equalizer.ResponseDb(g, Rate, 200).ToString("+0.00;-0.00")
                + " dB, most between 150 and 280 Hz " + top.ToString("+0.00;-0.00") + " dB (limit +4)");
        }

        Console.WriteLine();
        Console.WriteLine(failures + " failed");
        return failures;
    }
}
