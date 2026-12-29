// Does the app know where it is in the music? Runs the app's ears and two light directors on sound files, silently: one director as it is, one that is
// not told the bar and gets BeatEngine's own build-up, as before. Writes every 10 ms what they knew. tests/phrase.py makes the made-up tracks and scores all of it.
// Build: csc /optimize /platform:x64 /out:<folder>\Phrase.exe tests\Phrase.cs Phrase.cs Director.cs AudioCapture.cs Room.cs BeatEngine.cs SlowEngine.cs BeatNet.cs Beats.cs Mood.cs Sustain.cs SpeakerLink.cs
//   and put beat.onnx and onnxruntime.dll next to it.
// Run: Phrase.exe <folder of .pcm files: 16 bit, mono, 44100> <out folder> <workers>     RAVE_READINGS=<folder> keeps the model's readings for the next run.
using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading;
namespace RaveScreen {
  static class PhraseTest {
    const int Rate = 44100, Block = 441, Wait = 150;
    static T Get<T>(object o, string name) { return (T)o.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(o); }
    static readonly object disk = new object();    // two tracks can hold the very same ten seconds
    static void Keep(BeatNet net, string keep) {
      Func<float[], float[]> read = net.Reader; Directory.CreateDirectory(keep);
      net.Reader = delegate(float[] x) {
        ulong h = 14695981039346656037; byte[] b = new byte[x.Length * 4]; Buffer.BlockCopy(x, 0, b, 0, b.Length); foreach (byte q in b) h = (h ^ q) * 1099511628211;
        string f = Path.Combine(keep, h.ToString("x16")); float[] y; lock (disk) if (File.Exists(f)) { b = File.ReadAllBytes(f); y = new float[b.Length / 4]; Buffer.BlockCopy(b, 0, y, 0, b.Length); return y; }
        y = read(x); b = new byte[y.Length * 4]; Buffer.BlockCopy(y, 0, b, 0, b.Length); lock (disk) File.WriteAllBytes(f, b); return y;
      };
    }
    static void Run(string path, string to) {
      Beats beats = new Beats(); Mood mood = new Mood(); beats.Net.StartInline(AppDomain.CurrentDomain.BaseDirectory); beats.DelayMs = Wait; string keep = Environment.GetEnvironmentVariable("RAVE_READINGS"); if (keep != null) Keep(beats.Net, keep);
      Director dir = new Director(), was = new Director(); Look look = new Look(), look2 = new Look(); float[] m = new float[Block]; byte[] pcm = File.ReadAllBytes(path); int n = pcm.Length / 2 / Block, w = Wait / 10; BeatEngine club = Get<BeatEngine>(beats, "club"); float[] engine = new float[n + w];
      using (StreamWriter o = new StreamWriter(to)) {
        o.WriteLine("tick,barbeat,count,countwas,build,buildwas,drops,breakdown,bpm,flash,flashwas,view");
        for (int i = 0; i < n + w; i++) {
          for (int k = 0; k < Block; k++) m[k] = i < n ? BitConverter.ToInt16(pcm, 2 * (i * Block + k)) / 32768f : 0;
          beats.Push(m, Block, Rate); mood.Push(m, Block, Rate); engine[i] = club.Read(0).BuildUp; AudioFrame a = beats.Read(0.01); if (mood.Known) dir.Dance = was.Dance = mood.Dance; dir.Update(a, 0.01f, look);
          AudioFrame b = a; b.BarBeat = 0; b.BuildUp = i < w ? 0 : engine[i - w]; was.Update(b, 0.01f, look2); if (i < w) continue;
          o.WriteLine(string.Join(",", new string[] { Get<bool>(dir, "tick") ? "1" : "0", a.BarBeat.ToString(), Get<int>(dir, "count").ToString(), Get<int>(was, "count").ToString(), a.BuildUp.ToString("0.000"), b.BuildUp.ToString("0.000"), a.DropCount.ToString(), a.Breakdown ? "1" : "0", a.Bpm.ToString("0.0"), look.Flash.ToString("0.00"), look2.Flash.ToString("0.00"), look.Cut.ToString() }));
        }
      }
      Get<IDisposable>(beats.Net, "inline").Dispose();
    }
    static int Main(string[] args) {
      string[] list = Directory.GetFiles(args[0], "*.pcm"); Directory.CreateDirectory(args[1]); int next = -1; Thread[] t = new Thread[Math.Min(5, int.Parse(args[2]))]; System.Diagnostics.Process.GetCurrentProcess().PriorityClass = System.Diagnostics.ProcessPriorityClass.BelowNormal;
      for (int w = 0; w < t.Length; w++) {
        t[w] = new Thread(delegate() { Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture; int k; while ((k = Interlocked.Increment(ref next)) < list.Length) Run(list[k], Path.Combine(args[1], Path.GetFileNameWithoutExtension(list[k]) + ".csv")); });
        t[w].Start();
      }
      foreach (Thread x in t) x.Join(); return 0;
    }
  }
}
