// Music: his PC's song folders copied one way, through the cloud folder, to partner folders on the laptop.
// Names and duplicates are settled on the PC first (Prepare): a song gets its laptop name once, for ever, and one
// file per song travels, so the laptop is a plain mirror. What travels is a folder of hard links under those names.
// We count (Plan) and stop when it looks wrong, then rclone moves the files. A PC folder is only ever read, and
// Fetch refuses on the computer that sends.
// It must never make the PC drag: reading and rclone stand behind everything else, one run at a time, and nothing
// is left running when it ends. No timer and no watcher: nothing happens until Send or Fetch is called.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32.SafeHandles;

namespace RaveSpeakers
{
    sealed class MusicLink { public string Name, Pc, Laptop; }

    sealed class Song
    {
        public string Path, Hash;          // Path is relative, with /, as rclone lists it; Hash is null when not asked for
        public long Size;
        public DateTime Time;              // UTC
    }

    sealed class Changes
    {
        public readonly List<Song> New = new List<Song>(), Changed = new List<Song>(), Gone = new List<Song>();
        public readonly List<Song> OnlyThere = new List<Song>();                          // his, and left alone
        public readonly List<KeyValuePair<Song, Song>> Moved = new List<KeyValuePair<Song, Song>>();   // old, new
        public string Stop;                // one sentence for him when nothing, or not all, was done
        public bool Ask;                   // the stop is "many songs are gone": run again with Keep or Remove
        public string Note;                // from a fetch: his own songs that were set aside, to show him
    }

    // One song file on the PC. File and To use "/"; To is "link/path", its place on the laptop.
    sealed class Track
    {
        public string Link, File, To, Audio, Title, Artists;
        public bool Here;                  // false: gone from the PC, kept so that its name is never given away
        public string Where { get { return Link + "\t" + File; } }
        public string Identity { get { return Audio + "\t" + Title + "\t" + Artists; } }
    }

    // Two laptop songs that may be one. SameAudio: another title. Otherwise: same title, other audio.
    sealed class Pair { public string First, Second; public bool SameAudio; }

    sealed class Catalog
    {
        public List<Track> Tracks;         // of one laptop song, the file that is sent comes first
        public List<Pair> Pairs = new List<Pair>();
        public string Stop;
    }

    // Later: as Keep for this run, but still counted as gone, so that the next run with Ask asks or removes as ever. For runs
    // nobody started: they never remove a song.
    enum GoneSongs { Ask, Keep, Remove, Later }

    sealed class Music
    {
        const string Half = ".music-partial";      // rclone's ending for a file still arriving
        const string Names = "songs.txt";          // every song and its laptop name; a copy goes up beside the songs
        // Held around a whole sync, by the window and by Auto, so that the two never run at once.
        internal static readonly object Gate = new object();
        public volatile string Reading = "";        // "Reading 340 of 1,209" while songs are heard for the first time
        internal static readonly string[] Kinds = { ".mp3", ".m4a", ".mp4", ".aac", ".wav", ".aif", ".aiff", ".flac", ".ogg", ".opus" };
        static readonly IntPtr Job = NewJob();
        readonly string rclone, config, cloud, folder;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool CreateHardLink(string link, string existing, IntPtr security);
        [DllImport("kernel32.dll")]
        static extern IntPtr GetCurrentThread();
        [DllImport("kernel32.dll")]
        static extern bool SetThreadPriority(IntPtr thread, int priority);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr CreateJobObject(IntPtr security, string name);
        [DllImport("kernel32.dll")]
        static extern bool SetInformationJobObject(IntPtr job, int kind, byte[] info, int length);
        [DllImport("kernel32.dll")]
        static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool MoveFileEx(string from, string to, int flags);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern SafeFileHandle CreateFile(string name, int access, int share, IntPtr security, int how, int flags,
            IntPtr template);
        [DllImport("kernel32.dll")]
        static extern bool SetFileInformationByHandle(SafeFileHandle file, int kind, ref int info, int size);

        // cloud: "remote:folder". folder: where the links and the lists of what was carried are kept.
        internal const string SignedOut = "Google has signed this computer out, so sign in again.";
        internal bool Unattended;      // Auto's own: fewer at once while he may be playing, and no look for nothing

        public Music(string rclone, string config, string cloud, string folder)
        {
            this.rclone = rclone; this.config = config; this.cloud = cloud; this.folder = folder;
        }

        public List<MusicLink> Links()
        {
            List<MusicLink> links = new List<MusicLink>();
            string file = Path.Combine(folder, "links.txt");
            if (!File.Exists(file)) return links;
            foreach (string line in File.ReadAllLines(file))
            {
                string[] a = line.Split('\t');
                if (a.Length == 3) links.Add(new MusicLink { Name = a[0], Pc = a[1], Laptop = a[2] });
            }
            return links;
        }

        // Null when saved, or why not.
        public string SaveLinks(IList<MusicLink> links)
        {
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> lines = new List<string>();
            foreach (MusicLink l in links)
            {
                string bad = Bad(l);
                if (bad != null) return bad;
                if (!names.Add(l.Name)) return "Two links are called " + l.Name + ".";
                // Each would take the other's songs for ones that are gone.
                MusicLink other = links.TakeWhile(x => x != l).FirstOrDefault(x => Overlap(x.Laptop, l.Laptop));
                if (other != null)
                    return "The links " + other.Name + " and " + l.Name + " share a laptop folder. Give each its own, not " +
                        "one inside the other.";
                lines.Add(l.Name + "\t" + l.Pc + "\t" + l.Laptop);
            }
            Write(Path.Combine(folder, "links.txt"), lines);
            return null;
        }

        // The name becomes a folder in the cloud and in Removed songs, so it must not lead anywhere else.
        static string Bad(MusicLink l)
        {
            string n = l.Name ?? "";
            if (n.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || n.Trim(' ', '.') == "" || n.EndsWith(".") || n.EndsWith(" "))
                return "\"" + n + "\" cannot be a folder name.";
            foreach (string p in new[] { l.Pc, l.Laptop })
                if (string.IsNullOrEmpty(p) || p.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || !Path.IsPathRooted(p))
                    return "The link " + n + " needs a whole folder path on both computers.";
            return null;
        }

        // before: what was carried last time. now: the source. there: the destination, when it can differ from before.
        public static Changes Plan(IEnumerable<Song> before, IEnumerable<Song> now, IEnumerable<Song> there = null,
            bool mayBeEmpty = false)
        {
            Dictionary<string, Song> last = Index(before), src = Index(now), dst = there == null ? last : Index(there);
            Changes c = new Changes();
            Song was, old;
            foreach (Song s in src.Values)
            {
                if (!dst.TryGetValue(s.Path, out old)) c.New.Add(s);
                else if (!Same(old, s))
                {
                    // Unchanged at the source since last time: the change was made at the destination, and stays.
                    if (last.TryGetValue(s.Path, out was) && Same(was, s)) c.OnlyThere.Add(old);
                    else c.Changed.Add(s);
                }
                else if (old.Path != s.Path) c.Moved.Add(new KeyValuePair<Song, Song>(old, s));      // capital letters only
            }
            foreach (Song d in dst.Values)
                if (!src.ContainsKey(d.Path)) (last.ContainsKey(d.Path) ? c.Gone : c.OnlyThere).Add(d);
            for (int i = c.New.Count - 1; i >= 0; i--)
            {
                int g = c.Gone.FindIndex(x => Same(last[x.Path], c.New[i]));
                if (g < 0) continue;
                c.Moved.Add(new KeyValuePair<Song, Song>(c.Gone[g], c.New[i]));
                c.Gone.RemoveAt(g); c.New.RemoveAt(i);
            }
            if (!mayBeEmpty && src.Count == 0 && last.Count > 0)
                c.Stop = "No songs were found, but there were " + last.Count + ", so nothing was changed. " +
                    "Is the PC's music disk plugged in?";
            else if (c.Gone.Count > 10 && c.Gone.Count * 10 > last.Count)
            {
                c.Stop = c.Gone.Count + " songs are gone from the PC folder, so nothing was changed yet. " +
                    "Keep them on the laptop, or remove them too?";
                c.Ask = true;
            }
            return c;
        }

