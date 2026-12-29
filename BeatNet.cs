using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
namespace RaveScreen {
  // Says where the beats are. Times are in seconds of sound heard so far. before: the last beat at or before t; after: the one that follows it;
  // sure: 0..1, how far to trust them. False while it knows no beat. BeatNet is one; anything that knows the song better can be another (see Beats.Outside).
  public interface IBeatClock { bool At(double t, out double before, out double after, out float sure); }
  // Finds the beat by reading the last 10 seconds again and again, every two seconds while all is steady, more often when not. Each reading marks how surely every moment is a beat. From
  // that the best chain of beats is built, which may start afresh when another song or another speed begins, and the chain's last beats say where the next ones fall.
  // The reading is done by "Beat This!" (small model, MIT licence, Institute of Computational Perception, JKU Linz) through ONNX Runtime (MIT, Microsoft).
  // It works on its own low-priority thread, one core at most. If the two files are missing or do not load, Ready stays false and the app carries on without it.
  public sealed class BeatNet : IBeatClock {
    const int Rate = 22050, Hop = 441, Fft = 1024, Mels = 128, Frames = 501; const double Fps = 50;
    readonly object gate = new object(); readonly AutoResetEvent wake = new AutoResetEvent(false); volatile bool closing; Thread thread;
    // sound in, resampled to 22050 Hz
    int inRate; readonly float[] hist = new float[512]; long inCount; double step, nextOut; float[] kernel; int taps; const int Phases = 256;
    readonly float[] ring = new float[Fft]; long outCount; int toHop;
    readonly float[] mel = new float[Frames * Mels], power = new float[Frames]; long frames; double quiet; long nextRun, soundFrom, began; int epoch; double origin;
    readonly float[] win = new float[Fft], re = new float[Fft], im = new float[Fft], cos = new float[Fft / 2], sin = new float[Fft / 2]; readonly int[] rev = new int[Fft]; readonly float[] fb; readonly int[] fbA = new int[Mels], fbB = new int[Mels];
    // the grid: beats fall at anchor + n * period, in seconds of sound heard
    double period, anchor, sureAt, kept, newPer, newAt; float sure; int steady, asked; bool doubt;
    // a moment where the sound turned into something else (cut, in frames; -1 none). It matters only once the drums leave the beat after it (left): then,
    // until it is clear whether the beat goes on across it, only what came after it is read.
    long cut = -1; bool left, lost; int halves; float turned, lastGain = 1000; readonly float[] rise = new float[Frames], loud = new float[Mels]; const int After = 70, Before = 100; const float Turn = 0.45f;
    public bool Ready { get; private set; } public string Note = ""; public double Cost;

    public BeatNet() {
      fb = Filters();
      for (int i = 0; i < Fft; i++) { win[i] = (float)(0.5 - 0.5 * Math.Cos(2 * Math.PI * i / Fft)); int r = 0; for (int b = 0; b < 10; b++) if ((i >> b & 1) != 0) r |= 1 << (9 - b); rev[i] = r; }
      for (int i = 0; i < Fft / 2; i++) { cos[i] = (float)Math.Cos(2 * Math.PI * i / Fft); sin[i] = (float)-Math.Sin(2 * Math.PI * i / Fft); }
    }
    public void Start(string dir) {
      thread = new Thread(delegate() { Work(dir); }); thread.IsBackground = true; thread.Priority = ThreadPriority.BelowNormal; thread.Name = "beat"; thread.Start();
    }
    public void Stop() { closing = true; wake.Set(); if (thread != null) thread.Join(1500); }

