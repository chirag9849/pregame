using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using RaveSpeakers;   // Brand.cs: the font and the colours
namespace RaveScreen {
  // RaveScreen.exe --film <song file> <start s> <length s> <out folder> [--theme <name>] [--wall] [--view <n>]
  // Plays a stretch of a real song through the app's own ears and light director with no window, in step like tests/OnBeat.cs (lights wait 0 ms), and writes
  //   film.mp4    1280x720, 60 fps, with the song's own sound. --wall: as seen on a lit room's wall, blacks lifted and a little soft (mp4 only)
  //   film.png    24 pictures spread over the clip        beats.csv   one line a frame        report.txt   beats, flashes, cost, still seconds, stray jumps
  // view: the look's own picture number; in the foggy hall 10 x camera (0 hall, 1 crowd, 2 long shot, 3 other far places) + which one (angle below 0 = mirrored).
  // The beats are the ones the app heard, so the report says how the picture follows them, not whether they are right (that is tests/OnBeat.cs).
  static class Film {
    const int W = 1280, H = 720, Fps = 60, Rate = 44100, PerFrame = Rate / Fps, TW = 480, TH = 270, Cells = 24;
    public static int Make(string[] args, string key) {
      string dir = null;
      try {
        Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
        int p = Array.IndexOf(args, "--film"); string song = args[p + 1]; double start = double.Parse(args[p + 2]), length = double.Parse(args[p + 3]);
        Directory.CreateDirectory(args[p + 4]); dir = Path.GetFullPath(args[p + 4]);
        Run(song, start, length, dir, key, Array.IndexOf(args, "--wall") >= 0); return 0;
      } catch (Exception ex) {   // never a message box: it would open on the projector
        Log.Write("film: " + ex); if (dir != null) File.WriteAllText(Path.Combine(dir, "report.txt"), "FAILED\r\n" + ex); return 1;
      }
    }

    static Process Ffmpeg(string args, bool feed, StringBuilder err) {
      ProcessStartInfo i = new ProcessStartInfo("ffmpeg", "-v error " + args); i.UseShellExecute = false; i.CreateNoWindow = true; i.RedirectStandardError = true; i.RedirectStandardInput = feed; i.RedirectStandardOutput = !feed;
      Process q = Process.Start(i); q.ErrorDataReceived += delegate(object o, DataReceivedEventArgs e) { if (e.Data != null) lock (err) err.AppendLine(e.Data); }; q.BeginErrorReadLine(); return q;
    }

