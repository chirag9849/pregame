// One test sound in, two answers out: how late a speaker is, and what its equalizer should be.
// Mono float at 48000. The reasons behind the EQ numbers are in docs\AUTO-EQ.md.
using System;
using System.Collections.Generic;

namespace RaveSpeakers
{
    sealed class Response
    {
        public static readonly float[] Centres = { 31.25f, 62.5f, 125, 250, 500, 1000, 2000, 4000, 8000, 16000 };
        public double DelaySamples;      // index in 'recorded' where Sweep()[0] (start of the lead-in) arrives, sub-sample
        public double PeakToNoiseDb;     // how clearly it was heard
        public bool Heard;               // false when too faint or ambiguous to trust the delay
        public float[] BandDb = new float[10];    // speaker + room + mic, 0 = average of 250 Hz to 4 kHz
        public float[] BandSnrDb = new float[10]; // signal over room noise after deconvolution
    }

    static class Measure
    {
        public const int Rate = 48000;

        // The lead-in wakes a Bluetooth speaker, so its fade-in does not eat the start of the sweep.
        const int Lead = Rate * 3 / 10, Body = Rate * 3 / 2;
        const double F1 = 40, F2 = 18000;

        const double DirectFraction = 0.3;   // the direct sound may be this far under the loudest echo (-10 dB)
        const double HeardDb = 24;           // pure noise peaks about 12 dB over its own median
        const int GatePre = Rate / 20, GatePost = Rate * 3 / 10, GateFft = 32768;

        static readonly float[] Target = { 4, 4, 3, 1, 0, 0, -1, -2, -3, -4 };
        // An uncalibrated webcam mic: gentle under 100 Hz and over 10 kHz.
        static readonly float[] Trust = { 0.4f, 0.8f, 1, 1, 1, 1, 1, 1, 1, 0.5f };

        public static float[] Sweep()
        {
            float[] s = new float[Lead + Body];
            uint x = 12345; // own generator, so the sound is the same every time
            for (int i = 0; i < Lead; i++)
            {
                x = unchecked(x * 1664525u + 1013904223u);
                s[i] = (float)(0.02 * ((x >> 16) / 32767.5 - 1) * Fade(i, Lead, Rate / 100, Rate / 100));
            }
            double l = Body / (double)Rate / Math.Log(F2 / F1);
            for (int i = 0; i < Body; i++)
            {
                double phase = 2 * Math.PI * F1 * l * (Math.Exp(i / (Rate * l)) - 1);
                s[Lead + i] = (float)(Math.Sin(phase) * Fade(i, Body, Rate * 30 / 1000, Rate * 5 / 1000));
            }
            return s;
        }

        // Two times this close are one. The player lets a speaker stray 4 ms before it jumps back (Player.JumpAt) and a timing adds under
        // 1 ms of its own. In the app's log two in a row on one speaker differ by 0.5 to 1.6 ms, and an odd one by 13.
        public const double AgreeMs = 5;

        // Takes times until two agree, three at most: their middle. time gives NaN when the sound was not heard. NaN: no two agree.
        public static double Agreed(Func<double> time)
        {
            List<double> heard = new List<double>();
            for (int left = 3; left > 0 && heard.Count + left >= 2; left--)
            {
                double t = time();
                if (double.IsNaN(t)) continue;
                foreach (double h in heard) if (Math.Abs(h - t) <= AgreeMs) return (h + t) / 2;
                heard.Add(t);
            }
            return double.NaN;
        }

        // One second of the test by ear, peak 1: a soft 6 ms click, then a hiss too faint to hear that keeps a Bluetooth speaker awake.
        public static float[] Click()
        {
            const int Long = Rate * 6 / 1000;
            float[] s = new float[Rate];
            uint x = 12345;
            for (int i = 0; i < Rate; i++)
            {
                x = unchecked(x * 1664525u + 1013904223u);
                s[i] = i < Long ? (float)(Math.Cos(2 * Math.PI * 2000 * (i - Long / 2) / Rate) * Fade(i, Long, Long / 2, Long / 2))
                    : (float)(0.004 * ((x >> 16) / 32767.5 - 1));
            }
            return s;
        }

