// Do the lights land on the beat? Runs the app's ears and its light director on song files with no sound, and writes what the lights did every 10 ms.
// tests/onbeat.py then compares that with the beats found by reading each whole song.
// Build like tests/Listen.cs, with /out:<folder>\OnBeat.exe tests\OnBeat.cs Director.cs Sustain.cs in place of tests\Listen.cs.
// Run: OnBeat.exe <ffmpeg> <list.tsv> <out folder> <workers> <start s> <seconds> [lights wait ms, 190] [gaps]     Songs are only read.
// The lights wait as for a Bluetooth speaker; what is written lines up with the sound, so a flash at 12.00 s is one the listener sees with the sound of 12.00 s.
// A wait below 0 is for a microphone: the lights run ahead of what was heard. With -60 the row for 12.00 s is made when the sound up to 11.94 s is in.
// gaps: stretches of pure silence are not handed over at all, as when a player is paused. Environment RAVE_READINGS=<folder> keeps the model's readings for the next run.
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
namespace RaveScreen {
  static class OnBeat {
    const int Rate = 44100, Block = 441;
    static T Get<T>(object o, string name) { return (T)o.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(o); }
    static int wait = 190; static bool gaps; static readonly string keep = Environment.GetEnvironmentVariable("RAVE_READINGS");
    static void Keep(BeatNet net) {
      Func<float[], float[]> read = net.Reader; Directory.CreateDirectory(keep);
      net.Reader = delegate(float[] x) {
        ulong h = 14695981039346656037; for (int i = 0; i < x.Length; i++) h = (h ^ (uint)BitConverter.ToInt32(BitConverter.GetBytes(x[i]), 0)) * 1099511628211;
        string f = Path.Combine(keep, h.ToString("x16")); byte[] b; if (File.Exists(f) && (b = File.ReadAllBytes(f)).Length == 4008) { float[] o = new float[1002]; Buffer.BlockCopy(b, 0, o, 0, 4008); return o; }
        float[] y = read(x); b = new byte[4008]; Buffer.BlockCopy(y, 0, b, 0, 4008); try { File.WriteAllBytes(f, b); } catch (IOException) { } return y;
      };
    }
    static void Run(string ffmpeg, string path, string to, string from, string seconds) {
      Beats beats = new Beats(); Mood mood = new Mood(); Sustain sustain = new Sustain(); beats.Net.StartInline(AppDomain.CurrentDomain.BaseDirectory); Director dir = new Director(); typeof(Director).GetField("rnd", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(dir, new Random(1)); Look look = new Look(); dir.Intensity = 1.5f; beats.DelayMs = wait; if (keep != null) Keep(beats.Net); int row = 0, tail = wait / 10, ahead = -wait / 10;
      ProcessStartInfo i = new ProcessStartInfo(ffmpeg, "-v error -nostdin -ss " + from + " -t " + seconds + " -i \"" + path + "\" -map 0:a:0 -ac 1 -ar " + Rate + " -f s16le -");
      i.UseShellExecute = false; i.RedirectStandardOutput = true; i.CreateNoWindow = true; byte[] b = new byte[Block * 2]; float[] m = new float[Block];
      using (StreamWriter w = new StreamWriter(to + ".csv")) using (FileStream pcm = File.Create(to + ".pcm")) using (Process p = Process.Start(i)) {
        w.WriteLine("tick,flash,swell,kick,bpm,phase,source,locked,chill,dance,kicks,view,build,sincedrop,whites,sweep,spb,count,pulsing,snares,kickpower,snarepower,soft,light,held,holding,drums,note,age,slow,angle,jump,drops,energy,dropage,sparks,shake"); Stream s = p.StandardOutput.BaseStream;
        while (true) {
          int got = 0; while (got < b.Length) { int k = s.Read(b, got, b.Length - got); if (k <= 0) break; got += k; } if (got < b.Length) { if (tail-- <= 0) break; Array.Clear(b, 0, b.Length); } else pcm.Write(b, 0, b.Length);
          bool silent = gaps; for (int k = 0; silent && k < b.Length; k++) silent = b[k] == 0; for (int k = 0; k < Block; k++) m[k] = BitConverter.ToInt16(b, 2 * k) / 32768f;
          if (!silent) { beats.Push(m, Block, Rate); mood.Push(m, Block, Rate); sustain.Push(m, Block, Rate); } sustain.Read(dir.Note, Math.Max(0, wait)); AudioFrame a = beats.Read(0.01); if (mood.Known) { dir.Dance = mood.Dance; dir.Drive = mood.Drive; } dir.Update(a, 0.01f, look); if (row++ < wait / 10) continue;
          string line = string.Join(",", new string[] { Get<bool>(dir, "tick") ? "1" : "0", Get<float[]>(dir, "lamp")[6].ToString("0.000"), Get<float[]>(dir, "glow")[6].ToString("0.000"), look.Kick.ToString("0.000"), a.Bpm.ToString("0.0"), a.BeatPhase.ToString("0.000"),
            beats.Source, Get<bool>(dir, "locked") ? "1" : "0", dir.Gentle.ToString("0.00"), mood.Dance.ToString("0.00"), a.KickCount.ToString(), look.Cut.ToString("0"), a.BuildUp.ToString("0.00"), Get<float>(dir, "sinceDrop").ToString("0.00"), Get<int>(dir, "whites").ToString(), Get<int>(dir, "sweepLeft").ToString(), Get<float>(dir, "spb").ToString("0.000"), Get<int>(dir, "count").ToString(), Get<float>(dir, "lastKick").ToString("0.00"), a.SnareCount.ToString(), a.KickStrength.ToString("0.00"), a.SnareStrength.ToString("0.00"), a.Soft.ToString("0.00"),
            look.Flash.ToString("0.000"), Get<float>(dir, "held").ToString("0.000"), Get<bool>(dir, "holding") ? "1" : "0", Get<bool>(dir, "drums") ? "1" : "0", dir.Note.NoteCount.ToString(), dir.Note.NoteAge.ToString("0.00"),
            look.Slow.ToString("0.00"), look.Angle.ToString("0"), Get<float>(dir, "jump").ToString("0.00"), a.DropCount.ToString(), a.Energy.ToString("0.00"), look.DropAge.ToString("0.0"), Get<float[]>(dir, "spark").Max().ToString("0.00"), look.ShakeY.ToString("0.0000") });
          for (; row == 1 && ahead > 0; ahead--) w.WriteLine(line); w.WriteLine(line);      // running ahead: the first moments were never seen
        }
        p.WaitForExit();
      }
      Get<IDisposable>(beats.Net, "inline").Dispose();
    }
    static int Main(string[] args) {
      CultureInfo c = CultureInfo.InvariantCulture; string[] list = File.ReadAllLines(args[1], Encoding.UTF8); int next = -1; Thread[] t = new Thread[int.Parse(args[3], c)]; Directory.CreateDirectory(args[2]); if (args.Length > 6) wait = int.Parse(args[6], c); gaps = args.Length > 7 && args[7] == "gaps";
      Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal;
      for (int w = 0; w < t.Length; w++) {
        t[w] = new Thread(delegate() {
          Thread.CurrentThread.CurrentCulture = c; int k;
          while ((k = Interlocked.Increment(ref next)) < list.Length) { string f = list[k].Split('\t')[0]; if (f.Trim() == "") continue; try { Run(args[0], f, Path.Combine(args[2], k.ToString("00")), args[4], args[5]); } catch (Exception ex) { Console.WriteLine(f + " ERROR " + ex); } }
        });
        t[w].Start();
      }
      foreach (Thread x in t) x.Join(); return 0;
    }
  }
}
