using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.InteropServices;
using RaveSpeakers;   // Brand.cs: the font and the colours
namespace RaveScreen {
public sealed class Target {
  public int Tex, Fbo, W, H;
  public Target(int w, int h, bool hdr) : this(w, h, hdr, hdr ? 0x881A : 0x8058) { }
  public Target(int w, int h, bool hdr, int format) {
    W = Math.Max(1, w); H = Math.Max(1, h);
    Tex = Renderer.NewTexture(W, H, format, hdr ? 0x140B : 0x1401, IntPtr.Zero, 0x2601); // RGBA16F or RGBA8
    Gl.glGenFramebuffers(1, ref Fbo); Gl.glBindFramebuffer(0x8D40, Fbo);
    Gl.glFramebufferTexture2D(0x8D40, 0x8CE0, 0x0DE1, Tex, 0);
    if (Gl.glCheckFramebufferStatus(0x8D40) != 0x8CD5) Log.Write("framebuffer incomplete " + W + "x" + H);
    Gl.glClearColor(0, 0, 0, 1); Gl.glClear(0x4000);
  }
  public void Free() { Gl.glDeleteFramebuffers(1, ref Fbo); Gl.glDeleteTextures(1, ref Tex); }
}
/// Numbers shown in the overlay.
public sealed class Stats { public float Fps, CpuMs, GpuMs; public float Gentle; public string Feel = "", Beat = "", Hue = "default", Look = ""; public int DelayMs; public string Device = "", Error = "", Quality = "", Extra = ""; public string SpeakerPlay = "", SpeakerVolume = "", SpeakerLimiter = ""; }

public sealed class Renderer {
  public static readonly string[] Passes = { "scene", "trail", "bloom_down", "blur", "final", "crowd", "stage", "far", "shaft" };
  const string Vs = "out vec2 vUv; void main(){ vec2 p=vec2((gl_VertexID<<1)&2, gl_VertexID&2); vUv=p; gl_Position=vec4(p*2.0-1.0,0.0,1.0); }";
  const int Scene = 0, Trail = 1, Down = 2, Blur = 3, Final = 4, Crowd = 5, Decks = 6, Spots = 7, Shaft = 8, Over = 9;
  sealed class Prog { public int Id, Res, Tex, Prev, Bloom, Texel, Dir, Dt, Sim, Spec, Wave, Row, Shaft; public int[] Look; }
  delegate void LookReader(Look o, float[] v);

  readonly Prog[] progs = new Prog[10];
  readonly string[] files = new string[Passes.Length]; readonly DateTime[] stamps = new DateTime[Passes.Length];
  readonly LookReader readLook; readonly string[] lookNames; readonly float[] look; float dt;
  Target scene; readonly Target[] shaft = new Target[2]; readonly Target[] trail = new Target[2]; readonly Target[] bloom = new Target[6]; int cur;
  readonly int[] queries = new int[4]; readonly bool[] pending = new bool[4]; int qi;
  public float GpuMs; public readonly Spectrum Spec; public readonly ThemeCam Cam = new ThemeCam(); Theme theme, broken; Prog tScene, tFinal, tSim, tPoints; readonly Target[] sim = new Target[2]; int simCur; string head;
  public string Gpu;

