using System;
namespace RaveScreen {
  // Makes what a microphone hears in a room fit for the beat engines, in place. Used only while a microphone is the sound source. Three slow things, none of
  // which looks ahead or holds the sound back:
  // The gate. Microphones differ by 40 dB, so no level means silence. Each of six bands remembers its quietest moment; music stands well over those and moves,
  // room noise stays just above them. While there is only noise, nothing at all is handed on, so the engines see a pause and the lights rest.
  // The bass. A small microphone hears little of it. A shelf brings it back to the least that finished songs have; a microphone that hears enough is left alone.
  // The level. The mean power of the last minute of music is brought to that of a finished song. Breakdowns and drops keep their size.
  public sealed class RoomEar {
    const int Bands = 6; const float Step = 0.05f; static readonly double[] Hz = { 63, 158, 397, 1003, 2530, 5660 };
    const double Target = 0.032, Memory = 60, Low = 0.55, MaxBass = 18;       // wanted mean power (-15 dB), seconds, least bass against all the rest, dB
    readonly double[] b0 = new double[Bands], a1 = new double[Bands], a2 = new double[Bands], z1 = new double[Bands], z2 = new double[Bands], sum = new double[Bands], now = new double[Bands], floor = new double[Bands], mid = new double[Bands];
    const double Never = 1e9; double wake, shutAt, s0, s1, s2, t1, t2, y1, y2, all, bassPow, restPow, heard, idle, move, enough; int rate, frame, fill; float gain, goal, slope; bool any;
    public bool Open; public double Bass, Level;      // music is there; the shelf and the level now, in dB. For tests

    public void Reset() { rate = 0; }
    void Setup(int sr) {
      rate = sr; frame = (int)(sr * Step); fill = 0; any = Open = false; wake = Never; all = bassPow = restPow = heard = idle = move = enough = y1 = y2 = Bass = Level = 0; gain = goal = slope = 0;
      for (int b = 0; b < Bands; b++) {
        double w = 2 * Math.PI * Math.Min(Hz[b], 0.4 * sr) / sr, a = Math.Sin(w) / 2 / 1.08; b0[b] = a / (1 + a); a1[b] = -2 * Math.Cos(w) / (1 + a); a2[b] = (1 - a) / (1 + a); z1[b] = z2[b] = sum[b] = 0;
      }
      Shelf();
    }
    void Shelf() {                                     // low shelf at 120 Hz
      double A = Math.Pow(10, Bass / 40), w = 2 * Math.PI * 120 / rate, c = Math.Cos(w), a = Math.Sin(w) / 2 * Math.Sqrt(2), q = 2 * Math.Sqrt(A) * a, d = A + 1 + (A - 1) * c + q;
      s0 = A * (A + 1 - (A - 1) * c + q) / d; s1 = 2 * A * (A - 1 - (A + 1) * c) / d; s2 = A * (A + 1 - (A - 1) * c - q) / d; t1 = -2 * (A - 1 + (A + 1) * c) / d; t2 = (A + 1 + (A - 1) * c - q) / d;
    }
    public void Process(float[] m, int n, int sr) {
      if (sr < 8000) return; if (sr != rate) Setup(sr);
      for (int i = 0; i < n; i++) {
        double x = m[i]; if (!(x > -16 && x < 16)) x = 0;       // NaN and rubbish
        all += x * x;
        for (int b = 0; b < Bands; b++) { double u = b0[b] * x, y = u + z1[b]; z1[b] = z2[b] - a1[b] * y; z2[b] = -u - a2[b] * y; sum[b] += y * y; }
        double v = s0 * x + y1; y1 = s1 * x - t1 * v + y2; y2 = s2 * x - t2 * v;
        if (x * x > wake) { Open = true; enough = 2; wake = Never; gain = (float)Math.Pow(10, Level / 20); slope = 0; }      // a stop inside a song ends with its first hit
        gain += slope; m[i] = (float)(v * gain);
        if (++fill >= frame) Frame();
      }
    }
    void Frame() {
      double total = all / fill; fill = 0; all = 0;
      if (Math.Abs(y1) < 1e-20) y1 = y2 = 0; for (int b = 0; b < Bands; b++) if (Math.Abs(z1[b]) < 1e-20) z1[b] = z2[b] = 0;
      if (total > 1e-11) Judge(total); else Shut();                 // a microphone that is off, or still starting, says nothing about the room
      if (Open) {
        double low = Math.Max(0, sum[0] / frame - 1.5 * Math.Pow(10, floor[0] / 10)), k = Step / Math.Min(Memory, heard += Step);
        bassPow += (low - bassPow) * k; restPow += (Math.Max(0, total - sum[0] / frame) - restPow) * k;
        double want = Math.Max(0, Math.Min(MaxBass, 10 * Math.Log10((Low * restPow + 1e-12) / (bassPow + 1e-12)))); Bass += Math.Max(-3 * Step, Math.Min(1 * Step, want - Bass)); Shelf();
        Level = Math.Min(50, 10 * Math.Log10(Target / (restPow + bassPow * Math.Pow(10, Bass / 10) + 1e-12)));
      }
      Array.Clear(sum, 0, Bands); goal = Open ? (float)Math.Pow(10, Level / 20) : 0; if (slope != 0 && goal == 0 && gain < 1e-4f) gain = 0; slope = (goal - gain) / frame;
    }
    // Is this music? Mean height of the bands over their quietest moments, gathered over about a second.
    void Judge(double total) {
      double over = 0, shift = 0, creep;
      bool strong = Open && total > 0.06 * (bassPow + restPow);       // not far under the music: more likely a held note than the room, so wait longer
      creep = (move > 0.4 || idle < 3 ? 0.15 : strong ? 0.35 : 1) * Step;   // a sound that has long been perfectly steady is noise, also when it is new
      for (int b = 0; b < Bands; b++) {
        double p = sum[b] / frame; now[b] = any ? now[b] + (p - now[b]) * 0.35 : p; double d = 10 * Math.Log10(now[b] + 1e-12);
        if (!any) floor[b] = mid[b] = d; mid[b] += (d - mid[b]) * 0.1; shift += Math.Abs(d - mid[b]) / Bands;
        floor[b] = d < floor[b] ? floor[b] + (d - floor[b]) * 0.5 : floor[b] + creep; over += (d - floor[b]) / Bands;
      }
      any = true; idle += Step; move += (shift - move) * Step / 2;
      over -= 2.2; enough = Math.Max(0, Math.Min(Open ? 2 : 7, enough + Step * (over > 0 ? Math.Min(over, 15) : (strong ? 0.4 : 2) * over)));
      if (!Open && enough >= 7) { Open = true; enough = 2; } else if (Open && enough <= 0) Shut();
      if (idle - shutAt > 4 || Open) wake = Never;
    }
    void Shut() { if (Open) { shutAt = idle; wake = 4 * (bassPow + restPow); } Open = false; enough = 0; }
  }
}