    // ---------- sound in ----------
    static double Mel(double f) { return f < 1000 ? f * 3 / 200 : 15 + Math.Log(f / 1000) * 27 / Math.Log(6.4); }
    static double Hz(double m) { return m < 15 ? m * 200 / 3 : 1000 * Math.Exp((m - 15) * Math.Log(6.4) / 27); }
    float[] Filters() {
      float[] o = new float[Mels * (Fft / 2 + 1)]; double a = Mel(30), b = Mel(11000);
      for (int m = 0; m < Mels; m++) {
        double l = Hz(a + (b - a) * m / (Mels + 1)), c = Hz(a + (b - a) * (m + 1) / (Mels + 1)), h = Hz(a + (b - a) * (m + 2) / (Mels + 1)); fbA[m] = -1;
        for (int k = 0; k <= Fft / 2; k++) { double f = k * (double)Rate / Fft, v = Math.Min((f - l) / (c - l), (h - f) / (h - c)); if (v > 0) { o[m * (Fft / 2 + 1) + k] = (float)v; if (fbA[m] < 0) fbA[m] = k; fbB[m] = k + 1; } }
        if (fbA[m] < 0) fbA[m] = fbB[m] = 0;
      }
      return o;
    }
    void Setup(int sr) {
      if (inRate > 0) origin += inCount / (double)inRate;   // the count of seconds goes on through a change of sample rate
      inRate = sr; step = sr / (double)Rate; double cut = Math.Min(1, 1 / step) * 0.94; taps = Math.Min(480, 2 * (int)Math.Ceiling(16 * Math.Max(1, step))); kernel = new float[(Phases + 1) * taps];
      for (int p = 0; p <= Phases; p++) for (int i = 0; i < taps; i++) {
        double x = i - taps / 2 + 1 - p / (double)Phases, w = 0.5 + 0.5 * Math.Cos(Math.PI * Math.Max(-1, Math.Min(1, x / (taps / 2)))), y = Math.PI * x * cut;
        kernel[p * taps + i] = (float)(cut * (Math.Abs(y) < 1e-9 ? 1 : Math.Sin(y) / y) * w);
      }
      Clear(); inCount = outCount = frames = 0; nextOut = 0; toHop = Fft / 2; Array.Clear(hist, 0, hist.Length); Array.Clear(ring, 0, Fft); Plan();
    }
    // After a pause everything heard before it is dropped, except the speed: if the first beats fit it, it is used again at once.
    void Clear() { epoch++; Array.Clear(mel, 0, mel.Length); Array.Clear(power, 0, Frames); if (period > 0 && steady >= 3) kept = period; sure = 0; steady = 0; period = 0; doubt = false; cut = -1; left = false; halves = 0; lost = false; Plan(); }
    void Plan() { soundFrom = began = frames; nextRun = frames + (long)(1.2 * Fps); }
    public void Push(float[] mono, int count, int sampleRate) {
      if (sampleRate < 8000 || sampleRate > 200000) return; bool go = false;
      lock (gate) {
        if (sampleRate != inRate) Setup(sampleRate);
        for (int n = 0; n < count; n++) {
          float v = mono[n]; if (!(v > -8 && v < 8)) v = 0; hist[inCount & 511] = v; inCount++;
          while (nextOut + taps / 2 < inCount) {                 // everything this output sample needs has arrived
            long b = (long)Math.Floor(nextOut); double fr = (nextOut - b) * Phases; int p = (int)fr; float mix = (float)(fr - p), s = 0; int k0 = p * taps, k1 = (p + 1 <= Phases ? p + 1 : p) * taps; long j = b - taps / 2 + 1;
            for (int i = 0; i < taps; i++) { long q = j + i; if (q < 0) continue; s += hist[q & 511] * (kernel[k0 + i] + (kernel[k1 + i] - kernel[k0 + i]) * mix); }
            ring[outCount & (Fft - 1)] = s; outCount++; nextOut += step;
            if (--toHop <= 0) { toHop = Hop; Frame(); }
          }
        }
        if (late != null && frames >= lateAt) { float[] y = late; late = null; Fit(y, lateEnd, lateEpoch, lateCut); Tell(y, lateEnd); }
        // a steady song is read every two seconds; at the start of a song, and as soon as the beats stop fitting, more often
        if (Ready && frames >= nextRun && quiet < 1) { go = true; nextRun = frames + (!left && steady >= 6 ? 100 : !left && (steady >= 2 || origin + frames / Fps - sureAt > 8 && frames - soundFrom > 10 * Fps) ? 60 : 20); }
      }
      if (go) { if (Reader != null) Once(null, inlineX); else wake.Set(); }
    }
    // one column of the picture the model reads: how loud each of 128 pitch bands is, 50 times a second
    void Frame() {
      float e = 0;
      for (int i = 0; i < Fft; i++) { float v = ring[(outCount + i) & (Fft - 1)]; e += v * v; re[rev[i]] = v * win[i]; im[i] = 0; }
      for (int size = 2; size <= Fft; size <<= 1) {
        int h = size / 2, st = Fft / size;
        for (int i = 0; i < Fft; i += size) for (int k = 0; k < h; k++) {
          float c = cos[k * st], s = sin[k * st]; int a = i + k, b = a + h; float x = re[b] * c - im[b] * s, y = re[b] * s + im[b] * c; re[b] = re[a] - x; im[b] = im[a] - y; re[a] += x; im[a] += y;
        }
      }
      for (int k = 0; k <= Fft / 2; k++) re[k] = (float)Math.Sqrt(re[k] * re[k] + im[k] * im[k]) / 32f;
      int at = (int)(frames % Frames), w = Fft / 2 + 1;
      for (int m = 0; m < Mels; m++) { float s = 0; for (int k = fbA[m]; k < fbB[m]; k++) s += fb[m * w + k] * re[k]; mel[at * Mels + m] = s; }
      float up = 0; for (int m = 0; m < Mels; m++) { float v = (float)Math.Log(1 + lastGain * mel[at * Mels + m]); up += Math.Max(0, v - loud[m]); loud[m] = v; } rise[at] = up;
      power[at] = e / Fft; frames++;
      quiet = e / Fft < 1e-8f ? quiet + 1 / Fps : 0; if (quiet >= 1.5 && quiet < 1.5 + 1 / Fps) Clear();      // a pause: what comes next is another song
      else if (quiet >= 1.5) Plan();
      if (frames % 10 == 0 && period > 0) Turned();
    }
    // Compares the sound of the second and a half after a moment with the two seconds before it, for the ten moments that just became old enough.
    readonly float[] turnA = new float[Mels], turnB = new float[Mels];
    void Turned() {
      if (cut >= 0 && frames - cut > (left ? 325 : 250)) { cut = -1; turned = 0; left = false; }
      long t = frames - After - 9; if (t - Before < soundFrom) return; Array.Clear(turnA, 0, Mels); Array.Clear(turnB, 0, Mels);
      for (long f = t - Before; f < t + After; f++) Add(f < t ? turnA : turnB, f, 1);
      for (int i = 0; ; i++, t++) {
        double d = 0; for (int m = 0; m < Mels; m++) { double v = turnA[m] / Before - turnB[m] / After; d += v * v; } d = Math.Sqrt(d / Mels);
        if (d > Turn && (cut < 0 ? t - lastCut > 60 || d > turned : d > turned)) { cut = lastCut = t; turned = (float)d; left = false; }
        if (i == 9) break; Add(t, turnA, turnB);
      }
      if (cut >= 0 && frames - cut >= 90) {                   // before that a single quiet beat would count for too much
        float after = Drums(anchor, period, cut, frames), before = Drums(anchor, period, Math.Max(soundFrom, cut - 200), cut);
        if (!left && (after < 0.8f * before || lost)) { left = true; nextRun = Math.Min(nextRun, frames + 1); } else if (left && !lost && after > 0.9f * before) left = false;      // back on the beat: it was a break or a fill
      }
      if (cut < 0) left = false;
    }
    long lastCut = -999;
    void Add(float[] to, long frame, int sign) { int at = (int)(frame % Frames) * Mels; for (int m = 0; m < Mels; m++) to[m] += sign * (float)Math.Log(1 + lastGain * mel[at + m]); }
    void Add(long t, float[] a, float[] b) { Add(a, t - Before, -1); Add(a, t, 1); Add(b, t, -1); Add(b, t + After, 1); }

