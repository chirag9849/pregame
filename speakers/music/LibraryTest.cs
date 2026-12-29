// Library.cs on copies of his library: a pretend PC and a pretend laptop, all under Root. The program first lowers its own
// rights, so Windows refuses every write outside Root, the DLL's too. One line per check; the exit code is the number of failures.
// csc /main:LibraryTest /out:LibraryTest.exe Library.cs LibraryTest.cs Music.cs Trial.cs      (e_sqlcipher.dll beside it)
//   LibraryTest                  the checks
//   LibraryTest lists|later|grids|safety   only that part of them
//   LibraryTest setup|export|import <songs>   seconds and memory for that many songs, one step per process
//   LibraryTest change <ms>      moves the grid and cues of one song on that pretend PC; back again with -<ms>, as the analysis is shared
//   LibraryTest kit              builds the kit for the real laptop in Root\kit
//   LibraryTest full <kit> <6-song kit> <songs>   both kits, one after the other, into a pretend emptied laptop
//   LibraryTest made <laptop's library> <its analysis folder> <songs> <state>   that library with the songs in it, in Root\made
//   LibraryTest rounds <songs>   that, four times over, on a pretend laptop
//   LibraryTest picture          the trial program's window, as pictures, on a pretend laptop
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using System.Xml.Linq;
using RaveSpeakers;

static class LibraryTest
{
    const string Root = @"C:\temp\pregame-tests\music\library-test", Old = @"C:\temp\pregame-tests\music\rekordbox";
    const string Music = @"E:\example\Spotify Downloaded Songs", Share = Root + @"\pc-share", Reading = Root + @"\reading";     // a copy of the PC's analysis
    const string PcNow = @"C:\temp\pregame-tests\music\full-kit\work\pcnow";       // a copy of the PC's library, made with rekordbox closed
    static int failures;

