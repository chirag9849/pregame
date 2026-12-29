using System;
using System.Diagnostics;
namespace RaveScreen {
  // Hears long held notes (pads, strings, held synths, long vocals, long bass notes) and leaves drum hits out. It follows every peak of the
  // spectrum from frame to frame. A peak that stays at one pitch for about a third of a second without dying away like a drum is a held tone.
  // Push runs on the audio thread; Read may be called from any other thread.
  public sealed class Sustain {
    public const int Low = 0, Body = 1, Lead = 2, Air = 3, Voices = 4;
    public sealed class State {
      public readonly float[] Level = new float[Voices];   // 0..1, loudness against the song's own recent range
      public readonly float[] Held = new float[Voices];    // 0..1, 1 = the band is carried by a sustained tone, not by drum hits
      public float Note;                                   // 0..1, a clear long note is sounding now
      public float NoteAge;                                // seconds since that note started sounding, 0 when there is none
      public int NoteCount;                                // goes up by one for every new long note
      public int NoteVoice;                                // Low, Body, Lead or Air: where the latest note is
    }

    public float MinAge = 0.30f;                           // a tone this old (s) counts, about 0.27 at the least; the analysis window adds a few hundredths

    const int N = 2048, M = 1024, Hop = 512, Deci = 4, MaxTracks = 192, MaxPeaks = 96, Past = 32, Sig = 96;
    const float Split = 320f;                              // below this pitch the long window is used, above it the short one
    static readonly float[] Edge = { 40f, 160f, 600f, 2500f, 8000f };
    static readonly float[] Weight = { 0.35f, 1f, 1f, 0.7f };   // so that bass does not drown everything else

    sealed class Track { public bool On, Matched, Held; public float F, Db, Peak, Power; public int Birth, Seen, Hits; public readonly float[] Fh = new float[Past], Dh = new float[Past]; }

    readonly float[] buf = new float[N], slow = new float[M], win = new float[N], winM = new float[M], cos = new float[N / 2], sin = new float[N / 2];
    readonly float[] re = new float[N], im = new float[N], ps = new float[N / 2], pl = new float[M / 2], db = new float[N / 2];
    readonly double[] sum = new double[N / 2 + 1];
    readonly Track[] tracks = new Track[MaxTracks], live = new Track[MaxTracks];   // live: the tracks in use now
    readonly float[] peakF = new float[MaxPeaks], peakDb = new float[MaxPeaks], peakPow = new float[MaxPeaks]; int peaks;
    readonly float[] sigF = new float[Sig], sigE = new float[Sig]; readonly int[] sigSeen = new int[Sig]; readonly bool[] sigBroke = new bool[Sig]; int sigs;
    readonly float[,] tot = new float[Voices, Past]; readonly float[] sortBuf = new float[Past];
    readonly float[] env = new float[Voices], hi = new float[Voices], lo = new float[Voices], held = new float[Voices], level = new float[Voices], t = new float[Voices], med = new float[Voices], h = new float[Voices];
    float songDb, noteOut; bool on; int rate, fill, frame, count, voice, noteStart, noteBorn, lastHeard, lastCount, pending, changing, medLen, ageFrames, backFrames, steadyFrames;
    float z1, z2, z3, z4, b0, b1, b2, a1, a2, c0, c1, c2, d1, d2;   // two low-pass sections ahead of the slower sample rate
    int phase, binsS, binsL, liveN; float dt, binS, binL;

    readonly object gate = new object(); readonly State[] past = new State[160]; int written; long pushedAt;

    public Sustain() {
      for (int i = 0; i < past.Length; i++) past[i] = new State();
      for (int i = 0; i < MaxTracks; i++) tracks[i] = new Track();
      for (int i = 0; i < N; i++) win[i] = 0.5f - 0.5f * (float)Math.Cos(2 * Math.PI * i / N);
      for (int i = 0; i < M; i++) winM[i] = 0.5f - 0.5f * (float)Math.Cos(2 * Math.PI * i / M);
      for (int i = 0; i < N / 2; i++) { cos[i] = (float)Math.Cos(2 * Math.PI * i / N); sin[i] = -(float)Math.Sin(2 * Math.PI * i / N); }
    }

