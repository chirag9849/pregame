using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using RaveSpeakers;   // Brand.cs: the font and the colours
namespace RaveScreen {
/// "Listen to": a small panel over the show to choose which sound RaveScreen listens to.
/// Keys and mouse come from the UI thread, Render from the drawing thread, the device list from a thread of its own; gate guards all state.
public sealed class SourcePicker {
  sealed class Row { public string Id, Name; public bool Heading; }
  const int View = 12;   // rows shown at once, headings included
  // Sizes in pixels on a 1080 pixel high window; everything scales from there.
  const int PanelW = 880, PanelMaxH = 1070, Pad = 40, RowH = 52, MoreH = 34;

  readonly object gate = new object();
  volatile bool open; int gen; bool fresh, dirty;   // fresh: the list has arrived since the panel opened
  Row[] rows = { new Row { Id = "", Name = "Automatic" } };
  string sel = "", chosen = "", hearing = "", problem = ""; int cur, scroll, mouseX = -1, mouseY = -1;
  // what is on screen now, for the mouse (window pixels)
  Row[] drawn; int drawnTop, drawnCount, listY, rowPx; Rectangle panel, up, down;
  // drawing
  float scale; int bw, bh, atX, atY, extra, tex; int[] pixels; GCHandle pin; Bitmap bmp; Graphics g; List<string> notes;   // notes: the problem, line by line
  Rectangle bar; float level, peak; int barFill, barAt;

  public bool Open { get { return open; } }
  public void Toggle() { lock (gate) { if (open) Close(); else Show(); } }
  public void Close() { lock (gate) { open = false; gen++; } }

  void Show() {
    open = true; fresh = false; dirty = true; panel = up = down = Rectangle.Empty; drawn = null; level = peak = 0; barFill = 0;
    sel = chosen = SoundSources.Chosen ?? ""; cur = scroll = 0; Place(); Reveal();
    int mine = ++gen; Thread t = new Thread(delegate() { Poll(mine); }); t.IsBackground = true; t.Name = "SourceList"; t.Start();
  }

  // ---- the device list -----------------------------------------------------------------------------------------
  void Poll(int mine) {
    while (true) {
      lock (gate) if (gen != mine) return;
      try {
        List<SoundSource> l = SoundSources.List(); string c = SoundSources.Chosen ?? "", h = SoundSources.NowHearing ?? "", p = SoundSources.Problem ?? "";
        lock (gate) { if (gen != mine) return; Publish(l, c, h, p); }
      } catch (Exception ex) { Log.Write("sound list: " + ex.Message); }
      Thread.Sleep(1000);
    }
  }
  void Publish(List<SoundSource> l, string c, string h, string p) {
    List<Row> n = new List<Row>(); n.Add(new Row { Id = "", Name = "Automatic" });
    string paired = Receiver.Current == null ? "" : Receiver.Current.Paired;
    n.Add(new Row { Id = Receiver.Entry, Name = paired == "" ? "Other computer" : "Other computer (" + paired + ")" });
    if (paired != "") n.Add(new Row { Id = Receiver.ForgetEntry, Name = "Forget other computer" });
    foreach (SoundSource s in l) if (!s.IsInput) n.Add(new Row { Id = s.Id, Name = s.Name });
    foreach (bool mics in new bool[] { true, false }) {
      bool heading = false;
      foreach (SoundSource s in l) if (s.IsInput && s.IsMic == mics) {
        if (!heading) { n.Add(new Row { Name = mics ? "Microphones (hear the room)" : "Inputs", Heading = true }); heading = true; }
        n.Add(new Row { Id = s.Id, Name = s.Name });
      }
    }
    if (l.Count == 0) n.Add(new Row { Name = "No sound devices found", Heading = true });
    bool same = n.Count == rows.Length; for (int i = 0; same && i < rows.Length; i++) same = n[i].Id == rows[i].Id && n[i].Name == rows[i].Name;
    bool first = !fresh; fresh = true;
    if (!same || first) { rows = n.ToArray(); Place(); Reveal(); dirty = true; }
    if (c != chosen || h != hearing || p != problem) { chosen = c; hearing = h; problem = p; dirty = true; }
  }
  // The selection stays on the same device when the list changes. A device that is gone leaves it where it was.
  void Place() {
    for (int i = 0; i < rows.Length; i++) if (!rows[i].Heading && rows[i].Id == sel) { cur = i; return; }
    cur = Math.Max(0, Math.Min(cur, rows.Length - 1)); while (rows[cur].Heading) cur--;
    if (fresh) sel = rows[cur].Id;
  }
  // Scrolls so the selection is in view, together with the heading right above it.
  void Reveal() {
    if (cur < scroll) scroll = cur; if (cur >= scroll + View) scroll = cur - View + 1;
    if (cur > 0 && cur == scroll && rows[cur - 1].Heading) scroll--;
    scroll = Math.Max(0, Math.Min(scroll, rows.Length - View));
  }
  void Step(int by, int times) {
    for (int i = cur + by; i >= 0 && i < rows.Length && times > 0; i += by) if (!rows[i].Heading) { cur = i; sel = rows[i].Id; times--; dirty = true; }
    Reveal();
  }

