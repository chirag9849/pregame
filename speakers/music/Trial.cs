// Songs written into the laptop's rekordbox library as Sync does it, without the app: 6 as a test, or all of them. The songs
// lie on the laptop already, below the folder given to the program: their rows point there, and no song file is written, moved or deleted.
// The kit beside the program, made by LibraryTest kit: test.songs, songs.txt (size, MD5, place of each song), carried\.
// All songs: the app's own library.songs as test.songs. What was done is noted under the program's name, so each kit has its own.
// csc /target:winexe /out:"Pregame test.exe" (or "Pregame songs.exe") Library.cs Music.cs Trial.cs      (e_sqlcipher.dll beside it)
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace RaveSpeakers
{
    sealed class Trial : Form
    {
        static readonly Color Back = Color.FromArgb(18, 18, 22), Fore = Color.FromArgb(235, 235, 240), Accent = Color.FromArgb(120, 90, 255);

        readonly string kit, pioneer, library, share, songs, state;
        readonly TableLayoutPanel page = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoScroll = true, Padding = new Padding(32) };
        readonly Label status = new Label { AutoSize = true, Margin = new Padding(0, 16, 0, 16) };
        readonly Button start = Big("Start the test"), remove = Big("Take the songs out again");
        Thread work;
        volatile bool stop, stays;       // stays: nothing was done, so the page and said.txt stay too

        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main(string[] args)
        {
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            string data = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string library, share;
            Library.Find(data, out library, out share);
            bool first;
            string name = Path.GetFileNameWithoutExtension(Application.ExecutablePath);
            using (new Mutex(true, "Pregame test", out first))
                if (first) Application.Run(new Trial(AppDomain.CurrentDomain.BaseDirectory, Path.Combine(data, "Pioneer"), library, share, args.FirstOrDefault(), Path.Combine(data, name)));
                else MessageBox.Show("Pregame test is open already.");
        }

        internal Trial(string kit, string pioneer, string library, string share, string songs, string state)
        {
            this.kit = kit; this.pioneer = pioneer; this.library = library; this.share = share; this.songs = songs; this.state = state;
            Text = "Pregame test"; BackColor = Back; ForeColor = Fore; Font = new Font("Segoe UI", 12);
            WindowState = FormWindowState.Maximized; ClientSize = new Size(1200, 800);
            page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            Controls.Add(page);
            start.Click += (s, e) => Run(Begin);
            remove.Click += (s, e) => Run(TakeOut);
            string missing = Missing();
            if (missing != null) Message(missing, false);
            else Show(File.Exists(Said) ? File.ReadAllText(Said) : "");
        }

        // The last message, kept while the test songs are in the library: it decides the page, also after a crash.
        string Said { get { return Path.Combine(state, "said.txt"); } }
        internal const string Unfinished = "The test was started but did not finish, so there is nothing to look at yet. Press the button, then start again.";
        const string NotBack = "Stop: do not open rekordbox and send a picture of this page. ";

        // Started from inside a zip, Windows unpacks only the program.
        string Missing()
        {
            return !new[] { "test.songs", "songs.txt", "e_sqlcipher.dll" }.All(f => File.Exists(Path.Combine(kit, f))) || !Directory.Exists(Path.Combine(kit, @"carried\PIONEER"))
                ? "Unpack the whole folder first, then start it from there."
                : Directory.Exists(songs) ? null : "Start it with the folder that holds the songs on this laptop, like this:  \"Pregame test.exe\" \"D:\\example\\Music\"";
        }

        // ---- the pages

        void Show(string said)
        {
            if (!File.Exists(Said)) First();
            else if (said.StartsWith("Done:")) Look();
            else { Message(said, !said.StartsWith(NotBack)); return; }
            status.Text = said;
        }

        void Message(string said, bool mayRemove)
        {
            Clear();
            Wide(said, 18);
            if (mayRemove) Wide(remove);
            Wide(status);
        }

        void First()
        {
            Clear();
            Wide(File.ReadLines(Path.Combine(kit, "songs.txt")).Count() + " songs into this laptop's rekordbox", 22);
            Wide("First look in rekordbox: Preferences > CLOUD > LIBRARY SYNC. Cloud Library Sync must be off. Then close rekordbox.", 14);
            Wide("The button below\n" +
                "1.  copies this laptop's whole Pioneer folder (library, analysis, settings) to " + state + " and checks the copy\n" +
                "2.  writes the songs into the library, in their playlists, and checks them\n\n" +
                "The songs play from where they are, in " + songs + ". No song file is copied, moved or deleted.\n" +
                "Your own songs, playlists and hot cues stay as they are. A song that you have in another folder too is in rekordbox twice until you take these songs out.\n" +
                "If anything goes wrong, the library is put back by itself.");
            Wide(start); Wide(status);
        }

        void Look()
        {
            Clear();
            Wide("Now look in rekordbox", 22); Wide(status);
            Wide("1.  Open rekordbox.\n2.  Click the new playlists.\n3.  Load the songs in this list and compare. Tick what is right, then take a picture of this page.");
            FlowLayoutPanel ticks = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown };
            foreach (string q in new[] { "All hot cues are there, on the pads and at the times in the list", "Hot cues have the colour they have on the PC",
                "The beat grid sits on the beats", "The key is shown", "The waveform is there at once, no analysis starts", "Still the same after closing and opening rekordbox" })
                ticks.Controls.Add(new CheckBox { Text = q, AutoSize = true });
            page.Controls.Add(Words(string.Join("\n", Library.CueList(Path.Combine(kit, "test.songs")).OrderByDescending(s => s.Value.Length).Take(12).Select(s => s.Key + "\n     " + s.Value)), 12));
            page.Controls.Add(ticks);
            Wide(remove);
        }

        // ---- the work, on its own thread

        void Run(Func<string> job)
        {
            start.Enabled = remove.Enabled = false; stop = false;
            work = Library.Work(() =>
            {
                string said = Missing();
                stays = said != null;
                if (!stays)
                {
                    try { said = job(); }
                    catch (Exception e) { said = e.Message; }
                }
                if (stays)
                {
                    string kept = File.Exists(Said) ? File.ReadAllText(Said) : "";
                    if (kept.StartsWith("Done:")) said += "\n" + kept;
                }
                else
                {
                    string copy = !Directory.Exists(state) ? null : Copies().OrderBy(d => d, StringComparer.Ordinal).LastOrDefault();
                    if (copy != null) said += "\nThe copy of this laptop's Pioneer folder is in " + copy +
                        (File.Exists(Said) ? "." : ". You can delete it once rekordbox opens fine.");
                    try { if (File.Exists(Said)) File.WriteAllText(Said, said); }
                    catch (IOException) { }           // the page still says it
                }
                BeginInvoke((Action)(() =>
                {
                    work = null; start.Enabled = remove.Enabled = true;
                    if (stop) { Close(); return; }
                    if (!stays) { Show(said); return; }
                    status.Text = said;
                    page.ScrollControlIntoView(status);
                }));
            });
        }

        bool Tell(string what, int done, int of)
        {
            BeginInvoke((Action)(() => status.Text = what + (done > 0 ? " " + done + " of " + of : "") + "..."));
            return !stop;
        }

        string[] Copies() { return Directory.GetDirectories(state, "Pioneer folder *"); }

        // Each file is read back and compared. A library or analysis folder that he moved out of the Pioneer folder comes along; of the
        // library's folder only its own files, as anything may lie below it.
        void CopyPioneer()
        {
            Directory.CreateDirectory(state);
            // Its name is shorter than the final one: rekordbox's web cache has paths that are near Windows' limit already.
            string done = Path.Combine(state, "Pioneer folder " + DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss.fff")), to = Path.Combine(state, "unfinished");
            if (Directory.Exists(to)) DeleteCopy(to);
            Dictionary<string, string> files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);      // to, by from
            Action<string, string, SearchOption> add = (dir, name, how) =>
            {
                if (Directory.Exists(dir)) foreach (string f in Directory.GetFiles(dir, "*", how))
                    if (!files.ContainsKey(f))
                    {
                        string below = name + f.Substring(dir.TrimEnd('\\').Length);
                        Path.GetFullPath(Path.Combine(done, below));      // throws when it is too long: now, not after thousands of files
                        files[f] = Path.Combine(to, below);
                    }
            };
            add(pioneer, "Pioneer", SearchOption.AllDirectories);
            add(share, "share", SearchOption.AllDirectories);
            add(library, "library", SearchOption.TopDirectoryOnly);
            long size = files.Keys.Sum(f => new FileInfo(f).Length);
            Library.Room(size, state, share, library);
            try
            {
                int i = 0;
                foreach (var f in files)
                {
                    if (!Tell("Copying the Pioneer folder", i++, files.Count)) throw new OperationCanceledException();
                    Directory.CreateDirectory(Path.GetDirectoryName(f.Value));
                    File.Copy(f.Key, f.Value);
                    File.SetAttributes(f.Value, FileAttributes.Normal);
                    if (Library.Md5(File.ReadAllBytes(f.Value)) != Library.Md5(File.ReadAllBytes(f.Key)))
                        throw new IOException("The copy of the Pioneer folder is not the same (" + f.Key + "). Nothing was changed.");
                }
                Directory.Move(to, done);
            }
            catch { if (Directory.Exists(to)) DeleteCopy(to); throw; }
        }

        // Windows deletes no read-only file.
        static void DeleteCopy(string dir)
        {
            foreach (string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal);
            Directory.Delete(dir, true);
        }

        string Begin()
        {
            Library.Closed();
            string[][] list = File.ReadAllLines(Path.Combine(kit, "songs.txt")).Select(l => l.Split('\t')).ToArray();
            List<string> wrong = new List<string>();
            foreach (string[] s in list)
            {
                Tell("Checking the songs", 0, 0);
                FileInfo f = new FileInfo(Path.Combine(songs, s[2]));
                if (!f.Exists) wrong.Add(s[2] + " is not there");
                else if (f.Length.ToString() != s[0] || Library.Md5Of(f.FullName) != s[1]) wrong.Add(s[2] + " is not the same file as on the PC");
            }
            if (wrong.Count > 0) return "Nothing was changed. In " + songs + ":\n" + string.Join("\n", wrong) + "\n";
            if (File.Exists(Path.Combine(library, "master.db"))) CopyPioneer();      // without one, Snapshot says so
            // Sync takes a song that he has in another folder for the same one. Here it stays as it is, and the test song comes beside it: Import
            // does so with every song whose number is in the bundle's list, so his go into the list too.
            string reading = Path.Combine(state, "reading"), bundle = Path.Combine(state, "test.songs");
            string[] lines = Library.Lines(Path.Combine(kit, "test.songs")).ToArray();
            Library.Snapshot(library, reading);
            using (Db db = new Db(Path.Combine(reading, "master.db")))
                lines[0] = lines[0].Replace("\"Ids\":[", "\"Ids\":[" + string.Concat(db.Rows("select ID from djmdContent").Select(s => "\"" + s["ID"] + "\",")));
            File.WriteAllLines(bundle, lines);
            File.WriteAllText(Said, Unfinished);
            LibraryResult r = new Library(library, share, state).Import(bundle, Path.Combine(kit, "carried"),
                list.Select(s => s[2].Split('/')[0]).Distinct().ToDictionary(d => d, d => Path.Combine(songs, d)), new Dictionary<string, bool>(), Tell);
            File.Delete(bundle);
            if (r.Stop != null)
            {
                if (r.Written) return NotBack + r.Stop;
                File.Delete(Said);
                return r.Stop;
            }
            return "Done: " + r.Added + " of " + list.Length + " songs are new in the library, and checked." +
                (r.Matched.Count == 0 ? "" : "\nOn this laptop already (what they had of their own, hot cues or a beat grid, stays): " +
                    string.Join(", ", r.Matched.Select(Path.GetFileNameWithoutExtension)) + ".") +
                (r.Skipped.Count == 0 ? "" : "\nNot brought: " + string.Join("; ", r.Skipped) + ".");
        }

        // Only the rows that Begin added; the song files are his, and so is a song he changed in rekordbox since.
        string TakeOut()
        {
            LibraryResult r = new Library(library, share, state).Undo();
            if (r.Stop != null)
            {
                stays = !r.Written;
                return (stays ? "" : NotBack) + r.Stop;
            }
            File.Delete(Said);
            string[] his = r.LaptopCues.Select(s => s + ": you changed its hot cues").Concat(r.Skipped).ToArray();
            return "The test songs are out of rekordbox" + (his.Length == 0 ? "" : ", but not these: " + string.Join("; ", his)) + ". The song files are where they were.";
        }

        // The window waits for a running job, so that the program never ends inside a write.
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (work != null) { stop = true; e.Cancel = true; status.Text = "Closing in a moment..."; }
            base.OnFormClosing(e);
        }

        // ---- layout

        void Clear() { page.Controls.Clear(); status.Text = ""; }

        void Wide(Control c) { page.Controls.Add(c); page.SetColumnSpan(c, 2); }
        void Wide(string text, int size = 12) { Wide(Words(text, size)); }

        static Label Words(string text, int size)
        {
            return new Label { Text = text, AutoSize = true, UseMnemonic = false, Font = new Font(size > 12 ? "Segoe UI Semibold" : "Segoe UI", size),
                Margin = new Padding(0, size > 12 ? 14 : 4, 24, 4) };
        }

        static Button Big(string text)
        {
            Button b = new Button { Text = text, AutoSize = true, FlatStyle = FlatStyle.Flat, BackColor = Accent, ForeColor = Color.White,
                Padding = new Padding(20, 8, 20, 8), Margin = new Padding(0, 20, 0, 0), Font = new Font("Segoe UI Semibold", 14) };
            b.FlatAppearance.BorderSize = 0;
            return b;
        }
    }
}
