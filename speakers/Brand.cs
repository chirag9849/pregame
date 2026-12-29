// The look that both programs share: three colours, one typeface in nine cuts, and how text is drawn with it.
// Red: how loud, nothing else. White: something is on, or he must act. Black: the rest.
// It uses nothing else of this project, and is for one thread at a time.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace RaveSpeakers
{
    // The folder of both programs, in AppData and for the equalizer inside Windows. Inside.ps1 and RaveEq.cpp name it too.
    static class Place
    {
        public const string Name = "Pregame", OldSpeakers = "RaveSpeakers", OldLights = "RaveScreen";

        // The one in AppData, made if needed. Files from the two old folders are moved in, never over one that is there. What cannot be
        // moved stays where it was until the next start, and an old folder goes once it is empty.
        public static string Open(string appData)
        {
            string folder = Path.Combine(appData, Name);
            foreach (string name in new string[] { OldSpeakers, OldLights })
                try
                {
                    Directory.CreateDirectory(folder);
                    string old = Path.Combine(appData, name);
                    if (!Directory.Exists(old)) continue;
                    foreach (string file in Directory.GetFiles(old)) Move(file, Path.Combine(folder, Path.GetFileName(file)));
                    if (Directory.GetFileSystemEntries(old).Length == 0) Directory.Delete(old);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            return folder;
        }

        // A virus scanner or a backup may hold the file for a moment.
        static void Move(string file, string to)
        {
            for (int go = 0; go < 10 && !File.Exists(to); go++)
                try { File.Move(file, to); }
                catch (IOException) { Thread.Sleep(100); }
                catch (UnauthorizedAccessException) { Thread.Sleep(100); }
        }
    }

    // The cuts of the typeface. The first six are the same heavy face, widest first; Bold, Text and Narrow are for reading.
    enum Cut { Expanded, SemiExpanded, Normal, SemiCondensed, Condensed, ExtraCondensed, Bold, Text, Narrow }

    // Colours, DPI and type. Every text is drawn as an outline that is made once and kept, so it can be cut anywhere.
    static class Ui
    {
        public const string App = "Pregame";      // the name he reads and hears; file names, folders and messages have their own
        public const string NoLights = "The lights are missing. Install " + App + " again.";

        public static readonly Brush Red = new SolidBrush(Color.FromArgb(0xFF, 0x2B, 0x14)), Rest = new SolidBrush(Color.FromArgb(0xE2, 0x26, 0x11)),
            Paper = new SolidBrush(Color.FromArgb(0xE9, 0xE2, 0xD6)), Grey = new SolidBrush(Color.FromArgb(0x96, 0x96, 0x96)),
            Rule = new SolidBrush(Color.FromArgb(0x44, 0x44, 0x44)), White = Brushes.White, Black = Brushes.Black;

        public static int Dpi = 96;
        public static string FontProblem = "";      // why a font of its own could not be loaded; Windows' own is used then

        public static int S(int logical) { return (logical * Dpi + 48) / 96; }

        // A size of type, in pixels.
        public static float F(float logical) { return logical * Dpi / 96f; }

        public static void SetDpi(int dpi)
        {
            Dpi = dpi;
            Forget();
        }

        // ---- the typeface ----

        [DllImport("gdi32.dll")] static extern IntPtr AddFontMemResourceEx(byte[] font, int size, IntPtr zero, out int count);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr what);
        [DllImport("usp10.dll", CharSet = CharSet.Unicode)] static extern int ScriptStringAnalyse(IntPtr dc, string s, int length, int glyphs, int charset,
            int flags, int width, IntPtr control, IntPtr state, IntPtr dx, IntPtr tab, IntPtr classes, out IntPtr analysis);
        [DllImport("usp10.dll")] static extern int ScriptStringGetLogicalWidths(IntPtr analysis, [Out] int[] dx);
        [DllImport("usp10.dll")] static extern int ScriptStringFree(ref IntPtr analysis);

        const int Unit = 1000;                  // the size at which letters are measured

        static readonly string[] files = { "ArchivoExpanded-Black", "ArchivoSemiExpanded-Black", "Archivo-Black", "ArchivoSemiCondensed-Black",
            "ArchivoCondensed-Black", "ArchivoExtraCondensed-Black", "Archivo-ExtraBold", "Archivo-Medium", "ArchivoSemiCondensed-Medium" };
        static readonly PrivateFontCollection[] kept = new PrivateFontCollection[files.Length];      // a family dies with its collection
        static readonly FontFamily[] faces = new FontFamily[files.Length];
        static readonly IntPtr[] measured = new IntPtr[files.Length];

        static Ui()
        {
            for (int i = 0; i < files.Length; i++)
            {
                try { faces[i] = Load(i); }
                catch (Exception e)
                {
                    FontProblem = files[i] + ": " + e.Message;
                    faces[i] = Installed(i < (int)Cut.Text ? "Segoe UI Black" : "Segoe UI Semibold");
                }
                using (Font f = new Font(faces[i], Unit, Style(faces[i]), GraphicsUnit.Pixel)) measured[i] = f.ToHfont();
            }
        }

        // Inside the program; a test, which is built without them, reads the folder.
        static FontFamily Load(int i)
        {
            string name = files[i] + ".ttf";
            byte[] font;
            using (Stream s = typeof(Ui).Assembly.GetManifestResourceStream(name)
                ?? File.OpenRead(Path.Combine(Directory.Exists("fonts") ? "fonts" : @"speakers\fonts", name)))
            {
                font = new byte[s.Length];
                s.Read(font, 0, font.Length);
            }
            IntPtr memory = Marshal.AllocCoTaskMem(font.Length);      // has to stay for as long as the font is used
            Marshal.Copy(font, 0, memory, font.Length);
            kept[i] = new PrivateFontCollection();
            kept[i].AddMemoryFont(memory, font.Length);
            int count;
            AddFontMemResourceEx(font, font.Length, IntPtr.Zero, out count);      // the same for GDI, which knows the kerning
            return kept[i].Families[0];
        }

        static FontFamily Installed(string name)
        {
            try { return new FontFamily(name); }
            catch (ArgumentException) { return FontFamily.GenericSansSerif; }
        }

        static FontStyle Style(FontFamily f) { return f.IsStyleAvailable(FontStyle.Regular) ? FontStyle.Regular : FontStyle.Bold; }

        public static Font MenuFont() { return new Font(faces[(int)Cut.Text], F(15), Style(faces[(int)Cut.Text]), GraphicsUnit.Pixel); }

        struct Key : IEquatable<Key>
        {
            public string Text; public Cut Cut; public float Size;
            public bool Equals(Key k) { return Size == k.Size && Cut == k.Cut && Text == k.Text; }
            public override int GetHashCode() { return Text.GetHashCode() * 31 + Size.GetHashCode() + (int)Cut; }
        }

        sealed class Words { public GraphicsPath Path; public float Width; }

        static readonly Dictionary<Key, Words> made = new Dictionary<Key, Words>();

        static void Forget()
        {
            foreach (Words w in made.Values) w.Path.Dispose();
            made.Clear();
        }

        static Words Get(string text, Cut cut, float size)
        {
            Key k;
            k.Text = text; k.Cut = cut; k.Size = size;
            Words w;
            if (made.TryGetValue(k, out w)) return w;
            if (made.Count > 1500) Forget();
            return made[k] = Make(text, cut, size);
        }

        // Letter by letter, because GDI+ knows no kerning and no letter spacing. The baseline is at 0.
        static Words Make(string text, Cut cut, float size)
        {
            Words w = new Words();
            w.Path = new GraphicsPath();
            w.Path.FillMode = FillMode.Winding;      // letters of a tight face may touch
            if (text.Length == 0) return w;
            FontFamily face = faces[(int)cut];
            int[] steps = Steps(text, cut);
            if (steps == null)      // Hindi and the like: Windows picks a font and joins the letters
            {
                face = Installed("Segoe UI");
                Letters(w.Path, text, face, FontStyle.Bold, size, 0);
                w.Width = w.Path.PointCount == 0 ? 0 : w.Path.GetBounds().Right;
                return w;
            }
            float space = size * (cut < Cut.Bold ? -0.035f : cut == Cut.Bold ? -0.02f : 0);
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] != ' ') Letters(w.Path, text[i].ToString(), face, Style(face), size, w.Width);
                w.Width += steps[i] * size / Unit + (text[i] == ' ' ? 0 : space);      // the gap between words stays, or they read as one
            }
            return w;
        }

        static void Letters(GraphicsPath path, string s, FontFamily face, FontStyle style, float size, float x)
        {
            float up = size * face.GetCellAscent(style) / face.GetEmHeight(style);
            path.AddString(s, face, (int)style, size, new PointF(x, -up), StringFormat.GenericTypographic);
        }

        static int[] Steps(string text, Cut cut)
        {
            foreach (char c in text) if (c > 0x24F && (c < 0x2010 || c > 0x2122)) return null;
            IntPtr dc = CreateCompatibleDC(IntPtr.Zero), a;      // not kept: it dies with the thread that made it
            IntPtr before = SelectObject(dc, measured[(int)cut]);
            int[] steps = new int[text.Length];
            int hr = ScriptStringAnalyse(dc, text, text.Length, text.Length * 2 + 16, -1, 0x80, 0, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, out a);
            if (hr == 0)
            {
                hr = ScriptStringGetLogicalWidths(a, steps);
                ScriptStringFree(ref a);
            }
            SelectObject(dc, before);
            DeleteDC(dc);
            return hr == 0 ? steps : null;
        }

        public static float Width(string text, Cut cut, float size) { return Get(text, cut, size).Width; }

        // Before anything is drawn: sharp edges on whole pixels, smooth letters.
        public static void Begin(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
        }

        // x is the left side, middle the middle of the line.
        public static void Write(Graphics g, string text, Cut cut, float size, Brush brush, float x, float middle)
        {
            float y = (float)Math.Round(middle + size * 0.334f);
            g.TranslateTransform(x, y);
            g.FillPath(brush, Get(text, cut, size).Path);
            g.TranslateTransform(-x, -y);
        }

        public static void WriteRight(Graphics g, string text, Cut cut, float size, Brush brush, float right, float middle)
        {
            Write(g, text, cut, size, brush, right - Width(text, cut, size), middle);
        }

        public static void WriteLink(Graphics g, string text, Cut cut, Brush brush, float x, float middle)
        {
            Write(g, text, cut, F(15), brush, x, middle);
            g.FillRectangle(brush, x, (float)Math.Round(middle + F(9)), Width(text, cut, F(15)), S(2));
        }

        // The widest cut that fits, then smaller, and at the last three dots.
        public static void Fit(ref string text, ref Cut cut, ref float size, float least, float room)
        {
            while (cut < Cut.ExtraCondensed && Width(text, cut, size) > room) cut++;
            float width = Width(text, cut, size);
            if (width > room) size = Math.Max(Math.Min(size, least), size * Math.Max(0, room) / width);
            text = Trim(text, cut, size, room);
        }

        public static string Trim(string text, Cut cut, float size, float room)
        {
            if (Width(text, cut, size) <= room + 0.5f) return text;
            int n = text.Length - 1;
            while (n > 1 && Width(text.Substring(0, n).TrimEnd() + "\u2026", cut, size) > room) n--;
            return text.Substring(0, Math.Max(0, n)).TrimEnd() + "\u2026";
        }

        public static List<string> Wrap(string text, Cut cut, float size, float room, int most)
        {
            List<string> lines = new List<string>();
            string line = "";
            foreach (string word in text.Split(' '))
            {
                string longer = line.Length == 0 ? word : line + " " + word;
                if (line.Length > 0 && lines.Count < most - 1 && Width(longer, cut, size) > room) { lines.Add(line); line = word; }
                else line = longer;
            }
            lines.Add(line);
            for (int i = 0; i < lines.Count; i++) lines[i] = Trim(lines[i], cut, size, room);
            return lines;
        }

        public static void Frame(Graphics g, Brush brush, int thick, int width, int height)
        {
            g.FillRectangle(brush, 0, 0, width, thick);
            g.FillRectangle(brush, 0, height - thick, width, thick);
            g.FillRectangle(brush, 0, 0, thick, height);
            g.FillRectangle(brush, width - thick, 0, thick, height);
        }
    }
}