  // ---- keys and mouse ------------------------------------------------------------------------------------------
  /// True when the key was used here.
  public bool Key(Keys k) {
    string pick = null;
    lock (gate) {
      if (!open) return false;
      switch (k) {
        case Keys.Up: Step(-1, 1); break;
        case Keys.Down: Step(1, 1); break;
        case Keys.Enter: if (fresh) pick = rows[cur].Id; Close(); break;
        case Keys.Escape: case Keys.D: Close(); break;
        default: return false;
      }
    }
    if (pick != null) SoundSources.Choose(pick);   // outside the lock: it restarts the capture, and the picture must not wait for that
    return true;
  }
  // The row on screen at this point, or null.
  Row At(int x, int y) {
    if (drawn == null || x < panel.Left || x >= panel.Right || y < listY) return null;
    int i = (y - listY) / rowPx; if (i >= drawnCount) return null;
    Row r = drawn[drawnTop + i]; return r.Heading ? null : r;
  }
  public bool Move(int x, int y) {
    lock (gate) {
      bool moved = x != mouseX || y != mouseY; mouseX = x; mouseY = y;   // a mouse that rests on a row must not undo the arrow keys
      if (!open || !panel.Contains(x, y)) return false;
      Row r = moved ? At(x, y) : null;
      if (r != null && r.Id != sel) { sel = r.Id; Place(); dirty = true; }
      return true;
    }
  }
  public bool Click(int x, int y) {
    string pick = null;
    lock (gate) {
      if (!open) return false;
      if (drawn == null) return true;   // not on screen yet
      if (!panel.Contains(x, y)) Close();
      else if (up.Contains(x, y)) Step(-1, View - 2);
      else if (down.Contains(x, y)) Step(1, View - 2);
      else { Row r = At(x, y); if (r != null) { pick = r.Id; Close(); } }
    }
    if (pick != null) SoundSources.Choose(pick);
    return true;
  }