        public static Response Analyse(float[] sweep, float[] recorded, int noiseSamples)
        {
            Response res = new Response();
            for (int b = 0; b < 10; b++) res.BandSnrDb[b] = -20;

            int n = 1;
            while (n < recorded.Length + sweep.Length) n *= 2;
            noiseSamples = Math.Max(0, Math.Min(noiseSamples, recorded.Length));
            int from = noiseSamples, to = recorded.Length - Lead; // the sweep must have at least begun
            if (to <= from) return res;

            double[] sr = new double[n], si = new double[n], hr = new double[n], hi = new double[n];
            for (int i = 0; i < sweep.Length; i++) sr[i] = sweep[i];
            for (int i = 0; i < recorded.Length; i++) hr[i] = recorded[i];
            Fft(sr, si, false);
            Fft(hr, hi, false);

            // Deconvolve: H = R conj(S) / (|S|^2 + eps). From here sr holds |S|^2.
            double max = 0;
            for (int k = 0; k <= n / 2; k++) max = Math.Max(max, sr[k] * sr[k] + si[k] * si[k]);
            double eps = max * 1e-6;
            for (int k = 0; k <= n / 2; k++)
            {
                double p = sr[k] * sr[k] + si[k] * si[k];
                double a = (hr[k] * sr[k] + hi[k] * si[k]) / (p + eps);
                double c = (hi[k] * sr[k] - hr[k] * si[k]) / (p + eps);
                hr[k] = a;
                hi[k] = c;
                sr[k] = p;
            }
            double hz = Rate / (double)n;

            // Delay: envelope of the impulse response (positive frequencies only). Wide soft band edges keep
            // the pulse short, and leaving out the lows keeps room rumble from blurring the onset.
            double[] er = new double[n], ei = new double[n];
            for (int k = 1; k < n / 2; k++)
            {
                double w = 2 * Band(k * hz, 150, 600, 8000, 16000);
                er[k] = hr[k] * w;
                ei[k] = hi[k] * w;
            }
            Fft(er, ei, true);
            for (int i = 0; i < n; i++) er[i] = Math.Sqrt(er[i] * er[i] + ei[i] * ei[i]);

            int top = from;
            for (int i = from; i < to; i++) if (er[i] > er[top]) top = i;
            double peak = er[top];
            if (peak < 1e-9) return res;

            // Noise floor from lags where the whole sweep still fits in the recording: later lags hear less
            // noise, which would make pure noise look like a clear peak.
            int full = Math.Min(n, Math.Max(from + Rate / 10, recorded.Length - sweep.Length));
            double[] sorted = new double[full - from];
            Array.Copy(er, from, sorted, 0, sorted.Length);
            Array.Sort(sorted);
            res.PeakToNoiseDb = Math.Min(120, 20 * Math.Log10(peak / Math.Max(sorted[sorted.Length / 2], 1e-15)));

            // Another peak nearly as loud but too far away to be a near echo: which one is the speaker?
            // Looking only 50 ms back also skips distortion products, which land 100 ms or more early.
            int first = Math.Max(from, top - Rate / 20);
            double other = 0;
            for (int i = from; i < to; i++)
                if (i < first || i > top + Rate / 10) other = Math.Max(other, er[i]);
            res.Heard = res.PeakToNoiseDb >= HeardDb && other < 0.5 * peak;

            // Direct sound, not the loudest reflection: first rise over the threshold, then up to its crest.
            int at = first;
            while (er[at] < DirectFraction * peak) at++;
            while (at + 1 < n && er[at + 1] > er[at]) at++;
            double y0 = er[(at + n - 1) % n], y1 = er[at], y2 = er[(at + 1) % n], bend = y0 - 2 * y1 + y2;
            res.DelaySamples = at + (bend < 0 ? 0.5 * (y0 - y2) / bend : 0);

            // Levels: the full-range impulse response, cut to just around the arrival so that late reverb,
            // distortion and most of the noise stay out.
            Array.Clear(er, 0, n);
            Array.Clear(ei, 0, n);
            for (int k = 1; k < n / 2; k++)
            {
                double w = Band(k * hz, 30, 40, 18000, 19000);
                er[k] = er[n - k] = hr[k] * w;
                ei[k] = hi[k] * w;
                ei[n - k] = -ei[k];
            }
            Fft(er, ei, true);
            double[] gr = new double[GateFft], gi = new double[GateFft];
            double energy = 0;
            for (int i = 0; i < GatePre + GatePost; i++)
            {
                double w = Fade(i, GatePre + GatePost, Rate / 100, Rate / 20);
                gr[i] = er[(at - GatePre + i + n) % n] * w;
                energy += w * w;
            }
            Fft(gr, gi, false);

            // Room noise, pushed through the same deconvolution and gate.
            Array.Clear(er, 0, n);
            Array.Clear(ei, 0, n);
            for (int i = 0; i < noiseSamples; i++) er[i] = recorded[i];
            Fft(er, ei, false);

            for (int b = 0; b < 10; b++)
            {
                double lo = Math.Max(45, Response.Centres[b] / 1.41421356);
                double up = Math.Min(17500, Response.Centres[b] * 1.41421356);
                if (b == 0) { lo = 40; up = 50; } // all the sweep has for the 31 Hz band

                // 1/f weights give the level a pink-noise analyser would show.
                double total = 0, weight = 0;
                for (int k = (int)Math.Ceiling(lo * GateFft / Rate); k <= up * GateFft / Rate; k++)
                {
                    total += (gr[k] * gr[k] + gi[k] * gi[k]) / k;
                    weight += 1.0 / k;
                }
                total /= weight;

                double noise = 0;
                weight = 0;
                for (int k = (int)Math.Ceiling(lo / hz); k <= up / hz; k++)
                {
                    double inverse = sr[k] / ((sr[k] + eps) * (sr[k] + eps));
                    noise += (er[k] * er[k] + ei[k] * ei[k]) / Math.Max(1, noiseSamples) * energy * inverse / k;
                    weight += 1.0 / k;
                }
                noise /= weight;

                double signal = Math.Max(total - noise, total * 0.1);
                res.BandDb[b] = (float)(10 * Math.Log10(signal + 1e-20));
                double snr = 10 * Math.Log10((Math.Max(total - noise, noise * 0.01) + 1e-20) / (noise + 1e-20));
                res.BandSnrDb[b] = (float)Math.Max(-20, Math.Min(99, snr));
            }

            float mid = 0;
            for (int b = 3; b <= 7; b++) mid += res.BandDb[b] / 5;
            for (int b = 0; b < 10; b++) res.BandDb[b] -= mid;
            return res;
        }