    // ---------- the reading, on its own thread ----------
    void Once(Onnx net, float[] x) {
      long end, c; int ep;
      lock (gate) {
        end = frames; ep = epoch; c = left ? cut : -1; double p = 0; int n = 0; for (int i = 0; i < Frames; i++) if (power[i] > 1e-8f) { p += power[i]; n++; }
        if (n < 100) return; float g = 1000 * (float)Math.Min(1e4, 0.18 / Math.Sqrt(p / n));                 // the same picture at any volume
        lastGain = g; long old = Math.Max(c, soundFrom) - (end - Frames);
        for (int f = 0; f < Frames; f++) { int at = (int)((end + f) % Frames) * Mels; for (int m = 0; m < Mels; m++) x[f * Mels + m] = f < old ? 0 : (float)Math.Log(1 + g * mel[at + m]); }
      }
      if (Reader != null) { late = Reader(x); lateEnd = end; lateEpoch = ep; lateCut = c; lateAt = end + Late; return; }
      System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew(); float[] y = net.Run(x, Frames, Mels); Cost = sw.Elapsed.TotalSeconds;
      Fit(y, end, ep, c); Tell(y, end);
    }
    // Hands every reading on: for each frame how surely it is a beat, and how surely the first beat of a bar. With it goes the time just after the last frame.
    public Action<float[], double> Heard;
    void Tell(float[] y, long end) { Action<float[], double> h = Heard; if (h != null) h(y, origin + end / Fps); }
    // For tests that run faster than real time: the reading happens inside Push, and its result is used a quarter of a second later, as in the app.
    const int Late = 12; Onnx inline; float[] inlineX, late; long lateAt, lateEnd, lateCut; int lateEpoch; public Func<float[], float[]> Reader;
    public void StartInline(string dir) { inline = new Onnx(dir, File.ReadAllBytes(Path.Combine(dir, "beat.onnx"))); inlineX = new float[Frames * Mels]; Reader = delegate(float[] x) { return inline.Run(x, Frames, Mels); }; Ready = true; }
    void Work(string dir) {
      Onnx net = null; float[] x = new float[Frames * Mels];
      try {
        try { net = new Onnx(dir, File.ReadAllBytes(Path.Combine(dir, "beat.onnx"))); Ready = true; Note = "beat model ready"; } catch (Exception ex) { Note = "beat model not used: " + ex.Message; return; }
        while (true) { wake.WaitOne(); if (closing) break; Once(net, x); }
      } catch (Exception ex) { Ready = false; Note = "beat model stopped: " + ex.Message; } finally { if (net != null) net.Dispose(); }
    }
    static bool Same(double a, double b) { return b > 0 && Math.Abs(a / b - 1) < 0.04; }

