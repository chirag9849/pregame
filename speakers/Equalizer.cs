// Ten band graphic equalizer for one speaker. SetGains runs on the window thread, Process on the audio thread.
using System;

namespace RaveSpeakers
{
    sealed class Equalizer
    {
        public const int Bands = 10;
        public const float MaxDb = 12f;
        public static readonly float[] Centres = { 31.25f, 62.5f, 125f, 250f, 500f, 1000f, 2000f, 4000f, 8000f, 16000f };

        const double Q = 1.41;          // one octave
        const double MaxBandDb = 24;    // limit for one filter after the overlap correction
        const int MaxRun = 256;         // frames between clean-ups of the filter memory
        const double GlideSeconds = 0.030;

        struct Filter
        {
            public double B0, B1, B2, A1, A2;
            public double D0, D1, D2, E1, E2;       // change per frame while gliding
            public double L1, L2, R1, R2;           // memory, transposed direct form II

            // At 0 dB the zeros equal the poles. Once the memory has rung out too, the filter can be skipped.
            public bool Idle()
            {
                return B0 == 1 && B1 == A1 && B2 == A2 && L1 == 0 && L2 == 0 && R1 == 0 && R2 == 0;
            }
        }

        readonly int rate, glideFrames;
        readonly float[] sliders = new float[Bands];
        readonly Filter[] filters;
        volatile Filter[] wanted;       // coefficients the sliders ask for; replaced whole, never edited
        Filter[] heading;               // the "wanted" the audio thread is gliding to
        int glide;                      // frames of glide left

        public Equalizer(int sampleRate)
        {
            rate = sampleRate;
            glideFrames = (int)(GlideSeconds * rate);
            wanted = heading = Build(new double[Usable(rate)], rate);
            filters = (Filter[])heading.Clone();
        }

        public void SetGains(float[] db)
        {
            Take(db, sliders);
            wanted = Build(Solve(sliders, rate), rate);
        }

        // Coefficients are ramped every frame: stepping them in blocks is audible as zipper noise. Any point between
        // two stable filters is stable, so the ramp cannot blow up.
        public unsafe void Process(float* stereo, int frames)
        {
            Filter[] next = wanted;
            if (next != heading)
            {
                heading = next;
                glide = glideFrames;
                for (int j = 0; j < filters.Length; j++)
                {
                    filters[j].D0 = (next[j].B0 - filters[j].B0) / glide;
                    filters[j].D1 = (next[j].B1 - filters[j].B1) / glide;
                    filters[j].D2 = (next[j].B2 - filters[j].B2) / glide;
                    filters[j].E1 = (next[j].A1 - filters[j].A1) / glide;
                    filters[j].E2 = (next[j].A2 - filters[j].A2) / glide;
                }
            }
            while (frames > 0)
            {
                int n = Math.Min(frames, MaxRun);
                if (glide > 0) n = Math.Min(n, glide);
                for (int j = 0; j < filters.Length; j++)
                    if (glide > 0 || !filters[j].Idle()) Run(ref filters[j], stereo, n);
                if (glide > 0 && (glide -= n) == 0) Land();
                stereo += n * 2;
                frames -= n;
            }
        }

        // End of a glide: take the exact target, so rounding in the ramp does not stay.
        void Land()
        {
            for (int j = 0; j < filters.Length; j++)
            {
                filters[j].B0 = heading[j].B0; filters[j].B1 = heading[j].B1; filters[j].B2 = heading[j].B2;
                filters[j].A1 = heading[j].A1; filters[j].A2 = heading[j].A2;
                filters[j].D0 = filters[j].D1 = filters[j].D2 = filters[j].E1 = filters[j].E2 = 0;
            }
        }

        sealed class Drawn { public float[] Sliders; public int Rate; public Filter[] Filters; }
        static volatile Drawn drawn;    // a curve is asked for point by point, so the last solution is kept