  public Renderer() : this(new Spectrum()) { }
  public Renderer(Spectrum spec) {
    Spec = spec; if (Ui.FontProblem != "") Log.Write("font " + Ui.FontProblem);   // the fonts load here, not in the first frame
    Gpu = Gl.Str(0x1F01); Log.Write("GL_RENDERER " + Gpu + " | GL_VERSION " + Gl.Str(0x1F02));
    int vao = 0; Gl.glGenVertexArrays(1, ref vao); Gl.glBindVertexArray(vao);
    for (int i = 0; i < 4; i++) Gl.glGenQueries(1, ref queries[i]);
    readLook = MakeReader(out lookNames); look = new float[lookNames.Length];
    for (int i = 0; i < Passes.Length; i++) files[i] = Path.Combine(Path.Combine(System.Windows.Forms.Application.StartupPath, "shaders"), Passes[i] + ".frag");
    CheckShaders();
    for (int i = 0; i < Passes.Length; i++) if (progs[i] == null) Load(i, Embedded(Passes[i]), "embedded " + Passes[i]);
    Load(Over, "in vec2 vUv; out vec4 oCol; uniform sampler2D uTex; void main(){ oCol=texture(uTex, vec2(vUv.x, 1.0-vUv.y)); }", "overlay");
  }
  // Copies every float field of Look into an array without boxing, so new fields reach the shaders by themselves.
  static LookReader MakeReader(out string[] names) {
    List<string> n = new List<string>();
    DynamicMethod m = new DynamicMethod("ReadLook", null, new Type[] { typeof(Look), typeof(float[]) }, typeof(Renderer).Module, true);
    ILGenerator il = m.GetILGenerator();
    foreach (FieldInfo f in typeof(Look).GetFields(BindingFlags.Instance | BindingFlags.Public)) {
      if (f.FieldType != typeof(float)) continue;
      il.Emit(OpCodes.Ldarg_1); il.Emit(OpCodes.Ldc_I4, n.Count); il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldfld, f); il.Emit(OpCodes.Stelem_R4);
      n.Add("u" + f.Name);
    }
    il.Emit(OpCodes.Ret); names = n.ToArray();
    return (LookReader)m.CreateDelegate(typeof(LookReader));
  }
  static string Embedded(string name) {
    using (Stream s = typeof(Renderer).Assembly.GetManifestResourceStream(name + ".frag"))
      if (s != null) using (StreamReader r = new StreamReader(s)) return r.ReadToEnd();
    return "";
  }
  /// Rebuilds shaders whose file changed. Returns a message to show, or null when nothing changed.
  public string CheckShaders() {
    string msg = null;
    for (int i = 0; i < Passes.Length; i++) {
      DateTime t = File.GetLastWriteTimeUtc(files[i]);
      if (t == stamps[i] || t.Year < 1700) continue; // unchanged or missing
      string src; try { src = File.ReadAllText(files[i]); } catch (IOException) { continue; } // editor still writing: next second
      stamps[i] = t; msg = (msg == null ? "" : msg + "\n") + Load(i, src, Passes[i] + ".frag");
    }
    return msg;
  }
  // ---- looks from shaders/themes -------------------------------------------------------------------------------
  string Head() {
    if (head != null) return head; System.Text.StringBuilder b = new System.Text.StringBuilder("uniform float "); for (int i = 0; i < lookNames.Length; i++) b.Append(i == 0 ? "" : ", ").Append(lookNames[i]);
    string f = Path.Combine(System.Windows.Forms.Application.StartupPath, "shaders\\theme_head.glsl"); return head = b.Append(";\n").Append(File.ReadAllText(f)).Append("\n#line 1\n").ToString();
  }
  Prog Compile(string vs, string fs, string label, ref string msg) {
    if (fs == null) return null; string err; int id = Gl.Build(vs, Head() + fs, out err);
    if (id == 0) { msg += label + ": " + err.Trim() + "\n"; Log.Write("shader error in " + label + ": " + err); return null; } return Locate(id);
  }
  // A look with its shaders built. With LoadAhead every look is built on another thread, so changing look in the middle of a song costs no frame.
  sealed class Built { public Theme Info; public DateTime Stamp; public string Msg = ""; public Prog Scene, Final, Sim, Points; }
  readonly Dictionary<string, Built> built = new Dictionary<string, Built>(); volatile bool ahead; volatile Theme wish; Built now; int nextCheck;
  Built Build(Theme t, DateTime stamp) {
    Built b = new Built(); b.Stamp = stamp; t = new Theme(t.Dir); t.Read(); b.Info = t; string k = t.Key + "/", pv = t.Text("points.vert");
    b.Scene = Compile(Vs, t.Text("scene.frag"), k + "scene.frag", ref b.Msg); b.Final = Compile(Vs, t.Text("final.frag") ?? File.ReadAllText(Path.Combine(System.Windows.Forms.Application.StartupPath, "shaders\\theme_final.frag")), k + "final.frag", ref b.Msg);
    if (t.SimW > 0) b.Sim = Compile(Vs, t.Text("sim.frag"), k + "sim.frag", ref b.Msg); if (t.Points > 0 && pv != null) b.Points = Compile(Head() + pv, t.Text("points.frag"), k + "points", ref b.Msg);
    if (b.Msg == "") Log.Write("look ok: " + t.Key); return b;
  }
  // The graphics card finishes building a shader at its first draw: that draw happens here, on the other thread, into a tiny picture.
  static void Warm(Prog p, Target t) { if (p == null) return; Gl.glBindFramebuffer(0x8D40, t.Fbo); Gl.glViewport(0, 0, t.W, t.H); Gl.glUseProgram(p.Id); Gl.glDrawArrays(4, 0, 3); }
  public bool Shows(Theme t) { return t == null ? theme == null : now != null && theme != null && theme.Key == t.Key; }
  public void LoadAhead(List<Theme> all) {
    ahead = true; System.Threading.Thread t = new System.Threading.Thread(delegate() {
      try {
        if (!Gl.MakeHelperCurrent()) { Log.Write("looks: no second context, building them when needed"); ahead = false; return; }
        Queue<Theme> todo = new Queue<Theme>(all); string bad = ""; Target warm = null; int vao = 0; Gl.glGenVertexArrays(1, ref vao); Gl.glBindVertexArray(vao);
        while (true) {
          Theme w = wish; if (w == null && todo.Count > 0) w = todo.Dequeue(); if (w == null) { System.Threading.Thread.Sleep(50); continue; }
          try {
            DateTime n = w.Newest(); Built b; lock (built) built.TryGetValue(w.Key, out b);
            if (b == null || b.Stamp != n) { b = Build(w, n); warm = warm ?? new Target(64, 36, true); if (b.Msg == "") foreach (Prog p in new Prog[] { b.Sim, b.Scene, b.Points, b.Final }) Warm(p, warm); Gl.glFinish(); lock (built) built[w.Key] = b; }
          } catch (Exception ex) { string m = w.Key + ": " + ex.Message; if (m != bad) Log.Write("looks: " + (bad = m)); System.Threading.Thread.Sleep(200); } // a file being saved, a folder that is gone
          if (wish == w) wish = null;
        }
      } catch (Exception ex) { Log.Write("looks: " + ex.Message); ahead = false; }
    }); t.IsBackground = true; t.Priority = System.Threading.ThreadPriority.BelowNormal; t.Start();
  }
  /// The look to draw, null for the foggy hall. A look that is still being built, or does not build, leaves the picture as it is. Files are looked at once a second, with LoadAhead on the other thread, so a slow disk never holds up the picture; returns a message when there is one.
  public string Use(Theme t) {
    if (t == null) { theme = null; now = null; return null; }
    if ((theme == t || broken == t) && unchecked(Environment.TickCount - nextCheck) < 0) return null; nextCheck = Environment.TickCount + 1000;
    try {
      Built b; lock (built) built.TryGetValue(t.Key, out b);
      if (ahead) { wish = t; if (b == null) { nextCheck = Environment.TickCount; return null; } }
      else { DateTime n = t.Newest(); if (b == null || b.Stamp != n) { b = Build(t, n); lock (built) built[t.Key] = b; } }
      if (b.Msg != "") { bool told = broken == t && b.Stamp == t.Stamp; broken = t; t.Stamp = b.Stamp; return told ? null : b.Msg; }
      if (now == b) { theme = t; broken = null; return null; }
      bool again = theme != null && theme.Key == t.Key; tScene = b.Scene; tFinal = b.Final; tSim = b.Sim; tPoints = b.Points; now = b; broken = null; theme = t;
      if (sim[0] != null) { sim[0].Free(); sim[1].Free(); sim[0] = sim[1] = null; } if (b.Info.SimW > 0) for (int i = 0; i < 2; i++) sim[i] = new Target(b.Info.SimW, b.Info.SimH, true, 0x8814);
      return again ? t.Name + " reloaded" : null;
    } catch (Exception ex) { Log.Write("look " + t.Key + ": " + ex.Message); return null; }
  }
  void RenderTheme(Look o) {
    Cam.Step(o, dt, now.Info.Views); readLook(o, look); Spec.Bind();
    if (tSim != null) { Draw(tSim, sim[1 - simCur].Fbo, sim[0].W, sim[0].H, null, sim[simCur], 0, 0, 0, 3, 4); simCur = 1 - simCur; }
    Target to = trail[1 - cur]; if (sim[0] != null) { Gl.glActiveTexture(0x84C2); Gl.glBindTexture(0x0DE1, sim[simCur].Tex); Gl.glActiveTexture(0x84C0); }
    Draw(tScene, to.Fbo, to.W, to.H, null, trail[cur], 0, 0, 0, 3, 4);
    if (tPoints != null) { Gl.glEnable(0x0BE2); Gl.glEnable(0x8642); Gl.glBlendFunc(1, 1); Draw(tPoints, to.Fbo, to.W, to.H, null, trail[cur], 0, 0, 0, now.Info.Points, now.Info.Mode); Gl.glDisable(0x0BE2); }
    cur = 1 - cur;
  }
  Prog Locate(int id) {
    Prog p = new Prog(); p.Id = id; p.Look = new int[lookNames.Length];
    for (int k = 0; k < lookNames.Length; k++) p.Look[k] = Gl.glGetUniformLocation(id, lookNames[k]);
    p.Res = Gl.glGetUniformLocation(id, "uRes"); p.Tex = Gl.glGetUniformLocation(id, "uTex"); p.Prev = Gl.glGetUniformLocation(id, "uPrev");
    p.Bloom = Gl.glGetUniformLocation(id, "uBloom"); p.Texel = Gl.glGetUniformLocation(id, "uTexel"); p.Dir = Gl.glGetUniformLocation(id, "uDir"); p.Dt = Gl.glGetUniformLocation(id, "uDt");
    p.Sim = Gl.glGetUniformLocation(id, "uSim"); p.Spec = Gl.glGetUniformLocation(id, "uSpec"); p.Wave = Gl.glGetUniformLocation(id, "uWave"); p.Row = Gl.glGetUniformLocation(id, "uSpecRow"); p.Shaft = Gl.glGetUniformLocation(id, "uShaft"); return p;
  }
  string Load(int i, string src, string label) {
    string err = "file is missing or empty"; int id = src.Trim() == "" ? 0 : Gl.Build(Vs, src, out err); // NVIDIA links an empty shader without complaint
    if (id == 0) { Log.Write("shader error in " + label + ": " + err); return label + ": " + err.Trim(); }
    Prog p = Locate(id);
    if (progs[i] != null) Gl.glDeleteProgram(progs[i].Id);
    progs[i] = p; Log.Write("shader ok: " + label); return label + " reloaded";
  }
  public static int NewTexture(int w, int h, int ifmt, int type, IntPtr data, int filter) {
    int t = 0; Gl.glGenTextures(1, ref t); Gl.glBindTexture(0x0DE1, t);
    Gl.glTexImage2D(0x0DE1, 0, ifmt, w, h, 0, 0x80E1, type, data);
    Gl.glTexParameteri(0x0DE1, 0x2801, filter); Gl.glTexParameteri(0x0DE1, 0x2800, filter);
    Gl.glTexParameteri(0x0DE1, 0x2802, 0x812F); Gl.glTexParameteri(0x0DE1, 0x2803, 0x812F);
    return t;
  }
  public void SetSize(int w, int h) {
    if (scene != null && scene.W == w && scene.H == h) return;
    if (scene != null) { scene.Free(); shaft[0].Free(); shaft[1].Free(); trail[0].Free(); trail[1].Free(); for (int i = 0; i < 6; i++) bloom[i].Free(); }
    scene = new Target(w, h, true); for (int i = 0; i < 2; i++) shaft[i] = new Target(w / 2, h / 2, true); trail[0] = new Target(w, h, true); trail[1] = new Target(w, h, true);
    for (int i = 0; i < 6; i++) bloom[i] = new Target(w >> (i / 2 + 1), h >> (i / 2 + 1), true);
  }
  void Draw(int pass, int fbo, int w, int h, Target src, Target second, float dx, float dy) { Draw(progs[pass], fbo, w, h, src, second, dx, dy, 0, 3, 4); }
  void Draw(Prog p, int fbo, int w, int h, Target src, Target second, float dx, float dy, int first, int count, int mode) {
    if (p == null) return;
    Gl.glBindFramebuffer(0x8D40, fbo); Gl.glViewport(0, 0, w, h); Gl.glUseProgram(p.Id);
    for (int i = 0; i < look.Length; i++) if (p.Look[i] >= 0) Gl.glUniform1f(p.Look[i], look[i]);
    if (p.Res >= 0) Gl.glUniform2f(p.Res, w, h);
    if (p.Dt >= 0) Gl.glUniform1f(p.Dt, dt);
    if (p.Dir >= 0) Gl.glUniform2f(p.Dir, dx, dy);
    if (src != null) {
      if (p.Texel >= 0) Gl.glUniform2f(p.Texel, 1f / src.W, 1f / src.H);
      Gl.glActiveTexture(0x84C0); Gl.glBindTexture(0x0DE1, src.Tex); if (p.Tex >= 0) Gl.glUniform1i(p.Tex, 0);
    }
    if (second != null) {
      Gl.glActiveTexture(0x84C1); Gl.glBindTexture(0x0DE1, second.Tex);
      if (p.Prev >= 0) Gl.glUniform1i(p.Prev, 1); if (p.Bloom >= 0) Gl.glUniform1i(p.Bloom, 1);
      Gl.glActiveTexture(0x84C0);
    }
    if (p.Sim >= 0) Gl.glUniform1i(p.Sim, p == tSim ? 1 : 2); if (p.Shaft >= 0) Gl.glUniform1i(p.Shaft, 2); if (p.Spec >= 0) Gl.glUniform1i(p.Spec, 3); if (p.Wave >= 0) Gl.glUniform1i(p.Wave, 4); if (p.Row >= 0) Gl.glUniform1f(p.Row, Spec.Row);
    Gl.glDrawArrays(mode, first, count);
  }
  void Draw(int pass, Target dst, Target src, Target second, float dx, float dy) { Draw(pass, dst.Fbo, dst.W, dst.H, src, second, dx, dy); }

