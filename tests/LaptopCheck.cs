// Self-check of the line between two computers (Link.cs, Send.cs, Receive.cs, SendForm.cs). Silent, on generated sound; jitter reorders packets; uses 127.0.0.1 only; its settings are in folders
// beside the exe; the Run key it tries is a test one. Build and run from lab\app (Git Bash: export MSYS2_ARG_CONV_EXCL='*'):
//   csc /main:RaveScreen.LaptopCheck /out:<folder>\LaptopCheck.exe /r:System.Core.dll /r:System.Security.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll
//       tests\LaptopCheck.cs Link.cs Send.cs Receive.cs SendForm.cs AudioCapture.cs Room.cs Settings.cs SpeakerLink.cs speakers\Brand.cs
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using Microsoft.Win32;
namespace RaveScreen {
  static class LaptopCheck {
    const int Port = 47899; static int bad;
    [System.Runtime.InteropServices.DllImport("winmm.dll", EntryPoint = "timeBeginPeriod")] static extern uint Win(uint ms);      // as the app itself sets it
    static void Check(bool ok, string what) { if (!ok) bad++; Console.WriteLine((ok ? "ok    " : "FAIL  ") + what); }
    static string Folder(string name) { string d = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "check-" + name); if (Directory.Exists(d)) Directory.Delete(d, true); Directory.CreateDirectory(d); return d; }
    static float Noise(long i) { return ((int)((ulong)(i * 2654435761L) % 20011) - 10005) / 16000f; }
    static short Sent(float v) { return (short)(v * 32767); }

    // Both ends in made-up time, one millisecond at a step, with a network in between that loses, delays and so reorders packets.
    class Line {
      public Sender S; public Inbox In; public Pairing SP, RP; public double T, Loss, Jitter, Base = 0.001, Drift; public bool Down, Mute, NoAudio;
      readonly Random r = new Random(1); readonly List<KeyValuePair<double, byte[]>> up = new List<KeyValuePair<double, byte[]>>(), back = new List<KeyValuePair<double, byte[]>>();
      public readonly List<byte[]> Audio = new List<byte[]>();
      double nextBlock = 0.01, nextHello; long made; public long Out, Wrong, Silent; public double Delay; long counted; long origin = -1;     // the made sample that is the session's sample 0
      public Line(string sDir, string rDir) { S = new Sender(sDir); SP = new Pairing(sDir); RP = new Pairing(rDir); In = new Inbox(RP); }
      void Put(List<KeyValuePair<double, byte[]>> q, byte[] p) { if (p == null || Down || r.NextDouble() < Loss) return; q.Add(new KeyValuePair<double, byte[]>(T + Base + r.NextDouble() * Jitter, p)); }
      static List<byte[]> Take(List<KeyValuePair<double, byte[]>> q, double now) { List<byte[]> l = q.Where(x => x.Key <= now).OrderBy(x => x.Key).Select(x => x.Value).ToList(); q.RemoveAll(x => x.Key <= now); return l; }
      // the next sample of sound made is the sender's sample 0: told when it starts a new session
      public void Mark() { origin = -1; Out = Wrong = Silent = counted = 0; Delay = 0; }
      public void Run(double seconds) {
        for (double end = T + seconds; T < end; T += 0.001) {
          if (T >= nextHello) { nextHello = T + 1; if (!Mute) foreach (byte[] p in S.Hellos(T)) Put(up, p); }
          while (T >= nextBlock) {       // 10 ms of the sender's sound, handed over when it is complete, its card a little fast or slow
            nextBlock += 0.01 / (1 + Drift); float[] m = new float[480]; for (int i = 0; i < 480; i++) m[i] = Noise(made + i);
            if (S.Connected && origin < 0) origin = made;
            if (!Mute) S.Push(m, 480, 48000, T, p => { Audio.Add(p); if (Audio.Count > 4000) Audio.RemoveAt(0); if (!NoAudio) Put(up, p); });
            made += 480;
          }
          foreach (byte[] p in Take(up, T)) Put(back, In.Receive(p, p.Length, T));
          bool a; foreach (byte[] p in Take(back, T)) Put(up, S.Handle(p, p.Length, T, out a));
          S.Drop(T, false);
          In.Pump(T, (m, n, sr) => {
            for (int i = 0; i < n; i++, Out++) {
              long src = origin + In.At - n + i;      // the sender's own number for this sample
              if (m[i] == 0) { Silent++; continue; }
              if (Math.Abs(m[i] * 32767 - Sent(Noise(src))) > 0.6) Wrong++; else { Delay += T - src / (48000 * (1 + Drift)); counted++; }
            }
          });
        }
      }
      public double DelayMs { get { return 1000 * Delay / Math.Max(1, counted); } }
    }

