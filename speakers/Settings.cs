// His choices for every speaker ever seen, in one small text file in AppData. And the log.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace RaveSpeakers
{
    sealed class Settings
    {
        public static readonly CultureInfo Plain = CultureInfo.InvariantCulture;
        public static readonly string Folder = Directory.CreateDirectory(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Place.Name)).FullName;
        static readonly string file = Path.Combine(Folder, "settings.txt");

        public string SourceId = "";
        public readonly Dictionary<string, Speaker> Speakers = new Dictionary<string, Speaker>();
        bool unread;                           // the file was there but could not be read: keep a copy before writing over it

        // One line per speaker, tabs between: id, name, kind, on, limiter, nudge, late, measured, ten bands, sound, when it was changed, his own curve,
        // when that was changed, the one before it, from Auto EQ, limiter only for a boost. Measured is 1 yes, 0 no, 2 by ear.
        public static Settings Load()
        {
            Settings s = new Settings();
            if (!File.Exists(file)) return s;
            string[] lines = new string[0];
            // A virus scanner or a backup may hold the file for a moment.
            for (int go = 0; go < 20; go++)
            {
                try { lines = File.ReadAllLines(file); s.unread = false; break; }
                catch (Exception e)
                {
                    if (!Denied(e)) throw;
                    if (go == 0) Log.Write("settings not read: " + e.Message);
                    s.unread = true;
                    System.Threading.Thread.Sleep(100);
                }
            }
            foreach (string line in lines)
            {
                string[] a = line.Split('\t');
                try
                {
                    if (a[0] == "source") s.SourceId = a[1];
                    if (a[0] != "speaker") continue;
                    Speaker p = new Speaker();
                    p.Id = a[1]; p.Name = a[2]; p.Kind = (SpeakerKind)Enum.Parse(typeof(SpeakerKind), a[3]);
                    p.On = a[4] == "1"; p.LimiterOn = a[5] == "1"; p.NudgeMs = int.Parse(a[6], Plain);
                    p.LateMs = float.Parse(a[7], Plain); p.Measured = a[8] == "1" || a[8] == "2"; p.ByEar = a[8] == "2";
                    float[] eq = new float[10];
                    for (int i = 0; i < 10; i++) eq[i] = float.Parse(a[9 + i], Plain);
                    p.Eq = eq;
                    if (a.Length > 25)
                    {
                        p.Sound = a[19]; p.Changed = long.Parse(a[20], Plain);
                        p.Own = Bands(a[21]); p.OwnAt = long.Parse(a[22], Plain); p.Before = Bands(a[23]);
                        p.Room = a[24] == "1"; p.Lifted = a[25] == "1";
                    }
                    // From before there were ready-made curves: one that is not flat is his own. 1: nobody knows when he made it, so any other is newer.
                    else if (Array.Exists(eq, delegate(float db) { return db != 0; })) { p.Sound = "Manual"; p.Own = eq; p.Changed = p.OwnAt = 1; }
                    s.Speakers[p.Id] = p;
                }
                catch (Exception e) { Log.Write("settings line skipped: " + e.Message); }
            }
            return s;
        }

        // A curve as one field, "" for none.
        public static string Text(float[] db) { return db == null ? "" : string.Join(" ", Array.ConvertAll(db, delegate(float v) { return v.ToString("0.0", Plain); })); }
        public static float[] Bands(string text)
        {
            if (text.Length == 0) return null;
            float[] db = Array.ConvertAll(text.Split(' '), delegate(string v) { return float.Parse(v, Plain); });
            if (db.Length != 10 || Array.Exists(db, float.IsNaN)) throw new FormatException("not a curve: " + text);
            return db;
        }

        internal static bool Denied(Exception e) { return e is IOException || e is UnauthorizedAccessException; }

        // False when the file could not be written; the old one is then still whole.
        public bool Save()
        {
            List<string> lines = new List<string>();
            lines.Add("source\t" + SourceId);
            foreach (Speaker p in Speakers.Values)
            {
                string line = string.Join("\t", "speaker", p.Id, p.Name.Replace('\t', ' '), p.Kind, p.On ? "1" : "0", p.LimiterOn ? "1" : "0",
                    p.NudgeMs.ToString(Plain), p.LateMs.ToString("0.00", Plain), p.ByEar ? "2" : p.Measured && !p.NotSure ? "1" : "0");     // a doubted time is tested again
                foreach (float db in p.Eq) line += "\t" + db.ToString("0.0", Plain);
                lines.Add(string.Join("\t", line, p.Sound, p.Changed.ToString(Plain), Text(p.Own), p.OwnAt.ToString(Plain), Text(p.Before), p.Room ? "1" : "0", p.Lifted ? "1" : "0"));
            }
            if (!Write(file, lines, unread ? file + ".old" : null)) return false;
            unread = false;
            return true;
        }

        // 'old': where the one it replaces goes, or null.
        internal static bool Write(string file, List<string> lines, string old)
        {
            try
            {
                File.WriteAllLines(file + ".new", lines);
                if (File.Exists(file)) File.Replace(file + ".new", file, old); else File.Move(file + ".new", file);
                return true;
            }
            catch (Exception e)
            {
                if (!Denied(e)) throw;
                Log.Write(Path.GetFileName(file) + " not saved: " + e.Message);
                return false;
            }
        }
    }

    static class Log
    {
        static readonly object gate = new object();
        static readonly string file = Path.Combine(Settings.Folder, "log.txt");

        public static void Write(string line)
        {
            lock (gate)
            {
                try
                {
                    if (File.Exists(file) && new FileInfo(file).Length > 500000) File.Delete(file);
                    File.AppendAllText(file, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff ") + line + "\r\n");
                }
                catch (Exception) { }       // a log that cannot be written must not stop the music
            }
        }
    }
}