    void Setup(int sr) {
      rate = sr; fill = frame = phase = 0; dt = (float)Hop / sr; binS = (float)sr / N; binL = (float)sr / Deci / M;
      binsS = Math.Min(N / 2, (int)(Edge[4] / binS) + 14); binsL = (int)(Split / binL) + 12; liveN = 0;
      Array.Clear(buf, 0, N); Array.Clear(slow, 0, M); Array.Clear(tot, 0, tot.Length);
      foreach (Track k in tracks) k.On = false;
      for (int v = 0; v < Voices; v++) { env[v] = -90; hi[v] = -90; lo[v] = -90; held[v] = level[v] = 0; }
      songDb = -90; on = false; sigs = 0; pending = changing = 0; noteOut = 0; lastHeard = lastCount = -100000;
      medLen = Math.Min(Past - 1, (int)(0.25f / dt)); backFrames = Math.Min(Past - 5, (int)(0.22f / dt)); steadyFrames = Math.Min(Past - 1, (int)(0.30f / dt));
      z1 = z2 = z3 = z4 = 0;
      LowPass(600, 0.5412, sr, out b0, out b1, out b2, out a1, out a2); LowPass(600, 1.3066, sr, out c0, out c1, out c2, out d1, out d2);
    }
    static void LowPass(double f, double q, int sr, out float p0, out float p1, out float p2, out float q1, out float q2) {
      double w = 2 * Math.PI * f / sr, al = Math.Sin(w) / (2 * q), cw = Math.Cos(w), a0 = 1 + al;
      p0 = p2 = (float)((1 - cw) / 2 / a0); p1 = (float)((1 - cw) / a0); q1 = (float)(-2 * cw / a0); q2 = (float)((1 - al) / a0);
    }

    public void Push(float[] mono, int n, int sr) {
      if (sr < 32000 || mono == null) return; if (sr != rate) Setup(sr);
      for (int i = 0; i < n; i++) {
        float x = mono[i]; if (!(x > -8f && x < 8f)) x = 0;
        buf[N - Hop + fill] = x;
        float y = b0 * x + z1; z1 = b1 * x - a1 * y + z2 + 1e-18f; z2 = b2 * x - a2 * y;
        float u = c0 * y + z3; z3 = c1 * y - d1 * u + z4 + 1e-18f; z4 = c2 * y - d2 * u;
        if (++phase == Deci) { phase = 0; slow[M - Hop / Deci + fill / Deci] = u; }
        if (++fill == Hop) {
          Frame(); fill = 0;
          Array.Copy(buf, Hop, buf, 0, N - Hop); Array.Copy(slow, Hop / Deci, slow, 0, M - Hop / Deci);
        }
      }
      lock (gate) pushedAt = Stopwatch.GetTimestamp();
    }

    /// Copies the latest results into "into". All zeros (except the count) when no sound has arrived for 0.3 s.
    // The notes as they were delayMs ago, counted in sound, for lights that wait for a slow speaker.
    public void Read(State into, int delayMs = 0) {
      lock (gate) {
        bool stale = pushedAt == 0 || Stopwatch.GetTimestamp() - pushedAt > Stopwatch.Frequency * 3 / 10;
        State s = past[Math.Max(0, written - Math.Min(past.Length - 1, dt > 0 ? (int)(0.001f * delayMs / dt + 0.5f) : 0)) % past.Length];
        for (int v = 0; v < Voices; v++) { into.Level[v] = stale ? 0 : s.Level[v]; into.Held[v] = stale ? 0 : s.Held[v]; }
        into.Note = stale ? 0 : s.Note; into.NoteAge = stale ? 0 : s.NoteAge; into.NoteCount = s.NoteCount; into.NoteVoice = s.NoteVoice;
      }
    }

