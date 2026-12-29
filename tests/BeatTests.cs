// Synthesises labelled tracks and scores BeatEngine on them.  Usage:
//   BeatTests                       all synthetic cases
//   BeatTests real a.f32 b.f32      44.1 kHz mono float files: prints a timeline to judge by eye
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using RaveScreen;

namespace RaveScreenTests
{
    sealed class Track
    {
        public string Name; public int Sr = 48000; public float[] X; public double Bpm;
        public List<double> Kicks = new List<double>(), Snares = new List<double>(), Drops = new List<double>();
        public List<double> Optional = new List<double>();            // acceptable but not required drops
        public List<double[]> Out = new List<double[]>(), Builds = new List<double[]>();
        public double Limit = 0.98; Random rnd = new Random(7);

        public Track(string name, double sec, double bpm) { Name = name; Bpm = bpm; X = new float[(int)(sec * Sr)]; }
        public double Beat { get { return 60 / Bpm; } }
        delegate double Osc(double t, int n);
        void Add(double at, double len, double gain, Osc f)
        {
            int s = (int)(at * Sr), n = (int)(len * Sr);
            for (int i = 0; i < n && s + i < X.Length; i++) if (s + i >= 0) X[s + i] += (float)(gain * f((double)i / Sr, i));
        }
        public void Kick(double at, double g, bool label = true)
        {
            Add(at, 0.32, g, delegate(double t, int n)
            {
                double ph = 2 * Math.PI * (48 * t + 130 * 0.028 * (1 - Math.Exp(-t / 0.028)));
                double e = Math.Min(1, t / 0.001) * Math.Exp(-t / 0.13) * Math.Min(1, (0.32 - t) / 0.02);
                return Math.Tanh(1.6 * Math.Sin(ph)) * e + (t < 0.006 ? 0.35 * (rnd.NextDouble() * 2 - 1) * (1 - t / 0.006) : 0);
            });
            if (label) Kicks.Add(at);
        }
        public void Clap(double at, double g, double len = 0.16)
        {
            double a = 0, b = 0;
            Add(at, len, g, delegate(double t, int n)
            {
                double w = rnd.NextDouble() * 2 - 1; a += 0.55 * (w - a); b += 0.13 * (a - b);
                return (a - b) * 1.6 * Math.Exp(-t / (len * 0.3)) + 0.35 * Math.Sin(2 * Math.PI * 195 * t) * Math.Exp(-t / 0.04);
            });
            Snares.Add(at);
        }
        public void Hat(double at, double g, double len = 0.05)
        {
            double p = 0, q = 0;
            Add(at, len * 3, g, delegate(double t, int n) { double w = rnd.NextDouble() * 2 - 1, h = w - p; p = w; double r = h - q; q = h; return r * 0.4 * Math.Exp(-t / len); });
        }
        // band-limited-ish saw through a one-pole filter
        public void Saw(double at, double len, double hz, double g, double cutoff, double attack = 0.004)
        {
            double y = 0, z = 0, k = 1 - Math.Exp(-2 * Math.PI * cutoff / Sr), ph = 0;
            Add(at, len, g, delegate(double t, int n)
            {
                ph += hz / Sr; ph -= Math.Floor(ph); y += k * (2 * ph - 1 - y); z += k * (y - z);
                return z * Math.Min(1, t / attack) * Math.Min(1, (len - t) / 0.01);
            });
        }
        public void Sub(double at, double len, double hz, double g, double wobble = 0)
        {
            Add(at, len, g, delegate(double t, int n)
            { return Math.Sin(2 * Math.PI * hz * t) * (wobble > 0 ? 0.55 - 0.45 * Math.Cos(2 * Math.PI * wobble * t) : 1) * Math.Min(1, t / 0.01) * Math.Min(1, (len - t) / 0.02); });
        }
        public void Chord(double at, double len, double root, double g, double cutoff, double hpHz = 200)
        {
            double[] r = { 1, 1.1892, 1.4983, 2.0, 1.003, 1.502 }; double lp = 0, hp = 0; double k = 1 - Math.Exp(-2 * Math.PI * cutoff / Sr), kh = 1 - Math.Exp(-2 * Math.PI * hpHz / Sr);
            Add(at, len, g, delegate(double t, int n)
            {
                double s = 0; for (int i = 0; i < r.Length; i++) { double p = root * r[i] * t; s += 2 * (p - Math.Floor(p)) - 1; }
                lp += k * (s / r.Length - lp); hp += kh * (lp - hp); return (lp - hp) * Math.Min(1, t / 0.02) * Math.Min(1, (len - t) / 0.03);
            });
        }
        public void Riser(double at, double len, double g)
        {
            double l = 0, h = 0;
            Add(at, len, g, delegate(double t, int n)
            {
                double u = t / len, w = rnd.NextDouble() * 2 - 1, fc = 500 * Math.Pow(16, u), k = 1 - Math.Exp(-2 * Math.PI * fc * 1.5 / Sr), kh = 1 - Math.Exp(-2 * Math.PI * fc * 0.6 / Sr);
                l += k * (w - l); h += kh * (l - h); return (l - h) * (0.12 + 0.88 * u * u);
            });
        }
        public void Roll(double at, double beats)
        {
            for (double b = 0; b < beats; ) { double u = b / beats, st = u < 0.5 ? 1 : u < 0.75 ? 0.5 : 0.25; Clap(at + b * Beat, 0.25 + 0.35 * u, 0.1); b += st; }
        }
        public void Noise(double at, double len, double g) { Add(at, len, g, delegate(double t, int n) { return rnd.NextDouble() * 2 - 1; }); }

