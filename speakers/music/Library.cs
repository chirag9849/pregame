// The rekordbox side of Music. On the PC, Export reads a copy of rekordbox's library and writes one bundle: a line per
// song with its rows, hot cues, key and gain, and his playlists. On the laptop, Import writes those rows and the analysis files into
// rekordbox's own library there, so nothing is analysed again; Undo takes out what Import put in. Why and which fields: docs\music\1-rekordbox-library.md.
// Songs and files go one at a time. Everything can be stopped until the write, which is one transaction after a backup.
// Needs Music.cs, and native\e_sqlcipher.dll beside the program.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Xml.Linq;

namespace RaveSpeakers
{
    // One rekordbox library file. A row is a dictionary of long, double, string or null.
    sealed class Db : IDisposable
    {
        const string Dll = "e_sqlcipher";
        const CallingConvention C = CallingConvention.Cdecl;
        [DllImport(Dll, CallingConvention = C)] static extern int sqlite3_open_v2(byte[] file, out IntPtr db, int flags, IntPtr vfs);
        [DllImport(Dll, CallingConvention = C)] static extern int sqlite3_key(IntPtr db, byte[] key, int length);
        [DllImport(Dll, CallingConvention = C)] static extern int sqlite3_close(IntPtr db);
        [DllImport(Dll, CallingConvention = C)] static extern IntPtr sqlite3_errmsg(IntPtr db);
        [DllImport(Dll, CallingConvention = C)] static extern int sqlite3_prepare_v2(IntPtr db, byte[] sql, int length, out IntPtr st, IntPtr tail);
        [DllImport(Dll, CallingConvention = C)] static extern int sqlite3_step(IntPtr st);
        [DllImport(Dll, CallingConvention = C)] static extern int sqlite3_finalize(IntPtr st);
        [DllImport(Dll, CallingConvention = C)] static extern int sqlite3_bind_null(IntPtr st, int i);
        [DllImport(Dll, CallingConvention = C)] static extern int sqlite3_bind_int64(IntPtr st, int i, long v);
        [DllImport(Dll, CallingConvention = C)] static extern int sqlite3_bind_double(IntPtr st, int i, double v);
        [DllImport(Dll, CallingConvention = C)] static extern int sqlite3_bind_text(IntPtr st, int i, byte[] v, int length, IntPtr copy);
        [DllImport(Dll, CallingConvention = C)] static extern int sqlite3_column_count(IntPtr st);
        [DllImport(Dll, CallingConvention = C)] static extern IntPtr sqlite3_column_name(IntPtr st, int i);
        [DllImport(Dll, CallingConvention = C)] static extern int sqlite3_column_type(IntPtr st, int i);
        [DllImport(Dll, CallingConvention = C)] static extern long sqlite3_column_int64(IntPtr st, int i);
        [DllImport(Dll, CallingConvention = C)] static extern double sqlite3_column_double(IntPtr st, int i);
        [DllImport(Dll, CallingConvention = C)] static extern IntPtr sqlite3_column_text(IntPtr st, int i);
        [DllImport(Dll, CallingConvention = C)] static extern int sqlite3_column_bytes(IntPtr st, int i);

        // The same in every rekordbox 6 and 7, and public: pyrekordbox carries it. Not a secret of his.
        const string Rekordbox = "402fd482c38817c35ffa8ffb8c7d93143b749e7d315df7a81732a1ff43608497";
        static readonly Dictionary<string, byte[]> keys = new Dictionary<string, byte[]>();
        IntPtr db;

        [DllImport("bcrypt.dll")] static extern int BCryptDeriveKeyPBKDF2(IntPtr hmac, byte[] word, int length, byte[] salt, int saltLength, ulong rounds, byte[] key, int keyLength, int flags);

        // The file's own key: 256,000 rounds over the word above and the file's first 16 bytes. The driver would do it at each opening, and
        // a copy has the same one.
        static byte[] Key(string file)
        {
            byte[] salt = new byte[16], word = Encoding.ASCII.GetBytes(Rekordbox), key = new byte[32], known;
            using (FileStream f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) f.Read(salt, 0, 16);
            string name = BitConverter.ToString(salt);
            lock (keys)
            {
                if (keys.TryGetValue(name, out known)) return known;
                const int HmacSha512 = 0xD1;          // Windows' ready-made handle for it
                if (BCryptDeriveKeyPBKDF2(new IntPtr(HmacSha512), word, word.Length, salt, 16, 256000, key, 32, 0) != 0) return word;      // then the driver does it
                return keys[name] = Encoding.ASCII.GetBytes("x'" + BitConverter.ToString(key).Replace("-", "") + "'");
            }
        }

        public Db(string file)
        {
            const int readWrite = 2;       // never create
            byte[] key = Key(file);
            try
            {
                Ok(sqlite3_open_v2(Text(file), out db, readWrite, IntPtr.Zero));
                Ok(sqlite3_key(db, key, key.Length));
                Value("select count(*) from sqlite_master");       // a wrong key only shows here
                Run("pragma cache_size=-32000");                   // 32 MB, the whole library: decrypting a page twice is slow
            }
            catch { Dispose(); throw; }
        }

        // An open transaction is rolled back.
        public void Dispose()
        {
            if (db != IntPtr.Zero) sqlite3_close(db);
            db = IntPtr.Zero;
        }

        public IEnumerable<Dictionary<string, object>> Rows(string sql, params object[] args)
        {
            IntPtr st;
            Ok(sqlite3_prepare_v2(db, Text(sql), -1, out st, IntPtr.Zero));
            try
            {
                for (int i = 0; i < args.Length; i++)
                {
                    object v = args[i];
                    if (v == null) Ok(sqlite3_bind_null(st, i + 1));
                    else if (v is string)
                    {
                        byte[] b = Text((string)v);
                        Ok(sqlite3_bind_text(st, i + 1, b, b.Length - 1, new IntPtr(-1)));
                    }
                    else if (v is int || v is long) Ok(sqlite3_bind_int64(st, i + 1, Convert.ToInt64(v)));
                    else Ok(sqlite3_bind_double(st, i + 1, Convert.ToDouble(v)));
                }
                int step;
                while ((step = sqlite3_step(st)) == 100)
                {
                    Dictionary<string, object> row = new Dictionary<string, object>();
                    for (int i = 0; i < sqlite3_column_count(st); i++)
                    {
                        string name = Marshal.PtrToStringAnsi(sqlite3_column_name(st, i));
                        switch (sqlite3_column_type(st, i))
                        {
                            case 1: row[name] = sqlite3_column_int64(st, i); break;
                            case 2: row[name] = sqlite3_column_double(st, i); break;
                            case 3:
                                IntPtr p = sqlite3_column_text(st, i);
                                byte[] b = new byte[sqlite3_column_bytes(st, i)];
                                Marshal.Copy(p, b, 0, b.Length);
                                row[name] = Encoding.UTF8.GetString(b);
                                break;
                            case 5: row[name] = null; break;
                            default: throw new IOException("The library holds data of an unknown kind in " + name + ".");
                        }
                    }
                    yield return row;
                }
                if (step != 101) Ok(step);
            }
            finally { sqlite3_finalize(st); }
        }

        // The first value, or null.
        public object Value(string sql, params object[] args)
        {
            foreach (Dictionary<string, object> row in Rows(sql, args)) return row.Values.First();
            return null;
        }

        public void Run(string sql, params object[] args) { foreach (object row in Rows(sql, args)) { } }

        void Ok(int code)
        {
            if (code == 0) return;
            string why = db == IntPtr.Zero ? "" : Marshal.PtrToStringAnsi(sqlite3_errmsg(db));
            throw new IOException("rekordbox's library answered: " + why + " (" + code + ")");
        }

        static byte[] Text(string s) { return Encoding.UTF8.GetBytes(s + "\0"); }
    }

    // File: the song on the PC. To: "link/path", its place on the laptop. Playlist: the one it must be in at least, its folder's.
    // The same To twice is one song with two files on the PC, or in two folders' playlists.
    sealed class LibrarySong { public string File, To, Playlist; }

    // Hot cues or beat grid (Grid) changed on both computers, or all cues taken out on the PC. The two belong together, so the answer is
    // for both. The dates are the last change, or empty when there never was one. Id is for these very cues and grids: an answer does not
    // count for newer ones.
    // Gone: another question, once and with nothing else. So many songs came from the PC, and rekordbox here has none of them any more.
    // True brings them back, false leaves them out for good. Song is then words that fit where a song's name would stand.
    sealed class CueQuestion { public string Id, Song, PcDate, LaptopDate; public int PcCues, LaptopCues, Gone; public bool Grid; }

    sealed class LibraryResult
    {
        public string Stop;                // one sentence for him when it did not work
        public bool Written;               // the library holds what this run wrote; with Stop: it could not be put back
        public int Added, CuesTaken, Removed;                           // CuesTaken: songs here before that took the PC's cues or grid
        public readonly List<string> Matched = new List<string>();      // songs this library had already
        public readonly List<string> Skipped = new List<string>();      // "song: why" of all that was not carried, or not wholly
        public readonly List<string> LaptopCues = new List<string>();   // songs whose cues or grid changed only on the laptop, and stay;
                                                                        // from Undo: left in rekordbox because of them
        public readonly List<CueQuestion> Questions = new List<CueQuestion>();
        public string Backup;              // the folder, when the library was written
        public bool Waiting;               // with Stop: only because rekordbox or its helper is open. Nothing was changed
    }

    sealed class Busy : IOException { public Busy(string why) : base(why) { } }

    sealed class Library
    {
        const int Backups = 3, Days = 7;       // the newest ones, and the last one of each of the last days; the oldest always stays
        internal static string[] Blockers = { "rekordbox", "rekordboxAgent" };
        internal static Action<string, string> CopyFile = File.Copy;       // the test makes a bad backup with it
        static readonly string[] LibraryFiles = { "master.db", "master.db-wal", "master.db-shm", "masterPlaylists6.xml" };
        static readonly string[] SongTables = { "djmdContent", "djmdCue", "contentCue", "contentFile", "djmdMixerParam" };
        static readonly string[] CueTables = { "djmdCue", "contentCue" };
        // What rekordbox keeps of an analysis in djmdContent. Changing a grid by hand rewrites .DAT and .EXT, their Hash in contentFile,
        // AnalysisUpdated, and sets Edited in Analysed.
        static readonly string[] GridColumns = { "BPM", "KeyID", "Length", "BitDepth", "SampleRate", "FileSize", "Analysed", "AnalysisUpdated", "AnalysisDataPath", "ContentLink" };
        const int Edited = 128, Parts = 0x310000;          // Parts, in ContentLink: phrases, vocals, radar
        const string Anlz = "/PIONEER/USBANLZ/";
        // Columns that point to a name; a name has another ID on the other computer.
        static readonly Dictionary<string, string> NameTables = new Dictionary<string, string> {
            { "ArtistID", "djmdArtist" }, { "RemixerID", "djmdArtist" }, { "OrgArtistID", "djmdArtist" },
            { "ComposerID", "djmdArtist" }, { "AlbumID", "djmdAlbum" }, { "GenreID", "djmdGenre" },
            { "KeyID", "djmdKey" }, { "LabelID", "djmdLabel" } };
        static readonly RandomNumberGenerator random = RandomNumberGenerator.Create();