    // Power spectrum of n real samples, lowest "bins" bins only. The samples are taken in pairs through a half-size complex FFT.
    void Spectrum(float[] x, float[] w, int n, float[] power, int bins) {
      float[] a = re, b = im, co = cos, si = sin; int h = n >> 1;
      for (int i = 0, j = 0; i < h; i++) {                       // windowed samples in bit-reversed order
        a[j] = x[2 * i] * w[2 * i]; b[j] = x[2 * i + 1] * w[2 * i + 1]; int m = h >> 1; while (m >= 1 && (j & m) != 0) { j ^= m; m >>= 1; } j |= m;
      }
      for (int s = 2; s <= h; s <<= 1) for (int k = 0, half = s >> 1, st = N / s; k < half; k++) {
        float c = co[k * st], d = si[k * st];
        for (int i = k, o = k + half; i < h; i += s, o += s) {
          float p = a[o] * c - b[o] * d, q = a[o] * d + b[o] * c;
          a[o] = a[i] - p; b[o] = b[i] - q; a[i] += p; b[i] += q;
        }
      }
      float scale = 16f / ((float)n * n);                        // a full-scale sine peaks at 1
      for (int k = 0, st = N / n; k < bins; k++) {
        int l = (h - k) & (h - 1);
        float er = 0.5f * (a[k] + a[l]), ei = 0.5f * (b[k] - b[l]), or = 0.5f * (b[k] + b[l]), oi = 0.5f * (a[l] - a[k]);
        float c = co[k * st], d = si[k * st], p = er + or * c - oi * d, q = ei + or * d + oi * c;
        power[k] = (p * p + q * q) * scale;
      }
    }

    static float Band(float[] p, float bin, float f0, float f1) {
      float v = 0; for (int i = (int)Math.Ceiling(f0 / bin), end = (int)Math.Ceiling(f1 / bin); i < end; i++) v += p[i]; return v;
    }

    // Peaks that stand at least 9 dB clear of their surroundings.
    void FindPeaks(float[] p, int bins, float bin, float f0, float f1, int reach) {
      sum[0] = 0; for (int i = 0; i < bins; i++) { db[i] = 10f * (float)Math.Log10(p[i] + 1e-12f); sum[i + 1] = sum[i] + Math.Max(db[i], -90f); }
      int from = Math.Max(2, (int)(f0 / bin)), to = Math.Min(bins - 2, (int)(f1 / bin) + 1); float least = Math.Max(-80f, songDb - 45f);
      for (int i = from; i < to; i++) {
        if (db[i] < least || db[i] <= db[i - 1] || db[i] < db[i + 1]) continue;
        int l = Math.Max(1, i - reach), r = Math.Min(bins, i + reach + 1);
        if (db[i] - (sum[r] - sum[l]) / (r - l) < 9) continue;
        float bend = db[i - 1] - 2 * db[i] + db[i + 1], off = bend < -1e-6f ? 0.5f * (db[i - 1] - db[i + 1]) / bend : 0, f = (i + off) * bin;
        if (f < f0 || f >= f1) continue;
        float pow = p[i - 1] + p[i] + p[i + 1];
        int at = peaks;
        if (peaks == MaxPeaks) { at = 0; for (int k = 1; k < MaxPeaks; k++) if (peakDb[k] < peakDb[at]) at = k; if (peakDb[at] >= db[i]) continue; }
        else peaks++;
        peakF[at] = f; peakDb[at] = db[i]; peakPow[at] = pow;
      }
    }