        static Dictionary<string, Song> Index(IEnumerable<Song> songs)
        {
            Dictionary<string, Song> d = new Dictionary<string, Song>(StringComparer.OrdinalIgnoreCase);   // as Windows does
            foreach (Song s in songs) d[s.Path] = s;
            return d;
        }

        // Without both hashes the time must match: a rename keeps it. 2 s is the coarsest clock a USB disk has.
        static bool Same(Song a, Song b)
        {
            return a.Size == b.Size && (a.Hash != null && b.Hash != null ? a.Hash == b.Hash
                : Math.Abs((a.Time - b.Time).TotalSeconds) < 2);
        }

        // Send, Prepare and Fetch run for minutes: call them on a worker thread, never the window's.
        // PC to cloud, one link. progress(songs copied, of total; 0 of 0 before copying) is asked at least five times
        // a second while rclone runs and for each song read or linked; false stops within a second.
        public Changes Send(MusicLink link, GoneSongs gone, Func<int, int, bool> progress)
        {
            return Alone(() =>
            {
                Action go = () => Go(progress, 0, 0);
                Catalog songs = null;
                MusicLink saved = null;
                List<string> unsent = new List<string>();      // too long for Windows
                List<string> copies = new List<string>();      // only on a disk that has no hard links
                string upload = null, bad = Quietly(() =>
                {
                    songs = Read(go);
                    if (songs.Stop != null) return songs.Stop;
                    List<MusicLink> links = Links();
                    saved = links.Find(l => string.Equals(l.Name, link.Name, StringComparison.OrdinalIgnoreCase));
                    if (saved == null) return "Save the link " + link.Name + " first.";
                    upload = UploadRoot(saved);
                    return Stage(upload, saved, links, songs.Tracks, unsent, copies, go);
                });
                if (bad != null) return new Changes { Stop = bad };
                // Read has checked the disk, so an empty staged folder only means its songs live in another one.
                Changes c = Run(saved, Path.Combine(upload, saved.Name), CloudOf(saved.Name), ".sent", null, gone, unsent,
                    progress);
                if (c.Stop == null) copies.ForEach(Unlink);    // sent: no second set of his songs stays on the disk
                string list = Path.Combine(folder, Names);
                if (c.Stop == null && File.Exists(list)
                    && Rclone(new List<string> { "copyto", list, CloudOf(Names) }, false, go, null, null) != 0)
                    c.Stop = "The songs arrived, but their list did not. Press Sync again.";
                if (c.Stop == null && unsent.Count > 0)
                    c.Note = "Everything else was sent. Too long for Windows and not sent (" + unsent.Count + "): " + unsent[0];
                return c;
            }, Stopped);
        }

        // Runs on a worker. Reads every linked folder, names each new song and writes the list. Sends nothing.
        public Catalog Prepare(Func<int, int, bool> progress)
        {
            return Alone(() => Quietly(() => Read(() => Go(progress, 0, 0))), why => new Catalog { Stop = why });
        }

        // Runs on a worker. Cloud to laptop. What leaves or is replaced goes to "Removed songs\<date>" beside it.
        public Changes Fetch(MusicLink link, GoneSongs gone, Func<int, int, bool> progress)
        {
            return Alone(() => Bring(link, gone, progress), Stopped);
        }

        // ---- what rekordbox needs besides the songs: analysis and artwork, thousands of small files ----

        internal static int Many = 200;                  // more new files than this travel packed
        internal static long PackBytes = 100 << 20;
        const string Behind = "rekordbox's analysis files did not all arrive. Check the internet and free space, then press Sync again.";

        // The PC. list: a file that names them, as paths below share. Only what differs from last time goes. Google takes about 3
        // new files a second whatever is asked of it, so many at once travel packed into a few big ones. box\files.txt says what
        // is up there and in which pack. Null, or why not.
        public string SendFiles(string share, string list, string box, Func<int, int, bool> progress)
        {
            return Alone(() =>
            {
                string index = Path.Combine(box, "files.txt"), temp = Path.Combine(folder, "pack.tmp"), up = CloudOf(".rekordbox/");
                Dictionary<string, string[]> was = Indexed(index);
                List<string[]> now = new List<string[]>(), fresh = new List<string[]>();
                foreach (string name in File.ReadAllLines(list))
                {
                    string path = Below(share, name);
                    if (path == null || !File.Exists(path)) continue;
                    FileInfo f = new FileInfo(path);
                    string[] line = { name, f.Length.ToString(CultureInfo.InvariantCulture),
                        f.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture), "" }, old;
                    if (was.TryGetValue(name, out old) && old[1] == line[1] && old[2] == line[2]) now.Add(old);
                    else { now.Add(line); fresh.Add(line); }
                }
                if (fresh.Count == 0 && Unattended) return null;      // by itself: not one request when nothing changed
                Action go = () => Go(progress, 0, 0);
                // Another account, or the folder was cleared: what we think is up there is not, so all of it goes again.
                StringBuilder there = new StringBuilder();
                int code = was.Count == 0 ? -1
                    : Rclone(new List<string> { "lsf", CloudOf(".rekordbox"), "--files-only", "--include", "/files.txt" }, true, go, there, null);
                if (code == 3 || code == 0 && there.ToString().Trim() == "")      // 3: not even the folder
                {
                    File.Delete(Path.Combine(box, "auto.txt"));      // nor is Auto's line to the laptop
                    fresh = now;
                    foreach (string[] l in now) l[3] = "";
                }
                if (fresh.Count == 0) return null;
                int[] done = { 0 };
                if (fresh.Count <= Many)
                {
                    if (!Transfer(new List<string> { "copy", share, up + "share", "--no-traverse" }, fresh.ConvertAll(l => l[0]),
                        temp, done, fresh.Count, progress)) return Behind;
                }
                // shortcut: a pack stays in Drive after all its files were replaced; delete those when they take real room.
                else for (int i = 0; i < fresh.Count; )
                {
                    int first = i;
                    using (BinaryWriter w = new BinaryWriter(File.Create(temp)))
                        do
                        {
                            Go(progress, i, fresh.Count);
                            byte[] data;
                            // rekordbox may be writing it: a half read file has another time next run and goes again.
                            using (FileStream f = new FileStream(Below(share, fresh[i][0]), FileMode.Open, FileAccess.Read,
                                FileShare.ReadWrite | FileShare.Delete))
                                data = new BinaryReader(f).ReadBytes((int)f.Length);
                            w.Write(fresh[i][0]); w.Write(data.Length); w.Write(data);
                        }
                        while (++i < fresh.Count && w.BaseStream.Length < PackBytes);
                    // Named by what is in it: after a cut off send, the packs that arrived are not sent again.
                    string pack;
                    using (FileStream f = File.OpenRead(temp))
                    using (MD5 md5 = MD5.Create()) pack = "pack-" + BitConverter.ToString(md5.ComputeHash(f)).Replace("-", "") + ".bin";
                    for (int k = first; k < i; k++) fresh[k][3] = pack;
                    if (Rclone(new List<string> { "copyto", temp, up + pack, "--checksum" }, false, go, null, null) != 0) return Behind;
                    File.Delete(temp);
                }
                string next = Path.Combine(folder, "files.tmp");
                Write(next, now.ConvertAll(l => string.Join("\t", l)));
                if (Rclone(new List<string> { "copyto", next, up + "files.txt" }, false, go, null, null) != 0) return Behind;
                Rename(next, index);
                return null;
            }, why => why);
        }

        // What a stopped or cut off run left, rclone's own half file too: he must never meet an archive. Under the runs' own lock.
        void Tidy()
        {
            foreach (string name in new[] { "pack.tmp*", "files.tmp" })
                foreach (string file in Directory.GetFiles(folder, name))
                    try { File.Delete(file); }
                    catch (IOException) { }                       // still held: at the next run
                    catch (UnauthorizedAccessException) { }
        }