        public enum Style { House, Techno, Dub, Garage }
        // plays full-groove beats [from, to)
        public void Groove(Style st, double t0, int from, int to, bool bass = true, bool tops = true, bool kick = true)
        {
            double B = Beat; double[] notes = { 55, 55, 65.4, 49 };
            for (int b = from; b < to; b++)
            {
                double t = t0 + b * B; int bar = b / 4, q = b % 4; double nt = notes[bar % 4];
                if (st == Style.House)
                {
                    if (kick) Kick(t, 0.75);
                    if (bass) { Saw(t + B * 0.5, B * 0.42, nt, 0.6, 500); Saw(t + B * 0.25, B * 0.2, nt, 0.35, 400); }
                    if (tops) { if (q % 2 == 1) Clap(t, 0.5); Hat(t + B * 0.5, 0.35, 0.08); for (int i = 0; i < 4; i++) Hat(t + i * B / 4, 0.1, 0.02); if (q == 0) Chord(t, B * 1.5, 220, 0.4, 3000); if (q == 2) Chord(t + B * 0.5, B, 246, 0.4, 3000); }
                }
                else if (st == Style.Techno)
                {
                    if (kick) Kick(t, 0.7);
                    if (bass && q == 0) Sub(t, 4 * B, 46, 0.38);
                    if (tops) { if (q % 2 == 1) Clap(t, 0.35); Hat(t + B * 0.5, 0.3, 0.07); for (int i = 0; i < 4; i++) { Hat(t + i * B / 4, 0.12, 0.02); Saw(t + i * B / 4, B * 0.2, 220 + 40 * ((b + i) % 3), 0.2, 1500); } }
                }
                else if (st == Style.Dub)
                {
                    if (kick) { if (q == 0) Kick(t, 0.8); if (q == 1) Kick(t + B * 0.5, 0.7); }
                    if (bass && q == 0) { Sub(t, 4 * B, nt * 0.8, 0.5, (bar % 2 == 0 ? 2 : 3) / B); Saw(t, 4 * B, nt * 1.6, 0.25, 900); }
                    if (tops) { if (q == 2) Clap(t, 0.65, 0.25); for (int i = 0; i < 2; i++) Hat(t + i * B / 2, 0.2, 0.03); }
                }
                else
                {
                    if (kick) { if (q == 0) Kick(t, 0.75); if (q == 2) Kick(t + B * 0.5, 0.65); }
                    if (bass) { Sub(t + B * 0.5, B * 0.4, nt, 0.45); if (q == 3) Sub(t + B * 0.05, B * 0.3, nt * 1.2, 0.4); }
                    if (tops) { if (q % 2 == 1) Clap(t, 0.55); for (int i = 0; i < 4; i++) Hat(t + (i + (i % 2) * 0.2) * B / 4, 0.18, 0.02); if (q == 0) Chord(t + B * 0.75, B * 0.4, 293, 0.4, 4000); }
                }
            }
        }
        public void Break(double t0, int from, int to, int buildBeats, double silentBeats)
        {
            double B = Beat; for (int b = from; b < to - silentBeats; b += 8) Chord(t0 + b * B, Math.Min(8, to - silentBeats - b) * B, 196 + 24 * ((b / 8) % 2), 0.6, 1800, 250);
            if (buildBeats > 0) { double s = t0 + (to - buildBeats) * B, l = (buildBeats - silentBeats) * B; Riser(s, l, 1.0); Roll(s, buildBeats - silentBeats); Builds.Add(new double[] { s, s + l }); }
            Out.Add(new double[] { t0 + from * B, t0 + (to - silentBeats) * B });
        }
        // one-pole x3 high-pass over a stretch: a DJ killing the low EQ
        public void Kill(double a, double b)
        {
            double k = 1 - Math.Exp(-2 * Math.PI * 260 / Sr); double[] s = new double[4];
            int ia = (int)(a * Sr), ib = (int)(b * Sr);
            for (int i = ia; i < ib && i < X.Length; i++) { double x = X[i]; for (int j = 0; j < 4; j++) { s[j] += k * (x - s[j]); x -= s[j]; } X[i] = (float)x; }
            Kicks.RemoveAll(delegate(double t) { return t >= a - 0.01 && t < b - 0.01; }); Out.Add(new double[] { a, b });
        }
        public Track Master(double gain)
        {
            // bus compressor + clipper, then the final level
            double env = 0; for (int i = 0; i < X.Length; i++)
            {
                double x = X[i] * 1.5, a = Math.Abs(x); env += (a - env) * (a > env ? 0.004 : 0.00012);
                double g = env > 0.45 ? Math.Pow(0.45 / env, 0.5) : 1; X[i] = (float)(Math.Tanh(x * g * 1.3) * gain);
            }
            return this;
        }
    }

