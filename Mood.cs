using System;
namespace RaveScreen {
  // Says how much the music sounds like dancing, from 0 (a gentle song) to 1 (a dance song). It does not look at the tempo. It asks how strong and
  // steady the pulse is, and how sharp the treble hits and the bass hits are. Fitted on 160 songs, checked on 160 others (82 % right).
  public sealed class Mood {
    const int N = 1024, Hop = 512, Bands = 23;
    static readonly float[] W = { 6.764f, 15.205f, 7.425f, -6.270f };   // pulse, treble hits, bass hits, constant
    volatile float dance = 1f; volatile bool known;
    public float Dance { get { return dance; } }
    public bool Known { get { return known; } }       // false until about eight seconds of music have been heard
    public readonly float[] F = new float[3]; public int Seconds;   // the last measurements, for tests
    public float Raw;                                                // their weighted sum; above 0 is dance

    // Drive says how hard the music hits, whatever its tempo or pulse: near 1 for club music and bangers, near 0 for gentle songs. It reads the last eight
    // seconds: how much of the treble and of the bass arrives as sudden hits, how noise-like the sound is, how far loud and quiet moments lie apart, and how
    // far the peaks stand out. Ratios only, so the volume does not matter. First value after three seconds of music; it rises fast and falls slowly.
    // Fitted on 36 songs, checked on 36 others: on the right side of one half 84 % of the time (hard songs 98 %, gentle songs only 61 %).
    static readonly float[] V = { 6.089f, 25.53f, -8.510f, 0.1760f, -0.2137f, -2.451f };   // treble hits, noise, bass hits, loud to quiet, peaks, constant
    volatile float drive = 1f; float firm; int heard, quiet;
    public float Drive { get { return drive; } }
    public volatile float Extra;                          // added to the sum of Drive: a room smears the hits, so a microphone hears every song softer
    readonly float[,] past = new float[Bands, 9]; readonly float[] nine = new float[9];   // each band's last nine loudnesses
    float[] power, rms, peak, bassHit, trebleHit, trebleAll, noise, order;               // one of each per frame, the last eight seconds

    readonly float[] buf = new float[N], win = new float[N], re = new float[N], im = new float[N], cos = new float[N / 2], sin = new float[N / 2];
    readonly int[] lo = new int[Bands], hi = new int[Bands]; readonly bool[] treble = new bool[Bands]; int trebles;
    readonly float[,] g = new float[2, Bands];
    float[] all, low, high, energy; int rate, fill, frame, sinceEval, len8, len4, len12; double sum12; float smooth; bool any;

