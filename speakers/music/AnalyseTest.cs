// Analyse.cs with a pretend rekordbox: a window with its menu names, Windows' real file window behind Import Track, and a copy of his
// library that it writes to as rekordbox does. All of it on a desktop of its own, that nobody sees. One line per check; the exit code is the number of failures.
// csc /main:AnalyseTest /out:C:\temp\pregame-tests\music\auto-analysis\test\AnalyseTest.exe Analyse.cs AnalyseTest.cs Library.cs Music.cs      (e_sqlcipher.dll beside it)
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using RaveSpeakers;

static class AnalyseTest
{
    const string Root = @"C:\temp\pregame-tests\music\auto-analysis\test", Fake = Root + @"\FakeRekordbox.exe", Log = Root + @"\log.txt", Got = Root + @"\got.txt",
        Data = Root + @"\appdata", Master = Data + @"\Pioneer\rekordbox\master.db";
    static int failures;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Startup { public int Size; public string R, Desktop, Title; public int X, Y, W, H, Cx, Cy, Fill, Flags; public short Show, R2; public IntPtr R3, In, Out, Error; }
    [StructLayout(LayoutKind.Sequential)] struct Started { public IntPtr Process, Thread; public int Id, ThreadId; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateDesktop(string name, IntPtr device, IntPtr mode, int flags, int access, IntPtr security);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CreateProcess(string app, StringBuilder line, IntPtr p, IntPtr t, bool inherit, int flags, IntPtr env, string dir, ref Startup s, out Started made);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string kind, string title);
    [DllImport("kernel32.dll")] static extern int WaitForSingleObject(IntPtr handle, int ms);
    [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr process, out int code);

    [STAThread]
    static int Main(string[] args)
    {
        if (Process.GetCurrentProcess().ProcessName == "FakeRekordbox") { Application.Run(new Pretend(File.ReadAllText(Root + @"\mode.txt"))); return 0; }
        if (args.Length > 0) { Checks(); return failures; }
        File.Delete(Log);
        if (CreateDesktop("analyse-test", IntPtr.Zero, IntPtr.Zero, 0, 0x10000000, IntPtr.Zero) == IntPtr.Zero) throw new Win32Exception();
        Startup s = new Startup { Desktop = "analyse-test" };
        s.Size = Marshal.SizeOf(s);
        Started made;
        const int belowNormal = 0x4000;
        if (!CreateProcess(null, new StringBuilder("\"" + Root + "\\AnalyseTest.exe\" inside"), IntPtr.Zero, IntPtr.Zero, false, belowNormal, IntPtr.Zero, Root, ref s, out made)) throw new Win32Exception();
        int code = 99;
        if (WaitForSingleObject(made.Process, 900000) == 0) GetExitCodeProcess(made.Process, out code);
        else Process.GetProcessById(made.Id).Kill();
        foreach (Process p in Process.GetProcessesByName("FakeRekordbox")) { p.Kill(); Console.WriteLine("a pretend rekordbox was left"); }
        Console.WriteLine(File.ReadAllText(Log) + "failures " + code);
        return code;
    }

    static void Check(bool ok, string text)
    {
        File.AppendAllText(Log, (ok ? "ok    " : "FAIL  ") + DateTime.Now.ToString("mm:ss ") + text + "\r\n");
        if (!ok) failures++;
    }