  public void BeginFrame() {
    int v = 0;
    if (pending[qi]) {
      Gl.glGetQueryObjectiv(queries[qi], 0x8867, ref v);
      if (v != 0) { Gl.glGetQueryObjectiv(queries[qi], 0x8866, ref v); if (v != int.MaxValue) GpuMs = v * 1e-6f; }
    }
    Gl.glBeginQuery(0x88BF, queries[qi]); pending[qi] = true;
  }
  public void EndFrame() { Gl.glEndQuery(0x88BF); qi = (qi + 1) & 3; }

  /// Scene and feedback trail at the working resolution.
  public void RenderScene(Look o, float seconds) {
    dt = seconds; if (theme != null) { RenderTheme(o); return; }
    readLook(o, look);
    int view = o.Cut > 2.5f ? Spots : o.Cut > 1.5f ? Decks : o.Cut > 0.5f ? Crowd : Scene; if (progs[view] == null) view = Scene;   // which camera angle
    Draw(view, scene, null, null, 0, 0);
    Draw(Trail, trail[1 - cur], scene, trail[cur], 0, 0); cur = 1 - cur;
  }
  /// Bloom chain, then the grade at native size into fbo (0 = the window).
  public void RenderFinal(int fbo, int w, int h) {
    Target s = trail[cur];
    for (int i = 0; i < 6; i += 2) {
      Draw(Down, bloom[i], s, null, 0, 0); Draw(Blur, bloom[i + 1], bloom[i], null, 1, 0); Draw(Blur, bloom[i], bloom[i + 1], null, 0, 1); s = bloom[i];
    }
    if (theme != null) { Spec.Bind(); if (sim[0] != null) { Gl.glActiveTexture(0x84C2); Gl.glBindTexture(0x0DE1, sim[simCur].Tex); Gl.glActiveTexture(0x84C0); } Draw(tFinal, fbo, w, h, trail[cur], s, 0, 0, 0, 3, 4); return; }
    // Half size: from every pixel towards the stage lamp through the picture. People in the way are dark, so they cut the light.
    Draw(Shaft, shaft[0], trail[cur], null, 0, 0); Draw(Blur, shaft[1], shaft[0], null, 1, 0); Draw(Blur, shaft[0], shaft[1], null, 0, 1);
    Gl.glActiveTexture(0x84C2); Gl.glBindTexture(0x0DE1, shaft[0].Tex); Gl.glActiveTexture(0x84C0);
    Draw(Final, fbo, w, h, trail[cur], s, 0, 0);
  }
  public void Black(int w, int h) { Plain(w, h, 0); }
  public void Plain(int w, int h, float grey) { Gl.glBindFramebuffer(0x8D40, 0); Gl.glViewport(0, 0, w, h); Gl.glClearColor(grey, grey, grey, 1); Gl.glClear(0x4000); }
  public int OverlayFbo;   // where overlays are drawn: the window, or a picture in the --panels test
  /// Blends the overlay texture 1:1 into the window, x and y from the bottom left.
  public void DrawOverlay(int tex, int x, int y, int w, int h) {
    Prog p = progs[Over]; if (p == null) return;
    Gl.glBindFramebuffer(0x8D40, OverlayFbo); Gl.glViewport(x, y, w, h); Gl.glUseProgram(p.Id);
    Gl.glActiveTexture(0x84C0); Gl.glBindTexture(0x0DE1, tex); Gl.glUniform1i(p.Tex, 0);
    Gl.glEnable(0x0BE2); Gl.glBlendFunc(1, 0x0303); Gl.glDrawArrays(4, 0, 3); Gl.glDisable(0x0BE2);
  }
  public static void SavePng(Target t, string path) {
    Gl.glBindFramebuffer(0x8D40, t.Fbo);
    using (Bitmap b = new Bitmap(t.W, t.H, PixelFormat.Format32bppRgb)) {
      BitmapData d = b.LockBits(new Rectangle(0, 0, t.W, t.H), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
      Gl.glReadPixels(0, 0, t.W, t.H, 0x80E1, 0x1401, d.Scan0); b.UnlockBits(d);
      b.RotateFlip(RotateFlipType.RotateNoneFlipY); b.Save(path, ImageFormat.Png);
    }
  }
}

/// The main settings in use: one tiny, faint line in the bottom right corner, for whoever looks for it. Redrawn only when one changes.
/// A key that changes something says so here too, in the same small letters, a little brighter for two seconds.
/// No background and no messages: what goes wrong is told in the main window, and in the log.
public sealed class Corner {
  int px, w, h, tex; int[] pixels; GCHandle pin; Bitmap bmp; Graphics g; string shown = ""; long nextDraw;
  volatile string msg = ""; long msgUntil;
  public static readonly Brush Faint = new SolidBrush(Color.FromArgb(80, 255, 255, 255)), Brighter = new SolidBrush(Color.FromArgb(170, 255, 255, 255));
  public void Say(string s, int ms) { msgUntil = (Environment.TickCount & 0x7fffffff) + ms; msg = s.Replace('\n', ' '); nextDraw = 0; }
  public void Render(Renderer r, int winW, int winH, ref AudioFrame a, Settings s, Stats st, bool black) {
    int p = Math.Max(9, winH / 108); if (p != px) Alloc(p);
    long t = Environment.TickCount & 0x7fffffff; bool say = t < msgUntil;
    string now = say ? msg : (black ? "blackout  \u00b7  " : "") + (s.Mic ? "mic  \u00b7  " : "") + (st.Look == "" ? "" : st.Look + "  \u00b7  ") + (st.Feel == "" ? "party" : st.Feel) + (a.Silent || a.Bpm <= 0 ? "" : "  \u00b7  " + a.Bpm.ToString("0") + " BPM") + "  \u00b7  brightness " + s.Intensity.ToString("0.0") + "  \u00b7  hue " + st.Hue + "  \u00b7  shake " + s.Shake + "  \u00b7  delay " + st.DelayMs + " ms";
    if (now != shown && (t >= nextDraw || t < nextDraw - 1000)) {
      shown = now; nextDraw = t + 250; g.Clear(Color.Transparent);
      Ui.WriteRight(g, now, Cut.Text, p, say ? Brighter : Faint, w - p * 0.7f, p); g.Flush(); Gl.glActiveTexture(0x84C0); Gl.glBindTexture(0x0DE1, tex); Gl.glTexSubImage2D(0x0DE1, 0, 0, 0, w, h, 0x80E1, 0x1401, pin.AddrOfPinnedObject());
    }
    r.DrawOverlay(tex, winW - w, 0, w, h);
  }
  void Alloc(int p) {
    if (bmp != null) { g.Dispose(); bmp.Dispose(); pin.Free(); Gl.glDeleteTextures(1, ref tex); }
    px = p; w = p * 72; h = p * 2; pixels = new int[w * h]; pin = GCHandle.Alloc(pixels, GCHandleType.Pinned);
    bmp = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, pin.AddrOfPinnedObject());
    g = Graphics.FromImage(bmp); Ui.Begin(g);
    tex = Renderer.NewTexture(w, h, 0x8058, 0x1401, pin.AddrOfPinnedObject(), 0x2600); shown = "";
  }
}