    void Follow() {
      foreach (Track k in tracks) k.Matched = false;
      for (int p = 0; p < peaks; p++) {
        float f = peakF[p], tol = Math.Max(f < Split ? 0.6f * binL : 0.6f * binS, 0.03f * f); Track best = null, free = null; float near = tol;
        foreach (Track k in tracks) {
          if (!k.On) { if (free == null) free = k; continue; }
          if (k.Matched) continue;
          float d = Math.Abs(k.F - f); if (d <= near) { near = d; best = k; }
        }
        if (best == null) {
          if (free == null) continue;
          best = free; best.On = true; best.Held = false; best.Birth = frame; best.Hits = 0; best.Peak = peakDb[p];
        } else for (int g = best.Seen + 1; g < frame; g++) { best.Fh[g % Past] = best.F; best.Dh[g % Past] = best.Db - 8f; }
        best.Matched = true; best.F = f; best.Db = peakDb[p]; best.Power = peakPow[p]; best.Seen = frame; best.Hits++;
        best.Fh[frame % Past] = f; best.Dh[frame % Past] = best.Db;
        if (best.Db > best.Peak) best.Peak = best.Db;
      }
      int gap = (int)(0.055f / dt);
      liveN = 0;
      foreach (Track k in tracks) if (k.On) { if (frame - k.Seen > gap) k.On = false; else live[liveN++] = k; }
    }

    // Is this track a held tone right now?
    bool Holds(Track k) {
      int age = k.Seen - k.Birth;
      if (age < ageFrames || frame - k.Seen > 2 || k.Hits < 0.85f * (age + 1)) return false;
      float now = 0, then = 0; int s = k.Seen;
      for (int i = 0; i < 4; i++) { now += k.Dh[(s - i) % Past]; then += k.Dh[(s - backFrames - i) % Past]; }
      now /= 4; then /= 4;
      if (now < then - 6f || now < k.Peak - 15f) return false;   // dying away like a drum
      int w = Math.Min(age, steadyFrames); float mean = 0;
      for (int i = 0; i <= w; i++) { if (k.Dh[(s - i) % Past] < now - 14f) return false; mean += k.Fh[(s - i) % Past]; }   // broken up, like syllables
      mean /= w + 1;
      float dev = 0; for (int i = 0; i <= w; i++) dev += Math.Abs(k.Fh[(s - i) % Past] - mean); dev /= w + 1;
      return dev <= Math.Max(0.018f * mean, (mean < Split ? 0.25f * binL : 0.25f * binS));   // vibrato passes, sliding speech does not
    }

    static int VoiceOf(float f) { return f < Edge[1] ? 0 : f < Edge[2] ? 1 : f < Edge[3] ? 2 : 3; }
    bool Same(float a, float b) { return Math.Abs(a - b) <= Math.Max(a < Split ? 0.6f * binL : 0.6f * binS, 0.03f * a); }
    static float Clamp(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }

    float Median(int v) {
      for (int i = 0; i < medLen; i++) {
        float x = tot[v, ((frame - i) % Past + Past) % Past]; int j = i;
        while (j > 0 && sortBuf[j - 1] > x) { sortBuf[j] = sortBuf[j - 1]; j--; }
        sortBuf[j] = x;
      }
      return sortBuf[medLen / 2];
    }

