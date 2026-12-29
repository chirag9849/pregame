// The Music screen: one big block, Sync, that goes the whole way, his folders under it, the quiet things below. Everything outside the
// screen goes through MusicWork, so a test can put its own in its place. What takes time runs on one worker; the screen looks at it
// five times a second and never waits for it.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace RaveSpeakers
{
    // Something only he can decide. Keep is the safe answer and stands first; an answer is true for Change.
    sealed class MusicQuestion { public string Id, Text, Keep, KeepNote = "", Change, ChangeNote = ""; }

    sealed class MusicFound
    {
        public string Stop;                // one sentence for him: what is wrong and what to do
        public int New;                    // songs that still have to travel
        public bool OnLaptop;              // the laptop has fetched since the PC last sent
        public bool Missed;                // the songs are through, not all that rekordbox needs is
        public bool Broken;                // with Stop: rekordbox's library is not whole, which he must see even after a Stop
        public int Kept;                   // songs set aside on this laptop, and their bytes
        public long KeptBytes;
        public List<Pair> Pairs = new List<Pair>();
        public readonly List<MusicQuestion> Questions = new List<MusicQuestion>();
    }

    // Count, Run and SignIn take their time: only for a worker. progress(done, of) is asked all along, 0 of 0 while nothing can be counted
    // yet; false stops.
    class MusicWork
    {
        const string Sent = "songs.txt", Got = "laptop.txt", Extra = ".rekordbox";      // in the cloud, beside the folders. The first is Music's
        const string Came = "settings.txt", Moved = "moved.txt", NotAll = ", but not all for rekordbox", Off = "auto.off", Asked = "asked.txt", Mode = "analysis.txt", Tried = "not-analysed.txt";
        readonly Drive drive;
        readonly string cloud, folder, appData, rekordbox, ours;
        readonly Music music;
        Auto auto;
        Analyse analyse;                   // only in the app: a test must never open his rekordbox
        List<LibrarySong> wanted;          // what rekordbox on the PC should have, as of the last sync
        bool? laptop;
        volatile bool running;
        string brought = "";               // what this sync put into rekordbox, over all its questions

        [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint state);
        int counted;
        DateTime sent;                     // when the PC last sent, by its own clock

        // How many songs each folder has, by its name. Always a whole new one, so that the window can read it meanwhile.
        public volatile Dictionary<string, int> Songs = new Dictionary<string, int>();

        // What a run does for rekordbox at this moment, "" while it is about songs.
        public volatile string Step = "";

        // Rekordbox's own files are being changed, by a press or by Auto: the app must not end before that does.
        public volatile bool Writing;

        public string Reading { get { return music.Reading; } }      // "Reading 340 of 1,209", or ""

        // What sends and fetches without a press. Start is for the app alone.
        public Auto Auto
        {
            get
            {
                if (auto != null) return auto;
                auto = new Auto(drive, cloud, folder, appData, () => Laptop) { Log = Log.Write, Waiting = Switch, Write = Write };
                return auto;
            }
        }

        // From now on a sync on the PC also gets the new songs into rekordbox. For the app alone, as Auto.Start.
        public void AnalyseNew()
        {
            string copy = Path.Combine(ours, "analysing");
            try { Library.Drop(copy); }      // what a crash left
            catch (IOException) { }          // the app must start all the same
            catch (UnauthorizedAccessException) { }
            analyse = new Analyse(appData, copy, Path.Combine(folder, Tried), Opens);
        }

        // Which rekordbox to open, asked just before. The analysis he picked goes in first: a song keeps the beat grid it gets.
        string Opens()
        {
            string stop = null;
            for (int i = 0; Picked && i < 30; i++)      // its helper program ends some time after it
            {
                if (i > 0) Thread.Sleep(2000);
                Auto.ByHand(() => stop = Switch());
            }
            if (stop != null || Picked) throw new IOException(stop ?? "the analysis you picked could not be set. Close rekordbox, wait a minute and press Sync again.");
            string[] r = DjStart.Rekordbox();
            return r == null ? null : r[0];
        }

        // The first whole sync by hand switches it on. Once he has switched it off, only he does.
        public virtual bool ByItself
        {
            get { return Auto.On; }
            set
            {
                Auto.On = value;
                if (value) { File.Delete(Path.Combine(folder, Off)); return; }
                File.WriteAllText(Path.Combine(folder, Off), "");
                File.Delete(Path.Combine(folder, Asked));
            }
        }

        public void End() { if (auto != null) auto.Dispose(); }

        void Write(Action job)
        {
            Writing = true;
            try { job(); }
            finally { Writing = false; }
        }

        public MusicWork() : this(new Drive(), "pregame:Pregame", Path.Combine(Settings.Folder, "music"), Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)) { }

        // cloud and folder as in Music. appData: where rekordbox keeps its settings and its library.
        public MusicWork(Drive drive, string cloud, string folder, string appData)
        {
            this.drive = drive; this.cloud = cloud; this.folder = folder; this.appData = appData;
            rekordbox = Path.Combine(appData, "Pioneer", "rekordbox6");
            ours = Path.Combine(folder, "library");      // never uploaded: copies of his library hold his sign-in
            music = new Music(drive.Rclone, drive.Config, cloud, folder);
        }

        // ---- what is known at once ----

        public virtual bool Here { get { return drive.Here; } }
        public virtual bool SignedIn { get { return drive.SignedIn; } }

        // Until he says which computer this is, one with a battery is the laptop.
        public virtual bool Laptop
        {
            get
            {
                string file = Path.Combine(folder, "computer.txt");
                return (laptop ?? (laptop = File.Exists(file) ? File.ReadAllText(file) == "laptop" : DjStart.IsLaptop())).Value;
            }
            set
            {
                // Not during a count: that asks once, the first one takes minutes, and the screen counts again.
                if (running) throw new IOException("Music is syncing. Press Stop there first.");
                laptop = value;
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, "computer.txt"), value ? "laptop" : "PC");
            }
        }

        // How rekordbox analyses new songs on this computer, as Prefs.Analysis says it: what he picked, or else what rekordbox has. Never sent.
        public virtual string Analysis(out string[] can)
        {
            string now = Prefs.Analysis(rekordbox, out can), pick = Told(Mode);
            return now != null && pick.Length > 0 ? pick : now;
        }

        // analysis.txt holds it until rekordbox has it, then nothing. Only this writes a mode there: no sync does.
        public virtual void Pick(string mode)
        {
            string[] can;
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, Mode), mode == Prefs.Analysis(rekordbox, out can) ? "" : mode);
        }

        public virtual bool Picked { get { return Told(Mode).Length > 0; } }      // and rekordbox does not have it yet

        public virtual List<MusicLink> Links { get { return music.Links(); } }
        public virtual string Save(List<MusicLink> links) { return music.SaveLinks(links); }      // null, or why not

        // The last sync and what it made ready, or "". On the PC only while no later one was cut off.
        public virtual string Last
        {
            get
            {
                string ready = Told(Got);
                if (ready.Length == 0) return "";
                DateTime t = File.GetLastWriteTime(Path.Combine(folder, Got));
                string day = t.Date == DateTime.Today ? "today" : t.Date == DateTime.Today.AddDays(-1) ? "yesterday" : t.ToString("d MMMM", CultureInfo.InvariantCulture);
                return "Last sync " + day + " at " + t.ToString("HH:mm", CultureInfo.InvariantCulture) + ". Ready: " + ready + ".";
            }
        }

        // What the last import did to this laptop's rekordbox settings, and what the last sync has to say about single songs. Or "".
        public virtual string Taken { get { return Told(Came); } }
        public virtual string Aside { get { return (auto == null || auto.Says == "" || !auto.On ? "" : auto.Says + " ") + (analyse == null || analyse.Says == "" ? "" : analyse.Says + " ") + Waits + Told(Moved); } }

        // What Auto will finish, because rekordbox was open. Or "".
        public virtual string Waits { get { return File.Exists(Path.Combine(folder, Asked)) ? "Your songs are here. They go into rekordbox by themselves when you close it. " : ""; } }

        // What the last sync did in this laptop's rekordbox, or "", and whether there is something to take out again.
        public virtual string Brought { get { return Auto.Did; } }
        // Why rekordbox must stay closed on this laptop: its library is not whole. Or "".
        public string Warning { get { return Brought.StartsWith(Auto.DoNotOpen, StringComparison.Ordinal) && Laptop ? Brought : ""; } }
        public virtual bool CanTakeOut { get { return File.Exists(Path.Combine(ours, "library.txt")); } }

        // For the window too: the worker may be writing that file.
        string Told(string name)
        {
            try { return File.ReadAllText(Path.Combine(folder, name)); }
            catch (IOException) { return ""; }
        }

        public virtual string SignOut() { return drive.SignOut(); }      // this computer only. Null, or why not

        // Without a browser nothing opens; the address stands beside the link.
        public virtual void Permissions()
        {
            try { using (Process.Start("https://myaccount.google.com/permissions")) { } }
            catch (Win32Exception) { }
        }

        // ---- for the worker ----

        public virtual string SignIn(CancellationToken stop) { return drive.SignIn(stop); }      // null, or why not

        // Deletes what was set aside, if it is still what he was shown. Null, or why not.
        public virtual string DropKept(long bytes) { return music.DropKept(bytes); }

        // Puts this laptop's earlier rekordbox settings back. Null, or why not.
        public virtual string UndoSettings()
        {
            string stop = null;
            Write(() => stop = Prefs.Undo(rekordbox, Path.Combine(folder, "settings")).Stop);
            if (stop == null) File.WriteAllText(Path.Combine(folder, Came), "The settings from before are back. Undo again to swap them again.");
            return stop;
        }

        // Gives rekordbox the analysis he picked, if one waits. Null, or why not: then he picks again. Still open is no fault, it goes on waiting.
        // For Auto too: no window needed, but inside Music.Gate, as the page does it.
        public virtual string Switch()
        {
            string stop = null, pick = Told(Mode);
            if (pick.Length == 0) return null;
            Write(() => stop = Prefs.Analyse(rekordbox, Path.Combine(folder, "analysis"), pick).Stop);
            if (stop != null && Prefs.Running()) return null;
            if (Told(Mode) == pick) File.WriteAllText(Path.Combine(folder, Mode), "");      // else he picked another meanwhile
            return stop;
        }

        // Takes out of this laptop's rekordbox what the syncs put in. Null, or why not.
        public virtual string TakeOut()
        {
            LibraryResult r = null;
            string broken = null;
            Library l = Mine();
            string asked = Path.Combine(folder, Asked);
            bool waited = File.Exists(asked);
            File.Delete(asked);      // first: cut off in the middle, Auto would bring them all back
            Write(() => { Library.Work(() => r = l.Undo()).Join(); broken = Auto.Broken(r); });
            if (r.Stop != null)
            {
                if (waited && !r.Written) File.WriteAllText(asked, "");      // nothing happened, so it still waits
                return broken ?? r.Stop;
            }
            Auto.Did = "The songs from your PC are out of rekordbox again. The next sync brings them back."
                + Auto.Few(" Not all of them: ", r.LaptopCues.Select(s => s + ": stays, because you changed its hot cues or beat grid here").Concat(r.Skipped).ToList());
            return null;
        }

        Library Mine()
        {
            string library, share;
            Library.Find(appData, out library, out share);
            return new Library(library, share, ours);
        }

        // The fixed disks and their free room.
        protected virtual Dictionary<string, long> Disks()
        {
            return DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady).ToDictionary(d => d.Name, d => d.AvailableFreeSpace);
        }

        // Where songs go on a laptop until he picks a place: the disk with the most room.
        string Place()
        {
            string best = Disks().OrderByDescending(d => d.Value).Select(d => d.Key).FirstOrDefault();
            return best == null || Same(best, Path.GetPathRoot(Environment.SystemDirectory)) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), "Pregame")
                : Path.Combine(best, "Pregame", "Music");
        }

        // Changes no song anywhere.
        public virtual MusicFound Count(Func<int, int, bool> progress)
        {
            MusicFound f = new MusicFound();
            Library.Drop(Path.Combine(ours, "reading"));      // what a crash left
            List<MusicLink> links = music.Links();
            List<Song> here = new List<Song>(), there = new List<Song>();
            bool pc = !Laptop;
            if (pc)
            {
                Dictionary<string, int> songs = new Dictionary<string, int>();      // quickly, before every new song is read
                foreach (MusicLink l in links) if (Directory.Exists(l.Pc)) songs[l.Name] = Files(l.Pc).Count();
                Songs = songs;
            }
            else f.KeptBytes = music.Kept(out f.Kept);
            if (!SignedIn || pc && links.Count == 0) return f;
            if (pc)
            {
                Catalog c = music.Prepare(progress);
                if (c.Stop != null) { f.Stop = Because(c.Stop, progress); return f; }
                f.Pairs = c.Pairs;
                foreach (var same in c.Tracks.Where(t => t.Here).GroupBy(t => t.To, StringComparer.OrdinalIgnoreCase))
                {
                    Track t = same.First();      // the one that is sent
                    here.Add(Seen(Path.Combine(links.Find(l => l.Name == t.Link).Pc, t.File), t.To));
                }
            }

            StringBuilder said = new StringBuilder();
            int code = Rclone("lsf -R --files-only --format tsp --time-format unix --exclude \"/" + Extra + "/share/**\" --retries 1 --low-level-retries 3 \"" + cloud + "\"", progress, said, 120);
            if (code != 0 && code != 3)      // 3: nothing was ever sent
            {
                f.Stop = Because("Your Google Drive could not be read. Try again in a minute.", progress);
                return f;
            }
            DateTime got = sent = DateTime.MinValue;
            foreach (string line in said.ToString().Split('\n'))
            {
                Match m = Regex.Match(line, "^(\\d+);(\\d+);(.+)$");
                if (!m.Success) continue;
                Song s = new Song { Time = new DateTime(1970, 1, 1).AddSeconds(long.Parse(m.Groups[1].Value)), Size = long.Parse(m.Groups[2].Value), Path = m.Groups[3].Value };
                if (s.Path == Sent || Top(s) == Extra) sent = s.Time > sent ? s.Time : sent;
                else if (s.Path == Got) got = s.Time;
                else if (s.Path.IndexOf('/') > 0) there.Add(s);
            }
            f.Missed = Last.Contains(NotAll) || pc && Last == "";
            f.OnLaptop = got > DateTime.MinValue && got >= sent;

            Changes c2;
            if (pc)
            {
                there.RemoveAll(s => !links.Exists(l => Same(l.Name, Top(s))));      // of a folder he took out
                c2 = Music.Plan(there, here, null, true);
            }
            else
            {
                Dictionary<string, int> songs = there.GroupBy(Top).ToDictionary(g => g.Key, g => g.Count());
                links = music.Links();      // again: he may have picked another place meanwhile
                List<string> more = songs.Keys.Where(n => !links.Exists(l => Same(l.Name, n))).ToList();
                foreach (string name in more)
                    links.Add(new MusicLink { Name = name, Pc = @"\\PC\" + name, Laptop = Path.Combine(Place(), name) });
                if (more.Count > 0 && (f.Stop = music.SaveLinks(links)) != null) return f;
                Songs = songs;      // after that, for the window then reads the links
                foreach (MusicLink l in links)
                    if (Directory.Exists(l.Laptop))
                        foreach (string file in Files(l.Laptop)) here.Add(Seen(file, l.Name + "/" + file.Substring(l.Laptop.TrimEnd('\\').Length + 1).Replace('\\', '/')));
                // rekordbox writes into its songs. One that the PC has not touched since the last sync is not new, and Fetch leaves it too.
                DateTime then = File.GetLastWriteTimeUtc(Path.Combine(folder, Got));      // 1601 when there is none
                c2 = Music.Plan(there.Where(s => s.Time < then), there, here, true);
            }
            counted = c2.New.Count + c2.Changed.Count;
            f.New = counted + c2.Moved.Count;      // a new name travels too, but without its song
            return f;
        }

        // The whole way of this computer: the PC sends, the laptop gets. Also without a new song, for the settings.
        public virtual MusicFound Run(IDictionary<string, bool> answers, Func<int, int, bool> progress)
        {
            running = true;
            SetThreadExecutionState(0x80000001);      // no sleep until this thread takes it back
            try
            {
                MusicFound f = Sync(Laptop, answers, progress);
                if (f.Stop != null) return f;
                Auto.Says = "";      // seen to
                if (!File.Exists(Path.Combine(folder, Off))) Auto.On = true;
                if (analyse != null && !Laptop && wanted != null) analyse.Start(wanted);
                return f;
            }
            catch (OperationCanceledException) { return new MusicFound { Stop = "Stopped. Press Sync again to finish." }; }
            finally
            {
                SetThreadExecutionState(0x80000000);
                Step = "";
                running = false;
            }
        }

        MusicFound Sync(bool laptop, IDictionary<string, bool> answers, Func<int, int, bool> progress)
        {
            MusicFound f = new MusicFound();
            Directory.CreateDirectory(folder);
            if (answers.Count == 0) { File.Delete(Path.Combine(folder, Moved)); brought = ""; }      // with answers it is still the same sync
            if (!laptop) File.Delete(Path.Combine(folder, Got));      // cut off, it must not say that all is sent. The laptop needs its time
            int all = 0, done = 0;
            foreach (MusicLink l in music.Links())
            {
                int start = all;
                Func<int, int, bool> go = (d, t) =>
                {
                    all = Math.Max(all, start + t);
                    done = Math.Max(done, start + d);
                    return progress(done, all == 0 ? 0 : Math.Max(counted, all));
                };
                Func<GoneSongs, Changes> travel = gone => laptop ? music.Fetch(l, gone, go) : music.Send(l, gone, go);
                Changes c = travel(GoneSongs.Ask);
                string id = "gone/" + l.Name + "/" + c.Gone.Count;      // his answer is for this number of songs, not for more that go later
                bool remove, told = answers.TryGetValue(id, out remove);
                if (c.Ask && !told) f.Questions.Add(new MusicQuestion { Id = id, Text = c.Gone.Count + " songs are gone from " + l.Name + " on your PC",
                    Keep = "Keep them", KeepNote = "They stay on your laptop", Change = "Remove them", ChangeNote = "Your laptop moves them to Removed songs" });
                if (c.Ask) c = travel(!told ? GoneSongs.Later : remove ? GoneSongs.Remove : GoneSongs.Keep);
                if (c.Note != null) Note(c.Note.TrimEnd('.') + ". ");
                if (c.Stop != null) { f.Stop = Because(c.Stop, progress); return f; }
            }
            string ready = Rekordbox(f, laptop, answers, progress);
            File.WriteAllText(Path.Combine(folder, Got), "songs" + (f.Stop == null ? ready : NotAll));
            if (sent > DateTime.UtcNow) File.SetLastWriteTimeUtc(Path.Combine(folder, Got), sent);      // the PC's clock is ahead
            // So that the PC can say that everything arrived. If this fails it only says less.
            if (laptop && f.Stop == null && ready != NotAll) Rclone("copyto \"" + Path.Combine(folder, Got) + "\" \"" + cloud + "/" + Got + "\"", progress, null, 60);
            return f;
        }

        void Note(string say) { if (!Aside.Contains(say)) File.AppendAllText(Path.Combine(folder, Moved), say); }

        // What rekordbox needs besides the songs: its settings, and the playlists, hot cues and analysis. Says what is ready, as ", settings",
        // or NotAll while rekordbox is open or a question about it is.
        // One of the two may fail and the other still goes.
        string Rekordbox(MusicFound f, bool laptop, IDictionary<string, bool> answers, Func<int, int, bool> progress)
        {
            const string Copy = " --fast-list --check-first --use-json-log -v --stats 500ms", Lists = ", playlists, hot cues";
            string box = Path.Combine(folder, "rekordbox"), file = Path.Combine(box, "settings.json"), bundle = Path.Combine(box, "library.songs"), up = cloud + "/" + Extra, ready = "",
                but = (laptop ? "The songs arrived" : "The songs are sent") + ", but not the playlists and hot cues. ";
            Func<string, int, int, bool> tell = (what, d, of) => { Step = what; return progress(d, of); };
            Directory.CreateDirectory(box);
            LibraryResult r = null;
            int code = 0;
            if (!laptop)
            {
                f.Stop = Prefs.Export(rekordbox, file).Stop;
                if (f.Stop == null) ready = ", settings";
                if (f.Stop == Prefs.NoRekordbox) f.Stop = null;      // without rekordbox the songs travel all the same
                string library, share;
                Library.Find(appData, out library, out share);
                if (File.Exists(Path.Combine(library, "master.db")))
                {
                    Dictionary<string, string> at = music.Links().ToDictionary(l => l.Name, l => l.Pc);
                    Catalog c = music.Prepare(progress);
                    if (c.Stop != null) { f.Stop = Because(c.Stop, progress); return ""; }
                    List<LibrarySong> songs = c.Tracks.Where(t => t.Here)
                        .Select(t => new LibrarySong { File = Path.Combine(at[t.Link], t.File.Replace('/', '\\')), To = t.To, Playlist = t.Link }).ToList();
                    wanted = songs;
                    Library.Work(() => r = Library.Export(library, share, songs, bundle, Path.Combine(ours, "reading"), tell)).Join();
                    if (r.Stop != null) f.Stop = but + r.Stop;
                    else
                    {
                        ready += Lists;
                        // Without those he left out himself, and first what he can put right.
                        List<string> left = r.Skipped.Where(x => !x.EndsWith(": in no linked folder")).OrderBy(x => !x.EndsWith("Rename one")).ToList();
                        int bare = left.RemoveAll(x => x.EndsWith(": not analysed on the PC yet"));      // these are sent
                        if (left.Count > 0) Note(Auto.Few("Not sent for rekordbox: ", left) + " ");
                        if (bare > 0 && (analyse == null || f.Stop != null)) Note("Not analysed on your PC yet: " + bare + (bare == 1 ? " song. " : " songs. "));      // else the analysis starts after this, and tells itself
                        Step = "Playlists and hot cues";
                        if (music.SendFiles(share, bundle + ".files", box, progress) != null) code = 1;      // before the list that tells of them
                    }
                }
                if (ready.Length == 0) return "";
            }
            Step = "Playlists and hot cues";
            if (code == 0) code = Rclone("copy " + (laptop ? "\"" + up + "\" \"" + box + "\"" : "\"" + box + "\" \"" + up + "\" --checksum") + " --include /library.songs --include /settings.json" + Copy, progress, null, 0);
            if (laptop && code == 0 && music.TakeFiles(box, progress) != null) code = 1;
            if (code != 0 && code != 3) f.Stop = Because(but + "Press Sync again.", progress);
            if (!laptop || code != 0) return ready;

            try { Library.Closed(); }
            catch (IOException) { return Wait(f); }
            File.Delete(Path.Combine(folder, Asked));
            int before = f.Questions.Count;
            if (File.Exists(file)) { Write(() => TakeSettings(f, file, answers)); ready = ", settings"; }
            if (!File.Exists(bundle)) return f.Questions.Count > before ? NotAll : ready;
            Library mine = Mine();
            Dictionary<string, string> roots = music.Links().ToDictionary(l => l.Name, l => l.Laptop);
            string broken = null;
            Write(() => { Library.Work(() => r = mine.Import(bundle, Path.Combine(box, "share"), roots, answers, tell)).Join(); broken = Auto.Broken(r); });
            if (r.Waiting) return Wait(f);      // opened just now
            if (r.Stop != null)
            {
                f.Broken = broken != null;
                f.Stop = broken ?? but + r.Stop;
                return "";
            }
            brought = Auto.Brought(r, brought);
            foreach (CueQuestion q in r.Questions)
                f.Questions.Add(q.Gone > 0 ? new MusicQuestion { Id = q.Id, Text = q.Song.Replace("all ", "All "), Keep = "Leave them out", Change = "Bring them back" } : new MusicQuestion { Id = q.Id, Text = (q.Grid ? "Hot cues or beat grid" : "Hot cues") + " are not the same on both computers: " + Path.GetFileNameWithoutExtension(q.Song), Keep = "Keep the laptop's", KeepNote = Cues(q.LaptopCues, q.LaptopDate),
                    Change = "Take the PC's", ChangeNote = Cues(q.PcCues, q.PcDate) });
            return f.Questions.Count > before ? NotAll : ready + Lists;
        }

        // Never into an open rekordbox. Auto does it once that is closed, unless he has switched that off.
        string Wait(MusicFound f)
        {
            f.Stop = File.Exists(Path.Combine(folder, Off)) ? "Close rekordbox and press Sync again. If it is closed already, restart the computer." : null;
            if (f.Stop == null) File.WriteAllText(Path.Combine(folder, Asked), "");
            return NotAll;
        }

        static string Cues(int n, string changed)
        {
            DateTime day;
            return (n == 0 ? "No hot cues" : n + (n == 1 ? " hot cue" : " hot cues")) + (DateTime.TryParse(changed, CultureInfo.InvariantCulture, DateTimeStyles.None, out day) ? ", changed " + day.ToString("d MMMM", CultureInfo.InvariantCulture) : "");
        }

        void TakeSettings(MusicFound f, string file, IDictionary<string, bool> answers)
        {
            const string About = "settings/";      // and the ones it is about, a line each
            Dictionary<string, bool> each = new Dictionary<string, bool>();
            foreach (var a in answers.Where(a => a.Key.StartsWith(About)))
                foreach (string unit in a.Key.Substring(About.Length).Split('\n')) each[unit] = a.Value;
            PrefsResult r = Prefs.Import(rekordbox, file, Path.Combine(folder, "settings"), each);
            int n = r.Questions.Count;
            f.Stop = r.Stop;
            if (n > 0) f.Questions.Add(new MusicQuestion { Id = About + string.Join("\n", r.Questions.Select(q => q.Unit)), Keep = "Keep the laptop's settings", Change = "Take the PC's settings",
                Text = n + (n == 1 ? " rekordbox setting was" : " rekordbox settings were") + " changed on both computers" });
            // One that changed nothing leaves the line about the last that did: that is what Undo takes back.
            if (r.Stop == null && (r.Changed > 0 || r.Skipped.Count > 0 && Taken.Length == 0))
                File.WriteAllText(Path.Combine(folder, Came), r.Changed + (r.Changed == 1 ? " setting" : " settings") + " came from your PC" + (r.FirstRun ? ", the first time without asking." : ".")
                    + string.Concat(r.Skipped.Select(s => " " + s)));
        }

        static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
        static string Top(Song s) { return s.Path.Split('/')[0]; }

        static IEnumerable<string> Files(string root)
        {
            return Directory.GetFiles(root, "*", SearchOption.AllDirectories).Where(f => Music.Kinds.Contains(Path.GetExtension(f).ToLowerInvariant()));
        }

        static Song Seen(string file, string path)
        {
            FileInfo i = new FileInfo(file);
            return new Song { Path = path, Size = i.Length, Time = i.LastWriteTimeUtc };
        }

        // Something went wrong: was it the internet, the sign-in or a full Drive?
        string Because(string stop, Func<int, int, bool> progress)
        {
            if (!progress(0, 0)) return stop;
            long free, total;
            return drive.Space(out free, out total) ?? (!Laptop && total > 0 && free < 50 << 20 ? "Your Google Drive is full. Make room there, then press Sync again." : stop);
        }

        // For what Music does not do: a look at the cloud, and the files for rekordbox. -1 when these seconds have passed, 0: no limit.
        int Rclone(string arguments, Func<int, int, bool> progress, StringBuilder said, int seconds)
        {
            int d = 0, of = 0;
            return Music.Rclone(drive.Rclone, arguments + " --config \"" + drive.Config + "\" --ask-password=false --transfers 3 --checkers 2 --contimeout 15s",
                () => { if (!progress(d, of)) throw new OperationCanceledException(); }, said,
                line =>
                {
                    Match m = Regex.Match(line, "\"totalTransfers\":(\\d+).*\"transfers\":(\\d+)");      // only with --stats
                    if (m.Success) { of = int.Parse(m.Groups[1].Value); d = int.Parse(m.Groups[2].Value); }
                }, seconds);
        }
    }

    // The big block: its words are the next step. While songs travel it fills from the left.
    sealed class Block : Pressable
    {
        string under = "", like = "";
        float part;
        bool next;

        protected override AccessibleRole Role { get { return AccessibleRole.PushButton; } }
        public override string ValueText { get { return part > 0 && part < 1 ? (int)(part * 100) + "%" : null; } }

        // part: how much of it is filled. next: the one to press now, a thick frame. widest: the longest these words will get, so that the
        // letters keep their size while the numbers run.
        public void Set(string text, string under, float part = 0, bool next = true, string widest = null)
        {
            if (Text == text && this.under == under && this.part == part && this.next == next) return;
            Text = AccessibleName = text;
            AccessibleDescription = this.under = under;
            this.part = part;
            this.next = next;
            like = widest ?? text;
            Invalidate();
        }

        protected override void Draw(Graphics g, Rectangle clip)
        {
            bool small = Page.Narrow(this);
            float pad = Ui.S(small ? 14 : 24), room = Width - pad * 2, size = Math.Min((Height - Ui.S(36)) / 0.94f, Width * 0.174f), least = Ui.F(15);
            Cut cut = small ? Cut.Condensed : Cut.Normal, low = Cut.Text;
            string fit = like, note = under;
            Ui.Fit(ref fit, ref cut, ref size, Ui.F(16), room);
            Ui.Fit(ref note, ref low, ref least, Ui.F(13), room);
            float baseline = (Height - size * 0.94f - Ui.S(16)) / 2 + size * 0.72f;      // as in Switch
            int edge = (int)(part * Width);
            g.FillRectangle(Ui.Paper, 0, 0, edge, Height);
            if (part > 0) g.FillRectangle(Track, edge, 0, Width - edge, Height);
            for (int side = 0; side < 2; side++)      // each letter in the colour that shows where it stands
            {
                g.SetClip(side == 0 ? new Rectangle(0, 0, edge, Height) : new Rectangle(edge, 0, Width - edge, Height));
                Brush ink = side == 0 ? Ui.Black : Ui.White;
                Ui.Write(g, Ui.Trim(Text, cut, size, room), cut, size, ink, pad, baseline - size * 0.334f);
                Ui.Write(g, note, low, least, ink, pad, baseline + size * 0.22f + Ui.S(9));
            }
            g.ResetClip();
            if (Marked) Ui.Frame(g, Ui.Red, Ui.S(6), Width, Height);
            else if (part == 0) Ui.Frame(g, next || hover ? Ui.White : Ui.Grey, Ui.S(next ? 5 : 2), Width, Height);
        }
    }

    // One folder: its name, where it is, how many songs it has, and what he can do with it.
    sealed class FolderRow : Drawn
    {
        public readonly Link Act;
        readonly string where;
        string songs = "";

        public FolderRow(string name, string where, string act)
        {
            Text = AccessibleName = name;
            this.where = where;
            AccessibleRole = AccessibleRole.StaticText;
            Controls.Add(Act = new Link(act, act + ": " + name) { Cut = Cut.Narrow });
        }

        public string Songs { set { if (songs != value) { songs = value; AccessibleDescription = where + ", " + value + " songs"; Invalidate(); } } }

        public static int Where(int width) { return width * 46 / 100; }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            bool small = Page.Narrow(this);
            Act.Place(0, 0);
            Act.Location = small ? new Point(Width - Ui.S(4) - Act.Width, Height - Act.Height) : new Point(Width - Ui.S(190) - Act.Width, (Height - Act.Height) / 2);
        }

        protected override void Draw(Graphics g, Rectangle clip)
        {
            bool small = Page.Narrow(this);
            float pad = Ui.S(small ? 14 : 24), high = small ? Ui.S(60) : Height, size = high * 0.88f, big = size, least = Ui.F(15);
            Cut cut = Cut.Expanded, number = Cut.Condensed, low = Cut.Narrow;
            string name = Text, count = songs, at = where;
            Ui.Fit(ref count, ref number, ref big, Ui.F(20), Ui.S(small ? 92 : 156));
            Ui.Fit(ref name, ref cut, ref size, Ui.F(small ? 17 : 22), (small ? Width - pad * 2 - Ui.S(92) : Where(Width) - pad) - Ui.S(20));
            Ui.Write(g, name, cut, size, Ui.White, pad, high / 2);
            Ui.WriteRight(g, count, number, big, Ui.White, Width - pad, high / 2);
            float x = small ? pad : Where(Width);
            Ui.Fit(ref at, ref low, ref least, Ui.F(13), (Act.Visible ? Act.Left : Width - pad) - x);
            Ui.Write(g, at, low, least, Ui.Grey, x, Act.Top + Act.Height / 2f);
        }
    }

    sealed class MusicPage : HeadedPage
    {
        public const string Finishing = "Finishing rekordbox, a few seconds";

        const string Counting = "Counting", Checking = "Checking", Syncing = "Syncing", SigningIn = "Signing in", Deleting = "Deleting", Undoing = "Undoing", TakingOut = "Taking out", Switching = "Switching", SigningOut = "Signing out";

        readonly MusicWork work;
        readonly Block main = new Block(), keep = new Block(), change = new Block();
        readonly Link back = new Link("Back", "Back to lights and speakers"), stop = new Link("Stop", "Stop"), add = new Link("Add a folder", "Add a folder with songs"),
            every = new Link("", ""), everywhere = new Link("Both", "Sign out both computers, at Google"), byItself = new Link("", ""), takeOut = new Link("Take them out", "Take the songs from your PC out of rekordbox"), undo = new Link("Undo settings", "Undo settings"), pairs = new Link("", ""), google = new Link("", ""), drop = new Link("Delete them", "Delete the songs kept for undo"), computer = new Link("", "");
        readonly Choice normal = new Choice("Normal") { AccessibleName = "Analysis on this computer: Normal" }, dynamic = new Choice("Dynamic") { AccessibleName = "Analysis on this computer: Dynamic" };
        readonly List<FolderRow> rows = new List<FolderRow>();
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 200 };
        public Func<string> Pick;             // his choice of a folder, or null; the test answers it itself
        public Action Back, Changed;          // Back was pressed; State or Part is another
        public string State { get; private set; }      // a few words for the Music switch
        public float Part { get; private set; }        // how much of a sync is done, 0 to 1

        // The worker writes these and ends; the window reads them after that.
        MusicFound result, ran;          // the last count, and the sync before it
        string failed;
        Thread worker;
        volatile string doing = "";
        volatile bool halt, closed;      // halt: this job; closed: also what would come after it
        CancellationTokenSource cancel = new CancellationTokenSource();      // the same for a sign-in
        volatile int done, total;

        MusicFound found;                     // the last count that worked, or null
        string problem = "", way = "", head = "", note = "", known = "", last = "", aside = "", taken = "", brought = "", analysis = "", step = "", shown = "";
        int began, asked, kept;
        long keptBytes;
        List<MusicQuestion> questions = new List<MusicQuestion>();
        readonly Dictionary<string, bool> answers = new Dictionary<string, bool>();
        Dictionary<string, int> songs;
        List<MusicLink> links = new List<MusicLink>();
        bool role, again, waits;      // role: a laptop when the last job began
        Action act;                           // what a press on the big block does

        public MusicPage(MusicWork work)
        {
            arranging = true;      // no layout before all of it is known
            this.work = work;
            Pick = delegate
            {
                using (FolderBrowserDialog d = new FolderBrowserDialog { Description = "Pick a folder with songs in it", ShowNewFolderButton = work.Laptop })
                    return d.ShowDialog(FindForm()) == DialogResult.OK ? d.SelectedPath : null;
            };
            main.Pressed += delegate { if (act != null) act(); };
            keep.Pressed += delegate { Answer(false); };
            change.Pressed += delegate { Answer(true); };
            stop.Pressed += delegate { halt = true; cancel.Cancel(); Fresh(); };
            add.Pressed += delegate { AddFolder(); };
            google.Pressed += delegate
            {
                if (!work.SignedIn || problem.Length > 0) { answers.Clear(); Sync(true); }
                else Ask(SigningOut, "Sign this computer out of Google? Your " + (work.Laptop ? "PC" : "laptop") + " stays signed in.", "Stay signed in", "Sign out", "This computer only");
            };
            every.Pressed += delegate { every.Open = !every.Open; };
            everywhere.Pressed += delegate { work.Permissions(); };
            drop.Pressed += delegate { Ask(Deleting, "Delete " + Kept + ", for good? They cannot be brought back.", "Keep", "Delete"); };
            byItself.Pressed += delegate { work.ByItself = !work.ByItself; Fresh(); };
            takeOut.Pressed += delegate { Ask(TakingOut, "Take the songs from your PC out of rekordbox?", "Leave them", "Take out", "The song files stay here"); };
            undo.Pressed += delegate { Do(Undoing, work.UndoSettings); };
            normal.Pressed += delegate { Analyse("Normal"); };
            dynamic.Pressed += delegate { Analyse("Dynamic"); };
            pairs.Pressed += delegate { pairs.Open = !pairs.Open; Fresh(); };
            back.Pressed += delegate { if (Back != null) Back(); };
            computer.Pressed += delegate { Try(() => { work.Laptop = !work.Laptop; return null; }); };
            foreach (Control c in new Control[] { main, keep, change, stop, every, everywhere, add, pairs, byItself, takeOut, undo, drop, normal, dynamic, computer, google, back }) Controls.Add(c);
            for (int i = 0; i < Controls.Count; i++) Controls[i].TabIndex = i < 6 ? i : 1000 + i;      // the folders stand between
            timer.Tick += delegate { Look(); };
            AutoScroll = true;
            Fresh();
        }

        // Shown: look what is new. Hidden: a count that nobody waits for ends, a sync goes on and State tells how far it is.
        public void Start()
        {
            if (role != work.Laptop) { questions = new List<MusicQuestion>(); found = null; }      // changed on another page
            if (doing == Counting && halt || doing == Switching) again = true;      // hidden a moment ago: that count is just ending
            if (worker == null && questions.Count == 0) Count();
            else Fresh();
            main.Focus();
        }

        public void Stop() { if (doing == Counting) halt = true; }

        // ---- the worker ----

        void Work(string what, Action job)
        {
            if (worker != null) return;
            doing = what;
            role = work.Laptop;
            halt = again = false;
            done = total = began = 0;
            result = ran = null;
            failed = null;
            problem = "";
            worker = new Thread(() =>
            {
                try { Auto.ByHand(job); }
                catch (OperationCanceledException) { }
                catch (Exception e)      // on a thread of its own it would end the app, and the music with it
                {
                    Log.Write("music " + e);
                    failed = "Music stopped: " + e.Message;
                }
            }) { Name = "music", IsBackground = true, Priority = ThreadPriority.BelowNormal };
            Fresh();      // before the worker writes what this reads
            worker.Start();
            timer.Interval = 200;
            timer.Start();
        }

        bool Go(int d, int of) { done = d; total = of; return !halt && !closed; }

        void Count() { Work(Counting, Recount); }

        void Recount()
        {
            result = work.Count(Go);
            failed = failed ?? result.Stop;
        }

        // The whole way with one press. And count again afterwards: that is the proof, and after a Stop or a fault it says what is left.
        void Sync(bool signIn)
        {
            if (worker != null) return;
            cancel = new CancellationTokenSource();
            Work(signIn ? SigningIn : Syncing, () =>
            {
                if (signIn && (failed = work.SignIn(cancel.Token)) == null) doing = Syncing;
                if (!halt && failed == null) Recount();      // the laptop learns its folders from it
                if (halt) failed = null;
                if (halt || failed != null || work.Links.Count == 0) return;
                ran = work.Run(answers, Go);
                failed = halt && !ran.Broken ? null : ran.Stop;
                doing = halt ? Counting : Checking;
                halt = false;
                Recount();
            });
        }

        // Something small, then count again. job: null, or why it did not work.
        void Do(string what, Func<string> job)
        {
            Work(what, () =>
            {
                failed = job();
                doing = Counting;
                Recount();
            });
        }

        void Analyse(string pick)
        {
            string[] can;
            if (work.Analysis(out can) == pick) return;
            work.Pick(pick);
            Fresh();
            Look();
        }

        void Look()
        {
            if (worker == null)
            {
                if (waits && !work.Picked) Fresh();      // Auto gave it to rekordbox
                if (work.Picked && questions.Count == 0 && !closed && !Prefs.Running())
                {
                    string was = problem;      // what was found and said before stays
                    Work(Switching, () => { failed = work.Switch() ?? was; result = found; });
                }
                else if (!Visible) { if (!work.Picked) timer.Stop(); }
                else if (questions.Count == 0 && work.Last != last && work.Waits == "") Count();      // Auto got through meanwhile
                else if (questions.Count == 0 && (work.Aside != aside || role && work.Brought != brought)) Fresh();
                return;
            }
            if (worker.IsAlive)
            {
                if (songs != work.Songs || shown != doing) Fresh();
                else Next();
                return;
            }
            worker.Join();
            worker = null;
            timer.Interval = 2000;
            doing = "";
            problem = again ? "" : failed ?? "";
            found = result != null && result.Stop == null && !halt ? result : null;
            if (result != null) { kept = result.Kept; keptBytes = result.KeptBytes; }
            if (ran != null && ran.Stop == null)
            {
                questions = ran.Questions;
                asked = 0;
                every.Open = false;
            }
            if (again) Count();
            else Fresh();
        }

        // ---- what he does ----

        void Ask(string id, string text, string keep, string change, string note = "")
        {
            questions = new List<MusicQuestion> { new MusicQuestion { Id = id, Text = text, Keep = keep, Change = change, ChangeNote = note } };
            asked = 0;
            Fresh();
        }

        // Not from a sync, but from a link here.
        bool Own { get { string id = questions[asked].Id; return id == Deleting || id == TakingOut || id == SigningOut; } }

        // How many in a row from here can have the same answer.
        int Alike { get { return questions.Skip(asked).TakeWhile(q => q.Keep == questions[asked].Keep).Count(); } }

        void Answer(bool yes)
        {
            string id = questions[asked].Id;
            if (Own)
            {
                questions = new List<MusicQuestion>();
                if (!yes) Fresh();
                else if (id == Deleting) Do(Deleting, () => work.DropKept(keptBytes));
                else if (id == TakingOut) Do(TakingOut, work.TakeOut);
                else Try(work.SignOut);
                return;
            }
            for (int n = every.Open ? Alike : 1; n > 0; n--) answers[questions[asked++].Id] = yes;
            every.Open = false;
            if (asked < questions.Count) { Fresh(); return; }
            questions = new List<MusicQuestion>();
            Sync(!work.SignedIn);
        }

        // Something is chosen anew: count again, or say why it did not work.
        void Try(Func<string> change)
        {
            string why;
            try { why = change(); }
            catch (IOException e) { why = e.Message; }
            catch (UnauthorizedAccessException e) { why = e.Message; }
            if (why == null)
            {
                found = null;
                again = halt = worker != null;
                if (worker == null) { problem = ""; Count(); return; }
            }
            else problem = why;
            Fresh();
        }

        void AddFolder()
        {
            string path = Pick();
            if (path == null) return;
            Try(() =>
            {
                List<MusicLink> all = work.Links;
                if (all.Exists(l => string.Equals(l.Pc, path, StringComparison.OrdinalIgnoreCase))) return "That folder is already in the list.";
                string name = Path.GetFileName(path.TrimEnd('\\')), free = name;
                if (name.Length == 0) return "Pick a folder, not a whole disk.";
                for (int n = 2; all.Exists(l => string.Equals(l.Name, free, StringComparison.OrdinalIgnoreCase)); n++) free = name + " " + n;
                all.Add(new MusicLink { Name = free, Pc = path, Laptop = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonMusic), "Pregame", free) });      // the laptop picks its own
                return work.Save(all);
            });
        }

        // On the PC a folder leaves the list and nothing else happens to it. On the laptop he picks another place for it.
        void Act(string name)
        {
            string path = work.Laptop ? Pick() : "";
            if (path == null) return;
            Try(() =>
            {
                List<MusicLink> all = work.Links;
                if (work.Laptop) all.Find(l => l.Name == name).Laptop = path;
                else all.RemoveAll(l => l.Name == name);
                return work.Save(all);
            });
        }

        // ---- what it says ----

        string Plain { get { return work.Laptop ? "Songs from your PC" : "Songs for your laptop"; } }

        static string Number(int n) { return n.ToString("N0", CultureInfo.InvariantCulture); }

        // As "8 songs, 120 MB".
        string Kept
        {
            get
            {
                double mb = Math.Max(1, Math.Round(keptBytes / 1048576.0));
                return Number(kept) + (kept == 1 ? " song, " : " songs, ") + (mb < 1000 ? mb + " MB" : (mb / 1024).ToString("0.0", CultureInfo.InvariantCulture) + " GB");
            }
        }

        // "" until enough songs are through to tell. ms: since the first one began.
        public static string Remaining(int done, int total, int ms)
        {
            if (done < 5 || ms < 10000 || done >= total) return "";
            int minutes = (int)Math.Ceiling((double)ms / done * (total - done) / 60000);
            return minutes < 2 ? "About a minute left" : "About " + minutes + " minutes left";
        }

        void Say(string text, string under, string state, Action press, float part = 0, string widest = null)
        {
            act = press;
            main.Set(text, under, part, press != null, widest);
            if (State == state && Part == part) return;
            State = state;
            Part = part;
            if (Changed != null) Changed();
        }

        // The big block: Sync, with what there is to do under it, or how far it is.
        void Next()
        {
            bool laptop = work.Laptop, first = !laptop && links.Count == 0;
            int d = done, of = total;
            if (closed) { Say("Finishing rekordbox", "A few seconds", Finishing, null); return; }
            if (questions.Count > 0) { Say("", "", "Needs an answer", null); return; }
            if (worker != null && !(first && doing == Counting))      // nothing to count yet: that only looks whether he is signed in
            {
                string verb = role ? "Getting " : "Sending ";
                if (halt) Say("Stopping", "", "Stopping", null);
                else if (doing == SigningIn) Say("Press Allow in your browser", "Google has opened a page there", "Waiting for Google", null);
                else if (work.Reading.Length > 0) Say(work.Reading, "The first time takes a few minutes", work.Reading, null);
                else if (doing == Counting) Say("Counting your songs", laptop || last.Length > 0 ? "" : "The first time takes a few minutes", "Counting", null);
                else if (doing == Deleting) Say("Deleting", "The songs kept for undo", "Deleting", null);
                else if (doing == Undoing) Say("Undoing", "The rekordbox settings from your PC", "Undoing", null);
                else if (doing == TakingOut) Say("Taking them out", "Keep rekordbox closed", "Taking out", null);
                else if (doing == Switching) Say("Switching", "How rekordbox analyses new songs", "Switching", null);
                else if (doing == Checking) Say("Checking", "Whether everything arrived", "Checking", null);
                else if (work.Step.Length > 0)
                {
                    if (step != work.Step || began == 0) { step = work.Step; began = Environment.TickCount; }
                    string left = Remaining(d, of, Environment.TickCount - began);
                    Say("Now rekordbox", left.Length > 0 ? left : step, "Now rekordbox", null, of == 0 ? 0 : Math.Max(0.001f, (float)d / of));
                }
                else if (of == 0) Say("Getting ready", "", "Getting ready", null);
                else
                {
                    if (began == 0) began = Environment.TickCount;
                    Say(verb + Number(d) + " of " + Number(of), d < of ? Remaining(d, of, Environment.TickCount - began) : "Now rekordbox", verb + Number(d) + " of " + Number(of), null,
                        Math.Max(0.001f, (float)d / of), verb + Number(of) + " of " + Number(of));
                }
                return;
            }
            Action<string, string, float> sync = (line, state, part) => Say("Sync", line, state, () => { answers.Clear(); Sync(!work.SignedIn); }, part);
            string news = found == null ? "" : Number(found.New) + " new song" + (found.New == 1 ? "" : "s");
            if (first) Say("Add a folder", "Pick one with songs in it. You can add more after that.", Plain, AddFolder);
            else if (!work.SignedIn) sync("Google asks you to sign in first", "Not signed in", 0);
            else if (found == null) sync("", problem.Length > 0 ? "Did not work" : Plain, 0);
            else if (found.New > 0) sync(news, news, 0);
            else if (laptop && links.Count == 0) sync("No songs yet. Press Sync on your PC first", "No songs yet", 0);
            else if (found.Missed) sync("Only the part for rekordbox is missing", "rekordbox part missing", 0);
            else if (laptop && !found.OnLaptop) sync("Your PC has sent changes", "Changes from your PC", 0);
            else if (found.OnLaptop) sync("Everything is on your laptop", "All on your laptop", 1);
            else sync("Everything is sent", "Sent", 1);
        }

        // Everything anew, for when something has changed.
        void Fresh()
        {
            bool laptop = work.Laptop, ask = questions.Count > 0, idle = worker == null && !ask, on = work.ByItself;
            arranging = true;
            last = work.Last;
            aside = work.Aside;
            taken = laptop ? work.Taken : "";
            brought = laptop ? work.Brought : "";
            shown = doing;
            links = work.Links;
            songs = work.Songs;
            Next();
            string warning = work.Warning, bad = warning.Length > 0 && problem != warning ? (warning + " " + problem).TrimEnd() : problem;      // the warning first, whatever else is wrong
            must = ask || bad.Length > 0;
            head = ask ? questions[asked].Text : bad.Length > 0 ? bad : links.Count == 0 && !laptop ? "Which songs?" : laptop ? "Music from your PC" : "Music for your laptop";
            note = ask ? (Own ? questions[asked].Id == SigningOut ? "at myaccount.google.com/permissions" : ""
                    : (questions.Count > 1 ? "Question " + (asked + 1) + " of " + questions.Count + ". " : "") + (work.Waits == "" ? "Everything else is done." : work.Waits))
                : last.Length > 0 || links.Count > 0 ? aside + (last.Length == 0 ? "Not synced yet." : last) + (idle && found != null && found.New == 0 ? (laptop || on ? "" : " Removed songs, or changed something in rekordbox? Press Sync.") : "")
                : (laptop ? "The songs you picked on your PC come here" : "The songs go to your laptop") + " through your own Google Drive, together with your playlists, hot cues and rekordbox settings.";
            AccessibleName = head;
            if (IsHandleCreated) AccessibilityNotifyClients(AccessibleEvents.NameChange, -1);

            if (ask)
            {
                MusicQuestion q = questions[asked];
                every.Text = every.AccessibleName = "Same answer for all " + Alike;
                keep.Set(q.Keep, q.KeepNote);
                change.Set(q.Change, q.ChangeNote, 0, false);
            }
            main.Visible = !ask;
            keep.Visible = change.Visible = ask;
            every.Visible = ask && Alike > 1;
            everywhere.Visible = ask && questions[asked].Id == SigningOut;
            stop.Visible = worker != null && !halt && doing != Deleting && doing != Undoing && doing != TakingOut && doing != Switching && (doing == SigningIn || laptop || links.Count > 0);
            stop.Text = stop.AccessibleName = doing == SigningIn ? "Cancel" : "Stop";
            bool can = idle || doing == Counting;      // a count begins again, a sync must not be pulled about
            add.Visible = !laptop && links.Count > 0;
            add.Enabled = computer.Enabled = can;
            google.Text = google.AccessibleName = !work.SignedIn ? "Sign in to Google" : problem.Length > 0 ? "Sign in again" : "Sign out";      // again: Google may have ended one that still looks good here
            google.Enabled = idle;
            // Before the first sync there is nothing to switch.
            way = !on && last.Length == 0 ? "" : !on ? "Changes wait until you press Sync." : laptop ? "Changes on your PC come here by themselves, while rekordbox is closed." : "Changes go to your laptop by themselves.";
            byItself.Visible = way.Length > 0;
            byItself.Text = on ? "Switch off" : "Switch on";
            byItself.AccessibleName = byItself.Text + " the automatic transfer";
            takeOut.Visible = laptop && work.CanTakeOut;
            takeOut.Enabled = idle;
            undo.Visible = taken.Length > 0;
            undo.Enabled = idle;
            drop.Visible = laptop && kept > 0;
            drop.Enabled = idle;
            pairs.Visible = found != null && found.Pairs.Count > 0;
            pairs.Text = pairs.AccessibleName = pairs.Open ? "Hide them" : "Show them";
            string[] modes;
            string mode = work.Analysis(out modes);
            waits = work.Picked;
            normal.Visible = dynamic.Visible = mode != null;
            normal.Enabled = doing != Switching && modes.Contains("Normal");
            dynamic.Enabled = doing != Switching && modes.Contains("Dynamic");
            normal.Open = mode == "Normal";
            dynamic.Open = mode == "Dynamic";
            analysis = (normal.Open || dynamic.Open ? "" : mode == "" ? "Pregame cannot tell what rekordbox is set to here. " : "rekordbox is set to " + mode + " here. ")
                + "For new songs. Songs already analysed keep their beat grid." + (waits ? " It waits until rekordbox is closed." : "") + (modes.Contains("Dynamic") ? "" : modes.Contains("Normal") ? " For Dynamic, first switch on \"Use high precision BeatGrid analysis\" in rekordbox's Preferences, under Analysis." : " Dynamic cannot be chosen here yet.");
            computer.Text = laptop ? "It is my PC" : "It is my laptop";
            computer.AccessibleName = "This computer is my " + (laptop ? "laptop" : "PC") + ". Change: " + computer.Text;

            string now = laptop + string.Join("\n", links.Select(l => l.Name + "\t" + l.Pc + "\t" + l.Laptop));
            if (now != known)
            {
                known = now;
                foreach (FolderRow r in rows) r.Dispose();
                rows.Clear();
                foreach (MusicLink l in links)
                {
                    string name = l.Name;
                    FolderRow r = new FolderRow(name, laptop ? l.Laptop : l.Pc, laptop ? "Change place" : "Remove") { TabIndex = 10 + rows.Count };
                    r.Act.Pressed += delegate { Act(name); };
                    rows.Add(r);
                    Controls.Add(r);
                }
            }
            foreach (FolderRow r in rows)
            {
                int n;
                r.Songs = songs.TryGetValue(r.Text, out n) ? Number(n) : "";
                r.Act.Enabled = can;
                r.Act.Visible = !laptop || last.Length == 0;      // moved later, rekordbox would not find its songs
            }
            arranging = false;
            PerformLayout();
        }

        // ---- layout ----

        protected override int Place(int width)
        {
            bool small = Page.Narrow(main), ask = questions.Count > 0;
            int up = AutoScrollPosition.Y, y = up, margin = Ui.S(small ? 14 : 24), line = Ui.S(Link.Tall), edge = width - margin + Ui.S(10), between = Ui.S(9);
            print.Clear();

            back.Place(0, 0);
            float room = edge - back.Width - margin - Ui.S(16), least = Ui.F(small ? 17 : 22);
            headSize = Ui.F(small ? 24 : 36);
            headSize = Math.Min(headSize, Math.Max(least, headSize * room / Math.Max(1, Ui.Width(head, Cut.Bold, headSize))));
            headLines = new List<string> { head };
            if (Ui.Width(head, Cut.Bold, headSize) > room + 1) headLines = Ui.Wrap(head, Cut.Bold, headSize = Ui.F(17), room, 6);
            headHigh = Math.Max(Ui.S(small ? 50 : 56), headLines.Count * Ui.S(20) + Ui.S(16));
            back.OnWhite = must;
            back.Location = new Point(edge - back.Width, y + (Ui.S(small ? 50 : 56) - line) / 2);
            y += headHigh + (must ? Ui.S(6) : 0);

            int high = small ? Ui.S(100) : Math.Max(Ui.S(120), Height * (rows.Count == 0 ? 30 : 22) / 100), half = small ? width : (width - Ui.S(6)) / 2;
            main.SetBounds(0, y, width, high);
            keep.SetBounds(0, y, half, high);
            if (small && ask) y += high + Ui.S(6);
            change.SetBounds(small ? 0 : width - half, y, half, high);
            y += high + Ui.S(6);

            int x = margin;
            foreach (Link l in new Link[] { stop, every, everywhere }) if (l.Visible) x = l.Place(margin - Ui.S(10), y) + Ui.S(4);
            List<string> words = Ui.Wrap(note, Cut.Narrow, Ui.F(15), width - margin - x, 9);
            for (int i = 0; i < words.Count; i++) print.Say(words[i], Ui.Grey, x, y - up + line / 2f + i * Ui.S(20));
            y += line + (words.Count - 1) * Ui.S(20) + between;

            bool two = pairs.Visible;
            int below = small ? line * 2 + 2 : line + 1;
            List<string> grid = normal.Visible ? Ui.Wrap(analysis, Cut.Narrow, Ui.F(15), width - margin * 2, 9) : new List<string>();
            int gridHigh = grid.Count == 0 ? 0 : line + grid.Count * Ui.S(20) + between;
            if (rows.Count > 0)
            {
                print.Line(0, y - up - between / 2 - 1, width);
                print.Say("Folder", Ui.Grey, margin, y - up + Ui.S(16));
                if (!small) print.Say(work.Laptop ? "Where on this laptop" : "Where on this PC", Ui.Grey, FolderRow.Where(width), y - up + Ui.S(16));
                print.Say("Songs", Ui.Grey, width - margin + Ui.S(6) - Print.Wide("Songs"), y - up + Ui.S(16));
                y += Ui.S(32);
                int left = Height - (y - up) - below - (add.Visible ? line : 0) - (two ? line : 0) - (way.Length > 0 ? line : 0) - (brought.Length > 0 ? line : 0) - (undo.Visible ? line : 0) - (drop.Visible ? line : 0) - gridHigh - rows.Count * between;
                int tall = small ? Ui.S(60) + line : Math.Max(line, Math.Min(Ui.S(84), left / rows.Count));
                foreach (FolderRow r in rows)
                {
                    r.SetBounds(0, y, width, tall);
                    r.PerformLayout();      // its link comes and goes, and its letters depend on ours
                    y += tall + between;
                    if (r != rows[rows.Count - 1] || add.Visible || way.Length > 0 || brought.Length > 0 || undo.Visible || drop.Visible || gridHigh > 0 || y - up < Height - below) print.Line(0, y - up - between / 2 - 1, width);      // the last thing has a line of its own
                }
            }
            if (add.Visible) y = Below(add, margin - Ui.S(10), y);
            if (two)
            {
                int n = found.Pairs.Count;
                string say = (n == 1 ? "1 song has two versions." : n + " songs have two versions.") + (small ? "" : " Both go to your laptop.");
                y = Below(pairs, print.Say(say, Ui.White, margin, y - up + line / 2f, Cut.Text), y);
                if (pairs.Open) y = Versions(y, up, width, margin, small);
            }

            if (way.Length > 0) y = Quiet(way, byItself, y, up, width, margin);
            if (brought.Length > 0) y = Quiet(brought, takeOut, y, up, width, margin);
            if (undo.Visible) y = Quiet(taken, undo, y, up, width, margin);
            if (drop.Visible) y = Quiet("Kept for undo: " + Kept + ".", drop, y, up, width, margin);

            if (gridHigh > 0)
            {
                x = print.Say("Analysis on this computer", Ui.White, margin, y - up + line / 2f, small ? Cut.Narrow : Cut.Text);
                dynamic.Place(normal.Place(x + Ui.S(4), y), y);
                for (int i = 0; i < grid.Count; i++) print.Say(grid[i], Ui.Grey, margin, y - up + line + Ui.S(10) + i * Ui.S(20));
                y += gridHigh;
            }

            // the quiet things, at the bottom of the window or under all of it
            y = Math.Max(y, up + Height - below);
            print.Line(0, y - up, width);
            x = print.Say("This computer is my " + (work.Laptop ? "laptop" : "PC"), Ui.White, margin, y - up + 1 + line / 2f, Cut.Text);
            computer.Place(x, y + 1);
            if (small)
            {
                y += line + 1;
                print.Line(0, y - up, width);
                x = margin;
            }
            else
            {
                x = width * 46 / 100;
                print.Line(x - Ui.S(18), y - up, 1, line + 1);
            }
            x = print.Say(work.SignedIn ? "Google Drive: signed in" : "Google Drive", Ui.White, x, y - up + 1 + line / 2f, Cut.Text);
            google.Place(x, y + 1);
            Invalidate();
            return y + line + 1 - up;
        }

        // Quiet words with their link behind them; long ones wrap beside it.
        int Quiet(string text, Link link, int y, int up, int width, int margin)
        {
            link.Place(0, 0);
            int x = margin, line = Ui.S(Link.Tall);
            List<string> words = Ui.Wrap(text, Cut.Narrow, Ui.F(15), width - margin * 2 - link.Width, 99);
            for (int i = 0; i < words.Count; i++) x = Math.Max(x, print.Say(words[i], Ui.Grey, margin, y - up + line / 2f + i * Ui.S(20)));
            return Below(link, x, y) + (words.Count - 1) * Ui.S(20);
        }

        static int Below(Link link, int x, int y)
        {
            link.Place(x, y);
            return link.Bottom;
        }

        // The songs that may be one: beside each other, on a phone under each other.
        int Versions(int y, int up, int width, int margin, bool small)
        {
            int second = small ? margin : FolderRow.Where(width), step = Ui.S(small ? 20 : 28);
            float wide = Ui.Width("same sound, other title", Cut.Narrow, Ui.F(15)), room = small ? width - margin * 2 : second - margin - Ui.S(16);
            foreach (Pair p in found.Pairs)
            {
                y += Ui.S(small ? 6 : 0);
                print.Say(Ui.Trim(p.First, Cut.Narrow, Ui.F(15), room), Ui.White, margin, y - up + step / 2f);
                if (small) y += step;
                print.Say(Ui.Trim(p.Second, Cut.Narrow, Ui.F(15), small ? room : width - margin - wide - Ui.S(16) - second), Ui.White, second, y - up + step / 2f);
                if (small) y += step;
                print.Say(p.SameAudio ? "same sound, other title" : "same title, other sound", Ui.Grey, small ? margin : width - margin - wide, y - up + step / 2f);
                y += step;
            }
            return y + Ui.S(9);
        }

        // True: the app is ending, so whatever runs is asked to stop. False: another app called the shutdown off.
        public bool Ending
        {
            set
            {
                closed = value;
                if (value) { halt = true; cancel.Cancel(); }
                Fresh();
            }
        }

        // Whatever runs is asked to stop, which takes it a second at most; rclone ends with it.
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                closed = true;
                cancel.Cancel();
                if (worker != null) worker.Join(3000);
                timer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