    static void Protocol() {
      string s = Folder("s"), r = Folder("r"); Line l = new Line(s, r); l.Run(3);
      Check(l.RP.Key != null && l.S.Connected && Link.Same(new Pairing(s).Key, l.RP.Key) && l.RP.Name == Environment.MachineName, "pairs by itself and both sides keep the same key");
      l.S.SpeakerMs = 240; l.Run(0.2); Check(l.In.SpeakerMs == 240 && l.Wrong == 0, "the wait of the speakers over there comes along"); l.S.SpeakerMs = 0;
      Check(!File.ReadAllText(Path.Combine(s, "pair.ini")).Contains(Convert.ToBase64String(l.RP.Key)), "the key is not in the file in plain form");

      // a stranger
      Sender stranger = new Sender(Folder("x")); byte[] key = l.RP.Key; int sent = 0;
      foreach (byte[] p in stranger.Hellos(3)) if (l.In.Receive(p, p.Length, l.T) != null) sent++;
      Check(sent == 0 && Link.Same(key, l.RP.Key), "once paired, another computer gets no answer and changes nothing");
      // damaged, replayed, wrong size, wrong key
      byte[] last = l.Audio[l.Audio.Count - 1]; l.NoAudio = true; l.Run(0.2); l.In.Pump(l.T + 0.2, (m, n, sr) => { });
      foreach (byte[] p in l.Audio.Skip(l.Audio.Count - 200).Take(100)) l.In.Receive(p, p.Length, l.T);
      int replayed = 0; l.In.Pump(l.T + 0.04, (m, n, sr) => { for (int i = 0; i < n; i++) if (m[i] != 0) replayed++; });
      Check(replayed == 0, "old packets played again give no sound");
      Sealer other = new Sealer(Link.Random(32), "session", new byte[16], new byte[16]);
      byte[] good = l.Audio[l.Audio.Count - 1], broken = (byte[])good.Clone(); broken[40] ^= 1;
      Sealer a = new Sealer(key, "x"); byte[] sealed_ = a.Seal(Link.Audio, new byte[100]), flipped = (byte[])sealed_.Clone(); flipped[30] ^= 1;
      Check(a.Open(Link.Audio, sealed_, sealed_.Length).Length == 100 && a.Open(Link.Audio, flipped, flipped.Length) == null && a.Open(Link.Audio, sealed_, sealed_.Length - 16) == null && other.Open(Link.Audio, sealed_, sealed_.Length) == null && a.Open(Link.Hello, sealed_, sealed_.Length) == null,
        "a changed, shortened, wrong-key or wrong-kind packet is refused");
      Random rnd = new Random(2); int threw = 0; for (int i = 0; i < 2000; i++) { byte[] junk = new byte[rnd.Next(0, 1600)]; rnd.NextBytes(junk); if (junk.Length > 3 && i % 2 == 0) { junk[0] = (byte)'R'; junk[1] = (byte)'S'; junk[2] = 1; junk[3] = (byte)(1 + i % 5); } try { bool q; l.In.Receive(junk, junk.Length, l.T); l.S.Handle(junk, junk.Length, l.T, out q); } catch (Exception) { threw++; } }
      Check(threw == 0 && Link.Same(key, l.RP.Key), "2000 packets of rubbish: nothing thrown, pairing unchanged");

      // forgetting on the receiving side: the same partner comes back by itself, told by its secret number
      l.NoAudio = false; l.RP.Forget(); l.In = new Inbox(l.RP); l.Run(10);
      Check(l.RP.Key != null && l.S.Connected && !Link.Same(key, l.RP.Key), "forgotten on the receiving side: pairs anew by itself");
      // a different computer that has no partner must not take our place
      Line thief = new Line(s, Folder("thief")); thief.Run(10);
      Check(!thief.S.Connected && Link.Same(new Pairing(s).Key, l.RP.Key), "a paired sender does not pair with another computer");
      // and the other way round: the receiver sends and the sender receives, with the same pairing
      Line swapped = new Line(r, s); swapped.Run(3);
      Check(swapped.S.Connected && Link.Same(swapped.RP.Key, l.RP.Key), "the same pairing works in both directions");
    }