        public static double ResponseDb(float[] db, int sampleRate, double hz)
        {
            float[] set = new float[Bands];
            Take(db, set);
            Drawn last = drawn;
            bool same = last != null && last.Rate == sampleRate;
            for (int i = 0; same && i < Bands; i++) same = last.Sliders[i] == set[i];
            if (!same)
            {
                last = new Drawn();
                last.Sliders = set;
                last.Rate = sampleRate;
                last.Filters = Build(Solve(set, sampleRate), sampleRate);
                drawn = last;
            }
            double sum = 0;
            for (int j = 0; j < last.Filters.Length; j++) sum += Gain(ref last.Filters[j], 2 * Math.PI * hz / sampleRate);
            return sum;
        }

        // The finished filters as plain numbers, b0 b1 b2 a1 a2 each, for the add-on inside Windows.
        public static double[] Filters(float[] db, int sampleRate)
        {
            float[] set = new float[Bands];
            Take(db, set);
            Filter[] built = Build(Solve(set, sampleRate), sampleRate);
            double[] numbers = new double[built.Length * 5];
            for (int j = 0; j < built.Length; j++)
                new[] { built[j].B0, built[j].B1, built[j].B2, built[j].A1, built[j].A2 }.CopyTo(numbers, j * 5);
            return numbers;
        }

        // NaN keeps the old value.
        static void Take(float[] from, float[] to)
        {
            for (int i = 0; i < Bands && i < from.Length; i++)
                if (!float.IsNaN(from[i])) to[i] = Math.Max(-MaxDb, Math.Min(MaxDb, from[i]));
        }

        static Filter[] Build(double[] gains, int sampleRate)
        {
            Filter[] built = new Filter[gains.Length];
            for (int j = 0; j < gains.Length; j++) Design(ref built[j], j, sampleRate, gains[j]);
            return built;
        }

        // Bands too close to half the sample rate are left out.
        static int Usable(int sampleRate)
        {
            int n = 0;
            while (n < Bands && Centres[n] <= 0.45 * sampleRate) n++;
            return n;
        }

        // Neighbouring bands overlap, so find the filter gains whose total is the slider value at every centre.
        // The dB response is close to linear in the gain: solve with one fixed matrix, then repeat on what is left over.
        static double[] Solve(float[] db, int sampleRate)
        {
            int n = Usable(sampleRate);
            Filter f = new Filter();
            double[] w = new double[n], gains = new double[n];
            double[,] perDb = new double[n, n];     // [centre, filter]
            for (int i = 0; i < n; i++) w[i] = 2 * Math.PI * Centres[i] / sampleRate;
            for (int j = 0; j < n; j++)
            {
                Design(ref f, j, sampleRate, 6);
                for (int i = 0; i < n; i++) perDb[i, j] = Gain(ref f, w[i]) / 6;
            }
            for (int pass = 0; pass < 8; pass++)
            {
                double[] error = new double[n];
                for (int i = 0; i < n; i++) error[i] = db[i];
                for (int j = 0; j < n; j++)
                {
                    Design(ref f, j, sampleRate, gains[j]);
                    for (int i = 0; i < n; i++) error[i] -= Gain(ref f, w[i]);
                }
                Linear((double[,])perDb.Clone(), error);
                for (int j = 0; j < n; j++) gains[j] = Math.Max(-MaxBandDb, Math.Min(MaxBandDb, gains[j] + error[j]));
            }
            // Exactly 0 lets Process skip the filter.
            for (int j = 0; j < n; j++) if (Math.Abs(gains[j]) < 0.01) gains[j] = 0;
            return gains;
        }

        // Gaussian elimination, answer left in y. No pivoting: each band is strongest at its own centre.
        static void Linear(double[,] m, double[] y)
        {
            int n = y.Length;
            for (int k = 0; k < n; k++)
                for (int i = k + 1; i < n; i++)
                {
                    double r = m[i, k] / m[k, k];
                    for (int j = k; j < n; j++) m[i, j] -= r * m[k, j];
                    y[i] -= r * y[k];
                }
            for (int i = n - 1; i >= 0; i--)
            {
                for (int j = i + 1; j < n; j++) y[i] -= m[i, j] * y[j];
                y[i] /= m[i, i];
            }
        }