    static List<LibrarySong> Songs(string set, int n)
    {
        return Enumerable.Range(1, n).Select(i =>
        {
            string file = Root + @"\songs\" + (i % 3 == 0 ? @"other folder\" : "") + set + " " + i + ", it's (Mix) & नया ü.mp3";
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, "x");
            return new LibrarySong { File = file, To = "Set/" + set + i, Playlist = "Set" };
        }).ToList();
    }

    static bool Until(Func<bool> done, int seconds = 300)
    {
        for (int i = 0; i < seconds * 20; i++) { if (done()) return true; Thread.Sleep(50); }
        return false;
    }

    static bool Open { get { Process[] all = Process.GetProcessesByName("FakeRekordbox"); return all.Length > 0; } }
    static int In(List<LibrarySong> songs)
    {
        try { Library.Snapshot(Path.GetDirectoryName(Master), Root + @"\look"); } catch (IOException) { return -1; }      // it is being written
        using (Db db = new Db(Root + @"\look\master.db")) {
            List<string> done = db.Rows(Analyse.Done).Select(r => (string)r["FolderPath"]).ToList();      // a song that is there twice counts as none
            return songs.Count(s => done.Count(d => d == s.File.Replace('\\', '/')) == 1);
        }
    }
    static void Mode(string mode) { File.WriteAllText(Root + @"\mode.txt", mode); File.Delete(Got); }
    static void CloseFake() { foreach (Process p in Process.GetProcessesByName("FakeRekordbox")) p.Kill(); Until(() => !Open); }

    static void Checks()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Master));
            string library, share;
            Library.Find(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), out library, out share);
            Library.Snapshot(library, Path.GetDirectoryName(Master));
            File.Copy(Root + @"\AnalyseTest.exe", Fake, true);
            File.Delete(Root + @"\tried.txt");
            Analyse.Name = "FakeRekordbox"; Analyse.Look = 300;
            Analyse a = new Analyse(Data, Root + @"\reading", Root + @"\tried.txt", () => Fake);

            Mode("asks");
            List<LibrarySong> songs = Songs("first", 210);
            string known;
            using (Db db = new Db(Master)) known = (string)db.Value("select FolderPath from djmdContent where Analysed=105 and FolderPath like 'E:/%' limit 1");
            songs[4].To = "Set/twin"; songs.Add(new LibrarySong { File = known.Replace('/', '\\'), To = "Set/twin" });
            songs.Add(new LibrarySong { File = Root + @"\songs\picture.jpg", To = "Set/picture" });
            Stopwatch w = Stopwatch.StartNew();
            a.Start(songs);
            Check(Until(() => a.Says.StartsWith("rekordbox is analysing") || !a.Working) && File.Exists(Got), "rekordbox opens, its question at the start is waited for, and the songs go in (" + w.Elapsed.TotalSeconds.ToString("0.0") + " s). " + a.Says);
            Check(Until(() => a.Says == "") && Until(() => !Open), "all analysed, and the rekordbox that we opened is closed. " + a.Says);
            string[] got = File.Exists(Got) ? File.ReadAllLines(Got) : new string[0];
            Check(got.Length == 209 && !got.Contains(songs[4].File) && In(songs.Take(210).Where(s => s.To != "Set/twin").ToList()) == 209, "209 songs of two folders, each once, not the one whose twin is analysed, nor a picture: " + got.Length);
            Check(!Directory.Exists(Root + @"\reading"), "the copy of the library is gone");

            Mode("plain");
            a.Start(songs);
            Thread.Sleep(2000);
            Check(!Open && a.Says == "", "nothing new: rekordbox is not opened");

            using (Process.Start(Fake)) { }
            Until(() => Open);
            List<LibrarySong> second = Songs("second", 3);
            a.Start(second);
            Check(Until(() => a.Says.Contains("when you close rekordbox")), "his own rekordbox is open: " + a.Says);
            Thread.Sleep(2000);
            Check(!File.Exists(Got), "and is not touched");
            CloseFake();
            Check(Until(() => In(second) == 3) && Until(() => a.Says == "" && !Open), "closed: they go in by themselves. " + a.Says);

            Mode("slow");
            List<LibrarySong> third = Songs("third", 3), more = Songs("more", 2);
            a.Start(third);
            Until(() => a.Says.StartsWith("rekordbox is analysing"));
            a.Start(third.Concat(more).ToList());
            Check(Until(() => In(third) == 3 && In(more) == 2) && Until(() => a.Says == "" && !Open), "songs that come meanwhile go in after it, in a rekordbox of their own. " + a.Says);

            Mode("mine");
            List<LibrarySong> fourth = Songs("fourth", 2);
            a.Start(fourth);
            Check(Until(() => In(fourth) == 2) && Until(() => a.Says == "") && Open, "he took its window up: it stays open");
            CloseFake();

            Mode("played");
            List<LibrarySong> twelfth = Songs("twelfth", 2);
            a.Start(twelfth);
            Check(Until(() => !a.Working) && a.Says == "" && In(twelfth) == 2 && Open, "he had its window up for a while and put it down again: it stays open. " + a.Says);
            CloseFake();

            Mode("quits");
            a.Start(Songs("fifth", 2));
            Check(Until(() => a.Says.Contains("was closed too early") && a.Says.Contains("fifth 1") && a.Says.Contains("fifth 2")), a.Says);
            Mode("off");
            a.Start(Songs("sixth", 1));
            Check(Until(() => a.Says.Contains("does not go on") && a.Says.Contains("sixth 1")), a.Says);
            CloseFake();

            Mode("one bad");
            List<LibrarySong> ninth = Songs("ninth", 3);
            a.Start(ninth);
            Check(Until(() => !a.Working) && a.Says == "Not analysed yet: " + Path.GetFileName(ninth[0].File) + ". In rekordbox, right-click it and choose Analyze Track." && In(ninth) == 2 && Until(() => !Open), "one of three cannot be read: " + a.Says);
            a.Start(ninth);
            Check(Until(() => !a.Working) && a.Says == "" && !Open, "the next Sync does not open rekordbox for it, and says nothing. " + a.Says);
            File.AppendAllText(ninth[0].File, "mended");
            Mode("plain");
            a.Start(ninth);
            Check(Until(() => !a.Working) && a.Says.Contains("Not analysed yet: ninth 1") && !File.Exists(Got) && Until(() => !Open), "the file was changed: rekordbox has it, so it is named again and not given. " + a.Says);

            Mode("half");
            List<LibrarySong> half = Songs("half", 1);
            a.Start(half);
            Check(Until(() => !a.Working) && a.Says.Contains("closed too early") && a.Says.Contains("half 1") && In(half) == 0, "closed when the song was half done, status 72: " + a.Says);
            Mode("goes on");
            a.Start(half);
            Check(Until(() => !a.Working) && a.Says == "" && In(half) == 1 && File.ReadAllLines(Got).SequenceEqual(new[] { "OK" }), "the next Sync says OK to its question about it, which finishes it, and does not give it again. " + a.Says);

            Mode("off");
            List<LibrarySong> tenth = Songs("tenth", 1);
            a.Start(tenth);
            Check(Until(() => !a.Working) && a.Says.Contains("does not go on"), "the only song, first try: " + a.Says);
            CloseFake();
            a.Start(tenth);
            Check(Until(() => !a.Working) && a.Says.Contains("Not analysed yet: tenth 1") && File.ReadAllLines(Got).Length == 1 && Until(() => !Open), "second try, not given again: " + a.Says);
            a.Start(tenth);
            Check(Until(() => !a.Working) && a.Says == "" && !Open, "no third one. " + a.Says);

            Mode("refuses");
            a.Start(Songs("seventh", 5));
            Check(Until(() => a.Says.Contains("did not take") && a.Says.Contains("seventh 1") && a.Says.Contains("and 2 more")) && !File.Exists(Got), a.Says);
            Check(FindWindow("#32770", "Import Track") == IntPtr.Zero && Open, "and no file window or question of it is left open");
            CloseFake();
            Mode("no menu");
            Analyse.Patience = 8;
            a.Start(Songs("eighth", 1));
            Check(Until(() => a.Says.Contains("did not take") && a.Says.Contains("eighth 1")), "its menu does not answer: " + a.Says);
            CloseFake();
            Mode("other question");
            a.Start(Songs("eleventh", 1));
            Check(Until(() => a.Says.Contains("Perhaps it asks something") && a.Says.Contains("eleventh 1")) && Open && !File.Exists(Got), "another question with an OK is not answered: " + a.Says);
            CloseFake();
        }
        catch (Exception e) { Check(false, e.ToString()); }
        finally { foreach (string copy in new[] { Path.GetDirectoryName(Master), Root + @"\look" }) Library.Drop(copy); }      // they hold his sign-in
    }

    sealed class Pretend : Form
    {
        readonly string mode;
        readonly Db db = new Db(Master);           // open from start to end, as the real one has it: opened just while a copy is made, it would fail

        public Pretend(string mode)
        {
            this.mode = mode;
            db.Run("pragma synchronous=off");      // a busy disk made each row wait
            Text = "rekordbox"; Width = 900; Height = 600;
            MenuStrip bar = new MenuStrip();
            ToolStripMenuItem file = new ToolStripMenuItem("File"), import = new ToolStripMenuItem("Import"), track = new ToolStripMenuItem("Import Track");
            if (mode != "no menu") bar.Items.Add(file);
            file.DropDownItems.Add(import); import.DropDownItems.Add(track);
            import.DropDownItems.Add("Import Folder");
            Controls.Add(bar);
            track.Click += (s, e) => BeginInvoke((Action)Import);
            if (mode == "asks") Shown += (s, e) =>
            {
                Form asks = new Form { Text = "What is new" };
                asks.Shown += (s2, e2) => { var t = new System.Windows.Forms.Timer { Interval = 2500, Enabled = true }; t.Tick += (s3, e3) => asks.Close(); };
                asks.ShowDialog(this);
            };
            if (mode == "goes on" || mode == "other question") Shown += (s, e) =>
            {
                Form asks = new Form();
                Button ok = new Button { Text = "OK", Top = 60 }, cancel = new Button { Text = "Cancel", Top = 90 };
                ok.Click += (s2, e2) => { File.AppendAllText(Got, "OK\r\n"); asks.Close(); Work(null); };
                asks.Controls.AddRange(new Control[] { new Label { Text = "Analysis Setting", AutoSize = true, Top = 20 }, new Label { Text = mode == "goes on" ? "Auto Analysis is starting." : "Analysis of all tracks is starting.", AutoSize = true }, ok, cancel });
                asks.ShowDialog(this);
            };
        }

        void Import()
        {
            string[] files;
            using (OpenFileDialog d = new OpenFileDialog { Title = "Import Track", Multiselect = true, Filter = "Music|*.mp3" })
            {
                if (mode == "refuses") d.FileOk += (s, e) => { e.Cancel = true; MessageBox.Show(this, "Not these.", "Import Track"); };
                if (d.ShowDialog(this) != DialogResult.OK) return;
                files = d.FileNames;
            }
            File.AppendAllLines(Got, files);
            Work(files);
        }

        // null: the songs that were left half done. A file that has a row is ignored.
        void Work(string[] files)
        {
            new Thread(() =>
            {
                lock (db)          // not the window: Windows Forms locks that itself, and it would stand still
                {
                    files = files == null ? db.Rows("select FolderPath from djmdContent where Analysed=72").Select(r => (string)r["FolderPath"]).ToArray()
                        : files.Where(f => (long)db.Value("select count(*) from djmdContent where FolderPath=?", f.Replace('\\', '/')) == 0).ToArray();
                    var row = db.Rows("select * from djmdContent where Analysed=105 limit 1").First();
                    var rows = db.Rows("select * from contentFile where ContentID=? and substr(Path,-4) in ('.DAT','.EXT','.2EX')", row["ID"]).ToList();
                    object path = row["AnalysisDataPath"];
                    row["AnalysisDataPath"] = null;
                    foreach (string f in files.Where(f => (long)db.Value("select count(*) from djmdContent where FolderPath=?", f.Replace('\\', '/')) == 0))      // not the half done
                    {
                        row["ID"] = row["UUID"] = Guid.NewGuid().ToString(); row["FolderPath"] = f.Replace('\\', '/'); row["Analysed"] = 0;
                        db.Run("insert into djmdContent (" + string.Join(",", row.Keys) + ") values (" + string.Join(",", row.Keys.Select(k => "?")) + ")", row.Values.ToArray());
                    }
                    if (mode == "off") return;
                    if (mode == "quits") { Thread.Sleep(1000); BeginInvoke((Action)Close); return; }
                    if (mode == "mine" || mode == "played")
                    {
                        while ((FormWindowState)Invoke((Func<FormWindowState>)(() => WindowState)) != FormWindowState.Minimized) Thread.Sleep(100);
                        Thread.Sleep(1000);
                        Invoke((Action)(() => WindowState = FormWindowState.Normal));
                        if (mode == "played")
                        {
                            Thread.Sleep(8000);
                            Invoke((Action)(() => WindowState = FormWindowState.Minimized));
                        }
                    }
                    foreach (string f in files.Skip(mode == "one bad" && files[0].Contains("ninth 1") ? 1 : 0))
                    {
                        Thread.Sleep(mode == "asks" ? 60 : 1000);
                        // As it went on 29 Dec: 72 long before the end, then the path, and the files' rows 2 seconds after it.
                        db.Run("update djmdContent set Analysed=72 where FolderPath=?", f.Replace('\\', '/'));
                        if (mode == "half") { BeginInvoke((Action)Close); return; }
                        if (mode == "goes on") Thread.Sleep(3000);
                        db.Run("update djmdContent set Analysed=105, AnalysisDataPath=? where FolderPath=?", path, f.Replace('\\', '/'));
                        if (mode == "goes on") Thread.Sleep(2000);
                        foreach (var one in rows)
                        {
                            one["ID"] = one["UUID"] = Guid.NewGuid().ToString(); one["ContentID"] = db.Value("select ID from djmdContent where FolderPath=?", f.Replace('\\', '/'));
                            db.Run("insert into contentFile (" + string.Join(",", one.Keys) + ") values (" + string.Join(",", one.Keys.Select(k => "?")) + ")", one.Values.ToArray());
                        }
                    }
                }
            }) { IsBackground = true }.Start();
        }
    }
}