    static class Program
    {
        delegate Track Maker(); static bool Debug;
        static Track House(string name, double gain, int sr, double bpm)
        {
            Track t = new Track(name, 1, bpm); t.Sr = sr; double B = t.Beat; t.X = new float[(int)(sr * (B * 288 + 2))];
            t.Groove(Track.Style.House, 0.5, 0, 32, false); t.Groove(Track.Style.House, 0.5, 32, 128); t.Break(0.5, 128, 192, 32, 1);
            t.Groove(Track.Style.House, 0.5, 192, 288); t.Drops.Add(0.5 + 192 * B); return t.Master(gain);
        }
        static Track Techno()
        {
            Track t = new Track("techno 135 sustained sub", 145, 135); double B = t.Beat;
            t.Groove(Track.Style.Techno, 0.3, 0, 128); t.Break(0.3, 128, 176, 16, 0); t.Groove(Track.Style.Techno, 0.3, 176, 320); t.Drops.Add(0.3 + 176 * B); return t.Master(0.9);
        }
        static Track Dub(string name, Track.Style st, double bpm)
        {
            Track t = new Track(name, 1, bpm); double B = t.Beat; t.X = new float[(int)(t.Sr * (B * 272 + 1))];
            t.Groove(st, 0.4, 0, 96); t.Break(0.4, 96, 144, 32, 2); t.Groove(st, 0.4, 144, 272); t.Drops.Add(0.4 + 144 * B); return t.Master(0.9);
        }
        static Track Loop(Track.Style st, double bpm)
        { Track t = new Track("steady loop " + st, 75, bpm); t.Groove(st, 0.2, 0, (int)(74 / t.Beat)); return t.Master(0.9); }
        static Track Fills()
        {
            Track t = new Track("1-beat fills every 8 beats", 1, 126); double B = t.Beat; t.X = new float[(int)(t.Sr * (B * 160 + 1))];
            for (int b = 0; b < 160; b++) if (b % 8 != 7) t.Groove(Track.Style.House, 0.2, b, b + 1); else { for (int i = 0; i < 4; i++) t.Clap(0.2 + (b + i * 0.25) * B, 0.5, 0.1); }
            return t.Master(0.9);
        }
        static Track Eq()
        {
            Track t = new Track("DJ bass kill 16 beats, x2", 1, 124); double B = t.Beat; t.X = new float[(int)(t.Sr * (B * 200 + 1))];
            t.Groove(Track.Style.House, 0.2, 0, 200); t.Master(0.9); t.Kill(0.2 + 80 * B, 0.2 + 96 * B); t.Kill(0.2 + 144 * B, 0.2 + 160 * B); t.Drops.Add(0.2 + 96 * B); t.Drops.Add(0.2 + 160 * B); return t;
        }
        static Track TwoDrops()
        {
            // ambient intro straight into the first drop, a kick still running in the build, then a one-bar cut
            Track t = new Track("cold ambient intro, then drop", 1, 128); double B = t.Beat; t.X = new float[(int)(t.Sr * (B * 288 + 1))];
            t.Break(0.2, 0, 64, 32, 0); t.Groove(Track.Style.House, 0.2, 64, 192); t.Break(0.2, 192, 224, 16, 0); t.Groove(Track.Style.House, 0.2, 224, 288);
            t.Drops.Add(0.2 + 64 * B); t.Drops.Add(0.2 + 224 * B); return t.Master(0.9);
        }
        static Track Ambient()
        {
            Track t = new Track("ambient / noise / speech-like", 90, 0); Random r = new Random(3);
            for (int i = 0; i < 5; i++) t.Chord(i * 7, 7.2, 98 + 20 * (i % 3), 0.5, 900, 60);
            t.Noise(35, 15, 0.2);
            for (double s = 50; s < 88; ) { double l = 0.08 + r.NextDouble() * 0.25; t.Saw(s, l, 105 + r.NextDouble() * 60, 0.5, 1800, 0.02); if (r.Next(3) == 0) t.Hat(s + l, 0.2, 0.05); s += l + (r.Next(8) == 0 ? 0.5 + r.NextDouble() : 0.04 + r.NextDouble() * 0.1); }
            t.Snares.Clear(); return t;
        }
        static Track Gaps()
        {
            Track t = new Track("silence gaps 4 s", 1, 125); double B = t.Beat; t.X = new float[(int)(t.Sr * 78)];
            t.Groove(Track.Style.House, 3, 0, 48); t.Groove(Track.Style.House, 3 + 48 * B + 4, 0, 48); t.Groove(Track.Style.House, 3 + 96 * B + 8, 0, 32); return t.Master(0.9);
        }

