// The sound of each speaker: a ready-made curve or his own. What he chose also goes into sounds.txt, one line for each speaker that can
// be known again on another computer. Its volume, its delay and anything measured in the room are not in it: they belong to the
// computer or the place. Everything but Merge runs on the window's thread.
using System;
using System.Collections.Generic;
using System.IO;

namespace RaveSpeakers
{
    static class Sounds
    {
        public const string Flat = "Flat", Manual = "Manual";
        public static readonly string[] Names = { Flat, "Bass boost", "Treble boost", "Movie", Manual };
        static readonly float[][] curves = {       // dB at 31 63 125 250 500 1k 2k 4k 8k 16k
            new float[Equalizer.Bands],
            new float[] { 5, 6, 4, 2, 0, 0, 0, 0, 0, 0 },
            new float[] { 0, 0, 0, 0, 0, 0, 1, 3, 5, 5 },
            new float[] { 5, 5, 2, -2, -2, 0, 2, 3, 0, -1 } };

        public static string Memory = Path.Combine(Settings.Folder, "sounds.txt");

        // His own curve has a time of its own, so a press on the limiter here does not beat what he tuned there.
        sealed class Line { public string Sound; public float[] Own; public bool Limiter, Lifted; public long Changed, OwnAt; }

        static readonly object gate = new object();
        static Dictionary<string, Line> lines;          // by key; null = not read yet
        static readonly List<string> strange = new List<string>();          // lines nobody here understands, of a later version: they stay
        static readonly HashSet<string> twice = new HashSet<string>();      // two outputs had it at the same time: which is which is a guess
        static bool unsaved;
        static int saveAt;

        public static float[] Curve(string name) { int i = Array.IndexOf(Names, name); return i >= 0 && i < curves.Length ? curves[i] : null; }

        // A boost can be more than the speaker has room for. The limiter catches that, so it goes on with it, and off again after it.
        public static void Choose(Engine engine, Speaker s, string name)
        {
            if (name == s.Sound) return;
            if (name == Manual && s.Own == null) Make(s, s.Eq);
            bool boost = name != Flat && name != Manual, his = s.LimiterOn && !s.Lifted;
            Set(engine, s, name, his || boost, boost && !his, Now(s));
        }

        public static void Limit(Engine engine, Speaker s, bool on)
        {
            engine.SetLimiter(s, on);
            s.Lifted = false;
            s.Changed = Now(s);
        }

        // He moved a bar: what is on the screen is his own from now on.
        public static void Move(Engine engine, Speaker s, float[] db)
        {
            if (s.Sound != Manual) Keep(s);
            Make(s, db);
            if (s.Sound == Manual) engine.SetEq(s, db);
            else Choose(engine, s, Manual);
        }

        // The two change places, so nothing is lost by this either.
        public static void Back(Engine engine, Speaker s)
        {
            float[] back = s.Before;
            if (back == null) return;      // pressed twice at once
            s.Before = null;
            Keep(s);
            Make(s, back);
            engine.SetEq(s, back);
        }

        // One from Auto EQ is not kept: it can be measured again, and must not take the place of one he made.
        static void Keep(Speaker s) { if (s.Own != null && !s.Room) s.Before = s.Own; }

        static void Make(Speaker s, float[] own)
        {
            s.Own = own;
            s.Room = false;
            s.Changed = s.OwnAt = Now(s);
        }

        // Always after the last one, also when that came from a computer whose clock is ahead.
        static long Now(Speaker s) { return Math.Max(DateTime.UtcNow.Ticks, Math.Max(s.Changed, s.OwnAt) + 1); }

        static void Set(Engine engine, Speaker s, string name, bool limiter, bool lifted, long when)
        {
            s.Sound = name;
            engine.SetEq(s, Curve(name) ?? s.Own);
            if (s.LimiterOn != limiter) engine.SetLimiter(s, limiter);
            s.Lifted = lifted;
            s.Changed = when;
        }

