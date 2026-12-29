using System;
namespace RaveScreen {
  // Where we are in the music, from what has been heard so far: which beat of the bar this is, and how far a build-up is.
  // The bar: the beat model gives two values for every moment, how surely it is a beat and how surely it is the "one" of a bar. Every reading lays the beat
  // clock over the second value and gives a vote to each of the four beats; the votes of the last seconds decide, and once decided it takes clearly more votes to move the one.
  // The build-up: the high notes grow louder bar after bar, in even steps and not in one jump. It counts sooner when the bass is gone, but the bass may also stay.
  public sealed class Phrase {
    readonly object gate = new object();
    // the bar. votes[i]: for the beat i places after the one at time at.
    readonly double[] votes = new double[4], old = new double[4]; double at, gap, seen; bool sure; int one;
    const double Memory = 8;
    // y: for every frame of a reading how surely it is a beat, and how surely a one. end: the time just after the last frame. perSecond: frames a second.
    public void Read(float[] y, double end, double perSecond, IBeatClock clock) {
      double a, b; float conf; int frames = y.Length / 2; double start = end - frames / perSecond;
      if (!clock.At(end, out a, out b, out conf) || conf < 0.25f) return;
      lock (gate) {
        double per = b - a; if (gap <= 0 || Math.Abs(per / gap - 1) > 0.04 || end - seen > 12) { Array.Clear(votes, 0, 4); sure = false; at = a; seen = -1e9; }
        int k = (int)Math.Round((a - at) / per) % 4; Array.Copy(votes, old, 4); double keep = Math.Exp(-(end - seen) / Memory); at = a; gap = per; seen = end;
        for (int i = 0; i < 4; i++) {
          double sum = 0; int n = 0;
          for (double t = a + (i - 4) * per; t > start + 0.1 && n < 6; t -= 4 * per) {
            int f = (int)Math.Round((t - start) * perSecond); double v = -9; for (int j = Math.Max(0, f - 2); j <= Math.Min(frames - 1, f + 2); j++) v = Math.Max(v, y[2 * j + 1]);
            sum += 1 / (1 + Math.Exp(-v)); n++;
          }
          votes[i] = old[((i + k) % 4 + 4) % 4] * keep + (n > 0 ? sum / n : 0) * (1 - keep);
        }
        // turn the count so that votes[0] stays the one we hold; move it only for a clear lead
        int best = 0; for (int i = 1; i < 4; i++) if (votes[i] > votes[best]) best = i;
        double second = 0; for (int i = 0; i < 4; i++) if (i != best) second = Math.Max(second, votes[i]);
        int held = ((one - k) % 4 + 4) % 4;
        if (!sure || best != held && votes[best] > 1.5 * votes[held] + 0.03) { one = best; sure = votes[best] > 1.8 * second + 0.03; } else { one = held; if (votes[held] < 0.8 * second) sure = false; }
      }
    }
    // 1..4: the place in the bar of the beat at time t; 0 while unknown.
    public int Beat(double t) {
      lock (gate) return sure && gap > 0 ? (((int)Math.Round((t - at) / gap) - one) % 4 + 4) % 4 + 1 : 0;
    }

