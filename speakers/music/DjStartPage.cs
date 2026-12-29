// The DJ start screen: one switch, what it may close, a short check, rekordbox. All the work is DjStart's; each of its tasks comes back on
// the window's thread, so nothing here waits. Hosted like MusicPage, whose Block it uses.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RaveSpeakers
{
    // One program DJ start may close: a box with its tick, the name, and whether it is open now.
    sealed class DjTick : Pressable
    {
        public readonly string[] Names;       // the process names behind it
        readonly string warning;              // what closing it loses, or nothing
        bool on;
        string now = "";
        public string Uses = "";              // the memory it holds, for the question: " (210 MB)"

        public DjTick(string name, string[] names, string warning)
        {
            Names = names;
            AccessibleDescription = this.warning = warning;
            Text = AccessibleName = name;
            Pressed += delegate { Checked = !on; };
        }

        protected override AccessibleRole Role { get { return AccessibleRole.CheckButton; } }
        public override AccessibleStates ExtraState { get { return on ? AccessibleStates.Checked : AccessibleStates.None; } }
        public override string ValueText { get { return on ? "Ticked" : "Not ticked"; } }

        public bool Checked
        {
            get { return on; }
            set
            {
                if (on == value) return;
                on = value;
                Invalidate();
                if (IsHandleCreated) AccessibilityNotifyClients(AccessibleEvents.StateChange, -1);
            }
        }

        public string Title
        {
            set { if (Text != value) { Text = AccessibleName = value; Invalidate(); } }
        }

        public string Now
        {
            get { return now; }
            set { if (now != value) { AccessibleDescription = (warning + " " + (now = value)).Trim(); Invalidate(); } }
        }

        protected override void Draw(Graphics g, Rectangle clip)
        {
            int pad = Ui.S(Page.Narrow(this) ? 14 : 24), box = Ui.S(22), top = (Height - box) / 2;
            Brush ink = Enabled ? Ui.White : Ui.Grey;
            if (on)
            {
                g.FillRectangle(ink, pad, top, box, box);
                using (Pen tick = new Pen(Color.Black, Ui.S(3)))
                    g.DrawLines(tick, new[] { new Point(pad + box / 5, top + box / 2), new Point(pad + box * 2 / 5, top + box * 7 / 10), new Point(pad + box * 4 / 5, top + box * 3 / 10) });
            }
            else
            {
                g.TranslateTransform(pad, top);
                Ui.Frame(g, hover ? Ui.White : Ui.Grey, Ui.S(2), box, box);
                g.TranslateTransform(-pad, -top);
            }
            float x = pad + box + Ui.S(12), wide = Ui.Width(now, Cut.Narrow, Ui.F(15));
            float room = Width - x - wide - pad - Ui.S(12);
            string name = Ui.Trim(Text, Cut.Bold, Ui.F(20), room);
            float named = Ui.Width(name, Cut.Bold, Ui.F(20));
            bool under = warning.Length > 0 && named + Ui.S(12) + Ui.Width(warning, Cut.Narrow, Ui.F(15)) > room;      // no room beside it
            Ui.Write(g, name, Cut.Bold, Ui.F(20), ink, x, Height / 2f - (under ? Ui.S(8) : 0));
            Ui.Write(g, warning, Cut.Narrow, Ui.F(15), ink, under ? x : x + named + Ui.S(12), Height / 2f + (under ? Ui.S(12) : 0));
            Ui.WriteRight(g, now, Cut.Narrow, Ui.F(15), Ui.Grey, Width - pad, Height / 2f);
            if (Marked) g.FillRectangle(Ui.Red, 0, Height - Ui.S(6), Width, Ui.S(6));
        }
    }

    // Words that are only read, also by a screen reader, with an answer on the right where they are a check.
    sealed class DjLine : Drawn
    {
        string mark = "";
        List<string> lines = new List<string>();

        public DjLine() { AccessibleRole = AccessibleRole.StaticText; }

        public void Set(string text, string answer = "")
        {
            if (Text == text && mark == answer) return;
            Text = text;
            mark = answer;
            AccessibleName = (text + " " + answer).Trim();
            Invalidate();
        }

        int Pad { get { return Ui.S(Page.Narrow(this) ? 14 : 24); } }

        // Puts it there, as tall as its words need, and says where it ends.
        public int Place(int x, int y, int width, int least)
        {
            SetBounds(x, y, width, least);      // first: the padding depends on the parent only, the wrapping on the width
            float answer = mark.Length == 0 ? 0 : Ui.Width(mark, Cut.Bold, Ui.F(15)) + Ui.S(28);
            lines = Ui.Wrap(Text, Cut.Text, Ui.F(15), width - Pad * 2 - answer, 5);
            Height = Math.Max(least, lines.Count * Ui.S(20) + Ui.S(12));
            Invalidate();
            return Bottom;
        }

        protected override void Draw(Graphics g, Rectangle clip)
        {
            for (int i = 0; i < lines.Count; i++)
                Ui.Write(g, lines[i], Cut.Text, Ui.F(15), Ui.White, Pad, Height / 2f + (i - (lines.Count - 1) / 2f) * Ui.S(20));
            if (mark.Length == 0) return;
            bool act = mark != "Done";      // white: he may have to do something
            float wide = Ui.Width(mark, Cut.Bold, Ui.F(15));
            if (act) g.FillRectangle(Ui.White, Width - Pad - wide - Ui.S(8), Height / 2 - Ui.S(13), wide + Ui.S(16), Ui.S(26));
            Ui.WriteRight(g, mark, Cut.Bold, Ui.F(15), act ? Ui.Black : Ui.Grey, Width - Pad, Height / 2f);
        }
    }

    sealed class DjStartPage : HeadedPage
    {
        // The ticked process names, one per line. No file: DjStart.Defaults.
        public static string Memory = Path.Combine(Settings.Folder, "dj-programs.txt");

        // Closing a browser closes its tabs, so its tick says that. The names are for one that is not open to be asked.
        static readonly Dictionary<string, string> Browsers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            { { "chrome", "Chrome" }, { "msedge", "Edge" }, { "firefox", "Firefox" }, { "brave", "Brave" }, { "opera", "Opera" }, { "vivaldi", "Vivaldi" } };

        readonly DjStart dj;
        readonly Func<bool> laptop;
        readonly Switch toggle = new Switch("DJ start", "DJ start, on or off");
        readonly Block keep = new Block(), close = new Block();
        readonly Link back = new Link("Back", "Back to lights and speakers"), open = new Link("Open rekordbox", "Open rekordbox"),
            shut = new Link("Close rekordbox", "Close rekordbox"), again = new Link("Check again", "Check again"), computer = new Link("", "");
        readonly DjLine promise = new DjLine();
        readonly List<DjTick> ticks = new List<DjTick>();
        readonly List<DjLine> said = new List<DjLine>(), checks = new List<DjLine>();
        string head = "", doing = "", turning = "";      // doing: the calm line while DjStart works
        bool still;
        string asking = "";                              // the question that waits for an answer
        Action yes, no;
        int made;                                        // ticks made so far, for the Tab order

        public new Action Leave;                         // Back was pressed
        public Action Changed;                           // State is another
        public string State { get; private set; }        // a few words for the DJ start switch

        // laptop and choose: whether this computer is his laptop, and his answer to that, kept by whoever hosts the page.
        public DjStartPage(DjStart dj, Func<bool> laptop, Action<bool> choose)
        {
            this.dj = dj;
            this.laptop = laptop;
            still = dj.IsOn;      // on before this page was there: left from before the app or the computer restarted

            toggle.Pressed += delegate
            {
                if (dj.IsOn) { Do("Turning off", "Putting it all back. A few seconds.", dj.Off, toggle); return; }
                // his rule: only Flow closes without a question, every other program that is open asks each time
                DjTick[] flow = ticks.Where(t => t.Checked && t.Names.Contains(DjStart.Flow)).ToArray();
                // looked at now: one opened since the page last looked is asked about too
                List<DjProc> running = DjStart.Running(ticks.Where(t => t.Checked).SelectMany(t => t.Names).ToArray());
                DjTick[] others = ticks.Where(t => t.Checked && running.Any(p => t.Names.Contains(p.Name, StringComparer.OrdinalIgnoreCase))).Except(flow).ToArray();
                string lost = others.Any(t => t.Names.Any(Browsers.ContainsKey)) ? " Half-typed forms are lost." : "";
                Action<IEnumerable<DjTick>> on = closing =>
                {
                    string[] names = closing.SelectMany(t => t.Names).ToArray();
                    Do("Turning on", "Getting the laptop ready. Up to a minute.", () => dj.On(laptop(), names), toggle);
                };
                if (others.Length == 0) on(flow);
                else Ask("Close " + All(others.Select(t => t.Text + t.Uses).ToList(), int.MaxValue) + "?" + lost, "Leave open", "DJ start goes on", "Close", "Asked to close, never forced", () => on(flow), () => on(flow.Concat(others)));
            };
            open.Pressed += delegate { Do("", "Starting rekordbox.", dj.OpenRekordbox, open); };
            shut.Pressed += delegate
            {
                Ask(DjStart.CloseWarning, "Keep it open", "Nothing changes", "Close it", "rekordbox is asked to close", () => { asking = ""; Fresh(); shut.Focus(); },
                    () => Do("", "Asking rekordbox to close. If it asks you something, answer it there.", dj.CloseRekordbox, shut));
            };
            keep.Pressed += delegate { no(); };
            close.Pressed += delegate { yes(); };
            again.Pressed += delegate { Look(); };
            computer.Pressed += delegate
            {
                try { choose(!laptop()); }
                catch (IOException e) { Tell(new[] { "That could not be saved: " + e.Message }); }
                catch (UnauthorizedAccessException e) { Tell(new[] { "That could not be saved: " + e.Message }); }
                State = null;      // Changed even while it stays "On": the window's other pages ask which computer this is
                Fresh();
            };
            back.Pressed += delegate { if (Leave != null) Leave(); };

            Controls.AddRange(new Control[] { toggle, keep, close, promise });
            Controls.AddRange(new Control[] { open, shut, again, computer, back });
            for (int i = 0; i < Controls.Count; i++) Controls[i].TabIndex = i;
            computer.TabIndex = 1000;      // the ticks stand between
            back.TabIndex = 1001;
            string[] ticked = Saved().Where(DjStart.Allowed).ToArray();
            foreach (var g in DjStart.Defaults.Concat(DjStart.Offered).Concat(ticked).Distinct(StringComparer.OrdinalIgnoreCase).GroupBy(Shown, StringComparer.OrdinalIgnoreCase))
                Offer(g.ToArray(), g.Any(n => ticked.Contains(n, StringComparer.OrdinalIgnoreCase)));
            AutoScroll = true;
            Fresh();
        }

        // Shown: look what is open and what is ready.
        public void Start()
        {
            Fresh();
            Look();
            (toggle.Visible ? (Control)toggle : open).Focus();
        }

        // Hidden: with a question unanswered nothing is done. Work goes on, and State tells.
        public void Stop()
        {
            if (asking == "") return;
            asking = "";
            Fresh();
        }

        // ---- the work ----

        void Ask(string question, string keepWords, string keepNote, string closeWords, string closeNote, Action no, Action yes)
        {
            asking = question;
            this.no = no; this.yes = yes;
            keep.Set(keepWords, keepNote);
            close.Set(closeWords, closeNote, 0, false);
            Tell(new string[0]);
            Fresh();
            keep.Focus();
        }

        async void Do(string state, string words, Func<Task<List<string>>> job, Control then)
        {
            if (doing.Length > 0) return;
            bool focused = ContainsFocus;
            turning = state;
            doing = words;
            asking = "";
            Tell(new string[0]);
            Fresh();
            List<string> lines = await job();
            if (IsDisposed) return;
            doing = turning = "";
            Tell(lines);
            Fresh();
            if (focused && then.Visible) then.Focus();      // a greyed switch had let it go
            Look();
        }

        async void Look()
        {
            Task<List<DjCheck>> look = dj.Checks();
            List<string> closable = await Task.Run(() => DjStart.Closable());
            string[] names = ticks.SelectMany(t => t.Names).Union(closable, StringComparer.OrdinalIgnoreCase).ToArray();
            // what is open now, what each one's file calls it, and the memory it holds
            Dictionary<string, Tuple<string, long>> there = await Task.Run(() => DjStart.Running(names).GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => Tuple.Create(DjStart.Title(g.Key, g.Select(p => p.Path).FirstOrDefault(x => x != null)), DjStart.Uses(g.Key)),
                    StringComparer.OrdinalIgnoreCase));
            List<DjCheck> found = await look;
            if (IsDisposed) return;
            foreach (string name in closable.Where(n => !ticks.Any(t => t.Names.Contains(n, StringComparer.OrdinalIgnoreCase))))
                Offer(new[] { name }, false);
            foreach (DjTick t in ticks.ToArray())
            {
                string open = t.Names.FirstOrDefault(there.ContainsKey);
                bool running = open != null;
                if (running) t.Title = there[open].Item1;      // and keeps it once closed
                long bytes = t.Names.Where(there.ContainsKey).Sum(n => there[n].Item2);
                t.Uses = bytes == 0 ? "" : " (" + DjStart.Size(bytes) + ")";
                t.Now = !running ? "Not open" : bytes == 0 ? "Open now" : "Open now, " + DjStart.Size(bytes);
                // a ticked one stays in sight though closed: On would close it. His own list is always there.
                if (running || t.Checked || t.Names.Any(n => DjStart.Defaults.Contains(n) || DjStart.Offered.Contains(n))) continue;
                ticks.Remove(t);
                t.Dispose();
            }
            Lines(checks, found.Count);
            for (int i = 0; i < found.Count; i++)
                checks[i].Set(found[i].Text, found[i].Ok == null ? "Could not tell" : found[i].Ok.Value ? "Done" : "Not done");
            Fresh();
        }

        // ---- his ticks ----

        static string[] Saved()
        {
            try { if (File.Exists(Memory)) return File.ReadAllLines(Memory).Where(l => l.Length > 0).ToArray(); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return DjStart.Defaults;
        }

        void Remember()
        {
            try { File.WriteAllLines(Memory, ticks.Where(t => t.Checked).SelectMany(t => t.Names).ToArray()); }
            catch (IOException) { }      // then only the next start does not remember it
            catch (UnauthorizedAccessException) { }
        }

        void Offer(string[] names, bool ticked)
        {
            DjTick t = new DjTick(Shown(names[0]), names, Browsers.ContainsKey(names[0]) ? "Half-typed forms are lost" : "")
                { Checked = ticked, TabIndex = 100 + made++ };
            t.Pressed += delegate { Remember(); Fresh(); };
            ticks.Add(t);
            Controls.Add(t);
        }

        // ---- what it says ----

        static string Shown(string name)
        {
            string known;
            return Browsers.TryGetValue(name, out known) ? known : DjStart.Title(name, null);
        }

        void Lines(List<DjLine> list, int count)
        {
            while (list.Count > count) { list[list.Count - 1].Dispose(); list.RemoveAt(list.Count - 1); }
            while (list.Count < count) { DjLine l = new DjLine(); list.Add(l); Controls.Add(l); }
        }

        void Tell(IList<string> lines)
        {
            Lines(said, lines.Count);
            for (int i = 0; i < lines.Count; i++) said[i].Set(lines[i]);
        }

        static string All(List<string> names, int most = 3)
        {
            if (names.Count > most) names = new List<string> { names[0], names[1], (names.Count - 2) + " more" };
            return names.Count == 1 ? names[0] : string.Join(", ", names.Take(names.Count - 1)) + " and " + names.Last();
        }

        string Promise()
        {
            if (dj.IsOn) return "Off puts it all back.";
            List<string> names = ticks.Where(t => t.Visible && t.Checked).Select(t => t.Text).ToList();
            return (names.Count == 0 ? "Sets" : "Closes " + All(names) + ", sets") + " the laptop to full power and opens rekordbox. Off puts it all back, only rekordbox stays open.";
        }

        // Everything anew, for when something has changed.
        void Fresh()
        {
            bool on = dj.IsOn, here = laptop(), busy = doing.Length > 0, offer = here || on;      // what is on can always be put back
            still &= on;
            head = asking != "" ? asking : still ? "DJ start is still on. Off puts it back."
                : offer ? "Get ready to play" : "DJ start is for your laptop";
            must = asking != "" || still;

            toggle.Visible = offer && asking == "";
            toggle.Checked = on;
            toggle.Enabled = !busy;
            toggle.Under = busy ? "Working" : on ? "On" : "Off";
            keep.Visible = close.Visible = asking != "";
            foreach (DjTick t in ticks)
            {
                t.Visible = offer;
                t.Enabled = !busy;
            }
            promise.Visible = busy || offer && asking == "" && !still;      // when it is still on the headline says it
            if (promise.Visible) promise.Set(busy ? doing : Promise());
            toggle.AccessibleDescription = said.Count > 0 ? string.Join(" ", said.Select(l => l.Text)) : still ? head : promise.Text;
            open.Enabled = shut.Enabled = again.Enabled = computer.Enabled = !busy;
            computer.Text = here ? "It is my PC" : "It is my laptop";
            computer.AccessibleName = "This computer is my " + (here ? "laptop" : "PC") + ". Change: " + computer.Text;

            if (AccessibleName != head)
            {
                AccessibleName = head;
                if (IsHandleCreated) AccessibilityNotifyClients(AccessibleEvents.NameChange, -1);
            }
            PerformLayout();

            string state = turning.Length > 0 ? turning : still ? "Still on" : on ? "On" : here ? "Off" : "For the laptop";
            if (State == state) return;
            State = state;
            if (Changed != null) Changed();
        }

        // ---- layout ----

        protected override int HeadStep { get { return must && !Page.Narrow(toggle) ? 28 : 20; } }

        protected override int Place(int width)
        {
            bool small = Page.Narrow(toggle);
            int up = AutoScrollPosition.Y, y = up, margin = Ui.S(small ? 14 : 24), line = Ui.S(Link.Tall), edge = width - margin + Ui.S(10);
            print.Clear();

            back.Place(0, 0);
            float room = edge - back.Width - margin - Ui.S(16);
            headSize = Ui.F(small ? 24 : 36);
            if (Ui.Width(head, Cut.Bold, headSize) > room) headSize = Ui.F(small ? 17 : 22);
            headLines = Ui.Wrap(head, Cut.Bold, headSize, room, 12);      // a question names all it would close
            int bar = Ui.S(small ? 50 : 56);
            headHigh = Math.Max(bar, headLines.Count * Ui.S(must && !small ? 28 : 20) + Ui.S(16));
            back.OnWhite = must;
            back.Location = new Point(edge - back.Width, y + (bar - line) / 2);
            y += headHigh + (must ? Ui.S(6) : 0);

            if (toggle.Visible || asking != "")
            {
                int high = small ? Ui.S(100) : Math.Max(Ui.S(130), Height * 26 / 100), half = small ? width : (width - Ui.S(6)) / 2;
                toggle.SetBounds(0, y, width, high);
                keep.SetBounds(0, y, half, high);
                if (small && asking != "") y += high + Ui.S(6);
                close.SetBounds(small ? 0 : width - half, y, half, high);
                y += high + Ui.S(6);
            }
            if (promise.Visible) y = promise.Place(0, y, width, line);
            foreach (DjLine l in said) y = l.Place(0, y, width, Ui.S(28));

            int x = margin - Ui.S(10);
            foreach (Link l in new[] { open, shut, again })
            {
                l.Place(x, y);
                if (l.Right > width && x > margin) l.Place(x = margin - Ui.S(10), y += line);
                x = l.Right + Ui.S(8);
            }
            y += line + Ui.S(9);

            // what it may close and what is ready: beside each other, on a narrow window under each other
            List<DjTick> list = ticks.Where(t => t.Visible).ToList();
            bool two = !small && list.Count > 0;
            int left = two ? width * 46 / 100 : width, below = line + 1, top = y, end = y;
            int rows = Math.Max(1, two ? Math.Max(list.Count, checks.Count) : list.Count + checks.Count);
            int tall = small ? line : Math.Max(line, Math.Min(Ui.S(84), (Height - (y - up) - Ui.S(32) - Ui.S(9) - below) / rows));
            if (list.Count > 0)
            {
                Header("Programs it may close", 0, ref y, up, left, margin);
                foreach (DjTick t in list)
                {
                    t.SetBounds(0, y, left - (two ? Ui.S(1) : 0), tall);
                    y += tall;
                }
                end = y;
            }
            if (two) y = top;
            int from = two ? left : 0;
            Header("Before you play", from, ref y, up, width - from, margin);
            if (checks.Count == 0) print.Say("Checking", Ui.Grey, from + margin, y - up + line / 2f);
            foreach (DjLine l in checks) y = l.Place(from, y, width - from, tall);
            if (checks.Count == 0) y += line;
            end = Math.Max(end, y);
            if (two) print.Line(left, top - up, 1, end - top);

            // the quiet things, at the bottom of the window or under all of it
            y = Math.Max(end + Ui.S(9), up + Height - below);
            print.Line(0, y - up, width);
            string mine = "This computer is my " + (laptop() ? "laptop" : "PC");
            x = print.Say(mine, Ui.White, margin, y - up + 1 + line / 2f, Cut.Text);
            computer.Place(x, y + 1);
            Invalidate();
            return computer.Bottom - up;
        }

        // A thin line and the name of what stands under it.
        void Header(string text, int x, ref int y, int up, int width, int margin)
        {
            print.Line(x, y - up, width);
            print.Say(text, Ui.Grey, x + margin, y - up + Ui.S(16));
            y += Ui.S(32);
        }
    }
}
