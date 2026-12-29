using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Windows.Forms;
using RaveSpeakers;   // Brand.cs: the font and the colours
namespace RaveScreen {
  // RaveScreen.exe --shots <folder> --theme <name>: plays the scripted 44 s track (calm, groove 8 s, build 16 s, drop 21 s, breakdown 31 s) without a window and writes
  //   sheet.png   the story, eight frames of one beat, then every view of the look at the same four moments
  //   big_*.png   three full pictures        light.csv   how bright the whole picture is, frame by frame        report.txt   errors, cost, flashes
  static class Sheet {
    const int W = 1920, H = 1080, TW = 480, TH = 270;
    static readonly double[] Story = { 6, 14.55, 14.75, 19.5, 21.03, 21.4, 25.0, 36 }, Views = { 12, 19.5, 21.4, 36 };
    // RaveScreen.exe --looks <folder>: builds every look in the background as the real window does, goes through all of them twice, and writes how long a change holds up
    // the picture (looks.txt) and one picture of each at the drop (looks.png).
    public static int Looks(string dir) {
      Directory.CreateDirectory(dir); StringBuilder rep = new StringBuilder("look, seconds until it shows, longest frame ms: first time | again\r\n"); List<Theme> all = Theme.All(Path.Combine(Application.StartupPath, "shaders\\themes")); all.Insert(0, null); List<Bitmap> cells = new List<Bitmap>();
      using (Form f = new Form()) {
        Gl.Create(f.Handle); Renderer r = new Renderer(); r.SetSize(W, H); Target o = new Target(W, H, false); string[] first = new string[all.Count]; bool ok = true;
        r.LoadAhead(all.FindAll(delegate(Theme t) { return t != null; }));
        for (int pass = 0; pass < 2; pass++) for (int n = 0; n < all.Count; n++) {
          Synth s = new Synth(); Director d = new Director(); Look l = new Look(); AudioFrame a = new AudioFrame(); double shown = -1, worst = 0; Stopwatch all0 = Stopwatch.StartNew(); string bad = null; int i = 0;
          for (; i < 1200; i++) { s.Step(1 / 60f, ref a); d.Update(a, 1 / 60f, l); r.Cam.Step(l, 1 / 60f, all[n] == null ? 1 : all[n].Views); } all0.Restart();
          for (int k = 0; k < 85 || shown < 0 && all0.Elapsed.TotalSeconds < 60 && bad == null; k++) {
            Stopwatch one = Stopwatch.StartNew(); if (k < 85) { s.Step(1 / 60f, ref a); d.Update(a, 1 / 60f, l); r.Spec.Fake(ref a, (i + k) / 60.0); r.Spec.Upload(0); } bad = r.Use(all[n]) ?? bad; if (shown < 0 && r.Shows(all[n])) { shown = all0.Elapsed.TotalSeconds; k = 0; }
            r.BeginFrame(); r.RenderScene(l, 1 / 60f); r.RenderFinal(o.Fbo, W, H); r.EndFrame(); Gl.glFinish(); worst = Math.Max(worst, one.Elapsed.TotalMilliseconds);
          }
          string line = shown.ToString("0.00") + " s, " + worst.ToString("0.0") + " ms" + (bad == null ? "" : " BAD " + bad); if (shown < 0) ok = false; string name = all[n] == null ? "Foggy hall" : all[n].Name;
          if (pass == 0) { first[n] = line; Bitmap b = Grab(o); cells.Add(Small(b, name)); b.Dispose(); } else rep.Append(name).Append(": ").Append(first[n]).Append(" | ").Append(line).Append("\r\n");
        }
        int cols = 4, rows = (cells.Count + cols - 1) / cols; using (Bitmap page = new Bitmap(cols * TW, rows * TH)) { using (Graphics g = Graphics.FromImage(page)) for (int i = 0; i < cells.Count; i++) g.DrawImage(cells[i], i % cols * TW, i / cols * TH, TW, TH); page.Save(Path.Combine(dir, "looks.png"), ImageFormat.Png); }
        File.WriteAllText(Path.Combine(dir, "looks.txt"), rep.ToString()); return ok ? 0 : 1;
      }
    }
    // RaveScreen.exe --panels <folder>: the start line, the shortcut window (all closed, then each drop-down open) and the list of looks over the hall,
    // at 1920x1080 and 1280x720, without a window. panels.txt says how long drawing one takes.
    public static int Panels(string dir) {
      Directory.CreateDirectory(dir); StringBuilder rep = new StringBuilder();
      using (Form f = new Form()) {
        Gl.Create(f.Handle); Renderer r = new Renderer(); r.SetSize(1920, 1080);
        Synth s = new Synth(); Director d = new Director(); Look l = new Look(); AudioFrame a = new AudioFrame();
        for (int i = 0; i < 870; i++) { s.Step(1 / 60f, ref a); d.Update(a, 1 / 60f, l); if (i > 750) r.RenderScene(l, 1 / 60f); }
        Settings set = new Settings(); Stats st = new Stats(); st.Fps = 60; st.CpuMs = 2.1f; st.GpuMs = 1.2f; st.Quality = "High"; st.Feel = "party"; st.Beat = "model"; st.Gentle = 0.1f; st.DelayMs = 130;
        st.Device = "Speakers (Realtek(R) High Definition Audio)"; st.SpeakerPlay = "playing"; st.SpeakerVolume = "70%"; st.SpeakerLimiter = "on";
        List<string> looks = new List<string>(); looks.Add("0   Foggy hall"); foreach (Theme t in Theme.All(Path.Combine(Application.StartupPath, "shaders\\themes"))) looks.Add("ABCDEFGHIJKLMNOPQRSTUVWXYZ123456789"[looks.Count - 1] + "   " + t.Name + (looks.Count == 9 ? "   (now)" : ""));
        string[] name = { "start", "keys_closed", "keys_1_light", "keys_2_looks", "keys_3_early", "keys_4_jerky", "keys_5_mouse", "keys_6_sound", "keys_7_window", "keys_8_wrong", "keys_problem", "looks_list" };
        foreach (int hh in new int[] { 1080, 720 }) {
          int ww = hh * 16 / 9; Target o = new Target(ww, hh, false); r.OverlayFbo = o.Fbo; Corner corner = null;
          for (int n = 0; n < name.Length; n++) {
            corner = new Corner();   // a new one each time: a corner line redraws at most 4 times a second
            set.Mic = n == 4 || n == 10; st.DelayMs = set.Mic ? -160 : 130;   // two of the pictures with the microphone on
            Overlay v = new Overlay(); st.Error = n == 10 ? "Line (2- DDJ-FLX4) is not connected. Listening to the Windows default until it is back." : "";
            if (n == 0) v.Tip(60000); else if (n == 11) v.List(looks.ToArray()); else { v.Toggle(); v.Section = n == 10 ? 7 : n - 2; }
            r.RenderFinal(o.Fbo, ww, hh); corner.Render(r, ww, hh, ref a, set, st, false); v.Render(r, ww, hh, ref a, set, st); Gl.glFinish();
            Renderer.SavePng(o, Path.Combine(dir, name[n] + "_" + hh + ".png"));
            double cost = 0; if (n > 0 && n < 11) { for (int i = 0; i < 20; i++) { v.Step(0); Stopwatch sw = Stopwatch.StartNew(); v.Render(r, ww, hh, ref a, set, st); Gl.glFinish(); cost += sw.Elapsed.TotalMilliseconds / 20; } }
            rep.Append(name[n]).Append(' ').Append(hh).Append(cost > 0 ? ": redraw " + cost.ToString("0.0") + " ms" : "").Append("\r\n");
          }
          SourcePicker p = new SourcePicker(); p.Toggle(); System.Threading.Thread.Sleep(1500);
          r.RenderFinal(o.Fbo, ww, hh); corner.Render(r, ww, hh, ref a, set, st, false); p.Render(r, ww, hh, a.Level); Gl.glFinish(); Renderer.SavePng(o, Path.Combine(dir, "picker_" + hh + ".png")); p.Close();
          // the same with a partner (a made-up one, in this folder), and the line on screen when it connects
          Pairing pair = new Pairing(dir); pair.Set(new byte[32], new byte[32], "DJ-LAPTOP"); new Receiver(dir);
          p = new SourcePicker(); p.Toggle(); System.Threading.Thread.Sleep(1500); corner.Say("Other computer connected: DJ-LAPTOP", 60000);
          r.RenderFinal(o.Fbo, ww, hh); corner.Render(r, ww, hh, ref a, set, st, false); p.Render(r, ww, hh, a.Level); Gl.glFinish(); Renderer.SavePng(o, Path.Combine(dir, "picker_paired_" + hh + ".png")); p.Close();
          Receiver.Current = null; pair.Forget();
        }
        // the sender's window: connected, and with the other computer not found. Drawn off the screen.
        Pairing two = new Pairing(dir); two.Set(new byte[32], new byte[32], "STUDIO-PC");
        new Updates(dir).Heard("99.0.0\nhttps://example.com/");      // both with an update waiting
        foreach (bool lost in new bool[] { false, true }) {
          Sender sender = new Sender(dir); sender.Text = lost ? "Waiting for STUDIO-PC. On it, press D and choose Other computer." : "Sending to STUDIO-PC"; sender.Level = lost ? 0 : 0.6f;
          SendSettings ss = new SendSettings(dir); ss.Auto = lost ? "0" : "1";
          using (SendForm w = new SendForm(sender, ss, null)) {
            w.ShowLost = lost; w.StartPosition = FormStartPosition.Manual; w.Location = new Point(-4000, -4000); w.ShowInTaskbar = false; w.Show(); w.Now(); Application.DoEvents();
            using (Bitmap b = new Bitmap(w.Width, w.Height)) { w.DrawToBitmap(b, new Rectangle(0, 0, w.Width, w.Height)); b.Save(Path.Combine(dir, lost ? "send_lost.png" : "send_connected.png"), ImageFormat.Png); }
          }
        }
        two.Forget();
        rep.Append("gl error ").Append(Gl.glGetError()).Append("\r\n"); File.WriteAllText(Path.Combine(dir, "panels.txt"), rep.ToString()); return 0;
      }
    }
    public static int Make(string dir, string key) {
      Directory.CreateDirectory(dir); StringBuilder rep = new StringBuilder(); string bad = null; Theme t = null;
      foreach (Theme x in Theme.All(Path.Combine(Application.StartupPath, "shaders\\themes"))) if (x.Key == key) t = x;
      if (t == null) { File.WriteAllText(Path.Combine(dir, "report.txt"), "no such look: " + key); return 1; }
      using (Form f = new Form()) {
        Stopwatch sw = Stopwatch.StartNew(); double tm = 0; Gl.Create(f.Handle); Renderer r = new Renderer(); r.SetSize(W, H); Target o = new Target(W, H, false), tiny = new Target(64, 36, false); bad = r.Use(t);
        if (bad != null && bad != "") { File.WriteAllText(Path.Combine(dir, "report.txt"), "BUILD FAILED\r\n" + bad); return 1; }
        List<Bitmap> cells = new List<Bitmap>(); StringBuilder csv = new StringBuilder("time,mean,beat,flash\r\n"); List<float> light = new List<float>(); double gpu = 0, gpuMax = 0; int ng = 0;
        for (int v = -1; v < t.Views; v++) {
          if (v >= 0 && t.Views == 1) break;
          r.Cam.Forced = v; Synth s = new Synth(); Director d = new Director(); Look l = new Look(); AudioFrame a = new AudioFrame(); r.Use(null); r.Use(t); int k = 0; double[] at = v < 0 ? Story : Views; double vg = 0; int vn = 0;
          for (int i = 1; k < at.Length || v < 0 && i < 40 * 60; i++) {
            double now = i / 60.0; s.Step(1 / 60f, ref a); d.Update(a, 1 / 60f, l); r.Spec.Fake(ref a, now); bool near = v < 0 || t.SimW > 0 || k < at.Length && now > at[k] - 1.5; r.Spec.Upload(0);
            if (!near) { r.Cam.Step(l, 1 / 60f, t.Views); continue; }
            r.BeginFrame(); r.RenderScene(l, 1 / 60f); r.RenderFinal(o.Fbo, W, H); r.EndFrame(); if (i % 4 == 0) Gl.glFinish();
            if (r.GpuMs > 0) { gpu += r.GpuMs; ng++; vg += r.GpuMs; vn++; if (i > 120) gpuMax = Math.Max(gpuMax, r.GpuMs); }
            if (v < 0) { double q0 = sw.Elapsed.TotalSeconds; r.RenderFinal(tiny.Fbo, 64, 36); float m = Mean(tiny); tm += sw.Elapsed.TotalSeconds - q0; light.Add(m); csv.Append(now.ToString("0.000")).Append(',').Append(m.ToString("0.0000")).Append(',').Append(l.Beat).Append(',').Append(l.Flash.ToString("0.00")).Append("\r\n"); }
            if (k < at.Length && now >= at[k] - 0.001) {
              Bitmap b = Grab(o); cells.Add(Small(b, (v < 0 ? "story " : "view " + v + "  ") + at[k].ToString("0.00") + " s")); if (v < 0 && (k == 1 || k == 5 || k == 7)) b.Save(Path.Combine(dir, "big_" + k + ".png"), ImageFormat.Png); b.Dispose(); k++;
            }
            if (v < 0 && now >= 24.28 && now < 24.28 + 0.47 && (i - 1457) % 4 == 0 && beat.Count < 8) { Bitmap b = Grab(o); beat.Add(Small(b, "beat " + now.ToString("0.00"))); b.Dispose(); }
          }
          if (v >= 0) rep.Append("view ").Append(v).Append(" gpu ms ").Append((vg / Math.Max(1, vn)).ToString("0.00")).Append("\r\n"); else { while (beat.Count < 8) beat.Add(new Bitmap(TW, TH)); cells.AddRange(beat); }
        }
        // A flash: the whole picture gets at least 10% of full brighter within a quarter of a second, then falls back by as much.
        int worst = 0, all = 0; List<int> ups = new List<int>(); float lo = 1, hi = 0; bool up = false;
        for (int i = 0; i < light.Count; i++) { float m = light[i]; if (!up) { lo = Math.Min(lo + 0.004f, m); if (m > lo + 0.10f) { up = true; hi = m; ups.Add(i); } } else { hi = Math.Max(hi - 0.004f, m); if (m < hi - 0.10f) { up = false; lo = m; } } }
        for (int i = 0; i < ups.Count; i++) { int n = 0; for (int j = i; j < ups.Count && ups[j] < ups[i] + 60; j++) n++; worst = Math.Max(worst, n); if (ups[i] > 480) all++; }
        float av = 0; foreach (float m in light) av += m / light.Count;
        Log.Write("sheet: total " + sw.Elapsed.TotalSeconds.ToString("0.0") + " s, brightness readback " + tm.ToString("0.0")); rep.Append("look ").Append(t.Name).Append(", views ").Append(t.Views).Append("\r\ngpu ms average ").Append((gpu / Math.Max(1, ng)).ToString("0.00")).Append(", worst ").Append(gpuMax.ToString("0.00")).Append(" at 1920x1080\r\nwhole-picture flashes ").Append(all).Append(", most in one second ").Append(worst).Append("\r\nmean brightness ").Append(av.ToString("0.000")).Append("\r\ngl error ").Append(Gl.glGetError()).Append("\r\n");
        int rows = (cells.Count + 3) / 4; using (Bitmap sheet = new Bitmap(4 * TW + 5 * 4, rows * (TH + 4) + 4)) using (Graphics g = Graphics.FromImage(sheet)) {
          g.Clear(Color.FromArgb(60, 60, 60)); for (int i = 0; i < cells.Count; i++) g.DrawImageUnscaled(cells[i], 4 + i % 4 * (TW + 4), 4 + i / 4 * (TH + 4)); sheet.Save(Path.Combine(dir, "sheet.png"), ImageFormat.Png);
        }
        File.WriteAllText(Path.Combine(dir, "light.csv"), csv.ToString()); File.WriteAllText(Path.Combine(dir, "report.txt"), rep.ToString()); return 0;
      }
    }
    static readonly List<Bitmap> beat = new List<Bitmap>();
    static Bitmap Grab(Target t) {
      Gl.glBindFramebuffer(0x8D40, t.Fbo); Bitmap b = new Bitmap(t.W, t.H, PixelFormat.Format32bppRgb); BitmapData d = b.LockBits(new Rectangle(0, 0, t.W, t.H), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
      Gl.glReadPixels(0, 0, t.W, t.H, 0x80E1, 0x1401, d.Scan0); b.UnlockBits(d); b.RotateFlip(RotateFlipType.RotateNoneFlipY); return b;
    }
    static float Mean(Target t) {
      int[] p = new int[t.W * t.H]; System.Runtime.InteropServices.GCHandle h = System.Runtime.InteropServices.GCHandle.Alloc(p, System.Runtime.InteropServices.GCHandleType.Pinned);
      Gl.glBindFramebuffer(0x8D40, t.Fbo); Gl.glReadPixels(0, 0, t.W, t.H, 0x80E1, 0x1401, h.AddrOfPinnedObject()); h.Free();
      double s = 0; foreach (int c in p) s += (0.2126 * (c >> 16 & 255) + 0.7152 * (c >> 8 & 255) + 0.0722 * (c & 255)) / 255; return (float)(s / p.Length);
    }
    static Bitmap Small(Bitmap b, string label) {
      Bitmap s = new Bitmap(TW, TH, PixelFormat.Format24bppRgb); using (Graphics g = Graphics.FromImage(s)) { g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.DrawImage(b, 0, 0, TW, TH); Ui.Begin(g); g.FillRectangle(Ui.Black, 0, 0, Ui.Width(label, Cut.Bold, 12) + 8, 18); Ui.Write(g, label, Cut.Bold, 12, Ui.White, 4, 9); } return s;
    }
  }
}
