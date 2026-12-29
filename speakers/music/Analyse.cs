// Analyse: new songs get into rekordbox on the PC and are analysed there, without him. It opens rekordbox, presses its own File, Import,
// Import Track, and gives Windows' file window the songs of a folder; rekordbox then analyses them, as its Auto Analysis is on.
// How it analyses (Normal or Dynamic) is rekordbox's own setting, and a song that it has is never given again. One that it did not finish it
// takes up by itself when it starts, and asks first; that is the only question that is answered here. If that does not help, he is told once.
// A step that does not answer ends it: he is told which songs wait, and nothing was changed.
// The library is only read here. Nothing is sent from here either: Auto sees the library change. Why this way: docs\music\1-rekordbox-library.md.
// It never touches a rekordbox that he opened, for he may be playing: then the songs wait until it is closed.
// Needs Library.cs.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;

namespace RaveSpeakers
{
    sealed class Analyse
    {
        const int Still = 90;                                      // looks without a newly analysed song: 15 minutes, for a mix takes long
        internal static int Patience = 360, Look = 10000;          // seconds until its menu must have answered (its start took 135 here); ms between looks. The test is quicker,
        internal static string Name = "rekordbox";                 // and has a program of its own
        const int Quit = 0x10;                                     // WM_CLOSE
        static readonly Regex Plays = new Regex(@"\.(mp3|mp4|m4a|wav|aiff?|flac|fla)$", RegexOptions.IgnoreCase);      // what rekordbox imports

        public volatile string Says = "";          // one line for the Music page, or ""
        readonly string appData, reading, tried;
        readonly Func<string> exe;
        volatile List<LibrarySong> songs;
        internal volatile bool Working;

        // reading: a folder of ours alone, for the copy of the library. tried: a file of ours, the songs that rekordbox did not analyse.
        // exe: rekordbox's, or null when it is not installed.
        public Analyse(string appData, string reading, string tried, Func<string> exe) { this.appData = appData; this.reading = reading; this.tried = tried; this.exe = exe; }

        // All songs that rekordbox should have. Comes back at once; while it is still at the last ones, these take their place.
        public void Start(List<LibrarySong> all)
        {
            lock (this)
            {
                songs = all;
                if (Working) return;
                Working = true;
            }
            new Thread(Work) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "analyse" }.Start();
        }

        void Work()
        {
            while (true)
            {
                List<LibrarySong> these = songs;
                try { Says = Go(); }
                catch (Exception e) { Says = "The new songs did not get into rekordbox: " + e.Message; }
                lock (this) if (these == songs) { Working = false; return; }
            }
        }

        // "", or what he has to do.
        string Go()
        {
            HashSet<string> given = null, had = null;      // what the rekordbox that we opened has to do, and which of it was in there already
            int before = 0, still = 0;
            string end = "";
            bool his = false;                      // he had its window up: then it stays, he may be playing
            try
            {
                while (true)
                {
                    if (given != null && !IsIconic(Its(Id()))) his = true;
                    List<string> left;
                    HashSet<string> rows;
                    try { left = Left(songs, out rows); }
                    catch (IOException)            // rekordbox was writing at that moment
                    {
                        if (++still > Still) throw;
                        Thread.Sleep(Look);
                        continue;
                    }
                    if (given != null && !left.Any(given.Contains))
                    {
                        Thread.Sleep(Look);        // the last song's files come just after its row
                        if (!his) Close();
                        given = null;
                    }
                    if (left.Count == 0) return end;
                    string n = left.Count + (left.Count == 1 ? " new song" : " new songs"),
                        which = " Still waiting: " + string.Join(", ", left.Take(3).Select(Path.GetFileName)) + (left.Count > 3 ? " and " + (left.Count - 3) + " more." : ".");
                    bool open = Id() != 0;
                    if (given == null && open)
                    {
                        Says = n + " will be analysed when you close rekordbox.";
                        still = 0;
                    }
                    else if (given == null)
                    {
                        string path = exe();
                        if (path == null) return n + " cannot be analysed: rekordbox is not installed here.";
                        Says = "Opening rekordbox for " + n + ". That takes some minutes. If it asks something, answer it. If it stays behind, click on it.";
                        using (Process.Start(path)) { }
                        if (!Hand(left.Where(f => !rows.Contains(Row(f))).ToList()))
                            return "rekordbox did not take the new songs. Perhaps it asks something: answer it there. Then close it and press Sync again." + which;
                        given = new HashSet<string>(left);
                        had = rows;
                        his = false;
                        still = 0;
                    }
                    else if (!open) return "rekordbox was closed too early. Press Sync to go on." + which;
                    else
                    {
                        still = left.Count == before ? still + 1 : 0;
                        if (still > Still)
                        {
                            // Others were analysed, or it was in there before: then it cannot be. Else perhaps rekordbox only asks something: a second chance.
                            List<string> stuck = left.Where(given.Contains).ToList();
                            foreach (string f in stuck)
                                File.AppendAllLines(tried, Enumerable.Repeat(Mark(f), stuck.Count < given.Count || had.Contains(Row(f)) ? 2 : 1));
                            if (!stuck.All(GivenUp)) return "rekordbox does not go on with the analysis. Look whether it asks something." + which;
                            end = "Not analysed yet: " + string.Join(", ", stuck.Take(3).Select(Path.GetFileName)) + (stuck.Count > 3 ? " and " + (stuck.Count - 3) + " more" : "") + ". In rekordbox, right-click it and choose Analyze Track.";
                            continue;
                        }
                        Says = "rekordbox is analysing: " + left.Count + " left.";
                    }
                    before = left.Count;
                    Thread.Sleep(Look);
                }
            }
            finally { Library.Drop(reading); }
        }