    static void Trouble() {
      string s = Folder("s"), r = Folder("r"); new Line(s, r).Run(3);
      foreach (var c in new[] { new[] { 0, 0.0, 0 }, new[] { 0, 0.040, 0 }, new[] { 0.02, 0.040, 0 }, new[] { 0.05, 0.040, 0 }, new[] { 0, 0.010, 100e-6 }, new[] { 0, 0.010, -100e-6 } }) {
        Line l = new Line(s, r); l.Loss = c[0]; l.Jitter = c[1]; l.Drift = c[2]; l.Run(5); double secs = c[2] == 0 ? 10 : 60; long before = l.Out; l.Run(secs);
        double made = (l.Out - before) / 48000.0, quiet = (double)l.Silent / Math.Max(1, l.Out);
        Check(l.Wrong == 0 && Math.Abs(made - secs * (1 + c[2])) < 0.03 && quiet < c[0] * 1.3 + 0.004 && l.DelayMs < 60,
          string.Format("loss {0}%, jitter 0-{1} ms, drift {2} ppm: {3:0.000} s of sound in {4} s, {5:0.00}% silence, added delay {6:0.0} ms, wrong samples {7}", 100 * c[0], 1000 * c[1], c[2] * 1e6, made, secs, 100 * quiet, l.DelayMs, l.Wrong));
      }
      Line d = new Line(s, r); d.Run(5); d.Down = true; long at = d.Out; d.Run(2); long during = d.Out - at; d.Down = false; d.Run(6); long silent = d.Silent; long outAt = d.Out; d.Run(5);
      Check(d.Wrong == 0 && d.S.Connected && Math.Abs(during / 48000.0 - 2) < 0.1 && d.Silent - silent < 500 && Math.Abs((d.Out - outAt) / 48000.0 - 5) < 0.05, "2 s dropout: silence keeps the time, then the sound is back in place");
      // the sender's program is closed and started again
      Sender again = new Sender(s); d.S = again; d.Mark(); d.Run(3); long o = d.Out; d.Run(3);
      Check(d.S.Connected && (d.Out - o) / 48000.0 > 2.9, "sender restarted: the sound comes back");
      // a player on pause sends nothing: the count goes on
      Line p = new Line(s, r); p.Run(5); p.Mute = true; p.Run(2); p.Mute = false; p.Run(5); long q = p.Out; p.Run(3);
      Check(p.S.Connected && Math.Abs((p.Out - q) / 48000.0 - 3) < 0.05, "a 2 s pause on the sender: back without loss of time");
    }