        // The laptop: box\share becomes what the PC's files.txt says. Only what differs here is fetched. Null, or why not.
        public string TakeFiles(string box, Func<int, int, bool> progress)
        {
            return Alone(() =>
            {
                string index = Path.Combine(box, "files.txt"), share = Path.Combine(box, "share"), up = CloudOf(".rekordbox/"),
                    temp = Path.Combine(folder, "pack.tmp");
                Action go = () => Go(progress, 0, 0);
                int code = Rclone(new List<string> { "copyto", up + "files.txt", index }, true, go, null, null);
                if (code != 0) return code == 3 || code == 4 ? null : Behind;      // 3, 4: the PC has sent none
                Dictionary<string, string[]> want = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
                foreach (string[] l in Indexed(index).Values)
                {
                    string path = Below(share, l[0]);
                    if (path == null) continue;
                    FileInfo f = new FileInfo(path);
                    if (!f.Exists || f.Length.ToString(CultureInfo.InvariantCulture) != l[1]
                        || Math.Abs(f.LastWriteTimeUtc.Ticks - long.Parse(l[2])) > 2 * TimeSpan.TicksPerSecond) want[l[0]] = l;
                }
                int[] done = { 0 };
                foreach (var pack in want.Values.Where(l => l[3] != "").GroupBy(l => l[3]).ToList())
                {
                    if (Rclone(new List<string> { "copyto", up + pack.Key, temp }, false, go, null, null) != 0) return Behind;
                    using (BinaryReader r = new BinaryReader(File.OpenRead(temp)))
                        while (r.BaseStream.Position < r.BaseStream.Length)
                        {
                            string name = r.ReadString();
                            byte[] data = r.ReadBytes(r.ReadInt32());
                            string[] l;
                            if (!want.TryGetValue(name, out l) || l[3] != pack.Key) continue;
                            Go(progress, done[0]++, want.Count);
                            string path = Below(share, name);
                            Directory.CreateDirectory(Path.GetDirectoryName(path));
                            File.WriteAllBytes(path, data);      // cut off, it has the wrong time and is fetched again
                            File.SetLastWriteTimeUtc(path, new DateTime(long.Parse(l[2]), DateTimeKind.Utc));
                        }
                    File.Delete(temp);
                }
                List<string> single = want.Values.Where(l => l[3] == "").Select(l => l[0]).ToList();
                if (single.Count > 0 && !Transfer(new List<string> { "copy", up + "share", share,
                    single.Count <= Many ? "--no-traverse" : "--fast-list" }, single, temp, done, want.Count, progress)) return Behind;
                return null;
            }, why => why);
        }

        // files.txt: name, size, time, pack or nothing.
        static Dictionary<string, string[]> Indexed(string file)
        {
            Dictionary<string, string[]> d = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
            if (File.Exists(file))
                foreach (string[] a in File.ReadAllLines(file).Select(l => l.Split('\t')))
                    if (a.Length == 4) d[a[0]] = a;
            return d;
        }

        // The file a name from a list means, or null when it would lie outside root.
        static string Below(string root, string name)
        {
            root = Path.GetFullPath(root).TrimEnd('\\') + "\\";
            string full = Path.GetFullPath(Path.Combine(root, name.Replace('/', '\\')));
            return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? full : null;
        }

        // Bytes and songs on this laptop kept for undo, for "Kept for undo: 120 MB". By our own notes, so a link renamed
        // or a folder moved since changes nothing. Ask again after each run.
        public long Kept(out int songs)
        {
            Dictionary<string, long> ours = Ours();
            songs = ours.Count;
            return ours.Values.Sum();
        }

        // His yes: bytes is the number he saw. Deletes only what we noted, then the folders that leaves empty.
        // Null when done, else why not.
        public string DropKept(long bytes)
        {
            return Alone(() =>
            {
                Dictionary<string, long> ours = Ours();
                if (ours.Values.Sum() != bytes) return "The kept songs have changed since that number was shown, so nothing was deleted.";
                if (ours.Count == 0) return null;
                HashSet<string> gone = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                List<string> stuck = new List<string>();
                foreach (string file in ours.Keys) Try(file, stuck, () => { Unlink(file); gone.Add(file); });
                foreach (string file in gone) Prune(file);
                Write(Noted, File.ReadAllLines(Noted).Where(l => !gone.Contains(l.Split('\t')[0])).ToList());
                return stuck.Count == 0 ? null : stuck.Count + " kept songs could not be deleted. Close any open song and try again.";
            }, why => why);
        }

        string Noted { get { return Path.Combine(folder, "kept.txt"); } }

        // What we set aside and is still there as it was: path and size.
        Dictionary<string, long> Ours()
        {
            Dictionary<string, long> ours = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            if (File.Exists(Noted))
                foreach (string[] a in File.ReadAllLines(Noted).Select(l => l.Split('\t')))
                {
                    long size;
                    if (a.Length == 2 && long.TryParse(a[1], out size) && File.Exists(a[0]) && new FileInfo(a[0]).Length == size)
                        ours[a[0]] = size;
                }
            return ours;
        }

        // Noted once it is aside, and only when it is still as we brought it (size and date): else it is his. Only what is
        // noted is ever deleted.
        bool Note(Dictionary<string, Song> had, string path, string old)
        {
            Song was;
            FileInfo f = new FileInfo(old);
            if (!had.TryGetValue(path, out was) || !Same(was, new Song { Size = f.Length, Time = f.LastWriteTimeUtc })) return false;
            File.AppendAllText(Noted, old + "\t" + f.Length + "\n");
            return true;
        }