        // At every look of the window.
        public static void Sync(Engine engine)
        {
            List<Speaker> all = engine.Speakers;
            for (int i = 0; i < all.Count; i++)
            {
                Speaker s = all[i];
                float[] eq = s.Eq;
                if (Same(eq, Curve(s.Sound) ?? s.Own)) continue;
                // Not from here, so from Auto EQ.
                Keep(s);
                Make(s, eq);
                s.Room = true;
                Choose(engine, s, Manual);
            }
            for (int i = 0; i < all.Count; i++)
                for (int j = 0; j < i; j++) if (Known(all[i]) && Known(all[j]) && all[i].Key == all[j].Key) twice.Add(all[i].Key);
            lock (gate)
            {
                for (int i = 0; i < all.Count; i++)
                {
                    Speaker s = all[i];
                    if (!Known(s) || twice.Contains(s.Key)) continue;
                    if (!Ready()) return;
                    Line l;
                    lines.TryGetValue(s.Key, out l);
                    if (l != null && (l.Changed > s.Changed || l.OwnAt > s.OwnAt))
                    {
                        if (l.OwnAt > s.OwnAt) { Keep(s); s.Own = l.Own; s.OwnAt = l.OwnAt; s.Room = false; }
                        if (l.Changed > s.Changed) Set(engine, s, l.Sound, l.Limiter, l.Lifted, l.Changed);
                        else Set(engine, s, s.Sound, s.LimiterOn, s.Lifted, s.Changed);
                    }
                    if (s.Room && s.Sound == Manual) continue;      // it belongs to this room: nothing to tell until he moves a bar
                    long own = s.Room ? 0 : s.OwnAt;
                    if (l == null ? s.Changed == 0 : s.Changed <= l.Changed && own <= l.OwnAt) continue;
                    Take(lines, s.Key, new Line { Sound = s.Sound, Limiter = s.LimiterOn, Lifted = s.Lifted, Changed = s.Changed, Own = s.Room ? null : s.Own, OwnAt = own });
                    if (!unsaved) saveAt = Environment.TickCount + 1000;
                    unsaved = true;
                }
                if (unsaved && Environment.TickCount - saveAt >= 0) Save();
            }
        }

        static bool Known(Speaker s) { return s.Connected && !string.IsNullOrEmpty(s.Key); }

        // Takes over what is newer in a file from another computer. True: something changed; the window plays and shows it at its next look.
        public static bool Merge(string otherFile)
        {
            lock (gate)
            {
                Dictionary<string, Line> other = Ready() ? Read(otherFile, null) : null;
                if (other == null) return false;
                bool changed = false;
                foreach (KeyValuePair<string, Line> o in other) changed |= Take(lines, o.Key, o.Value);
                if (changed) Save();
                return changed;
            }
        }

        static bool Take(Dictionary<string, Line> into, string key, Line l)
        {
            Line mine;
            if (!into.TryGetValue(key, out mine)) { into[key] = l; return true; }
            bool sound = l.Changed > mine.Changed, own = l.OwnAt > mine.OwnAt;
            if (sound) { mine.Sound = l.Sound; mine.Limiter = l.Limiter; mine.Lifted = l.Lifted; mine.Changed = l.Changed; }
            if (own) { mine.Own = l.Own; mine.OwnAt = l.OwnAt; }
            return sound || own;
        }

        static bool Same(float[] a, float[] b)
        {
            if (b == null) return false;
            for (int i = 0; i < b.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        // False: the file is there but cannot be read now.
        static bool Ready()
        {
            if (lines != null) return true;
            strange.Clear();
            return (lines = Read(Memory, strange)) != null;
        }

        // Tabs between: key, when it was changed (UTC ticks), sound, limiter (0, 1, or boost: on only for that), when his own curve was made, that curve.
        static Dictionary<string, Line> Read(string file, List<string> strange)
        {
            Dictionary<string, Line> found = new Dictionary<string, Line>();
            string[] text;
            try { text = File.Exists(file) ? File.ReadAllLines(file) : new string[0]; }
            catch (Exception e) { if (!Settings.Denied(e)) throw; return null; }
            foreach (string line in text)
            {
                string[] a = line.Split('\t');
                try
                {
                    if (a.Length != 6) throw new FormatException("not six parts");
                    Line l = new Line { Changed = long.Parse(a[1], Settings.Plain), Sound = a[2], Limiter = a[3] != "0", Lifted = a[3] == "boost", OwnAt = long.Parse(a[4], Settings.Plain), Own = Settings.Bands(a[5]) };
                    if (a[0].Length == 0 || Math.Max(l.Changed, l.OwnAt) >= DateTime.MaxValue.Ticks || Array.IndexOf(Names, l.Sound) < 0 || (l.Own == null) != (l.OwnAt == 0) || l.Sound == Manual && l.Own == null)
                        throw new FormatException("not a speaker's sound");
                    if (l.Own != null) l.Own = Array.ConvertAll(l.Own, delegate(float db) { return Math.Max(-Equalizer.MaxDb, Math.Min(Equalizer.MaxDb, db)); });
                    Take(found, a[0], l);
                }
                catch (Exception e)
                {
                    Log.Write("sounds line not understood: " + e.Message);
                    if (strange != null) strange.Add(line);
                }
            }
            return found;
        }

        static void Save()
        {
            List<string> text = new List<string>(strange);
            foreach (KeyValuePair<string, Line> p in lines)
            {
                Line l = p.Value;
                text.Add(string.Join("\t", p.Key, l.Changed.ToString(Settings.Plain), l.Sound, l.Lifted ? "boost" : l.Limiter ? "1" : "0", l.OwnAt.ToString(Settings.Plain), Settings.Text(l.Own)));
            }
            unsaved = !Settings.Write(Memory, text, null);
            saveAt = Environment.TickCount + 5000;      // held by another program: again then
        }
    }
}
