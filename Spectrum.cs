using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
namespace RaveScreen {
  // The sound as pictures for the looks in shaders/themes: 64 bands from 35 Hz to 14 kHz, 60 rows a second, and the latest wave form.
  // Push runs on the audio thread, Upload on the render thread. Rows are handed over late by the speaker's delay, like the beats.
  public sealed class Spectrum {
    public const int Bands = 64, Rows = 256, Wave = 512; const int N = 2048, Ring = 512;
    readonly float[] buf = new float[N], win = new float[N], re = new float[N], im = new float[N], cos = new float[N / 2], sin = new float[N / 2];
    readonly float[,] ring = new float[Ring, Bands], waves = new float[Ring, Wave]; readonly double[] at = new double[Ring]; readonly float[] top = new float[Bands];
    readonly float[] row = new float[Bands], wave = new float[Wave]; GCHandle pinRow, pinWave; readonly object gate = new object(); readonly Stopwatch clock = Stopwatch.StartNew();
    int fill, since, written, read; double heard; int specTex, waveTex; public int Row;
    public Spectrum() {
      for (int i = 0; i < N; i++) win[i] = 0.5f - 0.5f * (float)Math.Cos(2 * Math.PI * i / N);
      for (int i = 0; i < N / 2; i++) { cos[i] = (float)Math.Cos(2 * Math.PI * i / N); sin[i] = -(float)Math.Sin(2 * Math.PI * i / N); }
      for (int b = 0; b < Bands; b++) top[b] = -30;
      pinRow = GCHandle.Alloc(row, GCHandleType.Pinned); pinWave = GCHandle.Alloc(wave, GCHandleType.Pinned);
    }
    public void Push(float[] m, int n, int sr) {
      int hop = sr / 60;
      for (int i = 0; i < n; i++) { buf[fill] = m[i]; fill = (fill + 1) % N; if (++since >= hop) { since = 0; Line(sr); } }
    }
    void Line(int sr) {
      for (int i = 0; i < N; i++) { int r = 0; for (int k = 1, v = i; k < N; k <<= 1, v >>= 1) r = r << 1 | v & 1; re[r] = buf[(fill + i) % N] * win[i]; im[r] = 0; }
      for (int len = 2; len <= N; len <<= 1) for (int i = 0, h = len / 2, st = N / len; i < N; i += len) for (int k = 0; k < h; k++) {
        float c = cos[k * st], s = sin[k * st], xr = re[i + k + h] * c - im[i + k + h] * s, xi = re[i + k + h] * s + im[i + k + h] * c;
        re[i + k + h] = re[i + k] - xr; im[i + k + h] = im[i + k] - xi; re[i + k] += xr; im[i + k] += xi;
      }
      lock (gate) {
        int w = written % Ring; float all = -90; for (int b = 0; b < Bands; b++) if (top[b] > all) all = top[b];
        for (int b = 0; b < Bands; b++) {
          double f0 = 35 * Math.Pow(400, b / (double)Bands), f1 = 35 * Math.Pow(400, (b + 1) / (double)Bands); int a0 = Math.Max(1, (int)(f0 * N / sr)), a1 = Math.Min(N / 2 - 1, Math.Max(a0 + 1, (int)Math.Ceiling(f1 * N / sr))); float p = 0;
          for (int k = a0; k < a1; k++) p = Math.Max(p, re[k] * re[k] + im[k] * im[k]);
          float db = 10f * (float)Math.Log10(p / (N * N / 16f) + 1e-9f) + 0.35f * b; top[b] = Math.Max(Math.Max(db, top[b] - 0.03f), -60f);   // each band against its own loudest moment of the last half minute or so
          float v = 1f + (db - Math.Max(top[b], all - 24f)) / 36f; ring[w, b] = v < 0 ? 0 : v > 1 ? 1 : v;
        }
        for (int i = 0; i < Wave; i++) waves[w, i] = buf[(fill + N - 2 * Wave + 2 * i) % N];
        at[w] = heard = clock.Elapsed.TotalSeconds; written++;
      }
    }
    /// For pictures without sound: a row made from the numbers of the scripted track.
    public void Fake(ref AudioFrame a, double t) {
      lock (gate) {
        int w = written % Ring;
        for (int b = 0; b < Bands; b++) { float x = b / 63f, g = x < 0.2f ? a.Sub : x < 0.35f ? a.Bass : x < 0.7f ? a.Mid : 0.4f * a.High + 0.6f * a.Hat * a.High; float v = g * (0.72f + 0.28f * (float)Math.Sin(b * 1.7 + t * 5.1) * (float)Math.Sin(b * 0.61 - t * 2.3)); ring[w, b] = v < 0 ? 0 : v > 1 ? 1 : v; }
        for (int i = 0; i < Wave; i++) waves[w, i] = 0.5f * a.Sub * (float)Math.Sin(i * 0.035 + t * 60) + 0.2f * a.Mid * (float)Math.Sin(i * 0.17 + t * 130) + 0.08f * a.High * (float)Math.Sin(i * 1.3 + t * 700);
        at[w] = -99; written++;
      }
    }
    public void Upload(int delayMs) {
      if (specTex == 0) { specTex = Tex(Bands, Rows); waveTex = Tex(Wave, 1); }
      lock (gate) { // a paused player sends nothing at all: that is silence, not the last loud moment
        double t = clock.Elapsed.TotalSeconds;
        if (heard > 0 && t - heard > 0.3) { int w = written % Ring; for (int b = 0; b < Bands; b++) ring[w, b] = 0; for (int i = 0; i < Wave; i++) waves[w, i] = 0; at[w] = t; written++; }
      }
      Gl.glActiveTexture(0x84C0); bool any = false;
      while (true) {
        lock (gate) {
          if (written - read > Ring - 2) read = written - Ring / 2;
          if (read >= written || at[read % Ring] > clock.Elapsed.TotalSeconds - delayMs / 1000.0) break;
          int r = read % Ring; for (int b = 0; b < Bands; b++) row[b] = ring[r, b]; for (int i = 0; i < Wave; i++) wave[i] = waves[r, i]; read++;
        }
        Row = (Row + 1) % Rows; any = true; Gl.glBindTexture(0x0DE1, specTex); Gl.glTexSubImage2D(0x0DE1, 0, 0, Row, Bands, 1, 0x1903, 0x1406, pinRow.AddrOfPinnedObject());
      }
      if (any) { Gl.glBindTexture(0x0DE1, waveTex); Gl.glTexSubImage2D(0x0DE1, 0, 0, 0, Wave, 1, 0x1903, 0x1406, pinWave.AddrOfPinnedObject()); }
    }
    public void Bind() { Gl.glActiveTexture(0x84C3); Gl.glBindTexture(0x0DE1, specTex); Gl.glActiveTexture(0x84C4); Gl.glBindTexture(0x0DE1, waveTex); Gl.glActiveTexture(0x84C0); }
    static int Tex(int w, int h) {
      int t = 0; Gl.glGenTextures(1, ref t); Gl.glBindTexture(0x0DE1, t); Gl.glTexImage2D(0x0DE1, 0, 0x822E, w, h, 0, 0x1903, 0x1406, IntPtr.Zero);
      Gl.glTexParameteri(0x0DE1, 0x2801, 0x2601); Gl.glTexParameteri(0x0DE1, 0x2800, 0x2601); Gl.glTexParameteri(0x0DE1, 0x2802, 0x812F); Gl.glTexParameteri(0x0DE1, 0x2803, 0x2901); return t;
    }
  }
}