        // The folders a set aside song lay in, up to "Removed songs". Windows refuses the first that still holds something.
        static void Prune(string file)
        {
            try { do Directory.Delete(file = Path.GetDirectoryName(file)); while (Path.GetFileName(file) != "Removed songs"); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        static Changes Stopped(string why) { return new Changes { Stop = why }; }

        static void Go(Func<int, int, bool> progress, int done, int total)
        {
            if (progress != null && !progress(done, total)) throw new OperationCanceledException();
        }

        // One run at a time, and every way out is a sentence. The lock goes with the process, also after a crash.
        T Alone<T>(Func<T> run, Func<string, T> stopped)
        {
            try
            {
                Directory.CreateDirectory(folder);
                FileStream busy;
                try
                {
                    busy = new FileStream(Path.Combine(folder, "running"), FileMode.OpenOrCreate, FileAccess.Write,
                        FileShare.None, 1, FileOptions.DeleteOnClose);
                }
                catch (IOException) { return stopped("Music is already running."); }
                using (busy)
                    try { return run(); }
                    finally { Tidy(); }      // after a stop or fault at once, after a crash at the next run
            }
            catch (OperationCanceledException) { return stopped("Stopped. Press Sync again to finish."); }
            catch (Win32Exception) { return stopped("rclone.exe could not be started, so nothing was copied."); }
            // Whatever else goes wrong on the worker: a sentence, never a closed app.
            catch (Exception e) { return stopped("Music stopped: " + e.Message); }
        }

        // Windows' background mode: this thread's processor and disk use wait for everything else on the PC.
        internal static T Quietly<T>(Func<T> work)
        {
            bool low = SetThreadPriority(GetCurrentThread(), 0x10000);       // THREAD_MODE_BACKGROUND_BEGIN
            try { return work(); }
            finally { if (low) SetThreadPriority(GetCurrentThread(), 0x20000); }
        }

        Catalog Read(Action go)
        {
            Catalog cat = new Catalog();
            List<MusicLink> links = Links();
            foreach (MusicLink l in links)
            {
                cat.Stop = Bad(l) ?? (Directory.Exists(l.Pc) ? null
                    : "The folder " + l.Pc + " is not there, so nothing was changed. Is its disk plugged in?");
                if (cat.Stop != null) return cat;
            }
            string list = Path.Combine(folder, Names);
            List<Track> old = ReadTracks(list);      // null: not there, or damaged
            if (old == null)
            {
                // The cloud's copy then, as on a new install. 3 and 4 are rclone's "not there".
                string got = list + ".cloud";
                File.Delete(got);
                int code = Rclone(new List<string> { "copyto", CloudOf(Names), got }, true, go, null, null);
                if (code != 0 && code != 3 && code != 4)
                {
                    cat.Stop = "The list of song names could not be read from the cloud, so nothing was changed.";
                    return cat;
                }
                old = ReadTracks(got) ?? new List<Track>();
                // Every name already carried must be in it: a song named anew counts as one removed.
                HashSet<string> carried = new HashSet<string>(old.Select(o => Disk(o.To)), StringComparer.OrdinalIgnoreCase);
                if (old.Count == 0 && File.Exists(list)
                    || links.Any(l => ReadList(Path.Combine(folder, l.Name + ".sent")).Any(x => !carried.Contains(Disk(l.Name + "/" + x.Path)))))
                {
                    cat.Stop = "The list of song names, " + list + ", is damaged or lost and the copy in your Google Drive cannot " +
                        "replace it, so nothing was changed. To start again, delete that file and the files ending in .sent beside " +
                        "it: songs may then arrive twice under new names, but none is removed.";
                    return cat;
                }
                if (old.Count > 0) Rename(got, list);
            }
            List<Track> now = new List<Track>();

            // What each file sounds like is remembered by path, size and time: path, size, time, audio, title, artists.
            string memory = Path.Combine(folder, "heard.txt");
            Dictionary<string, string[]> heard = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
            if (File.Exists(memory))
                foreach (string line in File.ReadAllLines(memory))
                {
                    string[] a = line.Split('\t');
                    if (a.Length == 6) heard[a[0]] = a;
                }
            int at = 0, of = 0;
            try
            {
                foreach (MusicLink l in links)
                {
                    string root = Path.GetFullPath(l.Pc).TrimEnd('\\') + "\\";
                    string[] files = Directory.GetFiles(root, "*", SearchOption.AllDirectories)
                        .Where(f => Array.IndexOf(Kinds, Path.GetExtension(f).ToLowerInvariant()) >= 0)
                        .OrderBy(f => f, StringComparer.Ordinal).ToArray();
                    if (files.Length == 0 && old.Exists(o => o.Here && o.Link == l.Name))
                    {
                        cat.Stop = "No songs were found in " + l.Pc + ", so nothing was changed. Is its disk plugged in?";
                        return cat;
                    }
                    foreach (string full in files)
                    {
                        go();
                        at++;
                        FileInfo f;
                        try { f = new FileInfo(full); }
                        catch (PathTooLongException)
                        {
                            // Not gone on without it: it may be a song that was renamed, and would count as removed.
                            cat.Stop = "Nothing was changed. This song's name is too long for Windows, shorten it: " + full;
                            return cat;
                        }
                        string size = f.Length.ToString(CultureInfo.InvariantCulture);
                        string time = f.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture);
                        string[] h;
                        // NoSound: what an earlier build remembered of a file with nothing to hear.
                        if (!heard.TryGetValue(full, out h) || h[1] != size || h[2] != time || h[3] == NoSound)
                        {
                            if (of == 0) of = links.Sum(x => Directory.GetFiles(x.Pc, "*", SearchOption.AllDirectories)
                                .Count(n => Array.IndexOf(Kinds, Path.GetExtension(n).ToLowerInvariant()) >= 0));
                            Reading = "Reading " + at.ToString("N0", CultureInfo.InvariantCulture) + " of " + of.ToString("N0", CultureInfo.InvariantCulture);
                            heard[full] = h = Hear(full, size, time, go);
                        }
                        now.Add(new Track { Link = l.Name, File = full.Substring(root.Length).Replace('\\', '/'),
                            Audio = h[3], Title = h[4], Artists = h[5], Here = true });
                    }
                }
            }
            // Also after a stop, so that the next run goes on where this one was.
            finally
            {
                Reading = "";
                Write(memory, heard.Values.Select(h => string.Join("\t", h)).ToList());
            }
            Name(old, now, links);

            // The file sent last time stays the one sent; a new song prefers a name without "(1)".
            Dictionary<string, Track> sent = First(old.Where(o => o.Here), o => o.To);
            Track s;
            now = now.OrderBy(t => sent.TryGetValue(t.To, out s) && s.Where == t.Where ? 0 : 1)
                .ThenBy(t => Numbered(t.File) ? 1 : 0).ToList();
            List<Track> songs = First(now, t => t.To).Values.ToList();
            for (int i = 0; i < songs.Count; i++)
                for (int j = i + 1; j < songs.Count; j++)
                {
                    Track a = songs[i], b = songs[j];
                    bool same = a.Audio == b.Audio;
                    if (same || a.Title == b.Title && a.Artists.Split('|').Intersect(b.Artists.Split('|')).Any())
                        cat.Pairs.Add(new Pair { First = a.To, Second = b.To, SameAudio = same });
                }
            // A name once given stays in the list after its song has left the PC.
            HashSet<string> named = new HashSet<string>(now.Select(t => t.To), StringComparer.OrdinalIgnoreCase);
            foreach (Track o in old)
                if (named.Add(o.To)) { o.Here = false; now.Add(o); }
            if (now.Count > 0)
                Write(list, now.ConvertAll(t => string.Join("\t",
                    new[] { t.Here ? "1" : "0", t.Link, t.File, t.To, t.Audio, t.Title, t.Artists })));
            cat.Tracks = now;
            return cat;
        }

        // Sets To. A song that has a name keeps it: found where it was, then anywhere (renamed, moved, copied), then
        // as the file in its place with new tags or sound. Only then does it get a new name.
        static void Name(List<Track> old, List<Track> now, List<MusicLink> links)
        {
            HashSet<string> linked = new HashSet<string>(links.Select(l => l.Name), StringComparer.OrdinalIgnoreCase);
            List<Track> given = old.FindAll(o => linked.Contains(o.To.Split('/')[0]));    // a removed link holds no song
            Dictionary<string, Track> place = First(given, o => o.Where), song = First(given, o => o.Identity);
            HashSet<string> claimed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Track w;
            foreach (Track t in now)
                if (place.TryGetValue(t.Where, out w) && w.Identity == t.Identity) claimed.Add(t.To = w.To);
            foreach (Track t in now)
                if (t.To == null && song.TryGetValue(t.Identity, out w)) claimed.Add(t.To = w.To);
            // The same sound, and the file that had it is gone: renamed, even if that changed what it is called.
            HashSet<string> present = new HashSet<string>(now.Select(t => t.Where), StringComparer.OrdinalIgnoreCase);
            Dictionary<string, Track> left = First(given.Where(o => !present.Contains(o.Where)), o => o.Audio);
            foreach (Track t in now)
                if (t.To == null && left.TryGetValue(t.Audio, out w) && claimed.Add(w.To)) t.To = w.To;
            foreach (Track t in now)
                if (t.To == null && place.TryGetValue(t.Where, out w) && (w.Here || w.Title == t.Title && w.Artists == t.Artists)
                    && claimed.Add(w.To)) t.To = w.To;
            HashSet<string> taken = new HashSet<string>(old.Select(o => o.To), StringComparer.OrdinalIgnoreCase);
            taken.UnionWith(claimed);
            foreach (Track t in now) if (t.To != null && !song.ContainsKey(t.Identity)) song[t.Identity] = t;
            foreach (Track t in now.Where(x => x.To == null).OrderBy(x => Numbered(x.File) ? 1 : 0).ToList())
            {
                if (song.TryGetValue(t.Identity, out w)) { t.To = w.To; continue; }    // one file for both
                // One Unicode form: the cloud takes two that look alike for one file.
                string path = t.Link + "/" + Normal(Clean(t.File), NormalizationForm.FormC), ext = Path.GetExtension(path);
                t.To = path;
                for (int n = 2; !taken.Add(t.To); n++) t.To = path.Substring(0, path.Length - ext.Length) + " (" + n + ")" + ext;
                song[t.Identity] = t;
            }
        }

        static Dictionary<string, Track> First(IEnumerable<Track> tracks, Func<Track, string> key)
        {
            Dictionary<string, Track> d = new Dictionary<string, Track>(StringComparer.OrdinalIgnoreCase);
            foreach (Track t in tracks)
                if (!d.ContainsKey(key(t))) d[key(t)] = t;
            return d;
        }

        static bool Numbered(string file)
        {
            return Regex.IsMatch(Path.GetFileNameWithoutExtension(file), @"\(\d+\)(_spotdown\.org)?$", RegexOptions.IgnoreCase);
        }

        // Only the downloader's tag comes off: nothing else in his names was proven safe to change.
        static string Clean(string file)
        {
            string name = Path.GetFileName(file), ext = Path.GetExtension(file);
            string stem = Regex.Replace(Path.GetFileNameWithoutExtension(file), @"_spotdown\.org(?=( ?\(\d+\))?$)", "",
                RegexOptions.IgnoreCase);
            return stem.Trim(' ', '.') == "" ? file : file.Substring(0, file.Length - name.Length) + stem + ext;
        }

        const string NoSound = "E3B0C44298FC1C149AFBF4C8996FB92427AE41E4649B934CA495991B7852B855";      // the hash of nothing

        // What the file sounds like (a hash without the MP3 tags) and what its tags call it. Never all of it in memory.
        static string[] Hear(string full, string size, string time, Action go)
        {
            string title = "", artist = "", audio;
            using (FileStream f = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (SHA256 sha = SHA256.Create())
            {
                long a = 0, b = f.Length;
                if (full.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase))
                {
                    byte[] h;
                    while (a + 10 <= b && Encoding.ASCII.GetString(h = Bytes(f, a, 10), 0, 3) == "ID3")
                    {
                        int length = Number(h, 6, 4, 7);
                        Tags(h, Bytes(f, a + 10, (int)Math.Max(0, Math.Min(length, b - a - 10))), ref title, ref artist);
                        a += 10 + length + ((h[5] & 16) != 0 ? 10 : 0);
                    }
                    a = Math.Min(a, b);
                    f.Position = a;
                    while (a < b && f.ReadByte() == 0) a++;              // padding left after a tag
                    while (true)
                    {
                        if (b - a >= 128 && Encoding.ASCII.GetString(Bytes(f, b - 128, 3)) == "TAG") b -= 128;
                        else if (b - a >= 32 && Encoding.ASCII.GetString(h = Bytes(f, b - 32, 32), 0, 8) == "APETAGEX")
                        {
                            long length = BitConverter.ToInt32(h, 12) + ((h[23] & 0x80) != 0 ? 32L : 0);
                            if (length < 32 || length > b - a) break;
                            b -= length;
                        }
                        else break;
                    }
                }
                f.Position = a;
                Chunks(f, b - a, (d, n) => sha.TransformBlock(d, 0, n, null, 0), go);
                sha.TransformFinalBlock(new byte[0], 0, 0);
                // Nothing but tags or zeros (a cut off download): like no other file, so never taken for one.
                audio = b > a ? BitConverter.ToString(sha.Hash).Replace("-", "") : "none " + full;
            }
            string called = Fold(title);
            if (called == "") called = Path.GetFileNameWithoutExtension(Clean(Path.GetFileName(full))).ToLowerInvariant();
            string by = string.Join("|", Regex.Split(artist.ToLowerInvariant(), @"\s*(?:,|;|/|&| feat\.? | ft\. | and | x )\s*")
                .Select(x => Fold(x)).Where(x => x != "").Distinct().OrderBy(x => x, StringComparer.Ordinal).ToArray());
            return new[] { full, size, time, audio, called, by };
        }

        // count bytes through a small buffer, asking about Stop every MB.
        static void Chunks(Stream from, long count, Action<byte[], int> use, Action go)
        {
            byte[] buffer = new byte[1 << 16];
            for (int i = 1; count > 0; i++)
            {
                int n = from.Read(buffer, 0, (int)Math.Min(count, buffer.Length));
                if (n == 0) throw new IOException("A song changed while it was read.");
                use(buffer, n);
                count -= n;
                if (i % 16 == 0) go();
            }
        }

        static byte[] Bytes(Stream f, long at, int count)
        {
            byte[] d = new byte[count];
            f.Position = at;
            for (int got = 0, n; got < count && (n = f.Read(d, got, count - got)) > 0; got += n) { }
            return d;
        }

        // Title and artist from one ID3v2 tag: its 10 byte header and what follows.
        // shortcut: per-frame flags of ID3 2.4 are not undone; do it if a tagger that sets them turns up.
        static void Tags(byte[] header, byte[] tag, ref string title, ref string artist)
        {
            int version = header[3], flags = header[5];
            if (version < 4 && (flags & 0x80) != 0)        // FF 00 stands for FF
                tag = tag.Where((x, k) => !(x == 0 && k > 0 && tag[k - 1] == 0xFF)).ToArray();
            int i = 0, id = version == 2 ? 3 : 4, head = version == 2 ? 6 : 10;
            if (version >= 3 && (flags & 0x40) != 0 && tag.Length >= 4)
                i = version == 4 ? Number(tag, 0, 4, 7) : 4 + Number(tag, 0, 4, 8);
            while (i >= 0 && i + head <= tag.Length && tag[i] != 0)
            {
                string name = Encoding.ASCII.GetString(tag, i, id);
                int n = version == 2 ? Number(tag, i + 3, 3, 8) : Number(tag, i + 4, 4, version == 4 ? 7 : 8);
                i += head;
                if (n < 0 || n > tag.Length - i) break;
                bool isTitle = name == "TIT2" || name == "TT2", isArtist = name == "TPE1" || name == "TP1";
                if ((isTitle || isArtist) && n > 1)
                {
                    int code = tag[i], skip = 1;
                    Encoding e = code == 3 ? Encoding.UTF8 : code == 2 ? Encoding.BigEndianUnicode
                        : code == 1 ? Encoding.Unicode : Encoding.GetEncoding(28591);
                    if (code == 1 && n >= 3 && (tag[i + 1] == 0xFE || tag[i + 1] == 0xFF))
                    {
                        skip = 3;
                        if (tag[i + 1] == 0xFE) e = Encoding.BigEndianUnicode;
                    }
                    string text = e.GetString(tag, i + skip, n - skip).Trim('\0').Replace("\0\uFEFF", "/").Replace('\0', '/');
                    if (isTitle) title = text; else artist = text;
                }
                i += n;
            }
        }

        // A big-endian number; ID3 uses 7 bits of a byte in some places.
        static int Number(byte[] d, int at, int bytes, int bits)
        {
            int n = 0;
            for (int i = 0; i < bytes; i++) n = n << bits | d[at + i];
            return n;
        }

        // For comparing titles and artists: no capitals, punctuation or double spaces.
        static string Fold(string s)
        {
            return Regex.Replace(Normal(s, NormalizationForm.FormKC).ToLowerInvariant().Replace("&", " and "),
                @"[^\p{L}\p{M}\p{N}]+", " ").Trim();
        }

        // A tag or a name with a broken character cannot be normalised: it is used as it is.
        static string Normal(string s, NormalizationForm form)
        {
            try { return s.Normalize(form); }
            catch (ArgumentException) { return s; }
        }

        // Hard links only work on the song's own disk.
        string UploadRoot(MusicLink link)
        {
            string disk = Path.GetPathRoot(Path.GetFullPath(link.Pc));
            return string.Equals(disk, Path.GetPathRoot(Path.GetFullPath(folder)), StringComparison.OrdinalIgnoreCase)
                ? Path.Combine(Path.GetFullPath(folder), "upload") : Path.Combine(disk, "Music upload (links)");
        }

        // Makes upload\<link> hold exactly this link's songs under their laptop names: second names, not copies.
        // Deleting one never touches the song. unsent gets the songs whose path there is too long. Returns why not.
        static string Stage(string upload, MusicLink link, List<MusicLink> links, List<Track> tracks, List<string> unsent,
            List<string> copies, Action go)
        {
            string mark = Path.Combine(upload, "read me.txt");
            if (links.Exists(l => Overlap(upload, l.Pc))
                || Directory.Exists(upload) && !File.Exists(mark) && Directory.GetFileSystemEntries(upload).Length > 0)
                return "The folder " + upload + " holds something else, so nothing was changed.";
            string dir = Path.Combine(upload, link.Name);
            Directory.CreateDirectory(dir);
            File.WriteAllText(mark, "These are second names of your songs, not copies. Deleting this folder deletes no song.");

            Dictionary<string, string> songRoot = links.ToDictionary(l => l.Name, l => Path.GetFullPath(l.Pc));
            Dictionary<string, string> want = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> ours = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Track t in tracks)
            {
                string[] to = t.To.Split(new[] { '/' }, 2);
                if (!string.Equals(to[0], link.Name, StringComparison.OrdinalIgnoreCase)) continue;
                string target = Path.Combine(dir, to[1].Replace('/', '\\'));
                ours.Add(target);
                if (t.Here && !want.ContainsKey(target))
                    want[target] = Path.Combine(songRoot[t.Link], t.File.Replace('/', '\\'));
            }
            foreach (string file in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
            {
                if (want.ContainsKey(file)) continue;
                // A file we never named may be his only copy of a song.
                if (!ours.Contains(file) && !file.EndsWith(".new", StringComparison.OrdinalIgnoreCase))
                    return "Nothing was sent: Music did not put this file in its upload folder. Move it out: " + file;
                Unlink(file);
            }
            foreach (KeyValuePair<string, string> w in want)
            {
                go();
                try
                {
                    string fresh = w.Key + ".new";
                    Directory.CreateDirectory(Path.GetDirectoryName(w.Key));
                    // Always a new link: NTFS shows a second name's old size and date after the song was written to,
                    // and rclone goes by what the folder shows.
                    if (!CreateHardLink(fresh, w.Value, IntPtr.Zero))
                    {
                        // exFAT or a USB stick: a real copy, until it is sent.
                        copies.Add(w.Key);
                        FileInfo there = new FileInfo(w.Key), song = new FileInfo(w.Value);
                        if (there.Exists && there.Length == song.Length && there.LastWriteTimeUtc == song.LastWriteTimeUtc)
                            continue;
                        using (FileStream from = File.OpenRead(w.Value))
                        using (FileStream to = File.Create(fresh))
                            Chunks(from, from.Length, (d, n) => to.Write(d, 0, n), go);
                        File.SetLastWriteTimeUtc(fresh, song.LastWriteTimeUtc);
                    }
                    Unlink(w.Key);
                    File.Move(fresh, w.Key);
                }
                catch (PathTooLongException) { unsent.Add(w.Key.Substring(dir.Length + 1).Replace('\\', '/')); }
            }
            return null;
        }

        // Takes one name away. A second name shares the song's read-only mark, so Windows is told to pass over it
        // and the song is not touched. Where that cannot be done (a copy on exFAT) the mark is the copy's own.
        static void Unlink(string file)
        {
            try { File.Delete(file); }
            catch (UnauthorizedAccessException)
            {
                // DELETE access; shared with all; open what is there.
                using (SafeFileHandle h = CreateFile(file, 0x10000, 7, IntPtr.Zero, 3, 0x200000, IntPtr.Zero))
                {
                    int flags = 1 | 2 | 0x10;      // FileDispositionInfoEx: delete, at once, also when read-only
                    if (!h.IsInvalid && SetFileInformationByHandle(h, 21, ref flags, 4)) return;
                }
                FileAttributes was = File.GetAttributes(file);
                File.SetAttributes(file, FileAttributes.Normal);
                try { File.Delete(file); }
                catch { File.SetAttributes(file, was); throw; }
            }
        }

        static bool Overlap(string a, string b)
        {
            a = Path.GetFullPath(a).TrimEnd('\\') + "\\"; b = Path.GetFullPath(b).TrimEnd('\\') + "\\";
            return a.StartsWith(b, StringComparison.OrdinalIgnoreCase) || b.StartsWith(a, StringComparison.OrdinalIgnoreCase);
        }

        // Null when the file is not there, holds nothing, or is damaged (zeros after a power cut).
        static List<Track> ReadTracks(string file)
        {
            if (!File.Exists(file)) return null;
            List<Track> tracks = new List<Track>();
            foreach (string line in File.ReadAllLines(file))
            {
                string[] a = line.Split('\t');
                if (a.Length != 7 || a[3].IndexOf('/') <= 0) return null;
                tracks.Add(new Track { Here = a[0] == "1", Link = a[1], File = a[2], To = a[3], Audio = a[4], Title = a[5],
                    Artists = a[6] });
            }
            return tracks.Count > 0 ? tracks : null;
        }

        Changes Bring(MusicLink link, GoneSongs gone, Func<int, int, bool> progress)
        {
            string bad = Bad(link);
            if (bad != null) return new Changes { Stop = bad };
            string laptop = Path.GetFullPath(link.Laptop).TrimEnd('\\');
            // The same path on both computers is fine on the laptop, but not before anything was ever fetched there.
            if (File.Exists(Path.Combine(folder, link.Name + ".sent"))
                || Overlap(link.Pc, laptop) && Directory.Exists(link.Pc) && !File.Exists(Path.Combine(folder, link.Name + ".got")))
                return new Changes { Stop = "This computer is where " + link.Name + " comes from, so nothing is brought into it." };
            string beside = Path.GetDirectoryName(laptop);
            if (beside == null) return new Changes { Stop = "Choose a folder on the laptop, not a whole disk." };
            string day = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            string removed = Path.Combine(beside, "Removed songs", day, link.Name);
            // A new folder every run: nothing set aside before is written over.
            for (int n = 2; Directory.Exists(removed); n++)
                removed = Path.Combine(beside, "Removed songs", day + " (" + n + ")", link.Name);
            return Run(link, CloudOf(link.Name), laptop, ".got", removed, gone, new string[0], progress);
        }

        string CloudOf(string name) { return cloud.TrimEnd('/') + "/" + name; }

        Changes Run(MusicLink link, string from, string to, string kind, string removed, GoneSongs gone,
            ICollection<string> unsent, Func<int, int, bool> progress)
        {
            string listFile = Path.Combine(folder, link.Name + kind), names = listFile + ".files";
            Action go = () => Go(progress, 0, 0);
            List<Song> last = ReadList(listFile);
            // removed == null is a send. Only the cloud's side is hashed: it knows its hashes, a disk must read every song.
            List<Song> now = List(from, removed != null, go), there = List(to, removed == null, go);
            if (now == null || there == null)
                return Stopped("The songs could not be listed, so nothing was changed. Check the internet and try again.");
            Changes c = Plan(last, now, there, removed == null);
            c.Gone.RemoveAll(s => unsent.Contains(s.Path));      // still on the PC: not to be removed anywhere
            if (c.Stop != null && !(c.Ask && gone != GoneSongs.Ask)) return c;
            c.Stop = null; c.Ask = false;

            // A fetch by itself never replaces a song that is not as it was last fetched: named, and its old line kept.
            HashSet<string> own = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (removed != null && gone == GoneSongs.Later)
            {
                Dictionary<string, Song> had = Index(last), found = Index(there);
                Song before;
                foreach (Song s in c.Changed)
                    if (!had.TryGetValue(s.Path, out before) || !Same(before, found[s.Path])) own.Add(s.Path);
                c.Changed.RemoveAll(s => own.Contains(s.Path));
            }

            // What this run brings counts as carried even if it is cut off, so a later delete on the PC is followed.
            List<Song> coming = new List<Song>(last);
            coming.AddRange(c.New);
            foreach (KeyValuePair<Song, Song> m in c.Moved) coming.Add(m.Value);
            WriteList(listFile, coming);

            int total = c.New.Count + c.Changed.Count;
            if (removed != null)
                c.Stop = Take(c, last, now, from, to, Path.Combine(Path.GetDirectoryName(to), "Arriving songs", link.Name), removed,
                    names, gone, progress);
            else
            {
                // rclone sees only the files named here, so what is not named cannot be touched.
                Dictionary<string, Song> src = Index(now), leaving = Index(c.Gone), kept = Index(c.OnlyThere);
                bool keep = gone == GoneSongs.Keep || gone == GoneSongs.Later;
                if (keep) foreach (Song s in c.Gone) kept[s.Path] = s;
                foreach (KeyValuePair<Song, Song> m in c.Moved) leaving[m.Key.Path] = m.Key;
                HashSet<string> files = new HashSet<string>(StringComparer.Ordinal);    // both spellings of a re-capitalised name
                foreach (List<Song> side in new[] { now, there })
                    foreach (Song s in side)
                        if (!kept.ContainsKey(s.Path) && (src.ContainsKey(s.Path) || leaving.ContainsKey(s.Path)))
                            files.Add(s.Path);
                int deletes = c.Moved.Count + (keep ? 0 : c.Gone.Count);
                int[] done = { 0 };
                if (files.Count > 0 && !Transfer(new List<string> { "sync", from, to, "--track-renames", "--fix-case",
                        "--max-delete", deletes.ToString(CultureInfo.InvariantCulture) },     // a second belt
                        files, names, done, total, progress))
                    c.Stop = "Not everything was sent (" + Math.Min(done[0], total) + " of " + total + " songs). Check the " +
                        "internet and free space, then press Sync again.";
            }
            if (c.Stop != null) return c;
            if (gone == GoneSongs.Later) now.AddRange(c.Gone);
            if (own.Count > 0)
            {
                c.Note = (c.Note == null ? "" : c.Note + " ") + "Not replaced, because they were changed on this computer: " +
                    string.Join(", ", own.Take(5).ToArray()) + (own.Count > 5 ? " and " + (own.Count - 5) + " more." : ".");
                now.RemoveAll(s => own.Contains(s.Path));
                now.AddRange(last.Where(s => own.Contains(s.Path)));
            }
            WriteList(listFile, now);
            if (progress != null) progress(total, total);
            return c;
        }

        // rclone on just these files; done[0] counts those it copies. True when all went well.
        bool Transfer(List<string> a, IEnumerable<string> files, string names, int[] done, int total,
            Func<int, int, bool> progress)
        {
            a.AddRange(new[] { "--files-from-raw", names, "--partial-suffix", Half, "--use-json-log", "-v", "--stats", "500ms" });
            try
            {
                File.WriteAllLines(names, files);
                // rclone's own words are not passed on or logged: they can hold web addresses.
                return Rclone(a, false, () => Go(progress, Math.Min(done[0], total), total), null,
                    line => { if (Regex.IsMatch(line, "\"msg\":\"(Multi-thread )?Copied \\(")) done[0]++; }) == 0;
            }
            finally { File.Delete(names); }
        }

        // Cloud to laptop. Songs arrive beside the music folder (same disk) and move in one by one, each only when it
        // is whole: whenever this is cut, every song is still there, old or new. Returns why not all of it was done.
        string Take(Changes c, List<Song> last, List<Song> now, string from, string to, string arriving, string removed, string names,
            GoneSongs gone, Func<int, int, bool> progress)
        {
            List<Song> wanted = c.New.Concat(c.Changed).ToList();
            int total = wanted.Count, arrived = 0;
            int[] done = { 0 };
            Action go = () => Go(progress, Math.Min(done[0], total), total);
            List<string> failed = new List<string>(), his = new List<string>(), longer = new List<string>();
            Dictionary<string, Song> had = Index(last);
            Func<Song, string> waiting = s => Path.Combine(arriving, Disk(s.Path));

            // --checksum: what a cut run left is used only when its inside is right, not just its size and date.
            bool all = total == 0 || Transfer(new List<string> { "copy", from, arriving, "--checksum" },
                wanted.ConvertAll(s => s.Path), names, done, total, progress);

            foreach (Song s in wanted)
            {
                go();
                Try(s.Path, failed, () =>
                {
                    if (!Whole(waiting(s), s, go)) { File.Delete(waiting(s)); failed.Add(s.Path); return; }
                    string song = Path.Combine(to, Disk(s.Path)), old = Path.Combine(removed, Disk(s.Path));
                    bool there = File.Exists(song), aside = false;
                    try
                    {
                        if (there)
                        {
                            Directory.CreateDirectory(Path.GetDirectoryName(old));
                            File.SetAttributes(song, FileAttributes.Normal);
                            // The old one gets a second name in this run's set, then the new one takes its place in one step.
                            if (!CreateHardLink(old, song, IntPtr.Zero))
                            {
                                SameDisk();
                                File.Move(song, old);      // exFAT has no hard links; Move never writes over
                            }
                            aside = true;
                        }
                        Rename(waiting(s), song);
                    }
                    catch
                    {
                        // Nothing half done stays: the second name goes, or the old song comes back.
                        if (aside) { if (File.Exists(song)) Unlink(old); else File.Move(old, song); }
                        if (there) Prune(old);
                        throw;
                    }
                    arrived++;
                    if (there && !Note(had, s.Path, old)) his.Add(s.Path);
                }, longer);
            }
            foreach (KeyValuePair<Song, Song> m in c.Moved)
                Try(m.Value.Path, failed, () => Rename(Path.Combine(to, Disk(m.Key.Path)), Path.Combine(to, Disk(m.Value.Path))), longer);
            if (gone != GoneSongs.Keep && gone != GoneSongs.Later)
                foreach (Song s in c.Gone)
                    Try(s.Path, failed, () =>
                    {
                        string old = Path.Combine(removed, Disk(s.Path));
                        Directory.CreateDirectory(Path.GetDirectoryName(old));
                        File.Move(Path.Combine(to, Disk(s.Path)), old);
                        Note(had, s.Path, old);
                    }, longer);
            if (his.Count > 0)
                c.Note = "Moved to Removed songs, because a song from the PC has the same name: " +
                    string.Join(", ", his.Take(5).ToArray()) + (his.Count > 5 ? " and " + (his.Count - 5) + " more." : ".");
            if (longer.Count > 0)
            {
                // Not a stop: the other folders and the settings still travel.
                c.Note = (c.Note == null ? "" : c.Note + " ") + "Too long for Windows and not brought (" + longer.Count + "): " + longer[0];
                // Listed as before, so that each is tried and named again.
                now.RemoveAll(s => longer.Contains(s.Path));
                now.AddRange(last.Where(s => longer.Contains(s.Path)));
            }

            if (!all || failed.Count > 0)
                return "Not everything arrived (" + arrived + " of " + total + " songs" +
                    (failed.Count > 0 ? ", first missing: " + failed[0] : "") +
                    "). Close any open song, check the internet and free space, then press Sync again.";
            // Only names from this run and our list, and rclone's half files, then empty folders: never what he put there.
            List<string> none = new List<string>();
            Try(arriving, none, () =>
            {
                foreach (string file in wanted.Concat(last).Select(waiting).Concat(Directory.GetFiles(arriving, "*" + Half, SearchOption.AllDirectories)))
                    Try(file, none, () => File.Delete(file));
                foreach (string dir in Directory.GetDirectories(arriving, "*", SearchOption.AllDirectories)
                        .OrderByDescending(d => d.Length).Concat(new[] { arriving, Path.GetDirectoryName(arriving) }))
                    Try(dir, none, () => Directory.Delete(dir));      // refused while anything is in it
            });
            return null;
        }

        // One song's trouble (open, too long) does not stop the others: it is counted and named.
        static void Try(string name, List<string> failed, Action work, List<string> tooLong = null)
        {
            try { work(); }
            catch (PathTooLongException) { (tooLong ?? failed).Add(name); }
            catch (IOException) { failed.Add(name); }
            catch (UnauthorizedAccessException) { failed.Add(name); }
        }

        static void Rename(string from, string to)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            if (MoveFileEx(from, to, 1)) return;      // 1: replace
            SameDisk();
            throw to.Length > 259 ? new PathTooLongException() : new IOException("Windows would not move " + from);
        }