        // One line of a bundle. Names holds the rows behind NameTables' columns, and AlbumArtistID.
        sealed class Carried
        {
            public string To;
            public Dictionary<string, List<Dictionary<string, object>>> Rows;
            public Dictionary<string, Dictionary<string, object>> Names;
            [ScriptIgnore] public Dictionary<string, object> Content { get { return Rows["djmdContent"][0]; } }
        }

        // Ids: the PC's, of all its songs.
        sealed class Head { public string From; public int Songs; public List<string> Ids = new List<string>(); public Dictionary<string, string> Columns; public List<Listed> Playlists; }

        // A playlist of his: its folders and its name, its songs (Carried.To) in order. For Import: those songs' IDs here, and the ones to add.
        sealed class Listed
        {
            public List<string> Path = new List<string>(), Songs = new List<string>();
            [ScriptIgnore] public List<string> Order = new List<string>(), Add = new List<string>();
            [ScriptIgnore] public string Key { get { return string.Join("/", Path); } }
        }

        // What Import will do with one song. Id and Uuid are the laptop's.
        sealed class Step
        {
            public string Id, Uuid, Path, Cues;
            public bool Add, TakeCues, TakeGrid;
            // By the PC's Path: what differs in the contentFile row here.
            public Dictionary<string, Dictionary<string, object>> Files = new Dictionary<string, Dictionary<string, object>>();
        }

        // What Import did. For Undo: rows and files it added, and Old, the cue rows it replaced on songs that were here before.
        // OldGrids: the same for the analysis; the files of it are in state\old.
        // For the next Import: each song's Cues when both sides agreed, Grids, the PC's analysis and the one here that go together, Pairs of
        // song and playlist, and Lists, each playlist's ID here by its Listed.Key. What is in them but no longer in the library, he took out here, and it stays out.
        // Ids: the ID here by the PC's, of every song that both have. Usn: rekordbox's count and time on a song we added, as we left them; they
        // change when he does anything with the song. Of: the library all this is about. Kept: his "leave them out" to a CueQuestion.Gone.
        sealed class Memory
        {
            public string Of, Kept = "";
            public readonly Dictionary<string, string> Ids = new Dictionary<string, string>(), Usn = new Dictionary<string, string>();
            public readonly HashSet<string> Pairs = new HashSet<string>();
            public readonly Dictionary<string, string> Old = new Dictionary<string, string>(), Lists = new Dictionary<string, string>();
            public readonly HashSet<string> Rows = new HashSet<string>(), Files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            public readonly Dictionary<string, string> Cues = new Dictionary<string, string>(), Grids = new Dictionary<string, string>(), OldGrids = new Dictionary<string, string>();

            public void Forget()
            {
                foreach (var d in new[] { Ids, Usn, Old, Lists, Cues, Grids, OldGrids }) d.Clear();
                foreach (var s in new[] { Pairs, Rows, Files }) s.Clear();
                Kept = "";
            }
        }

        readonly string library, share, state;

        // library: the folder of master.db. share: rekordbox's analysis folder. state: our own folder, for backups too.
        public Library(string library, string share, string state)
        {
            this.library = library; this.share = share; this.state = state;
        }

        // Analysis files on their way into share, and those that they replaced on songs that were here before.
        string Staged { get { return Path.Combine(state, "staged"); } }
        string Replaced { get { return Path.Combine(state, "old"); } }

        // rekordbox notes where its library is; it can be moved to another disk in its settings.
        internal static void Find(string appData, out string library, out string share)
        {
            library = Path.Combine(appData, @"Pioneer\rekordbox"); share = Path.Combine(library, "share");
            string file = Path.Combine(appData, @"Pioneer\rekordboxAgent\storage\options.json");
            if (!File.Exists(file)) return;
            foreach (object[] o in (object[])((Dictionary<string, object>)Json().DeserializeObject(File.ReadAllText(file)))["options"])
            {
                if ((string)o[0] == "db-path") library = Path.GetDirectoryName((string)o[1]);
                if ((string)o[0] == "analysis-data-root-path") share = (string)o[1];
            }
        }

        // Every job here runs on a thread like this, so the window and the computer stay quick.
        public static Thread Work(Action job)
        {
            Thread t = new Thread(() => job()) { Name = "library", Priority = ThreadPriority.BelowNormal };
            t.Start();
            return t;
        }

        // ---- PC side

        // Writes the bundle, and bundle + ".files": the analysis and artwork files to carry, as paths below share.
        // reading: a folder of ours that is never uploaded, for the copy of the library, which holds his sign-in. It is gone afterwards;
        // Drop(reading) at the program's start takes away what a crash left. progress(what, done, of) returns false to stop.
        public static LibraryResult Export(string library, string share, IEnumerable<LibrarySong> songs, string bundle, string reading,
            Func<string, int, int, bool> progress)
        {
            LibraryResult r = new LibraryResult();
            string unfinished = bundle + ".new";
            return Guarded(r, () =>
            {
                try
                {
                    Snapshot(library, reading);
                    using (Db db = new Db(Path.Combine(reading, "master.db")))
                    {
                        Whole(db);
                        // A file can have two entries; the one with the most hot cues is his.
                        Dictionary<string, KeyValuePair<string, long>> entries =
                            new Dictionary<string, KeyValuePair<string, long>>(StringComparer.OrdinalIgnoreCase);
                        foreach (var e in db.Rows("select ID, FolderPath, (select count(*) from djmdCue q where q.ContentID=c.ID " +
                            "and q.rb_local_deleted=0) Cues from djmdContent c where rb_local_deleted=0 and FolderPath is not null"))
                        {
                            KeyValuePair<string, long> other;
                            string path = (string)e["FolderPath"];
                            if (!entries.TryGetValue(path, out other) || other.Value < (long)e["Cues"])
                                entries[path] = new KeyValuePair<string, long>((string)e["ID"], (long)e["Cues"]);
                        }
                        List<LibrarySong> go = new List<LibrarySong>();
                        Dictionary<string, string> places = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);      // To, by file here
                        foreach (var same in songs.GroupBy(s => s.To, StringComparer.OrdinalIgnoreCase))
                        {
                            LibrarySong best = same.Where(s => entries.ContainsKey(Slashes(s.File)) && File.Exists(s.File))
                                .OrderByDescending(s => entries[Slashes(s.File)].Value).FirstOrDefault();
                            if (best == null) r.Skipped.Add(same.Key + ": not in the PC's rekordbox yet");
                            else
                            {
                                go.Add(best);
                                foreach (LibrarySong s in same) places[Slashes(s.File)] = best.To;
                            }
                        }
                        List<Listed> lists = Lists(db, songs, places, r);
                        List<string> files = new List<string>();
                        using (StreamWriter w = new StreamWriter(new GZipStream(File.Create(unfinished), CompressionMode.Compress)))
                        {
                            w.WriteLine(Json().Serialize(new Head { From = Computer(db), Songs = go.Count, Ids = go.ConvertAll(s => entries[Slashes(s.File)].Key), Columns = Columns(db), Playlists = lists }));
                            for (int i = 0; i < go.Count; i++)
                            {
                                Tell(progress, "Reading the PC's rekordbox", i, go.Count);
                                w.WriteLine(Json().Serialize(Pack(db, share, entries[Slashes(go[i].File)].Key, go[i], files, r)));
                            }
                        }
                        r.Added = go.Count;
                        // Playing a song is no news for the laptop: the bundle stays as it is, byte for byte.
                        if (File.Exists(bundle) && File.Exists(bundle + ".files") && News(bundle).SequenceEqual(News(unfinished))) return;
                        File.WriteAllLines(bundle + ".files", files);
                    }
                    File.Delete(bundle);
                    File.Move(unfinished, bundle);
                }
                finally { File.Delete(unfinished); Drop(reading); }
            });
        }

        static IEnumerable<string> News(string bundle)
        {
            return Lines(bundle).Select(l => Regex.Replace(l, "\"(DJPlayCount|TrackInfoUpdated|updated_at|rb_local_usn)\":(\"[^\"]*\"|[^,}]*)", ""));
        }

        // His playlists in his order, then each folder's songs that are not in the playlist of its name, at that one's end.
        // shortcut: a song he later moves inside a playlist on the PC keeps its place on the laptop, reorder there when he minds.
        static List<Listed> Lists(Db db, IEnumerable<LibrarySong> songs, Dictionary<string, string> places, LibraryResult r)
        {
            List<Listed> lists = new List<Listed>();
            Dictionary<string, Dictionary<string, object>> all = db.Rows("select ID, Name, Attribute, ParentID from djmdPlaylist " +
                "where rb_local_deleted=0 order by Seq").ToDictionary(p => (string)p["ID"]);
            foreach (var p in all.Values)
            {
                long kind = Convert.ToInt64(p["Attribute"]);           // 0 filled by hand, 1 a folder
                if (kind > 1) r.Skipped.Add(p["Name"] + ": a playlist that fills itself");
                if (kind != 0) continue;
                Listed list = new Listed();
                for (var at = p; at != null; all.TryGetValue((string)at["ParentID"] ?? "", out at)) list.Path.Insert(0, (string)at["Name"]);
                foreach (var s in db.Rows("select c.FolderPath, c.Title from djmdSongPlaylist s join djmdContent c on c.ID=s.ContentID " +
                    "where s.PlaylistID=? and s.rb_local_deleted=0 order by s.TrackNo", p["ID"]))
                {
                    string to, path = (string)s["FolderPath"] ?? "";
                    if (places.TryGetValue(path, out to)) list.Songs.Add(to);
                    else r.Skipped.Add(p["Name"] + ", " + s["Title"] + (File.Exists(path) ? ": in no linked folder" : ": its file is missing"));
                }
                lists.Add(list);
            }
            foreach (var same in lists.GroupBy(l => l.Key).Where(g => g.Count() > 1).ToList())
            {
                r.Skipped.Add(same.Key + ": two playlists have this name in the same place, so neither is carried. Rename one");
                lists.RemoveAll(l => same.Contains(l));
            }
            foreach (var folder in songs.Where(s => places.ContainsKey(Slashes(s.File))).GroupBy(s => s.Playlist))
            {
                Listed list = lists.OrderBy(l => l.Path.Count).FirstOrDefault(l => string.Equals(l.Path.Last(), folder.Key, StringComparison.OrdinalIgnoreCase));
                if (list == null) lists.Add(list = new Listed { Path = { folder.Key } });
                list.Songs.AddRange(folder.Select(s => places[Slashes(s.File)]));
            }
            foreach (Listed l in lists) l.Songs = l.Songs.Distinct().ToList();
            return lists;          // an empty one too: Import then names what is still in it on the laptop
        }