        static string Score(Track t)
        {
            BeatEngine e = new BeatEngine(); int chunk = t.Sr / 100; float[] buf = new float[chunk]; double dt = 0.01;
            List<double> k = new List<double>(), ks = new List<double>(), d = new List<double>(), dp = new List<double>(); AudioFrame p = e.Read(0);
            double bpmErr = 0, phErr = 0; int nb = 0, np = 0, ki = 0; double steadyBuild = 0, buildMax = 0, eFull = 0, eOut = 0; int nf = 0, no = 0, ns = 0, brk = 0, brkBad = 0, sil = 0, snOk = 0, sn = 0, idx = 0; string ixAt = ""; double cpu = 0;
            HashSet<int> snHit = new HashSet<int>(); long alloc = 0;
            for (int i = 0; i + chunk <= t.X.Length; i += chunk)
            {
                double now = (double)(i + chunk) / t.Sr; Array.Copy(t.X, i, buf, 0, chunk);
                long a0 = GC.GetAllocatedBytesForCurrentThread(), s = Stopwatch.GetTimestamp(); e.Push(buf, chunk, t.Sr); AudioFrame f = e.Read(dt); cpu += Stopwatch.GetTimestamp() - s; alloc += GC.GetAllocatedBytesForCurrentThread() - a0;
                if (f.KickCount != p.KickCount) k.Add(now); if (k.Count > ks.Count) ks.Add(0); if (k.Count > 0 && now - k[k.Count - 1] < 0.06) ks[k.Count - 1] = f.KickStrength;
                if (f.SnareCount != p.SnareCount) { sn++; for (int j = 0; j < t.Snares.Count; j++) if (now - t.Snares[j] > -0.005 && now - t.Snares[j] < 0.07) snHit.Add(j); }
                if (f.DropCount != p.DropCount) { d.Add(now); dp.Add(f.DropPower); }
                bool inOut = false, inBuild = false, near = false; foreach (double[] o in t.Out) { if (now > o[0] + 4 && now < o[1]) inOut = true; if (now > o[0] - 1 && now < o[1] + 3) near = true; }
                foreach (double[] o in t.Builds) if (now > o[0] && now < o[1] + 0.2) inBuild = true;
                if (inBuild) buildMax = Math.Max(buildMax, f.BuildUp); else if (!near && now > 6) steadyBuild = Math.Max(steadyBuild, f.BuildUp);
                if (inOut) { eOut += f.Energy; no++; if (f.Breakdown) brk++; } else if (!near && now > 10) { eFull += f.Energy; nf++; if (f.Breakdown) brkBad++; }
                if (f.Silent) sil++;
                if (t.Bpm > 0 && now > 10 && f.Bpm > 0) { bpmErr += Math.Abs(f.Bpm / t.Bpm - 1); nb++; }
                while (ki < t.Kicks.Count && t.Kicks[ki] < now - dt) ki++;
                if (f.BeatIndex < p.BeatIndex || f.BeatIndex > p.BeatIndex + 1 || (f.BeatIndex == p.BeatIndex && f.BeatPhase < p.BeatPhase - 1e-4)) { idx++; ixAt = string.Format("@{0:0.00}s {1}+{2:0.00}->{3}+{4:0.00}", now, p.BeatIndex, p.BeatPhase, f.BeatIndex, f.BeatPhase); }
                p = f; ns++;
                if (t.Bpm > 0 && now > 12)
                {
                    double off = t.Kicks.Count > 0 ? t.Kicks[0] : 0, ph = (now - off) / t.Beat; ph -= Math.Floor(ph); double er = f.BeatPhase - ph; er -= Math.Round(er); phErr += Math.Abs(er) * t.Beat; np++;
                }
            }
            int hit = 0; double lat = 0; bool[] used = new bool[k.Count];
            foreach (double q in t.Kicks) for (int j = 0; j < k.Count; j++) if (!used[j] && k[j] - q > -0.01 && k[j] - q < 0.07) { used[j] = true; hit++; lat += k[j] - q; break; }
            double sT = 0, sF = 0; for (int j = 0; j < k.Count; j++) if (used[j]) sT += ks[j] / Math.Max(1, hit); else sF += ks[j] / Math.Max(1, k.Count - hit);
            int dh = 0; StringBuilder ds = new StringBuilder(); bool[] du = new bool[d.Count];
            foreach (double q in t.Drops) { string r = " MISSED"; for (int j = 0; j < d.Count; j++) if (!du[j] && d[j] - q > -0.02 && d[j] - q < 0.15) { du[j] = true; dh++; r = string.Format(" {0:0}ms p{1:0.00}", (d[j] - q) * 1000, dp[j]); break; } ds.Append(r); }
            StringBuilder fd = new StringBuilder(); int nfd = 0; for (int j = 0; j < d.Count; j++) if (!du[j]) { nfd++; fd.AppendFormat(" @{0:0.0}s p{1:0.00}", d[j], dp[j]); }
            snOk = snHit.Count; if (Debug) { ds.Append(" miss:"); foreach (double q in t.Kicks) { bool h = false; foreach (double v in k) if (v - q > -0.01 && v - q < 0.07) h = true; if (!h) ds.AppendFormat(" {0:0.0}", q); } }
            return string.Format("{0,-31} kick {1,3}/{2,-3} fp{3,-3} {4,3:0}ms str {24:0.00}/{25:0.00} | snare {5,3:0}% n{6,-3} | bpm err {7,5:0.00}% phase {8,3:0}ms conf {9:0.00} | drops {10}/{11}{12} false {13}{14} | build in {15:0.00} out {16:0.00} | E full {17:0.00} bd {18:0.00} brk {19,3:0}%/{20:0}% sil {21:0}% | cpu {22:0.00}ms/s alloc {23} beat-step errors {26} {27}",
                t.Name, hit, t.Kicks.Count, k.Count - hit, hit > 0 ? lat / hit * 1000 : 0, t.Snares.Count > 0 ? 100.0 * snOk / t.Snares.Count : 0, sn, nb > 0 ? 100 * bpmErr / nb : 0, np > 0 ? 1000 * phErr / np : 0, p.BeatConfidence,
                dh, t.Drops.Count, ds, nfd, fd, buildMax, steadyBuild, nf > 0 ? eFull / nf : 0, no > 0 ? eOut / no : 0, no > 0 ? 100.0 * brk / no : 0, nf > 0 ? 100.0 * brkBad / nf : 0, 100.0 * sil / ns, cpu / Stopwatch.Frequency * 1000 / (t.X.Length / (double)t.Sr), alloc, sT, sF, idx, ixAt);
        }