    static void Check(bool ok, string text)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + text);
        if (!ok) failures++;
    }

    [DllImport("advapi32.dll", SetLastError = true)] static extern bool OpenProcessToken(IntPtr process, int access, out IntPtr token);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern bool ConvertStringSidToSid(string text, out IntPtr sid);
    [DllImport("advapi32.dll", SetLastError = true)] static extern bool SetTokenInformation(IntPtr token, int kind, ref Label label, int size);
    [StructLayout(LayoutKind.Sequential)] struct Label { public IntPtr Sid; public int Attributes; }

    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32.dll")] static extern bool K32GetProcessMemoryInfo(IntPtr process, long[] counters, int size);

    static long PeakMegabytes()
    {
        long[] c = new long[9];                     // size and faults, then the peak working set
        K32GetProcessMemoryInfo(GetCurrentProcess(), c, 72);
        return c[1] / 1000000;
    }

    static void LockIn()
    {
        // Before the lock, as it hides the running programs. There is no library "none": a miss here changes nothing.
        string[] real = Library.Blockers;
        Library none = new Library("none", "none", "none");
        Library.Blockers = new[] { "no such program" };       // his own rekordbox may be open
        LibraryResult closed = none.Import("none", "none", null, null, null);
        Library.Blockers = new[] { "LIBRARYtest" };
        LibraryResult open = none.Import("none", "none", null, null, null);
        Check(closed.Stop.Contains("No rekordbox library") && !closed.Waiting && real.SequenceEqual(new[] { "rekordbox", "rekordboxAgent" }) && open.Stop.Contains("still running")
            && open.Waiting, "rekordbox or its helper is running: refused, and marked as waiting; not running: goes on");
        Library.Blockers = new string[0];
        Directory.CreateDirectory(Root);
        foreach (string a in new[] { "/grant \"" + Environment.UserName + ":(OI)(CI)F\"", "/setintegritylevel (OI)(CI)low" })
            using (Process p = Process.Start(new ProcessStartInfo("icacls.exe", "\"" + Root + "\" " + a)
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })) { p.StandardOutput.ReadToEnd(); p.WaitForExit(); }
        IntPtr token; Label low = new Label { Attributes = 0x20 };
        bool ok = OpenProcessToken(Process.GetCurrentProcess().Handle, 0x88, out token) && ConvertStringSidToSid("S-1-16-4096", out low.Sid)
            && SetTokenInformation(token, 25, ref low, Marshal.SizeOf(low) + 12);
        bool refused = false;
        string outside = Path.Combine(Path.GetTempPath(), "library-test.txt");
        try { File.WriteAllText(outside, ""); File.Delete(outside); } catch (UnauthorizedAccessException) { refused = true; }
        if (!ok || !refused) { Console.WriteLine("FAIL  this test can write outside its folder, so it does not start"); Environment.Exit(99); }
        Console.WriteLine("ok    Windows refuses a write outside the test folder");
    }

    // ---- the pretend computers

    static string Fresh(string name)
    {
        string dir = Path.Combine(Root, name);
        if (Directory.Exists(dir))
        {
            foreach (string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal);      // a crashed run leaves read-only ones
            Directory.Delete(dir, true);
        }
        Directory.CreateDirectory(dir);
        return dir;
    }

    static string Pc()
    {
        string dir = Fresh("pc");
        foreach (string f in new[] { "master.db", "masterPlaylists6.xml" }) File.Copy(Old + @"\orig\" + f, dir + "\\" + f);
        return dir;
    }

    static string PcWithoutLists()
    {
        string dir = Pc();
        foreach (string t in new[] { "djmdPlaylist", "djmdSongPlaylist" }) Sql(dir, "delete from " + t);
        return dir;
    }

    // As in q7_carry.py: a copy emptied of songs, with its own identity.
    static string Laptop()
    {
        string dir = Fresh("laptop");
        Directory.CreateDirectory(dir + @"\share");
        File.Copy(Old + @"\orig\master.db", dir + @"\master.db");
        File.WriteAllText(dir + @"\masterPlaylists6.xml",
            Regex.Replace(File.ReadAllText(Old + @"\orig\masterPlaylists6.xml"), "[ \t]*<NODE [^>]*/>\r?\n", ""));
        using (Db db = new Db(dir + @"\master.db"))
        {
            foreach (string t in ("djmdContent djmdCue contentCue contentFile djmdSongPlaylist djmdPlaylist djmdArtist djmdAlbum djmdKey " +
                "djmdSongHistory djmdHistory djmdMixerParam").Split(' ')) db.Run("delete from " + t);
            db.Run("update djmdDevice set ID='laptop-device', MasterDBID='4711'");
            db.Run("update djmdProperty set DeviceID='laptop-device', DBID='4711'");
        }
        return dir;
    }

    static Library On(string laptop) { return new Library(laptop, laptop + @"\share", laptop + @"\state"); }

    static void Sql(string dir, string sql, params object[] args) { using (Db db = new Db(dir + @"\master.db")) db.Run(sql, args); }
    static object Ask(string dir, string sql, params object[] args) { using (Db db = new Db(dir + @"\master.db")) return db.Value(sql, args); }

    static string Text(string bundle) { return string.Concat(Library.Lines(bundle).Select(l => l + "\r\n")); }

    static List<string> Dump(string dir, string sql, params object[] args)
    {
        using (Db db = new Db(dir + @"\master.db"))
            return db.Rows(sql, args).Select(r => string.Join("|", r.Select(c => c.Key + "=" + c.Value))).OrderBy(x => x, StringComparer.Ordinal).ToList();
    }

    // Every row of every table, without the columns that only count changes.
    static string Whole(string dir)
    {
        using (Db db = new Db(dir + @"\master.db"))
        using (SHA256 sha = SHA256.Create())
        {
            StringBuilder all = new StringBuilder();
            foreach (string t in db.Rows("select name from sqlite_master where type='table' order by name").Select(r => (string)r["name"]).ToList())
                foreach (string row in db.Rows("select * from " + t).Select(r => t + ":" + string.Join("|", r.Where(c => c.Key != "rb_local_usn"
                    && c.Key != "updated_at" && c.Key != "CueUpdated" && !(t == "agentRegistry" && c.Key == "int_1")).Select(c => c.Value)))
                    .OrderBy(x => x, StringComparer.Ordinal)) all.AppendLine(row);
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(all.ToString())));
        }
    }

    // Every file of the laptop but our own state, byte for byte.
    static string Bytes(string dir)
    {
        using (MD5 md5 = MD5.Create())
            return string.Join("\n", Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Where(f => !f.Contains(@"\state\"))
                .OrderBy(f => f, StringComparer.Ordinal).Select(f => f + " " + BitConverter.ToString(md5.ComputeHash(File.ReadAllBytes(f)))));
    }

    static List<LibrarySong> Folders()
    {
        HashSet<string> taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        List<LibrarySong> songs = new List<LibrarySong>();
        foreach (string link in new[] { "Bolly Dance", "Hindi", "Liked Songs", "Set 1" })
            foreach (string f in Directory.GetFiles(Path.Combine(Music, link), "*.mp3", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
            {
                string to = link + "/" + Clean(f);
                for (int n = 2; !taken.Add(to); n++) to = link + "/" + Path.GetFileNameWithoutExtension(Clean(f)) + " (" + n + ").mp3";
                songs.Add(new LibrarySong { File = f, To = to, Playlist = link });
            }
        return songs;
    }

    static string Clean(string file) { return Regex.Replace(Path.GetFileName(file), @"_spotdown\.org(?=( ?\(\d+\))?\.mp3$)", ""); }

    // ---- the checks

    static void Tests()
    {
        string pc = PcWithoutLists(), laptop = Laptop(), bundle = Path.Combine(Fresh("bundle"), "songs"), music = Path.Combine(laptop, "music");
        Library lib = On(laptop);
        Dictionary<string, string> roots = new Dictionary<string, string> { { "Set 1", music + @"\Set 1" }, { "Hindi", music + @"\Hindi" } };
        List<string> pick = Regex.Matches(File.ReadAllText(Old + @"\work\pick.json"), "\\d+").Cast<Match>().Select(m => m.Value).ToList();
        List<LibrarySong> songs = new List<LibrarySong>();
        using (Db db = new Db(pc + @"\master.db"))
            foreach (string id in pick)
            {
                var row = db.Rows("select * from djmdContent where ID=?", id).First();
                songs.Add(new LibrarySong { File = ((string)row["FolderPath"]).Replace('/', '\\'), To = "Set 1/" + row["FileNameL"], Playlist = "Set 1" });
            }
        foreach (string d in roots.Values) Directory.CreateDirectory(d);
        foreach (LibrarySong s in songs) File.Copy(s.File, Path.Combine(music, s.To.Replace('/', '\\')));

        // As q7_carry.py did it, and compared with its library.
        LibraryResult r = Library.Export(pc, Share, songs, bundle, Reading, null);
        Check(r.Stop == null && r.Added == 6 && r.Skipped.Count == 0, "export: 6 songs " + r.Stop);
        string text = Text(bundle);
        Check(!new[] { "Users\\\\", "Users/", Environment.UserName, Environment.MachineName, "Spotify", "E:/", "laptop-device" }
            .Any(x => text.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0)
            && !text.Contains((string)Ask(pc, "select DeviceID from djmdProperty")), "export: no path, user or device of the PC in the bundle");
        Check(File.ReadAllLines(bundle + ".files").Length == 30 && Directory.GetFiles(Path.GetDirectoryName(bundle)).Length == 2
            && Directory.GetDirectories(Path.GetDirectoryName(bundle)).Length == 0, "export: 30 files to carry, nothing left behind");
        r = lib.Import(bundle, Share, roots, null, null);
        Check(r.Stop == null && r.Added == 6 && r.Skipped.Count == 0, "import: 6 songs " + r.Stop);
        string q7 = Fresh("q7");
        File.Copy(Old + @"\laptop\master.db", q7 + @"\master.db");
        bool same = true;
        foreach (string t in new[] { "djmdContent", "djmdCue", "contentCue", "djmdMixerParam", "contentFile", "djmdArtist", "djmdAlbum", "djmdKey" })
        {
            Func<string, List<string>> rows = dir => Dump(dir, "select * from " + t).Select(x => Regex.Replace(x,
                @"\|?(FolderPath|rb_local_path|DeviceID|MasterDBID|rb_local_usn|updated_at)=[^|]*", "")).ToList();
            bool equal = rows(laptop).SequenceEqual(rows(q7));
            if (!equal) Console.WriteLine("      " + t + " differs from q7_carry.py");
            same &= equal;
        }
        Check(same, "import: every row equals what q7_carry.py wrote (paths, device and counters aside)");
        Check((long)Ask(laptop, "select count(*) from djmdSongPlaylist s join djmdPlaylist p on p.ID=s.PlaylistID where p.Name='Set 1'") == 6
            && XDocument.Load(laptop + @"\masterPlaylists6.xml").Descendants("NODE").Count() == 1, "import: one playlist of 6, also in the xml");
        Check((long)Ask(laptop, "select count(*) from djmdContent where DeviceID='laptop-device' and MasterDBID='4711'") == 6, "import: the laptop's own device");

        string before = Bytes(laptop);
        int backups = Directory.GetDirectories(laptop + @"\state\backups").Length;
        r = lib.Import(bundle, Share, roots, null, null);
        Check(r.Stop == null && r.Added == 0 && r.Matched.Count == 6 && Bytes(laptop) == before && r.Backup == null
            && Directory.GetDirectories(laptop + @"\state\backups").Length == backups, "again: nothing doubled, not one byte changed " + r.Stop);

        // Cues.
        string id0 = pick[0], cues = "select * from djmdCue where ContentID=?";
        Action<string, int> move = (dir, ms) =>
        {
            Sql(dir, "update djmdCue set InMsec=InMsec+? where ContentID=?", ms, id0);
            Sql(dir, "update contentCue set updated_at='2026-12-29 0" + ms + ":00:00.000 +00:00' where ContentID=?", id0);
        };
        Func<IDictionary<string, bool>, LibraryResult> sync = answers =>
        {
            LibraryResult e = Library.Export(pc, Share, songs, bundle, Reading, null);
            return e.Stop != null ? e : lib.Import(bundle, Share, roots, answers, null);
        };
        Func<string, string> set = dir => string.Join("\n", Dump(dir, "select ID, Kind, InMsec from djmdCue where ContentID=?", id0));
        move(pc, 1); r = sync(null);
        Check(r.Stop == null && r.CuesTaken == 1 && set(laptop) == set(pc) && (string)Ask(laptop, "select updated_at from contentCue where ContentID=?", id0)
            == "2026-12-29 01:00:00.000 +00:00", "cues: changed on the PC, taken " + r.Stop);
        move(laptop, 2); before = Bytes(laptop); r = sync(null);
        Check(r.Stop == null && r.LaptopCues.Count == 1 && Bytes(laptop) == before, "cues: changed on the laptop, kept and told");
        move(pc, 3); r = sync(null);
        Check(r.Questions.Count == 1 && r.Questions[0].PcDate.StartsWith("2026-12-29 03") && r.Questions[0].LaptopDate.StartsWith("2026-12-29 02")
            && Bytes(laptop) == before, "cues: changed on both, asked with both dates, nothing changed");
        string asked = r.Questions[0].Id;
        r = sync(new Dictionary<string, bool> { { asked, false } });
        LibraryResult next = sync(null);
        Check(r.Questions.Count == 0 && next.Questions.Count == 0 && next.LaptopCues.Count == 1 && Bytes(laptop) == before, "cues: \"keep the laptop's\" is kept and not asked again");
        move(pc, 4); r = sync(new Dictionary<string, bool> { { asked, true } });
        Check(r.Questions.Count == 1 && r.Questions[0].Id != asked && Bytes(laptop) == before, "cues: an old answer does not count for newer cues");
        r = sync(new Dictionary<string, bool> { { r.Questions[0].Id, true } });
        Check(r.CuesTaken == 1 && set(laptop) == set(pc), "cues: \"take the PC's\" takes them");
        Sql(pc, "delete from djmdCue where ContentID=?", id0); Sql(pc, "delete from contentCue where ContentID=?", id0);
        before = Bytes(laptop); r = sync(null);
        Check(r.Questions.Count == 1 && r.Questions[0].PcCues == 0 && r.Questions[0].LaptopCues > 0 && Bytes(laptop) == before, "cues: all gone on the PC, asked and nothing changed");
        r = sync(new Dictionary<string, bool> { { r.Questions[0].Id, true } });
        Check(r.CuesTaken == 1 && Dump(laptop, cues, id0).Count == 0, "cues: gone here too after a yes");
        Check(Directory.GetDirectories(laptop + @"\state\backups").Length == 4, "only the last 3 backups are kept, and the oldest");

        // A laptop with a life of its own, and names that are hard to write.
        pc = PcWithoutLists(); laptop = Laptop(); lib = On(laptop); music = Path.Combine(laptop, "music");
        roots = new Dictionary<string, string> { { "Set 1", music + @"\Set 1" }, { "Hindi", music + @"\Hindi" } };
        foreach (string d in roots.Values) Directory.CreateDirectory(d);
        Directory.CreateDirectory(music + @"\own");
        Sql(pc, "update djmdContent set Title=? where ID=?", "Tom & Jerry's \"गाना\" <1>", pick[1]);
        songs[1].To = "Hindi/Tom & Jerry's गाना #1 100%.mp3"; songs[1].Playlist = "Hindi";
        foreach (LibrarySong s in new[] { songs[2], songs[3] }) s.To = "Set 1/" + Clean(s.File);
        songs.Add(new LibrarySong { File = songs[2].File, To = songs[2].To, Playlist = "Hindi" });
        songs.Add(new LibrarySong { File = Music + @"\not there.mp3", To = "Set 1/not there.mp3", Playlist = "Set 1" });
        foreach (LibrarySong s in songs.Take(6)) File.Copy(s.File, Path.Combine(music, s.To.Replace('/', '\\')));
        string own = Path.GetFileName(songs[3].File), twin = music + "\\own\\" + own;       // song 3 is there already, elsewhere, without cues
        File.Copy(songs[3].File, twin); File.WriteAllText(music + @"\own\party.mp3", "his");
        foreach (var s in new[] { new { Id = "77", Path = twin }, new { Id = "78", Path = music + @"\own\party.mp3" } })
            Sql(laptop, "insert into djmdContent (ID,UUID,FolderPath,FileNameL,FileSize,Title,created_at,updated_at) values (?,?,?,?,?,'own','x','x')",
                s.Id, "own-" + s.Id, s.Path.Replace('\\', '/'), Path.GetFileName(s.Path), new FileInfo(s.Path).Length);
        Directory.CreateDirectory(music + @"\own\swapped"); string swapped = music + @"\own\swapped\" + Path.GetFileName(songs[2].File);       // the library still has the size of the file before
        File.WriteAllText(swapped, "another");
        Sql(laptop, "insert into djmdContent (ID,UUID,FolderPath,FileNameL,FileSize,Title,created_at,updated_at) values ('79','own-79',?,?,?,'own','x','x')", swapped.Replace('\\', '/'), Path.GetFileName(swapped), new FileInfo(songs[2].File).Length);
        Sql(laptop, "insert into djmdCue (ID,ContentID,ContentUUID,Kind,InMsec,created_at,updated_at) values ('5','78','own-78',1,500,'x','x')");
        Sql(laptop, "insert into djmdPlaylist (ID,Seq,Name,Attribute,ParentID,UUID,created_at,updated_at) values ('255',1,'Set 1',0,'root','p','x','x')");
        Sql(laptop, "insert into djmdSongPlaylist (ID,PlaylistID,ContentID,TrackNo,UUID,created_at,updated_at) values ('e','255','78',1,'e','x','x')");
        string rows0 = Whole(laptop), files0 = Bytes(laptop + @"\share");
        r = sync(null);
        Check(r.Stop == null && r.Added == 5 && r.Matched.Single() == songs[3].To && r.CuesTaken == 1,
            "own library: " + r.Added + " new, " + r.Matched.Count + " already there, which gets its cues " + r.Stop);
        Check(Library.Export(pc, Share, songs, bundle, Reading, null).Skipped.Single().Contains("not there"), "export: a song without a file is told, not taken");
        Check((long)Ask(laptop, "select count(*) from djmdContent") == 8 && Dump(laptop, "select * from djmdCue where ContentID='77' and ContentUUID='own-77'").Count
            == Dump(pc, cues, pick[3]).Count && ((string)Ask(laptop, "select Cues from contentCue where ID='own-77'")).Contains("\"ContentID\":\"77\"")
            && !((string)Ask(laptop, "select Cues from contentCue where ID='own-77'")).Contains(pick[3]), "own library: not doubled, and it gets the PC's cues");
        Check((long)Ask(laptop, "select count(*) from djmdPlaylist where Name='Set 1'") == 1 && string.Join(",", Dump(laptop,
            "select TrackNo from djmdSongPlaylist where PlaylistID='255'")) == "TrackNo=1,TrackNo=2,TrackNo=3,TrackNo=4,TrackNo=5,TrackNo=6"
            && XDocument.Load(laptop + @"\masterPlaylists6.xml").Descendants("NODE").Count() == 2, "own library: his playlist \"Set 1\" is reused");
        Check((long)Ask(laptop, "select count(*) from djmdSongPlaylist where ContentID=?", pick[2]) == 2, "one song in two playlists, one entry in the library");
        Check((string)Ask(laptop, "select Title from djmdContent where ID=?", pick[1]) == "Tom & Jerry's \"गाना\" <1>"
            && (string)Ask(laptop, "select FolderPath from djmdContent where ID=?", pick[1]) == (music + "/Hindi/Tom & Jerry's गाना #1 100%.mp3").Replace('\\', '/'),
            "names with & ' \" # % and Hindi letters");
        Check(Dump(laptop, cues, "78").Count == 1, "his own song keeps its own cue");
        string dat = laptop + @"\share" + Ask(laptop, "select AnalysisDataPath from djmdContent where ID=?", pick[1]);
        Check(Encoding.BigEndianUnicode.GetString(File.ReadAllBytes(dat)).Contains("?/Tom & Jerry's गाना #1 100%.mp3")
            || Encoding.BigEndianUnicode.GetString(File.ReadAllBytes(dat).Skip(1).ToArray()).Contains("?/Tom & Jerry's गाना #1 100%.mp3"),
            "the new file name is inside the analysis file");

        // Every way to fail leaves the library as it was.
        string mid = bundle + ".mid", good = Text(bundle);
        r = lib.Undo();
        Check(r.Stop == null && r.Removed == 5 && Whole(laptop) == rows0 && Bytes(laptop + @"\share") == files0
            && XDocument.Load(laptop + @"\masterPlaylists6.xml").Descendants("NODE").Count() <= 1, "undo: rows and files as before the import " + r.Stop);
        foreach (LibrarySong late in new[] { songs[0], songs[5] })
        {
            string file = Path.Combine(music, late.To.Replace('/', '\\'));
            File.Move(file, file + ".x");
            r = lib.Import(bundle, Share, roots, null, null);
            bool rest = r.Stop == null && r.Written && r.Added == 4 && r.Skipped.Single() == late.To + ": the song has not arrived yet"
                && (long)Ask(laptop, "select count(*) from djmdContent") == 7;
            LibraryResult undo = lib.Undo();
            File.Move(file + ".x", file);
            Check(rest && undo.Stop == null && undo.Removed == 4 && Whole(laptop) == rows0, (late == songs[0] ? "first" : "last")
                + " song not arrived: the others come in, it is named " + r.Stop + undo.Stop);
        }
        before = Bytes(laptop);
        List<string> lines = good.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries).ToList();
        string cue = Regex.Match(lines[1], "\"djmdCue\":\\[(\\{.*?\\})[,\\]]").Groups[1].Value;
        lines[5] = lines[5].Replace("\"djmdCue\":[", "\"djmdCue\":[" + cue + ",");
        File.WriteAllLines(mid, lines);
        r = lib.Import(mid, Share, roots, null, null);
        Check(cue != "" && r.Stop != null && r.Stop.Contains("UNIQUE") && Bytes(laptop) == before, "failure in the middle: all back, byte for byte");
        File.WriteAllText(bundle, good);
        string victim = Path.Combine(music, songs[0].To.Replace('/', '\\'));
        r = lib.Import(bundle, Share, roots, null, (what, done, of) => { if (what == "Checking") File.Move(victim, victim + ".x"); return true; });
        File.Move(victim + ".x", victim);
        Check(r.Stop != null && r.Stop.Contains("read back") && !r.Written && Bytes(laptop) == before, "failure after the write: the backup is put back");
        r = lib.Import(bundle, Share, roots, null, (what, done, of) => done < 3);
        Check(r.Stop != null && r.Stop.StartsWith("Stopped") && Bytes(laptop) == before && !Directory.Exists(laptop + @"\state\reading"), "stopped before the write: nothing left");
        File.WriteAllLines(mid, good.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries).Take(4));
        Check(lib.Import(mid, Share, roots, null, null).Stop.Contains("whole") && Bytes(laptop) == before, "half a bundle is refused");
        File.WriteAllText(mid, good.Replace("\"To\":\"Set 1/", "\"To\":\"Set 1/../../"));
        r = lib.Import(mid, Share, roots, null, (what, done, of) => what != "Writing");
        Check(r.Stop == "Stopped. Nothing was changed." && r.Skipped.Count == 5 && r.Skipped.All(s => s.EndsWith(": its place leads outside the folder")) && Bytes(laptop) == before, "a path that leads outside is refused: " + r.Skipped.Count + " songs, " + r.Stop);
        Sql(laptop, "update djmdColor set usn=1 where ID=(select min(ID) from djmdColor)"); before = Bytes(laptop);
        Check(lib.Import(bundle, Share, roots, null, null).Stop.StartsWith("Cloud Library Sync") && Bytes(laptop) == before, "cloud sync on in a library without songs: refused");
        Sql(laptop, "update djmdColor set usn=null"); before = Bytes(laptop);
        FileStream held = null;
        r = lib.Import(bundle, Share, roots, null, (what, done, of) =>
        {
            if (what == "Checking") held = new FileStream(laptop + @"\master.db", FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            return true;
        });
        held.Dispose();
        Check(r.Stop.Contains("could not be put back") && r.Written, "a library that could not be put back is told as such: " + r.Stop);
        bool waits = Directory.Exists(laptop + @"\state\staged");
        lib.Import(bundle, Share, roots, null, (what, done, of) => false);
        Check(waits && !Directory.Exists(laptop + @"\state\staged") && !GridAt(laptop, laptop + @"\share", "77").EndsWith("BROKEN"), "and the next run first makes library and analysis files fit again");
        Check(On(pc).Import(bundle, Share, roots, null, null).Stop.Contains("come from this computer"), "the PC's own library is refused");
        Sql(laptop, "alter table djmdCue add column NewThing text"); before = Bytes(laptop);
        r = lib.Import(bundle, Share, roots, null, null);
        Check(r.Stop.Contains("djmdCue") && Bytes(laptop) == before, "other columns: refused, nothing changed: " + r.Stop);

        Lists();
        Later();
        Grids();

        // The same analysis under the same name must come out the same, for every file he has.
        int files = 0, wrong = 0;
        using (Db db = new Db(pc + @"\master.db"))
            foreach (var f in db.Rows("select f.Path, c.FileNameL from contentFile f join djmdContent c on c.ID=f.ContentID where f.Path like '%.DAT' or f.Path like '%EX%'"))
            {
                if (!File.Exists(Share + f["Path"])) continue;
                byte[] d = File.ReadAllBytes(Share + f["Path"]);
                files++;
                if (!Library.Rename(d, (string)f["FileNameL"]).SequenceEqual(d)) wrong++;
            }
        Check(files > 4000 && wrong == 0, "analysis files read and written the same: " + files + ", different: " + wrong);

        Safety();

        string app = Fresh("appdata"), lib1, share1;
        Directory.CreateDirectory(app + @"\Pioneer\rekordboxAgent\storage");
        File.WriteAllText(app + @"\Pioneer\rekordboxAgent\storage\options.json", "{\"options\":[[\"db-path\",\"D:\\\\example\\\\Music\\\\master.db\"],[\"port\",1],[\"analysis-data-root-path\",\"D:\\\\example\\\\Music\\\\share\"]],\"defaults\":{\"mode\":\"x\"}}");
        Library.Find(app, out lib1, out share1);
        Check(lib1 == @"D:\example\Music" && share1 == @"D:\example\Music\share", "the trial finds a library that was moved");
        foreach (string d in new[] { "pc", "laptop", "bundle", "appdata", "q7" }) Directory.Delete(Path.Combine(Root, d), true);
    }

    // His own playlists, what he does on the laptop between two syncs, and Undo after that.
    static void Lists()
    {
        string pc = Pc(), laptop = Laptop(), bundle = Path.Combine(Fresh("bundle"), "songs"), music = Path.Combine(laptop, "music");
        Library lib = On(laptop);
        const string Set1 = "select ID from djmdPlaylist where Name='Set 1' and ParentID='root'";
        string list = (string)Ask(pc, Set1);
        // One song lies in the folder "Set 1" but is not in the list of that name.
        Sql(pc, "delete from djmdSongPlaylist where ID in (select s.ID from djmdSongPlaylist s join djmdContent c on c.ID=s.ContentID where s.PlaylistID=? and c.FolderPath like '%/Set 1/%' limit 1)", list);
        List<string> his = new List<string>();
        using (Db db = new Db(pc + @"\master.db")) his.AddRange(db.Rows("select c.FolderPath from djmdSongPlaylist s join djmdContent c on c.ID=s.ContentID " +
            "where s.PlaylistID=? order by s.TrackNo", list).Select(x => (string)x["FolderPath"]));
        List<LibrarySong> songs = Folders().Where(s => s.Playlist == "Set 1" || s.Playlist == "Bolly Dance" && his.Contains(s.File.Replace('\\', '/'))).ToList();
        Dictionary<string, string> to = songs.ToDictionary(s => s.File.Replace('\\', '/'), s => s.To, StringComparer.OrdinalIgnoreCase);
        Dictionary<string, string> roots = new[] { "Set 1", "Bolly Dance" }.ToDictionary(l => l, l => music + "\\" + l);
        foreach (string d in roots.Values) Directory.CreateDirectory(d);
        foreach (LibrarySong s in songs) using (FileStream f = File.Create(Path.Combine(music, s.To.Replace('/', '\\')))) f.SetLength(new FileInfo(s.File).Length);
        Func<string, string> id = place => (string)Ask(pc, "select ID from djmdContent where FolderPath=? collate nocase", to.First(x => x.Value == place).Key);
        // A folder with a list of one song twice, and a list that fills itself.
        Sql(pc, "insert into djmdPlaylist (ID,Seq,Name,Attribute,ParentID,UUID,created_at,updated_at) values ('901',9,'Nights',1,'root','n','x','x'),('902',1,'Late',0,'901','l','x','x'),('903',10,'New ones',4,'root','s','x','x')");
        string last = songs.Last().To, first = songs.First(s => s.Playlist == "Set 1").To;
        foreach (var x in new[] { new { N = 1, Id = id(last) }, new { N = 2, Id = id(first) }, new { N = 3, Id = id(last) } })
            Sql(pc, "insert into djmdSongPlaylist (ID,PlaylistID,ContentID,TrackNo,UUID,created_at,updated_at) values (?,'902',?,?,'x','x','x')", "n" + x.N, x.Id, x.N);
        Func<IDictionary<string, bool>, LibraryResult> sync = answers => lib.Import(bundle, Share, roots, answers, null);
        Func<string, string, string> order = (dir, where) => string.Join("\n", Dump(dir, "select printf('%04d', s.TrackNo) N, c.FileNameL from djmdSongPlaylist s " +
            "join djmdContent c on c.ID=s.ContentID where s.PlaylistID=(" + where + ")").Select(x => x.Substring(x.IndexOf("FileNameL=") + 10)));
        string rows0 = Whole(laptop);

        LibraryResult e = Library.Export(pc, Share, songs, bundle, Reading, null), r = sync(null);
        List<string> want = his.Where(to.ContainsKey).Select(h => to[h]).ToList();
        int own = want.Count;
        want.AddRange(songs.Where(s => s.Playlist == "Set 1" && !e.Skipped.Contains(s.To + ": not in the PC's rekordbox yet")).Select(s => s.To).Except(want));
        Check(e.Stop == null && r.Stop == null && own > 10 && want.Count > own && order(laptop, Set1) == string.Join("\n", want.Select(Path.GetFileName)),
            "playlists: his \"Set 1\" in his order (" + own + " songs), then the " + (want.Count - own) + " other of its folder " + e.Stop + r.Stop);
        Check(e.Skipped.Count(s => s.StartsWith("Set 1, ") && s.EndsWith(": in no linked folder")) == his.Count - own && e.Skipped.Contains("New ones: a playlist that fills itself"),
            "playlists: " + (his.Count - own) + " songs of no linked folder are named, and the list that fills itself");
        const string Late = "select p.ID from djmdPlaylist p join djmdPlaylist f on f.ID=p.ParentID where p.Name='Late' and f.Name='Nights' and f.Attribute=1 and f.ParentID='root'";
        XDocument x6 = XDocument.Load(laptop + @"\masterPlaylists6.xml");
        Check(order(laptop, Late) == Path.GetFileName(last) + "\n" + Path.GetFileName(first) && x6.Descendants("NODE").Count(n => (string)n.Attribute("Attribute") == "1") == 1
            && x6.Descendants("NODE").Any(n => (string)n.Attribute("ParentId") == (string)x6.Descendants("NODE").Single(f => (string)f.Attribute("Attribute") == "1").Attribute("Id")),
            "playlists: a folder comes along, and one song never twice in one list");
        Check(!Directory.Exists(Reading) && Directory.GetFiles(Path.GetDirectoryName(bundle)).Length == 2, "the copy with his sign-in is gone and never lay beside the bundle");
        Directory.CreateDirectory(Reading); File.WriteAllText(Reading + @"\master.db", "x"); Library.Drop(Reading);
        Check(!Directory.Exists(Reading), "a copy left by a crash goes at the next start");

        // He moves the list and takes a song out of it; the PC gets one more; one file is gone.
        string own1 = (string)Ask(laptop, Set1), gone = Path.Combine(music, want[1].Replace('/', '\\'));
        Sql(laptop, "update djmdPlaylist set Name='Best', ParentID=(select ID from djmdPlaylist where Name='Nights') where ID=?", own1);
        Sql(laptop, "delete from djmdSongPlaylist where PlaylistID=? and ContentID=?", own1, id(want[0]));
        LibrarySong more = Folders().First(s => s.Playlist == "Bolly Dance" && !to.ContainsKey(s.File.Replace('\\', '/')) && Ask(pc, "select 1 from djmdContent where FolderPath=?", s.File.Replace('\\', '/')) != null);
        songs.Add(more);
        using (FileStream f = File.Create(Path.Combine(music, more.To.Replace('/', '\\')))) f.SetLength(new FileInfo(more.File).Length);
        Sql(pc, "insert into djmdSongPlaylist (ID,PlaylistID,ContentID,TrackNo,UUID,created_at,updated_at) select 'more',?,ID,99,'x','x','x' from djmdContent where FolderPath=?", list, more.File.Replace('\\', '/'));
        File.Delete(gone);
        Library.Export(pc, Share, songs, bundle, Reading, null); r = sync(null);
        List<string> now = want.Skip(1).ToList(); now.Insert(own - 1, more.To);       // behind the last of his list, before the rest of the folder
        Check(r.Stop == null && r.Added == 1 && order(laptop, "'" + own1 + "'") == string.Join("\n", now.Select(Path.GetFileName)) && Ask(laptop, Set1) == null,
            "playlists: what he took out stays out, and the list he moved gets the new song " + r.Stop);
        Check(r.Skipped.Contains(Path.GetFileName(gone) + ": still in rekordbox here, but its file is gone (see Removed songs)"), "a song whose file is gone is named");

        string before = Bytes(laptop);
        Sql(pc, "insert into djmdSongPlaylist (ID,PlaylistID,ContentID,TrackNo,UUID,created_at,updated_at) values ('late2','902',?,9,'x','x','x')", id(want[3]));
        Library.Export(pc, Share, songs, bundle, Reading, null);
        r = lib.Import(bundle, Share, roots, null, (what, done, of) => { if (what == "Writing") File.SetLastWriteTimeUtc(laptop + @"\master.db", DateTime.UtcNow.AddSeconds(5)); return true; });
        Check(r.Stop != null && r.Stop.Contains("just now") && Bytes(laptop) == before, "the library changed after it was read: refused");

        string[] good = Directory.GetDirectories(laptop + @"\state\backups");
        using (new FileStream(laptop + @"\masterPlaylists6.xml", FileMode.Open, FileAccess.Read, FileShare.Read)) for (int i = 0; i < 3; i++) lib.Undo();
        Check(Directory.GetDirectories(laptop + @"\state\backups").SequenceEqual(good) && Bytes(laptop) == before, "three failed tries leave no copies and do not push out a good backup");

        // Undo: a song that was here before gets its own cues back; one whose cues he changed stays.
        r = lib.Undo();
        Check(r.Stop == null && r.LaptopCues.Count == 0 && (long)Ask(laptop, "select count(*) from djmdPlaylist") == 0 && Whole(laptop) == rows0, "undo: his moved list and its folder leave nothing " + r.Stop);
        string old = id(his.Where(to.ContainsKey).Select(h => to[h]).First(p => p != want[1] && (long)Ask(pc, "select count(*) from djmdCue where ContentID=?", id(p)) > 0));
        string path = (string)Ask(pc, "select FolderPath from djmdContent where ID=?", old);
        Sql(laptop, "insert into djmdContent (ID,UUID,FolderPath,FileNameL,FileSize,Title,created_at,updated_at) values ('77','own-77',?,'a',1,'own','x','x')", (music + "/" + to[path]).Replace('\\', '/'));
        Sql(laptop, "insert into djmdCue (ID,ContentID,ContentUUID,Kind,InMsec,Comment,created_at,updated_at) values ('5','77','own-77',1,500,'गाना \"&','x','x'),('6','77','own-77',2,900,null,'x','x')");
        Sql(laptop, "insert into contentCue (ID,ContentID,Cues,rb_cue_count,created_at,updated_at) values ('own-77','77','[]',2,'x','x')");
        rows0 = Whole(laptop); r = sync(null); LibraryResult two = sync(r.Questions.ToDictionary(q => q.Id, q => true));
        bool taken = r.Questions.Count == 1 && two.CuesTaken == 1 && CuesAt(laptop, "77") == CuesAt(pc, old);
        string mine = id(want[4]), dat = laptop + @"\share" + Ask(laptop, "select AnalysisDataPath from djmdContent where ID=?", mine);
        Sql(laptop, "insert into djmdCue (ID,ContentID,ContentUUID,Kind,InMsec,created_at,updated_at) values ('7',?,'x',9,1234,'x','x')", mine);
        LibraryResult u = lib.Undo();
        Check(taken && u.Stop == null && CuesAt(laptop, "77") == "1:500 2:900" && (long)Ask(laptop, "select rb_cue_count from contentCue where ContentID='77'") == 2, "undo: his 2 cues are back on a song that got the PC's " + u.Stop);
        Check(u.LaptopCues.Single() == Path.GetFileName(want[4]) && (long)Ask(laptop, "select count(*) from djmdContent") == 2 && CuesAt(laptop, mine).Contains("9:1234") && File.Exists(dat)
            && (long)Ask(laptop, "select count(*) from djmdSongPlaylist where ContentID=?", mine) > 0, "undo: a song with a new cue of his stays, with its analysis and playlist, and is named");
        Sql(laptop, "delete from djmdCue where ID='7'");
    }

    // Songs that come late, what he deletes on one side, and what is his own by the time of an Undo.
    static void Later()
    {
        string pc = PcWithoutLists(), laptop = Laptop(), bundle = Path.Combine(Fresh("bundle"), "songs"), music = Path.Combine(laptop, "music");
        Library lib = On(laptop);
        Dictionary<string, KeyValuePair<string, long>> have;
        using (Db db = new Db(pc + @"\master.db")) have = db.Rows("select ID, FolderPath, (select count(*) from djmdCue q where q.ContentID=c.ID) Cues from djmdContent c where FolderPath like 'E:/%'")
            .GroupBy(c => (string)c["FolderPath"]).ToDictionary(g => g.Key, g => new KeyValuePair<string, long>((string)g.First()["ID"], (long)g.First()["Cues"]), StringComparer.OrdinalIgnoreCase);
        Func<LibrarySong, string> file = s => s.File.Replace('\\', '/'), id = s => have[file(s)].Key;
        List<LibrarySong> all = Folders().Where(s => s.Playlist == "Bolly Dance" && have.ContainsKey(file(s))).ToList(), songs = all.Where(s => have[file(s)].Value > 0).Take(1).ToList();
        songs.AddRange(all.Except(songs).Take(5));
        Directory.CreateDirectory(music + @"\Bolly Dance");
        Action<int> arrive = i => { using (FileStream f = File.Create(Path.Combine(music, songs[i].To.Replace('/', '\\')))) f.SetLength(new FileInfo(songs[i].File).Length); };
        Action<string, string, string> list = (dir, no, name) => Sql(dir, "insert into djmdPlaylist (ID,Seq,Name,Attribute,ParentID,UUID,created_at,updated_at) values (?,?,?,0,'root','p','x','x')", no, no, name);
        Action<string, string, string, int> put = (dir, no, song, at) => Sql(dir, "insert into djmdSongPlaylist (ID,PlaylistID,ContentID,TrackNo,UUID,created_at,updated_at) values (?,?,?,?,'x','x','x')", no + "-" + at, no, song, at);
        LibraryResult e = null;
        Func<LibraryResult> sync = () =>
        {
            e = Library.Export(pc, Share, songs, bundle, Reading, null);
            LibraryResult x = lib.Import(bundle, Share, new Dictionary<string, string> { { "Bolly Dance", music + @"\Bolly Dance" } }, null, null);
            return x.Questions.Count == 0 ? x : lib.Import(bundle, Share, new Dictionary<string, string> { { "Bolly Dance", music + @"\Bolly Dance" } }, x.Questions.ToDictionary(q => q.Id, q => true), null);
        };
        Func<string, string> order = name => string.Join(" ", Dump(laptop, "select printf('%04d', s.TrackNo) N, c.FileNameL F from djmdSongPlaylist s join djmdContent c on c.ID=s.ContentID " +
            "join djmdPlaylist p on p.ID=s.PlaylistID where p.Name=?", name).Select(x => int.Parse(x.Substring(2, 4)) + ":" + songs.FindIndex(s => Path.GetFileName(s.To) == x.Substring(9))));

        // Song 0 is his already, with one cue of his own. The PC's Mix: 0 4 1 2 3, and 4 has not arrived yet.
        Sql(laptop, "insert into djmdContent (ID,UUID,FolderPath,FileNameL,FileSize,Title,created_at,updated_at) values ('77','own-77',?,?,1,'own','x','x')",
            (music + "/" + songs[0].To).Replace('\\', '/'), Path.GetFileName(songs[0].To));
        Sql(laptop, "insert into djmdCue (ID,ContentID,ContentUUID,Kind,InMsec,created_at,updated_at) values ('5','77','own-77',1,500,'x','x')");
        list(pc, "901", "Mix");
        int n = 0;
        foreach (int i in new[] { 0, 4, 1, 2, 3 }) put(pc, "901", id(songs[i]), ++n);
        foreach (int i in new[] { 0, 1, 2, 3, 5 }) arrive(i);
        string untouched = Bytes(laptop);
        Library.CopyFile = (from, to) => { File.Copy(from, to); if (from.EndsWith("master.db") && to.Contains("backups")) using (FileStream f = File.OpenWrite(to)) f.SetLength(f.Length - 1); };
        LibraryResult r = sync();
        Library.CopyFile = File.Copy;
        Check(r.Stop != null && r.Stop.StartsWith("The backup of the library is not the same") && !r.Written && Bytes(laptop) == untouched && !Directory.EnumerateFileSystemEntries(laptop + @"\state\backups").Any(), "a backup that differs from the library: nothing is written: " + r.Stop);
        r = sync();
        bool first = r.Stop == null && order("Mix") == "1:0 2:1 3:2 4:3";
        Func<int, string, string> day = (ago, time) => DateTime.Now.AddDays(-ago).ToString("yyyy-MM-dd ") + time + ".00.000";
        foreach (string d in new[] { day(1, "10.00"), day(1, "20.00"), day(6, "09.00"), day(7, "09.00"), day(30, "09.00") })
        {
            Directory.CreateDirectory(laptop + @"\state\backups\" + d); File.WriteAllText(laptop + @"\state\backups\" + d + @"\master.db", "x");
        }
        arrive(4); put(pc, "901", id(songs[5]), 0); r = sync();
        Check(Directory.GetDirectories(laptop + @"\state\backups").Select(Path.GetFileName).Where(d => d.EndsWith(".00.000")).OrderBy(d => d).SequenceEqual(new[] { day(30, "09.00"), day(6, "09.00"), day(1, "20.00") })
            && Directory.GetDirectories(laptop + @"\state\backups").Length == 6, "backups: the oldest, the 3 newest and the last one of each day for 7 days; the others between go");
        Check(first && r.Stop == null && order("Mix") == "1:5 2:0 3:4 4:1 5:2 6:3" && order("Bolly Dance") == "1:0 2:1 3:2 4:3 5:4 6:5", "a song that comes late, and one put first on the PC, land in their place: " + order("Mix") + " " + r.Stop);

        Sql(pc, "delete from djmdSongPlaylist where PlaylistID='901' and ContentID=?", id(songs[2]));
        string before = Bytes(laptop); r = sync();
        Check(r.Stop == null && r.Skipped.Single() == "Mix, " + songs[2].To + ": no longer in this playlist on the PC, still in it here" && Bytes(laptop) == before, "taken out of a playlist on the PC only: named, and left in here " + r.Stop);

        list(pc, "903", "Twice"); put(pc, "903", id(songs[0]), 1); list(pc, "904", "Twice"); put(pc, "904", id(songs[1]), 1);
        r = sync();
        Check(e.Skipped.Single().StartsWith("Twice: two playlists") && r.Stop == null && Bytes(laptop) == before, "two playlists of one name: named, not made one " + r.Stop);
        Sql(pc, "delete from djmdPlaylist where Name='Twice'");

        // He deletes the playlist and a song on the laptop.
        Sql(laptop, "delete from djmdSongPlaylist where ContentID=?1 or PlaylistID=(select ID from djmdPlaylist where Name='Mix')", id(songs[3])); Sql(laptop, "delete from djmdPlaylist where Name='Mix'");
        foreach (string t in new[] { "djmdCue", "contentCue", "contentFile", "djmdMixerParam" }) Sql(laptop, "delete from " + t + " where ContentID=?", id(songs[3]));
        Sql(laptop, "delete from djmdContent where ID=?", id(songs[3]));
        before = Bytes(laptop); r = sync();
        Check(r.Stop == null && r.Added == 0 && Bytes(laptop) == before && r.Skipped.Contains("Mix: you deleted this playlist here, so it stays out")
            && r.Skipped.Contains(songs[3].To + ": you took it out of rekordbox here, so it stays out") && r.Skipped.Count == 2, "what he deletes on the laptop stays deleted, and is named " + r.Stop);

        // A playlist of his own with songs of ours, one song played, and a new cue on his own song 0.
        list(laptop, "500", "Party");
        foreach (int i in new[] { 1, 2, 5 }) put(laptop, "500", id(songs[i]), i);
        Sql(laptop, "insert into djmdSongHistory (ID,HistoryID,ContentID,TrackNo,UUID,created_at,updated_at) values ('h','1',?,1,'h','x','x')", id(songs[4]));
        Sql(laptop, "insert into djmdCue (ID,ContentID,ContentUUID,Kind,InMsec,created_at,updated_at) values ('7','77','own-77',9,1234,'x','x')");
        string memory = laptop + @"\state\library.txt";
        File.WriteAllLines(memory, File.ReadAllLines(memory).Where(l => !l.StartsWith("of\t")));      // it does not say of which library: no reason to refuse later
        r = lib.Undo();
        Check(r.Stop == null && order("Party") == "1:1 2:2 5:5" && r.Removed == 0 && r.Skipped.Count(s => s.EndsWith(": stays, because it is in a playlist of yours")) == 3
            && r.Skipped.Contains(Path.GetFileName(songs[4].To) + ": stays, because you played it here") && (long)Ask(laptop, "select count(*) from djmdSongHistory") == 1,
            "undo: songs in a playlist of his own, or played, stay and are named " + r.Stop);
        bool kept = r.LaptopCues.Single() == Path.GetFileName(songs[0].To) && CuesAt(laptop, "77").Contains("9:1234");
        Sql(laptop, "delete from djmdCue where ID='7'");
        r = lib.Undo();
        Check(kept && r.Stop == null && r.LaptopCues.Count == 0 && CuesAt(laptop, "77") == "1:500" && !File.Exists(laptop + @"\state\library.txt"),
            "undo: his first cues are kept as long as his new ones stay, and come back with the next one " + r.Stop);

        File.WriteAllText(laptop + @"\state\library.txt", "id\t1\t1\r\nof\t4711\t\r\n");
        before = Bytes(laptop); r = lib.Undo();
        Check(r.Stop == null && !File.Exists(laptop + @"\state\library.txt") && Bytes(laptop) == before, "undo: nothing to take out, as all of it was here before: forgotten all the same " + r.Stop);

        // His own entry was matched, under its own number. He deletes it.
        r = sync();
        bool matched = r.Stop == null && r.Matched.Contains(songs[0].To) && r.Added == 0;
        foreach (string t in new[] { "djmdCue", "contentCue", "contentFile", "djmdMixerParam", "djmdSongPlaylist" }) Sql(laptop, "delete from " + t + " where ContentID='77'");
        Sql(laptop, "delete from djmdContent where ID='77'");
        before = Bytes(laptop); r = sync();
        Check(matched && r.Stop == null && r.Added == 0 && Bytes(laptop) == before && r.Skipped.Contains(songs[0].To + ": you took it out of rekordbox here, so it stays out"),
            "a song of his own that he deletes stays deleted too " + r.Stop);
    }

    // What rekordbox does when he moves a grid by hand, as seen in his dated backups: .DAT and .EXT written again with their Hash, a count
    // and a mark on the song. His cues go along.
    static void Shift(string dir, string share, string song, int ms)
    {
        foreach (string end in new[] { ".DAT", ".EXT" })
        {
            string path = (string)Ask(dir, "select Path from contentFile where ContentID=? and Path like '%" + end + "'", song), file = share + path;
            byte[] d = File.ReadAllBytes(file);
            if (end == ".EXT") d[d.Length - 1] ^= 1;
            else for (int at = Beats(d), n = Number(d, at + 20, 4), i = 0; i < n; i++)
            {
                byte[] time = BitConverter.GetBytes(Number(d, at + 28 + i * 8, 4) + ms);
                for (int b = 0; b < 4; b++) d[at + 28 + i * 8 + b] = time[3 - b];
            }
            File.WriteAllBytes(file, d);
            Sql(dir, "update contentFile set Hash=?, Size=?, updated_at=? where Path=?", Library.Md5(d), d.Length, "2026-12-29 0" + Math.Abs(ms) + ":30:00.000 +00:00", path);
        }
        Sql(dir, "update djmdContent set Analysed=Analysed|128, AnalysisUpdated=cast(AnalysisUpdated+2 as text) where ID=?", song);
        Sql(dir, "update djmdCue set InMsec=InMsec+? where ContentID=?", ms, song);
    }

    static int Beats(byte[] d) { return Enumerable.Range(0, d.Length).First(i => d[i] == 'P' && d[i + 1] == 'Q' && d[i + 2] == 'T' && d[i + 3] == 'Z'); }

    // The first beat in the file the library names, and whether every analysis file is the one its row tells of.
    static string GridAt(string dir, string share, string song)
    {
        bool whole = true;
        using (Db db = new Db(dir + @"\master.db"))
            foreach (var f in db.Rows("select Path, Hash, Size from contentFile where ContentID=? and Path like '%ANLZ%'", song))
            {
                byte[] a = File.ReadAllBytes(share + f["Path"]);
                whole &= Library.Md5(a) == (string)f["Hash"] && a.Length == (long)f["Size"];
            }
        byte[] d = File.ReadAllBytes(share + Ask(dir, "select AnalysisDataPath from djmdContent where ID=?", song));
        return Number(d, Beats(d) + 28, 4) + " " + Ask(dir, "select BPM || ' ' || Analysed || ' ' || AnalysisUpdated || ' ' || ContentLink || ' ' || SampleRate from djmdContent where ID=?", song) + (whole ? "" : " BROKEN");
    }

    // Beat grids that change on one side or both, songs that were on the laptop before, and an open rekordbox on the PC.
    static void Grids()
    {
        string pc = PcWithoutLists(), laptop = Laptop(), bundle = Path.Combine(Fresh("bundle"), "songs"), music = Path.Combine(laptop, "music"), share = Fresh("grids"), theirs = laptop + @"\share", staged = laptop + @"\state\staged";
        Library lib = On(laptop);
        List<LibrarySong> songs = new List<LibrarySong>();
        List<string> ids = new List<string>();
        Directory.CreateDirectory(music + @"\Bolly Dance");
        using (Db db = new Db(pc + @"\master.db"))
        {
            // Songs with cues, a key and all parts of an analysis.
            var have = db.Rows("select ID, FolderPath from djmdContent c where Analysed=105 and ContentLink&3211264=3211264 and KeyID is not null and exists (select 1 from djmdCue q where q.ContentID=c.ID) and FolderPath like 'E:/%'")
                .GroupBy(c => (string)c["FolderPath"], StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => (string)g.First()["ID"], StringComparer.OrdinalIgnoreCase);
            foreach (LibrarySong s in Folders().Where(s => s.Playlist == "Bolly Dance" && have.ContainsKey(s.File.Replace('\\', '/'))).Take(7))
            {
                songs.Add(s);
                ids.Add(have[s.File.Replace('\\', '/')]);
                using (FileStream f = File.Create(Path.Combine(music, s.To.Replace('/', '\\')))) f.SetLength(new FileInfo(s.File).Length);
                foreach (var row in db.Rows("select Path from contentFile where ContentID=?", ids.Last()))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(share + row["Path"]));
                    File.Copy(Share + row["Path"], share + row["Path"]);
                }
            }
        }
        LibraryResult e = null;
        Dictionary<string, string> roots = new Dictionary<string, string> { { "Bolly Dance", music + @"\Bolly Dance" } };
        Func<IDictionary<string, bool>, LibraryResult> sync = answers =>
        {
            e = Library.Export(pc, share, songs, bundle, Reading, null);
            return lib.Import(bundle, share, roots, answers, null);
        };
        Func<LibraryResult, bool, Dictionary<string, bool>> all = (q, yes) => q.Questions.ToDictionary(x => x.Id, x => yes);
        Func<int, bool> same = i => GridAt(laptop, theirs, ids[i]) == GridAt(pc, share, ids[i]) && CuesAt(laptop, ids[i]) == CuesAt(pc, ids[i]);

        // Before the first sync the laptop has: song 4 as it left rekordbox's import, without analysis; 5 analysed by itself, another grid;
        // 6 analysed before rekordbox knew of vocals. And the PC did not get to song 3 yet.
        Library.Export(pc, share, songs.Skip(5).ToList(), bundle, Reading, null);
        lib.Import(bundle, share, roots, null, null);
        Directory.Delete(laptop + @"\state", true);                  // so they are his, not ours
        foreach (string t in new[] { "djmdSongPlaylist", "djmdPlaylist", "djmdCue", "contentCue" }) Sql(laptop, "delete from " + t);
        Shift(laptop, theirs, ids[5], 40);
        Sql(laptop, "update djmdContent set Analysed=105, BPM=9999 where ID=?", ids[5]);
        Sql(laptop, "update djmdContent set ContentLink=ContentLink&~1048576, BPM=8888 where ID=?", ids[6]);
        Sql(laptop, "insert into djmdContent (ID,UUID,FolderPath,FileNameL,FileSize,Title,BPM,Analysed,ContentLink,created_at,updated_at) values ('77','12345678-aaaa-bbbb-cccc-1234567890ab',?,?,?,'own',0,0,14,'x','x')",
            (music + "/" + songs[4].To).Replace('\\', '/'), Path.GetFileName(songs[4].To), new FileInfo(songs[4].File).Length);
        var late = new Dictionary<string, object>();
        using (Db db = new Db(pc + @"\master.db")) late = db.Rows("select Analysed, AnalysisDataPath, AnalysisUpdated from djmdContent where ID=?", ids[3]).First();
        Sql(pc, "update djmdContent set Analysed=0, AnalysisDataPath=null where ID=?", ids[3]);
        string rows0 = Whole(laptop), files0 = Bytes(theirs), before = Bytes(laptop), own5 = GridAt(laptop, theirs, ids[5]);

        LibraryResult r = sync(null);
        Check(r.Stop == null && r.Added == 4 && e.Skipped.Single() == songs[3].To + ": not analysed on the PC yet" && (long)Ask(laptop, "select count(*) from contentFile where ContentID=? and Path like '%ANLZ%'", ids[3]) == 0
            && (long)Ask(laptop, "select Analysed from djmdContent where ID=?", ids[3]) == 0 && CuesAt(laptop, ids[3]) == CuesAt(pc, ids[3]), "a song the PC has not analysed yet comes without analysis, and is named " + r.Stop);
        string dat = (string)Ask(laptop, "select AnalysisDataPath from djmdContent where ID='77'");
        Check(dat == "/PIONEER/USBANLZ/123/45678-aaaa-bbbb-cccc-1234567890ab/ANLZ0000.DAT" && GridAt(laptop, theirs, "77") == GridAt(pc, share, ids[4]) && CuesAt(laptop, "77") == CuesAt(pc, ids[4])
            && Ask(laptop, "select k.ScaleName from djmdContent c join djmdKey k on k.ID=c.KeyID where c.ID='77'").Equals(Ask(pc, "select k.ScaleName from djmdContent c join djmdKey k on k.ID=c.KeyID where c.ID=?", ids[4]))
            && (string)Ask(laptop, "select ID from contentFile where Path=?", dat) == "12345678-aaaa-bbbb-cccc-1234567890ab_" + Uri.EscapeDataString(dat) && (long)Ask(laptop, "select count(*) from djmdMixerParam where ContentID='77'") == 1,
            "a song of his without analysis gets the PC's, under its own number");
        Check(same(6), "a song of his whose analysis lacks the vocals gets the PC's");
        Check(r.Questions.Count == 1 && r.Questions[0].Grid && r.Questions[0].Song == songs[5].To && GridAt(laptop, theirs, ids[5]) == own5, "a song of his with another grid: asked, nothing changed");
        r = sync(all(r, true));
        Check(r.Stop == null && r.CuesTaken == 1 && same(5), "and taken after a yes " + r.Stop);
        Sql(pc, "update djmdContent set Analysed=?, AnalysisDataPath=? where ID=?", late["Analysed"], late["AnalysisDataPath"], ids[3]);
        r = sync(null);
        Check(r.Stop == null && e.Skipped.Count == 0 && r.CuesTaken == 1 && same(3) && Bytes(laptop) != before, "its analysis comes once the PC has done it " + r.Stop);
        before = Bytes(laptop); r = sync(null);
        Check(r.Stop == null && r.Questions.Count + r.CuesTaken + r.LaptopCues.Count + r.Skipped.Count == 0 && Bytes(laptop) == before, "again: not one byte changed");

        // A song we carried. First with a failure after the write.
        Shift(pc, share, ids[0], 3);
        Library.Export(pc, share, songs, bundle, Reading, null);
        string victim = Path.Combine(music, songs[0].To.Replace('/', '\\'));
        r = lib.Import(bundle, share, roots, null, (what, done, of) => { if (what == "Checking") File.Move(victim, victim + ".x"); return true; });
        File.Move(victim + ".x", victim);
        Check(r.Stop != null && r.Stop.Contains("read back") && !r.Written && Bytes(laptop) == before && !Directory.Exists(staged), "grid: a failure after the write puts library and files back");
        r = sync(null);
        Check(r.Stop == null && r.CuesTaken == 1 && r.Questions.Count == 0 && same(0) && (long)Ask(laptop, "select Analysed from djmdContent where ID=?", ids[0]) == 233, "grid: changed on the PC, taken with its cues and its mark " + r.Stop);
        Shift(laptop, theirs, ids[0], 5); before = Bytes(laptop); r = sync(null);
        Check(r.Stop == null && r.LaptopCues.Single() == songs[0].To && Bytes(laptop) == before, "grid: changed on the laptop, kept and told");
        Shift(pc, share, ids[0], 1); Sql(pc, "update djmdCue set InMsec=InMsec-1 where ContentID=?", ids[0]); r = sync(null);
        Check(r.Questions.Count == 1 && r.Questions[0].Grid && r.Questions[0].PcDate.StartsWith("2026-12-29 01") && r.Questions[0].LaptopDate.StartsWith("2026-12-29 05") && Bytes(laptop) == before, "grid: changed on both, asked, nothing changed");
        sync(all(r, false)); r = sync(null);
        Check(r.Questions.Count == 0 && r.LaptopCues.Count == 1 && Bytes(laptop) == before, "grid: \"keep the laptop's\" is kept and not asked again");
        Shift(pc, share, ids[0], 2); r = sync(all(sync(null), true));
        Check(r.Stop == null && r.CuesTaken == 1 && same(0), "grid: \"take the PC's\" takes grid and cues " + r.Stop);

        // A power cut between the library and its files, and one before the library.
        string half = theirs + Ask(laptop, "select AnalysisDataPath from djmdContent where ID=?", ids[1]), wait = staged + Ask(laptop, "select AnalysisDataPath from djmdContent where ID=?", ids[1]);
        before = Bytes(laptop);
        Directory.CreateDirectory(Path.GetDirectoryName(wait)); File.Copy(half, wait); File.WriteAllText(Path.ChangeExtension(wait, ".EXT"), "never written"); File.WriteAllText(half, "the old one");
        r = sync(null);
        Check(r.Stop == null && r.Questions.Count == 0 && Bytes(laptop) == before && !Directory.Exists(staged), "after a power cut the next run finishes the files " + r.Stop);

        // The PC: only played, then rekordbox open, then writing while we read.
        Func<string> sent = () => Library.Md5(File.ReadAllBytes(bundle)) + Library.Md5(File.ReadAllBytes(bundle + ".files")) + File.GetLastWriteTimeUtc(bundle).Ticks;
        string first = sent();
        Sql(pc, "update djmdContent set DJPlayCount=DJPlayCount+1, TrackInfoUpdated='77', updated_at='2027', rb_local_usn=99999");
        File.SetLastWriteTimeUtc(pc + @"\master.db", DateTime.UtcNow);
        r = sync(null);
        Check(e.Stop == null && e.Added == 7 && r.Stop == null && sent() == first && Directory.GetFiles(Path.GetDirectoryName(bundle)).Length == 2, "only played on the PC: the same bundle, to the byte " + e.Stop);
        Shift(pc, share, ids[1], 4);
        using (Db open = new Db(pc + @"\master.db"))
        {
            open.Run("update djmdContent set Title='while open' where ID=?", ids[1]);
            string db0 = pc + @"\master.db", held = Library.Md5Of(db0 + "-wal");
            bool wal = new FileInfo(db0 + "-wal").Length > 0;
            r = sync(null);
            Check(wal && e.Stop == null && r.CuesTaken == 1 && same(1) && Text(bundle).Contains("while open") && Library.Md5Of(db0 + "-wal") == held, "rekordbox open on the PC: read with what it has not folded in yet, and left alone " + e.Stop);
            int copies = 0;
            Library.CopyFile = (from, to) =>
            {
                File.Copy(from, to);
                if (from == db0 && ++copies < 3) { open.Run("update djmdContent set Title=? where ID=?", "try " + copies, ids[2]); open.Run("pragma wal_checkpoint(truncate)"); }
            };
            e = Library.Export(pc, share, songs, bundle, Reading, null);
            Library.CopyFile = File.Copy;
            Check(e.Stop == null && copies == 3 && Text(bundle).Contains("try 2"), "rekordbox writes while we read: read again until whole, tries: " + copies + " " + e.Stop);
        }

        sync(null);
        r = lib.Undo();
        Check(r.Stop == null && r.Removed == 4 && r.LaptopCues.Count == 0 && Whole(laptop) == rows0 && Bytes(theirs) == files0 && !Directory.Exists(laptop + @"\state\old") && !Directory.Exists(staged), "undo: his own grids are back, rows and files " + r.Stop);
        Directory.Delete(share, true);
    }

    // Seven songs in files of our own, and all that must not go wrong with his library.
    static void Safety()
    {
        string pc = PcWithoutLists(), laptop = Laptop(), bundle = Path.Combine(Fresh("bundle"), "songs"), music = Path.Combine(laptop, "music"), share = Fresh("grids"), theirs = laptop + @"\share", state = laptop + @"\state";
        Library lib = On(laptop);
        List<string> ids;
        List<LibrarySong> songs = new List<LibrarySong>();
        using (Db db = new Db(pc + @"\master.db"))
            ids = db.Rows("select ID from djmdContent c where Analysed=105 and ContentLink&3211264=3211264 and KeyID is not null and (select count(*) from djmdCue q where q.ContentID=c.ID)>1 order by +ID")
                .Select(c => (string)c["ID"]).Where(id => Dump(pc, "select Path from contentFile where ContentID=?", id).All(f => File.Exists(Share + f.Substring(5)))).Take(7).ToList();
        Action<string, long> sized = (file, size) => { Directory.CreateDirectory(Path.GetDirectoryName(file)); using (FileStream f = File.Create(file)) f.SetLength(size); };
        foreach (string id in ids)
        {
            int i = songs.Count;
            string to = i == 1 ? "L/a/same.mp3" : i == 2 ? "L/b/same.mp3" : i == 6 ? "L/c/s3.mp3" : "L/s" + i + ".mp3", file = share + @"\music\" + to.Replace('/', '\\');
            int size = i == 1 || i == 2 ? 2000 : i == 6 ? 1003 : 1000 + i;
            sized(file, size); sized(music + "\\" + to.Replace('/', '\\'), size);
            Sql(pc, "update djmdContent set FolderPath=?, FileNameL=?, FileSize=? where ID=?", file.Replace('\\', '/'), Path.GetFileName(file), size, id);
            songs.Add(new LibrarySong { File = file, To = to, Playlist = "L" });
            foreach (string f in Dump(pc, "select Path from contentFile where ContentID=?", id))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(share + f.Substring(5)));
                File.Copy(Share + f.Substring(5), share + f.Substring(5));
            }
        }
        LibrarySong twin = songs[6];       // song 3 in another folder
        songs.RemoveAt(6);
        LibraryResult e = null;
        Dictionary<string, string> roots = new Dictionary<string, string> { { "L", music + @"\L" } };
        Func<IDictionary<string, bool>, LibraryResult> sync = answers =>
        {
            e = Library.Export(pc, share, songs, bundle, Reading, null);
            return lib.Import(bundle, share, roots, answers, null);
        };
        Action<string, string, long> own = (id, file, size) =>
        {
            sized(file, size);
            Sql(laptop, "insert into djmdContent (ID,UUID,FolderPath,FileNameL,FileSize,Title,created_at,updated_at) values (?,?,?,?,?,'own','x','x')", id, id + "45678-aaaa-bbbb-cccc-1234567890ab",
                file.Replace('\\', '/'), Path.GetFileName(file), size);
        };
        Action<string, int> cue = (id, ms) => Sql(pc, "update djmdCue set InMsec=InMsec+? where ContentID=?", ms, id);
        Func<string, string, string> file0 = (id, end) => (string)Ask(pc, "select Path from contentFile where ContentID=? and Path like '%" + end + "'", id);

        // Song 0 lies on the laptop twice, once with a cue of his. Songs 1 and 2 of the PC both fit one entry. The PC was in the cloud once.
        own("810", music + @"\own1\s0.mp3", 1000); own("820", music + @"\own2\s0.mp3", 1000); own("830", music + @"\own1\same.mp3", 2000);
        Sql(laptop, "insert into djmdCue (ID,ContentID,ContentUUID,Kind,InMsec,created_at,updated_at) values ('5','820','x',1,500,'x','x')");
        Sql(pc, "update djmdContent set usn=5, rb_local_synced=1"); Sql(pc, "update djmdCue set usn=6, rb_local_synced=1");
        LibraryResult r = sync(null);
        Check(r.Stop == null && r.Added == 3 && r.Questions.Single().LaptopCues == 1 && r.Questions[0].Song == songs[0].To && CuesAt(laptop, "820") == "1:500", "a song that is there twice: the one with his cues is taken, and asked about " + r.Stop);
        Check(r.Skipped.Single() == songs[2].To + ": looks the same as another song of the PC, which is in rekordbox here already" && CuesAt(laptop, "830") == CuesAt(pc, ids[1]), "two songs of the PC that fit one here: the second is named");
        string before = Bytes(laptop); r = sync(null);
        Check(r.Stop == null && r.Matched.Count == 5 && r.Skipped.Count == 1 && Bytes(laptop) == before, "and it stays so; a PC that was in the cloud once does not block the next sync " + r.Stop);
        songs.Add(twin); r = sync(null);
        Check(r.Stop == null && r.Added == 1 && r.Skipped.Count == 1 && CuesAt(laptop, ids[6]) == CuesAt(pc, ids[6]) && CuesAt(laptop, ids[3]) == CuesAt(pc, ids[3]), "the same file in a second folder comes as its own song " + r.Stop);
        before = Bytes(laptop);
        byte[] packed = File.ReadAllBytes(bundle);
        Check(packed[0] == 0x1f && packed.Length * 4 < Text(bundle).Length, "the bundle is packed: " + packed.Length / 1000 + " KB for " + Text(bundle).Length / 1000);

        // The PC's cues only with their grid, and only on the same file.
        string far = share + file0(ids[3], ".EXT");
        Shift(pc, share, ids[3], 5); File.Move(far, far + ".x"); r = sync(null);
        Check(r.Stop == null && !r.Written && r.Skipped.Contains(songs[3].To + ": its analysis is not whole on the PC, so its new hot cues wait for it") && Bytes(laptop) == before, "cues whose grid is not there yet wait " + r.Stop);
        File.Move(far + ".x", far);
        Sql(laptop, "insert into djmdKey (ID,ScaleName,Seq,created_at,updated_at) values ('999','his',1,'x','x')"); Sql(laptop, "update djmdContent set KeyID='999' where ID=?", ids[3]);
        r = sync(null);
        Check(r.Stop == null && r.CuesTaken == 1 && CuesAt(laptop, ids[3]) == CuesAt(pc, ids[3]) && GridAt(laptop, theirs, ids[3]) == GridAt(pc, share, ids[3])
            && (string)Ask(laptop, "select KeyID from djmdContent where ID=?", ids[3]) == "999", "then both come, and the key he set here stays " + r.Stop);
        string place = (string)Ask(laptop, "select FolderPath from djmdContent where ID=?", ids[4]);
        sized(music + @"\own1\other.mp3", 5000); Sql(laptop, "update djmdContent set FolderPath=? where ID=?", (music + "/own1/other.mp3").Replace('\\', '/'), ids[4]);
        cue(ids[4], 7); before = Bytes(laptop); r = sync(null);
        Check(r.Stop == null && !r.Written && r.Skipped.Contains(songs[4].To + ": here it is another file, so the PC's hot cues and beat grid do not fit it") && Bytes(laptop) == before, "cues for another file are not taken " + r.Stop);
        Sql(laptop, "update djmdContent set FolderPath=? where ID=?", place, ids[4]);

        // What cannot be read or written.
        string bad = share + file0(ids[5], ".DAT"); byte[] good = File.ReadAllBytes(bad);
        Shift(pc, share, ids[5], 3); byte[] moved = File.ReadAllBytes(bad);
        Library.Export(pc, share, songs, bundle, Reading, null); File.WriteAllBytes(bad, good); before = Bytes(laptop);
        r = lib.Import(bundle, share, roots, null, (what, done, of) => what != "Writing");
        Check(r.Skipped.Contains(songs[5].To + ": its analysis has not arrived whole") && !File.Exists(bad) && Bytes(laptop) == before, "a carried file that is not whole is deleted, so that it is fetched again " + r.Stop);
        File.WriteAllBytes(bad, moved);
        songs[5].To = "L/" + new string('x', 240) + ".mp3"; e = Library.Export(pc, share, songs, bundle, Reading, null);
        r = lib.Import(bundle, share, roots, null, (what, done, of) => what != "Writing");
        Check(e.Stop == null && r.Stop == "Stopped. Nothing was changed." && r.Skipped.Contains(songs[5].To + ": its name is too long for Windows in that folder"), "a name that is too long: that song is named, the others go on " + r.Stop);
        songs[5].To = "L/s5.mp3";
        Library.Free = disk => 1000000000;
        r = sync(null);
        Library.Free = disk => new DriveInfo(disk).AvailableFreeSpace;
        Check(r.Stop != null && r.Stop.Contains("MB free") && !r.Written && Bytes(laptop) == before, "too little room for the backup: nothing is written: " + r.Stop);
        using (new FileStream(laptop + @"\masterPlaylists6.xml", FileMode.Open, FileAccess.Read, FileShare.Read)) r = sync(null);
        Check(r.Stop != null && r.Stop.EndsWith("The library is as it was before.") && !r.Written && Bytes(laptop) == before, "the list of playlists cannot be written: the library is not either, and nothing has to go back: " + r.Stop);
        string dat = theirs + Ask(laptop, "select AnalysisDataPath from djmdContent where ID=?", ids[5]), ext = Path.ChangeExtension(dat, ".EXT"), extWas = Library.Md5Of(ext), song = music + @"\L\s5.mp3", rows0 = Whole(laptop);
        FileStream held = null;
        r = lib.Import(bundle, share, roots, null, (what, done, of) =>
        {
            if (what == "Checking") { held = new FileStream(dat, FileMode.Open, FileAccess.Read, FileShare.Read); File.Move(song, song + ".x"); }
            return true;
        });
        held.Dispose(); File.Move(song + ".x", song);
        string told = r.Stop;
        Check(r.Written && r.Stop.Contains("could not be put back") && Whole(laptop) == rows0 && Library.Md5Of(ext) == extWas && Library.Md5Of(dat) != Library.Md5(good), "one file cannot go back: the others do, and it is told: " + r.Stop);
        r = sync(null);
        Check(r.Stop == null && GridAt(laptop, theirs, ids[5]) == GridAt(pc, share, ids[5]) && GridAt(laptop, theirs, ids[3]) == GridAt(pc, share, ids[3]) && CuesAt(laptop, ids[4]) == CuesAt(pc, ids[4]), "and the next sync puts it right " + r.Stop);

        // Undo: what he did here since, and the cloud. A rating counts as his also after the PC's cues came over it.
        Sql(laptop, "update djmdContent set Rating=5, rb_local_usn=rb_local_usn+1000 where ID=?", ids[4]);
        cue(ids[4], 2); r = sync(null);
        bool rated = r.CuesTaken == 1;
        Sql(laptop, "update djmdContent set usn=5 where ID=?", ids[3]); before = Bytes(laptop);
        r = lib.Undo();
        Check(r.Stop != null && r.Stop.Contains("Cloud Library Sync is on") && !r.Written && Bytes(laptop) == before, "undo: refused once the cloud is on: " + r.Stop);
        Sql(laptop, "update djmdContent set usn=null where ID=?", ids[3]);
        byte[] known = File.ReadAllBytes(state + @"\library.txt");
        Sql(laptop, "update djmdProperty set DBID='4712'"); r = lib.Undo();
        Check(r.Stop != null && r.Stop.Contains("another rekordbox library") && !r.Written, "undo: refused in another library");
        Sql(laptop, "update djmdProperty set DBID='4711'"); r = lib.Undo();
        // Song 5: after a way back that failed, what is ours can no longer be told, so it counts as his.
        Check(rated && r.Stop == null && r.Removed == 2 && r.Skipped.SequenceEqual(new[] { "s4.mp3: stays, because you changed it here", "s5.mp3: stays, because you changed it here" }) && (long)Ask(laptop, "select Rating from djmdContent where ID=?", ids[4]) == 5
            && CuesAt(laptop, "820") == "1:500", "undo: a song he rated stays and is named, the others go " + r.Stop + string.Join("; ", r.Skipped));

        // An empty library that still counts as the same one, then a new one.
        foreach (string t in new[] { "djmdContent", "djmdCue", "contentCue", "contentFile", "djmdMixerParam", "djmdSongPlaylist", "djmdPlaylist" }) Sql(laptop, "delete from " + t);
        File.WriteAllBytes(state + @"\library.txt", known);
        before = Bytes(laptop); r = sync(null);
        CueQuestion gone = r.Questions.Single();
        Check(r.Stop == null && !r.Written && gone.Gone == 6 && gone.Song == "all 6 songs from the PC are gone from rekordbox here" && r.Skipped.Count == 0 && Bytes(laptop) == before, "all songs gone at once: asked, nothing done " + r.Stop);
        byte[] unanswered = File.ReadAllBytes(state + @"\library.txt");
        r = sync(new Dictionary<string, bool> { { gone.Id, false } }); LibraryResult next = sync(null);
        Check(r.Added == 1 && next.Questions.Count == 0 && next.Skipped.Count(s => s.EndsWith("so it stays out")) == 7 && !next.Written, "a no leaves them out, and is not asked again; the one that never came does come: " + string.Join("; ", next.Skipped) + next.Stop);
        File.WriteAllBytes(state + @"\library.txt", unanswered);
        r = sync(new Dictionary<string, bool> { { gone.Id, true } });
        Check(r.Stop == null && r.Added + r.Matched.Count == 7 && r.Skipped.Count == 0, "a yes brings them back " + r.Stop + string.Join("; ", r.Skipped));
        foreach (string t in new[] { "djmdContent", "djmdCue", "contentCue", "contentFile", "djmdMixerParam", "djmdSongPlaylist", "djmdPlaylist" }) Sql(laptop, "delete from " + t);
        Sql(laptop, "update djmdProperty set DBID='4712'"); before = Bytes(laptop); r = sync(null);
        Check(r.Stop == "This is a new rekordbox library. Press Sync once to bring your songs into it." && !r.Written && Bytes(laptop) == before, "a new library: nothing by itself, without a press " + r.Stop);
        r = sync(new Dictionary<string, bool>());
        Check(r.Stop == null && r.Added == 7 && r.Questions.Count + r.Skipped.Count == 0, "a press: all songs come, as the first time " + r.Stop + string.Join("; ", r.Skipped));
        string kept = Directory.GetDirectories(state + @"\backups", "* keep").Single();
        Check(told.Contains(kept) && File.Exists(kept + @"\master.db") && Directory.GetDirectories(kept + @"\PIONEER").Length == 1 && Directory.GetDirectories(state + @"\backups").Length == 5,
            "the backup that did not go back is still there after every later write, beside the 3 newest and the oldest");
        Directory.Delete(share, true);
    }

    static string CuesAt(string dir, string song) { return string.Join(" ", Dump(dir, "select Kind || ':' || InMsec K from djmdCue where ContentID=?", song).Select(x => x.Substring(2))); }

    static int Number(byte[] d, int at, int bytes) { int n = 0; for (int i = 0; i < bytes; i++) n = n << 8 | d[at + i]; return n; }

    // ---- seconds and memory

    static void Measure(string what, int count)
    {
        string bundle = Path.Combine(Root, "bundle", "songs"), laptop = Path.Combine(Root, "laptop");
        List<LibrarySong> songs = Folders().Take(count).ToList();
        Dictionary<string, string> roots = songs.Select(s => s.Playlist).Distinct().ToDictionary(p => p, p => laptop + @"\music\" + p);
        Stopwatch t = Stopwatch.StartNew();
        LibraryResult r = null;
        if (what == "change")
        {
            string id = (string)Ask(Path.Combine(Root, "pc"), "select q.ContentID from djmdCue q join djmdContent c on c.ID=q.ContentID where c.FolderPath like '%/Bolly Dance/%' limit 1");
            Shift(Path.Combine(Root, "pc"), Share, id, count);
            Console.WriteLine("changed");
            return;
        }
        if (what == "setup")
        {
            Pc(); Laptop(); Fresh("bundle");
            foreach (string d in roots.Values) Directory.CreateDirectory(d);
            // Right name and size, no sound: the library code never reads the songs.
            foreach (LibrarySong s in songs)
                using (FileStream f = File.Create(Path.Combine(laptop, "music", s.To.Replace('/', '\\')))) f.SetLength(new FileInfo(s.File).Length);
        }
        else if (what == "export") Library.Work(() => r = Library.Export(Path.Combine(Root, "pc"), Share, songs, bundle, Reading, null)).Join();
        else
        {
            string at = ""; double since = 0;
            Library.Work(() => r = On(laptop).Import(bundle, Share, roots, null, (step, done, of) =>
            {
                if (step != at) { if (at != "") Console.WriteLine("      " + at + ": " + (t.Elapsed.TotalSeconds - since).ToString("0.0") + " s"); at = step; since = t.Elapsed.TotalSeconds; }
                return true;
            })).Join();
        }
        Console.WriteLine(what + " " + songs.Count + " songs: " + t.Elapsed.TotalSeconds.ToString("0.0") + " s, peak memory " +
            PeakMegabytes() + " MB" + (r == null ? "" : ", added " + r.Added + ", skipped " + r.Skipped.Count
            + ", playlist places " + (what == "import" ? Ask(laptop, "select count(*) from djmdSongPlaylist") : "") + " " + r.Stop));
        if (r != null) foreach (var g in r.Skipped.GroupBy(s => s.Substring(s.LastIndexOf(": ")))) Console.WriteLine("      " + g.Count() + g.Key);
        if (r != null && r.Stop != null) failures++;
    }

    // ---- the kit

    static void Kit()
    {
        string kit = Fresh("kit"), pc = PcWithoutLists();
        File.Copy(AppDomain.CurrentDomain.BaseDirectory + "e_sqlcipher.dll", kit + @"\e_sqlcipher.dll");
        Dictionary<string, LibrarySong> byPath = Folders().GroupBy(s => s.File.Replace('\\', '/')).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        List<KeyValuePair<long, LibrarySong>> able = new List<KeyValuePair<long, LibrarySong>>();
        using (Db db = new Db(pc + @"\master.db"))
            foreach (var c in db.Rows("select FolderPath, Title, (select count(*) from djmdCue q where q.ContentID=c.ID) Cues from djmdContent c where BPM>0 and KeyID is not null " +
                "and (select count(*) from contentFile f where f.ContentID=c.ID)=5 and exists (select 1 from djmdMixerParam m where m.ContentID=c.ID) order by Title"))
                if (byPath.ContainsKey((string)c["FolderPath"])) able.Add(new KeyValuePair<long, LibrarySong>((long)c["Cues"], byPath[(string)c["FolderPath"]]));
        Pack(kit, pc, able.OrderByDescending(a => a.Key).Take(6).Select(a => a.Value).ToList());
        Directory.Delete(pc, true);
    }

    // The songs' rows and analysis, and of the songs themselves only size and MD5: they lie on the laptop already.
    static void Pack(string kit, string pc, List<LibrarySong> songs)
    {
        songs = songs.Select(s => new LibrarySong { File = s.File, To = s.To, Playlist = "Pregame test" }).ToList();
        LibraryResult r = Library.Export(pc, Share, songs, kit + @"\test.songs", Reading, null);
        Check(r.Stop == null && r.Added == 6 && r.Skipped.Count == 0, "bundle of 6 songs " + r.Stop + string.Join("; ", r.Skipped));
        File.WriteAllLines(kit + @"\songs.txt", songs.Select(s => new FileInfo(s.File).Length + "\t" + Library.Md5Of(s.File) + "\t" + s.To));
        foreach (string f in File.ReadLines(kit + @"\test.songs.files"))
        {
            string to = kit + @"\carried\" + f.Replace('/', '\\');
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            File.Copy(Share + "/" + f, to);
        }
        File.Delete(kit + @"\test.songs.files");
    }

    // The kit's songs in a made-up music folder of the laptop.
    static string[] Arrive(string kit, string music)
    {
        string[] places = File.ReadAllLines(kit + @"\songs.txt").Select(l => Path.Combine(music, l.Split('\t')[2].Replace('/', '\\'))).ToArray();
        foreach (LibrarySong s in Folders())
        {
            string to = Path.Combine(music, s.To.Replace('/', '\\'));
            if (!places.Contains(to)) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(to)); File.Copy(s.File, to, true);
        }
        return places;
    }

    // As on the real laptop: the 6 songs first, as they hold his two laptop-only cues, then all songs. The songs are only read.
    static void Full(string all, string six, string songsAt)
    {
        string laptop = Laptop();
        foreach (string kit in new[] { six, all })
            using (Trial t = new Trial(kit, laptop + @"\none", laptop, laptop + @"\share", songsAt, laptop + @"\state " + Path.GetFileName(kit)) { WindowState = FormWindowState.Normal,
                StartPosition = FormStartPosition.Manual, ShowInTaskbar = false, FormBorderStyle = FormBorderStyle.None, Location = new Point(-5000, 0) })
            {
                t.Show(); t.Size = new Size(1920, 1040); Application.DoEvents();
                Button b = t.Controls[0].Controls.OfType<Button>().Single(x => x.Text == "Start the test");
                b.PerformClick();
                while (!b.Enabled) { Application.DoEvents(); Thread.Sleep(50); }
                Application.DoEvents();
                string said = string.Join("\n", t.Controls[0].Controls.OfType<System.Windows.Forms.Label>().Select(c => c.Text).Where(x => x.StartsWith("Done:") || x.Contains("Nothing was changed")));
                using (Bitmap p = new Bitmap(t.Width, t.Height)) { t.DrawToBitmap(p, new Rectangle(Point.Empty, p.Size)); p.Save(Path.Combine(Root, "full-" + Path.GetFileName(kit) + ".png")); }
                Check(said.StartsWith("Done:") && !said.Contains("Not brought"), said);
            }
        int songs = File.ReadLines(all + @"\songs.txt").Count();
        Check((long)Ask(laptop, "select count(*) from djmdContent") == songs, songs + " songs in the library, none twice");
        Check((long)Ask(laptop, "select count(*) from djmdContent c where exists (select 1 from contentFile f where f.ContentID=c.ID and f.Path like '%.DAT')") == songs, "each with its analysis");
        Check((long)Ask(laptop, "select count(*) from djmdContent where BPM>0") == Library.Lines(all + @"\test.songs").Skip(1).Count(l => !l.Contains("\"BPM\":0,")), "each with a tempo that has one on the PC");
        Dictionary<string, string> mine = Library.CueList(six + @"\test.songs").Where(x => x.Value != "").GroupBy(x => x.Key).ToDictionary(g => g.Key, g => g.First().Value);
        int cued = 0, wrong = 0;
        using (Db db = new Db(laptop + @"\master.db"))
        {
            foreach (var g in Library.CueList(all + @"\test.songs").GroupBy(x => x.Key))      // by title: songs that share one are counted together
            {
                long want = g.Sum(x => x.Value == "" ? 0 : x.Value.Split(',').Length),
                    here = (long)db.Value("select count(*) from djmdCue q join djmdContent c on c.ID=q.ContentID where c.Title=?", g.Key);
                cued += want > 0 ? 1 : 0;
                if (here != want && !mine.ContainsKey(g.Key)) { wrong++; Console.WriteLine("      " + g.Key + ": " + here + " cues, not " + want); }
            }
            foreach (var m in mine) Check((long)db.Value("select count(*) from djmdCue q join djmdContent c on c.ID=q.ContentID where c.Title=?", m.Key) >= m.Value.Split(',').Length, m.Key + ": cues of the 6-song kit are still there: " + m.Value);
            foreach (var l in db.Rows("select p.Name N, count(*) C from djmdSongPlaylist s join djmdPlaylist p on p.ID=s.PlaylistID group by p.ID")) Console.WriteLine("      playlist " + l["N"] + ": " + l["C"]);
        }
        Check(wrong == 0 && cued > 0, "hot cues as on the PC, " + cued + " titles have some");
    }

    // The laptop's library made here, as plain files for it: no program of ours runs there, and nothing is analysed again.
    // from: its master.db and masterPlaylists6.xml. share: its analysis folder, as named there. list: songs-pc-names.txt. state: what
    // earlier rounds brought, so that the next one takes only what is new. The laptop's songs must be found here under its own paths:
    // subst, with files of the right size. Out: Root\made, with only the analysis files that are new there.
    static LibraryResult Made(string from, string share, string list, string state)
    {
        string dir = Fresh("made"), bundle = Root + @"\made.songs", carried = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData) + @"\Pioneer\rekordbox\share";
        foreach (string f in new[] { "master.db", "masterPlaylists6.xml" }) File.Copy(Path.Combine(from, f), Path.Combine(dir, f));
        List<LibrarySong> songs = File.ReadAllLines(list).Select(l => l.Split('\t')[2])
            .Select(p => new LibrarySong { File = Path.Combine(Music, p.Replace('/', '\\')), To = p, Playlist = p.Split('/')[0] }).ToList();
        LibraryResult r = Library.Export(PcNow, carried, songs, bundle, Reading, null);
        foreach (string s in r.Skipped.Where(s => !s.EndsWith("in no linked folder"))) Console.WriteLine("      on the PC: " + s);      // the others are not in the list
        Check(r.Stop == null && r.Added == songs.Count, r.Added + " of " + songs.Count + " songs read from the PC " + r.Stop);
        Library laptop = new Library(dir, dir + @"\share", Path.Combine(Root, state));
        Dictionary<string, string> roots = songs.Select(s => s.Playlist).Distinct().ToDictionary(d => d, d => @"D:\example\Spotify Downloaded Songs\" + d);
        Dictionary<string, bool> answers = new Dictionary<string, bool>();
        r = laptop.Import(bundle, carried, roots, answers, null);
        Console.WriteLine("      new " + r.Added + ", there already " + r.Matched.Count + ", differ " + r.Questions.Count);
        if (r.Stop == null && r.Questions.Count > 0)
        {
            foreach (CueQuestion q in r.Questions)      // his word: as on the PC today. Only hot cues that the PC lacks stay the laptop's.
            {
                answers[q.Id] = q.LaptopCues <= q.PcCues;
                if (q.LaptopCues > 0) Console.WriteLine("      cues on both, " + (answers[q.Id] ? "the PC's taken: " : "the laptop's stay: ") + q.Song + ", laptop " + q.LaptopCues + ", PC " + q.PcCues);
            }
            r = laptop.Import(bundle, carried, roots, answers, null);
        }
        Check(r.Stop == null && r.Questions.Count == 0, "written and read back " + r.Stop);
        foreach (string s in r.Skipped) Console.WriteLine("      not brought: " + s);
        Sql(dir, "update contentFile set rb_local_path=replace(rb_local_path, ?, ?)", dir + @"\share", share);
        Check((long)Ask(dir, "select count(*) from contentFile where rb_local_path like ?", "%library-test%") == 0, "no path of this PC in it");
        string[] files = Directory.Exists(dir + @"\share") ? Directory.GetFiles(dir + @"\share", "*", SearchOption.AllDirectories) : new string[0];
        Console.WriteLine("      analysis files to send: " + files.Length + ", " + files.Sum(f => new FileInfo(f).Length) / 1000000 + " MB");
        return r;
    }
    // Each round starts from what the last one made, as on the laptop: 55 songs, the same again, 5 more, and all 60 as if it had them by itself.
    static void Rounds(string list)
    {
        string laptop = Laptop(), some = Root + @"\some.txt", share = @"C:\Users\someone\share";
        List<string> lines = File.ReadAllLines(list).Where((l, i) => i % 23 == 0).Take(60).ToList();
        foreach (string state in new[] { "rounds", "rounds alone" }) Fresh(state);
        foreach (var round in new[] { new { Take = 55, State = "rounds", New = 55 }, new { Take = 55, State = "rounds", New = 0 },
            new { Take = 60, State = "rounds", New = 5 }, new { Take = 60, State = "rounds alone", New = 0 } })
        {
            File.WriteAllLines(some, lines.Take(round.Take));
            Stopwatch time = Stopwatch.StartNew();
            LibraryResult r = Made(laptop, share, some, round.State);
            Check(r.Added == round.New && r.Matched.Count == round.Take - round.New && r.Skipped.Count == 0
                && (long)Ask(Root + @"\made", "select count(*) from djmdContent") == round.Take, round.Take + " songs, " + round.New + " of them new, " + time.Elapsed.TotalSeconds.ToString("0.0") + " s");
            foreach (string f in new[] { "master.db", "masterPlaylists6.xml" }) File.Copy(Root + @"\made\" + f, laptop + "\\" + f, true);
        }
    }
    // Every file of a folder: name, both times, content.
    static string Files(string dir)
    {
        return string.Join("\n", Directory.GetFiles(dir, "*", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal)
            .Select(f => f + " " + File.GetCreationTimeUtc(f).Ticks + " " + File.GetLastWriteTimeUtc(f).Ticks + " " + Library.Md5Of(f)));
    }

    // The trial's window off the screen, on a pretend laptop.
    static void Picture()
    {
        string kit = Root + @"\kit", laptop = Laptop(), songs = laptop + @"\music", state = laptop + @"\state";
        string[] places = Arrive(kit, songs);
        string twin = places[0], arrived = Files(songs);
        const string Start = "Start the test", Out = "Take the songs out again", Gone = "The test songs are out of rekordbox. The song files are where they were.";
        string pioneer = Path.Combine(Root, "pioneer"), longest = new string('w', 259 - (state + @"\Pioneer folder 2026-12-01 00.00.00.000\Pioneer\").Length);
        Fresh("pioneer"); File.WriteAllText(pioneer + @"\a.xml", "x"); File.SetAttributes(pioneer + @"\a.xml", FileAttributes.ReadOnly);
        File.WriteAllText(pioneer + "\\" + longest, "x");
        Func<string, string, Trial> open = (from, library) =>
        {
            Trial w = new Trial(from, pioneer, library, laptop + @"\share", songs, state) { WindowState = FormWindowState.Normal, StartPosition = FormStartPosition.Manual,
                ShowInTaskbar = false, FormBorderStyle = FormBorderStyle.None, Location = new Point(-5000, 0) };
            w.Show(); w.Size = new Size(1920, 1040); Application.DoEvents();
            return w;
        };
        Func<Trial, string> text = w => string.Join("\n", w.Controls[0].Controls.Cast<Control>().Select(c => c.Text));
        Func<Trial, string, Button> button = (w, name) => w.Controls[0].Controls.OfType<Button>().SingleOrDefault(b => b.Text == name);
        Action<Trial, string> press = (w, name) =>
        {
            Button b = button(w, name);
            b.PerformClick();
            for (int i = 0; i < 1200 && !b.Enabled; i++) { Application.DoEvents(); Thread.Sleep(50); }
            Application.DoEvents();
        };
        Action<Trial, string> shoot = (w, name) => { using (Bitmap b = new Bitmap(w.Width, w.Height)) { w.DrawToBitmap(b, new Rectangle(Point.Empty, b.Size)); b.Save(Path.Combine(Root, name)); } };

        using (Trial t = open(laptop, laptop))
            Check(text(t).StartsWith("Unpack the whole folder first") && button(t, Start) == null && button(t, Out) == null && !Directory.Exists(state), "started without its files: says so and does nothing");
        using (Trial t = open(kit, laptop + @"\none"))
        {
            press(t, Start);
            Check(text(t).Contains("No rekordbox library") && button(t, Start) != null && !File.Exists(state + @"\said.txt"), "no library: says so, and it can be started again");
        }
        string all = songs, bytes = Bytes(laptop);
        foreach (string none in new[] { null, laptop + @"\nowhere" })
        {
            songs = none;
            using (Trial t = open(kit, laptop)) Check(text(t).StartsWith("Start it with the folder") && button(t, Start) == null, none == null ? "no folder given: says how to start it" : "a folder that is not there: the same");
        }
        songs = all;
        byte[] real = File.ReadAllBytes(twin), other = (byte[])real.Clone(); other[other.Length / 2] ^= 1;
        DateTime was = File.GetLastWriteTimeUtc(twin);
        File.WriteAllBytes(twin, other); File.Move(places[1], places[1] + ".away");
        using (Trial t = open(kit, laptop))
        {
            press(t, Start); shoot(t, "trial-6.png");
            string told = text(t).Replace('/', '\\');
            Check(told.Contains("Nothing was changed.") && told.Contains(twin.Substring(songs.Length + 1) + " is not the same file as on the PC") && told.Contains(places[1].Substring(songs.Length + 1) + " is not there")
                && Regex.Matches(told, " is not ").Count == 2, "one byte differs in a song, another song is missing: both named");
        }
        File.WriteAllBytes(twin, real); File.SetLastWriteTimeUtc(twin, was); File.Move(places[1] + ".away", places[1]);
        Check(!Directory.Exists(state) && Bytes(laptop) == bytes && Files(songs) == arrived, "and nothing at all was written");
        // The cues do not read back as written, and the library cannot be put back.
        Sql(laptop, "create trigger spoil after insert on djmdCue begin update djmdCue set InMsec=InMsec+1 where ID=new.ID; end");
        using (FileStream held = new FileStream(laptop + @"\master.db", FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (Trial t = open(kit, laptop))
        {
            press(t, Start); shoot(t, "trial-4.png");
            Check(text(t).StartsWith("Stop: do not open rekordbox") && text(t).Contains("Pioneer folder is in ") && button(t, Out) == null, "library not put back: only that message, with the copy's place");
        }
        using (Trial t = open(kit, laptop)) Check(text(t).StartsWith("Stop: do not open rekordbox") && button(t, Out) == null, "and again after a new start");
        File.WriteAllText(state + @"\said.txt", Trial.Unfinished);
        File.Copy(Directory.GetDirectories(state + @"\backups").Max() + @"\master.db", laptop + @"\master.db", true);      // by hand, as the page tells
        Sql(laptop, "drop trigger spoil");
        using (Trial t = open(kit, laptop))
        {
            bool stuck = text(t).StartsWith("The test was started but did not finish");
            press(t, Out);
            Check(stuck && text(t).Contains(Gone) && !File.Exists(state + @"\said.txt"), "stopped halfway: says so, and the songs can be taken out");
        }

        Directory.CreateDirectory(laptop + @"\own");
        File.Copy(twin, laptop + @"\own\" + Path.GetFileName(twin));
        Sql(laptop, "insert into djmdContent (ID,UUID,FolderPath,FileNameL,FileSize,Title,created_at,updated_at) values ('77','own-77',?,?,?,'own','x','x')",
            (laptop + @"\own\" + Path.GetFileName(twin)).Replace('\\', '/'), Path.GetFileName(twin), new FileInfo(twin).Length);
        Sql(laptop, "insert into djmdCue (ID,ContentID,ContentUUID,Kind,InMsec,created_at,updated_at) values ('5','77','own-77',1,500,'x','x')");
        string before = Whole(laptop), master = Path.Combine(laptop, "master.db");
        string half = state + @"\unfinished";
        Directory.CreateDirectory(half); File.WriteAllText(half + @"\a.xml", "x"); File.SetAttributes(half + @"\a.xml", FileAttributes.ReadOnly);
        using (Trial t = open(kit, laptop))
        {
            shoot(t, "trial-1.png"); press(t, Start); shoot(t, "trial-2.png");
            Check(!Directory.Exists(half) && text(t).Contains("Done:"), "a read-only half copy from a crash does not block the start");
            CheckBox tick = t.Controls[0].Controls.OfType<FlowLayoutPanel>().Single().Controls.OfType<CheckBox>().First();
            tick.Checked = true;
            Library.Blockers = new[] { "rekordbox" };          // Windows hides the programs from this test, which counts as open
            press(t, Out); press(t, Out); shoot(t, "trial-5.png");
            Library.Blockers = new string[0];
            Check(text(t).Contains("rekordbox is open") && text(t).Contains("Done: 6 of 6") && tick.Checked && tick.Parent != null
                && File.ReadAllText(state + @"\said.txt").StartsWith("Done:"), "rekordbox open: the page, his ticks and said.txt stay, with the reason");
            using (Trial again = open(kit, laptop)) Check(text(again).StartsWith("Now look in rekordbox"), "and the page is there after a new start");
            string told = text(t);
            Check(!told.Contains("On this laptop already") && CuesAt(laptop, "77") == "1:500", "a test song he has in another folder too: his stays as it is, and the test song is new");
            string copy = Regex.Match(told, @"Pioneer folder is in (.*\d)\.").Groups[1].Value;
            Check(File.Exists(copy + @"\Pioneer\a.xml") && File.Exists(copy + @"\Pioneer\" + longest) && new FileInfo(copy + @"\library\master.db").Length > 1000000 && !copy.Contains("unfinished"), "the Pioneer folder is copied, with a library outside it, and its place told");
            Check((long)Ask(laptop, "select count(*) from djmdContent") == 7 && (long)Ask(laptop, "select count(*) from djmdSongPlaylist s join djmdPlaylist p on p.ID=s.PlaylistID where p.Name='Pregame test'") == 6,
                "the trial's button puts the songs into the pretend laptop");
            using (Db db = new Db(laptop + @"\master.db"))
                Check(db.Rows("select FolderPath from djmdContent where ID<>'77'").Select(x => ((string)x["FolderPath"]).Replace('/', '\\')).OrderBy(x => x).SequenceEqual(places.OrderBy(x => x)), "and each plays from its own place in the music folder");
            press(t, Out); shoot(t, "trial-3.png");
            Check(Whole(laptop) == before && text(t).Contains(Gone) && button(t, Start) != null && text(t).Contains("You can delete it once rekordbox opens fine"), "all out again, and the library is as before");
        }
        using (Trial t = open(kit, laptop))
        {
            press(t, Start);
            Sql(laptop, "update djmdCue set InMsec=InMsec+1 where ContentID=(select ContentID from djmdCue where ContentID<>'77' limit 1)");
            press(t, Out);
            Check(text(t).Contains("out of rekordbox, but not these: ") && text(t).Contains(": you changed its hot cues. The song files") && (long)Ask(laptop, "select count(*) from djmdContent") == 2, "a song whose cue he changed stays, and is named");
            Check(Files(songs) == arrived, "every song file is where it was: names, times, bytes");
            Sql(laptop, "delete from djmdContent where ID<>'77'");
        }
        // Every song is skipped: other songs have their numbers here.
        foreach (Match m in Regex.Matches(Text(kit + @"\test.songs"), "\"djmdContent\":\\[\\{\"ID\":\"(\\d+)\""))
            Sql(laptop, "insert into djmdContent (ID,UUID,FolderPath,created_at,updated_at) values (?,'other','x','x','x')", m.Groups[1].Value);
        Sql(laptop, "delete from djmdContent where ID='77'");
        using (Trial t = open(kit, laptop))
        {
            press(t, Start);
            bool none = text(t).Contains("Done: 0 of 6");
            press(t, Out);
            Check(none && text(t).Contains(Gone), "nothing of ours in the library: Take out still ends well");
        }
        foreach (bool gone in new[] { false, true })
        {
            laptop = Laptop();
            Arrive(kit, songs);
            string live = "";
            LibraryResult r = On(laptop).Import(kit + @"\test.songs", kit + @"\carried", places.Select(Path.GetDirectoryName).Distinct().ToDictionary(Path.GetFileName), null, (what, done, of) =>
            {
                if (what != "Checking") return true;
                string copy = Directory.GetDirectories(state + @"\backups").Single() + @"\master.db";
                if (gone) File.Delete(copy); else File.WriteAllText(copy, "");
                File.Delete(twin);      // makes the check after the write fail
                live = Bytes(laptop);
                return true;
            });
            Check(live != "" && Bytes(laptop) == live && r.Written && r.Stop.Contains("backup is damaged") && !r.Stop.Contains("copy the files"),
                "backup " + (gone ? "missing" : "emptied") + ": the library is not touched, and told as not put back: " + r.Stop);
        }
        File.SetAttributes(pioneer + @"\a.xml", FileAttributes.Normal);
        Directory.Delete(laptop, true); Directory.Delete(pioneer, true);
    }

    [STAThread]
    static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        LockIn();
        try
        {
            if (args.Length == 1 && args[0] == "later") Later();
            else if (args.Length == 1 && args[0] == "lists") Lists();
            else if (args.Length == 1 && args[0] == "grids") Grids();
            else if (args.Length == 1 && args[0] == "safety") Safety();
            else if (args.Length == 2 && args[0] == "rounds") Rounds(args[1]);
            else if (args.Length == 5) Made(args[1], args[2], args[3], args[4]);
            else if (args.Length == 4) Full(args[1], args[2], args[3]);
            else if (args.Length == 2) Measure(args[0], int.Parse(args[1]));
            else if (args.Length == 1 && args[0] == "kit") Kit();
            else if (args.Length == 1) Picture();
            else Tests();
        }
        catch (Exception e) { Check(false, e.ToString()); }
        Console.WriteLine(failures + " failed");
        return failures;
    }
}
