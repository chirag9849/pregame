using System;
using System.Collections.Generic;
using System.IO;
namespace RaveScreen {
  // A look is a folder in shaders/themes: scene.frag, and if it wants them final.frag, sim.frag and points.vert + points.frag. See shaders/themes/README.md.
  // The first lines of scene.frag may say:  // name: Laser hall   // views: 4   // sim: 512 512   // points: 60000   // mode: points|lines|triangles
  public sealed class Theme {
    public string Dir, Key, Name; public int Views = 1, SimW, SimH, Points, Mode; public DateTime Stamp;
    public static List<Theme> All(string root) {
      List<Theme> l = new List<Theme>(); if (!Directory.Exists(root)) return l;
      string[] d = Directory.GetDirectories(root); Array.Sort(d, StringComparer.OrdinalIgnoreCase);
      foreach (string s in d) if (File.Exists(Path.Combine(s, "scene.frag"))) l.Add(new Theme(s)); return l;
    }
    public Theme(string dir) { Dir = dir; Key = Name = Path.GetFileName(dir); try { Read(); } catch (IOException) { } }
    public string Text(string file) { string p = Path.Combine(Dir, file); return File.Exists(p) ? File.ReadAllText(p) : null; }
    public DateTime Newest() { DateTime t = DateTime.MinValue; foreach (string f in Directory.GetFiles(Dir)) { DateTime u = File.GetLastWriteTimeUtc(f); if (u > t) t = u; } return t; }
    public void Read() {
      Views = 1; SimW = SimH = Points = Mode = 0;
      foreach (string raw in (Text("scene.frag") ?? "").Split('\n')) {
        string s = raw.Trim(); if (!s.StartsWith("//")) { if (s != "") break; continue; }
        s = s.Substring(2).Trim(); int c = s.IndexOf(':'); if (c < 0) continue; string k = s.Substring(0, c).Trim(), v = s.Substring(c + 1).Trim(); string[] n = v.Split(' '); int x = 0, y = 0; int.TryParse(n[0], out x); if (n.Length > 1) int.TryParse(n[1], out y);
        if (k == "name") Name = v; else if (k == "views") Views = Math.Max(1, x); else if (k == "sim") { SimW = x; SimH = y > 0 ? y : x; } else if (k == "points") Points = x; else if (k == "mode") Mode = v == "lines" ? 1 : v == "triangles" ? 4 : 0;
      }
    }
  }
  // Which of its own pictures a look shows. View 0 is the calm, wide one: it is there at the start, without drums and in pauses. A drop always cuts; with drums it
  // cuts on the bar line every 8 or 16 bars, in slow songs every 24 or 32, never back to the last picture.
  public sealed class ThemeCam {
    readonly Random rnd = new Random(); int view, last = -1, beat = -1, hold = 32; float age, dropAge = 999; bool drums; public int Forced = -1; float seed = 1;
    public void Next(int views) { Go((view + 1) % Math.Max(1, views)); }
    void Go(int v) { last = view; view = v; age = 0; seed = 1f + rnd.Next(900); }
    void Any(int views) { if (views < 2) { Go(0); return; } int n; do n = rnd.Next(views); while (n == view || views > 2 && n == last); Go(n); }
    public void Step(Look o, float dt, int views) {
      age += dt; bool dropped = o.DropAge < dropAge - 0.05f && o.DropAge < 0.5f, on = o.Drums > 0.5f; dropAge = o.DropAge; if (view >= views) Go(0); int b = (int)o.Beat;
      if (Forced >= 0) { if (view != Forced) Go(Forced); }
      else if (o.Quiet > 0.5f) { if (view != 0 && age > 3f) Go(0); }
      else if (dropped) { Any(views); hold = 32; }
      else if (!on && drums) { hold = 32; if (view != 0) Go(0); }
      else if (b != beat) { if (hold > 0) hold--; if (hold <= 0 && b % 4 == 0) { Any(views); hold = (o.Slow > 0.5f ? 96 : 32) * (rnd.Next(2) == 0 ? 1 : 2) - (o.Slow > 0.5f ? 32 : 0); } }
      beat = b; drums = on; o.View = view; o.ViewAge = Math.Min(age, 999f); o.ViewSeed = seed;
    }
  }
  // Changes the look by itself: on a drop once a look has had two and a half minutes, else on a bar line after five, or when the music starts again after a stop. Every look comes once before one comes back.
  public sealed class LookMix {
    readonly Random rnd = new Random(); readonly List<string> bag = new List<string>(); float age, dropAge = 999; bool quiet; int beat = -1;
    public void Restart() { age = 0; }
    public bool Step(Look o, float dt) {
      age += dt; int b = (int)o.Beat; bool drop = o.DropAge < dropAge - 0.05f && o.DropAge < 0.5f, back = quiet && o.Quiet < 0.5f, bar = b != beat && b % 16 == 0; dropAge = o.DropAge; quiet = o.Quiet > 0.5f; beat = b;
      if (!(drop && age > 150 || back && age > 60 || bar && !quiet && age > 300)) return false; age = 0; return true;
    }
    // "" is the foggy hall. With looks he likes it plays only those.
    public string Pick(List<Theme> all, string liked, string now) {
      List<string> l = new List<string>(); foreach (string k in liked.Split(',')) if (k == "hall") l.Add(""); else foreach (Theme t in all) if (t.Key == k) l.Add(k);
      if (l.Count < 2) { l.Clear(); l.Add(""); foreach (Theme t in all) l.Add(t.Key); }
      bag.RemoveAll(delegate(string k) { return !l.Contains(k); }); bag.Remove(now); if (bag.Count == 0) { bag.AddRange(l); bag.Remove(now); } if (bag.Count == 0) return now;
      string pick = bag[rnd.Next(bag.Count)]; bag.Remove(pick); return pick;
    }
  }
}