    void Frame() {
      frame++; ageFrames = Math.Max(backFrames + 4, (int)(MinAge / dt + 0.5f));
      Spectrum(buf, win, N, ps, binsS); Spectrum(slow, winM, M, pl, binsL);
      t[0] = Band(pl, binL, Edge[0], Edge[1]); t[1] = Band(pl, binL, Edge[1], Split) + Band(ps, binS, Split, Edge[2]);
      t[2] = Band(ps, binS, Edge[2], Edge[3]); t[3] = Band(ps, binS, Edge[3], Edge[4]);

      // How loud each voice is against the song's own recent range.
      float all = 10f * (float)Math.Log10(t[0] + t[1] + t[2] + t[3] + 1e-12f);
      songDb = Math.Max(all > -70 ? all : -90, songDb - 1.5f * dt);
      for (int v = 0; v < Voices; v++) {
        float d = 10f * (float)Math.Log10(t[v] + 1e-12f);
        env[v] = Math.Max(d, env[v] - 120f * dt);
        if (d > -70) {
          hi[v] = Math.Max(Math.Max(d, hi[v] - 1.5f * dt), songDb - 30f);
          lo[v] = Math.Min(d, lo[v] + 3f * dt); lo[v] = Math.Max(hi[v] - 36f, Math.Min(hi[v] - 18f, lo[v]));
        }
        level[v] = env[v] > -70 ? Clamp((env[v] - lo[v]) / Math.Max(18f, hi[v] - lo[v])) : 0;
        tot[v, frame % Past] = t[v];
      }

      peaks = 0;
      FindPeaks(pl, binsL, binL, Edge[0], Split, 10); FindPeaks(ps, binsS, binS, Split, Edge[4], 12);
      Follow();

      float loud = (float)Math.Pow(10, (songDb - 28f) / 10);
      for (int v = 0; v < Voices; v++) h[v] = 0;
      for (int i = 0; i < liveN; i++) {
        Track k = live[i]; k.Held = Holds(k);
        if (k.Held) h[VoiceOf(k.F)] += k.Power;
      }

      // The share of each voice, and of everything, that held tones carry. The middle value of the last quarter second stands for
      // "everything", so that a drum hit on top of a pad does not hide the pad.
      float sh = 0, st = 0, most = 0;
      for (int v = 0; v < Voices; v++) { med[v] = Math.Max(Median(v), 1e-10f); sh += Weight[v] * h[v]; st += Weight[v] * med[v]; most = Math.Max(most, Weight[v] * med[v]); }
      float overall = sh / st, own = 0; int top = 0; float topE = 0;
      for (int v = 0; v < Voices; v++) {
        float share = h[v] / med[v], goal = h[v] > loud * 0.1f ? Clamp((share - 0.2f) / 0.4f) : 0;
        held[v] += (goal - held[v]) * Math.Min(1f, dt / (goal > held[v] ? 0.05f : 0.07f));
        if (Weight[v] * med[v] >= 0.25f * most && h[v] > loud) own = Math.Max(own, share);
        if (Weight[v] * h[v] > topE) { topE = Weight[v] * h[v]; top = v; }
      }
      if (sh < loud) overall = 0;
      bool clear = on ? overall >= 0.28f || own >= 0.42f : overall >= 0.42f || own >= 0.6f;

      Judge(clear, top, overall);
      noteOut += ((on ? Clamp(0.35f + Math.Max(overall, own)) : 0) - noteOut) * Math.Min(1f, dt / (on ? 0.03f : 0.05f));

      lock (gate) {
        State shared = past[++written % past.Length];
        for (int v = 0; v < Voices; v++) { shared.Level[v] = level[v]; shared.Held[v] = held[v]; }
        shared.Note = noteOut < 0.02f ? 0 : noteOut; shared.NoteAge = on ? (frame - noteStart) * dt : 0;
        shared.NoteCount = count; shared.NoteVoice = voice;
      }
    }