        // Error 17: not the same disk (a junction). No song can be moved there in one step, so the whole run ends.
        static void SameDisk()
        {
            if (Marshal.GetLastWin32Error() == 17)
                throw new NotSupportedException("the laptop folder leads to another disk. Choose the folder on that disk itself.");
        }

        // Right size and right sum, and pushed to the disk before it may move in: after a power cut a file can have
        // its size and hold rubbish. A file that cannot be opened is not whole.
        static bool Whole(string file, Song s, Action go)
        {
            if (!File.Exists(file)) return false;
            try
            {
                using (FileStream f = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete))
                using (MD5 md5 = MD5.Create())
                {
                    if (f.Length != s.Size) return false;
                    if (s.Hash != null)          // Drive and a disk always give one
                    {
                        Chunks(f, f.Length, (d, n) => md5.TransformBlock(d, 0, n, null, 0), go);
                        md5.TransformFinalBlock(new byte[0], 0, 0);
                        if (!string.Equals(BitConverter.ToString(md5.Hash).Replace("-", ""), s.Hash,
                            StringComparison.OrdinalIgnoreCase)) return false;
                    }
                    f.Flush(true);
                    return true;
                }
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        // The name rclone gives a file on a Windows disk: what Windows cannot hold is written as a look-alike.
        // shortcut: a name that holds a look-alike itself is not mapped; it is then reported, never lost.
        static string Disk(string path)
        {
            path = Regex.Replace(path, "[<>\"?*:|\\\\]", m => ((char)(m.Value[0] + 0xFEE0)).ToString());
            path = Regex.Replace(Regex.Replace(path, " (?=/|$)", "\u2420"), @"\.(?=/|$)", "\uFF0E");
            return path.Replace('/', '\\');
        }

        // Every file under path; empty when the folder is not there yet; null when it could not be read.
        List<Song> List(string path, bool hash, Action go)
        {
            List<string> a = new List<string> { "lsjson", "-R", "--files-only", path };
            if (hash) a.AddRange(new[] { "--hash", "--hash-type", "md5" });
            StringBuilder text = new StringBuilder();
            int code = Rclone(a, true, go, text, null);
            if (code == 3) return new List<Song>();      // rclone: directory not found
            if (code != 0) return null;
            JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            List<Song> songs = new List<Song>();
            foreach (Dictionary<string, object> e in (object[])json.DeserializeObject(text.ToString()))
            {
                Song s = new Song { Path = (string)e["Path"], Size = Convert.ToInt64(e["Size"]),
                    Time = DateTimeOffset.Parse((string)e["ModTime"], CultureInfo.InvariantCulture).UtcDateTime };
                object hashes, md5;
                if (e.TryGetValue("Hashes", out hashes) && ((Dictionary<string, object>)hashes).TryGetValue("md5", out md5)
                    && (string)md5 != "") s.Hash = (string)md5;
                if (!s.Path.EndsWith(Half, StringComparison.Ordinal)) songs.Add(s);
            }
            return songs;
        }

        // Music's own runs: behind the rest of the PC (furthest when it only looks). The only secrets are in its config file.
        int Rclone(List<string> args, bool looking, Action go, StringBuilder output, Action<string> log)
        {
            // 8 at once: on the real Drive songs go at about 12 MB/s, at 3 at once 2 MB/s. Low priority all the same.
            args.AddRange(new[] { "--config", config, "--ask-password=false", "--transfers", Unattended ? "4" : "8", "--checkers", "8",
                "--buffer-size", "1M", "--multi-thread-streams", "0" });
            bool signedOut = false;
            int code = Rclone(rclone, string.Join(" ", args.ConvertAll(Quote).ToArray()), go, output,
                line => { signedOut |= line.Contains("invalid_grant"); if (log != null) log(line); }, 0,
                looking ? ProcessPriorityClass.Idle : ProcessPriorityClass.BelowNormal);
            if (code != 0 && signedOut) throw new IOException(SignedOut);
            return code;
        }

        // rclone: hidden, stdin closed, ended with us also by a crash, and go() (which throws on Stop) asked five times a
        // second. -1 after seconds (0: no limit). What it says goes only where the caller asks: it can hold the token.
        internal static int Rclone(string exe, string arguments, Action go, StringBuilder output, Action<string> log,
            int seconds = 0, ProcessPriorityClass priority = ProcessPriorityClass.Normal)
        {
            using (Process p = new Process())
            {
                ProcessStartInfo info = p.StartInfo;
                info.FileName = exe;
                info.Arguments = arguments;
                info.UseShellExecute = false; info.CreateNoWindow = true;
                info.RedirectStandardInput = info.RedirectStandardOutput = info.RedirectStandardError = true;
                info.StandardOutputEncoding = info.StandardErrorEncoding = Encoding.UTF8;
                if (output != null) p.OutputDataReceived += (o, e) => output.Append(e.Data).Append('\n');
                if (log != null) p.ErrorDataReceived += (o, e) => { if (e.Data != null) log(e.Data); };
                p.Start();
                try
                {
                    Tie(p);                                      // or it could go on holding the sign-in port
                    p.StandardInput.Close();
                    try { p.PriorityClass = priority; }
                    catch (InvalidOperationException) { }        // already over
                    p.BeginOutputReadLine(); p.BeginErrorReadLine();
                    Stopwatch clock = Stopwatch.StartNew();
                    while (!p.WaitForExit(200))
                    {
                        go();
                        if (seconds > 0 && clock.Elapsed.TotalSeconds > seconds) return -1;
                    }
                    p.WaitForExit();                             // until the last lines are in
                    go();
                    return p.ExitCode;
                }
                finally
                {
                    try { if (!p.HasExited) { p.Kill(); p.WaitForExit(5000); } }
                    catch (Win32Exception) { }                   // it ended just now
                    catch (InvalidOperationException) { }
                }
            }
        }

        // Does any program have this file open? SQLite holds rekordbox's library while connected and lets go when it ends, also
        // when killed. The -wal file beside it can stay behind after a crash, so it says nothing.
        internal static bool Held(string file)
        {
            if (!File.Exists(file)) return false;
            try { using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None)) return false; }
            catch (IOException) { return true; }
        }

        // Also for every other rclone the app starts: none may outlive it.
        internal static void Tie(Process p) { AssignProcessToJobObject(Job, p.Handle); }

        // A job object that ends its processes when its last handle closes, which is when we end.
        static IntPtr NewJob()
        {
            IntPtr job = CreateJobObject(IntPtr.Zero, null);
            byte[] limits = new byte[IntPtr.Size == 8 ? 144 : 112];      // JOBOBJECT_EXTENDED_LIMIT_INFORMATION
            limits[17] = 0x20;                                           // LimitFlags: KILL_ON_JOB_CLOSE
            SetInformationJobObject(job, 9, limits, limits.Length);
            return job;
        }

        // Windows rules: backslashes count only before a quote.
        static string Quote(string a)
        {
            return "\"" + Regex.Replace(Regex.Replace(a, "(\\\\*)\"", "$1$1\\\""), "(\\\\+)$", "$1$1") + "\"";
        }

        // One song per line: size, time, hash, path.
        static List<Song> ReadList(string file)
        {
            List<Song> songs = new List<Song>();
            if (!File.Exists(file)) return songs;
            foreach (string line in File.ReadAllLines(file))
            {
                string[] a = line.Split('\t');
                long size, ticks;
                // A damaged line is skipped: a song we do not know about is never removed.
                if (a.Length == 4 && long.TryParse(a[0], out size) && long.TryParse(a[1], out ticks))
                    songs.Add(new Song { Size = size, Time = new DateTime(ticks, DateTimeKind.Utc),
                        Hash = a[2] == "" ? null : a[2], Path = a[3] });
            }
            return songs;
        }

        static void WriteList(string file, List<Song> songs)
        {
            Write(file, songs.ConvertAll(s => s.Size + "\t" + s.Time.Ticks + "\t" + s.Hash + "\t" + s.Path));
        }

        // Only when it differs: a list written again with the same lines would go up again, and the laptop would be told of news.
        static void Write(string file, List<string> lines)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(string.Concat(lines.Select(l => l + "\r\n")));
            if (!File.Exists(file) || !File.ReadAllBytes(file).SequenceEqual(bytes)) Write(file, bytes);
        }

        // Whole or not at all, and on the disk before it takes the old one's place: a power cut leaves the old file
        // or the new one.
        internal static void Write(string file, byte[] bytes)
        {
            file = Path.GetFullPath(file);
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            using (FileStream f = new FileStream(file + ".new", FileMode.Create))
            {
                f.Write(bytes, 0, bytes.Length);
                f.Flush(true);
            }
            if (File.Exists(file)) File.Replace(file + ".new", file, null);
            else File.Move(file + ".new", file);
        }
    }
}