    void Setup(int sr) {
      rate = sr; fill = frame = sinceEval = 0; sum12 = 0;
      for (int i = 0; i < N; i++) win[i] = 0.5f - 0.5f * (float)Math.Cos(2 * Math.PI * i / N);
      for (int i = 0; i < N / 2; i++) { cos[i] = (float)Math.Cos(2 * Math.PI * i / N); sin[i] = -(float)Math.Sin(2 * Math.PI * i / N); }
      double hz = (double)sr / N; trebles = 0;
      for (int b = 0; b < Bands; b++) {
        double f0 = b == 0 ? 30 : 200 * Math.Pow(55, (b - 1) / 22.0), f1 = b == 0 ? 130 : 200 * Math.Pow(55, b / 22.0);
        lo[b] = Math.Max(1, (int)Math.Ceiling(f0 / hz)); hi[b] = Math.Min(N / 2 - 1, (int)Math.Ceiling(f1 / hz) - 1);
        if (hi[b] < lo[b]) lo[b] = hi[b] = Math.Max(1, (int)Math.Round(f0 / hz));
        treble[b] = f0 >= 1500; if (treble[b]) trebles++;
      }
      double fps = (double)sr / Hop; len12 = (int)(12 * fps); len8 = (int)(8 * fps); len4 = (int)(4 * fps);
      all = new float[len8]; low = new float[len8]; high = new float[len8]; energy = new float[len12];
      power = new float[len8]; rms = new float[len8]; peak = new float[len8]; bassHit = new float[len8]; trebleHit = new float[len8]; trebleAll = new float[len8]; noise = new float[len8]; order = new float[len8]; heard = quiet = 0;
      Array.Clear(g, 0, g.Length);
    }
    public void Push(float[] mono, int count, int sampleRate) {
      if (sampleRate < 8000) return; if (sampleRate != rate) Setup(sampleRate);
      for (int i = 0; i < count; i++) { buf[fill++] = mono[i]; if (fill == N) { Frame(); Array.Copy(buf, Hop, buf, 0, N - Hop); fill = N - Hop; } }
    }
    void Frame() {
      for (int i = 0, j = 0; i < N; i++) {                      // windowed samples in bit-reversed order
        re[j] = buf[i] * win[i]; im[j] = 0; int m = N >> 1; while (m >= 1 && (j & m) != 0) { j ^= m; m >>= 1; } j |= m;
      }
      for (int s = 2; s <= N; s <<= 1) for (int i = 0; i < N; i += s) for (int k = 0, h = s >> 1, st = N / s; k < h; k++) {
        float c = cos[k * st], d = sin[k * st], x = re[i + k + h] * c - im[i + k + h] * d, y = re[i + k + h] * d + im[i + k + h] * c;
        re[i + k + h] = re[i + k] - x; im[i + k + h] = im[i + k] - y; re[i + k] += x; im[i + k] += y;
      }
      float total = 0; const float scale = 4f / ((float)N * N); for (int i = 1; i < N / 2; i++) { re[i] = (re[i] * re[i] + im[i] * im[i]) * scale; total += re[i]; }
      if (total < 1e-8f) { quiet++; return; }                   // silence is not evidence of anything
      if (quiet > 2 * rate / Hop) heard = 0; quiet = 0;         // after more than two seconds of it, Drive starts afresh
      int e = frame % len12; sum12 += total - energy[e]; energy[e] = total;
      float rf = Math.Max(1e-8f, (float)(sum12 / Math.Min(frame + 1, len12))), a = 0, l = 0, h2 = 0; int slot = frame % len8, old = frame % 2;
      float th = 0, ta = 0, bh = 0; int at = heard % len8, ago = heard % 9;
      for (int b = 0; b < Bands; b++) {
        float v = 0; for (int i = lo[b]; i <= hi[b]; i++) v += re[i];
        past[b, ago] = v; float hit = 0;                        // a hit is what stands above the band's middle value of the last tenth of a second
        if (heard >= 8) {
          for (int i = 0; i < 9; i++) { float x = past[b, i]; int j = i; while (j > 0 && nine[j - 1] > x) { nine[j] = nine[j - 1]; j--; } nine[j] = x; }
          hit = Math.Max(0, v - nine[4]);
        }
        if (b == 0) bh = hit; if (treble[b]) { th += hit; ta += v; }
        float lg = (float)Math.Log(1 + 100 * v / rf), rise = frame < 2 ? 0 : Math.Max(0, lg - g[old, b]); g[old, b] = lg;   // louder than two frames (about 22 ms) ago
        a += rise; if (b == 0) l = rise; if (treble[b]) h2 += rise;
      }
      all[slot] = a / Bands; low[slot] = l; high[slot] = h2 / trebles; frame++;
      double ms = 0, pk = 0; for (int i = N - Hop; i < N; i++) { double x = buf[i] * (double)buf[i]; ms += x; if (x > pk) pk = x; }
      double logs = 0, sum = 0; int f0 = (int)Math.Ceiling(150.0 * N / rate), f1 = (int)Math.Ceiling(8000.0 * N / rate);
      for (int i = f0; i < f1; i++) { double x = re[i] + 1e-12; logs += Math.Log(x); sum += x; }
      power[at] = total; rms[at] = (float)(ms / Hop); peak[at] = (float)pk; bassHit[at] = bh; trebleHit[at] = th; trebleAll[at] = ta;
      noise[at] = (float)(Math.Exp(logs / (f1 - f0)) / (sum / (f1 - f0))); heard++;
      if (heard >= 3 * (rate / Hop) && heard % (rate / Hop) == 0) Hard();
      if (frame >= len8 && ++sinceEval >= rate / Hop) { sinceEval = 0; Judge(); }
    }
    void Hard() {
      int n = Math.Min(heard, len8); double t = 0, b = 0, th = 0, ta = 0, f = 0, m = 0;
      for (int i = 0; i < n; i++) { t += power[i]; b += bassHit[i]; th += trebleHit[i]; ta += trebleAll[i]; f += noise[i]; m += rms[i]; }
      Array.Copy(rms, order, n); Array.Sort(order, 0, n); double loud = order[(int)(0.95 * (n - 1))] + 1e-20, soft = order[(int)(0.30 * (n - 1))] + 1e-20;
      Array.Copy(peak, order, n); Array.Sort(order, 0, n); double top = order[(int)(0.98 * (n - 1))];
      double r = V[0] * th / (ta + 1e-20) + V[1] * f / n + V[2] * b / t + V[3] * 10 * Math.Log10(loud / soft) + V[4] * 10 * Math.Log10(top / (m / n + 1e-20) + 1e-20) + V[5] + Extra;
      float x = (float)Math.Max(-4, Math.Min(4, r)); firm = heard < 4 * (rate / Hop) ? x : firm + (x - firm) * (x > firm ? 0.3f : 0.045f);
      drive = 1f / (1f + (float)Math.Exp(-firm));
    }
    void Judge() {
      double l = 0, h = 0, m = 0; for (int i = 1; i <= len4; i++) { int s = (frame - i + len8 * 4) % len8; l += low[s]; h += high[s]; }
      for (int i = 0; i < len8; i++) m += all[i]; m /= len8; double z = 1e-12; for (int i = 0; i < len8; i++) z += (all[i] - m) * (all[i] - m);
      int k0 = (int)(0.30 * rate / Hop), k1 = (int)(1.0 * rate / Hop), at = frame % len8; double best = 0;
      for (int k = k0; k < k1; k++) { double c = 0; for (int i = 0; i + k < len8; i++) c += (all[(at + i) % len8] - m) * (all[(at + i + k) % len8] - m); c = c / z * len8 / (len8 - k); if (c > best) best = c; }
      F[0] = (float)best; F[1] = (float)(h / len4); F[2] = (float)(l / len4); Seconds++;
      Raw = W[0] * F[0] + W[1] * F[1] + W[2] * F[2] + W[3];
      float r = Math.Max(-4f, Math.Min(4f, Raw)); smooth = any ? smooth + (r - smooth) / 12f : r; any = true;   // the last dozen seconds count
      dance = 1f / (1f + (float)Math.Exp(-1.3 * smooth)); known = true;
    }
  }
}