    // ---------- from a reading to the beat ----------
    // The best chain of beats through one reading. Every beat earns what the model says about its moment, at most Clip either way. The speed may drift a
    // little from beat to beat. A chain may also start afresh anywhere, for a fixed price: another song, another speed, a jump inside a song.
    const int Speeds = 58; const float Clip = 4, Drift = 1f, Jitter = 0.3f, Afresh = 6f; static readonly double[] Per = MakePer(); static readonly int[] PerI = Array.ConvertAll(Per, delegate(double v) { return (int)Math.Round(v); });
    static double[] MakePer() { double[] p = new double[Speeds]; for (int i = 0; i < Speeds; i++) p[i] = 15 * Math.Pow(1.025, i); return p; }     // 200 down to 49 beats a minute, in frames
    readonly float[] gain = new float[Frames], score = new float[Frames * Speeds], bestTo = new float[Frames]; readonly int[] from = new int[Frames * Speeds], bestAt = new int[Frames];
    // Puts the chain's beats in t, the newest first, in frames, and in ok whether the model heard a beat there. Returns how many.
    int Chain(float[] y, int first, float each, double like, double[] t, bool[] ok) {
      for (int i = 0; i < Frames; i++) {                      // a beat may lie one frame beside its peak
        float v = y[2 * i]; if (i > 0) v = Math.Max(v, y[2 * i - 2] - 0.5f); if (i < Frames - 1) v = Math.Max(v, y[2 * i + 2] - 0.5f); gain[i] = Math.Max(-Clip, Math.Min(Clip, v)) - each;
      }
      for (int i = first; i < Frames; i++) {
        int older = i - 10; float fresh = 0; int freshFrom = -1; if (older >= first && bestTo[older] - Afresh > 0) { fresh = bestTo[older] - Afresh; freshFrom = bestAt[older]; }
        float top = float.MinValue; int topAt = -1;
        for (int p = 0; p < Speeds; p++) {
          float best = fresh; int b = freshFrom;
          for (int j = -1; j <= 1; j++) {
            int q = i - PerI[p] - j; if (q < first) continue; float cost = j == 0 ? 0 : Jitter;
            for (int k = Math.Max(0, p - 1); k <= Math.Min(Speeds - 1, p + 1); k++) { float s = score[q * Speeds + k] - cost - (k == p ? 0 : Drift); if (s > best) { best = s; b = q * Speeds + k; } }
          }
          int at = i * Speeds + p; score[at] = gain[i] + best; from[at] = b; if (score[at] > top) { top = score[at]; topAt = at; }
        }
        if (i > first && bestTo[i - 1] >= top) { bestTo[i] = bestTo[i - 1]; bestAt[i] = bestAt[i - 1]; } else { bestTo[i] = top; bestAt[i] = topAt; }
      }
      float win = float.MinValue; int end = -1;               // the last beat lies less than one beat before the end
      for (int p = 0; p < Speeds; p++) for (int i = Math.Max(first, Frames - PerI[p] - 1); i < Frames; i++) { float s = score[i * Speeds + p] + (like > 0 && Math.Abs(Per[p] / like - 1) < 0.03 ? Known : 0); if (s > win) { win = s; end = i * Speeds + p; } }
      int n = 0;
      while (end >= 0 && n < t.Length) {
        int i = end / Speeds, m = i; for (int k = Math.Max(first, i - 1); k <= Math.Min(Frames - 1, i + 1); k++) if (y[2 * k] > y[2 * m]) m = k;
        double d = 0; if (m > 0 && m < Frames - 1) { float a = y[2 * m - 2], v = y[2 * m], c = y[2 * m + 2], e = a - 2 * v + c; if (e < -1e-6 && v >= a && v >= c) d = 0.5 * (a - c) / e; }
        t[n] = m + d; ok[n++] = y[2 * m] > 0; end = from[end];
      }
      return n;
    }
    const double Fast = 0.38;    // seconds a beat, 158 a minute: above that a doubled speed is seldom right, so it needs more proof
    const float Known = 3f;
    readonly double[] beats = new double[48]; readonly bool[] heard = new bool[48];
    // y: for every frame how surely it is a beat. last: the number of the frame after them. The lock is held only to look and to store, never while thinking.
    void Fit(float[] y, long last, int ep, long c) {
      double t0, end, was, period0, anchor0; int first; lock (gate) { if (ep != epoch) return; t0 = origin + (last - Frames) / Fps; end = origin + last / Fps; first = (int)Math.Max(1, Math.Max(c, soundFrom) - (last - Frames)); period0 = period; anchor0 = anchor; was = period > 0 ? period : kept; }
      bool fresh = soundFrom > began && last - soundFrom < 15 * Fps;                    // another song has just taken over: its first speed is only a guess
      bool young = last - began < 6 * Fps;                  // little heard yet: of two speeds that both fit, take the slower
      int n = Chain(y, first, young ? 1f : 0.3f, was * Fps, beats, heard); if (n < 3) { if (c < 0) lock (gate) if (ep == epoch) Lose(); return; }
      double g = beats[0] - beats[1], g2 = beats[1] - beats[2]; if (n > 3) { double g3 = beats[2] - beats[3]; g = Math.Max(Math.Min(g, g2), Math.Min(Math.Max(g, g2), g3)); } else g = (g + g2) / 2;
      int run = 1; while (run < n && run < 16 && Math.Abs((beats[run - 1] - beats[run]) / g - 1) < 0.10) run++;
      int good = 0, look = Math.Min(run, 8); for (int i = 0; i < look; i++) if (heard[i]) good++;
      // a straight line through the beats that keep this speed; the newest count most
      double w = 1, sw = 0, sk = 0, st = 0, skk = 0, skt = 0; for (int i = 0; i < run; i++) { double v = heard[i] ? w : 0.05 * w; sw += v; sk += v * i; st += v * beats[i]; skk += v * i * i; skt += v * i * beats[i]; w *= 0.88; }
      double den = sw * skk - sk * sk; if (run < 3 || den < 1e-9) { if (c < 0) lock (gate) if (ep == epoch) { Lose(); doubt = period > 0; } return; }
      double per = -(sw * skt - sk * st) / den, at = t0 + (st + per * sk) / sw / Fps; per /= Fps;
      if (c >= 0) {
        double off = (at - anchor0) / Math.Min(per, period0), off2 = newPer > 0 ? (at - newAt) / newPer : 0.5; off -= Math.Round(off); off2 -= Math.Round(off2);
        bool same = (Same(per, period0) || Same(per, 2 * period0) || Same(2 * per, period0)) && Math.Abs(off) < 0.15, near = Math.Abs(per / period0 - 1) < 0.1, octave = Same(per, 2 * period0) || Same(2 * per, period0);     // half or double on the same beats is no new song
        bool again = Same(per, newPer) && Math.Abs(off2) < 0.15; newPer = good >= 5 && !same ? per : 0; newAt = at;
        lock (gate) if (ep == epoch && cut == c) {
          float a = Drums(at, per, c, last), b = Drums(anchor0, period0, c, last);
          if (same || octave) {                                                                // the beat went on: read everything again
            // Unless the new sound alone is clearly twice as fast: that may be a faster song on the old beats. Read only that sound, and two readings settle it.
            if (good >= 5 && per > Fast && Same(2 * per, period0)) { soundFrom = c; asked = 1; nextRun = Math.Min(nextRun, frames + 20); }
            cut = -1; left = false;
          }
          // The drums are on the new beats and no longer on the old ones, or two readings agree: forget what was before. Nearly the same speed at another place is mostly a misreading, so that takes more.
          else if (near ? again && good >= 7 && a > b : good >= 3 && good >= 0.5 * look && (a > 1.3f * b || again && good >= 5 && a > 0.9f * b)) {
            period = per; anchor = at; sure = Math.Min(1f, 0.4f + 0.6f * good / 6f); sureAt = end; soundFrom = c; kept = 0; steady = asked = halves = 0; doubt = lost = false; cut = -1; left = false;
          }
        }
        return;
      }
      // Twice the speed we had, or a fast one straight after a pause: only when the beats in between are really there. Until then the slower one holds.
      bool faster = false, asking = false; if (Same(2 * per, was) || young && was <= 0 && per < 0.5) {
        double[] sum = new double[2]; for (int i = 0; i < run; i++) sum[i & 1] += Math.Max(0, Math.Min(6, y[2 * (int)Math.Round(beats[i])])) / ((run + 1 - (i & 1)) / 2);
        faster = true; int least = young ? 9 : 7; asking = run >= least && Math.Min(sum[0], sum[1]) >= (per > 0.42 ? 0.25 : 0.5) * Math.Max(sum[0], sum[1]);
        if (!asking || ++asked < (fresh && per > Fast ? 2 : per < 0.43 ? 8 : 5)) { if (run < least) asked = 0; if (sum[1] > sum[0]) at -= per; per *= 2; }
      }
      if (!faster && !fresh) asked = 0;
      // Half the speed on the same beats: often only the beats in between were missed. The speed drops when several readings in a row say so.
      if (period0 > 0 && Same(per, 2 * period0)) { double d = (at - anchor0) / period0; if (Math.Abs(d - Math.Round(d)) < 0.15 && ++halves < (fresh ? 2 : 8)) per /= 2; } else halves = 0;
      double miss = period0 > 0 ? (at - anchor0) / period0 : 0; miss -= Math.Round(miss); bool agree = period0 > 0 && Same(per, period0) && Math.Abs(miss) < 0.15;
      int need = agree ? 2 : period0 <= 0 && Same(per, was) ? 3 : 4;
      lock (gate) if (ep != epoch) return; else if (good >= need && good >= 0.5 * look) { period = per; anchor = at; sure = Math.Min(1f, 0.4f + 0.6f * good / 6f); sureAt = end; lost = false; steady = !agree ? 0 : Math.Abs(miss) < 0.06 ? steady + 1 : Math.Min(steady, 1); doubt = false; if (asking && fresh) nextRun = Math.Min(nextRun, frames + 20); }
      else { Lose(); doubt = period > 0 && !agree && good >= 2; }
    }
    // A reading in which the beat was not found: look again soon.
    void Lose() { if (!lost) nextRun = Math.Min(nextRun, frames + 20); if (period > 0 && steady >= 3) kept = period; steady = 0; lost = period > 0; }     // a pause may be why: the speed is still worth keeping
    // How much more the sound rises on these beats than on average, from one frame up to another. Call it under the lock.
    float Drums(double at, double per, long from, long to) {
      float on = 0, all = 0; int n = 0; from = Math.Max(Math.Max(0, frames - Frames), from) + 1; if (to - from < 25) return 0; for (long f = from; f < to; f++) all += rise[f % Frames]; all /= to - from;
      double b = (at - origin) * Fps, p = per * Fps; b -= Math.Floor((b - from) / p) * p;
      for (; b < to - 2; b += p) { long i = (long)Math.Round(b); float v = 0; for (long k = Math.Max(from, i - 2); k <= i + 2; k++) v = Math.Max(v, rise[k % Frames]); on += Math.Min(v, 6 * all); n++; }
      return n == 0 || all <= 0 ? 0 : on / n / all;
    }
    // True while nothing speaks against the beat.
    public bool Firm { get { lock (gate) return period > 0 && steady >= 3 && !left && !doubt; } }
    public bool At(double t, out double before, out double after, out float conf) {
      lock (gate) {
        before = after = conf = 0; if (!Ready || period <= 0) return false;
        before = anchor + Math.Floor((t - anchor) / period) * period; after = before + period;
        conf = sure * (float)Math.Pow(0.5, Math.Max(0, t - sureAt - 6) / 15) * (doubt ? 0.4f : 1f); return true;
      }
    }

