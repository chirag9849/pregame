// The light on long notes, tried on made-up sound: rise about 0.5 s, stay, sink over 1.2 s, once a note, and nothing new when only drums play.
// Build: csc /optimize /platform:x64 /out:<folder>\Held.exe tests\Held.cs Director.cs AudioCapture.cs Room.cs BeatEngine.cs SlowEngine.cs BeatNet.cs Beats.cs Phrase.cs Mood.cs Sustain.cs SpeakerLink.cs
// Run:   Held.exe [print]     With /define:OLD and a Director.cs from before the long notes it prints only the drums line, to compare. Needs beat.onnx next to it.
using System;
using System.Reflection;
namespace RaveScreen {
  static class HeldTest {
    const int Rate = 44100, Block = 441; static Random rng; static bool print; static int fails;
    static FieldInfo F(string n) { return typeof(Director).GetField(n, BindingFlags.NonPublic | BindingFlags.Instance); }
    static void Tone(float[] x, double t0, double t1, double f, double amp) {
      for (int h = 1; h <= 4 && f * h < 8000; h++) for (int i = (int)(t0 * Rate); i < (int)((t1 + 0.05) * Rate) && i < x.Length; i++) {
        double t = (double)i / Rate, env = Math.Min(1, (t - t0) / 0.02) * Math.Min(1, (t1 + 0.05 - t) / 0.05); x[i] += (float)(amp * env / (h * h) * Math.Sin(2 * Math.PI * f * h * t + h)); }
    }
    static void Pad(float[] x, double t0, double t1, double root) { Tone(x, t0, t1, root, 0.12); Tone(x, t0, t1, root * 1.26, 0.12); Tone(x, t0, t1, root * 1.5, 0.12); }
    static void Drums(float[] x, double t0, double t1) {
      int n = 0; for (double s = t0; s < t1; s += 0.25, n++) {
        double ph = 0; for (int i = (int)(s * Rate), k = 0; k < Rate / 4 && i < x.Length; i++, k++) {
          double t = (double)k / Rate, noise = 2 * rng.NextDouble() - 1; ph += 2 * Math.PI * (50 + 110 * Math.Exp(-t / 0.025)) / Rate;
          x[i] += (float)(0.1 * noise * Math.Exp(-t / 0.025) + (n % 2 == 0 ? 0.6 * Math.Exp(-t / 0.1) * Math.Sin(ph) : 0) + (n % 4 == 2 ? 0.25 * noise * Math.Exp(-t / 0.07) : 0)); }
      }
    }
    // notes: the times each note starts and ends.
    static void Run(string name, float[] x, double[] notes, int feel) {
      Beats beats = new Beats(); beats.Net.StartInline(AppDomain.CurrentDomain.BaseDirectory); Mood mood = new Mood(); Director d = new Director(); Look o = new Look();
      d.Intensity = 1.5f; d.Mellow = feel == 1; d.Auto = feel == 2; F("rnd").SetValue(d, new Random(5)); float[] m = new float[Block], was = new float[6]; int flashes = 0; float last = 0; double sum = 0;
#if !OLD
      Sustain s = new Sustain(); float before = 0, up = 0, most = 0, step = 0, turn = 0, low = 0; int rises = 0, still = 0, turns = 0, dir = 0; double from = 0, top = 0, end = 0; string life = "";
#endif
      for (int k = 0; k < x.Length / Block; k++) {
        Array.Copy(x, k * Block, m, 0, Block); double t = (k + 1) * 0.01; beats.Push(m, Block, Rate); mood.Push(m, Block, Rate);
#if !OLD
        s.Push(m, Block, Rate); s.Read(d.Note);
#endif
        AudioFrame a = beats.Read(0.01); if (mood.Known) d.Dance = mood.Dance; d.Update(a, 0.01f, o);
        float[] now = { o.Stage, o.Top, o.Left, o.Right, o.Back, o.Streak }; float lamp = ((float[])F("lamp").GetValue(d))[6]; if (lamp > last + 0.12f) flashes++; last = lamp;
        foreach (float v in now) sum = sum * 0.999 + v; sum += o.Flash + o.FlashPos;
#if !OLD
        float held = (float)F("held").GetValue(d); bool quiet = (bool)F("still").GetValue(d);
        if (held > 0 && before == 0) { rises++; from = t; top = 0; } if (held == 1 && before < 1) top = t; if (held < 1 && before == 1) end = t;
        if (held == 0 && before > 0) life += string.Format("  up at {0:0.00}, rise {1:0.00}, stay {2:0.00}, sink {3:0.00}", from, top - from, end - top, t - end);
        if (quiet) { still++; if (held == 1) { for (int i = 0; i < 6; i++) step = Math.Max(step, Math.Abs(now[i] - was[i])); most = Math.Max(most, o.Flash); low = low == 0 ? o.Flash : Math.Min(low, o.Flash); } }
        before = held; was = now;
        if (print && k % 25 == 0) Console.WriteLine("{0,6:0.00}  held {1:0.00}  flash {2:0.00}  stage {3:0.00}  back {4:0.00}  left {5:0.00}  right {6:0.00}  top {7:0.00}  streak {8:0.00}  drums {9}  note {10} {11:0.00}", t, held, o.Flash, o.Stage, o.Back, o.Left, o.Right, o.Top, o.Streak, F("drums").GetValue(d), d.Note.NoteCount, d.Note.NoteAge);
#endif
      }
#if OLD
      Console.WriteLine("{0}: flashes {1}, sum of all light {2:0.000}", name, flashes, sum);
#else
      bool ok = rises <= notes.Length / 2; if (!ok) fails++;
      Console.WriteLine("{0}{1}: rises {2} for {3} notes, flashes {4}, sum of all light {5:0.000}\n   {6}\n    without drums: light {7:0.00} to {8:0.00}, largest step of one lamp in 10 ms {9:0.000}", ok ? "" : "FAIL ", name, rises, notes.Length / 2, flashes, sum, life, low, most, step);
#endif
    }
    static float[] Buf(double s) { rng = new Random(7); return new float[(int)(s * Rate)]; }
    static int Main(string[] args) {
      print = args.Length > 0; float[] x = Buf(20); Drums(x, 0.5, 20); Run("drums only", x, new double[0], 0); Run("drums only, follow the song", x, new double[0], 2);
#if !OLD
      for (int feel = 0; feel < 3; feel++) {
        string f = feel == 0 ? "" : feel == 1 ? ", mellow" : ", follow the song";
        x = Buf(24); Pad(x, 2, 5, 262); Pad(x, 8, 8.4, 262); Pad(x, 10, 21, 220); Run("long notes, no drums" + f, x, new double[] { 2, 5, 10, 21 }, feel);
        x = Buf(24); Drums(x, 0.5, 24); Pad(x, 8, 11, 262); Pad(x, 14, 18, 220); Run("long notes over drums" + f, x, new double[] { 8, 11, 14, 18 }, feel);
      }
      x = Buf(34); Tone(x, 1, 4, 70, 0.3); Pad(x, 6, 9, 262); Tone(x, 11, 14, 1000, 0.2); Tone(x, 16, 19, 3500, 0.2); Pad(x, 21, 25, 262); Tone(x, 21, 25, 1300, 0.2); Tone(x, 27, 29.5, 70, 0.3); Tone(x, 29.5, 32, 1000, 0.2);
      Run("voices: low, body, lead, air, body and lead, low then lead", x, new double[] { 1, 4, 6, 9, 11, 14, 16, 19, 21, 25, 27, 29.5, 29.5, 32 }, 0);
#endif
      return fails;
    }
  }
}