    // the build-up. Four times a second one row: how loud the bass, the middle, the highs and the air are, in dB. The mean is taken over dB, not over power:
    // that way the sound between the drum hits counts, and there a build-up shows even while the drums go on.
    const int Bands = 4, Rows = 240; const double Step = 0.25;
    readonly double[][] rows = new double[Rows][]; readonly double[] sorted = new double[Rows], power = new double[Bands], sum = new double[Bands]; int rowsIn, blocks, inBlock, rate; Biquad[] f; float build;
    public float Build { get { return build; } }     // 0..1
    public void Push(float[] mono, int count, int sampleRate) {
      if (rate != sampleRate) {
        rate = sampleRate; rowsIn = blocks = inBlock = 0; build = 0; Array.Clear(power, 0, Bands); Array.Clear(sum, 0, Bands);
        f = new Biquad[] { new Biquad(120, rate, false), new Biquad(400, rate, true), new Biquad(2500, rate, true), new Biquad(8000, rate, true), new Biquad(2500, rate, false) };
      }
      int block = rate / 100;
      for (int i = 0; i < count; i++) {
        double x = mono[i], lo = f[0].Run(x), mid = f[4].Run(f[1].Run(x)), hi = f[2].Run(x), air = f[3].Run(x);
        power[0] += lo * lo; power[1] += mid * mid; power[2] += hi * hi; power[3] += air * air;
        if (++inBlock < block) continue;
        for (int b = 0; b < Bands; b++) { sum[b] += 10 * Math.Log10(power[b] / block + 1e-9); power[b] = 0; } inBlock = 0;
        if (++blocks < (int)(Step * 100)) continue;
        double[] r = rows[rowsIn % Rows] ?? (rows[rowsIn % Rows] = new double[Bands]); for (int b = 0; b < Bands; b++) { r[b] = sum[b] / blocks; sum[b] = 0; } blocks = 0; rowsIn++; Rise();
      }
    }
    double Row(int ago, int band) { return rows[(rowsIn - 1 - ago) % Rows][band]; }
    double Usual(int band) { int n = Math.Min(rowsIn, Rows); for (int i = 0; i < n; i++) sorted[i] = Row(i, band); Array.Sort(sorted, 0, n); return sorted[(int)(0.8 * (n - 1))]; }
    static double C(double v) { return Math.Max(0, Math.Min(1, v)); }
    void Rise() {
      // how far the bass is out: against how loud it usually was in the last minute
      double usual = Usual(0), lows = -99, floor = Math.Max(Usual(1), Usual(2)) - 45, best = 0; for (int i = 0; i < Math.Min(8, rowsIn); i++) lows = Math.Max(lows, Row(i, 0));
      double away = C((usual - lows - 4) / 6);
      // over the last 8 and 16 seconds, in quarters: every quarter louder than the one before, and no single one of them most of the way
      for (int n = 8; n <= 16 && rowsIn >= 4 * n; n += 8) for (int b = 1; b < Bands; b++) {
        double first = 0, last = 0, small = 99, big = 0;
        for (int q = 0; q < 4; q++) { double m = 0; for (int i = 0; i < n; i++) m += Math.Max(floor, Row((3 - q) * n + i, b)) / n; if (q == 0) first = m; else { small = Math.Min(small, m - last); big = Math.Max(big, m - last); } last = m; }
        double rise = last - first; if (rise > 0 && small > -0.3) best = Math.Max(best, C((rise - 6 + 5 * away) / 4) * C((0.65 + 0.1 * away - big / rise) / 0.15));
      }
      double to = C(1.1 * best * (0.6 + 0.4 * away)); build += (float)((to - build) * Step / (to > build ? 1.5 : 0.7));
      // the bass is back: it is over
      if (rowsIn > 10 && Row(0, 0) > usual - 3) { double before = -99; for (int i = 2; i < 10; i++) before = Math.Max(before, Row(i, 0)); if (before < usual - 8) build = 0; }
    }
    sealed class Biquad {
      readonly double b0, b1, b2, a1, a2; double z1, z2;
      public Biquad(double hz, int rate, bool high) { double w = 2 * Math.PI * hz / rate, c = Math.Cos(w), q = Math.Sin(w) / Math.Sqrt(2), a = 1 + q, k = high ? 1 + c : 1 - c; b0 = b2 = k / 2 / a; b1 = (high ? -k : k) / a; a1 = -2 * c / a; a2 = (1 - q) / a; }
      public double Run(double x) { double y = b0 * x + z1; z1 = b1 * x - a1 * y + z2; z2 = b2 * x - a2 * y; return y; }
    }
  }
}