    static void Run(string song, double start, double length, string dir, string key, bool wall) {
      Stopwatch took = Stopwatch.StartNew(); Theme theme = null; StringBuilder err = new StringBuilder();
      if (key != null) { foreach (Theme x in Theme.All(Path.Combine(Application.StartupPath, "shaders\\themes"))) if (x.Key == key) theme = x; if (theme == null) throw new Exception("no such look: " + key); }
      // the sound: up to 12 s before the start to warm the listeners up, then the clip
      int warm = (int)(Math.Min(12, start) * Fps); double from = start - warm / (double)Fps; byte[] pcm;
      using (Process q = Ffmpeg("-nostdin -ss " + from + " -t " + (warm / (double)Fps + length) + " -i \"" + song + "\" -map 0:a:0 -ac 2 -ar " + Rate + " -f s16le -", false, err))
      using (MemoryStream m = new MemoryStream()) { q.StandardOutput.BaseStream.CopyTo(m); q.WaitForExit(); pcm = m.ToArray(); }
      int frames = Math.Min((int)Math.Round(length * Fps), pcm.Length / 4 / PerFrame - warm);
      Log.Write("film: sound read");
      if (frames < Fps) throw new Exception("less than a second of sound there " + err);

      string raw = Path.Combine(dir, "sound.pcm"), nv = "-f lavfi -i color=s=320x240:d=0.1 -c:v h264_nvenc -f null -";
      using (FileStream f = File.Create(raw)) f.Write(pcm, warm * PerFrame * 4, frames * PerFrame * 4);
      bool nvenc; using (Process q = Ffmpeg(nv, false, new StringBuilder())) { q.WaitForExit(); nvenc = q.ExitCode == 0; }

      // what each frame looked like and did
      float[] bright = new float[frames], motion = new float[frames], viewOf = new float[frames]; bool[] beat = new bool[frames], hit = new bool[frames];
      int[] cell = new int[160 * 90], last = new int[160 * 90], first = new int[160 * 90], middle = new int[160 * 90]; List<int> still = new List<int>();
      StringBuilder csv = new StringBuilder("time,brightness,change,view,beat,kick,flash,slow,gentle,drop,build\r\n");
      byte[] pic = new byte[W * H * 4]; GCHandle pin = GCHandle.Alloc(pic, GCHandleType.Pinned);
      double gpu = 0, gpuMax = 0, slow = 0, gentle = 0, locked = 0; int gpuN = 0, kicks = 0, snares = 0, cells = 0, glError; float beatWas = 0; List<float> bpm = new List<float>(); string lookName = theme == null ? "Foggy hall" : theme.Name;

      using (Form form = new Form())
      using (Bitmap sheet = new Bitmap(4 * TW + 20, Cells / 4 * (TH + 4) + 4))
      using (Graphics g = Graphics.FromImage(sheet)) {
        Ui.Begin(g); g.Clear(Color.FromArgb(60, 60, 60));
        Gl.Create(form.Handle); Spectrum spec = new Spectrum(); Renderer r = new Renderer(spec); r.SetSize(W, H); Target o = new Target(W, H, false);
        int vw = Array.IndexOf(Environment.GetCommandLineArgs(), "--view"); if (vw > 0) r.Cam.Forced = int.Parse(Environment.GetCommandLineArgs()[vw + 1]);   // one picture of the look only
        string bad = r.Use(theme); if (!string.IsNullOrEmpty(bad)) throw new Exception("shader build failed\r\n" + bad);
        Beats beats = new Beats(); Mood mood = new Mood(); Sustain sustain = new Sustain(); beats.Net.StartInline(Application.StartupPath);
        Settings set = new Settings(); Director d = new Director(); Look l = new Look(); d.Intensity = set.Intensity; d.StrobeMaxHz = set.StrobeMaxHz; d.ColorBoost = set.ColorBoost; d.ShakeAmt = set.ShakeAmt;
        int af = Array.IndexOf(Environment.GetCommandLineArgs(), "--after"); if (af > 0) d.Played = 60f * float.Parse(Environment.GetCommandLineArgs()[af + 1]);   // as if the music had been playing this many minutes
        float[] mono = new float[441]; int heard = 0;
        Process enc = Ffmpeg("-y -f rawvideo -pix_fmt bgra -s " + W + "x" + H + " -r " + Fps + " -i - -f s16le -ar " + Rate + " -ac 2 -i \"" + raw + "\" -map 0:v -map 1:a -vf \"vflip,"
          + (wall ? "curves=all='0/0.06 1/0.9',avgblur=2," : "") + "scale=out_color_matrix=bt709,format=yuv420p\" -colorspace bt709 -color_primaries bt709 -color_trc bt709 "
          + (nvenc ? "-c:v h264_nvenc -preset p4 -cq 21 -b:v 0" : "-c:v libx264 -preset veryfast -crf 20") + " -c:a aac -b:a 192k -movflags +faststart \"" + Path.Combine(dir, "film.mp4") + "\"", true, err);
        Log.Write("film: ready, warming up");
        try {
          for (int i = -warm; i < frames; i++) {
            for (int want = (i + warm + 1) * PerFrame; heard < want; ) {       // the sound up to the end of this frame, in the small blocks the app gets
              int n = Math.Min(mono.Length, want - heard); for (int k = 0; k < n; k++, heard++) mono[k] = (BitConverter.ToInt16(pcm, heard * 4) + BitConverter.ToInt16(pcm, heard * 4 + 2)) / 65536f;
              beats.Push(mono, n, Rate); mood.Push(mono, n, Rate); sustain.Push(mono, n, Rate); spec.Push(mono, n, Rate);
            }
            sustain.Read(d.Note, 0); AudioFrame a = beats.Read(1.0 / Fps); if (mood.Known) { d.Dance = mood.Dance; d.Drive = mood.Drive; } d.Update(a, 1f / Fps, l);
            if (theme != null) spec.Upload(0);
            r.BeginFrame(); r.RenderScene(l, 1f / Fps); r.RenderFinal(o.Fbo, W, H); r.EndFrame();
            bool isBeat = l.Beat != beatWas, isHit = a.KickCount != kicks || a.SnareCount != snares; beatWas = l.Beat; kicks = a.KickCount; snares = a.SnareCount;
            if (i % (5 * Fps) == 0) Log.Write("film: at " + (i / Fps) + " s of " + (frames / Fps));
            if (i < 0) { if ((i & 3) == 0) Gl.glFinish(); continue; }

            Gl.glBindFramebuffer(0x8D40, o.Fbo); Gl.glReadPixels(0, 0, W, H, 0x80E1, 0x1401, pin.AddrOfPinnedObject());
            enc.StandardInput.BaseStream.Write(pic, 0, pic.Length);
            // brightness of every second pixel, gathered in blocks of 8x8 so that film grain does not count as motion
            Array.Clear(cell, 0, cell.Length); long sum = 0, moved = 0;
            for (int y = 0; y < H; y += 2) for (int x = 0, at = y * W * 4; x < W; x += 2, at += 8) { int v = (pic[at] * 19 + pic[at + 1] * 183 + pic[at + 2] * 54) >> 8; cell[(y >> 3) * 160 + (x >> 3)] += v; sum += v; }
            for (int k = 0; k < cell.Length; k++) moved += Math.Abs(cell[k] - last[k]);
            bright[i] = sum / (W * H / 4 * 255f); motion[i] = i == 0 ? 0 : moved / (W * H / 4 * 255f); Array.Copy(cell, last, cell.Length);
            beat[i] = isBeat; hit[i] = isHit; viewOf[i] = theme != null ? l.View : 10 * l.Cut + (l.Cut == 1 ? l.Type : l.Angle);
            // a second in which hardly a block differs between its start, middle and end
            if (i % Fps == 0) Array.Copy(cell, first, cell.Length);
            if (i % Fps == Fps / 2) Array.Copy(cell, middle, cell.Length);
            if (i % Fps == Fps - 1) { int changed = 0; for (int k = 0; k < cell.Length; k++) if (Math.Max(first[k], Math.Max(middle[k], cell[k])) - Math.Min(first[k], Math.Min(middle[k], cell[k])) >= 3 * 16) changed++; if (changed < cell.Length / 100) still.Add(i / Fps); }
            if (r.GpuMs > 0) { gpu += r.GpuMs; gpuN++; gpuMax = Math.Max(gpuMax, r.GpuMs); }
            slow += l.Slow; gentle += l.Gentle; if (l.Bpm > 0) { locked++; bpm.Add(l.Bpm); }
            csv.Append((i / (double)Fps).ToString("0.000")).Append(',').Append(bright[i].ToString("0.0000")).Append(',').Append((i == 0 ? 0 : bright[i] - bright[i - 1]).ToString("0.0000")).Append(',').Append(viewOf[i]).Append(',').Append(l.Beat).Append(',')
              .Append(l.Kick.ToString("0.00")).Append(',').Append(l.Flash.ToString("0.00")).Append(',').Append(l.Slow.ToString("0.00")).Append(',').Append(l.Gentle.ToString("0.00")).Append(',').Append(l.Drop.ToString("0.00")).Append(',').Append(l.Build.ToString("0.00")).Append("\r\n");
            if (cells < Cells && i == (int)((cells + 0.5) * frames / Cells)) {
              int x = 4 + cells % 4 * (TW + 4), y = 4 + cells / 4 * (TH + 4); double s = start + i / (double)Fps; string label = (i / (double)Fps).ToString("0.0") + " s   song " + (int)s / 60 + ":" + (s % 60).ToString("00.0") + "   view " + viewOf[i];
              using (Bitmap b = new Bitmap(W, H, -W * 4, PixelFormat.Format32bppRgb, new IntPtr(pin.AddrOfPinnedObject().ToInt64() + (H - 1) * W * 4))) g.DrawImage(b, x, y, TW, TH);   // GL rows run bottom up
              g.FillRectangle(Ui.Black, x, y, Ui.Width(label, Cut.Bold, 15) + 12, 24); Ui.Write(g, label, Cut.Bold, 15, Ui.White, x + 6, y + 12); cells++;
            }
          }
          enc.StandardInput.Close(); enc.WaitForExit(); if (enc.ExitCode != 0) throw new Exception("ffmpeg: " + err);
        } catch (IOException ex) { enc.WaitForExit(5000); throw new Exception("ffmpeg stopped: " + err, ex); }
        finally { pin.Free(); }
        glError = Gl.glGetError(); sheet.Save(Path.Combine(dir, "film.png"), ImageFormat.Png);
      }
      File.Delete(raw); File.WriteAllText(Path.Combine(dir, "beats.csv"), csv.ToString());

      // A clear rise: the whole picture gains 1% of full brightness within two frames, or moves half as much again as it usually does around then.
      bool[] lit = new bool[frames], stirred = new bool[frames]; float[] near = new float[2 * Fps + 1];
      for (int i = 2; i < frames; i++) {
        lit[i] = bright[i] - bright[i - 2] >= 0.01f;
        int a = Math.Max(1, i - Fps), n = Math.Min(frames, i + Fps + 1) - a; Array.Copy(motion, a, near, 0, n); Array.Sort(near, 0, n);
        stirred[i] = motion[i] >= 0.004f && motion[i] >= 1.5f * near[n / 2];
      }
      int beatsN = 0, onBeat = 0, onLight = 0, chance = 0, chanceLight = 0;
      for (int i = 0; i < frames; i++) {
        bool l = false, m = false; for (int j = Math.Max(0, i - 3); j <= Math.Min(frames - 1, i + 3); j++) { l |= lit[j]; m |= stirred[j]; }    // within 60 ms is three frames either side
        if (l) chanceLight++; if (l || m) chance++; if (beat[i]) { beatsN++; if (l) onLight++; if (l || m) onBeat++; }
      }
      // A flash, as on the test sheet: at least 10% of full brighter, then back down by as much.
      List<int> ups = new List<int>(); float lo = 1, hi = 0; bool up = false; int worst = 0;
      for (int i = 0; i < frames; i++) { float m = bright[i]; if (!up) { lo = Math.Min(lo + 0.004f, m); if (m > lo + 0.10f) { up = true; hi = m; ups.Add(i); } } else { hi = Math.Max(hi - 0.004f, m); if (m < hi - 0.10f) { up = false; lo = m; } } }
      for (int i = 0; i < ups.Count; i++) { int n = 0; for (int j = i; j < ups.Count && ups[j] < ups[i] + Fps; j++) n++; worst = Math.Max(worst, n); }
      // Jumps: 4% of full brighter within two frames, with no beat or drum hit within 100 ms.
      int jumps = 0, stray = 0; StringBuilder where = new StringBuilder();
      for (int i = 2; i < frames; i++) {
        if (bright[i] - bright[i - 2] < 0.04f) continue;
        bool beatNear = false, cut = false; for (int j = Math.Max(0, i - 6); j <= Math.Min(frames - 1, i + 6); j++) beatNear |= beat[j] || hit[j];
        for (int j = i - 1; j <= i; j++) cut |= viewOf[j] != viewOf[j - 1];
        jumps++; if (!beatNear && ++stray <= 12) where.Append(stray == 1 ? " at " : ", ").Append((i / (double)Fps).ToString("0.0")).Append(cut ? " (camera cut)" : "");
        i += 6;
      }
      float mean = 0; foreach (float m in bright) mean += m / frames; bpm.Sort();
      string rep = "look " + lookName + (wall ? ", wall view" : "") + ", from " + start + " s for " + (frames / (double)Fps).ToString("0.0") + " s (" + frames + " frames, " + W + "x" + H + " at " + Fps + "), warm-up " + (warm / (double)Fps).ToString("0.0") + " s, lights wait 0 ms, " + (nvenc ? "h264_nvenc" : "libx264") + "\r\n"
        + "made in " + took.Elapsed.TotalSeconds.ToString("0") + " s\r\n"
        + "beats " + beatsN + ", median " + (bpm.Count > 0 ? bpm[bpm.Count / 2].ToString("0") : "--") + " BPM, beat clock held " + (100 * locked / frames).ToString("0") + "% of the time, slow " + (100 * slow / frames).ToString("0") + "%, gentle " + (100 * gentle / frames).ToString("0") + "%\r\n"
        + "beats with a clear rise in brightness or motion within 60 ms: " + (100 * onBeat / Math.Max(1, beatsN)) + "% (any moment: " + (100 * chance / frames) + "%)\r\n"
        + "beats with a clear rise in brightness within 60 ms: " + (100 * onLight / Math.Max(1, beatsN)) + "% (any moment: " + (100 * chanceLight / frames) + "%)\r\n"
        + "whole-picture flashes a second: worst " + worst + ", average " + (ups.Count * (double)Fps / frames).ToString("0.00") + "\r\n"
        + "gpu ms at " + W + "x" + H + ": average " + (gpu / Math.Max(1, gpuN)).ToString("0.00") + ", worst " + gpuMax.ToString("0.00") + "\r\n"
        + "mean brightness " + mean.ToString("0.000") + "\r\n"
        + "seconds where nothing moves: " + (still.Count == 0 ? "none" : still.Count + " (" + string.Join(", ", still) + ")") + "\r\n"
        + "brightness jumps " + jumps + ", not near any beat or drum hit: " + stray + where + "\r\n"
        + "gl error " + glError + "\r\n";
      File.WriteAllText(Path.Combine(dir, "report.txt"), rep);
    }
  }
}