    // Starts and ends notes, and tells a new note from the same one carrying on. "sig" is the set of pitches of the current note.
    void Judge(bool clear, int top, float overall) {
      int recent = (int)(0.3f / dt);
      // What is held now, set against what the current note was made of.
      float fresh = 0, known = 0;
      for (int n = 0; n < liveN; n++) {
        Track k = live[n]; if (!k.Held) continue;
        float e = k.Power * Weight[VoiceOf(k.F)]; int at = -1;
        for (int i = 0; i < sigs; i++) if (Same(sigF[i], k.F)) { at = i; break; }
        // A tone that was there when the note began belongs to it, even if it only counted as held a little later.
        if (at < 0 && on && sigs < Sig && k.Birth <= noteBorn + (int)(0.15f / dt)) { at = sigs++; sigE[at] = e; sigF[at] = k.F; sigSeen[at] = frame; sigBroke[at] = false; }
        if (at < 0 || e > 8 * sigE[at]) fresh += e;              // new, or suddenly far louder than it was (a melody landing on a chord's harmonic)
        else { known += e; if (on) { sigF[at] += (k.F - sigF[at]) * Math.Min(1f, dt / 0.5f); sigE[at] += (e - sigE[at]) * Math.Min(1f, dt / 0.7f); } }
      }
      float gone = 0, whole = 0, unbroken = 0, still = 0;
      for (int i = 0; i < sigs; i++) {
        Track live = Sounds(sigF[i]);
        if (live != null) sigSeen[i] = frame; else if (frame - sigSeen[i] > (int)(0.7f / dt)) { sigs--; sigF[i] = sigF[sigs]; sigE[i] = sigE[sigs]; sigSeen[i] = sigSeen[sigs]; sigBroke[i] = sigBroke[sigs]; i--; continue; }
        if (frame - sigSeen[i] > (int)(0.1f / dt)) sigBroke[i] = true;
        whole += sigE[i]; if (live == null) gone += sigE[i];
        else { if (!sigBroke[i]) unbroken += sigE[i]; if (frame - live.Seen <= 2 && live.Db >= live.Peak - 15f) still += sigE[i]; }
      }
      float newShare = fresh / Math.Max(1e-12f, fresh + known), goneShare = gone / Math.Max(1e-12f, whole);
      // A note that has started stays on while its own tones carry on, even when other sounds crowd it.
      if (on && still >= 0.6f * whole && overall >= 0.15f) clear = true;

      if (!on) {
        pending = clear ? pending + 1 : 0;
        if (pending < 2) return;
        on = true;
        // The same note again: after a short hole, or because its tones never stopped and were only covered for a while.
        if (newShare < 0.4f && (frame - lastHeard < recent || (whole > 0 && unbroken >= 0.5f * whole))) { lastHeard = frame; return; }
        Accept(top, false);
      } else if (!clear) {
        if (++pending > 2 + (int)(0.11f / dt)) { on = false; pending = 0; return; }
      } else {
        pending = 2; lastHeard = frame;
        bool change = (newShare >= 0.18f && goneShare >= 0.18f) || newShare >= 0.55f;
        changing = change ? changing + 1 : 0;
        if (changing > (int)(0.04f / dt) && frame - lastCount > recent) Accept(top, true);
      }
    }

    Track Sounds(float f) { for (int i = 0; i < liveN; i++) if (Same(f, live[i].F)) return live[i]; return null; }

    void Accept(int top, bool change) {
      // The note is as old as the middle one (by power) of the tones that make it up; after a change, of the new tones only.
      int oldest = frame, newest = 0; float e = 0;
      for (int n = 0; n < liveN; n++) {
        Track k = live[n]; if (!k.Held) continue;
        bool old = false; if (change) for (int i = 0; i < sigs; i++) if (Same(sigF[i], k.F)) { old = true; break; }
        if (old) continue;
        if (k.Power * Weight[VoiceOf(k.F)] > e) { e = k.Power * Weight[VoiceOf(k.F)]; newest = k.Birth; top = VoiceOf(k.F); }
      }
      noteStart = e > 0 ? newest : frame - ageFrames; noteBorn = e > 0 ? newest : noteStart;
      // What is held now, plus the earlier tones that are still sounding (a pad under a melody stays known when the melody is accepted).
      int keep = 0;
      for (int i = 0; i < sigs; i++) {
        bool drop = Sounds(sigF[i]) == null; for (int n = 0; n < liveN; n++) if (live[n].Held && Same(sigF[i], live[n].F)) { drop = true; break; }
        if (!drop) { sigF[keep] = sigF[i]; sigE[keep] = sigE[i]; sigSeen[keep] = frame; sigBroke[keep] = false; keep++; }
      }
      sigs = keep;
      for (int n = 0; n < liveN; n++) if (live[n].Held && sigs < Sig) { Track k = live[n]; sigF[sigs] = k.F; sigE[sigs] = k.Power * Weight[VoiceOf(k.F)]; sigSeen[sigs] = frame; sigBroke[sigs] = false; sigs++; }
      count++; voice = top; lastCount = lastHeard = frame; changing = 0; pending = 2;
    }
  }
}
