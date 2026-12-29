// Auto.cs on stand-ins only: a made-up rekordbox library on each "computer", a local folder for Google Drive, its own clock.
// The library is exported for real; the laptop's import is a note of the call, but in Fresh (LibraryTest has the import itself). All in its own
// folder beside the exe, deleted at the end. One line per check; the exit code is the number of failures.
// First argument, optional: where rclone.exe is. e_sqlcipher.dll must lie beside the exe.
// csc /platform:x64 /main:AutoTest /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll music\Auto.cs music\Music.cs music\Drive.cs
//     music\Library.cs music\Prefs.cs music\DjStart.cs music\AutoTest.cs
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using RaveSpeakers;

static class AutoTest
{
    static int failures;

    static void Check(bool ok, string text)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + text);
        if (!ok) failures++;
    }

    static string Put(string file, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        File.WriteAllText(file, content);
        return file;
    }

    static void Sql(string master, string sql, params object[] args) { using (Db db = new Db(master)) db.Run(sql, args); }

    // Only the tables and columns that Export reads.
    static void Database(string master, string[] songs)
    {
        Put(master, "");
        using (Db db = new Db(master))
        {
            // Db makes its key from the file's first 16 bytes, so a new file must start with the ones it was made with: none.
            db.Run("pragma cipher_salt=\"x'00000000000000000000000000000000'\"");
            db.Run("create table djmdContent (ID text, FolderPath text, Title text, rb_local_deleted int, ArtistID text, RemixerID text, " +
                "OrgArtistID text, ComposerID text, AlbumID text, GenreID text, KeyID text, LabelID text, OrgFolderPath text, " +
                "rb_LocalFolderPath text, DeviceID text, MasterDBID text, FileSize int, Analysed int, AnalysisDataPath text, AnalysisUpdated text, " +
                "ContentLink int, DJPlayCount int)");
            db.Run("create table contentFile (ID text, ContentID text, Path text, Hash text, rb_local_path text, rb_temp_path text, rb_local_deleted int)");
            foreach (string t in "djmdCue contentCue djmdMixerParam".Split(' '))
                db.Run("create table " + t + " (ID text, ContentID text, InMsec int, rb_local_deleted int)");
            foreach (string t in "djmdArtist djmdAlbum djmdGenre djmdKey djmdLabel".Split(' '))
                db.Run("create table " + t + " (ID text, Name text, ScaleName text, AlbumArtistID text)");
            db.Run("create table djmdPlaylist (ID text, Name text, Attribute int, ParentID text, Seq int, rb_local_deleted int)");
            db.Run("create table djmdSongPlaylist (ID text, PlaylistID text, ContentID text, TrackNo int, rb_local_deleted int)");
            db.Run("create table agentRegistry (registry_id text, int_1 int)");
            db.Run("create table djmdProperty (DBID text)");
            db.Run("insert into djmdProperty values ('1')");
            for (int i = 0; i < songs.Length; i++)
            {
                string id = i.ToString();
                string grid = "/PIONEER/USBANLZ/" + i + "/ANLZ0000";
                db.Run("insert into djmdContent (ID, FolderPath, Title, rb_local_deleted, Analysed, AnalysisDataPath, DJPlayCount) " +
                    "values (?, ?, ?, 0, 1, ?, 0)", id, songs[i].Replace('\\', '/'), "t" + i, grid + ".DAT");
                foreach (string e in new[] { ".DAT", ".EXT", ".2EX" })
                    db.Run("insert into contentFile (ID, ContentID, Path, rb_local_deleted) values (?, ?, ?, 0)", id + e, id, grid + e);
            }
        }
    }

    // A whole one, as the laptop's import needs it: every table and column it reads or writes.
    static void Whole(string master, string id)
    {
        const string End = ", rb_local_deleted int, rb_local_usn int, created_at text, updated_at text)";
        Put(master, "");
        Put(Path.Combine(Path.GetDirectoryName(master), "masterPlaylists6.xml"), "<MASTER_PLAYLIST><PLAYLISTS></PLAYLISTS></MASTER_PLAYLIST>");
        using (Db db = new Db(master))
        {
            db.Run("pragma cipher_salt=\"x'00000000000000000000000000000000'\"");
            db.Run("create table djmdContent (ID text, UUID text, FolderPath text, FileNameL text, FileSize int, Title text, Analysed int, AnalysisDataPath text, " +
                "AnalysisUpdated text, ContentLink int, BPM int, Length int, BitDepth int, SampleRate int, CueUpdated text, DJPlayCount int, ArtistID text, " +
                "RemixerID text, OrgArtistID text, ComposerID text, AlbumID text, GenreID text, KeyID text, LabelID text, OrgFolderPath text, " +
                "rb_LocalFolderPath text, DeviceID text, MasterDBID text" + End);
            db.Run("create table contentFile (ID text, ContentID text, Path text, Hash text, Size int, rb_local_path text, rb_temp_path text" + End);
            db.Run("create table djmdCue (ID text, ContentID text, ContentUUID text, Kind int, InMsec int, OutMsec int, Color int, ColorTableIndex int, Comment text" + End);
            db.Run("create table contentCue (ID text, ContentID text, Cues text" + End);
            db.Run("create table djmdMixerParam (ID text, ContentID text" + End);
            foreach (string t in "djmdArtist djmdAlbum djmdGenre djmdKey djmdLabel".Split(' '))
                db.Run("create table " + t + " (ID text, Name text, ScaleName text, AlbumArtistID text" + End);
            db.Run("create table djmdPlaylist (ID text, UUID text, Name text, Attribute int, ParentID text, Seq int" + End);
            db.Run("create table djmdSongPlaylist (ID text, UUID text, PlaylistID text, ContentID text, TrackNo int" + End);
            db.Run("create table agentRegistry (registry_id text, int_1 int, updated_at text)");
            db.Run("insert into agentRegistry values ('localUpdateCount', 5, 'x')");
            db.Run("create table djmdProperty (DBID text, DeviceID text)");
            db.Run("insert into djmdProperty values (?, ?)", id, "device " + id);
        }
    }

    // His plan for the laptop, with the real import: a new, empty rekordbox library gets nothing by itself, and all of it after a press.
    static void Fresh(string root, string rclone)
    {
        string cloud = Path.Combine(root, "cloud"), music = Path.Combine(root, "songs");
        Computer pc = new Computer(Path.Combine(root, "pc"), rclone, cloud, false), lap = new Computer(Path.Combine(root, "lap"), rclone, cloud, true);
        File.Delete(Path.Combine(pc.AppData, @"Pioneer\rekordbox6\rekordbox3.settings"));
        Whole(pc.Master, "1");
        for (int i = 1; i <= 2; i++)
        {
            string file = Put(Path.Combine(music, i + ".mp3"), "song " + i), id = "0000000" + i + "-aaaa-bbbb-cccc-000000000000";
            string dir = "/PIONEER/USBANLZ/" + id.Insert(3, "/") + "/ANLZ0000";
            Sql(pc.Master, "insert into djmdContent (ID,UUID,FolderPath,FileNameL,FileSize,Title,Analysed,AnalysisDataPath,ContentLink,rb_local_deleted) values (?,?,?,?,?,'t',105,?,0,0)",
                "10" + i, id, file.Replace('\\', '/'), i + ".mp3", new FileInfo(file).Length, dir + ".DAT");
            foreach (string e in new[] { ".DAT", ".EXT", ".2EX", ".3EX" }.Take(5 - i))
            {
                string grid = Put(pc.Share + (dir + e).Replace('/', '\\'), "grid " + i + e);
                Sql(pc.Master, "insert into contentFile (ID,ContentID,Path,Hash,Size,rb_local_deleted) values (?,?,?,?,?,0)", id + e, "10" + i, dir + e, Library.Md5Of(grid), new FileInfo(grid).Length);
            }
            Sql(pc.Master, "insert into djmdCue (ID,ContentID,ContentUUID,Kind,InMsec,rb_local_deleted) values (?,?,?,1,1000,0)", "q" + i, "10" + i, id);
        }
        MusicLink link = new MusicLink { Name = "Set", Pc = music, Laptop = Path.Combine(root, "lap", "songs") };
        foreach (Computer c in new[] { pc, lap })
        {
            new Music(rclone, Path.Combine(c.Root, @"signin\rclone.conf"), cloud, c.Folder).SaveLinks(new[] { link });
            c.Ready();
            c.Auto.Running = () => null;
            c.Auto.On = true;
        }
        Func<string> has = () => { using (Db db = new Db(lap.Master)) return db.Value("select count(*) from djmdContent") + " songs, " + db.Value("select count(*) from djmdSongPlaylist") + " in lists"; };
        string asked = Path.Combine(lap.Folder, "asked.txt");
        pc.Step(0); pc.Step(20);
        Whole(lap.Master, "2");
        Put(asked, "");
        lap.Step(0); lap.Step(61);
        Check(Read(Path.Combine(lap.Folder, "playlists.txt")) == "2 songs came into rekordbox, with playlists and hot cues.", "and the page can say so: " + Read(Path.Combine(lap.Folder, "playlists.txt")));
        Check(has() == "2 songs, 2 in lists" && !File.Exists(asked), "a press fills an empty library: " + has() + " " + string.Join(" ", pc.Log.Concat(lap.Log).ToArray()));
        string[] parts = Directory.GetFiles(lap.Share, "ANLZ0000.*", SearchOption.AllDirectories);
        Check(parts.Length == 7 && parts.Count(f => f.EndsWith(".3EX")) == 1, "with every part of an analysis, the fourth where a song has one (" + parts.Length + ")");

        File.Delete(lap.Master);
        Whole(lap.Master, "3");
        Sql(pc.Master, "update djmdCue set InMsec=2000 where ID='q1'");
        pc.Step(20); pc.Step(20);
        lap.Step(31); lap.Step(31); lap.Step(61); lap.Step(121);
        Check(has() == "0 songs, 0 in lists" && lap.Auto.Says == "This is a new rekordbox library. Press Sync once to bring your songs into it.",
            "rekordbox made a new library: nothing goes in by itself, and he is told: " + has() + " " + lap.Auto.Says);
        Put(asked, "");
        lap.Ready();
        lap.Step(2); lap.Step(61);
        Check(has() == "2 songs, 2 in lists" && lap.Auto.Says == "", "one press, and all of it is in: " + has() + " " + lap.Auto.Says);
        lap.Auto.Dispose();
        pc.Auto.Dispose();
    }

    // One computer, with an app folder of its own that holds rclone.exe, so that the test can take it away.
    sealed class Computer
    {
        public string Root, App, Folder, AppData, Master, Share, Box;
        public Auto Auto;
        readonly string cloud;
        readonly bool laptop;
        public List<string> Log = new List<string>();
        public DateTime Clock = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        public Computer(string root, string rclone, string cloud, bool laptop)
        {
            this.cloud = cloud; this.laptop = laptop;
            Root = root; App = Path.Combine(root, "app"); Folder = Path.Combine(root, "pregame", "music");
            AppData = Path.Combine(root, "appdata"); Master = Path.Combine(AppData, @"Pioneer\rekordbox\master.db");
            Share = Path.Combine(AppData, @"Pioneer\rekordbox\share"); Box = Path.Combine(Folder, "rekordbox");
            Directory.CreateDirectory(App);
            Directory.CreateDirectory(Folder);
            Directory.CreateDirectory(Share);
            File.Copy(rclone, Path.Combine(App, "rclone.exe"));
            Put(Path.Combine(root, "signin", "rclone.conf"), "[pregame]\ntype = local\ntoken = x\n");
            Put(Path.Combine(AppData, @"Pioneer\rekordbox6\rekordbox3.settings"),
                "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<PROPERTIES>\n<VALUE name=\"LaunchedVersion\" val=\"70300\"/>\n"
                + "<VALUE name=\"language\" val=\"en\"/>\n</PROPERTIES>\n");
            Start();
        }

        // As when the app is started again.
        public void Start()
        {
            if (Auto != null) Auto.Dispose();
            Auto = new Auto(new Drive(App, Path.Combine(Root, "signin")), cloud, Folder, AppData, () => laptop);
            Auto.Log = line => Log.Add(line);
        }

        public void Ready() { Put(Path.Combine(Folder, "laptop.txt"), "songs"); }

        // seconds later on its clock, after the watchers have had a moment.
        public void Step(int seconds) { Thread.Sleep(400); Clock = Clock.AddSeconds(seconds); Auto.Step(Clock); }
    }

    static string Times(string dir)
    {
        return !Directory.Exists(dir) ? "" : string.Join("\n", Directory.GetFiles(dir, "*", SearchOption.AllDirectories)
            .OrderBy(f => f, StringComparer.Ordinal).Select(f => f + " " + File.GetLastWriteTimeUtc(f).Ticks).ToArray());
    }

    static string Read(string file) { return File.Exists(file) ? File.ReadAllText(file) : ""; }

    static string Packed(string bundle) { return File.Exists(bundle) ? string.Join("\n", Library.Lines(bundle).ToArray()) : ""; }

    // The line of auto.txt that starts so.
    static string Line(string sums, string start) { return File.ReadAllLines(sums).FirstOrDefault(l => l.StartsWith(start)) ?? ""; }

    static void Tests(string root, string rclone)
    {
        string cloud = Path.Combine(root, "cloud"), up = Path.Combine(cloud, ".rekordbox"), songsUp = Path.Combine(cloud, "Set");
        Computer pc = new Computer(Path.Combine(root, "pc"), rclone, cloud, false);
        Computer lap = new Computer(Path.Combine(root, "lap"), rclone, cloud, true);
        string music = Path.Combine(root, "pc", "songs");
        string[] songs = { Put(Path.Combine(music, "a.mp3"), "a"), Put(Path.Combine(music, "b.mp3"), "bb") };
        for (int i = 0; i < 2; i++)
            foreach (string e in new[] { ".DAT", ".EXT", ".2EX" }) Put(Path.Combine(pc.Share, @"PIONEER\USBANLZ\" + i + @"\ANLZ0000" + e), "grid " + i);
        Database(pc.Master, songs);
        MusicLink link = new MusicLink { Name = "Set", Pc = music, Laptop = Path.Combine(root, "lap", "songs") };
        foreach (Computer c in new[] { pc, lap }) new Music(rclone, Path.Combine(c.Root, @"signin\rclone.conf"), cloud, c.Folder).SaveLinks(new[] { link });
        string sums = Path.Combine(up, "auto.txt");

        Library.Blockers = new[] { "no such program" };      // his own rekordbox may be open

        // ---- PC
        int chosen = 0;
        Func<string> choose = () => { if (Monitor.IsEntered(Music.Gate)) chosen++; return null; };
        pc.Auto.Waiting = choose;
        pc.Ready();
        pc.Step(0); pc.Step(20);
        Check(!Directory.Exists(cloud) && chosen == 0, "switched off: nothing");
        pc.Auto.On = true;
        File.Delete(Path.Combine(pc.Folder, "laptop.txt"));
        pc.Step(2); pc.Step(20);
        Check(!Directory.Exists(cloud), "before the first sync by hand: nothing");
        pc.Ready();
        Stopwatch watch = Stopwatch.StartNew();
        pc.Step(2);
        Check(File.Exists(sums) && File.Exists(Path.Combine(up, "library.songs")) && File.Exists(Path.Combine(up, "settings.json"))
            && File.Exists(Path.Combine(songsUp, "a.mp3")) && Read(Path.Combine(up, @"share\PIONEER\USBANLZ\1\ANLZ0000.DAT")) == "grid 1",
            "then all of it goes: songs, playlists, analysis, settings (" + watch.ElapsedMilliseconds + " ms) " + string.Join(" ", pc.Log.ToArray()));

        // rekordbox opened and closed, nothing of his changed. Without rclone.exe any request at all would be logged.
        pc.Step(20); pc.Step(20);
        string exe = Path.Combine(pc.App, "rclone.exe"), away = exe + ".away", was = Times(cloud);
        File.Move(exe, away);
        File.SetLastWriteTimeUtc(pc.Master, DateTime.UtcNow);
        Sql(pc.Master, "insert into agentRegistry values ('localUpdateCount', 5)");
        Sql(pc.Master, "update djmdContent set DJPlayCount=1 where ID='0'");                // he played a song
        string settings = Path.Combine(pc.AppData, @"Pioneer\rekordbox6\rekordbox3.settings");
        File.WriteAllText(settings, File.ReadAllText(settings));
        chosen = 0;
        pc.Step(2); pc.Step(11);
        Check(chosen == 2, "the analysis he picked is given to rekordbox at every look, under the lock, also when nothing else is new");
        Check(pc.Log.Count == 0 && Times(cloud) == was, "opened and closed with nothing changed: not one request, nothing goes up "
            + string.Join(" ", pc.Log.ToArray()));
        File.Move(away, exe);

        // A hot cue, written the way rekordbox writes while open: into the -wal file, the connection staying.
        using (Db open = new Db(pc.Master))
        {
            open.Value("pragma journal_mode=wal");
            open.Run("pragma wal_autocheckpoint=0");
            string before = Read(sums);
            open.Run("insert into djmdCue values ('c1', '0', 1000, 0)");
            pc.Step(20); pc.Step(5);
            Check(Read(sums) == before, "a change waits until it has been quiet for 10 s");
            watch.Restart();
            pc.Step(6);
            Check(Read(sums) != before && Packed(Path.Combine(up, "library.songs")).Contains("\"c1\"") && pc.Log.Count == 0,
                "then a hot cue set while rekordbox is open goes (" + watch.ElapsedMilliseconds + " ms) " + string.Join(" ", pc.Log.ToArray()));
            Check(Music.Held(pc.Master), "an idle rekordbox that has its library open: the file is held");
        }
        Check(!Music.Held(pc.Master), "closed: free");

        pc.Step(20);
        string line = Line(sums, "songs ");
        File.SetLastWriteTimeUtc(songs[0], DateTime.UtcNow.AddHours(-1));      // tags written again, the size the same
        pc.Step(2); pc.Step(11);
        Check(Line(sums, "songs ") != line && line != "" && Line(sums, "folder ") == "folder Set",
            "the laptop is told when a song itself has arrived, not when songs.txt names it");

        pc.Step(20);
        string options = Path.Combine(pc.AppData, @"Pioneer\rekordboxAgent\storage\options.json");
        Put(options, "{");
        pc.Step(2); pc.Step(2); pc.Step(2);
        Check(pc.Log.Count == 1, "an error before the job waits its turn too (" + pc.Log.Count + ")");
        File.Delete(options);
        pc.Step(40); pc.Step(11);
        pc.Log.Clear();

        pc.Step(20); pc.Step(20);
        Put(Path.Combine(pc.Share, @"PIONEER\USBANLZ\0\ANLZ0000.DAT"), "grid 0, moved by a beat");
        pc.Step(2); pc.Step(11);
        Check(Read(Path.Combine(up, @"share\PIONEER\USBANLZ\0\ANLZ0000.DAT")).Contains("moved"), "a beat grid alone goes too");

        pc.Step(20);
        string dj = Path.Combine(pc.Root, @"pregame\dj-undo.json"), old = Read(sums);
        Put(dj, "{}");
        Sql(pc.Master, "insert into djmdCue values ('c2', '1', 2000, 0)");
        chosen = 0;
        pc.Step(2); pc.Step(30); pc.Step(60);
        Check(Read(sums) == old && chosen == 0, "while DJ start is on: nothing");
        File.Delete(dj);
        pc.Auto.Waiting = () => { pc.Auto.Waiting = () => null; return "That analysis could not be set."; };
        pc.Step(2);
        Check(Read(sums) != old, "and afterwards it goes");
        Check(pc.Auto.Says == "That analysis could not be set.", "an analysis that did not go in is said, and holds nothing back: " + pc.Auto.Says);

        pc.Step(20); old = Read(sums);
        int sent = -1;
        for (int i = 0; i <= 14 && sent < 0; i++)
        {
            Sql(pc.Master, "update djmdCue set InMsec=? where ID='c1'", 1000 + i);
            pc.Step(5);
            if (Read(sums) != old) sent = i * 5;
        }
        Check(sent >= 55 && sent <= 65, "something that never stops being written still goes after a minute (" + sent + " s)");

        pc.Step(20);
        Put(Path.Combine(music, "new.mp3"), "new song");
        pc.Step(2); pc.Step(11);
        Check(File.Exists(Path.Combine(songsUp, "new.mp3")), "a new song in a linked folder goes by itself " + string.Join(" ", pc.Log.ToArray()));
        Check(pc.Auto.Says.StartsWith("Not sent for rekordbox: 1."), "one rekordbox does not have yet is told: " + pc.Auto.Says);
        pc.Step(20); old = Read(sums);
        string good = File.ReadAllText(settings);
        File.WriteAllText(settings, "half written");
        Sql(pc.Master, "insert into djmdCue values ('c5', '0', 5000, 0)");
        pc.Step(2); pc.Step(11);
        Check(Read(sums) != old && pc.Log.Count > 0 && pc.Log.Last().Contains("damaged"), "settings that cannot be read hold nothing else back");
        File.WriteAllText(settings, good);
        pc.Step(40); pc.Step(11);
        pc.Log.Clear();
        pc.Step(20);
        File.Delete(Path.Combine(music, "new.mp3"));
        pc.Step(2); pc.Step(11);
        Check(File.Exists(Path.Combine(songsUp, "new.mp3")) && pc.Auto.Says.Contains("1 in Set"), "a song taken out is not removed: it waits for him: "
            + pc.Auto.Says);
        File.SetLastWriteTimeUtc(Path.Combine(pc.Folder, "laptop.txt"), DateTime.UtcNow.AddSeconds(5));
        pc.Step(2);
        Check(pc.Auto.Says == "", "a press of Music clears the line");

        pc.Step(20);
        File.Move(exe, away);
        Sql(pc.Master, "insert into djmdCue values ('c3', '1', 3000, 0)");
        pc.Step(2); pc.Step(11);
        int after1 = pc.Log.Count;
        pc.Step(20);
        int early = pc.Log.Count;
        pc.Step(15);
        int after2 = pc.Log.Count;
        pc.Step(45);
        Check(after1 == 1 && early == 1 && after2 == 2 && pc.Log.Count == 2, "no way out: quiet, again after 30 s, then 60 s ("
            + after1 + early + after2 + pc.Log.Count + ")");
        pc.Step(20);
        bool silent = !pc.Auto.Says.Contains(pc.Log.Last().Substring(6));
        pc.Step(121);
        string why = pc.Log.Last().Substring(6);      // after "auto: "
        Check(silent && pc.Log.Count == 4 && pc.Auto.Says.Contains(why), "a fault that lasts reaches him at the fourth try: " + pc.Auto.Says);
        File.Move(away, exe);
        old = Read(sums);
        pc.Step(250);
        Check(Read(sums) != old && !pc.Auto.Says.Contains(why), "and it goes once it can, and the line with it");

        pc.Step(20); old = Read(sums);
        Sql(pc.Master, "insert into djmdCue values ('c7', '1', 7000, 0)");
        Auto.ByHand(() => { pc.Step(2); pc.Step(30); });
        bool waited = Read(sums) == old;
        pc.Step(2); pc.Step(11);
        Check(waited && Read(sums) != old, "while the Music page works, Auto waits; then it goes");

        string conf = Path.Combine(pc.Root, @"signin\rclone.conf");
        bool was1 = File.Exists(Path.Combine(pc.Box, "files.txt")) && File.Exists(Path.Combine(pc.Box, "auto.txt"));
        File.Move(conf, conf + ".away");
        pc.Step(2);
        Check(was1 && !File.Exists(Path.Combine(pc.Box, "files.txt")) && !File.Exists(Path.Combine(pc.Box, "auto.txt")),
            "signed out: what was thought to be in Drive is forgotten");
        File.Move(conf + ".away", conf);

        // ---- a press while rekordbox is open: the page fetched and left asked.txt; the writing, first time too, is ours
        Computer two = new Computer(Path.Combine(root, "two"), rclone, cloud, true);
        new Music(rclone, Path.Combine(two.Root, @"signin\rclone.conf"), cloud, two.Folder)
            .SaveLinks(new[] { new MusicLink { Name = "Set", Pc = music, Laptop = Path.Combine(root, "two", "songs") } });
        int wrote = 0;
        string at2 = "rekordbox", asked = Path.Combine(two.Folder, "asked.txt"), line2 = Path.Combine(two.Folder, "laptop.txt"),
            told2 = Path.Combine(cloud, "laptop.txt");
        Action arm = () => { two.Auto.Import = (bundle, carried, roots) => { wrote++; return new LibraryResult(); }; two.Auto.Running = () => at2; };
        arm();
        Put(two.Master, "library");
        two.Auto.On = true;
        Put(line2, "songs, but not all for rekordbox");
        Put(asked, "");
        two.Step(0);
        two.Start(); arm();
        at2 = null;
        two.Step(2); two.Step(40);
        Check(wrote == 0 && File.Exists(asked), "asked for, also over a restart: still a minute after rekordbox closed");
        two.Step(25);
        Check(wrote == 1 && !File.Exists(asked) && two.Log.Count == 1 && two.Log[0].Contains("this computer") && !File.Exists(told2),
            "then all of it, the first time too; the settings are refused, but no song waits any more " + string.Join(" ", two.Log.ToArray()));
        two.Step(250);
        Check(wrote == 1 && two.Log.Count == 2 && !two.Auto.Says.Contains("the first time"),
            "his press still counts for the settings: tried again, not asked for again: " + two.Auto.Says + " " + string.Join(" ", two.Log.ToArray()));
        foreach (string file in new[] { Path.Combine(up, "settings.json"), Path.Combine(two.Box, "settings.json") }) File.Delete(file);
        two.Step(250);
        Check(wrote == 1 && !File.Exists(asked) && Read(line2) == "songs, playlists, hot cues" && Read(told2) == Read(line2),
            "once complete: asked.txt goes and both pages are told songs and playlists " + Read(line2) + " " + string.Join(" ", two.Log.ToArray()));
        File.Delete(Path.Combine(two.Folder, "auto-laptop.txt"));      // as new: the same playlists come in again, with a question
        two.Auto.Import = (bundle, carried, roots) =>
        {
            wrote++;
            LibraryResult q = new LibraryResult();
            q.Questions.Add(new CueQuestion { Id = "cue", Song = "a.mp3" });
            return q;
        };
        Put(line2, "songs, but not all for rekordbox");
        Put(asked, "");
        two.Step(2); two.Step(70);
        Check(wrote == 2 && !File.Exists(asked) && two.Auto.Says.Contains("question for you. Press Sync.") && Read(line2) == "songs, but not all for rekordbox",
            "a question is left: the import is done, asked.txt goes, nobody is told that it is all in: " + two.Auto.Says);
        two.Auto.Dispose();
        File.Delete(told2);
        File.Copy(Path.Combine(pc.Box, "settings.json"), Path.Combine(up, "settings.json"));

        // ---- laptop
        List<string> imported = new List<string>();
        Func<string, string, IDictionary<string, string>, LibraryResult> note = (bundle, carried, roots) =>
            { imported.Add(Packed(bundle) + "|" + carried + "|" + roots["Set"]); return new LibraryResult(); };
        string running = "rekordbox";
        lap.Auto.Import = note;
        lap.Auto.Running = () => running;
        Put(lap.Master, "library");
        lap.Auto.On = true;
        lap.Ready();
        lap.Auto.Waiting = choose;
        chosen = 0;
        string bad = Put(Path.Combine(lap.AppData, @"Pioneer\rekordboxAgent\storage\options.json"), "{");
        lap.Step(0); lap.Step(60);
        Check(!Directory.Exists(lap.Box) && !Directory.Exists(link.Laptop) && chosen == 0, "rekordbox open on the laptop: nothing at all");
        Check(lap.Log.Count == 0, "nor an error every 2 s from what cannot be read then (" + lap.Log.Count + ")");
        File.Delete(bad);
        running = null;
        lap.Step(2); lap.Step(40);
        running = "rekordbox"; lap.Step(2);
        running = null; lap.Step(40);
        Check(!Directory.Exists(lap.Box), "gone for less than a minute, as after a crash: still nothing");
        watch.Restart();
        lap.Step(25);
        Check(Packed(Path.Combine(lap.Box, "library.songs")).Contains("\"c3\"") && File.Exists(Path.Combine(link.Laptop, "a.mp3"))
            && Read(Path.Combine(lap.Box, @"share\PIONEER\USBANLZ\0\ANLZ0000.DAT")).Contains("moved"),
            "a minute after it closed it fetches (" + watch.ElapsedMilliseconds + " ms) " + string.Join(" ", lap.Log.ToArray()));
        Check(imported.Count == 0 && lap.Auto.Says.Contains("Press Sync once to bring the playlists") && lap.Auto.Says.Contains("settings the first time"),
            "the first playlists and settings wait for a press: " + lap.Auto.Says);
        Check(chosen == 1, "and the analysis he picked for the laptop goes in then too");
        running = "rekordboxAgent";
        lap.Step(31); lap.Step(31); lap.Step(31);
        Check(lap.Auto.Says.Contains("Press Sync once") && !lap.Auto.Says.Contains("Close rekordbox"), "what waits for a press does not ask him to close rekordbox: " + lap.Auto.Says);
        running = null;
        string mine = Path.Combine(lap.Folder, @"library\library.txt");
        Put(mine, "old\t0\t{}\n");
        lap.Step(31);
        Check(imported.Count == 0, "taken out again, his own cues still to go back: it stays out");

        string told = lap.Auto.Says;
        lap.Start();
        lap.Auto.Import = note;
        lap.Auto.Running = () => running;
        lap.Step(31);
        Check(told != "" && lap.Auto.Says == told, "what waits for him is still there after a restart: " + lap.Auto.Says);
        lap.Ready();
        running = "rekordbox";
        lap.Step(2);
        Check(lap.Auto.Says == "", "and a press of Music clears it: " + lap.Auto.Says);
        running = null;
        Put(mine, "id\t0\t0\n");
        lap.Step(61);
        Check(imported.Count == 1 && imported[0].Contains("\"c3\"") && imported[0].EndsWith("|" + link.Laptop),
            "once a press has brought them, changes come by themselves " + string.Join(" ", lap.Log.ToArray()));
        watch.Restart();
        lap.Step(31);
        Check(imported.Count == 1 && lap.Log.Count == 0, "no news: a look, nothing else (" + watch.ElapsedMilliseconds + " ms)");

        Sql(pc.Master, "insert into djmdCue values ('c4', '0', 4000, 0)");
        pc.Step(20); pc.Step(11);
        running = "rekordboxAgent";
        lap.Step(31); lap.Step(31);
        bool soon = lap.Auto.Says.Contains("Close rekordbox");
        lap.Step(31);
        Check(imported.Count == 1 && Packed(Path.Combine(lap.Box, "library.songs")).Contains("\"c4\"") && !soon
            && lap.Auto.Says.Contains("Close rekordbox so the new songs can come in.") && lap.Log.Count == 0,
            "rekordbox's helper still runs: fetched, not written, and after a few looks said: " + lap.Auto.Says);
        running = null;
        using (new FileStream(lap.Master, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            lap.Step(31);
        Check(imported.Count == 1, "the helper gone but the library still held: not written");
        lap.Step(31);
        Check(imported.Count == 2 && !lap.Auto.Says.Contains("Close rekordbox"), "free: written " + string.Join(" ", lap.Log.ToArray()));

        Sql(pc.Master, "insert into djmdCue values ('c6', '0', 6000, 0)");
        pc.Step(20); pc.Step(11);
        int looks = 0;
        lap.Auto.Running = () => looks++ == 0 ? null : "rekordbox";
        Thread.Sleep(2100);                                                  // a running job asks every 2 s
        lap.Step(31);
        Check(imported.Count == 2 && !Packed(Path.Combine(lap.Box, "library.songs")).Contains("\"c6\""), "opened during a fetch: it stops there");
        lap.Auto.Running = () => null;
        Thread.Sleep(2100);
        lap.Step(60);
        bool not = imported.Count == 2;
        lap.Step(61);
        Check(not && imported.Count == 3 && lap.Log.Count == 0, "and finishes a minute after it closed " + string.Join(" ", lap.Log.ToArray()));

        int tries = 0;
        lap.Auto.Import = (bundle, carried, roots) =>
        {
            LibraryResult r = new LibraryResult();
            if (tries++ == 0) r.Skipped.Add("Set, a: the song has not arrived yet");
            return r;
        };
        Sql(pc.Master, "insert into djmdCue values ('c8', '0', 8000, 0)");
        pc.Step(20); pc.Step(11);
        lap.Step(31); lap.Step(31); lap.Step(31);
        Check(tries == 2, "a song that had not arrived is tried again by itself, and then no more (" + tries + ")");

        tries = 0;
        lap.Auto.Import = (bundle, carried, roots) =>
        {
            tries++;
            LibraryResult r = new LibraryResult();
            r.Skipped.Add("Set, b: its analysis has not arrived whole");
            return r;
        };
        Sql(pc.Master, "insert into djmdCue values ('c9', '0', 9000, 0)");
        pc.Step(20); pc.Step(11);
        lap.Step(31); lap.Step(31); lap.Step(61); lap.Step(121);
        Check(tries == 2 && lap.Auto.Says.Contains("did not arrive: Set, b"), "the same one still missing: left out and named, no endless round ("
            + tries + ") " + lap.Auto.Says);

        // z is cut off on its way up, and the playlists, which name it, go before it does.
        Put(Path.Combine(music, "new.mp3"), "new song");
        pc.Step(2); pc.Step(11); pc.Step(20);
        string z = Put(Path.Combine(music, "z.mp3"), "last by name");
        new Music(rclone, conf, cloud, pc.Folder).Prepare(null);
        using (new FileStream(z, FileMode.Open, FileAccess.Read, FileShare.None)) { pc.Step(2); pc.Step(11); }
        old = Read(sums);
        Sql(pc.Master, "insert into djmdCue values ('ca', '0', 9050, 0)");
        for (int i = 0; i < 24 && Read(sums) == old; i++) { Put(Path.Combine(music, "more.part"), "still coming " + i); pc.Step(5); }
        bool alone = Read(sums) != old && !File.Exists(Path.Combine(songsUp, "z.mp3"));
        int whole = 0;
        lap.Auto.Import = (bundle, carried, roots) =>
        {
            LibraryResult r = new LibraryResult();
            if (File.Exists(Path.Combine(roots["Set"], "z.mp3"))) whole++;
            else r.Skipped.Add("Set, z: the song has not arrived yet");
            return r;
        };
        lap.Step(250); lap.Step(250);
        bool named = lap.Auto.Says.Contains("did not arrive: Set, z");
        pc.Step(11); pc.Step(11);
        lap.Step(250);
        Check(alone && File.Exists(Path.Combine(songsUp, "z.mp3")) && File.Exists(Path.Combine(link.Laptop, "z.mp3")), "a song cut off on its way up: the laptop hears of it once it is up");
        Check(named && whole == 1 && !lap.Auto.Says.Contains("did not arrive"), "and the playlists that came before it go in again, with it (" + whole + ") " + lap.Auto.Says);

        // Settings that will not go in (here: they are this computer's own) must not hold the cues back.
        lap.Ready();
        Put(Path.Combine(lap.Folder, @"settings\last-applied.json"), "{}");
        lap.Auto.Import = note;
        imported.Clear();
        lap.Log.Clear();
        Sql(pc.Master, "insert into djmdCue values ('d1', '0', 9100, 0)");
        pc.Step(20); pc.Step(11);
        int writes = 0;
        lap.Auto.Write = job => { writes++; job(); };
        lap.Step(31);
        Check(writes == 2, "both the settings and the library are told as being written (" + writes + ")");
        Check(imported.Count == 1 && lap.Log.Count == 1, "a settings fault does not hold the cues back " + string.Join(" ", lap.Log.ToArray()));
        lap.Step(31); lap.Step(61); lap.Step(121);
        Check(lap.Log.Count == 4 && lap.Auto.Says.Contains("this computer"), "and after four tries he reads why: " + lap.Auto.Says);

        // Without settings from the PC all of it can get through: then both pages are told.
        foreach (string file in new[] { settings, Path.Combine(pc.Box, "settings.json"), Path.Combine(up, "settings.json"), Path.Combine(lap.Box, "settings.json") })
            File.Delete(file);
        string done = Path.Combine(lap.Folder, "laptop.txt"), far = Path.Combine(cloud, "laptop.txt");
        Put(done, "songs, but not all for rekordbox");
        Check(!File.Exists(far), "nothing was told while something waited");
        Sql(pc.Master, "insert into djmdCue values ('d2', '0', 9200, 0)");
        pc.Step(20); pc.Step(11);
        lap.Step(250);
        Check(Read(far) == "songs, playlists, hot cues" && Math.Abs((File.GetLastWriteTimeUtc(far) - File.GetLastWriteTimeUtc(sums)).TotalSeconds) < 1
            && lap.Auto.Says == "", "all of it in: the PC is told, by the time of its own last file " + string.Join(" ", lap.Log.ToArray()) + lap.Auto.Says);
        lap.Step(31);
        Check(lap.Auto.Says == "" && Read(far) == "songs, playlists, hot cues", "and that is not taken for a press, nor told twice");

        // Pressed with rekordbox open; a changed song cannot take its place yet, as a player holds the old one.
        Func<bool> all = () => Math.Abs((File.GetLastWriteTimeUtc(far) - File.GetLastWriteTimeUtc(sums)).TotalSeconds) < 1;
        Thread.Sleep(1100);
        Put(songs[0], "song a, a new and longer version");
        pc.Step(20); pc.Step(11);
        Put(Path.Combine(lap.Folder, "asked.txt"), "");
        string held = Path.Combine(link.Laptop, "a.mp3");
        using (new FileStream(held, FileMode.Open, FileAccess.Read, FileShare.Read)) lap.Step(31);
        bool tooSoon = all();
        lap.Step(250);
        Check(!tooSoon && all() && Read(held) == Read(songs[0]), "a song that could not come in: the PC is not told that all is there, until it is " + string.Join(" ", lap.Log.ToArray()));

        lap.Auto.Import = (bundle, carried, roots) => new LibraryResult { Stop = "It could not be put back.", Written = true };
        Sql(pc.Master, "insert into djmdCue values ('d3', '0', 9300, 0)");
        pc.Step(20); pc.Step(11);
        Put(Path.Combine(lap.Folder, "asked.txt"), "");
        string known = "";
        lap.Auto.Write = job => { job(); known = lap.Auto.Did; };
        lap.Step(31);
        lap.Auto.Write = job => job();
        Check(known.StartsWith("Do not open rekordbox now."), "the warning is there before the write counts as over, or DJ start could open rekordbox in between: " + known);
        bool off = !lap.Auto.On && !File.Exists(Path.Combine(lap.Folder, "asked.txt")) && Read(Path.Combine(lap.Folder, "playlists.txt")).StartsWith("Do not open rekordbox now.")
            && lap.Auto.Says.Contains("Do not open rekordbox now.");
        int after = imported.Count;
        lap.Auto.Import = note;
        lap.Auto.On = true;
        lap.Step(31); lap.Step(900);
        Check(off && imported.Count == after, "a library that could not be put back: switched off, nothing \"waits\", and never written again by itself");

        lap.Ready();
        new Music(rclone, Path.Combine(pc.Root, @"signin\rclone.conf"), cloud, pc.Folder)
            .SaveLinks(new[] { link, new MusicLink { Name = "More", Pc = Path.Combine(root, "pc", "more"), Laptop = Path.Combine(root, "lap", "more") } });
        Directory.CreateDirectory(Path.Combine(root, "pc", "more"));
        pc.Step(2); pc.Step(11);
        lap.Step(31);
        Check(lap.Auto.Says.Contains("Press Sync to add the new folder."), "a new folder on the PC is said: " + lap.Auto.Says + string.Join(" ", pc.Log.ToArray()));

        // Google has signed the computer out: a stand-in that says what rclone says then.
        string fake = Path.Combine(root, "fake.exe");
        new Microsoft.CSharp.CSharpCodeProvider().CompileAssemblyFromSource(new System.CodeDom.Compiler.CompilerParameters { GenerateExecutable = true, OutputAssembly = fake },
            "class P { static int Main() { System.Console.Error.WriteLine(\"couldn't fetch token: invalid_grant: maybe token expired?\"); return 1; } }");
        foreach (Computer c in new[] { pc, lap }) { File.Copy(fake, Path.Combine(c.App, "rclone.exe"), true); c.Log.Clear(); }
        lap.Step(900);
        pc.Step(900);
        File.SetLastWriteTimeUtc(songs[1], DateTime.UtcNow.AddHours(-2));
        pc.Step(2); pc.Step(900);
        Check(pc.Log.Count > 0 && lap.Log.Count > 0 && pc.Log.Concat(lap.Log).All(l => l.Contains("sign in again")), "signed out by Google: told as that, on both: "
            + string.Join(" ", pc.Log.Concat(lap.Log).ToArray()));
        lap.Auto.Dispose();
        pc.Auto.Dispose();
    }

    static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        string root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "auto-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal;
        string rclone = args.Length > 0 ? args[0] : @"C:\temp\pregame-tests\music\folders\rclone\rclone.exe";
        try { Tests(Path.Combine(root, "a"), rclone); Fresh(Path.Combine(root, "b"), rclone); }
        catch (Exception e) { Check(false, e.ToString()); }
        // Drive makes rclone.conf for this user only, which he may delete.
        Directory.Delete(root, true);
        Console.WriteLine(failures + " failed");
        return failures;
    }
}
