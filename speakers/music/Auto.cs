// Auto: while it is switched on, what he changes on the PC reaches the laptop by itself. The PC notices a change, waits until it
// is quiet, and sends only what differs; auto.txt, a few sums of all of it, goes last. The laptop looks at that one file every
// 30 s and puts what is new into rekordbox once rekordbox has been closed for a minute. It never brings the first playlists,
// never removes a song, never replaces one he changed here and never answers a question: those wait for a press. No window in
// here: Says is the one line for the Music page. A press while rekordbox is open leaves folder\asked.txt: the writing, first
// time too, is then done here.
// Needs Music.cs, Drive.cs, Library.cs, Prefs.cs and DjStart.cs.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace RaveSpeakers
{
    sealed class Auto : IDisposable
    {
        [Flags] enum What { Nothing = 0, Songs = 1, Library = 2, Settings = 4, All = 7 }
        const int Tick = 2, Quiet = 10, Longest = 60, Look = 30, Slowest = 900, Gone = 60;      // seconds

        public volatile string Says = "";            // what waits for him, or ""
        public Action<string> Log = line => { };     // why it is not getting through
        public Func<string> Waiting = () => null;    // gives a closed rekordbox the analysis he picked. Null, or why not

        internal Func<string> Running = () => Library.Running();      // the test has its own of these two
        internal Func<string, string, IDictionary<string, string>, LibraryResult> Import;
        internal Action<Action> Write = job => job();                // round every change of rekordbox's files: MusicWork tells of it meanwhile

        static int pressing;                         // the Music page's own jobs under way

        readonly Drive drive;
        readonly string up, root, folder, appData, box, ours, settingsFolder, flag;
        readonly Func<bool> laptop;
        readonly Music music;
        readonly DjStart dj;
        readonly ManualResetEvent stop = new ManualResetEvent(false);
        readonly List<FileSystemWatcher> watchers = new List<FileSystemWatcher>();
        string library, share, watched, seen, boxSeen;
        // The parts of Says: the PC's two (left: on the laptop, what it waits for), the laptop's lines that wait for a press, and a
        // fault that lasts. picked: why the analysis he picked did not go in.
        string gone = "", left = "", kept = "", picked = "", fault = "";
        What events, dirty;                          // events: from the watchers' threads, under the lock
        DateTime changed, songsAt, since, next, pressed;
        int failures, refused;                       // refused: looks in a row where something new could not be written
        bool open;                                   // rekordbox was seen, and has not been gone a minute (on the laptop only)
        bool here, gaveWay;                          // at a running job's last look; a job was told to stop
        DateTime shut;                               // the end of that minute; MaxValue: seen by a job, not yet timed
        DateTime asked;                              // when a running job may ask for it again
        Thread thread;

        // As MusicWork has them. dj-undo.json, which tells that DJ start is on, lies in the folder above folder.
        public Auto(Drive drive, string cloud, string folder, string appData, Func<bool> laptop)
        {
            this.drive = drive; this.folder = folder; this.appData = appData; this.laptop = laptop;
            root = cloud.TrimEnd('/');
            up = root + "/.rekordbox";
            box = Path.Combine(folder, "rekordbox");
            ours = Path.Combine(folder, "library");
            settingsFolder = Path.Combine(folder, "settings");
            flag = Path.Combine(folder, "auto.on");
            music = new Music(drive.Rclone, drive.Config, cloud, folder) { Unattended = true };
            dj = new DjStart(Path.GetDirectoryName(folder));
            // Answers, though none, only when he pressed: without them a new rekordbox library is refused.
            Import = (bundle, carried, roots) => new Library(library, share, ours).Import(bundle, carried, roots,
                File.Exists(Asked) ? new Dictionary<string, bool>() : null, (what, d, of) => Allowed());
        }

        public bool On
        {
            get { return File.Exists(flag); }
            set
            {
                Directory.CreateDirectory(folder);
                if (value) File.WriteAllText(flag, "");
                else File.Delete(flag);
            }
        }

        // Once, at the app's start. It does nothing while switched off.
        public void Start()
        {
            thread = new Thread(() => { while (!stop.WaitOne(Tick * 1000)) Step(DateTime.UtcNow); })
                { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "auto" };
            thread.Start();
        }

        public void Dispose()
        {
            stop.Set();
            if (thread != null) thread.Join(10000);
            Unwatch();
        }

        // Every job of the Music page goes through here, so that the two never work at once. One under way here gives way.
        internal static void ByHand(Action job)
        {
            Interlocked.Increment(ref pressing);
            try { lock (Music.Gate) job(); }
            finally { Interlocked.Decrement(ref pressing); }
        }

        // One look around. Whatever goes wrong: quiet, and again later, each time longer.
        internal void Step(DateTime now)
        {
            gaveWay = false;
            try
            {
                // Signed out: forget what is thought to be up in Drive, for the next account has none of it.
                if (!File.Exists(drive.Config) && Directory.Exists(box))
                    foreach (string file in new[] { "files.txt", "auto.txt" }) File.Delete(Path.Combine(box, file));
                if (!On) { Unwatch(); return; }
                if (pressing > 0) { failures = 0; next = DateTime.MinValue; return; }
                // He synced by hand: what waited for him has been seen to.
                DateTime byHand = File.GetLastWriteTimeUtc(Path.Combine(folder, "laptop.txt"));
                if (byHand != pressed)
                {
                    pressed = byHand; gone = left = picked = fault = ""; State(); Say();
                    // A press that left the writing for later was one with rekordbox open: its minute is still to come.
                    if (laptop() && File.Exists(Asked)) { open = true; shut = DateTime.MaxValue; }
                }
                if (now < next && !open) return;
                if (laptop()) Laptop(now);
                else Pc(now);
            }
            catch (Exception e)
            {
                if (gaveWay) return;      // to rekordbox, DJ start or the Music page: no failure
                failures++;
                next = now.AddSeconds(Math.Min(Look << Math.Min(failures - 1, 5), Slowest));
                Log("auto: " + e.Message);
                if (failures >= 4) { fault = e.Message; Say(); }      // one that lasts must reach him
            }
        }

        string Asked { get { return Path.Combine(folder, "asked.txt"); } }

        // ---- what an import did, for a press too ----

        internal const string DoNotOpen = "Do not open rekordbox now";
        volatile string did;

        // playlists.txt: what the last import did here, or "". The window looks at it all the time, so it is read only once.
        internal string Did
        {
            get
            {
                if (did == null)
                {
                    string file = Path.Combine(folder, "playlists.txt");
                    try { did = File.Exists(file) ? File.ReadAllText(file) : ""; }
                    catch (IOException) { return ""; }
                }
                return did;
            }
            set { File.WriteAllText(Path.Combine(folder, "playlists.txt"), did = value); }
        }

        // before: what the same sync had brought already. Gives back all of it.
        internal string Brought(LibraryResult r, string before)
        {
            before += (r.Added > 0 ? r.Added.ToString("N0", CultureInfo.InvariantCulture) + (r.Added == 1 ? " song" : " songs") + " came into rekordbox, with playlists and hot cues. " : "")
                + (r.CuesTaken > 0 ? r.CuesTaken + (r.CuesTaken == 1 ? " song" : " songs") + " took the PC's hot cues or beat grid. " : "")
                + (r.Added + r.CuesTaken == 0 && r.Backup != null ? "The playlists were updated. " : "");
            if (!r.Questions.Exists(q => q.Gone > 0)) Did = (before.Length > 0 ? before.TrimEnd() : "rekordbox has the songs and playlists from your PC.") + Few(" Not the same as on your PC: ", r.Skipped);
            return before;
        }

        // The library could not be put back: the sentence, or null when it is whole. Kept, for he may close the app before he has read it. And
        // never again by itself: the next backup would be of this. Ask it inside Write: DJ start opens rekordbox once that ends.
        internal string Broken(LibraryResult r)
        {
            if (r.Stop == null || !r.Written) return null;
            On = false;
            File.Delete(Asked);
            return Did = DoNotOpen + ". " + r.Stop;
        }

        internal static string Few(string before, List<string> all)
        {
            return all.Count == 0 ? "" : before + string.Join("; ", all.Take(3)) + (all.Count > 3 ? "; and " + (all.Count - 3) + " more." : ".");
        }

        void Say() { Says = string.Join(" ", new[] { gone, left, kept, picked, fault }.Where(x => x != "").ToArray()); }

        void Pick()
        {
            string why;
            lock (Music.Gate) why = Waiting();
            if (why != null) { picked = why; Say(); }      // it holds nothing else back
        }

        // It got through.
        void Well() { failures = 0; fault = ""; Say(); }

        // Asked all the way through a job: opening rekordbox on the laptop ends a fetch too.
        bool Allowed()
        {
            if (DateTime.UtcNow >= asked)
            {
                asked = DateTime.UtcNow.AddSeconds(Tick);
                here = laptop() && Running() == "rekordbox";
                if (here) { open = true; shut = DateTime.MaxValue; }
            }
            bool may = !here && pressing == 0 && !stop.WaitOne(0) && !dj.IsOn && On;
            if (!may) gaveWay = true;
            return may;
        }
        void Go() { if (!Allowed()) throw new OperationCanceledException(); }
        bool Go(int done, int of) { return Allowed(); }

        // Signed in, and he has synced once by hand here: the first time is his.
        bool Ready { get { return drive.SignedIn && File.Exists(Path.Combine(folder, "laptop.txt")); } }

        // ---- PC ----

        void Pc(DateTime now)
        {
            if (!dj.IsOn) Pick();
            Library.Find(appData, out library, out share);
            Watch();
            string stamp = Stamp(Path.Combine(library, "master.db"), Path.Combine(library, "master.db-wal")), inBox = BoxStamp();
            What came;
            lock (watchers) { came = events; events = What.Nothing; }
            // The box too: a sync by hand writes it without telling auto.txt, which is all the laptop looks at.
            if (stamp != seen || inBox != boxSeen) { came |= What.Library; seen = stamp; boxSeen = inBox; }
            if (came != What.Nothing)
            {
                if (dirty == What.Nothing) since = now;
                dirty |= came;
                changed = now;
                if ((came & What.Songs) != 0) songsAt = now;
            }
            // Quiet for some seconds; but something that never stops being written must not hold everything back.
            if (dirty == What.Nothing || (now - changed).TotalSeconds < Quiet && (now - since).TotalSeconds < Longest) return;
            if (dj.IsOn || !Ready) return;
            // Only songs are still waited for: one that is half downloaded must not travel.
            What go = (now - songsAt).TotalSeconds < Quiet ? dirty & ~What.Songs : dirty;
            if (go != What.Nothing) lock (Music.Gate)
                try { Send(go); }
                finally { boxSeen = BoxStamp(); }      // what we wrote ourselves is not news
            dirty &= ~go; since = now;
            Well();
        }

        // What has arrived in Drive of each link. songs.txt will not do: it names a song before the song is up.
        string[] Sent() { return music.Links().Select(l => Path.Combine(folder, l.Name + ".sent")).ToArray(); }

        string BoxStamp()
        {
            return Stamp(new[] { Path.Combine(box, "library.songs"), Path.Combine(box, "settings.json") }.Concat(Sent()).ToArray());
        }

        static string Stamp(params string[] files)
        {
            return string.Join("|", files.Select(n => new FileInfo(n)).Select(f => f.Exists ? f.Length + " " + f.LastWriteTimeUtc.Ticks : ""));
        }

        void Send(What what)
        {
            string bundle = Path.Combine(box, "library.songs"), settings = Path.Combine(box, "settings.json"),
                sent = Path.Combine(box, "auto.txt");
            Directory.CreateDirectory(box);
            if ((what & What.Songs) != 0)
            {
                List<string> lost = new List<string>();
                foreach (MusicLink l in music.Links())
                {
                    Changes c = music.Send(l, GoneSongs.Later, Go);
                    Stopped(c.Stop);
                    if (c.Gone.Count > 0) lost.Add(c.Gone.Count + " in " + l.Name);
                }
                gone = lost.Count == 0 ? "" : "Songs left your PC folders (" + string.Join(", ", lost) + "). Press Sync to keep or remove them.";
            }
            if ((what & (What.Songs | What.Library)) != 0 && File.Exists(Path.Combine(library, "master.db")))
            {
                Catalog c = music.Prepare(Go);
                Stopped(c.Stop);
                Dictionary<string, string> at = music.Links().ToDictionary(l => l.Name, l => l.Pc);
                List<LibrarySong> songs = c.Tracks.Where(t => t.Here)
                    .Select(t => new LibrarySong { File = Path.Combine(at[t.Link], t.File.Replace('/', '\\')), To = t.To, Playlist = t.Link }).ToList();
                LibraryResult r = Music.Quietly(() => Library.Export(library, share, songs, bundle, Path.Combine(ours, "reading"), (w, d, of) => Allowed()));
                Stopped(r.Stop);
                // As the Music page tells them apart: a song without analysis is sent all the same.
                List<string> not = r.Skipped.Where(x => !x.EndsWith(": in no linked folder")).ToList();
                int bare = not.RemoveAll(x => x.EndsWith(": not analysed on the PC yet"));
                left = (bare == 0 ? "" : "Not analysed on your PC yet: " + bare + ". ")
                    + (not.Count == 0 ? "" : "Not sent for rekordbox: " + not.Count + ". Press Sync to see which.");
                Stopped(music.SendFiles(share, bundle + ".files", box, Go));
            }
            Say();
            string why = null;      // settings that cannot be read hold nothing else back
            if ((what & What.Settings) != 0)
            {
                why = Prefs.Export(Path.Combine(appData, "Pioneer", "rekordbox6"), settings).Stop;
                if (why == Prefs.NoRekordbox) why = null;
            }
            // The same sums as last time: nothing new, and nothing goes up.
            string[] parts = { bundle, settings, Path.Combine(box, "files.txt") };
            // While songs still wait, .sent can name one that a cut run did not bring up: then what the laptop knows already stays.
            string songsUp = (dirty & ~what & What.Songs) == 0 ? "songs " + string.Join(" ", Sent().Select(Sum).ToArray())
                : File.Exists(sent) ? File.ReadAllLines(sent)[0] : "songs ";
            string text = string.Join("\n", new[] { songsUp }
                .Concat(music.Links().Select(l => "folder " + l.Name))
                .Concat(parts.Select(p => Path.GetFileName(p) + " " + Sum(p))).ToArray());
            if (!File.Exists(sent) || File.ReadAllText(sent) != text)
            {
                foreach (string file in new[] { bundle, settings })
                    if (File.Exists(file)) Cloud("copyto \"" + file + "\" \"" + up + "/" + Path.GetFileName(file) + "\" --checksum", null);
                string next = Path.Combine(folder, "auto.tmp");
                File.WriteAllText(next, text);
                Cloud("copyto \"" + next + "\" \"" + up + "/auto.txt\"", null);
                File.Delete(sent);
                File.Move(next, sent);
            }
            Stopped(why);
        }

        // ---- laptop ----

        void Laptop(DateTime now)
        {
            if (dj.IsOn) return;
            string running = Running();
            // Nothing while rekordbox is open, nor for a minute after: a crash in a set must not make us write. Asked every tick.
            if (running == "rekordbox" || shut == DateTime.MaxValue) { open = true; shut = now.AddSeconds(Gone); }
            if (open && now < shut) return;
            open = false;
            next = now.AddSeconds(Look);
            Pick();
            Library.Find(appData, out library, out share);
            if (!Ready) return;
            // Fetched all the same, but not written while rekordbox's helper runs or anything has the library open.
            lock (Music.Gate) Take(running == null && !Music.Held(Path.Combine(library, "master.db")));
            Well();
        }

        // auto-laptop.txt: what is done, and the lines that wait for him ("say ..."), under the time of his last press. So a
        // question found at night is still there in the morning, also after a restart.
        Dictionary<string, string> State()
        {
            string file = Path.Combine(folder, "auto-laptop.txt");
            Dictionary<string, string> state = !File.Exists(file) ? new Dictionary<string, string>()
                : File.ReadAllLines(file).Select(l => l.Split('\t')).Where(a => a.Length == 2).ToDictionary(a => a[0], a => a[1]);
            string press = pressed.Ticks.ToString(), was;
            if (!state.TryGetValue("press", out was) || was != press)
            {
                foreach (string key in state.Keys.Where(k => k.StartsWith("say ")).ToList()) state.Remove(key);
                state["press"] = press;
            }
            kept = Lines(state);
            return state;
        }

        static string Lines(Dictionary<string, string> state)
        {
            return string.Join(" ", state.Where(p => p.Key.StartsWith("say ")).Select(p => p.Value).ToArray());
        }

        static string Plain(string text) { return text.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' '); }

        void Take(bool free)
        {
            string bundle = Path.Combine(box, "library.songs"), settings = Path.Combine(box, "settings.json"),
                sums = Path.Combine(box, "auto.txt"), mine = Path.Combine(ours, "library.txt"), done = Path.Combine(folder, "laptop.txt");
            Directory.CreateDirectory(box);
            Dictionary<string, string> state = State();
            Func<string, string> was = key => { string v; return state.TryGetValue(key, out v) ? v : ""; };
            Action save = () => File.WriteAllLines(Path.Combine(folder, "auto-laptop.txt"), state.Select(p => p.Key + "\t" + p.Value).ToArray());
            Action<string, string> tell = (about, line) => { state["say " + about] = Plain(line); save(); kept = Lines(state); Say(); };

            bool wanted = File.Exists(Asked);      // he pressed with rekordbox open: the page fetched, the writing is ours
            StringBuilder said = new StringBuilder();
            string look = "";
            try
            {
                // "time;size" of the one file the PC writes last.
                if (Cloud("lsf \"" + up + "\" --files-only --include /auto.txt --format ts --time-format unix", said)) look = said.ToString().Trim();
                if (look != "" && look != was("seen"))
                {
                    Cloud("copyto \"" + up + "/auto.txt\" \"" + sums + "\"", null);
                    string[] lines = File.ReadAllLines(sums);
                    if (lines.Any(l => l.StartsWith("folder ") && !music.Links().Any(x => string.Equals(x.Name, l.Substring(7), StringComparison.OrdinalIgnoreCase))))
                        tell("folder", "Press Sync to add the new folder.");
                    string songs = lines.FirstOrDefault(l => l.StartsWith("songs ")) ?? "";
                    if (songs != was("songs"))
                    {
                        foreach (MusicLink l in music.Links())
                        {
                            Changes c = music.Fetch(l, GoneSongs.Later, Go);
                            Stopped(c.Stop);
                            if (c.Gone.Count > 0) tell("gone " + l.Name, c.Gone.Count + " songs left " + l.Name + " on your PC. Press Sync to follow.");
                            if (c.Note != null) tell("note " + l.Name, c.Note);
                        }
                        state["songs"] = songs;
                        state.Remove("library");      // playlists that came before their songs go in again
                    }
                    Cloud("copy \"" + up + "\" \"" + box + "\" --include /library.songs --include /settings.json --checksum", null);
                    Stopped(music.TakeFiles(box, Go));
                    state["seen"] = look;
                    save();
                }
            }
            catch (IOException) { if (!wanted || gaveWay) throw; look = ""; }      // what his press fetched goes in without internet too, but not told as all
            if (look == "" && !wanted) return;      // the PC sent nothing yet
            string why = null, sum = Sum(settings), lists = Sum(bundle);
            bool newSettings = sum != "" && sum != was("settings"), newLists = lists != "" && lists != was("library");
            // The first time takes all of the PC's without asking: that stays a press, also one whose settings then failed.
            if (newSettings && !wanted && was("asked settings") != sum && !File.Exists(Path.Combine(settingsFolder, "last-applied.json")))
            {
                tell("settings", "Press Sync once to bring your PC's rekordbox settings the first time.");
                newSettings = false;
            }
            // So do the first playlists, also after "take them out": only an import leaves "id" lines in library.txt.
            if (newLists && !wanted && (!File.Exists(mine) || !File.ReadLines(mine).Any(l => l.StartsWith("id\t"))))
            {
                tell("library", "Press Sync once to bring the playlists and hot cues.");
                newLists = false;
            }
            refused = !free && (newSettings || newLists) ? refused + 1 : 0;
            left = refused < 3 ? "" : "Close rekordbox so the new songs can come in. If it is closed already, restart the computer.";
            if (!free) return;

            if (newSettings)
            {
                PrefsResult p = null;
                Write(() => p = Prefs.Import(Path.Combine(appData, "Pioneer", "rekordbox6"), settings, settingsFolder, null));
                if (p.Questions.Count > 0) tell("settings", "A rekordbox setting changed on both computers. Press Sync to choose.");
                why = p.Stop;      // it holds nothing else back
                if (why == null) { state["settings"] = sum; save(); }
            }
            if (newLists)
            {
                Go();
                LibraryResult r = null;
                string bad = null;
                Write(() => { r = Import(bundle, Path.Combine(box, "share"), music.Links().ToDictionary(l => l.Name, l => l.Laptop)); bad = Broken(r); });
                if (r.Waiting) return;      // rekordbox or its helper came up just now: next look
                if (bad != null)
                {
                    state["library"] = lists;
                    tell("library", bad);
                    return;
                }
                Stopped(r.Stop);
                Brought(r, "");
                if (r.Questions.Count > 0) tell("library", "Music has a question for you. Press Sync.");
                // A song or its analysis that was not there: fetched again, later. The same ones twice over: left out, and named.
                string[] late = r.Skipped.Where(x => x.EndsWith(" has not arrived yet") || x.EndsWith(" has not arrived whole"))
                    .OrderBy(x => x, StringComparer.Ordinal).ToArray();
                string list = Plain(string.Join("; ", late));
                if (list != was("late"))
                {
                    state["late"] = list;
                    if (late.Length > 0)
                    {
                        state.Remove("seen"); state.Remove("songs");
                        save();
                        throw new IOException("Some songs have not arrived yet.");
                    }
                }
                state.Remove("say late"); kept = Lines(state);
                if (late.Length > 0)
                    tell("late", "Not in rekordbox, because they did not arrive: " + string.Join(", ", late.Take(5)
                        .Select(x => x.Substring(0, Math.Max(0, x.LastIndexOf(": ")))).ToArray())
                        + (late.Length > 5 ? " and " + (late.Length - 5) + " more." : "."));
                state["library"] = lists;
                save();
            }
            if (why != null && was("library") == Sum(bundle))      // the songs are in: only the settings still wait
            {
                if (wanted) { state["asked settings"] = sum; save(); }
                File.Delete(Asked);
            }
            Stopped(why);

            // The import is done: asked.txt goes, also when a question is left, but then nobody is told that it is all in.
            if (was("library") != Sum(bundle) || was("settings") != Sum(settings)) return;
            if (kept != "") { File.Delete(Asked); return; }
            // Nothing waits for him: tell the PC's page and this one, as a press would, by the PC's own clock.
            if (!File.Exists(done) || !wanted && (look == "" || was("told") == look)) return;
            DateTime at = File.GetLastWriteTimeUtc(done);      // never back past his own press
            if (look != "")
            {
                DateTime sent = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(long.Parse(look.Split(';')[0]));
                if (sent > at) at = sent;
            }
            File.WriteAllText(done, "songs" + (Sum(settings) == "" ? "" : ", settings") + (Sum(bundle) == "" ? "" : ", playlists, hot cues"));
            File.SetLastWriteTimeUtc(done, at);
            pressed = File.GetLastWriteTimeUtc(done);      // ours, no press of his
            Cloud("copyto \"" + done + "\" \"" + root + "/laptop.txt\"", null);
            File.Delete(Asked);      // last: if the line did not go up, all of this again
            state["press"] = pressed.Ticks.ToString();
            state["told"] = look;
            save();
        }

        // ---- both ----

        static void Stopped(string why) { if (why != null) throw new IOException(why); }

        static string Sum(string file) { return File.Exists(file) ? Library.Md5(File.ReadAllBytes(file)) : ""; }

        // rclone on the sign-in, behind the rest of the computer. False: the folder is not there.
        bool Cloud(string words, StringBuilder said)
        {
            StringBuilder error = new StringBuilder();
            int code = drive.Run(words + " --contimeout 15s --retries 1 --low-level-retries 3 --buffer-size 1M", Go, 900, said,
                error, System.Diagnostics.ProcessPriorityClass.BelowNormal);
            if (code == 3) return false;
            if (code != 0) throw new IOException(error.ToString().Contains("invalid_grant") ? Music.SignedOut : "Google Drive could not be reached.");
            return true;
        }

        // Watchers for what the database's size and time cannot tell: analysis files, settings, songs. Made anew when the links
        // change or a disk comes or goes, and then everything counts as changed.
        void Watch()
        {
            List<KeyValuePair<string, What>> want = new List<KeyValuePair<string, What>>
            {
                new KeyValuePair<string, What>(share, What.Library),
                new KeyValuePair<string, What>(Path.Combine(appData, "Pioneer", "rekordbox6"), What.Settings)
            };
            want.AddRange(music.Links().Select(l => new KeyValuePair<string, What>(l.Pc, What.Songs)));
            want.RemoveAll(w => !Directory.Exists(w.Key));
            string key = string.Join("|", want.Select(w => w.Value + " " + w.Key).ToArray());
            if (key == watched) return;
            Unwatch();
            foreach (var w in want) watchers.Add(Watcher(w.Key, w.Value));
            watched = key;
            lock (watchers) events = What.All;
        }

        FileSystemWatcher Watcher(string path, What what)
        {
            FileSystemWatcher w = new FileSystemWatcher(path) { IncludeSubdirectories = true, InternalBufferSize = 65536,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.Size | NotifyFilters.LastWrite };
            Action tell = () => { lock (watchers) events |= what; };
            w.Changed += (o, e) => tell();
            w.Created += (o, e) => tell();
            w.Deleted += (o, e) => tell();
            w.Renamed += (o, e) => tell();
            // More at once than it can hold, or the disk went: watch anew and look at everything.
            w.Error += (o, e) => { watched = null; lock (watchers) events = What.All; };
            w.EnableRaisingEvents = true;
            return w;
        }

        void Unwatch()
        {
            foreach (FileSystemWatcher w in watchers) w.Dispose();
            watchers.Clear();
            watched = null;
        }
    }
}