        // A path of the PC, its Windows user name and its account never leave it.
        static Carried Pack(Db db, string share, string id, LibrarySong song, List<string> files, LibraryResult r)
        {
            Carried c = new Carried { To = song.To,
                Rows = new Dictionary<string, List<Dictionary<string, object>>>(),
                Names = new Dictionary<string, Dictionary<string, object>>() };
            foreach (string t in SongTables)
                c.Rows[t] = db.Rows("select * from " + t + " where " + (t == "djmdContent" ? "ID" : "ContentID") +
                    "=? and +rb_local_deleted=0 order by +ID", id).ToList();      // "+": or it reads the whole table by ID
            foreach (string column in NameTables.Keys) PackName(db, c.Content, column, NameTables[column], c.Names);
            if (c.Names.ContainsKey("AlbumID")) PackName(db, c.Names["AlbumID"], "AlbumArtistID", "djmdArtist", c.Names);
            foreach (string gone in new[] { "FolderPath", "OrgFolderPath", "rb_LocalFolderPath", "DeviceID", "MasterDBID" })
                c.Content[gone] = null;
            c.Content["OrgFolderPath"] = "";
            c.Content["FileSize"] = new FileInfo(song.File).Length;      // his tag editor may have run since
            c.Rows["contentFile"].RemoveAll(f => !File.Exists(share + (string)f["Path"]));
            if (!Analysed(c.Content, c.Rows["contentFile"]))
            {
                r.Skipped.Add(song.To + ": not analysed on the PC yet");       // the song goes, its analysis follows
                c.Rows["contentFile"].RemoveAll(IsGrid);
                c.Content["Analysed"] = 0;
                c.Content["AnalysisDataPath"] = c.Content["AnalysisUpdated"] = null;
                c.Content["ContentLink"] = Number(c.Content["ContentLink"]) & 0xFF;
            }
            foreach (var f in c.Rows["contentFile"])
            {
                f["rb_local_path"] = f["rb_temp_path"] = null;
                files.Add(((string)f["Path"]).TrimStart('/'));
            }
            return c;
        }

        static long Number(object v) { return Convert.ToInt64(v ?? 0); }
        static bool IsGrid(Dictionary<string, object> file) { return ((string)file["Path"]).StartsWith(Anlz); }

        static bool Analysed(Dictionary<string, object> song, IEnumerable<Dictionary<string, object>> files)
        {
            return Number(song["Analysed"]) != 0 && !string.IsNullOrEmpty((string)song["AnalysisDataPath"])
                && new[] { ".DAT", ".EXT", ".2EX" }.All(e => files.Any(f => ((string)f["Path"]).EndsWith(e)));
        }

        // Another one when any of a song's analysis files changed: rekordbox keeps their Hash up to date, so no file is read for it.
        static string GridOf(IEnumerable<Dictionary<string, object>> files)
        {
            return Md5(Encoding.UTF8.GetBytes(string.Join(" ", files.Where(IsGrid).Select(f => Path.GetFileName((string)f["Path"]) + f["Hash"]).OrderBy(f => f, StringComparer.Ordinal))));
        }

        static void PackName(Db db, Dictionary<string, object> row, string column, string table,
            Dictionary<string, Dictionary<string, object>> names)
        {
            var hit = row[column] == null ? null : db.Rows("select * from " + table + " where ID=?", row[column]).FirstOrDefault();
            if (hit == null || hit[NameOf(table)] == null) row[column] = null;
            else names[column] = hit;
        }

        // ---- Laptop side

        // carried: the folder that holds the files of bundle + ".files". roots: each link's folder on this computer.
        // pcCues: his answers to earlier questions, by CueQuestion.Id: true takes the PC's cues, false keeps the laptop's. Null: nobody
        // pressed, so a rekordbox library that is not the one of last time is refused.
        // progress as in Export; once "Writing" is told, its answer no longer counts.
        public LibraryResult Import(string bundle, string carried, IDictionary<string, string> roots,
            IDictionary<string, bool> pcCues, Func<string, int, int, bool> progress)
        {
            LibraryResult r = new LibraryResult();
            List<string> fresh = new List<string>();       // files new in share, to take back when this run fails
            return Guarded(r, () =>
            {
                string reading = Path.Combine(state, "reading");
                Closed();
                Finish();
                Memory memory = Remember(), before = Remember();
                List<Step> steps = new List<Step>();
                List<Listed> lists;
                bool done = false;
                try
                {
                    string stamp = Snapshot(library, reading);
                    using (Db db = new Db(Path.Combine(reading, "master.db")))
                    {
                        string of = Of(db);
                        if (memory.Of != null && memory.Of != of)
                        {
                            if (pcCues == null) throw new IOException("This is a new rekordbox library. Press Sync once to bring your songs into it.");
                            memory.Forget(); before.Forget();       // nothing in this library is ours
                        }
                        memory.Of = before.Of = of;
                        lists = Prepare(db, bundle, carried, roots, pcCues, memory, steps, fresh, r, progress);
                    }
                    List<Step> going = steps.FindAll(Goes);
                    r.Added = going.Count(s => s.Add);
                    r.CuesTaken = going.Count - r.Added;
                    if (going.Count > 0 || lists.Exists(l => l.Add.Count > 0))
                    {
                        Closed();
                        Tell(progress, "Writing", 0, going.Count);
                        if (Stamp(library) != stamp) throw new IOException("rekordbox changed its library just now. Close it and try again.");
                        Change(r, Below(Staged), (db, nodes) =>
                        {
                            Write(db, nodes, bundle, steps, going, lists, memory);
                            // Before the commit: after a power cut Undo must still know every row that is ours.
                            Save(memory, before);
                        }, () => Tell(progress, "Checking", 0, going.Count, false), db =>
                        {
                            foreach (Step s in going) Check(db, s);
                            foreach (Listed l in lists) if (l.Add.Except(In(db, FindList(db, l, memory))).Any()) throw new IOException("a playlist did not read back as it was written");
                        }, () => Save(before, before));
                    }
                    done = true;
                    Save(memory, memory);
                }
                finally
                {
                    Drop(reading);
                    if (!r.Written) Clear(Staged);
                    if (!done && !r.Written) foreach (string f in fresh) Remove(f);
                }
            });
        }

        // Everything that can be found out or copied before the library is touched. Reads a copy of the library.
        List<Listed> Prepare(Db db, string bundle, string carried, IDictionary<string, string> roots, IDictionary<string, bool> pcCues,
            Memory memory, List<Step> steps, List<string> fresh, LibraryResult r, Func<string, int, int, bool> progress)
        {
            Whole(db);
            Head head = ReadHead(bundle);
            if (head.From == Computer(db)) throw new IOException("These songs come from this computer, so nothing is written into it.");
            Dictionary<string, string> mine = Columns(db);
            string other = head.Columns.Keys.FirstOrDefault(t => !mine.ContainsKey(t) || mine[t] != head.Columns[t]);
            if (other != null || head.Columns.Count != mine.Count)
                throw new IOException("rekordbox on this computer keeps its library in another form than on the PC (" + other +
                    "). Install the same rekordbox version on both.");
            if ((long)db.Value("select count(*) from djmdProperty") != 1 || db.Value(Counter) == null)
                throw new IOException("This rekordbox library was never used. Open rekordbox once, close it and try again.");
            NoCloud(db);
            if (XDocument.Load(Path.Combine(library, "masterPlaylists6.xml")).Root.Element("PLAYLISTS") == null)
                throw new IOException("rekordbox's list of playlists has another form than expected.");

            Dictionary<string, Dictionary<string, object>> byId = new Dictionary<string, Dictionary<string, object>>();
            var byPath = new Dictionary<string, Dictionary<string, object>>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in db.Rows("select ID, UUID, FolderPath, FileNameL, FileSize, Analysed, AnalysisDataPath, ContentLink, " +
                "(select count(*) from djmdCue q where q.ContentID=c.ID) Cues from djmdContent c"))
            {
                byId[(string)e["ID"]] = e;
                if (e["FolderPath"] != null) byPath[Slashes((string)e["FolderPath"])] = e;
            }
            ILookup<string, Dictionary<string, object>> byName = byId.Values.Where(e => e["FileNameL"] != null)
                .ToLookup(e => e["FileNameL"] + "\t" + e["FileSize"], StringComparer.OrdinalIgnoreCase);

            // Gone one by one, he took them out here. All at once, it can also be an old copy of the library that he put back.
            HashSet<string> theirIds = new HashSet<string>(head.Ids);
            List<KeyValuePair<string, string>> known = memory.Ids.Where(x => theirIds.Contains(x.Key)).ToList();
            string allGone = "gone " + Md5(Encoding.UTF8.GetBytes(string.Join(" ", known.Select(x => x.Value))));
            if (known.Any(x => byId.ContainsKey(x.Value))) memory.Kept = "";
            else if (known.Count > 1 && memory.Kept == "")
            {
                bool back;
                if (pcCues == null || !pcCues.TryGetValue(allGone, out back))
                {
                    r.Questions.Add(new CueQuestion { Id = allGone, Gone = known.Count, PcDate = "", LaptopDate = "",
                        Song = "all " + known.Count.ToString("N0", CultureInfo.InvariantCulture) + " songs from the PC are gone from rekordbox here" });
                    return new List<Listed>();
                }
                if (back) { memory.Forget(); known.Clear(); }
                else memory.Kept = "no";
            }
            Dictionary<string, string> owners = new Dictionary<string, string>();       // the PC's ID, by the ID here that is taken by it
            foreach (var x in known) owners[x.Value] = x.Key;

            var analysis = db.Rows("select ContentID, Path, Hash, updated_at from contentFile").Where(IsGrid).ToLookup(f => (string)f["ContentID"]);