/// The shortcut window (H), the tiny "H  shortcuts" line at the start and the list of looks (K). Drawn with GDI+ at most 8 times a second and only while one of them shows.
public sealed class Overlay {
  // A small table in the corner, one row per key. First what is reached for during a show, then drop-downs for the rest, all closed.
  static readonly string[] Show = {   // key, what it does
    "Space", "Drop now",  "B", "Blackout",  "T", "Next look",  "M", "Party / mellow / follow",
    "D", "Sound source",  "I", "Listen with microphone",  "F  1  2  3", "Full screen / pick screen",  "R", "Reset everything",
    "P", "Play / stop speakers",  "-  +", "Speaker volume",  "N", "Sync speakers" };
  static readonly string[] Sections = { "Light and colour", "Looks", "Lights early or late?", "Picture jerky?", "Mouse and window", "Speakers: sound", "Speakers: window", "Something wrong?" };
  static readonly string[][] Rows = {   // the keys in each drop-down; a row without a key is a note
    new string[] { "Up Down", "Brightness", "Left Right", "Flashes a second", "C", "Colour strength", "U", "Colour tint", "G", "More fog, then clear", "S", "Camera shake" },
    new string[] { "K", "Pick from a list", "Shift+T", "Previous look", "V", "Next view", "L", "Like this look", "A", "Change by themselves" },
    new string[] { ",", "Lights earlier", ".", "Lights later", "Y", "Sync test: click and flash" },
    new string[] { "Q", "Quality", "", "Lower it if the picture stutters" },
    new string[] { "Right-click", "Menu", "Double-click", "Full screen", "Esc", "Leave full screen", "Alt+F4", "Quit", "", "Keys do nothing? Click the picture once" },
    new string[] { "E", "Auto EQ", "O", "Limiter on / off" },
    new string[] { "W", "Show speakers window" },
    new string[0] };
  const int Wrong = 7;      // the last drop-down, which shows live readings
  const int Idle = 30000;   // the shortcut window closes by itself after this long without a key or the mouse
  public volatile bool Visible; public volatile int Section = -1;   // the drop-down that is open, -1 = none
  volatile int hover = -1; volatile Rectangle[] hit;   // in window pixels from the top left: the window, then the name of each drop-down
  long hideAt, menuUntil, tipUntil, nextDraw; string shown = "";
  int w, h, tex; float k; int[] pixels; GCHandle pin; Bitmap bmp; Graphics g;
  static long Now { get { return Environment.TickCount & 0x7fffffff; } }