        // BandDb is already smoothed to one octave by Analyse, so no smoothing across bands here:
        // that would hide the very bumps a ten-band equalizer can fix.
        public static float[] AutoEq(Response r)
        {
            float[] g = new float[10];
            if (r == null || !r.Heard) return g;

            // Rolled off: walking outwards from the middle, the first band 6 dB down and all beyond it.
            // A band 3 dB down with a 6 dB down one beyond it is already on the slope, so it counts too.
            double[] mids = { r.BandDb[3], r.BandDb[4], r.BandDb[5], r.BandDb[6], r.BandDb[7] };
            Array.Sort(mids);
            double floor = mids[2] - 6;
            bool[] rolled = new bool[10];
            bool off = false;
            for (int b = 3; b >= 0; b--)
                rolled[b] = off = off || r.BandDb[b] < floor || (b > 0 && r.BandDb[b] < floor + 3 && r.BandDb[b - 1] < floor);
            off = false;
            for (int b = 6; b < 10; b++)
                rolled[b] = off = off || r.BandDb[b] < floor || (b < 9 && r.BandDb[b] < floor + 3 && r.BandDb[b + 1] < floor);

            // Overall level: the median distance from the target, so one boomy band does not drag the rest.
            List<double> diff = new List<double>();
            for (int b = 1; b < 10; b++)
                if (!rolled[b] && r.BandSnrDb[b] >= 10) diff.Add(r.BandDb[b] - Target[b]);
            if (diff.Count == 0) return g;
            diff.Sort();
            double level = (diff[(diff.Count - 1) / 2] + diff[diff.Count / 2]) / 2;

            for (int b = 0; b < 10; b++)
            {
                if (r.BandSnrDb[b] < 10) continue; // that reading is mostly room noise
                double v = level + Target[b] - r.BandDb[b];
                v *= (v < 0 ? 0.9 : 0.65) * Trust[b]; // part way only, and keener to cut than to boost
                if (b == 0 || rolled[b]) v = Math.Min(v, 0);
                g[b] = (float)Math.Max(-9, Math.Min(4, v));
            }

            // Never louder than before. Repeated because a band already at -9 cannot take its share.
            for (int pass = 0; pass < 20; pass++)
            {
                double before = 0, after = 0;
                for (int b = 0; b < 10; b++)
                {
                    if (r.BandSnrDb[b] < 10) continue;
                    before += Math.Pow(10, r.BandDb[b] / 10.0);
                    after += Math.Pow(10, (r.BandDb[b] + g[b]) / 10.0);
                }
                double louder = 10 * Math.Log10(after / before);
                if (!(louder > 0.001)) break;
                for (int b = 0; b < 10; b++) g[b] = (float)Math.Max(-9, g[b] - louder);
            }
            return g;
        }

