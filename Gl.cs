using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
namespace RaveScreen {
[SuppressUnmanagedCodeSecurity]
public static class Gl {
  const string G = "opengl32.dll";
  // GL 1.1 is exported by opengl32.dll
  [DllImport(G)] public static extern void glClear(int mask);
  [DllImport(G)] public static extern void glClearColor(float r, float g, float b, float a);
  [DllImport(G)] public static extern void glViewport(int x, int y, int w, int h);
  [DllImport(G)] public static extern void glEnable(int cap);
  [DllImport(G)] public static extern void glDisable(int cap);
  [DllImport(G)] public static extern void glBlendFunc(int s, int d);
  [DllImport(G)] public static extern void glDrawArrays(int mode, int first, int count);
  [DllImport(G)] public static extern void glGenTextures(int n, ref int id);
  [DllImport(G)] public static extern void glDeleteTextures(int n, ref int id);
  [DllImport(G)] public static extern void glBindTexture(int target, int id);
  [DllImport(G)] public static extern void glTexParameteri(int target, int name, int v);
  [DllImport(G)] public static extern void glTexImage2D(int target, int level, int ifmt, int w, int h, int border, int fmt, int type, IntPtr data);
  [DllImport(G)] public static extern void glTexSubImage2D(int target, int level, int x, int y, int w, int h, int fmt, int type, IntPtr data);
  [DllImport(G)] public static extern void glReadPixels(int x, int y, int w, int h, int fmt, int type, IntPtr data);
  [DllImport(G)] static extern IntPtr glGetString(int name);
  [DllImport(G)] public static extern int glGetError();
  [DllImport(G)] public static extern void glFinish();
  [DllImport(G)] static extern IntPtr wglCreateContext(IntPtr dc);
  [DllImport(G)] static extern int wglDeleteContext(IntPtr rc);
  [DllImport(G)] static extern int wglMakeCurrent(IntPtr dc, IntPtr rc);
  [DllImport(G, CharSet = CharSet.Ansi)] static extern IntPtr wglGetProcAddress(string name);
  [DllImport("gdi32.dll")] static extern int ChoosePixelFormat(IntPtr dc, byte[] pfd);
  [DllImport("gdi32.dll", SetLastError = true)] static extern int SetPixelFormat(IntPtr dc, int fmt, byte[] pfd);
  [DllImport("gdi32.dll")] static extern int SwapBuffers(IntPtr dc);
  [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hwnd);
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr LoadLibraryW(string name);

  // everything newer: the field name is the entry point name
  public delegate int FnI(); public delegate int FnII(int a); public delegate void FnV(int a); public delegate void FnVii(int a, int b);
  public delegate void FnVif(int a, float x); public delegate void FnViff(int a, float x, float y);
  public delegate void FnGen(int n, ref int id); public delegate void FnGet(int id, int name, ref int v);
  public delegate void FnFbTex(int target, int att, int texTarget, int tex, int level);
  [UnmanagedFunctionPointer(CallingConvention.StdCall, CharSet = CharSet.Ansi)] public delegate void FnSrc(int sh, int n, [MarshalAs(UnmanagedType.LPArray, ArraySubType = UnmanagedType.LPStr)] string[] src, int[] len);
  [UnmanagedFunctionPointer(CallingConvention.StdCall, CharSet = CharSet.Ansi)] public delegate void FnLog(int id, int max, ref int len, StringBuilder sb);
  [UnmanagedFunctionPointer(CallingConvention.StdCall, CharSet = CharSet.Ansi)] public delegate int FnLoc(int prog, [MarshalAs(UnmanagedType.LPStr)] string name);
  public delegate IntPtr FnCtx(IntPtr dc, IntPtr share, int[] attribs);
#pragma warning disable 0649
  public static FnI glCreateProgram; public static FnII glCreateShader, glCheckFramebufferStatus;
  public static FnV glCompileShader, glLinkProgram, glUseProgram, glActiveTexture, glDeleteShader, glDeleteProgram, glBindVertexArray, glEndQuery;
  public static FnVii glAttachShader, glBindFramebuffer, glUniform1i, glBeginQuery;
  public static FnVif glUniform1f; public static FnViff glUniform2f;
  public static FnGen glGenFramebuffers, glDeleteFramebuffers, glGenVertexArrays, glGenQueries;
  public static FnGet glGetShaderiv, glGetProgramiv, glGetQueryObjectiv;
  public static FnFbTex glFramebufferTexture2D; public static FnSrc glShaderSource;
  public static FnLog glGetShaderInfoLog, glGetProgramInfoLog; public static FnLoc glGetUniformLocation;
  public static FnCtx wglCreateContextAttribsARB; public static FnII wglSwapIntervalEXT;
#pragma warning restore 0649

