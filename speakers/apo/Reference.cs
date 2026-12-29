// Writes the numbers HostTest compares RaveEq.dll with, from the app's own Equalizer.cs and Limiter.cs.
// With a folder and an output id it plays the app itself (Inside.cs): on, off, on, and then gone without a word.
using System;
using System.IO;
using System.Threading;
using RaveSpeakers;

static unsafe class Reference
{
    static readonly float[][] Sliders = {
        new float[] { 6, -3, 2, 0, -6, 4, 1, -2, 5, -4 }, new float[] { 8, 5, 2, -2, -4, -4, -2, 2, 5, 8 },
        new float[] { 12, 12, 12, 12, 12, 12, 12, 12, 12, 12 }, new float[] { -12, -12, -12, -12, -12, -12, -12, -12, -12, -12 },
        new float[] { 12, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, new float[] { 12, -12, 12, -12, 12, -12, 12, -12, 12, -12 } };

    static void Put(BinaryWriter file, float[] db, int rate)
    {
        double[] f = Equalizer.Filters(db, rate);
        file.Write(rate);
        file.Write(f.Length / 5);
        for (int i = 0; i < 50; i++) file.Write(i < f.Length ? f[i] : 0);
    }

    static int App(string folder, string id)
    {
        Inside.Folder = folder;
        if (!Inside.Set(id, Sliders[0], true, 44100)) return 1;     // the wrong rate: it must take the add-on's own
        Thread.Sleep(1500);
        bool worked = Inside.Working(id) && Inside.ReductionDb(id) > 0;
        Inside.Off(id);
        Thread.Sleep(500);
        bool stopped = Inside.State(id) == 0;
        Inside.Set(id, Sliders[0], true, 48000);
        Thread.Sleep(700);
        return worked && stopped && Inside.Working(id) ? 7 : 2;
    }

    static int Main(string[] args)
    {
        if (args.Length == 2) return App(args[0], args[1]);
        using (BinaryWriter file = new BinaryWriter(File.Create(args[0])))
        {
            int[] rates = { 44100, 48000, 96000, 192000 };
            file.Write(rates.Length * Sliders.Length);
            foreach (int rate in rates)
                foreach (float[] db in Sliders)
                {
                    Put(file, db, rate);
                    for (int i = 0; i < 40; i++)
                    {
                        double hz = i < 10 ? Equalizer.Centres[i] : 20 * Math.Pow(1000, (i - 10) / 29.0);
                        file.Write(hz);
                        file.Write(Equalizer.ResponseDb(db, rate, hz));
                    }
                }

            // Whole sound: what Equalizer.cs and Limiter.cs make of loud, quiet and sudden music, 6 s in stereo.
            file.Write(4);
            foreach (int rate in new int[] { 44100, 48000 })
                foreach (float[] db in new float[][] { new float[10], Sliders[0] })
                {
                    Put(file, db, rate);
                    int frames = rate * 6;
                    float[] sound = new float[frames * 2], quiet = new float[rate];
                    Random random = new Random(rate);
                    for (int i = 0; i < frames; i++)
                    {
                        double t = (double)i / rate, loud = t % 1.5 < 0.7 ? 1.6 : 0.2;
                        double tone = Math.Sin(2 * Math.PI * 55 * t) * 0.5 + Math.Sin(2 * Math.PI * 1234 * t) * 0.3;
                        double hit = i % (rate / 3) < 40 ? 1.5 : 0;
                        sound[i * 2] = (float)(loud * (tone + (random.NextDouble() - 0.5) * 0.6) + hit);
                        sound[i * 2 + 1] = (float)(loud * (tone * 0.4 + (random.NextDouble() - 0.5) * 0.9));
                    }
                    file.Write(frames);
                    foreach (float v in sound) file.Write(v);
                    Equalizer eq = new Equalizer(rate);
                    Limiter limiter = new Limiter(rate);
                    eq.SetGains(db);
                    fixed (float* p = sound, q = quiet)
                    {
                        eq.Process(q, rate / 2);        // the glide is over before the sound starts
                        for (int at = 0; at < frames; at += 480)
                        {
                            int n = Math.Min(480, frames - at);
                            eq.Process(p + at * 2, n);
                            limiter.Process(p + at * 2, n);
                        }
                    }
                    foreach (float v in sound) file.Write(v);
                }
        }
        return 0;
    }
}