  public void Tip(int ms) { tipUntil = Now + ms; nextDraw = 0; }
  public void Toggle() { bool open = !Visible; Close(); if (open) { Section = -1; hover = -1; hit = null; Touch(); Visible = true; } }
  public void Close() { Visible = false; Menu = null; tipUntil = 0; nextDraw = 0; }
  public void Touch() { hideAt = Now + Idle; }
  /// Tab: the next drop-down, one at a time, and after the last one all closed again.
  public void Step(int by) { int n = Sections.Length + 1; Section = (Section + 1 + by + n) % n - 1; nextDraw = 0; }
  int Under(Point p) { Rectangle[] r = hit; if (Visible && r != null) for (int i = 1; i < r.Length; i++) if (r[i].Contains(p)) return i - 1; return -1; }
  public void Move(Point p) { if (!Visible) return; Touch(); int n = Under(p); if (n != hover) { hover = n; nextDraw = 0; } }
  /// True when the click was on the shortcut window.
  public bool Click(Point p) {
    Rectangle[] r = hit; if (!Visible || r == null || !r[0].Contains(p)) return false;
    Touch(); int n = Under(p); if (n >= 0) { Section = Section == n ? -1 : n; nextDraw = 0; } return true;
  }
  /// The list of looks: one letter each, picked with the next key. null closes it.
  public volatile string[] Menu; public void List(string[] lines) { Close(); Menu = lines; menuUntil = Now + 15000; }