        // RBJ cookbook. The end bands are shelves, cornered half an octave inwards so they reach their own centre.
        static void Design(ref Filter f, int band, int sampleRate, double db)
        {
            bool low = band == 0, high = band == Bands - 1;
            double hz = Centres[band] * (low ? Math.Sqrt(2) : high ? Math.Sqrt(0.5) : 1);
            double w = 2 * Math.PI * hz / sampleRate, c = Math.Cos(w), a = Math.Pow(10, db / 40);
            double b0, b1, b2, a0, a1, a2;
            if (low || high)
            {
                double s = low ? 1 : -1;    // a high shelf is the low shelf with the cosine terms mirrored
                double k = 2 * Math.Sqrt(a) * Math.Sin(w) * Math.Sqrt(0.5);    // slope 1
                b0 = a * (a + 1 - s * (a - 1) * c + k);
                b1 = s * 2 * a * (a - 1 - s * (a + 1) * c);
                b2 = a * (a + 1 - s * (a - 1) * c - k);
                a0 = a + 1 + s * (a - 1) * c + k;
                a1 = s * -2 * (a - 1 + s * (a + 1) * c);
                a2 = a + 1 + s * (a - 1) * c - k;
            }
            else
            {
                double alpha = Math.Sin(w) / (2 * Q);
                b0 = 1 + alpha * a;
                b1 = a1 = -2 * c;
                b2 = 1 - alpha * a;
                a0 = 1 + alpha / a;
                a2 = 1 - alpha / a;
            }
            f.B0 = b0 / a0; f.B1 = b1 / a0; f.B2 = b2 / a0; f.A1 = a1 / a0; f.A2 = a2 / a0;
        }

        // Response of one filter in dB at w radians per sample.
        static double Gain(ref Filter f, double w)
        {
            double c1 = Math.Cos(w), s1 = Math.Sin(w), c2 = Math.Cos(2 * w), s2 = Math.Sin(2 * w);
            double nr = f.B0 + f.B1 * c1 + f.B2 * c2, ni = f.B1 * s1 + f.B2 * s2;
            double dr = 1 + f.A1 * c1 + f.A2 * c2, di = f.A1 * s1 + f.A2 * s2;
            return 10 * Math.Log10((nr * nr + ni * ni) / (dr * dr + di * di));
        }

        static unsafe void Run(ref Filter f, float* p, int frames)
        {
            double b0 = f.B0, b1 = f.B1, b2 = f.B2, a1 = f.A1, a2 = f.A2;
            double d0 = f.D0, d1 = f.D1, d2 = f.D2, e1 = f.E1, e2 = f.E2;
            double l1 = f.L1, l2 = f.L2, r1 = f.R1, r2 = f.R2;
            for (float* end = p + frames * 2; p < end; p += 2)
            {
                b0 += d0; b1 += d1; b2 += d2; a1 += e1; a2 += e2;
                double l = p[0], r = p[1];
                double yl = b0 * l + l1, yr = b0 * r + r1;
                l1 = b1 * l - a1 * yl + l2;
                r1 = b1 * r - a1 * yr + r2;
                l2 = b2 * l - a2 * yl;
                r2 = b2 * r - a2 * yr;
                p[0] = (float)yl;
                p[1] = (float)yr;
            }
            f.B0 = b0; f.B1 = b1; f.B2 = b2; f.A1 = a1; f.A2 = a2;
            f.L1 = Keep(l1); f.L2 = Keep(l2); f.R1 = Keep(r1); f.R2 = Keep(r2);
        }

        // Drops a dead tail before it turns into slow denormal numbers, and a NaN or infinity that came in with the audio.
        static double Keep(double v)
        {
            double size = Math.Abs(v);
            return size > 1e-9 && size < 1e12 ? v : 0;
        }
    }
}