        // What rekordbox has analysed whole, as Library.Export asks for it. Analysed alone does not tell: it is 72 or 74 half way, and stays
        // so when rekordbox is closed then. The rows of the files come last.
        internal const string Done = "select FolderPath from djmdContent where rb_local_deleted=0 and Analysed<>0 and AnalysisDataPath<>'' and FolderPath is not null and ID in " +
            "(select ContentID from contentFile where substr(Path,-4) in ('.DAT','.EXT','.2EX') group by ContentID having count(distinct substr(Path,-4))=3)";

        // The songs without a whole analysis: new ones, and those that rekordbox never finished. Of the same song in two places, one.
        // rows: all that rekordbox has, finished or not.
        internal List<string> Left(List<LibrarySong> songs, out HashSet<string> rows)
        {
            string library, share;
            Library.Find(appData, out library, out share);
            Library.Snapshot(library, reading);
            HashSet<string> done, all;
            using (Db db = new Db(Path.Combine(reading, "master.db")))
            {
                Func<string, HashSet<string>> paths = sql => new HashSet<string>(db.Rows(sql).Select(s => (string)s["FolderPath"]), StringComparer.OrdinalIgnoreCase);
                done = paths(Done);
                rows = all = paths("select FolderPath from djmdContent where rb_local_deleted=0 and FolderPath is not null");
            }
            return songs.GroupBy(s => s.To, StringComparer.OrdinalIgnoreCase).Where(same => !same.Any(s => done.Contains(Row(s.File))))
                .Select(same => same.OrderBy(s => all.Contains(Row(s.File)) ? 0 : 1).First().File).Where(f => Plays.IsMatch(f) && File.Exists(f) && !GivenUp(f)).ToList();
        }

        static string Row(string file) { return file.Replace('\\', '/'); }      // as rekordbox writes it

        // Twice in the list. A song that he changed is another one.
        bool GivenUp(string song)
        {
            string mark = Mark(song);
            return File.Exists(tried) && File.ReadLines(tried).Count(l => l == mark) > 1;
        }

        static string Mark(string song)
        {
            FileInfo f = new FileInfo(song);
            return song + "\t" + f.Length + "\t" + f.LastWriteTimeUtc.Ticks;
        }

        static int Id()
        {
            int id = 0, session = Process.GetCurrentProcess().SessionId;
            foreach (Process p in Process.GetProcessesByName(Name)) using (p) if (p.SessionId == session) id = p.Id;
            return id;
        }