        static string Real(string path, bool full)
        {
            byte[] raw = File.ReadAllBytes(path); float[] x = new float[raw.Length / 4]; Buffer.BlockCopy(raw, 0, x, 0, x.Length * 4);
            BeatEngine e = new BeatEngine(); int c = 441; float[] b = new float[c]; AudioFrame p = e.Read(0); StringBuilder s = new StringBuilder(), dr = new StringBuilder();
            int k0 = 0, s0 = 0; double en = 0, bu = 0, lp = 0, lo = 0, pw = 0; int brk = 0, n = 0; double z = 0; List<double> kt = new List<double>(), kp = new List<double>(), kh = new List<double>(), kst = new List<double>();
            for (int i = 0; i + c <= x.Length; i += c)
            {
                Array.Copy(x, i, b, 0, c); e.Push(b, c, 44100); AudioFrame f = e.Read(0.01); double t = (i + c) / 44100.0;
                for (int j = 0; j < c; j++) { z += (b[j] - z) * 0.0185; lp += (z - lp) * 0.0185; lo += lp * lp; pw += b[j] * b[j]; }
                if (kst.Count > 0 && t - kt[kt.Count - 1] < 0.06) kst[kst.Count - 1] = f.KickStrength;
                if (f.KickCount != p.KickCount) { kst.Add(0); kh.Add(f.BeatPhase); kt.Add(t); double ph = f.BeatPhase; if (ph > 0.5) ph -= 1; kp.Add(Math.Abs(ph)); }
                if (f.DropCount != p.DropCount) dr.AppendFormat(" {0:0.00}s(p{1:0.00})", t, f.DropPower);
                en += f.Energy; bu = Math.Max(bu, f.BuildUp); if (f.Breakdown) brk++; n++; p = f;
                if (n == 200)
                {
                    if (full) s.AppendFormat("  {0,5:0} low {1,5:0.0} all {2,5:0.0} E {3:0.00} build {4:0.00} {5} bpm {6:0.0} c{7:0.00} k{8} s{9}\n", t, 10 * Math.Log10(lo / 88200 + 1e-9), 10 * Math.Log10(pw / 88200 + 1e-9), en / n, bu, brk > n / 2 ? "BRK" : "   ", f.Bpm, f.BeatConfidence, f.KickCount - k0, f.SnareCount - s0);
                    k0 = f.KickCount; s0 = f.SnareCount; n = 0; en = bu = lo = pw = 0; brk = 0;
                }
            }
            StringBuilder hs = new StringBuilder("  phase:"); for (int q = 0; q < 8; q++) { int c8 = 0; double st = 0; for (int j = 0; j < kh.Count; j++) if ((int)Math.Floor(kh[j] * 8 + 0.5) % 8 == q) { c8++; st += kst[j]; } hs.AppendFormat(" {0}:{1:0.00}", c8, st / Math.Max(1, c8)); } s.Append(hs.ToString() + "\n");
            int on = 0; foreach (double q in kp) if (q < 0.12) on++;
            return string.Format("{0,-24} {1,4:0}s bpm {2:0.00} conf {3:0.00} kicks {4} ({5:0}% on beat) drops:{6}\n{7}", Path.GetFileNameWithoutExtension(path), x.Length / 44100.0, p.Bpm, p.BeatConfidence, p.KickCount, 100.0 * on / Math.Max(1, kp.Count), dr, s);
        }