            // Nothing here points to a missing file on its own: Music took the song away because it is gone on the PC.
            foreach (string root in roots.Values)
                foreach (string gone in byPath.Keys.Where(p => p.StartsWith(Slashes(Path.GetFullPath(root)).TrimEnd('/') + "/",
                    StringComparison.OrdinalIgnoreCase) && !File.Exists(p))) r.Skipped.Add(Path.GetFileName(gone) + ": still in rekordbox here, but its file is gone (see Removed songs)");

            Dictionary<string, string> ids = new Dictionary<string, string>();       // the laptop's, by Carried.To
            HashSet<string> added = new HashSet<string>();
            int at = 0;
            foreach (Carried c in Songs(bundle))
            {
                Tell(progress, "Copying the analysis", at++, head.Songs);
                Step s = new Step();
                steps.Add(s);
                string why = Place(c, roots, s), pcId = (string)c.Content["ID"], now = "", before = "", ours, owner;
                Dictionary<string, object> hit = null;
                Dictionary<string, byte[]> bytes = new Dictionary<string, byte[]>();
                string theirs = GridOf(c.Rows["contentFile"]) + " " + c.Content["FileSize"], here = "";
                bool theirCues = false, pcGrid = false, myGrid = false, apart = !c.Rows["contentFile"].Any(IsGrid);       // apart: the PC has no grid for this file
                if (why == null)
                {
                    string name = Path.GetFileName(s.Path), size = "\t" + c.Content["FileSize"];
                    if (memory.Ids.TryGetValue(pcId, out ours)) byId.TryGetValue(ours, out hit);
                    bool taken = hit == null && byId.TryGetValue(pcId, out hit) && (string)hit["UUID"] != (string)c.Content["UUID"];
                    if (taken) hit = null;
                    if (hit == null) byPath.TryGetValue(s.Path, out hit);
                    // Not the entry of another song of the PC: he may have one file in two folders, and both come.
                    if (hit == null) hit = byName[name + size].Concat(byName[c.Content["FileNameL"] + size])
                        .Where(e => !theirIds.Contains((string)e["ID"]) && SizeOf((string)e["FolderPath"]) == Number(c.Content["FileSize"])).OrderByDescending(e => (long)e["Cues"]).FirstOrDefault();
                    if (hit == null && taken) why = "another song has its number in this rekordbox";
                    if (hit == null && ours != null) why = "you took it out of rekordbox here, so it stays out";
                    if (hit != null && !File.Exists((string)hit["FolderPath"]))
                        why = "is in this rekordbox, but the file it points to is missing";
                    s.Add = hit == null;
                    s.Id = (string)(hit ?? c.Content)["ID"];
                    s.Uuid = (string)(hit ?? c.Content)["UUID"];
                    if (why == null && owners.TryGetValue(s.Id, out owner) && owner != pcId) why = "looks the same as another song of the PC, which is in rekordbox here already";
                    s.Cues = Cues(c.Rows["djmdCue"]);
                    if (!s.Add)
                    {
                        now = CuesOf(db, s.Id);
                        if (!memory.Cues.TryGetValue(s.Id, out before)) before = "";
                    }
                    theirCues = s.Cues != now && s.Cues != before;
                    if (why == null && !s.Add)
                    {
                        here = GridOf(analysis[s.Id]);
                        bool lacks = !Analysed(hit, analysis[s.Id]) || (Number(c.Content["ContentLink"]) & ~Number(hit["ContentLink"]) & Parts) != 0;
                        string agreed;
                        if (memory.Grids.TryGetValue(s.Id, out agreed))
                        {
                            pcGrid = agreed.Split('\t')[0] != theirs;
                            myGrid = agreed.Split('\t')[1] != here;
                            lacks = false;
                        }
                        else
                        {
                            pcGrid = true;
                            myGrid = !lacks || (Number(hit["Analysed"]) & Edited) != 0;
                        }
                        if (apart) pcGrid = myGrid = false;
                        // Cues only count on the grid and the file they were set on.
                        if ((theirCues || pcGrid || myGrid) && new FileInfo((string)hit["FolderPath"]).Length != Number(c.Content["FileSize"]))
                        {
                            const string Other = "here it is another file, so the PC's hot cues and beat grid do not fit it";
                            if (theirCues) why = Other;
                            else r.Skipped.Add(c.To + ": " + Other);
                            apart = true;
                            pcGrid = myGrid = false;
                        }
                        else if (apart && theirCues && agreed != null) why = "its analysis is not whole on the PC, so its new hot cues wait for it";
                        else if (pcGrid || myGrid)
                        {
                            why = ReadFiles(c, carried, s, bytes);
                            if (why == null && pcGrid && myGrid && !lacks && SameBeats(bytes, analysis[s.Id])) pcGrid = myGrid = false;
                        }
                    }
                    if (why == null && s.Add) why = ReadFiles(c, carried, s, bytes);
                }
                if (why != null)
                {
                    r.Skipped.Add(c.To + ": " + why);
                    steps.Remove(s);
                    steps.Add(null);           // keeps step i beside line i
                    continue;
                }
                memory.Ids[pcId] = s.Id;
                owners[s.Id] = pcId;
                if (!s.Add) r.Matched.Add(c.To);
                if (s.Add)
                {
                    memory.Rows.Add("djmdContent\t" + s.Id);
                    here = GridOf(s.Files.Values);
                    foreach (var f in bytes) PutFile((string)s.Files[f.Key]["rb_local_path"], f.Value, memory, fresh);
                }
                // Cues sit on the grid: the two are taken together, kept together and asked together.
                bool pc = theirCues || pcGrid, my = s.Cues != now && now != before || myGrid,
                    yes = false, grids = pcGrid || myGrid;
                string question = s.Id + " " + Md5(Encoding.UTF8.GetBytes(s.Cues + "\n" + now + "\n" + theirs + "\n" + here));
                if (pc && !my && !(theirCues && s.Cues == "")) yes = true;
                else if (my && !pc) r.LaptopCues.Add(c.To);
                else if (pc && (pcCues == null || !pcCues.TryGetValue(question, out yes)))
                    r.Questions.Add(new CueQuestion { Id = question, Song = c.To, PcCues = Count(s.Cues), LaptopCues = Count(now), Grid = grids,
                        PcDate = LastDate(c.Rows["contentCue"].Concat(c.Rows["contentFile"].Where(f => grids && IsGrid(f)))),
                        LaptopDate = LastDate(db.Rows("select updated_at from contentCue where ContentID=?", s.Id).Concat(analysis[s.Id].Where(f => grids))) });
                else if (pc && !yes)
                {
                    memory.Cues[s.Id] = s.Cues;       // settled until the PC's change again
                    if (!apart) memory.Grids[s.Id] = theirs + "\t" + (grids ? "" : here);
                }
                if (yes || !pc && !my)
                {
                    s.TakeCues = yes;
                    s.TakeGrid = yes && !s.Add && bytes.Count > 0;
                    if (s.TakeGrid) StageGrid(s, bytes, analysis[s.Id], memory);
                    memory.Cues[s.Id] = s.Cues;
                    if (!apart) memory.Grids[s.Id] = theirs + "\t" + (s.TakeGrid ? GridOf(s.Files.Values) : here);
                }
                ids[c.To] = s.Id;
                if (s.Add) added.Add(s.Id);
            }
            if (at != head.Songs) throw new IOException("The list of songs has not arrived whole. Try again in a moment.");
            foreach (Listed l in head.Playlists)
            {
                string list = FindList(db, l, memory);
                if (list == null && memory.Lists.ContainsKey(l.Key))
                {
                    r.Skipped.Add(l.Key + ": you deleted this playlist here, so it stays out");
                    continue;
                }
                HashSet<string> there = In(db, list);
                l.Order = l.Songs.Where(ids.ContainsKey).Select(to => ids[to]).ToList();
                foreach (var s in ids.Where(s => there.Contains(s.Value) && memory.Pairs.Contains(s.Value + "\t" + l.Key) && !l.Order.Contains(s.Value)))
                    r.Skipped.Add(l.Key + ", " + s.Key + ": no longer in this playlist on the PC, still in it here");
                foreach (string id in l.Order)
                    if ((memory.Pairs.Add(id + "\t" + l.Key) | added.Contains(id)) && there.Add(id)) l.Add.Add(id);
            }
            return head.Playlists;
        }

        // Sets the song's path here, or says why it cannot come in. The bundle came from outside, so its paths are checked.
        static string Place(Carried c, IDictionary<string, string> roots, Step s)
        {
            string[] to = c.To.Split(new[] { '/' }, 2);
            string root, path;
            if (to.Length != 2 || !roots.TryGetValue(to[0], out root)) return "its folder is not linked on this computer";
            root = Path.GetFullPath(root).TrimEnd('\\') + "\\";
            try { path = Path.GetFullPath(root + to[1]); }
            catch (PathTooLongException) { return "its name is too long for Windows in that folder"; }
            if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return "its place leads outside the folder";
            FileInfo f = new FileInfo(path);
            if (!f.Exists || f.Length != Convert.ToInt64(c.Content["FileSize"])) return "the song has not arrived yet";
            s.Path = Slashes(path);
            return null;
        }

        // Reads the song's analysis, and for a new song its artwork, as it must be here. rekordbox notes the song's file name inside each
        // analysis file, and names its folder and its row after the song's UUID.
        string ReadFiles(Carried c, string carried, Step s, Dictionary<string, byte[]> bytes)
        {
            string pc = (string)c.Content["UUID"];
            Func<string, string, string> ours = (text, slash) => text.Replace(pc, s.Uuid).Replace(pc.Insert(3, slash), s.Uuid.Insert(3, slash));
            foreach (var row in c.Rows["contentFile"].Where(f => s.Add || IsGrid(f)))
            {
                string path = (string)row["Path"], from = carried + path, to = Path.GetFullPath(share + ours(path, "/"));
                if (!path.StartsWith("/PIONEER/") || !to.StartsWith(Path.GetFullPath(share + "/PIONEER/"), StringComparison.OrdinalIgnoreCase))
                    return "its analysis leads outside rekordbox's folder";
                if (!File.Exists(from)) return "its analysis has not arrived yet";
                byte[] d = File.ReadAllBytes(from);
                if (Md5(d) != (string)row["Hash"])
                {
                    try { File.Delete(from); }          // or it would never be fetched again
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                    return "its analysis has not arrived whole";
                }
                bytes[path] = d = Rename(d, Path.GetFileName(s.Path));
                s.Files[path] = new Dictionary<string, object> { { "ID", ours((string)row["ID"], "%2F") }, { "ContentID", s.Id }, { "Path", ours(path, "/") },
                    { "Hash", Md5(d) }, { "Size", d.Length }, { "rb_local_path", to } };
            }
            return null;
        }

        static void PutFile(string to, byte[] d, Memory memory, List<string> fresh)
        {
            memory.Files.Add(to);
            if (!File.Exists(to)) fresh.Add(to);
            else if (Md5(File.ReadAllBytes(to)) == Md5(d)) return;
            Music.Write(to, d);
        }

        // For a song that is here already: the files wait beside the library until it is written. Of a song that was his before, the first
        // ones are kept for Undo.
        void StageGrid(Step s, Dictionary<string, byte[]> bytes, IEnumerable<Dictionary<string, object>> rows, Memory memory)
        {
            if (!memory.Rows.Contains("djmdContent\t" + s.Id) && !memory.OldGrids.ContainsKey(s.Id))
                foreach (var f in rows.Where(f => File.Exists(share + f["Path"]))) Music.Write(Replaced + f["Path"], File.ReadAllBytes(share + f["Path"]));
            foreach (var f in bytes)
            {
                string path = (string)s.Files[f.Key]["Path"], to = (string)s.Files[f.Key]["rb_local_path"];
                if (!File.Exists(to)) memory.Files.Add(to);
                Music.Write(Staged + path, f.Value);
            }
        }

        // Both computers analysed the song alike.
        bool SameBeats(Dictionary<string, byte[]> bytes, IEnumerable<Dictionary<string, object>> rows)
        {
            string file = share + rows.Where(f => ((string)f["Path"]).EndsWith(".DAT")).Select(f => (string)f["Path"]).FirstOrDefault();
            Func<byte[], string> beats = d => { int at = Tag(d, "PQTZ"); return at < 0 ? "" : Convert.ToBase64String(d, at, Big(d, at + 8, 4)); };
            return File.Exists(file) && beats(File.ReadAllBytes(file)) == beats(bytes.First(b => b.Key.EndsWith(".DAT")).Value);
        }

        static void Write(Db db, XElement nodes, string bundle, List<Step> steps, List<Step> going, List<Listed> lists, Memory memory)
        {
            long usn = (long)db.Value(Counter);
            string now = Now();
            var owner = db.Rows("select DBID, DeviceID from djmdProperty").First();
            int i = 0;
            foreach (Carried c in Songs(bundle, steps))
            {
                Step s = going[i++];
                string left;
                bool untouched = s.Add || memory.Usn.TryGetValue(s.Id, out left) && left == UsnOf(db, s.Id);
                if (s.Add)
                {
                    foreach (string column in NameTables.Keys) c.Content[column] = NameId(db, c, column, NameTables[column], memory, ref usn);
                    c.Content["FolderPath"] = s.Path;
                    c.Content["FileNameL"] = Path.GetFileName(s.Path);
                    c.Content["DeviceID"] = owner["DeviceID"];
                    c.Content["MasterDBID"] = owner["DBID"];
                    Insert(db, "djmdContent", c.Content, ref usn);
                }
                else if (!memory.Rows.Contains("djmdContent\t" + s.Id))          // his before: for Undo
                {
                    if (!memory.Old.ContainsKey(s.Id)) memory.Old[s.Id] = Json().Serialize(
                        CueTables.ToDictionary(t => t, t => db.Rows("select * from " + t + " where ContentID=?", s.Id).ToList()));
                    if (s.TakeGrid && !memory.OldGrids.ContainsKey(s.Id)) memory.OldGrids[s.Id] = Json().Serialize(new Dictionary<string, object> {
                        { "djmdContent", db.Rows("select " + string.Join(",", GridColumns) + " from djmdContent where ID=?", s.Id).ToList() },
                        { "contentFile", db.Rows("select * from contentFile where ContentID=?", s.Id).Where(IsGrid).ToList() },
                        { "djmdMixerParam", db.Rows("select * from djmdMixerParam where ContentID=?", s.Id).ToList() } });
                }
                if (s.Add || s.TakeGrid)
                {
                    c.Rows["contentFile"].RemoveAll(f => !s.Files.ContainsKey((string)f["Path"]));
                    foreach (var row in c.Rows["contentFile"]) foreach (var f in s.Files[(string)row["Path"]]) row[f.Key] = f.Value;
                    foreach (var row in c.Rows["djmdMixerParam"]) row["ContentID"] = s.Id;
                    if (s.TakeGrid)
                    {
                        // The key he may have put right here stays.
                        c.Content["KeyID"] = db.Value("select k.ID from djmdContent c join djmdKey k on k.ID=c.KeyID where c.ID=?", s.Id)
                            ?? NameId(db, c, "KeyID", NameTables["KeyID"], memory, ref usn);
                        c.Content["AnalysisDataPath"] = c.Rows["contentFile"].Select(f => (string)f["Path"]).First(p => p.EndsWith(".DAT"));
                    }
                    PutGrid(db, s.Id, c.Rows, ref usn);
                }
                string id = (string)c.Content["ID"], uuid = (string)c.Content["UUID"];
                foreach (var row in c.Rows["djmdCue"]) { row["ContentID"] = s.Id; row["ContentUUID"] = s.Uuid; }
                foreach (var row in c.Rows["contentCue"])
                {
                    row["ID"] = s.Uuid; row["ContentID"] = s.Id;
                    row["Cues"] = ((string)row["Cues"] ?? "").Replace("\"ContentID\":\"" + id + "\"", "\"ContentID\":\"" + s.Id + "\"")
                        .Replace("\"ContentUUID\":\"" + uuid + "\"", "\"ContentUUID\":\"" + s.Uuid + "\"");
                }
                PutCues(db, s.Id, c.Rows, ref usn);
                if (!s.Add) db.Run(CuesChanged, now, ++usn, s.Id);
                if (untouched) memory.Usn[s.Id] = UsnOf(db, s.Id);
            }
            foreach (Listed l in lists.Where(l => l.Add.Count > 0))
            {
                string list = OpenList(db, nodes, l, now, memory, ref usn);
                foreach (string song in l.Add)
                {
                    // Behind the nearest song before it on the PC that is here too, else before the nearest one after it, else at the end.
                    int place = l.Order.IndexOf(song);
                    object before = l.Order.Take(place).Reverse().Select(x => db.Value(PlaceOf, list, x)).FirstOrDefault(x => x != null), after = before != null ? null
                        : l.Order.Skip(place + 1).Select(x => db.Value(PlaceOf, list, x)).FirstOrDefault(x => x != null);
                    long at = before != null ? (long)before + 1 : (long)(after ?? db.Value("select coalesce(max(TrackNo),0)+1 from djmdSongPlaylist where PlaylistID=?", list));
                    foreach (var later in db.Rows("select ID from djmdSongPlaylist where PlaylistID=? and TrackNo>=?", list, at).ToList())
                        db.Run("update djmdSongPlaylist set TrackNo=TrackNo+1, updated_at=?, rb_local_usn=? where ID=?", now, ++usn, later["ID"]);
                    string id = Guid.NewGuid().ToString();
                    Insert(db, "djmdSongPlaylist", new Dictionary<string, object> { { "ID", id }, { "UUID", Guid.NewGuid().ToString() },
                        { "PlaylistID", list }, { "ContentID", song }, { "TrackNo", at }, { "rb_local_usn", 0 },
                        { "created_at", now }, { "updated_at", now } }, ref usn);
                    memory.Rows.Add("djmdSongPlaylist\t" + id);
                }
            }
            db.Run("update agentRegistry set int_1=?, updated_at=? where registry_id='localUpdateCount'", usn, now);
        }

        const string PlaceOf = "select max(TrackNo) from djmdSongPlaylist where PlaylistID=? and ContentID=?";
        const string CuesChanged = "update djmdContent set CueUpdated=cast(coalesce(CueUpdated,0)+1 as text), updated_at=?, rb_local_usn=? where ID=?";

        // The song's analysis becomes these rows; its artwork stays.
        static void PutGrid(Db db, string id, Dictionary<string, List<Dictionary<string, object>>> rows, ref long usn)
        {
            db.Run("update djmdContent set " + string.Join(",", GridColumns.Select(k => k + "=?")) + " where ID=?",
                GridColumns.Select(k => rows["djmdContent"][0][k]).Concat(new object[] { id }).ToArray());
            db.Run("delete from contentFile where ContentID=? and Path like '" + Anlz + "%'", id);
            db.Run("delete from djmdMixerParam where ContentID=?", id);
            foreach (var row in rows["djmdMixerParam"]) row["ID"] = FreeId(db, "djmdMixerParam", (string)row["ID"]);
            foreach (string t in new[] { "djmdMixerParam", "contentFile" }) foreach (var row in rows[t]) Insert(db, t, row, ref usn);
        }

        // The song's cues become these rows.
        static void PutCues(Db db, string id, Dictionary<string, List<Dictionary<string, object>>> rows, ref long usn)
        {
            foreach (string t in CueTables)
            {
                db.Run("delete from " + t + " where ContentID=?", id);
                foreach (var row in rows[t]) Insert(db, t, row, ref usn);
            }
        }

        // The same name on this computer, or the PC's row put in.
        static object NameId(Db db, Carried c, string column, string table, Memory memory, ref long usn)
        {
            Dictionary<string, object> row;
            if (!c.Names.TryGetValue(column, out row)) return null;
            object hit = db.Value("select ID from " + table + " where " + NameOf(table) + "=? limit 1", row[NameOf(table)]);
            if (hit != null) return hit;
            if (table == "djmdAlbum") row["AlbumArtistID"] = NameId(db, c, "AlbumArtistID", "djmdArtist", memory, ref usn);
            row["ID"] = FreeId(db, table, (string)row["ID"]);
            Insert(db, table, row, ref usn);
            memory.Rows.Add(table + "\t" + row["ID"]);
            return row["ID"];
        }

        static string OpenList(Db db, XElement nodes, Listed l, string now, Memory memory, ref long usn)
        {
            string id = FindList(db, l, memory);
            if (id == null)
            {
                id = "root";
                for (int i = 0; i < l.Path.Count; i++)
                {
                    string parent = id;
                    int kind = i < l.Path.Count - 1 ? 1 : 0;
                    id = (string)db.Value(ListIn, l.Path[i], parent, kind);
                    if (id != null) continue;
                    id = FreeId(db, "djmdPlaylist", null);
                    Insert(db, "djmdPlaylist", new Dictionary<string, object> { { "ID", id }, { "UUID", Guid.NewGuid().ToString() },
                        { "Name", l.Path[i] }, { "Attribute", kind }, { "ParentID", parent }, { "rb_local_usn", 0 }, { "created_at", now },
                        { "Seq", 1 + (long)db.Value("select coalesce(max(Seq),0) from djmdPlaylist where ParentID=?", parent) } }, ref usn);
                    memory.Rows.Add("djmdPlaylist\t" + id);
                    Touch(db, nodes, id, now);
                }
            }
            memory.Lists[l.Key] = id;
            Touch(db, nodes, id, now);
            return id;
        }

        // rekordbox keeps each playlist's place and time in masterPlaylists6.xml too.
        static void Touch(Db db, XElement nodes, string id, string now)
        {
            db.Run("update djmdPlaylist set updated_at=? where ID=?", now, id);
            var p = db.Rows("select ParentID, Attribute from djmdPlaylist where ID=?", id).First();
            XElement node = nodes.Elements("NODE").FirstOrDefault(n => (string)n.Attribute("Id") == Hex(id));
            if (node == null)
            {
                node = new XElement("NODE", new XAttribute("Id", Hex(id)), new XAttribute("ParentId", (string)p["ParentID"] == "root" ? "0"
                    : Hex((string)p["ParentID"])), new XAttribute("Attribute", p["Attribute"]),
                    new XAttribute("Timestamp", "0"), new XAttribute("Lib_Type", "0"), new XAttribute("CheckType", "0"));
                nodes.Add("  ", node, "\n  ");
            }
            node.SetAttributeValue("Timestamp", (long)(DateTimeOffset.Parse(now, CultureInfo.InvariantCulture).UtcDateTime
                - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds);
        }

        static string Hex(string id) { return long.Parse(id, CultureInfo.InvariantCulture).ToString("X"); }

        const string ListIn = "select ID from djmdPlaylist where Name=? and ParentID=? and Attribute=? limit 1";

        // The one used last time, wherever he moved it since, or the one in the same place. Null: none.
        static string FindList(Db db, Listed l, Memory memory)
        {
            string id;
            if (memory.Lists.TryGetValue(l.Key, out id) && db.Value("select 1 from djmdPlaylist where ID=?", id) != null) return id;
            id = "root";
            for (int i = 0; i < l.Path.Count && id != null; i++) id = (string)db.Value(ListIn, l.Path[i], id, i < l.Path.Count - 1 ? 1 : 0);
            return id;
        }

        static HashSet<string> In(Db db, string list)
        {
            return new HashSet<string>(db.Rows("select ContentID from djmdSongPlaylist where PlaylistID=?", list).Select(s => (string)s["ContentID"]));
        }

        static void Insert(Db db, string table, Dictionary<string, object> row, ref long usn)
        {
            if (row["rb_local_usn"] != null) row["rb_local_usn"] = ++usn;      // rekordbox leaves it empty on cues
            if (!row.ContainsKey("updated_at")) row["updated_at"] = row["created_at"];
            // The PC's library may have been in the cloud once; this one is not.
            if (row.ContainsKey("usn")) row["usn"] = null;
            if (row.ContainsKey("rb_local_synced")) row["rb_local_synced"] = 0;
            db.Run("insert into " + table + " (" + string.Join(",", row.Keys) + ") values (" +
                string.Join(",", row.Keys.Select(k => "?")) + ")", row.Values.ToArray());
        }

        // Follows every link of one song in the written library.
        static void Check(Db db, Step s)
        {
            var c = db.Rows("select * from djmdContent where ID=?", s.Id).FirstOrDefault();
            bool ok = c != null && File.Exists((string)c["FolderPath"]);
            if (ok) ok = Cues(db.Rows("select * from djmdCue where ContentID=? and ContentUUID=?", s.Id, s.Uuid)) == s.Cues;
            if (ok && s.Add)
            {
                ok = new FileInfo((string)c["FolderPath"]).Length == Convert.ToInt64(c["FileSize"]);
                foreach (var n in NameTables)
                    ok &= c[n.Key] == null || db.Value("select 1 from " + n.Value + " where ID=?", c[n.Key]) != null;
            }
            if (ok && (s.Add || s.TakeGrid)) foreach (var f in s.Files.Values)
            {
                FileInfo file = new FileInfo((string)f["rb_local_path"]);
                ok &= file.Exists && file.Length == (int)f["Size"] && (string)db.Value("select Hash from contentFile where ID=?", f["ID"]) == (string)f["Hash"];
                if (ok && s.TakeGrid) ok = Md5(File.ReadAllBytes(file.FullName)) == (string)f["Hash"];
            }
            if (!ok) throw new IOException("a song did not read back as it was written");
        }

        // Takes out every song, name, playlist and file that Import put in, unless he uses it for something else by now, and puts back
        // the cues and the analysis it replaced. A song whose cues or grid he changed since is his: it stays, named in LaptopCues. So does
        // one that he uses himself, in a playlist, by playing it or elsewhere, or did anything else with, as rating it: named in Skipped.
        // shortcut: later track numbers in a playlist keep the gap a removed song leaves, renumber if rekordbox minds.
        public LibraryResult Undo()
        {
            LibraryResult r = new LibraryResult();
            return Guarded(r, () =>
            {
                Memory memory = Remember(), left = new Memory { Of = memory.Of };       // left: his own cues that could not go back yet
                if (memory.Rows.Count + memory.Old.Count == 0)
                {
                    if (memory.Of != null) File.Delete(Path.Combine(state, "library.txt"));      // or its "id" lines let Auto import again
                    return;
                }
                Closed();
                Finish();
                Change(r, Below(Replaced), (db, nodes) =>
                {
                    NoCloud(db);
                    if (memory.Of != null && memory.Of != Of(db)) throw new IOException("this is another rekordbox library than the one that got the songs");
                    List<string> tables = db.Rows("select m.name from sqlite_master m, pragma_table_info(m.name) p where m.type='table' " +
                        "and p.name='ContentID'").Select(x => (string)x["name"]).ToList();
                    ILookup<string, string> ours = memory.Rows.Select(x => x.Split('\t')).ToLookup(x => x[0], x => x[1]);
                    long usn = (long)db.Value(Counter);
                    string now = Now(), was, grid, usnLeft;
                    HashSet<string> stay = new HashSet<string>();
                    foreach (string id in ours["djmdContent"].Concat(memory.Old.Keys))
                    {
                        string name = (string)db.Value("select FileNameL from djmdContent where ID=?", id);
                        if (name == null) continue;                    // he took it out himself
                        memory.Cues.TryGetValue(id, out was);
                        memory.Grids.TryGetValue(id, out grid);
                        if (CuesOf(db, id) != (was ?? "") || grid != null && grid.Split('\t')[1] != GridOf(db.Rows("select Path, Hash from contentFile where ContentID=?", id)))
                        {
                            r.LaptopCues.Add(name);
                            if (!memory.Old.ContainsKey(id)) { stay.Add(id); continue; }
                            left.Old[id] = memory.Old[id];
                            left.Cues[id] = was;
                            if (grid != null) left.Grids[id] = grid;
                            if (memory.OldGrids.ContainsKey(id)) left.OldGrids[id] = memory.OldGrids[id];
                            continue;
                        }
                        if (memory.Old.ContainsKey(id))
                        {
                            PutCues(db, id, Json().Deserialize<Dictionary<string, List<Dictionary<string, object>>>>(memory.Old[id]), ref usn);
                            if (memory.OldGrids.ContainsKey(id))
                            {
                                var rows = Json().Deserialize<Dictionary<string, List<Dictionary<string, object>>>>(memory.OldGrids[id]);
                                foreach (var f in rows["contentFile"].Where(f => File.Exists(Replaced + f["Path"]))) Music.Write(Staged + f["Path"], File.ReadAllBytes(Replaced + f["Path"]));
                                PutGrid(db, id, rows, ref usn);
                            }
                            db.Run(CuesChanged, now, ++usn, id);
                            continue;
                        }
                        string used = tables.Where(t => t.StartsWith("djmdSong")).FirstOrDefault(t => db.Rows("select ID from " + t + " where ContentID=?", id)
                            .Any(x => !memory.Rows.Contains(t + "\t" + x["ID"])));
                        if (used != null || memory.Usn.TryGetValue(id, out usnLeft) && usnLeft != UsnOf(db, id))
                        {
                            stay.Add(id);
                            r.Skipped.Add(name + ": stays, because " + (used == "djmdSongPlaylist" ? "it is in a playlist of yours" : used == "djmdSongHistory" ? "you played it here" : used == null ? "you changed it here"
                                : "you use it in rekordbox here"));
                            continue;
                        }
                        foreach (string t in tables) db.Run("delete from " + t + " where ContentID=?", id);
                        db.Run("delete from djmdContent where ID=?", id);
                        r.Removed++;
                    }
                    foreach (string id in ours["djmdSongPlaylist"])
                        if (!stay.Contains((string)db.Value("select ContentID from djmdSongPlaylist where ID=?", id) ?? "")) db.Run("delete from djmdSongPlaylist where ID=?", id);
                    // Albums first: they point to artists.
                    foreach (string t in new[] { "djmdAlbum", "djmdArtist", "djmdGenre", "djmdKey", "djmdLabel" })
                        foreach (string id in ours[t])
                            db.Run("delete from " + t + " where ID=?1 and not exists (select 1 from djmdContent where ?1 in (" +
                                string.Join(",", NameTables.Where(n => n.Value == t).Select(n => n.Key)) + "))" +
                                (t == "djmdArtist" ? " and not exists (select 1 from djmdAlbum where AlbumArtistID=?1)" : ""), id);
                    foreach (string id in ours["djmdPlaylist"].Reverse())       // folders last
                    {
                        if (db.Value("select 1 from djmdSongPlaylist where PlaylistID=?1 union select 1 from djmdPlaylist where ParentID=?1", id) != null) continue;
                        db.Run("delete from djmdPlaylist where ID=?", id);
                        nodes.Elements("NODE").Where(n => (string)n.Attribute("Id") == Hex(id)).Remove();
                    }
                    foreach (var f in db.Rows("select ContentID, rb_local_path from contentFile where rb_local_path is not null"))
                        if (memory.Files.Remove((string)f["rb_local_path"]) && left.OldGrids.ContainsKey((string)f["ContentID"])) left.Files.Add((string)f["rb_local_path"]);
                    db.Run("update agentRegistry set int_1=?, updated_at=? where registry_id='localUpdateCount'", usn + 1, now);
                }, () => { }, db => { }, () => { });
                foreach (string f in memory.Files) Remove(f);
                if (left.OldGrids.Count == 0) Clear(Replaced);
                if (left.Old.Count > 0) Save(left, left);
                else File.Delete(Path.Combine(state, "library.txt"));
            });
        }

        // After a crash between the library and its analysis files: those whose Hash the library holds are ours to put in, others never were.
        void Finish()
        {
            if (!Directory.Exists(Staged)) return;
            string reading = Path.Combine(state, "reading");
            try
            {
                Snapshot(library, reading);
                using (Db db = new Db(Path.Combine(reading, "master.db")))
                    foreach (string f in Below(Staged))
                    {
                        byte[] d = File.ReadAllBytes(Path.Combine(Staged, f));
                        if ((string)db.Value("select Hash from contentFile where Path=?", "/" + Slashes(f)) == Md5(d)) Music.Write(Path.Combine(share, f), d);
                    }
            }
            finally { Drop(reading); }
            Clear(Staged);
        }

        static List<string> Below(string dir)
        {
            return !Directory.Exists(dir) ? new List<string>() : Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Select(f => f.Substring(dir.Length + 1)).ToList();
        }

        // Only folders of ours.
        static void Clear(string dir) { if (Directory.Exists(dir)) Directory.Delete(dir, true); }

        // Backup, one transaction, the list of playlists, the Staged files, a look at the result; when any of it fails, the backup goes back.
        // grids: the analysis files, below share, that may be replaced.
        void Change(LibraryResult r, List<string> grids, Action<Db, XElement> write, Action written, Action<Db> check, Action failed)
        {
            string master = Path.Combine(library, "master.db"), list = Path.Combine(library, "masterPlaylists6.xml");
            // " keep" until all went well: the way back that did not work must never be cleared away as an old one.
            string done = Path.Combine(state, "backups", DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss.fff", CultureInfo.InvariantCulture)), backup = done + " keep";
            Dictionary<string, string> live = LibraryFiles.ToDictionary(f => f, f => Path.Combine(library, f));       // by its name in the backup
            foreach (string f in grids) live[f] = Path.Combine(share, f);
            Room(live.Values.Where(File.Exists).Sum(f => new FileInfo(f).Length), state, library, share);
            Dictionary<string, string> sums = Backup(backup, live);
            try
            {
                XDocument xml = XDocument.Load(list, LoadOptions.PreserveWhitespace);
                using (Db db = new Db(master))
                {
                    db.Run("begin immediate");
                    write(db, xml.Root.Element("PLAYLISTS"));
                    Closed();
                    MemoryStream text = new MemoryStream();
                    using (StreamWriter w = new StreamWriter(text)) xml.Save(w, SaveOptions.DisableFormatting);
                    r.Written = true;                   // from here on the backup is the way back
                    // Before the commit: a playlist that the library has and this list does not would never be put right.
                    Music.Write(list, text.ToArray());
                    db.Run("commit");
                }
                foreach (string f in Below(Staged)) Music.Write(Path.Combine(share, f), File.ReadAllBytes(Path.Combine(Staged, f)));
                written();
                using (Db db = new Db(master)) { Whole(db); check(db); }
                Clear(Staged);
            }
            catch (Exception e)
            {
                if (r.Written) Restore(backup, sums, live);
                r.Written = false;
                failed();
                DropBackup(backup);             // the library is as this copy again
                throw new IOException("Writing did not work (" + e.Message + "). The library is as it was before.", e);
            }
            r.Backup = backup;
            // One that cannot go now goes next time.
            try
            {
                Directory.Move(backup, done);
                r.Backup = done;
                List<string> all = Directory.GetDirectories(Path.GetDirectoryName(backup)).Select(Path.GetFileName)
                    .Where(d => Regex.IsMatch(d, @"^\d{4}-\d\d-\d\d \d\d\.\d\d\.\d\d\.\d{3}$")).OrderByDescending(d => d, StringComparer.Ordinal).ToList();
                string since = DateTime.Now.AddDays(1 - Days).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                IEnumerable<string> lastOfDay = all.GroupBy(d => d.Substring(0, 10)).Where(g => string.CompareOrdinal(g.Key, since) >= 0).Select(g => g.First());
                // Never the oldest: the one copy from before our first write.
                foreach (string old in all.Take(all.Count - 1).Skip(Backups).Except(lastOfDay)) DropBackup(Path.Combine(Path.GetDirectoryName(backup), old));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        // The Md5 of each file, read back from the copy.
        static Dictionary<string, string> Backup(string dir, Dictionary<string, string> live)
        {
            Directory.CreateDirectory(dir);
            Dictionary<string, string> sums = new Dictionary<string, string>();
            try
            {
                foreach (var f in live.Where(f => File.Exists(f.Value)))
                {
                    string to = Path.Combine(dir, f.Key);
                    Directory.CreateDirectory(Path.GetDirectoryName(to));
                    CopyFile(f.Value, to);
                    sums[f.Key] = Md5Of(to);
                    if (sums[f.Key] != Md5Of(f.Value)) throw new IOException("The backup of the library is not the same (" + f.Key + "). Nothing was changed.");
                }
            }
            catch { DropBackup(dir); throw; }       // or it counts as one of the kept ones
            return sums;
        }

        static void DropBackup(string dir)
        {
            try
            {
                Clear(Path.Combine(dir, "PIONEER"));
                Drop(dir);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        void Restore(string backup, Dictionary<string, string> sums, Dictionary<string, string> live)
        {
            string byHand = "copy the files in " + backup + " back into " + library + (live.Count > LibraryFiles.Length ? ", and its folder PIONEER into " + share : "") + ".";
            // All of it is read and compared before the first file here is touched.
            Dictionary<string, byte[]> good = new Dictionary<string, byte[]>();
            try { foreach (string f in sums.Keys) good[f] = File.ReadAllBytes(Path.Combine(backup, f)); }
            catch (IOException) { }
            if (sums.Any(f => !good.ContainsKey(f.Key) || Md5(good[f.Key]) != f.Value))
                throw new IOException("The library could not be put back, because its backup is damaged. Do not open rekordbox yet.");
            if (Running() != null) throw new IOException("rekordbox was opened meanwhile. Close it, then " + byHand);
            Exception first = null;           // the others still go back
            foreach (var f in live)
                try
                {
                    try
                    {
                        if (!good.ContainsKey(f.Key)) File.Delete(f.Value);
                        else if (!File.Exists(f.Value) || Md5Of(f.Value) != sums[f.Key]) Music.Write(f.Value, good[f.Key]);
                    }
                    finally { File.Delete(f.Value + ".new"); }
                }
                catch (Exception e) { first = first ?? e; }
            if (first != null) throw new IOException("The library could not be put back (" + first.Message + "). Do not open rekordbox yet: " + byHand, first);
        }

        // ---- shared

        const string Counter = "select int_1 from agentRegistry where registry_id='localUpdateCount'";

        // "A 0:31.2, B 1:02.0" for each song of a bundle, to compare by eye.
        public static IEnumerable<KeyValuePair<string, string>> CueList(string bundle)
        {
            foreach (Carried c in Songs(bundle))
                yield return new KeyValuePair<string, string>((string)c.Content["Title"], string.Join(", ", c.Rows["djmdCue"]
                    .OrderBy(q => Convert.ToInt32(q["Kind"])).Select(q => " ABC-DEFGH"[Convert.ToInt32(q["Kind"])] + " " +
                    TimeSpan.FromMilliseconds(Convert.ToDouble(q["InMsec"])).ToString(@"m\:ss\.f", CultureInfo.InvariantCulture))));
        }

        static LibraryResult Guarded(LibraryResult r, Action job)
        {
            // Whatever goes wrong is told in the window; nothing here may end the program.
            try { job(); }
            catch (OperationCanceledException) { r.Stop = "Stopped. Nothing was changed."; }
            catch (Exception e)
            {
                r.Stop = e.Message;
                r.Waiting = !r.Written && (e is Busy || e.InnerException is Busy);
            }
            return r;
        }

        static void Tell(Func<string, int, int, bool> progress, string what, int done, int of, bool mayStop = true)
        {
            if (progress != null && !progress(what, done, of) && mayStop) throw new OperationCanceledException();
        }

        // What must be closed first and is not, or null. The one rule for all: its helper alone counts too, as it can write at any moment.
        internal static string Running()
        {
            if (Blockers.Length == 0) return null;          // only the test, which Windows does not show the list
            Process[] all = Process.GetProcesses();
            List<string> names = all.Select(p => p.ProcessName).ToList();
            bool sees = all.Any(p => p.Id == Process.GetCurrentProcess().Id);
            foreach (Process p in all) p.Dispose();
            if (!sees) throw new IOException("Windows does not tell whether rekordbox is open, so nothing was changed.");
            return Blockers.FirstOrDefault(b => names.Contains(b, StringComparer.OrdinalIgnoreCase));
        }

        internal static void Closed()
        {
            string name = Running();
            if (name == "rekordbox") throw new Busy("rekordbox is open. Close it, then try again.");
            if (name != null) throw new Busy("rekordbox's helper (" + name + ") is still running. Wait a minute, or restart " +
                "the computer, then try again before opening rekordbox.");
        }

        // Room for size bytes in the first folder, and 1 GB over on the disk of each.
        internal static Func<string, long> Free = disk => new DriveInfo(disk).AvailableFreeSpace;      // the test has its own
        internal static void Room(long size, params string[] folders)
        {
            foreach (var disk in folders.GroupBy(d => Path.GetPathRoot(Path.GetFullPath(d)).ToUpperInvariant()))
            {
                long need = 1000000000 + (disk.Contains(folders[0]) ? size : 0);
                if (Free(disk.Key) < need) throw new IOException("Disk " + disk.Key + " needs " + need / 1000000 + " MB free for the copy and the songs. Nothing was changed.");
            }
        }

        // Another one when the library changed.
        static string Stamp(string library)
        {
            return string.Join("|", new[] { "master.db", "master.db-wal" }.Select(f => new FileInfo(Path.Combine(library, f)))
                .Select(f => f.Exists ? f.Length + " " + f.LastWriteTimeUtc.Ticks : ""));
        }

        // The library as it is now, in a folder of ours. Reading the original itself could already change its files.
        internal static string Snapshot(string library, string to)
        {
            string master = Path.Combine(library, "master.db");
            if (!File.Exists(master)) throw new IOException("No rekordbox library was found in " + library + ".");
            Directory.CreateDirectory(to);
            string[] files = { "master.db", "master.db-wal" };
            for (int i = 0; i < 10; i++)
            {
                if (i > 0) Thread.Sleep(200);
                string before = Stamp(library);
                foreach (string f in LibraryFiles) File.Delete(Path.Combine(to, f));
                foreach (string f in files.Where(f => File.Exists(Path.Combine(library, f)))) CopyFile(Path.Combine(library, f), Path.Combine(to, f));
                // rekordbox may be open and writing. All bytes read, and then all read again the same: that is the library of one moment.
                // The time stamp alone does not tell, Windows sets it late for an open file.
                if (files.All(f => Md5Of(Path.Combine(library, f)) == Md5Of(Path.Combine(to, f)))) return before;
            }
            throw new IOException("rekordbox is busy with its library. Close it and try again.");
        }

        // Only our own files, and the folder only when nothing else is in it.
        internal static void Drop(string dir)
        {
            if (!Directory.Exists(dir)) return;
            foreach (string f in LibraryFiles) File.Delete(Path.Combine(dir, f));
            if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
        }

        // An analysis file we put in, and the folders that are empty without it. A file in use stays; it does no harm.
        void Remove(string file)
        {
            string top = Path.GetFullPath(share).TrimEnd('\\');
            try
            {
                File.Delete(file);
                File.Delete(file + ".new");
                for (string d = Path.GetDirectoryName(file); d.Length > top.Length && Directory.Exists(d)
                    && !Directory.EnumerateFileSystemEntries(d).Any(); d = Path.GetDirectoryName(d)) Directory.Delete(d);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        static void Whole(Db db)
        {
            if ((string)db.Value("pragma integrity_check") != "ok") throw new IOException("rekordbox's library is damaged, so it was left alone.");
        }

        // Without cloud sync these three stay empty in every table, also in those a new library starts with.
        static void NoCloud(Db db)
        {
            foreach (var t in db.Rows("select m.name from sqlite_master m, pragma_table_info(m.name) p where m.type='table' and p.name='usn'").ToList())
                if (db.Value("select 1 from " + t["name"] + " where usn is not null or rb_local_synced<>0 or rb_local_deleted<>0 limit 1") != null)
                    throw new IOException("Cloud Library Sync is on, or was on before. If it is already off, stop here and send a picture of this page.");
        }

        static string Of(Db db) { return Convert.ToString(db.Value("select DBID from djmdProperty")); }
        static string UsnOf(Db db, string song) { return Convert.ToString(db.Value("select rb_local_usn || ' ' || updated_at from djmdContent where ID=?", song)); }

        static Dictionary<string, string> Columns(Db db)
        {
            return SongTables.Concat(NameTables.Values.Distinct()).Concat(new[] { "djmdPlaylist", "djmdSongPlaylist", "agentRegistry", "djmdProperty" })
                .ToDictionary(t => t, t => string.Join(",", db.Rows("pragma table_info(" + t + ")")
                    .Select(c => c["name"] + " " + c["type"]).OrderBy(c => c, StringComparer.Ordinal)));
        }

        // Tells this library on this computer from any other, without saying which it is.
        static string Computer(Db db)
        {
            return Md5(Encoding.UTF8.GetBytes(Environment.MachineName + "|" + Of(db)));
        }

        // Packed, a tenth of the size. One of before that is still plain is read too.
        internal static IEnumerable<string> Lines(string bundle)
        {
            using (FileStream f = File.OpenRead(bundle))
            {
                bool packed = f.ReadByte() == 0x1f;
                f.Position = 0;
                using (StreamReader t = new StreamReader(packed ? new GZipStream(f, CompressionMode.Decompress) : (Stream)f))
                    for (string line; (line = t.ReadLine()) != null; ) yield return line;
            }
        }

        static Head ReadHead(string bundle) { return Json().Deserialize<Head>(Lines(bundle).First()); }

        static bool Goes(Step s) { return s != null && (s.Add || s.TakeCues); }

        // steps: only the songs that go.
        static IEnumerable<Carried> Songs(string bundle, List<Step> steps = null)
        {
            return Lines(bundle).Skip(1).Where((line, i) => steps == null || Goes(steps[i])).Select(line => Json().Deserialize<Carried>(line));
        }

        static JavaScriptSerializer Json() { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }; }

        // What makes two sets of cues the same for him: pads, places, loops, colours and names.
        static string Cues(IEnumerable<Dictionary<string, object>> rows)
        {
            return string.Join(" ", rows.Select(q => string.Join(":", new[] { "Kind", "InMsec", "OutMsec", "Color", "ColorTableIndex", "Comment" }
                .Select(k => Uri.EscapeDataString(Convert.ToString(q[k], CultureInfo.InvariantCulture))))).OrderBy(q => q, StringComparer.Ordinal));
        }

        static string CuesOf(Db db, string id) { return Cues(db.Rows("select * from djmdCue where ContentID=?", id)); }
        static int Count(string cues) { return cues.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length; }

        static string LastDate(IEnumerable<Dictionary<string, object>> rows)
        {
            return rows.Select(x => (string)x["updated_at"]).OrderBy(x => x, StringComparer.Ordinal).LastOrDefault() ?? "";
        }

        static string NameOf(string table) { return table == "djmdKey" ? "ScaleName" : "Name"; }

        static string FreeId(Db db, string table, string wish)
        {
            byte[] b = new byte[4];
            while (wish == null || db.Value("select 1 from " + table + " where ID=?", wish) != null)
            {
                random.GetBytes(b);
                wish = (BitConverter.ToUInt32(b, 0) >> 4).ToString(CultureInfo.InvariantCulture);      // 28 bits, as rekordbox does
            }
            return wish;
        }

        static string Now() { return DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture) + " +00:00"; }
        static string Slashes(string path) { return path.Replace('\\', '/'); }

        // Also while rekordbox has the file open. No file: empty.
        internal static string Md5Of(string file)
        {
            if (!File.Exists(file)) return "";
            using (MD5 md5 = MD5.Create())
            using (FileStream f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                return BitConverter.ToString(md5.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
        }

        internal static string Md5(byte[] d)
        {
            using (MD5 md5 = MD5.Create()) return BitConverter.ToString(md5.ComputeHash(d)).Replace("-", "").ToLowerInvariant();
        }

        // Analysis files: "PMAI", then tags of name (4), header length (4), whole length (4), all numbers big-endian.
        static int Big(byte[] d, int at, int bytes)
        {
            int n = 0;
            for (int i = 0; i < bytes; i++) n = n << 8 | d[at + i];
            return n;
        }

        static int Tag(byte[] d, string name)
        {
            if (d.Length < 28 || Encoding.ASCII.GetString(d, 0, 4) != "PMAI") return -1;        // a picture
            for (int at = Big(d, 4, 4); at >= 12 && at + 24 <= d.Length && Big(d, at + 8, 4) >= 12; at += Big(d, at + 8, 4))
                if (Encoding.ASCII.GetString(d, at, 4) == name) return at;
            return -1;
        }

        // By the file, not by the library: he may have put another file in its place since. -1: no file.
        static long SizeOf(string path) { return File.Exists(path) ? new FileInfo(path).Length : -1; }

        // The same analysis for the song under another file name; the same bytes when the name is the same.
        internal static byte[] Rename(byte[] d, string name)
        {
            int at = Tag(d, "PPTH");
            if (at < 0) return d;
            byte[] path = Encoding.BigEndianUnicode.GetBytes("?/" + name + "\0");
            int after = at + Big(d, at + 8, 4);
            byte[] to = new byte[at + 16 + path.Length + d.Length - after];
            Buffer.BlockCopy(d, 0, to, 0, at + 8);
            Buffer.BlockCopy(path, 0, to, at + 16, path.Length);
            Buffer.BlockCopy(d, after, to, at + 16 + path.Length, d.Length - after);
            foreach (var n in new[] { new[] { 8, to.Length }, new[] { at + 8, 16 + path.Length }, new[] { at + 12, path.Length } })
                for (int i = 0; i < 4; i++) to[n[0] + i] = (byte)(n[1] >> 24 - 8 * i);
            return to;
        }

        Memory Remember()
        {
            Memory m = new Memory();
            string file = Path.Combine(state, "library.txt");
            if (!File.Exists(file)) return m;
            foreach (string line in File.ReadLines(file))
            {
                string[] a = line.Split(new[] { '\t' }, 3);
                if (a[0] == "row") m.Rows.Add(a[1] + "\t" + a[2]);
                else if (a[0] == "file") m.Files.Add(a[1]);
                else if (a[0] == "cues") m.Cues[a[1]] = a[2];
                else if (a[0] == "grid") m.Grids[a[1]] = a[2];
                else if (a[0] == "old") m.Old[a[1]] = a[2];
                else if (a[0] == "oldgrid") m.OldGrids[a[1]] = a[2];
                else if (a[0] == "pair") m.Pairs.Add(a[1] + "\t" + a[2]);
                else if (a[0] == "list") m.Lists[a[2]] = a[1];
                else if (a[0] == "id") m.Ids[a[1]] = a[2];
                else if (a[0] == "usn") m.Usn[a[1]] = a[2];
                else if (a[0] == "of") { m.Of = a[1] == "" ? null : a[1]; m.Kept = a[2]; }
            }
            return m;
        }

        // agreed: whose Cues, Grids, Pairs, Lists and Ids count, the ones before as long as the library is not written.
        void Save(Memory m, Memory agreed)
        {
            Music.Write(Path.Combine(state, "library.txt"), Encoding.UTF8.GetBytes(string.Concat(m.Rows.Select(x => "row\t" + x)
                .Concat(m.Files.Select(x => "file\t" + x)).Concat(agreed.Cues.Select(x => "cues\t" + x.Key + "\t" + x.Value))
                .Concat(agreed.Pairs.Select(x => "pair\t" + x)).Concat(m.Old.Select(x => "old\t" + x.Key + "\t" + x.Value))
                .Concat(agreed.Grids.Select(x => "grid\t" + x.Key + "\t" + x.Value)).Concat(m.OldGrids.Select(x => "oldgrid\t" + x.Key + "\t" + x.Value))
                .Concat(agreed.Lists.Select(x => "list\t" + x.Value + "\t" + x.Key)).Concat(agreed.Ids.Select(x => "id\t" + x.Key + "\t" + x.Value))
                .Concat(m.Usn.Select(x => "usn\t" + x.Key + "\t" + x.Value)).Concat(new[] { "of\t" + m.Of + "\t" + agreed.Kept }).Select(x => x + "\r\n"))));
        }
    }
}
