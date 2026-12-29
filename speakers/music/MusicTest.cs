// Music.cs: the plan and its guards on made-up listings, the links file, then real sends and fetches by rclone with a
// local folder standing in for the cloud, and the laptop names and duplicates of made-up MP3s. All in its own folder beside the exe, deleted at the end. One line per check;
// the exit code is the number of failures. First argument, optional: where rclone.exe is.
// csc /out:MusicTest.exe music\Music.cs music\MusicTest.cs
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using RaveSpeakers;

static class MusicTest
{
    static int failures;
    static readonly DateTime T = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    static void Check(bool ok, string text)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + text);
        if (!ok) failures++;
    }

    static Song S(string path, long size, int time = 0, string hash = null)
    {
        return new Song { Path = path, Size = size, Time = T.AddSeconds(time), Hash = hash };
    }

    static Song[] Many(int n) { return Enumerable.Range(0, n).Select(i => S("s" + i, 100 + i, i * 10)).ToArray(); }

    static string Names(IEnumerable<Song> songs)
    {
        return string.Join("|", songs.Select(s => s.Path).OrderBy(p => p, StringComparer.Ordinal).ToArray());
    }

    static void Plans()
    {
        Changes c = Music.Plan(
            new[] { S("same", 1), S("size", 2), S("time", 3), S("old name", 4, 40, "a"), S("dir/no hash", 5, 50),
                S("other", 6, 60, "b"), S("deleted", 7, 70) },
            new[] { S("same", 1, 1), S("size", 20), S("time", 3, 99), S("new name", 4, 900, "a"), S("else/no hash", 5, 50),
                S("not other", 6, 60, "c"), S("added", 8, 80) });
        Check(Names(c.New) == "added|not other", "new songs");
        Check(Names(c.Changed) == "size|time", "changed by size or time; 1 s apart is the same song");
        Check(Names(c.Moved.Select(m => m.Value)) == "else/no hash|new name" && c.Stop == null,
            "moved: by size and hash, or size and time when a hash is unknown");
        Check(Names(c.Gone) == "deleted|other", "gone, and same size with another hash is not a move");

        c = Music.Plan(new[] { S("ours", 1), S("kept", 2) }, new[] { S("kept", 2) },
            new[] { S("kept", 3, 5), S("ours", 1), S("party.mp3", 9) });
        Check(Names(c.Gone) == "ours" && Names(c.OnlyThere) == "kept|party.mp3" && c.Changed.Count == 0,
            "only on the laptop: added there, or changed there while the PC's stayed the same");
        c = Music.Plan(new[] { S("a", 1) }, new[] { S("a", 2, 9) }, new[] { S("a", 1) });
        Check(Names(c.Changed) == "a", "changed on the PC: the PC wins");

        c = Music.Plan(new[] { S("Set 1/Song.MP3", 1) }, new[] { S("set 1/song.mp3", 1) });
        Check(c.New.Count == 0 && c.Gone.Count == 0 && c.Moved.Count == 1, "capitals only is a rename, not a new song");

        Song[] odd = { S(" lead.mp3", 1), S("trail. ", 2), S(" dots../..x.", 3), S("गाना.mp3", 4), S("Café.mp3", 5),
            S("fire \U0001F525.mp3", 6) };
        c = Music.Plan(new Song[0], odd);
        Check(Names(c.New) == Names(odd), "odd names come through as they are");
        c = Music.Plan(odd, odd);
        Check(c.New.Count + c.Changed.Count + c.Gone.Count + c.Moved.Count + c.OnlyThere.Count == 0, "and match themselves");

        c = Music.Plan(Many(3), new Song[0]);
        Check(c.Stop != null && !c.Ask, "guard: no songs found although there were some");
        Check(Music.Plan(new Song[0], new Song[0]).Stop == null, "nothing before and nothing now is no reason to stop");
        c = Music.Plan(Many(100), Many(89));
        Check(c.Stop != null && c.Ask, "guard: 11 of 100 gone asks");
        Check(Music.Plan(Many(20), Many(10)).Stop == null, "10 gone of 20 does not (not more than 10 songs)");
        Check(Music.Plan(Many(110), Many(99)).Stop == null, "11 gone of 110 does not (not more than 10 %)");
        Check(Music.Plan(Many(100), Many(89).Concat(Many(100).Skip(89).Select(s => S("x/" + s.Path, s.Size,
            (int)(s.Time - T).TotalSeconds)))).Stop == null, "11 renamed songs are not gone");
    }

    static void LinksFile(string root)
    {
        Music m = new Music("", "", "", Path.Combine(root, "links"));
        MusicLink a = new MusicLink { Name = " .गाना Café \U0001F525", Pc = @"E:\example\Songs\Set 1 ", Laptop = @"C:\example\DJ\Set 1\" };
        Check(m.SaveLinks(new[] { a }) == null && m.Links().Count == 1 && m.Links()[0].Name == a.Name
            && m.Links()[0].Pc == a.Pc && m.Links()[0].Laptop == a.Laptop, "links are saved and read back");
        bool refused = new[] { "", "..", "a/b", @"..\x", "a:b", "end." }.All(n =>
            m.SaveLinks(new[] { new MusicLink { Name = n, Pc = a.Pc, Laptop = a.Laptop } }) != null);
        Check(refused && m.Links().Count == 1, "a name that leads elsewhere is refused");
        Check(m.SaveLinks(new[] { a, a }) != null, "two links with one name are refused");
        MusicLink x = new MusicLink { Name = "x", Pc = Path.Combine(root, "unplugged"), Laptop = a.Laptop };
        m.SaveLinks(new[] { x });
        Check(m.Send(x, GoneSongs.Ask, null).Stop.Contains("is not there"), "guard: the PC folder is missing");
    }

    // ---- real runs ----

    static string pc, cloud, laptop, removed;

    static void Put(string dir, string name, string content)
    {
        string f = Path.Combine(dir, name);
        Directory.CreateDirectory(Path.GetDirectoryName(f));
        File.WriteAllText(f, content, Encoding.UTF8);
    }

    // Names and contents of every file, to compare two folders.
    static string Tree(string dir)
    {
        if (!Directory.Exists(dir)) return "";
        return string.Join("\n", Directory.GetFiles(dir, "*", SearchOption.AllDirectories)
            .Select(f => f.Substring(dir.Length + 1) + "=" + new FileInfo(f).Length + ":" + File.ReadAllText(f))
            .OrderBy(x => x, StringComparer.Ordinal).ToArray());
    }

    static string Stamp(string dir)
    {
        return Tree(dir) + string.Join(",", Directory.GetFiles(dir, "*", SearchOption.AllDirectories)
            .Select(f => File.GetLastWriteTimeUtc(f).Ticks.ToString()).ToArray());
    }

    static int Count(string dir, string name)
    {
        return Directory.Exists(dir) ? Directory.GetFiles(dir, name, SearchOption.AllDirectories).Length : 0;
    }

    static void Real(string root, string rclone)
    {
        pc = Path.Combine(root, "pc", "Set 1"); cloud = Path.Combine(root, "cloud");
        laptop = Path.Combine(root, "laptop", "Set 1"); removed = Path.Combine(root, "laptop", "Removed songs");
        string conf = Path.Combine(root, "rclone.conf");
        File.WriteAllText(conf, "");
        Music sender = new Music(rclone, conf, cloud, Path.Combine(root, "pc-state"));
        Music taker = new Music(rclone, conf, cloud, Path.Combine(root, "laptop-state"));
        MusicLink link = new MusicLink { Name = "Set 1", Pc = pc, Laptop = laptop };
        Directory.CreateDirectory(pc);
        sender.SaveLinks(new[] { link });

        string[] odd = { "गाना - तुम ही हो.mp3", "Café déjà.mp3", "fire \U0001F525.mp3", " lead.mp3", ".hidden.mp3",
            "two  .mp3", "a [remix] {1} #2; 100% 'x' & y.mp3", @" .lead folder\in.mp3", "what\uFF1F.mp3" };
        foreach (string n in odd) Put(pc, n, "odd " + n);
        // Windows itself cannot make a name ending in a dot or space; rclone can.
        Put(root, "seed", "trailing");
        using (Process p = Process.Start(new ProcessStartInfo(rclone, "copyto \"" + Path.Combine(root, "seed") +
            "\" \"" + pc + "/Vol./ end. .mp3\" --config \"" + conf + "\"") { UseShellExecute = false }))
            p.WaitForExit();
        for (int i = 0; i < 30; i++) Put(pc, "song " + i + ".mp3", "number " + new string('x', i));

        int done = -1, total = -1, before_end = -1;      // the last call of a good run is forced to "all": look before it
        Func<int, int, bool> count = (d, t) => { before_end = done; done = d; total = t; return true; };
        Func<string> both = () =>
        {
            string before = Stamp(pc);
            Changes s = sender.Send(link, GoneSongs.Ask, null);
            if (s.Stop != null) return "send: " + s.Stop;
            if (Stamp(pc) != before) return "THE PC FOLDER CHANGED";
            return taker.Fetch(link, GoneSongs.Ask, count).Stop;
        };

        string stop = both();
        Check(stop == null && Tree(laptop) == Tree(pc) && Count(laptop, "*") == 40,
            "first run: every song arrives, odd and trailing-dot names too " + stop);
        Check(before_end == 40 && done == 40 && total == 40, "songs are counted as rclone copies them (" + before_end
            + ", then " + done + " of " + total + ")");
        Check(sender.Fetch(link, GoneSongs.Ask, null).Stop != null, "the computer that sends never fetches into it");
        Check(new Music(rclone, conf, cloud, Path.Combine(root, "new-state")).Fetch(
            new MusicLink { Name = "Set 1", Pc = pc, Laptop = pc }, GoneSongs.Ask, null).Stop != null,
            "nor into the PC folder before anything was sent");
        stop = both();
        Check(stop == null && total == 0, "nothing changed: nothing is copied " + stop);

        Put(pc, "song 1.mp3", "a new version of song 1");
        Put(pc, "added.mp3", "added");
        DateTime born = File.GetCreationTimeUtc(Path.Combine(laptop, "song 2.mp3"));
        File.Move(Path.Combine(pc, "song 2.mp3"), Path.Combine(pc, "renamed [two].mp3"));
        Directory.CreateDirectory(Path.Combine(pc, "sub"));
        File.Move(Path.Combine(pc, "song 3.mp3"), Path.Combine(pc, "sub", "song 3.mp3"));
        File.Move(Path.Combine(pc, "song 4.mp3"), Path.Combine(pc, "SONG 4.mp3"));
        File.Delete(Path.Combine(pc, "song 5.mp3"));
        Put(laptop, "from the party.mp3", "only here");
        Put(laptop, "song 6.mp3", "tagged on the laptop");
        stop = both();
        Check(stop == null && total == 2, "one changed, one added: 2 to copy, renames are not copied (" + total + ") " + stop);
        Check(File.ReadAllText(Path.Combine(laptop, "from the party.mp3")) == "only here"
            && File.ReadAllText(Path.Combine(laptop, "song 6.mp3")) == "tagged on the laptop",
            "added or changed on the laptop only: left alone");
        Check(Count(removed, "song 5.mp3") == 1 && Count(removed, "song 1.mp3") == 1 && Count(removed, "*") == 2,
            "the deleted song and the old version are in Removed songs, nothing else");
        Check(Directory.GetFiles(laptop, "*4.mp3").Select(Path.GetFileName).Contains("SONG 4.mp3")
            == false && File.GetCreationTimeUtc(Path.Combine(laptop, "song 2.mp3")) == born
            && File.Exists(Path.Combine(laptop, "song 3.mp3")) && Count(laptop, "renamed*") == 0
            && !Directory.Exists(Path.Combine(laptop, "sub")),
            "renamed, moved and re-capitalised on the PC: the laptop's names stay");

        Put(pc, "song 1.mp3", "a third version of song 1, longer");
        Put(pc, "song 6.mp3", "the PC changed song 6 after all");
        stop = both();
        Check(stop == null && Count(removed, "song 1.mp3") == 2 && Count(removed, "song 6.mp3") == 1 && Count(removed, "*") == 4
            && File.ReadAllText(Path.Combine(laptop, "song 6.mp3")).Contains("after all"),
            "the next run that day has its own folder, the first one stays " + stop);

        // Many gone, from the laptop's own view: send them with Remove, then fetch.
        for (int i = 10; i < 22; i++) File.Delete(Path.Combine(pc, "song " + i + ".mp3"));
        string cloudWas = Tree(cloud), laptopWas = Tree(laptop);
        Changes c = sender.Send(link, GoneSongs.Ask, null);
        Check(c.Ask && c.Gone.Count == 12 && Tree(cloud) == cloudWas, "12 gone: the send asks and changes nothing");
        Check(sender.Send(link, GoneSongs.Remove, null).Stop == null && Count(cloud, "song 15.mp3") == 0, "send, removing");
        c = taker.Fetch(link, GoneSongs.Ask, null);
        Check(c.Ask && Tree(laptop) == laptopWas, "the fetch asks too and changes nothing");
        Put(pc, "after.mp3", "after");
        sender.Send(link, GoneSongs.Ask, null);
        c = taker.Fetch(link, GoneSongs.Keep, null);
        Check(c.Stop == null && Count(laptop, "song 15.mp3") == 1 && Count(laptop, "after.mp3") == 1,
            "Keep them: they stay, the new song still arrives " + c.Stop);
        c = taker.Fetch(link, GoneSongs.Ask, null);
        Check(c.Stop == null && c.Gone.Count == 0 && c.OnlyThere.Count == 13, "and he is not asked again");

        for (int i = 22; i < 30; i++) File.Delete(Path.Combine(pc, "song " + i + ".mp3"));
        foreach (string n in odd.Take(4)) File.Delete(Path.Combine(pc, n));
        string cloudSongs = Tree(Path.Combine(cloud, "Set 1"));
        c = sender.Send(link, GoneSongs.Keep, null);
        Check(c.Stop == null && Tree(Path.Combine(cloud, "Set 1")) == cloudSongs
            && sender.Send(link, GoneSongs.Ask, null).Stop == null,
            "Keep them on the send: the cloud keeps them, once asked " + c.Stop);

        for (int i = 6; i < 10; i++) File.Delete(Path.Combine(pc, "song " + i + ".mp3"));
        c = sender.Send(link, GoneSongs.Ask, null);
        taker.Fetch(link, GoneSongs.Ask, null);
        Check(c.Stop == null && Count(removed, "song 7.mp3") == 1 && Count(laptop, "song 7.mp3") == 0,
            "a few gone need no question");

        Directory.Move(pc, pc + " away");
        Directory.CreateDirectory(pc);
        cloudWas = Tree(cloud); laptopWas = Tree(laptop);
        c = sender.Send(link, GoneSongs.Remove, null);
        Check(c.Stop != null && !c.Ask && Tree(cloud) == cloudWas, "empty PC folder stops even with Remove");
        Directory.Delete(pc);
        Directory.Move(pc + " away", pc);

        Changes second = null;
        sender.Send(link, GoneSongs.Ask, (d, t) =>
        {
            if (second == null) second = sender.Send(link, GoneSongs.Ask, null);
            return true;
        });
        Check(second != null && second.Stop.Contains("already running"), "a second run at the same time is refused");

        // A cut-off fetch: a slow copy, stopped while the big song is half there.
        Put(pc, "big.mp3", new string('b', 8 << 20));
        sender.Send(link, GoneSongs.Ask, null);
        Environment.SetEnvironmentVariable("RCLONE_BWLIMIT", "2M");     // rclone reads its flags from here too
        string arriving = Path.Combine(root, "laptop", "Arriving songs");
        Stopwatch since = new Stopwatch();
        c = taker.Fetch(link, GoneSongs.Ask, (d, t) =>
        {
            if (Count(arriving, "*.music-partial") == 0) return true;
            since.Start();
            return false;
        });
        since.Stop();
        Environment.SetEnvironmentVariable("RCLONE_BWLIMIT", null);
        Check(since.ElapsedMilliseconds < 1000, "Stop during a copy returns in " + since.ElapsedMilliseconds + " ms");
        Check(c.Stop != null && Count(laptop, "big.mp3") == 0 && Count(arriving, "*.music-partial") == 1,
            "cut off: no half song under its real name");
        c = taker.Fetch(link, GoneSongs.Ask, null);
        Check(c.Stop == null && new FileInfo(Path.Combine(laptop, "big.mp3")).Length == new FileInfo(
            Path.Combine(pc, "big.mp3")).Length && !Directory.Exists(arriving), "run again: whole, no leftover " + c.Stop);

        // The program dies in the middle of a copy: rclone must die with it, not finish on its own.
        File.Delete(Path.Combine(laptop, "big.mp3"));
        Environment.SetEnvironmentVariable("RCLONE_BWLIMIT", "2M");
        using (Process child = Process.Start(new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location,
            string.Join(" ", new[] { "child", rclone, conf, cloud, Path.Combine(root, "laptop-state"), pc, laptop }
                .Select(a => "\"" + a + "\"").ToArray())) { UseShellExecute = false }))
        {
            for (int i = 0; i < 100 && Count(arriving, "*.music-partial") == 0; i++) Thread.Sleep(50);
            bool copying = Count(arriving, "*.music-partial") == 1;
            child.Kill();
            Thread.Sleep(6000);                                          // the copy would have ended after 4
            Check(copying && Count(arriving, "big.mp3") == 0, "a crash takes rclone with it, and leaves no half song");
        }
        Environment.SetEnvironmentVariable("RCLONE_BWLIMIT", null);
        c = taker.Fetch(link, GoneSongs.Ask, null);
        Check(c.Stop == null && Count(laptop, "big.mp3") == 1 && !Directory.Exists(arriving), "and the next run is fine");

        // A song another program holds open on the laptop.
        Put(pc, "big.mp3", "now small");
        sender.Send(link, GoneSongs.Ask, null);
        using (new FileStream(Path.Combine(laptop, "big.mp3"), FileMode.Open, FileAccess.Read, FileShare.Read))
            c = taker.Fetch(link, GoneSongs.Ask, null);
        Check(c.Stop != null && new FileInfo(Path.Combine(laptop, "big.mp3")).Length > 100, "open song: says so, old one stays");
        c = taker.Fetch(link, GoneSongs.Ask, null);
        Check(c.Stop == null && File.ReadAllText(Path.Combine(laptop, "big.mp3")).Contains("now small"), "closed: it arrives");

        Check(new Music(Path.Combine(root, "no.exe"), conf, cloud, Path.Combine(root, "pc-state")).Send(link, GoneSongs.Ask, null)
            .Stop.Contains("could not be started"), "rclone missing gives a sentence");
    }

    // A fetch killed in the middle, then the next one: no song may ever be missing from the music folder.
    static void Cut(string root, string rclone)
    {
        root = Path.Combine(root, "cut");
        string from = Path.Combine(root, "pc", "S"), to = Path.Combine(root, "laptop", "S");
        string up = Path.Combine(root, "cloud"), conf = Path.Combine(root, "rclone.conf"), got = Path.Combine(root, "laptop-state");
        string arriving = Path.Combine(root, "laptop", "Arriving songs", "S"), gone = Path.Combine(root, "laptop", "Removed songs");
        for (int i = 0; i < 8; i++) Put(from, i + ".mp3", "old " + i);
        File.WriteAllText(conf, "");
        Music sender = new Music(rclone, conf, up, Path.Combine(root, "pc-state")), taker = new Music(rclone, conf, up, got);
        MusicLink link = new MusicLink { Name = "S", Pc = from, Laptop = to };
        sender.SaveLinks(new[] { link });
        sender.Send(link, GoneSongs.Ask, null);
        taker.Fetch(link, GoneSongs.Ask, null);
        for (int i = 0; i < 8; i++) Put(from, i + ".mp3", "new " + i + new string('.', 1 << 20));
        sender.Send(link, GoneSongs.Ask, null);

        Environment.SetEnvironmentVariable("RCLONE_BWLIMIT", "2M");
        using (Process child = Process.Start(new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location,
            string.Join(" ", new[] { "child", rclone, conf, up, got, from, to, "S" }.Select(a => "\"" + a + "\"").ToArray()))
            { UseShellExecute = false }))
        {
            for (int i = 0; i < 200 && Count(arriving, "*.mp3") < 2; i++) Thread.Sleep(50);
            child.Kill();
            child.WaitForExit();
        }
        Environment.SetEnvironmentVariable("RCLONE_BWLIMIT", null);
        Thread.Sleep(500);
        int left = Enumerable.Range(0, 8).Count(i => File.Exists(Path.Combine(to, i + ".mp3")));
        Check(left == 8 && Count(arriving, "*.mp3") >= 2, "killed in the middle: all 8 songs are still there (" + left + ")");

        // As after a power cut: a song that arrived, of the right size and date, but holding zeros.
        string broken = Path.Combine(arriving, "7.mp3");
        FileInfo real = new FileInfo(Path.Combine(up, "S", "7.mp3"));
        Directory.CreateDirectory(arriving);
        File.WriteAllBytes(broken, new byte[real.Length]);
        File.SetLastWriteTimeUtc(broken, real.LastWriteTimeUtc);
        Put(arriving, "left over.music-partial", "half");
        Changes c = taker.Fetch(link, GoneSongs.Ask, null);
        Check(c.Stop == null && Tree(to) == Tree(from) && !Directory.Exists(arriving) && Count(gone, "*.mp3") == 8,
            "run again: all new, the 8 old in Removed songs, a broken and a half file not used " + c.Stop);
    }

    // What is kept for undo: nothing goes until he says yes to the number he saw.
    static void Leftovers(string root, string rclone)
    {
        root = Path.Combine(root, "left");
        string from = Path.Combine(root, "pc", "S"), to = Path.Combine(root, "laptop", "S");
        string up = Path.Combine(root, "cloud"), conf = Path.Combine(root, "rclone.conf"), gone = Path.Combine(root, "laptop", "Removed songs");
        for (int i = 0; i < 3; i++) Put(from, i + ".mp3", "first " + i);
        for (int i = 0; i < 8; i++) Put(from, "slip " + i + ".mp3", "slip " + i);
        File.WriteAllText(conf, "");
        Music sender = new Music(rclone, conf, up, Path.Combine(root, "pc-state"));
        Music taker = new Music(rclone, conf, up, Path.Combine(root, "laptop-state"));
        MusicLink link = new MusicLink { Name = "S", Pc = from, Laptop = to };
        sender.SaveLinks(new[] { link });
        taker.SaveLinks(new[] { link });
        Action send = () => sender.Send(link, GoneSongs.Ask, null);
        Func<Changes> fetch = () => taker.Fetch(link, GoneSongs.Ask, null);
        Func<string, bool> saved = what => Directory.GetFiles(gone, "*", SearchOption.AllDirectories)
            .Any(f => File.ReadAllText(f).Contains(what));
        send(); fetch();

        for (int i = 0; i < 8; i++) File.Delete(Path.Combine(from, "slip " + i + ".mp3"));
        send(); fetch();
        Changes c = fetch();
        Check(c.Stop == null && Count(gone, "slip *") == 8, "pressed twice, the 8 songs are still in Removed songs " + c.Stop);

        // A song held open: the replacement fails, twice.
        Put(from, "2.mp3", "second 2, longer"); send();
        string two = Path.Combine(to, "2.mp3"), sets = string.Join("|", Directory.GetDirectories(gone, "*", SearchOption.AllDirectories));
        int n, files = Count(gone, "*");
        long bytes = taker.Kept(out n);
        using (new FileStream(two, FileMode.Open, FileAccess.Read, FileShare.Read)) { fetch(); c = fetch(); }
        Check(c.Stop != null && Count(gone, "*") == files && string.Join("|", Directory.GetDirectories(gone, "*", SearchOption.AllDirectories)) == sets
            && taker.Kept(out n) == bytes && File.ReadAllText(two).Contains("first 2"),
            "a replacement that fails twice leaves the old song, and nothing else " + c.Stop);
        c = fetch();
        Check(c.Stop == null && c.Note == null && Count(gone, "2.mp3") == 1 && File.ReadAllText(two).Contains("second 2"),
            "closed: it arrives, and a song as we brought it is not called his own " + c.Stop + c.Note);

        Put(from, "1.mp3", "second 1, longer"); send(); fetch();
        // A run that was cut, after he changed a song on the laptop that the sets already hold.
        Put(to, "1.mp3", "his own change to song 1");
        Put(from, "1.mp3", "third 1, longer still"); send();
        string arriving = Path.Combine(root, "laptop", "Arriving songs", "S");
        Put(arriving, "left.music-partial", "half");
        Put(arriving, "0.mp3", "left by an earlier cut run");
        Put(arriving, "his.txt", "his, put there");
        string[] before = Tree(gone).Split('\n');
        c = fetch();
        Check(c.Stop == null && before.All(Tree(gone).Split('\n').Contains) && saved("first 1") && saved("his own change"),
            "a cut run after older sets: they stay as they were, his change is saved too " + c.Stop);
        Check(c.Note != null && c.Note.Contains("1.mp3"), "a song he changed is his now, and named " + c.Note);
        Check(!File.Exists(Path.Combine(arriving, "0.mp3")) && File.Exists(Path.Combine(arriving, "his.txt")),
            "a leftover under a name we know is cleared from Arriving songs, his file there stays");

        Put(to, "new.mp3", "recorded by him");
        Put(from, "new.mp3", "a PC song with that name"); send();
        c = fetch();
        Check(c.Stop == null && c.Note != null && c.Note.Contains("new.mp3") && saved("recorded by him"),
            "his own song with a new PC song's name is set aside, and named " + c.Note);

        // The cloud list comes back empty and the list of what was brought is lost.
        File.Delete(Path.Combine(root, "laptop-state", "S.got"));
        Directory.Delete(Path.Combine(up, "S"), true);
        string had = Tree(to), kept = Tree(gone);
        c = fetch();
        Check(Tree(to) == had && Tree(gone) == kept, "an empty cloud list with a lost list: nothing is touched " + c.Stop);

        Put(Path.GetDirectoryName(Directory.GetFiles(gone, "slip 0.mp3", SearchOption.AllDirectories)[0]), "mine.mp3", "his, put there");
        int all = Count(gone, "*") - 3;       // not the file he put there, his own song, or the one he changed
        taker.SaveLinks(new[] { new MusicLink { Name = "Renamed", Pc = from, Laptop = Path.Combine(root, "elsewhere", "S") } });
        bytes = taker.Kept(out n);
        Check(n == all && bytes > 0, "the size and the number are known, also after the link changed: " + n + " songs, " + bytes);
        kept = Tree(gone);
        Check(taker.DropKept(bytes + 1) != null && Tree(gone) == kept, "a number he did not see deletes nothing");
        string why = taker.DropKept(bytes);
        Check(why == null && Count(gone, "*") == 3 && Count(gone, "mine.mp3") == 1 && saved("recorded by him") && saved("his own change")
            && taker.Kept(out n) == 0 && n == 0,
            "with his yes the songs as we brought them go; what is his stays " + why);

        // A laptop folder that is a junction to another disk: said so, and his song is not moved out.
        string far = Path.Combine(Path.GetTempPath(), "music-test-" + Guid.NewGuid().ToString("N")), j = Path.Combine(root, "j");
        if (Path.GetPathRoot(far) == Path.GetPathRoot(root)) { Console.WriteLine("skip  another disk: the temp folder is on this one"); return; }
        Put(far, "new.mp3", "his song on the other disk");
        try
        {
            using (Process p = Process.Start(new ProcessStartInfo("cmd.exe", "/c mklink /J \"" + j + "\" \"" + far + "\"")
                { UseShellExecute = false, RedirectStandardOutput = true }))
                p.WaitForExit();
            send();
            c = new Music(rclone, conf, up, Path.Combine(root, "j-state")).Fetch(
                new MusicLink { Name = "S", Pc = from, Laptop = j }, GoneSongs.Ask, null);
            Check(c.Stop != null && c.Stop.Contains("another disk") && File.ReadAllText(Path.Combine(far, "new.mp3")).Contains("his song"),
                "a junction to another disk: said so, his song stays " + c.Stop);
        }
        finally
        {
            if (Directory.Exists(j)) Directory.Delete(j);       // the junction only
            Directory.Delete(far, true);
        }
    }

    // ---- the faults a review found ----

    static void Faults(string root, string rclone)
    {
        root = Path.Combine(root, "faults");
        string from = Path.Combine(root, "pc", "L"), up = Path.Combine(root, "cloud"), state = Path.Combine(root, "state");
        string conf = Path.Combine(root, "rclone.conf"), list = Path.Combine(state, "songs.txt");
        Mp3(Path.Combine(from, "kept.mp3"), "Kept", "A", "k");
        Mp3(Path.Combine(from, "locked.mp3"), "Locked", "B", "l");
        File.WriteAllText(conf, "");
        Music m = new Music(rclone, conf, up, state);
        MusicLink link = new MusicLink { Name = "L", Pc = from, Laptop = Path.Combine(root, "laptop", "L") };
        string two = Path.Combine(root, "laptop", "Two");
        Check(m.SaveLinks(new[] { link, new MusicLink { Name = "M", Pc = from, Laptop = link.Laptop + "\\" } }) != null
            && m.SaveLinks(new[] { new MusicLink { Name = "M", Pc = from, Laptop = two },
                new MusicLink { Name = "N", Pc = from, Laptop = Path.Combine(two, "in") } }) != null && m.Links().Count == 0,
            "two links sharing a laptop folder are refused");
        m.SaveLinks(new[] { link });

        // A read-only song.
        string locked = Path.Combine(from, "locked.mp3");
        File.SetAttributes(locked, FileAttributes.ReadOnly | FileAttributes.Archive);
        FileAttributes was = File.GetAttributes(locked);
        string stamp = Convert.ToBase64String(File.ReadAllBytes(locked)) + File.GetLastWriteTimeUtc(locked).Ticks
            + File.GetCreationTimeUtc(locked).Ticks;
        Changes a = m.Send(link, GoneSongs.Ask, null), b = m.Send(link, GoneSongs.Ask, null);
        bool same = File.GetAttributes(locked) == was && stamp == Convert.ToBase64String(File.ReadAllBytes(locked))
            + File.GetLastWriteTimeUtc(locked).Ticks + File.GetCreationTimeUtc(locked).Ticks;
        string away = Path.Combine(root, "locked.mp3");
        File.Move(locked, away);
        Changes d = m.Send(link, GoneSongs.Ask, null);
        Check(a.Stop == null && b.Stop == null && d.Stop == null && same && File.GetAttributes(away) == was
            && !File.Exists(Path.Combine(state, "upload", "L", "locked.mp3")),
            "a read-only song is sent again and again, taken out, and left as it was " + b.Stop + d.Stop);
        File.SetAttributes(away, FileAttributes.Normal);

        // A song of his own dropped into the upload folder.
        string mine = Path.Combine(state, "upload", "L", "mine.mp3");
        File.WriteAllText(mine, "his only copy");
        a = m.Send(link, GoneSongs.Ask, null);
        Check(a.Stop != null && a.Stop.Contains("mine.mp3") && File.Exists(mine) && !File.Exists(Path.Combine(up, "L", "mine.mp3")),
            "a file we did not put there is left, and said " + a.Stop);
        File.Delete(mine);

        // A damaged list of names: the cloud's copy takes its place, unless that would name a carried song anew.
        string inCloud = Path.Combine(up, "songs.txt"), full = File.ReadAllText(inCloud);
        File.WriteAllBytes(list, new byte[500]);
        Catalog cat = m.Prepare(null);
        Check(cat.Stop == null && cat.Tracks.Any(t => t.To == "L/kept.mp3"), "a damaged list: the cloud's copy is used " + cat.Stop);
        File.WriteAllLines(inCloud, File.ReadAllLines(inCloud).Where(l => !l.Contains("L/kept.mp3")).ToArray());
        File.WriteAllBytes(list, new byte[500]);
        cat = m.Prepare(null);
        Check(cat.Stop != null && cat.Stop.Contains("damaged") && File.ReadAllBytes(list).All(x => x == 0),
            "a cloud copy without a carried name is not taken: it stops " + cat.Stop);
        File.Delete(inCloud);
        File.Delete(list);
        cat = m.Prepare(null);
        Check(cat.Stop != null && cat.Stop.Contains(list) && cat.Stop.Contains(".sent") && !File.Exists(list),
            "list lost and none in the cloud after a send: it stops, and says which file and what to do");
        File.WriteAllBytes(inCloud, new byte[500]);
        foreach (string sent in Directory.GetFiles(state, "*.sent")) File.Delete(sent);      // what the sentence says
        cat = m.Prepare(null);
        Check(cat.Stop == null && File.Exists(list), "doing that works, also with a damaged copy in the cloud " + cat.Stop);
        File.Delete(list);
        File.WriteAllText(inCloud, full);

        // Broken characters, and two names that differ only in Unicode form.
        Mp3(Path.Combine(from, "bom.mp3"), "\uFFFEOdd", "C", "o");
        cat = m.Prepare(null);
        Check(cat.Stop == null && cat.Tracks.Any(t => t.File == "bom.mp3"), "a tag with a broken character " + cat.Stop);
        cat = m.Prepare((done, total) => { throw new InvalidOperationException("surprise"); });
        Check(cat.Stop != null && cat.Stop.Contains("surprise"), "any other fault on the worker is a sentence, not a crash");
        Mp3(Path.Combine(from, "Tun\u00e9.mp3"), "N1", "D", "n1");
        Mp3(Path.Combine(from, "Tune\u0301.mp3"), "N2", "E", "n2");
        a = m.Send(link, GoneSongs.Ask, null);
        Check(a.Stop == null && Directory.GetFiles(Path.Combine(up, "L"), "Tun*").Select(Path.GetFileName)
            .Select(x => x.Normalize(NormalizationForm.FormC)).Distinct().Count() == 2,
            "two names that look alike both travel, one with a number " + a.Stop);

        // Too long for Windows: a short state folder, so that only the laptop side is too long here.
        string deep = Path.Combine(root, new string('d', 100)), name = new string('n', 260 - deep.Length + 5);
        Music got = new Music(rclone, conf, up, Path.Combine(root, "got"));
        Mp3(Path.Combine(from, name + ".mp3"), "Long", "F", "long");
        m.Send(link, GoneSongs.Ask, null);
        Put(deep, "kept.mp3", "his own song under that name");
        MusicLink low = new MusicLink { Name = "L", Pc = from, Laptop = deep };
        Changes f = got.Fetch(low, GoneSongs.Ask, null), again = got.Fetch(low, GoneSongs.Ask, null);
        Check(f.Stop == null && f.Note.Contains(name) && f.Note.Contains("same name: kept.mp3.")
            && File.ReadAllText(Path.Combine(deep, "kept.mp3")).Length > 40,
            "too long on the laptop: a note, not a stop, beside the other note " + f.Stop + " " + f.Note);
        Check(again.Stop == null && again.Note != null && again.Note.Contains(name), "and tried and named again the next time " + again.Note);

        // Too long only in the upload folder, which lies deeper than the song.
        Music far = new Music(rclone, conf, Path.Combine(root, "cloud2"), Path.Combine(root, new string('s', 90)));
        File.Delete(Path.Combine(from, name + ".mp3"));
        string wide = new string('w', 260 - Path.Combine(root, new string('s', 90), "upload", "L").Length);
        Mp3(Path.Combine(from, wide + ".mp3"), "Wide", "G", "wide");
        MusicLink next = new MusicLink { Name = "M", Pc = Path.Combine(root, "pc", "M"), Laptop = Path.Combine(root, "laptop", "M") };
        Mp3(Path.Combine(next.Pc, "next.mp3"), "Next", "H", "next");
        far.SaveLinks(new[] { link, next });
        a = null;
        foreach (MusicLink l in new[] { link, next })       // as the window does: on to the next unless this one stopped
        {
            Changes one = far.Send(l, GoneSongs.Ask, null);
            a = a ?? one;
            if (one.Stop != null) break;
        }
        Check(a.Stop == null && a.Note.Contains(wide) && File.Exists(Path.Combine(root, "cloud2", "L", "kept.mp3"))
            && File.Exists(Path.Combine(root, "cloud2", "M", "next.mp3")),
            "too long to send: a note, and the next folder still travels " + a.Stop + " " + a.Note);
        File.Delete(Path.Combine(from, wide + ".mp3"));

        // The song's own path is too long: .NET cannot even open it, rclone can write it.
        string huge = from + "\\" + new string('h', 262 - from.Length) + ".mp3";
        Rclone(rclone, conf, "copyto", conf, huge);
        cat = m.Prepare(null);
        Check(cat.Stop != null && cat.Stop.Contains("hhhhhhhh"), "a song with too long a path is named " + cat.Stop);
        Rclone(rclone, conf, "deletefile", huge);
    }

    static void Rclone(string rclone, string conf, params string[] args)
    {
        using (Process p = Process.Start(new ProcessStartInfo(rclone, string.Join(" ",
            args.Concat(new[] { "--config", conf }).Select(a => "\"" + a + "\"").ToArray())) { UseShellExecute = false }))
            p.WaitForExit();
    }

    // ---- names and duplicates ----

    // A made-up MP3: an ID3v2.3 or 2.4 tag with title and artist, the sound, and maybe an ID3v1 tag at the end.
    static void Mp3(string file, string title, string artist, string sound, int version = 3, bool old = false)
    {
        List<byte> frames = new List<byte>(), all = new List<byte>(Encoding.ASCII.GetBytes("ID3"));
        foreach (string[] f in new[] { new[] { "TIT2", title }, new[] { "TPE1", artist } })
        {
            byte[] text = version == 4 ? Encoding.UTF8.GetBytes(f[1])
                : new byte[] { 0xFF, 0xFE }.Concat(Encoding.Unicode.GetBytes(f[1])).ToArray();
            frames.AddRange(Encoding.ASCII.GetBytes(f[0]));
            frames.AddRange(new byte[] { 0, 0, 0, (byte)(text.Length + 1), 0, 0, (byte)(version == 4 ? 3 : 1) });
            frames.AddRange(text);
        }
        if (old) frames.AddRange(new byte[40]);                        // another tag size, same sound
        all.AddRange(new byte[] { (byte)version, 0, 0, 0, 0, (byte)(frames.Count >> 7), (byte)(frames.Count & 127) });
        all.AddRange(frames);
        all.AddRange(Encoding.ASCII.GetBytes("sound " + sound + new string('.', 200)));
        if (old) all.AddRange(Encoding.ASCII.GetBytes("TAG" + new string('o', 125)));
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        File.WriteAllBytes(file, all.ToArray());
    }

    static string Files(string dir)
    {
        return Directory.Exists(dir) ? string.Join("|", Directory.GetFiles(dir, "*", SearchOption.AllDirectories)
            .Select(f => f.Substring(dir.Length + 1)).OrderBy(x => x, StringComparer.Ordinal).ToArray()) : "";
    }

    // What Auto uses: keeping gone songs for now, what rekordbox needs besides the songs, and who holds a file.
    static void Unattended(string root, string rclone)
    {
        root = Path.Combine(root, "unattended");
        string pc = Path.Combine(root, "pc"), up = Path.Combine(root, "cloud"), conf = Path.Combine(root, "rclone.conf");
        string laptop = Path.Combine(root, "laptop");
        Directory.CreateDirectory(root);
        File.WriteAllText(conf, "");
        Music sender = new Music(rclone, conf, up, Path.Combine(root, "pc-state"));
        Music taker = new Music(rclone, conf, up, Path.Combine(root, "laptop-state"));
        MusicLink link = new MusicLink { Name = "S", Pc = pc, Laptop = laptop };
        for (int i = 0; i < 3; i++) Put(pc, i + ".mp3", "song " + i);
        sender.SaveLinks(new[] { link });
        sender.Send(link, GoneSongs.Ask, null);
        taker.Fetch(link, GoneSongs.Ask, null);
        File.Delete(Path.Combine(pc, "2.mp3"));
        Changes c = sender.Send(link, GoneSongs.Later, null), t = taker.Fetch(link, GoneSongs.Later, null);
        Check(c.Stop == null && t.Stop == null && c.Gone.Count == 1 && File.Exists(Path.Combine(up, "S", "2.mp3"))
            && File.Exists(Path.Combine(laptop, "2.mp3")), "Later: a song gone from the PC stays on both sides " + c.Stop + t.Stop);
        c = sender.Send(link, GoneSongs.Ask, null);
        Check(c.Gone.Count == 1 && !File.Exists(Path.Combine(up, "S", "2.mp3")), "and the next press sees it as gone, as ever");

        string share = Path.Combine(root, "share"), box = Path.Combine(root, "box"), far = Path.Combine(root, "far-box");
        string list = Path.Combine(root, "list");
        Directory.CreateDirectory(box); Directory.CreateDirectory(far);
        List<string> names = Enumerable.Range(0, 250).Select(i => "PIONEER/USBANLZ/" + i % 9 + "/a b" + i + ".DAT").ToList();
        foreach (string n in names) Put(share, n, "analysis of " + n);
        Put(root, "outside", "not to be taken");
        File.WriteAllLines(list, names.Concat(new[] { "../outside", "missing.DAT" }).ToArray());
        int many = Music.Many; long most = Music.PackBytes;
        Music.PackBytes = 5000;
        string stop = sender.SendFiles(share, list, box, null);
        string cloud = Path.Combine(up, ".rekordbox");
        int packs = Directory.GetFiles(cloud, "pack-*").Length;
        Check(stop == null && packs > 1 && !Directory.Exists(Path.Combine(cloud, "share")) && !File.Exists(Path.Combine(root, "pc-state", "pack.tmp")),
            "many files at once travel in a few packs (" + packs + ") " + stop);
        stop = taker.TakeFiles(far, null);
        Check(stop == null && Tree(Path.Combine(far, "share")) == Tree(share) && names.All(n =>
            File.GetLastWriteTimeUtc(Path.Combine(far, "share", n)) == File.GetLastWriteTimeUtc(Path.Combine(share, n))),
            "and arrive as they were, with their times; nothing outside is read " + stop);
        DateTime sent = File.GetLastWriteTimeUtc(Path.Combine(cloud, "files.txt"));
        Thread.Sleep(1100);
        Check(sender.SendFiles(share, list, box, null) == null && File.GetLastWriteTimeUtc(Path.Combine(cloud, "files.txt")) == sent,
            "nothing changed: nothing goes up");
        string half = Path.Combine(root, @"pc-state\pack.tmp.1a2b.partial");      // rclone's own, of a killed download
        string[] cut = { half, Path.Combine(root, @"pc-state\pack.tmp"), Path.Combine(root, @"pc-state\files.tmp"), Path.Combine(root, @"laptop-state\pack.tmp") };
        foreach (string file in cut) File.WriteAllText(file, "half a pack");
        sender.SendFiles(share, list, box, null);
        taker.TakeFiles(far, null);
        Check(!cut.Any(File.Exists), "what a cut off run left of its packs is gone at the next one");
        stop = sender.SendFiles(share, list, box, (d, of) => { File.WriteAllText(half, "half a pack"); return false; });
        Check(stop == "Stopped. Press Sync again to finish." && !File.Exists(half), "stopped in the middle: the half file is gone at once " + stop);
        Put(share, names[7], "a new beat grid");
        stop = sender.SendFiles(share, list, box, null);
        Check(stop == null && Directory.GetFiles(cloud, "pack-*").Length == packs
            && File.ReadAllText(Path.Combine(cloud, "share", names[7])) == "a new beat grid", "one changed file goes by itself " + stop);
        stop = taker.TakeFiles(far, null);
        Check(stop == null && File.ReadAllText(Path.Combine(far, "share", names[7])) == "a new beat grid", "and is fetched " + stop);
        Directory.Delete(cloud, true);
        Put(share, names[8], "another one");
        stop = sender.SendFiles(share, list, box, null);
        Check(stop == null && Directory.GetFiles(cloud, "pack-*").Length > 1, "the cloud emptied: all of it goes again " + stop);
        Music.Many = many; Music.PackBytes = most;

        // By itself it asks nothing when nothing changed; a press looks whether Drive still has it all.
        Directory.Delete(cloud, true);
        sender.Unattended = true;
        stop = sender.SendFiles(share, list, box, null);
        bool quiet = stop == null && !Directory.Exists(cloud);
        sender.Unattended = false;
        Put(box, "auto.txt", "what Auto told the laptop");
        stop = sender.SendFiles(share, list, box, null);
        Check(!File.Exists(Path.Combine(box, "auto.txt")), "the cloud emptied: Auto tells the laptop anew after a press");
        Check(quiet && stop == null && Directory.GetFiles(cloud, "pack-*").Length == 1 && File.Exists(Path.Combine(cloud, "files.txt")),
            "the cloud emptied, nothing changed here: by itself it does not look, a press looks and sends all of it " + stop);

        // By itself a fetch never replaces a song changed here, nor one it never brought: both are named, until a press.
        Put(pc, "0.mp3", "song 0 from the PC, again");
        Put(pc, "1.mp3", "song 1 from the PC, once again");      // another size than his
        Put(pc, "3.mp3", "the PC's song 3");
        Put(laptop, "1.mp3", "song 1, with his own tags");
        Put(laptop, "3.mp3", "his own song 3");
        sender.Send(link, GoneSongs.Later, null);
        t = taker.Fetch(link, GoneSongs.Later, null);
        Changes again = taker.Fetch(link, GoneSongs.Later, null);
        Check(t.Stop == null && File.ReadAllText(Path.Combine(laptop, "0.mp3")).EndsWith("again")
            && File.ReadAllText(Path.Combine(laptop, "1.mp3")) == "song 1, with his own tags" && File.ReadAllText(Path.Combine(laptop, "3.mp3")) == "his own song 3"
            && t.Note != null && t.Note.Contains("1.mp3") && t.Note.Contains("3.mp3") && again.Note == t.Note,
            "by itself: a song changed on the laptop is not replaced, the others come " + t.Stop + t.Note);
        t = taker.Fetch(link, GoneSongs.Ask, null);
        Check(t.Stop == null && File.ReadAllText(Path.Combine(laptop, "1.mp3")).EndsWith("again") && t.Note.StartsWith("Moved to Removed songs"),
            "a press brings the PC's, and sets his aside " + t.Stop + t.Note);

        // Cut off downloads with no sound in them are like no other file: two are not one song.
        string cut2 = Path.Combine(root, "cut");
        Directory.CreateDirectory(cut2);
        File.WriteAllBytes(Path.Combine(cut2, "one.mp3"), Encoding.ASCII.GetBytes("ID3\u0003\0\0\0\u007f\u007f\u007f cover art that never ended"));
        File.WriteAllBytes(Path.Combine(cut2, "two.mp3"), new byte[5000]);
        Music third = new Music(rclone, conf, Path.Combine(root, "cut-cloud"), Path.Combine(root, "cut-state"));
        third.SaveLinks(new[] { new MusicLink { Name = "C", Pc = cut2, Laptop = Path.Combine(root, "cut-laptop") } });
        Catalog heard = third.Prepare(null);
        Check(heard.Stop == null && heard.Tracks.Select(x => x.Audio).Distinct().Count() == 2 && !heard.Pairs.Any(p => p.SameAudio),
            "two files with nothing to hear are not the same song " + heard.Stop);
        File.Move(Path.Combine(cut2, "one.mp3"), Path.Combine(cut2, "three.mp3"));
        heard = third.Prepare(null);
        string named = string.Join(" ", heard.Tracks.Where(x => x.Here).Select(x => x.To).OrderBy(x => x, StringComparer.Ordinal).ToArray());
        Check(heard.Stop == null && named == "C/three.mp3 C/two.mp3", "nor is one of them, moved, taken for a renamed song: " + named);

        string held = Path.Combine(root, "held");
        Put(root, "held", "x");
        bool free = !Music.Held(held);
        using (new FileStream(held, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            Check(free && Music.Held(held), "a file another has open is held, also one opened to share");
    }

    static void Library(string root, string rclone)
    {
        root = Path.Combine(root, "library");
        string liked = Path.Combine(root, "pc", "Liked"), bolly = Path.Combine(root, "pc", "Bolly");
        string up = Path.Combine(root, "cloud"), state = Path.Combine(root, "state");
        string conf = Path.Combine(root, "rclone.conf");
        Mp3(Path.Combine(liked, "Aa_spotdown.org.mp3"), "Aa", "X, Y", "1");
        Mp3(Path.Combine(liked, "Dup_spotdown.org.mp3"), "Dup", "A", "2");
        Mp3(Path.Combine(bolly, "Dup (1)_spotdown.org.mp3"), "DUP", "a", "2", 3, true);
        Mp3(Path.Combine(liked, "Halo_spotdown.org.mp3"), "Halo", "F", "3");
        Mp3(Path.Combine(bolly, "1_Halo_spotdown.org.mp3"), "1_Halo", "F", "3");
        Mp3(Path.Combine(liked, "Chhaliya_spotdown.org.mp3"), "Chhaliya", "A/B", "4");
        Mp3(Path.Combine(bolly, "Chhaliya old.mp3"), "Chhaliya", "B, A", "5", 4);
        Mp3(Path.Combine(liked, "clash_spotdown.org.mp3"), "One", "P", "6");
        Mp3(Path.Combine(liked, "clash.mp3"), "Two", "Q", "7");
        File.WriteAllText(Path.Combine(liked, "cover.jpg"), "not a song");
        File.WriteAllText(conf, "");
        Music m = new Music(rclone, conf, up, state);
        MusicLink a = new MusicLink { Name = "Liked", Pc = liked, Laptop = Path.Combine(root, "laptop", "Liked") };
        MusicLink b = new MusicLink { Name = "Bolly", Pc = bolly, Laptop = Path.Combine(root, "laptop", "Bolly") };
        m.SaveLinks(new[] { a, b });

        string before = Stamp(Path.Combine(root, "pc"));
        List<string> said = new List<string>();
        // Stop at the third song, not at the n-th call: how often a run asks depends on how fast rclone is.
        Catalog cat = m.Prepare((d, t) => { said.Add(m.Reading); return m.Reading != "Reading 3 of 9"; });
        Check(cat.Stop != null && !File.Exists(Path.Combine(state, "songs.txt"))
            && File.ReadAllLines(Path.Combine(state, "heard.txt")).Length > 0, "Stop while reading keeps what was read");
        Check(said.Contains("Reading 1 of 9") && m.Reading == "", "the first read says how far it is: " + string.Join("|", said.ToArray()));
        cat = m.Prepare(null);
        Func<Catalog, string> names = k => string.Join("|", k.Tracks.Where(t => t.Here).Select(t => t.To).Distinct()
            .OrderBy(x => x, StringComparer.Ordinal).ToArray());
        const string All = "Bolly/1_Halo.mp3|Bolly/Chhaliya old.mp3|Liked/Aa.mp3|Liked/Chhaliya.mp3|Liked/Dup.mp3|"
            + "Liked/Halo.mp3|Liked/clash (2).mp3|Liked/clash.mp3";
        Check(cat.Stop == null && names(cat) == All, "laptop names: the downloader's tag off, a clash gets a number "
            + cat.Stop + names(cat));
        Check(string.Join("+", cat.Tracks.Where(t => t.To == "Liked/Dup.mp3").Select(t => t.Link).ToArray()) == "Liked+Bolly",
            "same sound, title and artist: one file, in both playlists");
        Check(cat.Pairs.Count == 2 && cat.Pairs.Any(x => x.SameAudio && x.First + x.Second == "Liked/Halo.mp3Bolly/1_Halo.mp3")
            && cat.Pairs.Any(x => !x.SameAudio && x.First + x.Second == "Liked/Chhaliya.mp3Bolly/Chhaliya old.mp3"),
            "shown as pairs: same sound with another title, and same title with other sound");
        List<FileStream> held = Directory.GetFiles(Path.Combine(root, "pc"), "*.mp3", SearchOption.AllDirectories)
            .Select(f => new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.None)).ToList();
        Catalog again = m.Prepare(null);
        Check(again.Stop == null && names(again) == All, "the second time no song is read again " + again.Stop);
        foreach (FileStream f in held) f.Dispose();
        string songs = Path.Combine(state, "songs.txt");
        File.SetLastWriteTimeUtc(songs, T);
        m.Prepare(null);
        Check(File.GetLastWriteTimeUtc(songs) == T, "a list with nothing new in it is not written again, so it does not travel again");

        Changes c = m.Send(a, GoneSongs.Ask, null), c2 = m.Send(b, GoneSongs.Ask, null);
        Check(c.Stop == null && c2.Stop == null && Files(Path.Combine(up, "Liked"))
            == @"Aa.mp3|Chhaliya.mp3|Dup.mp3|Halo.mp3|clash (2).mp3|clash.mp3"
            && Files(Path.Combine(up, "Bolly")) == "1_Halo.mp3|Chhaliya old.mp3" && File.Exists(Path.Combine(up, "songs.txt")),
            "the songs go up under those names, with the list " + c.Stop + c2.Stop);
        Check(Stamp(Path.Combine(root, "pc")) == before, "his folders are only read");

        string staged = Path.Combine(state, "upload", "Liked", "Aa.mp3"), aa = Path.Combine(liked, "Aa_spotdown.org.mp3");
        File.AppendAllText(aa, "written in place");
        Check(File.ReadAllText(staged).EndsWith("written in place"), "what travels is a second name of the song, not a copy");
        File.Delete(aa);                                             // as an editor that replaces the file does
        Mp3(aa, "Aa", "X, Y", "1 saved again");
        c = m.Send(a, GoneSongs.Ask, null);
        Check(c.Stop == null && File.ReadAllText(Path.Combine(up, "Liked", "Aa.mp3")).Contains("saved again"),
            "a song saved as a new file is linked and sent again, same name " + c.Stop);

        File.Move(aa, Path.Combine(liked, "Zz renamed.mp3"));
        File.Delete(Path.Combine(liked, "Dup_spotdown.org.mp3"));
        Mp3(Path.Combine(bolly, "Aa again.mp3"), "Aa", "X, Y", "1 saved again");
        cat = m.Prepare(null);
        c = m.Send(a, GoneSongs.Ask, null);
        Check(names(cat) == All && c.Gone.Count == 0 && c.Moved.Count == 0 && c.New.Count == 0,
            "renamed, or left only in the other folder, or copied: the laptop sees no change " + names(cat));
        Check(string.Join("+", cat.Tracks.Where(t => t.Here && t.To == "Liked/Dup.mp3").Select(t => t.Link).ToArray()) == "Bolly",
            "and the playlists follow the folders");

        string halo = Path.Combine(liked, "Halo_spotdown.org.mp3"), kept = Path.Combine(root, "halo");
        File.Move(halo, kept);
        m.Prepare(null);
        File.Move(kept, Path.Combine(liked, "Halo back.mp3"));
        Check(names(m.Prepare(null)) == All, "a song that left and came back has its old name");
        File.Delete(Path.Combine(liked, "clash.mp3"));
        Mp3(Path.Combine(liked, "clash.mp3"), "Three", "R", "8");
        Mp3(Path.Combine(bolly, "clash.mp3"), "Four", "S", "9");
        cat = m.Prepare(null);
        Check(cat.Tracks.Single(t => t.File == "clash.mp3" && t.Link == "Liked" && t.Here).To == "Liked/clash.mp3"
            && cat.Tracks.Single(t => t.File == "clash.mp3" && t.Link == "Bolly").To == "Bolly/clash.mp3",
            "new sound in the same file keeps the name");

        string list = Path.Combine(state, "songs.txt");
        File.WriteAllText(list, File.ReadAllText(list).Replace("Liked/Halo.mp3", "Liked/as named long ago.mp3"));
        Check(names(m.Prepare(null)).Contains("Liked/as named long ago.mp3"), "a name once given stays, whatever the rules say");
        File.Delete(list);
        cat = m.Prepare(null);
        Check(names(cat).Contains("Liked/Aa.mp3") && names(cat).Contains("Liked/clash (2).mp3"),
            "list lost on the PC: the names come back from the cloud " + names(cat));

        // NTFS stops at 1023 extra names per file, which fails the link as an exFAT disk would.
        string many = Path.Combine(root, "many"), seventh = Path.Combine(liked, "clash_spotdown.org.mp3");
        Directory.CreateDirectory(many);
        File.Delete(Path.Combine(state, "upload", "Liked", "clash (2).mp3"));
        for (int i = 0; i < 1100 && CreateHardLink(Path.Combine(many, i.ToString()), seventh, IntPtr.Zero); i++) { }
        c = m.Send(a, GoneSongs.Ask, null);
        string copy = Path.Combine(state, "upload", "Liked", "clash (2).mp3");
        string sent = Path.Combine(up, "Liked", "clash (2).mp3");
        Check(c.Stop == null && File.ReadAllText(sent).Contains("sound 6") && !File.Exists(copy),
            "where a second name cannot be made, a copy travels, and does not stay " + c.Stop);

        Music other = new Music(rclone, conf, up, Path.Combine(root, "other"));
        other.SaveLinks(new[] { a });
        Put(Path.Combine(root, "other", "upload"), "mine.mp3", "not ours");
        Check(other.Send(a, GoneSongs.Ask, null).Stop.Contains("something else")
            && File.Exists(Path.Combine(root, "other", "upload", "mine.mp3")), "a folder that is not ours is not cleared");
        Check(m.Send(new MusicLink { Name = "New", Pc = liked, Laptop = a.Laptop }, GoneSongs.Ask, null).Stop.Contains("first"),
            "a link must be saved before it is sent");
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern bool CreateHardLink(string link, string existing, IntPtr security);

    static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "child")     // the program the crash test kills
        {
            new Music(args[1], args[2], args[3], args[4]).Fetch(
                new MusicLink { Name = args.Length > 7 ? args[7] : "Set 1", Pc = args[5], Laptop = args[6] }, GoneSongs.Ask, null);
            return 0;
        }
        Console.OutputEncoding = Encoding.UTF8;
        string root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "music-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            Plans();
            LinksFile(root);
            string rclone = args.Length > 0 ? args[0] : new[] { @"C:\temp\pregame-tests\music\folders\rclone" }
                .Concat(Environment.GetEnvironmentVariable("PATH").Split(';'))
                .Select(d => d.Trim('"') + @"\rclone.exe").FirstOrDefault(File.Exists);
            if (rclone == null) Console.WriteLine("skip  Send and Fetch: rclone.exe is not on this PC");
            else { Real(root, rclone); Library(root, rclone); Unattended(root, rclone); Cut(root, rclone); Leftovers(root, rclone); Faults(root, rclone); }
        }
        catch (Exception e) { Check(false, e.ToString()); }
        // rclone's trailing-dot names are stored as other characters, so a plain delete removes them.
        Directory.Delete(root, true);
        Console.WriteLine(failures + " failed");
        return failures;
    }
}