    // ---------- ONNX Runtime through its C interface, so nothing has to be installed ----------
    sealed class Onnx : IDisposable {
      [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibrary(string path);
      [DllImport("onnxruntime")] static extern IntPtr OrtGetApiBase();
      delegate IntPtr GetApi(uint version); delegate IntPtr PP(IntPtr p); delegate IntPtr NewEnv(int level, [MarshalAs(UnmanagedType.LPStr)] string id, out IntPtr env); delegate IntPtr New(out IntPtr o); delegate IntPtr SetInt(IntPtr o, int v);
      delegate IntPtr NewSession(IntPtr env, IntPtr data, UIntPtr size, IntPtr opt, out IntPtr s); delegate IntPtr NewMem(int alloc, int type, out IntPtr m); delegate void Free(IntPtr p);
      delegate IntPtr NewTensor(IntPtr mem, IntPtr data, UIntPtr bytes, long[] shape, UIntPtr dims, int type, out IntPtr v); delegate IntPtr GetData(IntPtr v, out IntPtr p);
      delegate IntPtr RunFn(IntPtr s, IntPtr opt, IntPtr[] inNames, IntPtr[] inputs, UIntPtr nIn, IntPtr[] outNames, UIntPtr nOut, IntPtr[] outputs);
      readonly IntPtr api; IntPtr env, opt, ses, mem; readonly IntPtr nameIn, nameOut; GCHandle pin; readonly RunFn run; readonly NewTensor tensor; readonly GetData data; readonly Free freeValue;
      T F<T>(int i) where T : class { return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(api, i * IntPtr.Size), typeof(T)); }      // i: place in OrtApi, which only ever grows at its end
      void Ok(IntPtr st) { if (st == IntPtr.Zero) return; string m = Marshal.PtrToStringAnsi(F<PP>(2)(st)); F<Free>(93)(st); throw new Exception(m); }
      public Onnx(string dir, byte[] model) {
        // by full path: Windows has an older file of the same name in its system folder
        if (Environment.OSVersion.Platform == PlatformID.Win32NT && LoadLibrary(Path.Combine(dir, "onnxruntime.dll")) == IntPtr.Zero) throw new Exception("onnxruntime.dll did not load, error " + Marshal.GetLastWin32Error());
        IntPtr b = OrtGetApiBase(); api = ((GetApi)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(b), typeof(GetApi)))(22); if (api == IntPtr.Zero) throw new Exception("onnxruntime.dll is an older version");
        Ok(F<NewEnv>(3)(3, "RaveScreen", out env)); Ok(F<PP>(6)(env));                                       // 6: no telemetry
        Ok(F<New>(10)(out opt)); Ok(F<SetInt>(24)(opt, 1)); Ok(F<SetInt>(25)(opt, 1)); Ok(F<SetInt>(23)(opt, 99)); Ok(F<PP>(19)(opt)); Ok(F<PP>(17)(opt));   // one thread, and give memory back after each reading
        GCHandle h = GCHandle.Alloc(model, GCHandleType.Pinned); try { Ok(F<NewSession>(8)(env, h.AddrOfPinnedObject(), (UIntPtr)(uint)model.Length, opt, out ses)); } finally { h.Free(); }
        Ok(F<NewMem>(69)(1, 0, out mem)); nameIn = Marshal.StringToHGlobalAnsi("spec"); nameOut = Marshal.StringToHGlobalAnsi("out"); run = F<RunFn>(9); tensor = F<NewTensor>(49); data = F<GetData>(51); freeValue = F<Free>(96);
      }
      public float[] Run(float[] x, int frames, int bands) {
        pin = GCHandle.Alloc(x, GCHandleType.Pinned); IntPtr v = IntPtr.Zero; IntPtr[] o = new IntPtr[1]; float[] y = new float[frames * 2];
        try {
          Ok(tensor(mem, pin.AddrOfPinnedObject(), (UIntPtr)(uint)(x.Length * 4), new long[] { 1, frames, bands }, (UIntPtr)3u, 1, out v));
          Ok(run(ses, IntPtr.Zero, new IntPtr[] { nameIn }, new IntPtr[] { v }, (UIntPtr)1u, new IntPtr[] { nameOut }, (UIntPtr)1u, o)); IntPtr p; Ok(data(o[0], out p)); Marshal.Copy(p, y, 0, y.Length);
        } finally { if (o[0] != IntPtr.Zero) freeValue(o[0]); if (v != IntPtr.Zero) freeValue(v); pin.Free(); }
        return y;
      }
      public void Dispose() { if (ses != IntPtr.Zero) F<Free>(95)(ses); if (opt != IntPtr.Zero) F<Free>(100)(opt); if (mem != IntPtr.Zero) F<Free>(94)(mem); if (env != IntPtr.Zero) F<Free>(92)(env); ses = opt = mem = env = IntPtr.Zero; }
    }
  }
}