  static IntPtr dc, rc, helper;
  /// Creates a 3.3 core context on the window and leaves it current on the calling thread.
  public static void Create(IntPtr hwnd) {
    LoadLibraryW("nvapi64.dll"); // on NVIDIA Optimus laptops this wakes the discrete GPU; harmless elsewhere
    LoadLibraryW(G);
    dc = GetDC(hwnd);
    byte[] pfd = new byte[40]; pfd[0] = 40; pfd[2] = 1; pfd[4] = 0x25; pfd[9] = 32; // window | opengl | double buffer, RGBA, no depth
    int fmt = ChoosePixelFormat(dc, pfd);
    if (fmt == 0 || SetPixelFormat(dc, fmt, pfd) == 0) throw new Exception("No OpenGL pixel format (error " + Marshal.GetLastWin32Error() + ")");
    IntPtr old = wglCreateContext(dc);
    if (old == IntPtr.Zero || wglMakeCurrent(dc, old) == 0) throw new Exception("Could not create an OpenGL context");
    string missing = "";
    foreach (FieldInfo f in typeof(Gl).GetFields(BindingFlags.Static | BindingFlags.Public)) {
      if (!typeof(Delegate).IsAssignableFrom(f.FieldType)) continue;
      IntPtr p = wglGetProcAddress(f.Name); long v = p.ToInt64();
      if (v >= -1 && v <= 3) { if (f.Name != "wglSwapIntervalEXT") missing += " " + f.Name; }
      else f.SetValue(null, Marshal.GetDelegateForFunctionPointer(p, f.FieldType));
    }
    if (missing != "") throw new Exception("OpenGL 3.3 is not available on " + Str(0x1F01) + ". Missing:" + missing);
    rc = wglCreateContextAttribsARB(dc, IntPtr.Zero, new int[] { 0x2091, 3, 0x2092, 3, 0x9126, 1, 0 });
    if (rc == IntPtr.Zero) throw new Exception("Could not create an OpenGL 3.3 core context on " + Str(0x1F01));
    helper = wglCreateContextAttribsARB(dc, rc, new int[] { 0x2091, 3, 0x2092, 3, 0x9126, 1, 0 });
    MakeCurrent(true); wglDeleteContext(old);
  }
  /// A second context that shares its shaders with the first, for building looks on another thread. False when the driver has none to give.
  public static bool MakeHelperCurrent() { return helper != IntPtr.Zero && wglMakeCurrent(dc, helper) != 0; }
  public static void MakeCurrent(bool on) { if (wglMakeCurrent(on ? dc : IntPtr.Zero, on ? rc : IntPtr.Zero) == 0 && on) throw new Exception("wglMakeCurrent failed"); }
  public static void Swap() { SwapBuffers(dc); }
  public static bool SwapInterval(int n) { return wglSwapIntervalEXT != null && wglSwapIntervalEXT(n) != 0; }
  public static string Str(int name) { return Marshal.PtrToStringAnsi(glGetString(name)) ?? "?"; }

  /// Returns 0 and fills error when the program does not build.
  public static int Build(string vs, string fs, out string error) {
    int prog = glCreateProgram(), ok = 0, len = 0; StringBuilder sb = new StringBuilder(4096); error = null;
    for (int i = 0; i < 2; i++) {
      int s = glCreateShader(i == 0 ? 0x8B31 : 0x8B30);
      glShaderSource(s, 1, new string[] { "#version 330 core\n#line 1\n" + (i == 0 ? vs : fs) }, null);
      glCompileShader(s); glGetShaderiv(s, 0x8B81, ref ok);
      if (ok == 0) { glGetShaderInfoLog(s, sb.Capacity, ref len, sb); error = sb.ToString(); glDeleteShader(s); glDeleteProgram(prog); return 0; }
      glAttachShader(prog, s); glDeleteShader(s);
    }
    glLinkProgram(prog); glGetProgramiv(prog, 0x8B82, ref ok);
    if (ok == 0) { glGetProgramInfoLog(prog, sb.Capacity, ref len, sb); error = sb.ToString(); glDeleteProgram(prog); return 0; }
    return prog;
  }
}
}
