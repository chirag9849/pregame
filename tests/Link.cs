// The link with RaveSpeakers, tried with its real writer and made-up sound: sample number n has the value n. No sound card is opened.
// Build (from the repository root):
//   csc /optimize /platform:x64 /unsafe /main:RaveScreen.LinkTest /resource:logo-lights.ico /out:<folder>\Link.exe /r:System.Security.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll
//       tests\Link.cs *.cs speakers\RaveLink.cs speakers\Brand.cs
// Run: Link.exe     Close RaveSpeakers and RaveScreen first. Returns the number of failures.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Net;
using System.Reflection;
using System.Threading;
using RaveSpeakers;

namespace RaveScreen {
  static unsafe class LinkTest {
    static int failed, next;   // next: the number the writer puts on its next frame

    static void Check(string what, bool ok) { Console.WriteLine((ok ? "ok    " : "FAIL  ") + what); if (!ok) failed++; }

    static void Write(RaveLink w, int frames, double delayMs) {
      float[] s = new float[frames * 2];
      for (int i = 0; i < frames; i++, next++) s[2 * i] = s[2 * i + 1] = next;
      fixed (float* p = s) w.Write(p, frames, delayMs);
    }

    // Everything waiting, added to `got`. False = no link.
    static bool Take(SpeakerLink r, List<float> got) {
      do { if (!r.Read()) return false; for (int i = 0; i < r.Count; i++) got.Add(r.Samples[i]); } while (r.Count == r.Samples.Length);
      return true;
    }

    // got is exactly from, from + 1, ... to - 1.
    static bool Run(List<float> got, int from, int to) {
      if (got.Count != to - from) return false;
      for (int i = 0; i < got.Count; i++) if (got[i] != from + i) return false;
      return true;
    }

    static void Header(int at, int value) {
      using (MemoryMappedFile f = MemoryMappedFile.OpenExisting(RaveLink.Name))
      using (MemoryMappedViewAccessor v = f.CreateViewAccessor(0, RaveLink.Head)) v.Write(at, value);
    }

    static object Field(object of, string name) { return of.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(of); }