    static void News() {
      string s = Folder("news-s"), r = Folder("news-r"), file = Path.Combine(s, "update.ini"); Version real = Updates.Mine; Updates.Mine = new Version(2, 4, 0);
      Line l = new Line(s, r); l.Run(3); Check(l.S.Connected && l.S.News.Newer == "", "a PC with nothing to say: connected, no notice");
      File.WriteAllText(Path.Combine(r, "update.ini"), "2.10.0\nhttps://example.com/\n"); l = new Line(s, r); l.Run(3);
      Check(l.S.Connected && l.S.News.Newer == "2.10.0" && l.S.News.Site == "https://example.com/" && l.RP.Name == Environment.MachineName, "the laptop hears of a newer version and where it is");
      Check(new Updates(s).Newer == "2.10.0", "it still knows after a restart, without the PC");
      Updates.Mine = new Version(2, 10, 0); Check(new Updates(s).Newer == "", "updated: the notice is gone"); Updates.Mine = new Version(3, 0, 0); Check(new Updates(s).Newer == "", "newer than the website: no notice");
      foreach (string bad in new string[] { "http://example.com/", "file:///C:/Windows/System32/calc.exe", "calc.exe", "" }) { new Updates(s).Heard("9.0.0\n" + bad); Check(new Updates(s).Site == "" && new Updates(s).Newer == "9.0.0", "no page to open: '" + bad + "'"); }
      File.WriteAllText(file, "nonsense"); Check(new Updates(s).Newer == "", "a broken file says nothing");
      byte[] n = Link.Random(16), old = new Sealer(l.RP.Key, "hello").Seal(Link.Hello, Link.Join(n, l.SP.Me, Encoding.UTF8.GetBytes("OLD"))), back = l.In.Receive(old, old.Length, l.T);
      Check(new Sealer(l.RP.Key, "hello").Open(Link.Answer, back, back.Length).Length == 32, "a 2.3.0 laptop gets the answer it knows");
      Updates.Mine = real;
    }

    static void Switching() {
      Receiver x = new Receiver(Folder("sw")); string log = ""; bool was = false;
      // seconds: what has sound (o = other, m = mine)
      Action<double, double, bool, bool> run = (from, to, o, m) => { for (double t = from; t < to; t += 0.01) { if (o) x.Heard(true, t); if (m) x.Heard(false, t); x.Choose(t); if (x.Using != was) { was = x.Using; log += (was ? "other " : "mine ") + t.ToString("0") + "; "; } } };
      run(100, 105, false, true); run(105, 110, true, true); run(110, 113, false, true); run(113, 116, true, true); run(116, 130, false, true); run(130, 132, false, false); run(132, 140, true, false);
      Check(log == "other 106; mine 120; other 132; ", "the other's sound is preferred; 4 s of quiet to leave it, 1 s to come back, no hopping on a short gap (" + log + ")");
      x.Dispose();
    }

    static string Value(string file, string key) { try { foreach (string l in File.ReadAllLines(file)) if (l.StartsWith(key + "=")) return l.Substring(key.Length + 1); } catch (Exception) { } return ""; }
    static bool Until(double seconds, Func<bool> ok) { Stopwatch w = Stopwatch.StartNew(); while (w.Elapsed.TotalSeconds < seconds) { if (ok()) return true; Thread.Sleep(100); } return ok(); }