        static readonly System.Reflection.BindingFlags BF = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        static double Fld(BeatEngine e, string n) { return Convert.ToDouble(typeof(BeatEngine).GetField(n, BF).GetValue(e)); }
        // per-step internals of one stretch of a real file
        static void Zoom(string path, double t0, double t1, double step)
        {
            int sr = 44100, no; float[] x;
            if (int.TryParse(path, out no)) { Track tr = Cases()[no](); x = tr.X; sr = tr.Sr; }     // a number picks a synthetic case
            else { byte[] raw = File.ReadAllBytes(path); x = new float[raw.Length / 4]; Buffer.BlockCopy(raw, 0, x, 0, x.Length * 4); }
            BeatEngine e = new BeatEngine(); int c = sr / 100; float[] b = new float[c]; AudioFrame p = e.Read(0); double next = t0, lm = -200, lv = -200; string ev = "";
            for (int i = 0; i + c <= x.Length && i < t1 * sr; i += c)
            {
                Array.Copy(x, i, b, 0, c); e.Push(b, c, sr); AudioFrame f = e.Read(0.01); double t = (i + c) / (double)sr;
                lm = Math.Max(lm, Fld(e, "lowDb")); lv = Math.Max(lv, Fld(e, "levelDb"));
                if (f.KickCount != p.KickCount) ev += string.Format(" K{0:0.00}", f.KickStrength); if (f.SnareCount != p.SnareCount) ev += " s"; if (f.DropCount != p.DropCount) ev += " DROP"; p = f; if (t < t0) { ev = ""; lm = lv = -200; }
                if (t < next) continue; next += step;
                Console.WriteLine("{0:0.00} low {1:0.0} ref {2:0.0} avg {3:0.0} out {4:0.00} | lev {5:0.0} ref {6:0.0} | build {7:0.00} raw {8:0.00} ph {9:0.00}{10}", t, lm, Fld(e, "lowRef"), Fld(e, "lowAvg"), Fld(e, "lowOut"), lv, Fld(e, "levelRef"), f.BuildUp, Fld(e, "buildRaw"), f.BeatPhase, ev);
                ev = ""; lm = lv = -200;
            }
        }