    // The window's own wait and its , and . keys (Program.cs). The window is made but never shown.
    static void Waits(Receiver rec) {
      Settings set = new Settings();
      using (MainForm form = new MainForm(set, 0, null)) {
        typeof(MainForm).GetField("other", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(form, rec);
        AudioCapture a = (AudioCapture)Field(form, "audio"); Beats engine = (Beats)Field(form, "engine");
        Action<string, object[]> call = delegate(string name, object[] args) { typeof(MainForm).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(form, args); };
        Action sync = delegate { call("SyncDelay", null); };
        Action<int> nudge = delegate(int ms) { call("Nudge", new object[] { ms }); };
        a.Linked = true; a.LinkDelayMs = 300; rec.Using = false; sync();
        Check("speakers here: the lights wait " + engine.DelayMs + " ms", engine.DelayMs == 170);
        nudge(20);
        Check("a key there saves the lead only", engine.DelayMs == 190 && set.DelayLead == 110 && set.DelayOther == -170);
        rec.Using = true; sync();
        Check("the other computer comes first: " + engine.DelayMs + " ms", engine.DelayMs == 230);
        nudge(20);
        Check("a key there saves its own wait only", engine.DelayMs == 250 && set.DelayOther == -150 && set.DelayLead == 110);
        rec.Using = false; sync();
        Check("back to the speakers here: " + engine.DelayMs + " ms", engine.DelayMs == 190);
        a.Linked = false; sync();
        Check("speakers stop: the normal wait is back, " + engine.DelayMs + " ms", engine.DelayMs == set.DelayWired);
        a.Room = true; sync(); nudge(1000);
        Check("microphone stops at 400, whatever the other computer said last: " + set.DelayMic, engine.DelayMs == 400 && set.DelayMic == 400);
      }
    }

    static int Main() {
      try { MemoryMappedFile.OpenExisting(RaveLink.Name).Dispose(); Console.WriteLine("FAIL  the link is in use: close RaveSpeakers and RaveScreen first"); return 1; }
      catch (System.IO.FileNotFoundException) { }
      List<float> got = new List<float>();
      SpeakerLink r = new SpeakerLink();
      Check("no block: no link", !r.Read() && !r.Read());

      RaveLink w = new RaveLink(48000);
      Thread.Sleep(1100);   // the reader looks for a missing block once a second
      Check("block there but nothing played yet: no link", !r.Read());
      Write(w, 480, 260);
      Check("first attach starts at the newest sample", r.Read() && r.Count == 0 && r.Rate == 48000);
      Check("delay passed on: " + r.DelayMs + " ms", r.DelayMs == 260);

      int from = next; got.Clear(); Random rnd = new Random(1); bool alive = true;
      while (next - from < 300000) { Write(w, 1 + rnd.Next(12000), 260); alive &= Take(r, got); }
      Check("every sample once and in order, " + got.Count + " frames over " + (got.Count / RaveLink.Ring) + " turns of the ring", alive && Run(got, from, next));

      Write(w, 480, 1200);
      Check("a new delay is passed on: " + (r.Read() ? r.DelayMs : -1) + " ms", r.DelayMs == 1200);

      Thread.Sleep(600);
      Check("beat older than half a second: no link", !r.Read());
      Write(w, 480, 260);
      Check("writing again: linked, at the newest", r.Read() && r.Count == 0);
      w.Quiet();
      Check("playing 0: no link", !r.Read());
      Write(w, 480, 260);
      Check("playing again: linked", r.Read());
      Header(4, 2);
      Check("wrong version: no link", !r.Read());
      Header(4, RaveLink.Version); Header(0, 1234);
      Check("wrong magic: no link", !r.Read());
      Header(0, RaveLink.Magic);
      Check("right again: linked", r.Read());

      from = next; got.Clear(); Write(w, 40000, 260);
      Check("40000 frames behind (under half the ring): all " + (Take(r, got) ? got.Count : -1) + " delivered", Run(got, from, next));
      Write(w, 50000, 260); got.Clear();
      Check("50000 frames behind (over half): skipped to the newest", Take(r, got) && got.Count == 0);
      from = next; got.Clear(); Write(w, 480, 260);
      Check("and carries on from there", Take(r, got) && Run(got, from, next));

      w.Dispose();
      Check("writer closed: no link", !r.Read());
      w = new RaveLink(44100);
      Write(w, 480, 250);
      Check("writer back: linked at " + (r.Read() ? r.Rate : -1) + " Hz, no old sound", r.Rate == 44100 && r.Count == 0);
      from = next; got.Clear(); Write(w, 441, 250);
      Check("then the new sound, in order", Take(r, got) && Run(got, from, next));

      w.Dispose(); r.Dispose();   // both gone, so the block is too
      r = new SpeakerLink();
      Check("block gone: no link", !r.Read());
      w = new RaveLink(48000); Write(w, 480, 260);
      Check("not looked for again within the second", !r.Read());
      Thread.Sleep(1100); Write(w, 480, 260);
      Check("found on the next look", r.Read());
      r.Dispose();

      Check("lights wait: 260 -> " + SpeakerLink.LightsWait(260, 130), SpeakerLink.LightsWait(260, 130) == 130);
      Check("lights wait: 100 -> " + SpeakerLink.LightsWait(100, 130), SpeakerLink.LightsWait(100, 130) == 0);
      Check("lights wait: 1200 -> " + SpeakerLink.LightsWait(1200, 130), SpeakerLink.LightsWait(1200, 130) == 800);
      // Wired: room 65 ms, saved lead 130, so the wait is 0.
      int later = SpeakerLink.LeadAfter(65, 130, 20);
      Check("later from a wait of 0 by 20: " + SpeakerLink.LightsWait(65, later), SpeakerLink.LightsWait(65, later) == 20);
      Check("earlier at 0 keeps the lead: " + SpeakerLink.LeadAfter(65, 130, -20), SpeakerLink.LeadAfter(65, 130, -20) == 130);
      // Overshooting 0 saves only the lead the shown wait uses, with nothing hidden on top.
      Check("earlier past 0 stops at it: lead " + SpeakerLink.LeadAfter(65, 45, -40), SpeakerLink.LeadAfter(65, 45, -40) == 65);
      Check("later at 800 keeps the lead: " + SpeakerLink.LeadAfter(900, 100, 20), SpeakerLink.LeadAfter(900, 100, 20) == 100);

      // The app's own capture, on Automatic. It is stopped while still linked, so it never gets to opening a device.
      List<float> heard = new List<float>(); int rate = 0;
      AudioCapture audio = new AudioCapture();
      audio.OnSamples = delegate(float[] m, int n, int sr) { lock (heard) { for (int i = 0; i < n; i++) heard.Add(m[i]); rate = sr; } };
      Write(w, 480, 260);
      audio.Start(null);
      Thread.Sleep(100); Write(w, 480, 260);   // whenever it attached, it has by now
      Thread.Sleep(50);
      lock (heard) heard.Clear();
      from = next;
      for (int i = 0; i < 40; i++) { Write(w, 480, 260); Thread.Sleep(10); }
      Thread.Sleep(50);
      Check("capture follows the link: " + audio.CurrentName + ", room " + audio.LinkDelayMs + " ms", audio.Linked && audio.Running && audio.CurrentName == RaveSpeakers.Ui.App + " speakers" && audio.LinkDelayMs == 260);
      lock (heard) Check("and is handed " + heard.Count + " of " + (next - from) + " samples, once and in order, at " + rate + " Hz", rate == 48000 && Run(heard, from, next));
      audio.Stop();

      // The sender (--send) on the same computer tells the other one how much later the speakers play. Loopback network only.
      string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "link-send");
      if (Directory.Exists(dir)) Directory.Delete(dir, true);
      Link.Port = 47898; Link.Tag = ".link-r";
      Receiver rec = new Receiver(Directory.CreateDirectory(Path.Combine(dir, "r")).FullName); rec.Local = IPAddress.Loopback; rec.Start(); Link.Tag = ".link-s";
      Sender send = new Sender(Directory.CreateDirectory(Path.Combine(dir, "s")).FullName); send.Local = IPAddress.Loopback;
      Write(w, 480, 260); send.Start();
      foreach (int room in new int[] { 260, 400 }) {
        for (int i = 0; i < 1000 && rec.SpeakerMs != room; i++) { Write(w, 480, room); Thread.Sleep(10); }
        Check("sender passes the speakers' wait on: " + rec.SpeakerMs + " ms", rec.SpeakerMs == room);
      }
      send.Stop();
      Thread.Sleep(700);   // quiet long enough that the receiver no longer changes Using by itself
      Waits(rec);
      rec.Stop();
      w.Dispose();

      Console.WriteLine(failed + " failed");
      return failed;
    }
  }
}
