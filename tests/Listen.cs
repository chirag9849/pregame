// Music test: listens to the same sound as RaveScreen, runs the same beat code, and writes one line of numbers a second. It keeps no sound.
// Build (from the repository root, into a folder that also holds beat.onnx and onnxruntime.dll):
//   csc /optimize /platform:x64 /out:<folder>\Listen.exe tests\Listen.cs AudioCapture.cs Room.cs BeatEngine.cs SlowEngine.cs BeatNet.cs Beats.cs Phrase.cs Mood.cs SpeakerLink.cs
// Run: Listen.exe <minutes> <file.csv>       It stops by itself.
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
namespace RaveScreen {
  static class Listen {
    // CPU as a share of one core, and private memory in MB, of a program by name. -1 when it is not running.
    sealed class Load {
      readonly string name; double before = -1; int id;
      public Load(string n) { name = n; }
      public string Read(double seconds) {
        Process[] all = Process.GetProcessesByName(name);
        if (all.Length == 0) { before = -1; return "-1,-1"; }
        try {
          Process p = all[0]; double cpu = p.TotalProcessorTime.TotalSeconds, use = before < 0 || p.Id != id ? -1 : 100 * (cpu - before) / seconds;
          before = cpu; id = p.Id; return use.ToString("0.0") + "," + (p.PrivateMemorySize64 / 1048576);
        } catch (Exception) { return "-1,-1"; }
        finally { foreach (Process p in all) p.Dispose(); }
      }
    }
    static int Main(string[] args) {
      Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
      double minutes = double.Parse(args[0], CultureInfo.InvariantCulture);
      Beats beats = new Beats(); Mood mood = new Mood(); AudioCapture audio = new AudioCapture();
      beats.Net.Start(AppDomain.CurrentDomain.BaseDirectory);
      audio.OnSamples = delegate(float[] m, int n, int sr) { beats.Push(m, n, sr); mood.Push(m, n, sr); };
      audio.Start(null);
      Load rave = new Load("RaveScreen"), dj = new Load("rekordbox");
      using (StreamWriter w = new StreamWriter(args[1])) {
        w.AutoFlush = true; w.WriteLine("time,silent,bpm,source,confidence,beats,drops,energy,dance,ravescreen_cpu,ravescreen_mb,rekordbox_cpu,rekordbox_mb");
        Stopwatch t = Stopwatch.StartNew(); double last = 0, line = 0; string said = "";
        while (t.Elapsed.TotalMinutes < minutes) {
          Thread.Sleep(20); double now = t.Elapsed.TotalSeconds; AudioFrame a = beats.Read(now - last); last = now;
          string note = audio.CurrentName + " | " + audio.LastError + " | " + beats.Net.Note;
          if (note != said) { said = note; Console.WriteLine(DateTime.Now.ToString("HH:mm:ss ") + note); }
          if (now - line < 1) continue;
          w.WriteLine(string.Join(",", new string[] { DateTime.Now.ToString("HH:mm:ss"), a.Silent ? "1" : "0", a.Bpm.ToString("0.0"), beats.Source, a.BeatConfidence.ToString("0.00"),
            a.BeatIndex.ToString(), a.DropCount.ToString(), a.Energy.ToString("0.00"), mood.Dance.ToString("0.00"), rave.Read(now - line), dj.Read(now - line) }));
          line = now;
        }
      }
      audio.Dispose(); beats.Net.Stop(); return 0;
    }
  }
}
