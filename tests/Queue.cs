// Does a flash come at the right time after the sound, whatever the speaker delay? Plays a click track into the app's ears and measures, for each click,
// how long after the click came in the lamps rose. Virtual time, no sound, no window. Expected: the delay itself, plus or minus a frame and what the ears need.
// Build like tests/OnBeat.cs with tests\Queue.cs in its place. Run it next to beat.onnx and onnxruntime.dll. Exit code 1 when a check fails.
// On code from before Beats had DelayMs it holds the sound back itself, as AudioCapture did then, so both can be compared.
using System;
using System.Collections.Generic;
using System.Reflection;
namespace RaveScreen {
  static class QueueTest {
    const int Rate = 48000, Block = 480; const double Step = 0.5, First = 1.0;
    static float Click(double t) {    // a kick with a snap, twice a second
      double x = (t - First) % Step; if (t < First || x > 0.15) return 0; return (float)(0.7 * Math.Exp(-x * 25) * Math.Sin(2 * Math.PI * (55 * x + 3 * (1 - Math.Exp(-x * 40)))) + 0.25 * Math.Exp(-x * 300) * Math.Sin(x * 40000));
    }
    static bool Run(int delay, int then) {
      Beats beats = new Beats(); FieldInfo own = typeof(Beats).GetField("DelayMs"); Director dir = new Director(); Look look = new Look(); beats.Net.StartInline(AppDomain.CurrentDomain.BaseDirectory);
      FieldInfo lamps = typeof(Director).GetField("lamp", BindingFlags.NonPublic | BindingFlags.Instance), ticks = typeof(Director).GetField("tick", BindingFlags.NonPublic | BindingFlags.Instance);
      Queue<KeyValuePair<double, float[]>> held = new Queue<KeyValuePair<double, float[]>>(); List<double> wait = new List<double>(), beat = new List<double>(); double heard = 0, last = 0; float before = 0; const double Dt = 1 / 60.0;
      for (int n = 0; n < 40 * 60; n++) {
        double t = n * Dt; int ms = t < 20 ? delay : then; if (own != null) own.SetValue(beats, ms);
        for (; heard + 0.01 <= t; heard += 0.01) { float[] b = new float[Block]; for (int i = 0; i < Block; i++) b[i] = Click(heard + i / (double)Rate); if (own != null) beats.Push(b, Block, Rate); else held.Enqueue(new KeyValuePair<double, float[]>(heard + 0.01, b)); }
        while (held.Count > 0 && t - held.Peek().Key >= 0.001 * ms) beats.Push(held.Dequeue().Value, Block, Rate);
        AudioFrame a = beats.Read(Dt); dir.Update(a, (float)Dt, look); float v = 0; foreach (float l in (float[])lamps.GetValue(dir)) v = Math.Max(v, l);
        bool steady = t > 10 && t < 20 || t > 23;
        if (steady && v > before + 0.12f && t - last > 0.2) { double w = t - 0.001 * ms - First; wait.Add(1000 * (w - Math.Round(w / Step) * Step) + ms); last = t; } before = v;
        if (t > 10 && (bool)ticks.GetValue(dir)) beat.Add(t);
      }
      double[] w1 = wait.ToArray(); Array.Sort(w1); double low = 9, high = 0; for (int i = 1; i < beat.Count; i++) { low = Math.Min(low, beat[i] - beat[i - 1]); high = Math.Max(high, beat[i] - beat[i - 1]); }
      bool changed = then != delay; double mid = w1.Length > 0 ? w1[w1.Length / 2] : 999; bool ok = beat.Count > 50 && low > 0.2 && (changed || Math.Abs(mid - delay) < 35);
      Console.WriteLine("delay {0,3} ms{1}: {2} flashes, light after sound: median {3:0} ms, 10% {4:0}, 90% {5:0}; {6} beats, gaps {7:0.00} to {8:0.00} s  {9}", delay, changed ? " then " + then : "", w1.Length, mid, w1.Length > 0 ? w1[w1.Length / 10] : 0, w1.Length > 0 ? w1[w1.Length * 9 / 10] : 0, beat.Count, low, high, ok ? "ok" : "WRONG");
      return ok;
    }
    static int Main() { bool ok = true; foreach (int d in new int[] { 0, 150, 400 }) ok &= Run(d, d); ok &= Run(150, 250); ok &= Run(250, 150); return ok ? 0 : 1; }
  }
}