        // One folder at a time, as the file window does it by hand, and not too many names for its line.
        // Without files it only starts, for the songs that it takes up by itself.
        internal static bool Hand(List<string> files)
        {
            Stopwatch since = Stopwatch.StartNew();
            while (files.Count == 0 && !Tried(Ready))
            {
                if (since.Elapsed.TotalSeconds > Patience) return false;
                Thread.Sleep(1000);
            }
            foreach (var some in files.GroupBy(Path.GetDirectoryName, StringComparer.OrdinalIgnoreCase)
                .SelectMany(folder => folder.Select((f, i) => new { f, i }).GroupBy(x => x.i / 100, x => x.f)))
            {
                while (!Tried(Menu))              // rekordbox is still starting, asks something, or another window is in front
                {
                    if (since.Elapsed.TotalSeconds > Patience) return false;
                    Thread.Sleep(1000);
                }
                if (Fill(Id(), some.ToArray())) continue;
                for (int i = 0; i < 10 && ImportWindow(Id()) != IntPtr.Zero; i++)      // what it says about the names, then the file window itself
                {
                    PostMessage(ImportWindow(Id()), Quit, IntPtr.Zero, IntPtr.Zero);
                    Thread.Sleep(500);
                }
                return false;
            }
            IntPtr main = Its(Id());
            ShowWindowAsync(main, 6);             // out of his way
            Until(() => IsIconic(main), 5);
            return true;
        }

        static bool Tried(Func<IUIAutomation, int, bool> step)
        {
            int id = Id();
            if (Its(id) == IntPtr.Zero) return false;
            try { return step((IUIAutomation)new CUIAutomation(), id); }
            catch (Exception) { return false; }    // Windows has many kinds of these, all for a menu that went away meanwhile
        }

        // shortcut: here and in Menu are the English names, which rekordbox shows here; add the others when he changes its language.
        static bool Ready(IUIAutomation ui, int id)
        {
            SetForegroundWindow(Its(id));         // only in front does it show its menu. Windows may say no while he types elsewhere: next try
            Thread.Sleep(500);
            return !GoOn(ui, id) && Item(ui, id, "File") != null;
        }

        // It was closed in the middle of a song: "Auto Analysis is starting.", OK or Cancel, and its menu waits. True when OK was pressed.
        static bool GoOn(IUIAutomation ui, int id)
        {
            foreach (IntPtr w in Windows(id).Where(w => w != Its(id)))
            {
                IUIAutomationElement asks = ui.ElementFromHandle(w), ok = Find(ui, asks, "OK", 50000);
                if (ok == null || Find(ui, asks, "Analysis Setting", 50020) == null || Find(ui, asks, "Auto Analysis is starting.", 50020) == null) continue;
                ((IUIAutomationInvokePattern)ok.GetCurrentPattern(10000)).Invoke();
                return true;
            }
            return false;
        }

        static bool Menu(IUIAutomation ui, int id)
        {
            if (!Ready(ui, id)) return false;
            foreach (string name in new[] { "File", "Import", "Import Track" })
            {
                IUIAutomationElement item = null;
                if (!Until(() => (item = Item(ui, id, name)) != null, 2)) return false;
                object way;
                if ((way = item.GetCurrentPattern(10005)) != null) ((IUIAutomationExpandCollapsePattern)way).Expand();
                else if ((way = item.GetCurrentPattern(10000)) != null) ((IUIAutomationInvokePattern)way).Invoke();
                else return false;
            }
            return Until(() => ImportWindow(id) != IntPtr.Zero, 5);
        }

        static IUIAutomationElement Item(IUIAutomation ui, int id, string name)
        {
            return Windows(id).Select(w => Find(ui, ui.ElementFromHandle(w), name, 50011)).FirstOrDefault(e => e != null);
        }

        // kind: 50000 a button, 50011 a menu item, 50020 a text.
        static IUIAutomationElement Find(IUIAutomation ui, IUIAutomationElement window, string name, int kind)
        {
            return window.FindFirst(4, ui.CreateAndCondition(ui.CreatePropertyCondition(30003, kind), ui.CreatePropertyCondition(30005, name)));
        }

        static IntPtr ImportWindow(int id) { return Windows(id, "#32770", "Import Track").FirstOrDefault(); }