        // loopback stops calling Push in silence; two threads hammer Push and Read afterwards
        static string Stall()
        {
            Track t = Loop(Track.Style.House, 124); BeatEngine e = new BeatEngine(); int c = 480; float[] b = new float[c]; AudioFrame f = e.Read(0);
            double silentAt = -1; int half = 20 * t.Sr;
            for (int i = 0; i < half; i += c) { Array.Copy(t.X, i, b, 0, c); e.Push(b, c, t.Sr); f = e.Read(0.01); }
            for (int i = 0; i < 400; i++) { f = e.Read(0.01); if (f.Silent && silentAt < 0) silentAt = (i + 1) * 0.01; }
            int k0 = f.KickCount, d0 = f.DropCount; double back = -1;
            for (int i = half; i < 2 * half; i += c) { Array.Copy(t.X, i, b, 0, c); e.Push(b, c, t.Sr); f = e.Read(0.01); if (back < 0 && !f.Silent) back = (i - half + c) / (double)t.Sr; }
            string r = string.Format("push stall 4 s: silent after {0:0.00}s, awake after {1:0.00}s, kicks after {2} (41 true), drops {3}", silentAt, back, f.KickCount - k0, f.DropCount - d0);
            bool bad = false; System.Threading.Thread rd = new System.Threading.Thread(delegate() { for (int i = 0; i < 200000; i++) { AudioFrame q = e.Read(0.0001); if (float.IsNaN(q.BeatPhase) || q.BeatPhase < 0 || q.BeatPhase >= 1 || float.IsNaN(q.Energy)) bad = true; } });
            rd.Start(); for (int i = 0; i < half; i += c) { Array.Copy(t.X, i, b, 0, c); e.Push(b, c, i % 9600 == 0 ? 44100 : 48000); } rd.Join();
            return r + ", threaded + rate flips " + (bad ? "BAD" : "ok");
        }

        static Maker[] Cases()
        {
            return new Maker[] {
                delegate { return House("house 124 breakdown+riser+drop", 0.95, 48000, 124); }, delegate { return House("same, master -20 dB, 44.1k", 0.095, 44100, 124); },
                delegate { return House("house 128 at 96k", 0.9, 96000, 128); }, Techno, delegate { return Dub("dubstep 140 half-time", Track.Style.Dub, 140); }, delegate { return Dub("garage 132 2-step", Track.Style.Garage, 132); },
                delegate { return Loop(Track.Style.House, 124); }, delegate { return Loop(Track.Style.Techno, 138); }, delegate { return Loop(Track.Style.Dub, 140); }, delegate { return Loop(Track.Style.House, 100); },
                Fills, Eq, TwoDrops, Ambient, Gaps };
        }

        static void Main(string[] a)
        {
            Debug = a.Length == 1 && a[0] == "debug";
            if (a.Length == 5 && a[0] == "zoom") { Zoom(a[1], double.Parse(a[2]), double.Parse(a[3]), double.Parse(a[4])); return; }
            if (a.Length > 1 && a[0].StartsWith("real"))
            {
                string[] r = new string[a.Length]; Parallel.For(1, a.Length, delegate(int i) { r[i] = Real(a[i], a[0] == "realfull"); });
                for (int i = 1; i < a.Length; i++) Console.Write(r[i]); return;
            }
            Maker[] m = Cases();
            string[] o = new string[m.Length]; Parallel.For(0, m.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, delegate(int i) { o[i] = Score(m[i]()); });
            foreach (string s in o) Console.WriteLine(s);
            Console.WriteLine(Stall());
        }
    }
}