  public void Render(Renderer r, int winW, int winH, ref AudioFrame a, Settings s, Stats st) {
    long now = Now; if (Visible && now > hideAt) Visible = false;
    string[] menu = Menu; if (menu != null && now > menuUntil) menu = Menu = null; bool open = Visible && menu == null, tip = !open && menu == null && now < tipUntil; if (!open && !tip && menu == null) return;
    float u = Math.Max(0.1f, Math.Min(winW / 1920f, winH / 1080f));   // everything is measured on a 1920 x 1080 screen and scaled to the window
    int ww = Math.Max(1, (int)(900 * u)), hh = Math.Max(1, (int)(820 * u)), px = Math.Max(9, winH / 108); if (ww != w || hh != h || u != k) Alloc(ww, hh, u);
    int side = tip ? 0 : menu != null ? (winW - w) / 2 : (int)(20 * u), low = tip ? 0 : menu != null ? (winH - h) / 2 : (int)(20 * u);   // the list of looks in the middle, the rest in the bottom left corner
    if (now >= nextDraw || now < nextDraw - 1000) {
      // Drawing takes a few milliseconds from the picture, so only when something in it has changed. The meters under "Something wrong?" always do.
      bool force = nextDraw == 0; nextDraw = now + 125;
      string see = menu != null ? "list" : tip ? "tip" : Section + " " + hover + " " + winH + " " + s.Intensity + " " + s.StrobeMaxHz + " " + s.ColorBoost + " " + s.ShakeAmt + " " + s.LookChange + " " + s.Mic + " " + st.Hue + " " + st.DelayMs + " " + st.Quality + " " + st.Error + " " + st.Look + " " + st.Feel + " " + st.SpeakerPlay + st.SpeakerVolume + st.SpeakerLimiter + (Section == Wrong ? " " + now : "");
      if (force || see != shown) {
        shown = see; g.Clear(Color.Transparent);
        if (menu != null) DrawList(menu);
        else if (tip) Ui.Write(g, "H  shortcuts", Cut.Text, px, Corner.Faint, px * 0.7f, h - px);
        else {
          Rectangle[] at = DrawKeys(ref a, s, st); for (int i = 0; i < at.Length; i++) at[i].Offset(side, winH - low - h); hit = at;
        }
        g.Flush();
        Gl.glActiveTexture(0x84C0); Gl.glBindTexture(0x0DE1, tex); Gl.glTexSubImage2D(0x0DE1, 0, 0, 0, w, h, 0x80E1, 0x1401, pin.AddrOfPinnedObject());
      }
    }
    r.DrawOverlay(tex, side, low, w, h);
  }
  void DrawList(string[] menu) {
    int half = (menu.Length + 1) / 2; float row = Math.Min(38 * k, h / (half + 2f)), tall = row * (half + 2f), wide = Math.Min(w, 900 * k), x = (w - wide) / 2, top = (h - tall) / 2;
    g.FillRectangle(Ui.Black, x, top, wide, tall); Ui.Write(g, "Press the letter of a look", Cut.Bold, F(28), Ui.White, x + 24 * k, top + row * 0.8f);
    for (int i = 0; i < menu.Length; i++) {   // "A   Name", and "   (now)" after the one that is on
      float left = x + (i < half ? 0 : wide / 2), y = top + row * (2 + i % half); bool now = menu[i].EndsWith("(now)"); Brush ink = now ? Ui.Black : Ui.White;
      if (now) g.FillRectangle(Ui.Paper, left, y - row / 2, wide / 2, row);
      Ui.Write(g, menu[i].Substring(0, 1), Cut.Normal, F(24), ink, left + 24 * k, y); Fit(menu[i].Substring(4), now ? Cut.Normal : Cut.Text, 22, ink, left + 62 * k, y, wide / 2 - 74 * k);
    }
  }
  // Three columns, ruled like a table: the key, what it does, how it is set now. It grows upwards when a drop-down opens.
  const float Wide = 430, Col1 = 112, Col2 = 326, Line = 27;
  Rectangle[] DrawKeys(ref AudioFrame a, Settings s, Stats st) {
    Rectangle[] at = new Rectangle[Sections.Length + 1]; int open = Section; bool warn = st.Error != "";
    int n = 2 + Show.Length / 2 + Sections.Length + (open < 0 ? 0 : open == Wrong ? 5 : Rows[open].Length / 2) + (warn ? 3 : 0);
    float row = Line * k, wide = Wide * k, tall = n * row, y = h - tall;
    at[0] = new Rectangle(0, (int)y, (int)wide, (int)tall); g.FillRectangle(Ui.Black, 0, y, wide, tall);
    Row("Key", "What it does", "Now", Ui.Grey, ref y);
    for (int i = 0; i < Show.Length; i += 2) Row(Show[i], Show[i + 1], i == 4 ? (st.Look == "" ? "Foggy hall" : st.Look) : i == 6 ? (st.Feel == "" ? "party" : st.Feel) : i == 10 ? (s.Mic ? "on" : "off") : i == 16 ? st.SpeakerPlay : i == 18 ? st.SpeakerVolume : "", Ui.White, ref y);
    for (int i = 0; i < Sections.Length; i++) {
      at[i + 1] = new Rectangle(0, (int)y, (int)wide, (int)row);
      bool lit = open == i || hover == i; Brush ink = lit ? Ui.Black : Ui.White; if (lit) g.FillRectangle(hover == i ? Ui.White : Ui.Paper, 0, y, wide, row);
      Arrow(g, ink, 18 * k, y + row / 2, 5 * k, open == i ? 1 : 0);
      Fit(Sections[i], Cut.Bold, 16, ink, 32 * k, y + row / 2, wide - 36 * k); y += row; Rule(y);
      if (open != i) continue;
      if (i == Wrong) Readings(ref a, st, ref y);
      else for (int j = 0; j < Rows[i].Length; j += 2) Row(Rows[i][j], Rows[i][j + 1], Setting(i, j / 2, s, st), Ui.White, ref y);
    }
    if (warn) {
      List<string> l = Ui.Wrap(st.Error, Cut.Bold, F(16), wide - 20 * k, 3); g.FillRectangle(Ui.White, 0, y, wide, 3 * row);
      for (int i = 0; i < l.Count; i++) Ui.Write(g, l[i], Cut.Bold, F(16), Ui.Black, 10 * k, y + (1.5f * Line + (i - (l.Count - 1) / 2f) * 21) * k); y += 3 * row;
    }
    Fit("H closes    \u00b7    click or Tab opens a line", Cut.Text, 15, Ui.Grey, 10 * k, y + row / 2, wide - 20 * k);
    return at;
  }
  /// The small triangle: 0 to the side, 1 down, -1 up.
  public static void Arrow(Graphics g, Brush b, float x, float y, float d, int way) {
    g.FillPolygon(b, way == 0 ? new PointF[] { new PointF(x - d / 2, y - d), new PointF(x - d / 2, y + d), new PointF(x + d * 0.7f, y) } : new PointF[] { new PointF(x - d, y - way * d / 2), new PointF(x + d, y - way * d / 2), new PointF(x, y + way * d * 0.7f) });
  }
  static string Setting(int section, int row, Settings s, Stats st) {
    if (section == 0) return row == 0 ? s.Intensity.ToString("0.0") : row == 1 ? (s.StrobeMaxHz < 0.5f ? "off" : s.StrobeMaxHz.ToString("0")) : row == 2 ? s.ColorBoost.ToString("0.0") : row == 3 ? st.Hue : row == 5 ? s.Shake : "";
    if (section == 1) return row == 4 ? (s.LookChange ? "on" : "off") : "";
    if (section == 2) return row == 0 ? st.DelayMs + " ms" : "";
    if (section == 5) return row == 1 ? st.SpeakerLimiter : "";
    return section == 3 && row == 0 ? st.Quality : "";
  }
  void Rule(float y) { g.FillRectangle(Ui.Rule, 0, y - 1, Wide * k, 1); }
  void Row(string key, string what, string now, Brush ink, ref float y) {
    float row = Line * k, middle = y + row / 2;
    if (key == "") Fit(what, Cut.Text, 16, Ui.Grey, 10 * k, middle, (Wide - 20) * k);
    else {
      bool on = now == "on" || now == "playing"; if (on) g.FillRectangle(Ui.Paper, Col2 * k, y, (Wide - Col2) * k, row);
      Fit(key, ink == Ui.Grey ? Cut.Text : Cut.Bold, 16, ink, 10 * k, middle, (Col1 - 12) * k); Fit(what, Cut.Text, 16, ink, (Col1 + 8) * k, middle, (Col2 - Col1 - 10) * k); Fit(now, on ? Cut.Bold : Cut.Text, 16, on ? Ui.Black : ink, (Col2 + 8) * k, middle, (Wide - Col2 - 10) * k);
      g.FillRectangle(Ui.Rule, Col1 * k, y, 1, row); g.FillRectangle(Ui.Rule, Col2 * k, y, 1, row);
    }
    y += row; Rule(y);
  }
  void Readings(ref AudioFrame a, Stats st, ref float y) {
    float t = Line * k / 2, x = 10 * k, wide = (Wide - 20) * k, row = Line * k;
    Fit("Hearing: " + (st.Device == "" ? "nothing" : st.Device), Cut.Text, 16, Ui.White, x, y + t, wide); y += row; Rule(y);
    Fit((a.Bpm > 0 ? a.Bpm.ToString("0.0") : "--") + " BPM" + (st.Beat != "" ? " (" + st.Beat + ")" : "") + "    " + State(ref a), Cut.Text, 16, Ui.White, x, y + t, wide); y += row; Rule(y);
    Fit((st.Feel != "" ? st.Feel + ", gentle " + (100 * st.Gentle).ToString("0") + " %" : "") + (st.Extra != "" ? "    " + st.Extra : ""), Cut.Text, 16, Ui.White, x, y + t, wide); y += row; Rule(y);
    Meter("Sub", a.Sub, x, y + t); Meter("Mid", a.Mid, x + wide / 3, y + t); Meter("High", a.High, x + wide * 2 / 3, y + t); y += row; Rule(y);
    Fit(st.Fps.ToString("0") + " fps    cpu " + st.CpuMs.ToString("0.0") + " ms    gpu " + st.GpuMs.ToString("0.0") + " ms", Cut.Text, 16, Ui.White, x, y + t, wide); y += row; Rule(y);
  }
  void Fit(string s, Cut cut, float size, Brush b, float x, float middle, float wide) { Ui.Write(g, Ui.Trim(s, cut, F(size), wide), cut, F(size), b, x, middle); }
  void Meter(string name, float v, float x, float middle) {
    Ui.Write(g, name, Cut.Text, F(16), Ui.White, x, middle); x += 44 * k; float bw = 74 * k, tall = Math.Max(2, 10 * k);
    g.FillRectangle(Ui.Rule, x, middle - tall / 2, bw, tall); g.FillRectangle(Ui.Red, x, middle - tall / 2, bw * Math.Max(0, Math.Min(1, v)), tall);
  }
  static string State(ref AudioFrame a) {
    return a.Silent ? "silence" : a.DropAge < 8 ? "DROP" : a.BuildUp > 0.35f ? "build-up" : a.Breakdown ? "breakdown" : a.Energy > 0.4f ? "groove" : "calm";
  }
  void Alloc(int width, int height, float u) {
    if (bmp != null) { g.Dispose(); bmp.Dispose(); pin.Free(); Gl.glDeleteTextures(1, ref tex); }
    w = width; h = height; k = u; pixels = new int[w * h]; pin = GCHandle.Alloc(pixels, GCHandleType.Pinned);
    bmp = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, pin.AddrOfPinnedObject());
    g = Graphics.FromImage(bmp); Ui.Begin(g);
    tex = Renderer.NewTexture(w, h, 0x8058, 0x1401, pin.AddrOfPinnedObject(), 0x2600); nextDraw = 0;
  }
  float F(float size) { return Math.Max(8, size * k); }
}
}