        // As by hand: first the folder in the File name line, then the names there.
        static bool Fill(int id, string[] files)
        {
            const int SetText = 0xC, TextLength = 0xE, Command = 0x111, Ok = 1, FileName = 1148;
            IntPtr window = IntPtr.Zero, line = IntPtr.Zero;
            if (!Until(() => (line = FindWindowEx(FindWindowEx(GetDlgItem(window = ImportWindow(id), FileName), IntPtr.Zero, "ComboBox", null), IntPtr.Zero, "Edit", null)) != IntPtr.Zero, 5)) return false;
            Action<string> enter = text => { Send(line, SetText, text); PostMessage(window, Command, (IntPtr)Ok, GetDlgItem(window, Ok)); };
            Func<int, bool> there = seconds => Until(() => Send(line, TextLength, null) == 0, seconds);      // it empties the line when it changes to a folder,
            enter(Environment.GetFolderPath(Environment.SpecialFolder.Windows));                             // but not when it was there already: so elsewhere first
            there(3);
            enter(Path.GetDirectoryName(files[0]).TrimEnd('\\') + "\\");
            if (!there(10)) return false;
            enter(string.Join(" ", files.Select(f => "\"" + Path.GetFileName(f) + "\"")));
            return Until(() => !IsWindow(window), 10);
        }

        static bool Until(Func<bool> done, int seconds)
        {
            for (int i = 0; i < seconds * 10; i++) { if (done()) return true; Thread.Sleep(100); }
            return false;
        }

        // The answer, or -1 when the window hangs.
        static long Send(IntPtr window, int message, string text)
        {
            IntPtr answer;
            return SendMessageTimeout(window, message, IntPtr.Zero, text, 2, 5000, out answer) == IntPtr.Zero ? -1 : (long)answer;
        }

        // As a click on its X, unless he has its window up right now.
        internal static void Close()
        {
            IntPtr main = Its(Id());
            if (IsIconic(main)) PostMessage(main, Quit, IntPtr.Zero, IntPtr.Zero);
        }

        // Its main window. Not Process.MainWindowHandle: that can be a window that Windows itself put into the program.
        static IntPtr Its(int id) { return Windows(id, null, "rekordbox").FirstOrDefault(); }

        static IEnumerable<IntPtr> Windows(int id, string kind = null, string title = null)
        {
            int of;
            for (IntPtr w = IntPtr.Zero; (w = FindWindowEx(IntPtr.Zero, w, kind, title)) != IntPtr.Zero; )
            {
                GetWindowThreadProcessId(w, out of);
                if (of == id && IsWindowVisible(w)) yield return w;
            }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string kind, string title);
        [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr window, out int process);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr window);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr window, int how);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] static extern IntPtr GetDlgItem(IntPtr window, int item);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr window, int message, IntPtr w, string text, int how, int ms, out IntPtr answer);
        [DllImport("user32.dll", EntryPoint = "PostMessageW")] static extern bool PostMessage(IntPtr window, int message, IntPtr w, IntPtr l);

        // UIAutomation.h, up to the last method used; X are the ones in between.
        [ComImport, Guid("ff48dba4-60ef-4201-aa87-54103eef594e")] class CUIAutomation { }
        [ComImport, Guid("352ffba8-0973-437c-a61f-f64cafd81df9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IUIAutomationCondition { }
        [ComImport, Guid("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IUIAutomation
        {
            void X1(); void X2(); void X3();
            IUIAutomationElement ElementFromHandle(IntPtr window);
            void X5(); void X6(); void X7(); void X8(); void X9(); void X10(); void X11(); void X12(); void X13(); void X14(); void X15(); void X16(); void X17(); void X18(); void X19(); void X20();
            IUIAutomationCondition CreatePropertyCondition(int property, [MarshalAs(UnmanagedType.Struct)] object value);
            void X22();
            IUIAutomationCondition CreateAndCondition(IUIAutomationCondition a, IUIAutomationCondition b);
        }
        [ComImport, Guid("d22108aa-8ac5-49a5-837b-37bbb3d7591e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IUIAutomationElement
        {
            void X1(); void X2();
            IUIAutomationElement FindFirst(int scope, IUIAutomationCondition condition);
            void X4(); void X5(); void X6(); void X7(); void X8(); void X9(); void X10(); void X11(); void X12(); void X13();
            [return: MarshalAs(UnmanagedType.IUnknown)] object GetCurrentPattern(int pattern);
        }
        [ComImport, Guid("fb377fbe-8ea6-46d5-9c73-6499642d3059"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IUIAutomationInvokePattern { void Invoke(); }
        [ComImport, Guid("619be086-1f4e-4ee4-bafa-210128738730"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IUIAutomationExpandCollapsePattern { void Expand(); }
    }
}