    // Real sockets and threads on 127.0.0.1, then the --send form as its own process beside a receiver here.
    static void Sockets() {
      Link.Port = Port; Link.Tag = ".check-r";
      Receiver rec = new Receiver(Folder("real-r")); rec.Local = IPAddress.Loopback; long heard = 0, loud = 0; rec.To = (m, n, sr) => { heard += n; for (int i = 0; i < n; i++) if (m[i] != 0) { loud++; } };
      rec.Start(); Link.Tag = ".check-s";       // one process stands for two computers here
      Sender send = new Sender(Folder("real-s")); send.Local = IPAddress.Loopback; send.Capture = false; send.Start();
      Check(Until(8, () => send.Connected), "real sockets: paired and connected");
      Stopwatch w = Stopwatch.StartNew(); float[] block = new float[480]; long made = 0;
      for (int k = 1; k <= 400; k++) { for (int i = 0; i < 480; i++) block[i] = Noise(made + i); made += 480; send.Push(block, 480, 48000, w.Elapsed.TotalSeconds, send.Send); int ms = (int)(k * 10 - w.ElapsedMilliseconds); if (ms > 0) Thread.Sleep(ms); }
      Thread.Sleep(100);
      Check(loud > made * 0.98 && rec.Using && send.State != "stopped", "real sockets: 4 s of sound arrived (" + (100.0 * loud / made).ToString("0.0") + "%), state " + send.State + ", " + rec.Status);
      // a click twice a second: how long from the sender having it to the show having it
      List<double> took = new List<double>(); double clicked = -1; rec.To = (m, n, sr) => { if (clicked >= 0) for (int i = 0; i < n; i++) if (m[i] > 0.5f) { took.Add(1000 * (w.Elapsed.TotalSeconds - clicked)); clicked = -1; break; } };
      Win(1); w.Restart(); float[] still = new float[480];
      for (int k = 1; k <= 600; k++) {
        int ms = (int)(k * 10 - w.ElapsedMilliseconds); if (ms > 0) Thread.Sleep(ms);
        for (int i = 0; i < 480; i++) still[i] = k % 50 == 0 ? 0.9f : 0.002f; if (k % 50 == 0) clicked = w.Elapsed.TotalSeconds; send.Push(still, 480, 48000, w.Elapsed.TotalSeconds, send.Send);
      }
      Thread.Sleep(100); took.Sort();
      Check(took.Count >= 10 && took[took.Count / 2] < 45, "real sockets: added delay, sender to show: middle " + (took.Count > 0 ? took[took.Count / 2].ToString("0.0") : "-") + " ms, " + (took.Count > 0 ? took[0].ToString("0.0") + " to " + took[took.Count - 1].ToString("0.0") : "") + " (" + took.Count + " clicks)");
      send.Stop(); rec.Stop();

      string rd = Folder("form-r"), sd = Folder("form-s"), status = Path.Combine(sd, "send-status.txt");
      Link.Tag = ".check-r"; rec = new Receiver(rd); rec.Local = IPAddress.Loopback; rec.To = (m, n, sr) => { }; rec.Start();
      string exe = Process.GetCurrentProcess().MainModule.FileName, args = "--as-send \"" + sd + "\" " + Port; Process one = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false });
      try {
        Check(Until(10, () => Value(status, "state") == "silent" || Value(status, "state") == "sending"), "--send --hidden as its own process connects: state=" + Value(status, "state"));
        Check(Value(status, "other") == Environment.MachineName && Value(status, "pid") == one.Id.ToString() && File.ReadAllLines(status).Length == 7 && Value(status, "level") != "" && Value(status, "text") != "", "status file: state, other, level, pid, time, text, update");
        using (Process two = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false }))
          Check(two.WaitForExit(5000) && two.ExitCode == 0 && !one.HasExited, "a second start leaves quietly, the first goes on");
        using (new EventWaitHandle(true, EventResetMode.ManualReset, "Local\\RaveScreen.test.Receiving"))
          Check(Until(5, () => Value(status, "state") == "blocked"), "while this computer receives, it does not send: state=" + Value(status, "state"));
        using (EventWaitHandle stop = EventWaitHandle.OpenExisting("Local\\RaveScreen.test.Send.Stop")) stop.Set();
        Check(one.WaitForExit(6000) && Value(status, "state") == "stopped", "the stop event ends it cleanly: state=stopped");
      } finally { if (!one.HasExited) one.Kill(); rec.Stop(); }

      const string key = "Software\\RaveScreenCheck\\Run";
      SendMode.Autostart(true, key); string set; using (RegistryKey k = Registry.CurrentUser.OpenSubKey(key)) set = (string)k.GetValue("RaveScreen Send");
      SendMode.Autostart(false, key); bool gone; using (RegistryKey k = Registry.CurrentUser.OpenSubKey(key)) gone = k.GetValue("RaveScreen Send") == null;
      Registry.CurrentUser.DeleteSubKeyTree("Software\\RaveScreenCheck");
      Check(set == "\"" + System.Windows.Forms.Application.ExecutablePath + "\" --send --min" && gone, "Start with Windows: the entry is written and removed (test key)");
    }

    [STAThread] static int Main(string[] args) {
      if (args.Length == 3 && args[0] == "--as-send") return SendMode.Run(new string[] { "--send", "--hidden", "--test", args[1], args[2] });
      Protocol(); Trouble(); News(); Switching(); Sockets();
      Console.WriteLine(bad == 0 ? "ALL OK" : bad + " FAILED"); return bad == 0 ? 0 : 1;
    }
  }
}
