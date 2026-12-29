// Silent music test: reads song files through ffmpeg, runs the app's beat code on them as fast as it can, and compares the speed with the one written in the list.
// Build like tests/Listen.cs, with /out:<folder>\Songs.exe tests\Songs.cs in place of tests\Listen.cs.
// Run: Songs.exe <ffmpeg> <list.tsv> <out.tsv> <workers> [seconds]     The list has one song a line: path TAB beats per minute (0 = not known). Songs are only read.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
namespace RaveScreen {
  static class Songs {
    const int Rate = 44100, Block = 441;
    static bool Near(double a, double b) { return b > 0 && Math.Abs(a / b - 1) < 0.04; }
    static string Run(string ffmpeg, string path, double want, int seconds) {
      Beats beats = new Beats(); Mood mood = new Mood(); beats.Net.StartInline(AppDomain.CurrentDomain.BaseDirectory);
      ProcessStartInfo i = new ProcessStartInfo(ffmpeg, "-v error -nostdin -t " + seconds + " -i \"" + path + "\" -map 0:a:0 -ac 1 -ar " + Rate + " -f s16le -");
      i.UseShellExecute = false; i.RedirectStandardOutput = true; i.CreateNoWindow = true;
      byte[] b = new byte[Block * 2]; float[] m = new float[Block]; List<float> heard = new List<float>(); StringBuilder line = new StringBuilder();
      int grid = 0, exact = 0, dbl = 0, half = 0, loud = 0, first = -1, run = 0, changes = 0; float before = 0; double dance = 0; long blocks = 0;
      using (Process p = Process.Start(i)) {
        Stream s = p.StandardOutput.BaseStream; bool more = true;
        while (more) {
          int got = 0; while (got < b.Length) { int k = s.Read(b, got, b.Length - got); if (k <= 0) { more = false; break; } got += k; }
          if (!more) break;
          for (int k = 0; k < Block; k++) m[k] = BitConverter.ToInt16(b, 2 * k) / 32768f;
          beats.Push(m, Block, Rate); mood.Push(m, Block, Rate); AudioFrame a = beats.Read(Block / (double)Rate);
          if (++blocks % 100 != 0) continue;
          int sec = (int)(blocks / 100); line.Append(' ').Append(a.Silent ? "-" : a.Bpm.ToString("0")); dance += mood.Dance;
          if (a.Silent) { run = 0; continue; }
          loud++; heard.Add(a.Bpm); if (beats.Source == "grid") grid++;
          if (before > 0 && !Near(a.Bpm, before)) changes++; before = a.Bpm;
          bool ok = Near(a.Bpm, want); if (ok) exact++; if (Near(a.Bpm, 2 * want)) dbl++; if (Near(a.Bpm, want / 2)) half++;
          run = ok ? run + 1 : 0; if (run == 5 && first < 0) first = sec - 4;
        }
        p.WaitForExit();
      }
      ((IDisposable)typeof(BeatNet).GetField("inline", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(beats.Net)).Dispose();   // the app never needs this, many songs in a row do
      heard.Sort(); double n = Math.Max(1, loud);
      return string.Join("\t", new string[] { Path.GetFileName(path), want.ToString("0.0"), heard.Count > 0 ? heard[heard.Count / 2].ToString("0.0") : "none", loud.ToString(),
        (100 * exact / n).ToString("0"), (100 * dbl / n).ToString("0"), (100 * half / n).ToString("0"), first.ToString(), changes.ToString(), (100 * grid / n).ToString("0"), (100 * dance / Math.Max(1, blocks / 100)).ToString("0"), line.ToString().Trim() });
    }
    static int Main(string[] args) {
      CultureInfo c = CultureInfo.InvariantCulture; string[] list = File.ReadAllLines(args[1], Encoding.UTF8); string[] res = new string[list.Length];
      int next = -1, seconds = args.Length > 4 ? int.Parse(args[4], c) : 240; Thread[] t = new Thread[int.Parse(args[3], c)];
      Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal;
      for (int w = 0; w < t.Length; w++) {
        t[w] = new Thread(delegate() {
          Thread.CurrentThread.CurrentCulture = c; int k;
          while ((k = Interlocked.Increment(ref next)) < list.Length) {
            string[] f = list[k].Split('\t'); if (f[0].Trim() == "") continue; double bpm = 0; if (f.Length > 1) double.TryParse(f[1], NumberStyles.Float, c, out bpm);
            try { res[k] = Run(args[0], f[0], bpm, seconds); } catch (Exception ex) { res[k] = Path.GetFileName(f[0]) + "\tERROR " + ex.Message; }
          }
        });
        t[w].Start();
      }
      foreach (Thread x in t) x.Join();
      using (StreamWriter o = new StreamWriter(args[2], false, new UTF8Encoding(false))) {
        o.WriteLine("song\twanted\theard_median\tseconds\texact%\tdouble%\thalf%\tfirst_right_s\tchanges\tmodel%\tdance%\tbpm_each_second");
        foreach (string r in res) if (r != null) o.WriteLine(r);
      }
      return 0;
    }
  }
}