        // Raised-cosine fade in over 'rise' samples and out over 'fall' samples.
        static double Fade(int i, int n, int rise, int fall)
        {
            if (i < rise) return 0.5 - 0.5 * Math.Cos(Math.PI * i / rise);
            if (i >= n - fall) return 0.5 - 0.5 * Math.Cos(Math.PI * (n - 1 - i) / fall);
            return 1;
        }

        // Pass band b to c, soft edges from a and out to d.
        static double Band(double f, double a, double b, double c, double d)
        {
            if (f <= a || f >= d) return 0;
            if (f < b) return 0.5 - 0.5 * Math.Cos(Math.PI * (f - a) / (b - a));
            if (f > c) return 0.5 + 0.5 * Math.Cos(Math.PI * (f - c) / (d - c));
            return 1;
        }

        // In-place radix-2 FFT. Length must be a power of two; the inverse divides by n.
        static void Fft(double[] re, double[] im, bool inverse)
        {
            int n = re.Length;
            for (int i = 1, j = 0; i < n; i++)
            {
                int bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j |= bit;
                if (i < j)
                {
                    double t = re[i]; re[i] = re[j]; re[j] = t;
                    t = im[i]; im[i] = im[j]; im[j] = t;
                }
            }
            double[] cos = new double[n / 2], sin = new double[n / 2];
            for (int k = 0; k < n / 2; k++)
            {
                double angle = (inverse ? 2 : -2) * Math.PI * k / n;
                cos[k] = Math.Cos(angle);
                sin[k] = Math.Sin(angle);
            }
            for (int len = 2; len <= n; len *= 2)
            {
                int half = len / 2, step = n / len;
                for (int i = 0; i < n; i += len)
                    for (int k = 0; k < half; k++)
                    {
                        int a = i + k, b = a + half;
                        double c = cos[k * step], s = sin[k * step];
                        double xr = re[b] * c - im[b] * s, xi = re[b] * s + im[b] * c;
                        re[b] = re[a] - xr; im[b] = im[a] - xi;
                        re[a] += xr; im[a] += xi;
                    }
            }
            if (inverse)
                for (int i = 0; i < n; i++) { re[i] /= n; im[i] /= n; }
        }
    }
}
