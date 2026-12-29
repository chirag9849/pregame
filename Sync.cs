using System; using System.IO; using System.Media;
namespace RaveScreen {
  // The sync test: a click from the speaker once a second and a flash with it. The click is timed as it comes back in from the PC's sound, so the flash
  // takes the same road as every light in the show, wait included. Whoever watches shifts it until the two fall together.
  public sealed class Sync {
    public volatile bool On; SoundPlayer player; double peak, last = -9, heard; readonly object gate = new object(); const double Shown = 0.07;
    public void Toggle() {
      On = !On; if (!On) { player.Stop(); return; }
      lock (gate) { peak = 0; last = -9; }
      if (player == null) { player = new SoundPlayer(new MemoryStream(Wav())); player.Load(); }
      player.PlayLooping();
    }
    /// Sound as it comes in; end is the time of its last sample.
    public void Push(float[] m, int n, int sr, double end) {
      lock (gate) { heard = end; for (int i = 0; i < n; i++) {
        double v = Math.Abs(m[i]), at = end - (n - i) / (double)sr; peak *= 1 - 0.1 / sr;
        if (v > 0.004 && v > 0.3 * peak && at - last > 0.5) last = at;
        if (v > peak) peak = v;
      } }
    }
    /// True while the flash of the last click shows. play is what the speaker is playing now. Lights that run ahead of a microphone are lit for the click that
    /// comes next, a second or two after the last one, while it is still to be heard. early: false when the lights wait, so they flash only for clicks heard.
    public bool Lit(double play, bool early = true) { lock (gate) { for (int k = 0; k < (early ? 3 : 1); k++) if (play >= last + k && play < last + k + Shown) return k == 0 || last + k > heard - 0.02; return false; } }
    public static byte[] Wav() {
      const int sr = 48000; MemoryStream s = new MemoryStream(); BinaryWriter w = new BinaryWriter(s); Random r = new Random(1);
      w.Write(0x46464952); w.Write(36 + sr * 2); w.Write(0x45564157); w.Write(0x20746d66); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(sr); w.Write(sr * 2); w.Write((short)2); w.Write((short)16); w.Write(0x61746164); w.Write(sr * 2);
      for (int i = 0; i < sr; i++) {      // a hard, short knock, over a hiss too faint to hear that keeps a Bluetooth speaker awake
        double t = (i - sr / 2) / (double)sr, v = t < 0 ? 0 : Math.Exp(-t / 0.012) * (0.5 * Math.Cos(6.2832 * 1800 * t) + 0.4 * Math.Cos(6.2832 * 220 * t));
        w.Write((short)(32767 * v + r.Next(-12, 13)));
      }
      return s.ToArray();
    }
  }
}