  // ---- drawing -------------------------------------------------------------------------------------------------
  int U(float v) { return (int)Math.Round(v * scale); }
  /// Draws the panel into the window. Call on the drawing thread every frame; now is the sound level, 0 to 1.
  public void Render(Renderer r, int w, int h, float now) {
    if (!open) return;
    lock (gate) {
      if (!open) return;
      float s = 0.6f * Math.Min(h / 1080f, w / 960f); if (s != scale) Alloc(s);
      peak = Math.Max(peak, Math.Max(0, Math.Min(1, now)));
      int t = Environment.TickCount; bool tick = unchecked(t - barAt) >= 66 || unchecked(t - barAt) < 0;   // the bar: 15 times a second at most
      if (tick) { barAt = t; level = Math.Max(peak, level * 0.75f); peak = 0; if (level < 0.005f) level = 0; }

      bool over = rows.Length > View; int count = Math.Min(rows.Length, View), more = over ? U(MoreH) : 0;
      int height = U(36) + U(60) + U(14) + more * 2 + count * U(RowH) + U(22) + U(6) + U(18) + U(36) + U(30);
      if (dirty) { notes = problem == "" ? new List<string>() : Ui.Wrap(problem, Cut.Bold, F(26), bw - 2 * U(Pad), 4); extra = notes.Count == 0 ? 0 : U(20) + notes.Count * U(32); }
      // small and in the bottom left corner, like the shortcut table, so the show stays in view
      int full = height + extra, m = (int)(20 * Math.Min(w / 1920f, h / 1080f)), x = m, y = Math.Max(0, h - m - full);
      if (dirty || x != atX || y != atY) {   // a moved panel is painted again, so the mouse finds it where it is
        dirty = false; atX = x; atY = y; Paint(x, y, full, count, more); barFill = (int)Math.Round(level * bar.Width); PaintBar();
        Upload(0, bh);
      } else if (tick && (int)Math.Round(level * bar.Width) != barFill) {
        barFill = (int)Math.Round(level * bar.Width); PaintBar(); Upload(bar.Y, bar.Height);
      }
      r.DrawOverlay(tex, x, h - y - bh, bw, bh);
    }
  }
  void Paint(int winX, int winY, int full, int count, int more) {
    drawn = rows; drawnTop = scroll; drawnCount = count; rowPx = U(RowH);
    int x = U(Pad), y = U(36);
    g.Clear(Color.Transparent); g.FillRectangle(Ui.Black, 0, 0, bw, full);
    panel = new Rectangle(winX, winY, bw, full);
    Fit("Listen to", Cut.Normal, 56, Ui.White, x, y + U(30)); y += U(60) + U(14);

    int above = 0, below = 0; for (int i = 0; i < rows.Length; i++) if (!rows[i].Heading) { if (i < scroll) above++; else if (i >= scroll + count) below++; }
    up = down = Rectangle.Empty;
    if (above > 0) { More(above, -1, y, more); up = new Rectangle(winX, winY + y, bw, more); }
    y += more; listY = winY + y;
    for (int i = scroll; i < scroll + count; i++, y += rowPx) {
      Row row = rows[i]; int edge = Math.Max(1, U(4)), into = 0;
      if (row.Heading) { Fit(row.Name, Cut.Bold, 26, Ui.Grey, x, y + U(4) + rowPx / 2f); continue; }
      if (i == cur) { g.FillRectangle(Ui.White, 0, y, bw, rowPx); g.FillRectangle(Ui.Black, edge, y + edge, bw - 2 * edge, rowPx - 2 * edge); into = 2 * edge; }   // a frame: where Enter goes
      bool on = row.Id == chosen; if (on) g.FillRectangle(Ui.Paper, into, y + into, bw - 2 * into, rowPx - 2 * into);   // a block: what it listens to
      Fit(row.Name, on ? Cut.Bold : Cut.Text, 30, on ? Ui.Black : Ui.White, x, y + rowPx / 2f);
    }
    if (below > 0) { More(below, 1, y, more); down = new Rectangle(winX, winY + y, bw, more); }
    y += more + U(16);

    bar = new Rectangle(x, y, bw - 2 * x, Math.Max(2, U(16))); y += U(16) + U(14);
    Fit("Hearing now: " + (hearing == "" ? "nothing" : hearing), Cut.Text, 26, Ui.White, x, y + U(18));
    if (extra > 0) g.FillRectangle(Ui.White, 0, full - extra, bw, extra);
    for (int i = 0; i < notes.Count; i++) Fit(notes[i], Cut.Bold, 26, Ui.Black, x, full - extra + U(10) + (i + 0.5f) * U(32));
  }
  void Fit(string s, Cut cut, float size, Brush b, float x, float middle) { Ui.Write(g, Ui.Trim(s, cut, F(size), bw - x - U(Pad)), cut, F(size), b, x, middle); }
  void More(int n, int way, int y, int tall) { Overlay.Arrow(g, Ui.Grey, U(Pad) + U(9), y + tall / 2f, U(9), way); Fit(n + " more", Cut.Text, 26, Ui.Grey, U(Pad) + U(32), y + tall / 2f); }
  void PaintBar() { g.FillRectangle(Ui.Rule, bar); g.FillRectangle(Ui.Red, bar.X, bar.Y, barFill, bar.Height); }
  // Sends whole rows of the bitmap to the graphics card: all of it, or only the strip with the bar.
  void Upload(int from, int count) {
    g.Flush(); Gl.glActiveTexture(0x84C0); Gl.glBindTexture(0x0DE1, tex);
    Gl.glTexSubImage2D(0x0DE1, 0, 0, from, bw, count, 0x80E1, 0x1401, IntPtr.Add(pin.AddrOfPinnedObject(), from * bw * 4));
  }
  void Alloc(float s) {
    if (bmp != null) { g.Dispose(); bmp.Dispose(); pin.Free(); Gl.glDeleteTextures(1, ref tex); }
    scale = s; bw = Math.Max(1, U(PanelW)); bh = Math.Max(1, U(PanelMaxH)); pixels = new int[bw * bh]; pin = GCHandle.Alloc(pixels, GCHandleType.Pinned);
    bmp = new Bitmap(bw, bh, bw * 4, PixelFormat.Format32bppPArgb, pin.AddrOfPinnedObject());
    g = Graphics.FromImage(bmp); Ui.Begin(g);
    tex = Renderer.NewTexture(bw, bh, 0x8058, 0x1401, pin.AddrOfPinnedObject(), 0x2600); dirty = true;
  }
  float F(float size) { return Math.Max(1, size * scale); }
}
}
