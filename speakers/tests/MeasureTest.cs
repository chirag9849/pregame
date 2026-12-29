// Made-up speakers and rooms only: no sound card, no mic.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using RaveSpeakers;

static class MeasureTest
{
    const int Rate = Measure.Rate, Noise = Rate / 2;
    const double Latency = 7321.37; // samples, between two samples on purpose

    static int failures;
    static float[] sweep;

    static void Check(string name, bool ok, string detail)
    {
        if (!ok) failures++;
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + name + ": " + detail);
    }

    // RBJ biquads
    static double[] Peak(double f, double q, double db)
    {
        double a = Math.Pow(10, db / 40), w = 2 * Math.PI * f / Rate, al = Math.Sin(w) / (2 * q), c = Math.Cos(w);
        return new double[] { 1 + al * a, -2 * c, 1 - al * a, 1 + al / a, -2 * c, 1 - al / a };
    }

    static double[] HighPass(double f, double q)
    {
        double w = 2 * Math.PI * f / Rate, al = Math.Sin(w) / (2 * q), c = Math.Cos(w);
        return new double[] { (1 + c) / 2, -(1 + c), (1 + c) / 2, 1 + al, -2 * c, 1 - al };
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

    // echoes: pairs of (ms after the direct sound, gain next to the direct sound). snrDb >= 200 means no noise.
    static float[] Record(double gain, double[] echoes, List<double[]> filters, double snrDb, int seed)
    {
        double[] x = new double[Noise + (int)Latency + sweep.Length + Rate / 2];
        int whole = Noise + (int)Latency;
        double frac = Latency - (int)Latency;

        // the sweep moved by a fraction of a sample (windowed sinc)
        double[] moved = new double[sweep.Length + 64];
        for (int j = 0; j < moved.Length; j++)
            for (int m = -32; m <= 32; m++)
            {
                if (j - m < 0 || j - m >= sweep.Length) continue;
                double t = m - frac;
                double sinc = Math.Abs(t) < 1e-9 ? 1 : Math.Sin(Math.PI * t) / (Math.PI * t);
                moved[j] += sweep[j - m] * sinc * (0.5 + 0.5 * Math.Cos(Math.PI * t / 33));
            }

        List<double> paths = new List<double>(new double[] { 0, 1 });
        if (echoes != null) paths.AddRange(echoes);
        for (int p = 0; p < paths.Count; p += 2)
        {
            int start = whole + (int)Math.Round(paths[p] * Rate / 1000);
            for (int j = 0; j < moved.Length && start + j < x.Length; j++) x[start + j] += gain * paths[p + 1] * moved[j];
        }
        if (filters != null) foreach (double[] f in filters) Filter(x, f);

        Random r = new Random(seed);
        double sigma = snrDb >= 200 ? 0 : gain * Math.Sqrt(0.5) * Math.Pow(10, -snrDb / 20);
        float[] y = new float[x.Length];
        for (int i = 0; i < x.Length; i++) y[i] = (float)(x[i] + sigma * Gauss(r));
        return y;
    }

    static double Gauss(Random r)
    {
        return Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble());
    }

    static void Delay(string name, double[] echoes, List<double[]> filters, double snrDb)
    {
        Response r = Measure.Analyse(sweep, Record(0.3, echoes, filters, snrDb, 7), Noise);
        double ms = (r.DelaySamples - (Noise + Latency)) * 1000 / Rate;
        Check(name, r.Heard && Math.Abs(ms) < 0.2,
            "delay error " + ms.ToString("0.000") + " ms, heard " + r.Heard + ", peak/noise " + r.PeakToNoiseDb.ToString("0") + " dB");
    }

    static Response Room(List<double[]> filters)
    {
        return Measure.Analyse(sweep, Record(0.3, null, filters, 40, 11), Noise);
    }

    static string List(float[] v)
    {
        string s = "";
        foreach (float f in v) s += f.ToString("0.0") + " ";
        return s.Trim();
    }

    // Same filters with the gains played through a ten-band peaking equalizer on top.
    static List<double[]> WithEq(List<double[]> speaker, float[] gains)
    {
        List<double[]> all = new List<double[]>(speaker);
        for (int b = 0; b < 10; b++) all.Add(Peak(Response.Centres[b], 1.41, gains[b]));
        return all;
    }

    // Average band difference from 62 Hz up, overall level ignored.
    static double Apart(float[] a, float[] b)
    {
        double mean = 0, sum = 0;
        for (int i = 1; i < 10; i++) mean += (a[i] - b[i]) / 9.0;
        for (int i = 1; i < 10; i++) sum += Math.Abs(a[i] - b[i] - mean) / 9;
        return sum;
    }

    static bool WithinLimits(Response r, float[] g)
    {
        double before = 0, after = 0;
        for (int b = 0; b < 10; b++)
        {
            if (!(g[b] >= -9 && g[b] <= 4)) return false;
            if (g[b] > 0 && (b == 0 || r.BandSnrDb[b] < 10)) return false;
            if (r.BandSnrDb[b] < 10) continue;
            before += Math.Pow(10, r.BandDb[b] / 10.0);
            after += Math.Pow(10, (r.BandDb[b] + g[b]) / 10.0);
        }
        return before == 0 || 10 * Math.Log10(after / before) < 0.01;
    }

    // times: what each go of the microphone gives, NaN = not heard. calls: how many it may take.
    static void Times(string name, double want, int calls, params double[] times)
    {
        int n = 0;
        double got = Measure.Agreed(delegate { return times[n++]; });
        Check(name, (double.IsNaN(want) ? double.IsNaN(got) : Math.Abs(got - want) < 1e-9) && n == calls, got.ToString("0.00") + " ms after " + n + " goes");
    }

    static int Main()
    {
        double no = double.NaN;
        Times("two equal times", 240.8, 2, 240.8, 240.8);
        Times("two close times", 240.5, 2, 240.8, 240.2);
        Times("one outlier of three", 352.75, 3, 352.0, 339.5, 353.5);
        Times("the first is the outlier", 353.0, 3, 339.5, 352.5, 353.5);
        Times("none agree", no, 3, 240, 246, 252);
        Times("never heard", no, 2, no, no);
        Times("heard once", no, 3, 240, no, no);
        Times("one miss, then two that agree", 240, 3, no, 240, 240);

        float[] click = Measure.Click();
        double loudest = 0, rest = 0;
        for (int i = 0; i < click.Length; i++)
            if (i < Rate * 6 / 1000) loudest = Math.Max(loudest, Math.Abs(click[i])); else rest = Math.Max(rest, Math.Abs(click[i]));
        Check("click", click.Length == Rate && loudest > 0.99 && loudest <= 1 && rest > 0 && rest < 0.005, "peak " + loudest.ToString("0.000") + ", after 6 ms at most " + rest.ToString("0.0000"));

        sweep = Measure.Sweep();
        double top = 0;
        foreach (float f in sweep) top = Math.Max(top, Math.Abs(f));
        Check("sweep", Math.Abs(top - 1) < 0.001 && sweep.Length == Rate * 18 / 10,
            "peak " + top.ToString("0.0000") + ", " + (sweep.Length / (double)Rate) + " s");

        double[] room = { 5, 1.4, 13, 0.8, 27, 0.6 };
        List<double[]> small = new List<double[]>(new double[][] { HighPass(150, 0.54), HighPass(150, 1.31), Peak(3000, 1, 5) });
        Delay("clean", null, null, 300);
        Delay("echo at 5 ms louder than direct", room, null, 300);
        Delay("10 dB signal to noise", null, null, 10);
        Delay("echoes, small speaker, 10 dB", room, small, 10);
        Delay("echo 3x (9.5 dB) louder, 10 dB", new double[] { 2, 3 }, null, 10);

        Response silent = Measure.Analyse(sweep, new float[Rate * 3], Noise);
        Check("silence", !silent.Heard && List(Measure.AutoEq(silent)) == List(new float[10]), "heard " + silent.Heard);
        for (int seed = 1; seed <= 3; seed++)
        {
            Random r = new Random(seed);
            float[] hiss = new float[Rate * 3];
            for (int i = 0; i < hiss.Length; i++) hiss[i] = (float)(0.1 * Gauss(r));
            Response h = Measure.Analyse(sweep, hiss, Noise);
            Check("pure noise " + seed, !h.Heard && List(Measure.AutoEq(h)) == List(new float[10]),
                "heard " + h.Heard + ", peak/noise " + h.PeakToNoiseDb.ToString("0") + " dB");
        }

        // the sound arriving twice, half a second apart: which delay is it?
        float[] twice = Record(0.3, new double[] { 400, 0.9 }, null, 40, 5);
        Response two = Measure.Analyse(sweep, twice, Noise);
        Check("two arrivals 400 ms apart", !two.Heard, "heard " + two.Heard);

        Response boomy = Room(new List<double[]>(new double[][] { Peak(125, 1.41, 8) }));
        float[] gb = Measure.AutoEq(boomy);
        float[] boomyAfter = Room(WithEq(new List<double[]>(new double[][] { Peak(125, 1.41, 8) }), gb)).BandDb;
        double over = boomy.BandDb[2] - boomy.BandDb[5] - 3, left = boomyAfter[2] - boomyAfter[5] - 3; // target: 125 is 3 dB over 1 kHz
        Check("boomy +8 dB at 125 Hz", boomy.Heard && gb[2] < -1 && Math.Abs(left) < Math.Abs(over) && WithinLimits(boomy, gb),
            "gains " + List(gb) + "; 125 Hz over target " + over.ToString("0.0") + " dB before, " + left.ToString("0.0") + " dB after");

        Response tiny = Room(new List<double[]>(new double[][] { HighPass(150, 0.54), HighPass(150, 1.31) }));
        float[] gt = Measure.AutoEq(tiny);
        Check("tiny speaker, nothing under 150 Hz", tiny.Heard && gt[0] <= 0 && gt[1] <= 0 && gt[2] <= 0 && WithinLimits(tiny, gt), "gains " + List(gt));

        List<double[]> none = new List<double[]>();
        Response flat = Room(none);
        float[] gf = Measure.AutoEq(flat);
        double off = 0;
        float lowest = 0, highest = 0;
        for (int b = 1; b < 10; b++) { lowest = Math.Min(lowest, flat.BandDb[b]); highest = Math.Max(highest, flat.BandDb[b]); }
        Check("flat speaker reads flat", highest - lowest < 0.5, "bands " + List(flat.BandDb));
        float[] after = Room(WithEq(none, gf)).BandDb;
        float[] target = { 4, 4, 3, 1, 0, 0, -1, -2, -3, -4 };
        double level = 0;
        for (int b = 2; b <= 8; b++) level += (after[b] - target[b]) / 7.0;
        for (int b = 2; b <= 8; b++) off = Math.Max(off, Math.Abs(after[b] - target[b] - level));
        Check("flat speaker gets nearly the target", off < 1.5 && WithinLimits(flat, gf),
            "gains " + List(gf) + "; worst miss 125 Hz to 8 kHz after EQ " + off.ToString("0.0") + " dB");

        List<double[]> one = new List<double[]>(new double[][] { HighPass(90, 0.707), Peak(125, 1, 6), Peak(4000, 0.8, -5) });
        List<double[]> other = new List<double[]>(new double[][] { Peak(250, 1, -4), Peak(2000, 0.8, 5), Peak(8000, 1, 5) });
        Response ra = Room(one), rb = Room(other);
        float[] ga = Measure.AutoEq(ra), gc = Measure.AutoEq(rb);
        double was = Apart(ra.BandDb, rb.BandDb);
        double now = Apart(Room(WithEq(one, ga)).BandDb, Room(WithEq(other, gc)).BandDb);
        Check("two speakers get closer", now < was, "average difference " + was.ToString("0.0") + " dB before, " + now.ToString("0.0") + " dB after");

        // limits on made-up readings, including wild ones
        Random rnd = new Random(3);
        bool all = true;
        for (int i = 0; i < 5000; i++)
        {
            Response m = new Response();
            m.Heard = true;
            for (int b = 0; b < 10; b++)
            {
                m.BandDb[b] = (float)(rnd.NextDouble() * 60 - 30);
                m.BandSnrDb[b] = (float)(rnd.NextDouble() * 50 - 5);
            }
            all &= WithinLimits(m, Measure.AutoEq(m));
        }
        Check("limits on 5000 random readings", all, "-9 to +4 dB, no boost at 31 Hz or under 10 dB SNR, not louder");

        // a loud low rumble must show up as poor signal to noise in the low bands only
        float[] rumble = Record(0.3, null, null, 40, 9);
        for (int i = 0; i < rumble.Length; i++) rumble[i] += (float)(0.3 * Math.Sin(2 * Math.PI * 62 * i / Rate));
        Response rr = Measure.Analyse(sweep, rumble, Noise);
        float[] gr = Measure.AutoEq(rr);
        Check("62 Hz hum", rr.Heard && rr.BandSnrDb[1] < 10 && rr.BandSnrDb[5] > 30 && gr[1] <= 0,
            "SNR 62 Hz " + rr.BandSnrDb[1].ToString("0") + " dB, 1 kHz " + rr.BandSnrDb[5].ToString("0") + " dB");

        float[] rec = Record(0.3, room, small, 20, 21);
        Stopwatch w = Stopwatch.StartNew();
        Response first = Measure.Analyse(sweep, rec, Noise);
        w.Stop();
        Response again = Measure.Analyse(sweep, rec, Noise);
        Check("same answer twice", first.DelaySamples == again.DelaySamples && List(first.BandDb) == List(again.BandDb)
            && List(Measure.AutoEq(first)) == List(Measure.AutoEq(again)), "delay and gains identical");
        Check("time for one Analyse", w.ElapsedMilliseconds < 2000,
            w.ElapsedMilliseconds + " ms for " + (rec.Length / (double)Rate).ToString("0.0") + " s of recording");

        Console.WriteLine(failures + " failed");
        return failures;
    }
}
