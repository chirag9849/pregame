// The window, drawn like a poster: big switches and the delay above, one row per added speaker whose red bar is its volume, with what
// is known about it in named columns beside the bar, the quiet things below. Thin lines part the groups. It reads the engine on a timer and repaints only what changed.
// Music and DJ start are pages of their own (music\), shown in place of all that.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RaveSpeakers
{
    sealed class MainWindow : Form
    {
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr window);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window, int how);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool ShutdownBlockReasonCreate(IntPtr window, string why);
        [DllImport("user32.dll")] static extern bool ShutdownBlockReasonDestroy(IntPtr window);
        [DllImport("user32.dll")] static extern void DisableProcessWindowsGhosting();

        const int Often = 66, Seldom = 500;      // ms between two looks at the engine; seldom while minimised

        readonly Engine engine;
        readonly Lights lights;
        readonly Microphone mic;
        readonly Sending sending;
        readonly InsideSetup setup;
        readonly Panel root = new Panel();
        readonly Page page;
        readonly MessageLine line;
        readonly ScrollStrip strip;
        readonly Timer timer = new Timer();
        readonly Remote remote = new Remote();
        readonly Shortcuts keys = new Shortcuts();
        readonly Leaving leaving = new Leaving();
        public readonly NotifyIcon Tray = new NotifyIcon();      // next to the clock; Program shows it, so no test does
        readonly ToolStripMenuItem trayLights, trayPlay, trayMic;
        int marks = -1;
        bool sure;                      // the installer asked for the close: no question
        bool quit;                      // he chose Quit
        public Action<string, string> Tell;     // a notice at the icon: title and text
        public Func<bool> Confirm;      // asked before closing with something on; the test answers it itself
        public Func<string, bool, bool> Ask;      // before Windows is changed, and whether the safe answer is No; true: go on
        string job = "";                // what Inside.ps1 was last asked to do
        bool replay;                    // it was playing then
        string lightsFault = "", micFault = "";      // what was said last
        string songs = Songs;           // what Music says of itself; a library that is not whole goes before it

        const string Songs = "Syncs your songs", Ready = "For the laptop";      // under the two, true on both computers: nothing has to be read for it
        readonly DjStart dj;
        MusicWork work;
        MusicPage musicPage;            // both are built when he first opens them
        DjStartPage djPage;
        Panel shown;                    // one of the two in place of the page, or null
        bool laptop;                    // which computer this was when it came up

        public MainWindow(Engine engine, Lights lights, Microphone mic, Sending sending, News news, InsideSetup setup = null, MusicWork work = null, DjStart dj = null)
        {
            this.work = work;
            this.dj = dj ?? new DjStart(Settings.Folder);
            this.setup = setup ?? new InsideSetup();
            this.engine = engine;
            this.lights = lights;
            this.mic = mic;
            this.sending = sending;
            Confirm = delegate
            {
                return MessageBox.Show(this, "Turn off lights and speakers and close?", Ui.App, MessageBoxButtons.YesNo,
                                       MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
            };
            Ask = delegate(string text, bool risky)
            {
                return MessageBox.Show(this, text, Ui.App, risky ? MessageBoxButtons.YesNo : MessageBoxButtons.OKCancel,
                                       risky ? MessageBoxIcon.Warning : MessageBoxIcon.Question,
                                       risky ? MessageBoxDefaultButton.Button2 : MessageBoxDefaultButton.Button1)
                       == (risky ? DialogResult.Yes : DialogResult.OK);
            };
            Tell = delegate(string title, string text) { Tray.ShowBalloonTip(10000, title, text, ToolTipIcon.None); };
            Ui.SetDpi(DeviceDpi);
            if (Ui.FontProblem.Length > 0) Log.Write("font " + Ui.FontProblem);
            Text = Ui.App;
            AutoScaleMode = AutoScaleMode.None;      // sizes are worked out from the DPI here
            BackColor = Color.Black;
            using (System.IO.Stream logo = typeof(MainWindow).Assembly.GetManifestResourceStream("logo.ico"))
                if (logo != null) Icon = new Icon(logo);

            Tray.Icon = new Icon(Icon, SystemInformation.SmallIconSize);
            Tray.Text = Ui.App;
            Tray.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) Run(Remote.BringUp); };
            Tray.BalloonTipClicked += delegate { Run(Remote.BringUp); };
            Tray.ContextMenuStrip = MenuLook.Menu();
            MenuLook.Add(Tray.ContextMenuStrip, "Open", delegate { Run(Remote.BringUp); });
            trayLights = MenuLook.Add(Tray.ContextMenuStrip, "Lights", ToggleLights);
            trayPlay = MenuLook.Add(Tray.ContextMenuStrip, "Speakers", delegate { Run(Remote.PlayStop); });
            trayMic = MenuLook.Add(Tray.ContextMenuStrip, "Microphone mode", ToggleMic);
            MenuLook.Add(Tray.ContextMenuStrip, "Quit", Quit);

            page = new Page(engine, lights, mic, sending, leaving, this.setup, Run, ToggleLights, ToggleMic, ToggleKeys, Equalize);
            page.Music.Pressed += delegate { OpenMusic(); };
            page.Dj.Pressed += delegate { OpenDj(); };
            if (!Work.Here) page.Controls.Remove(page.Music);
            SayMusic(Songs);
            SayDj(this.dj.IsOn ? "Still on" : Ready);      // from before the app or the computer restarted
            line = new MessageLine(engine, lights, sending, news, Poll);
            line.Resized = delegate { root.PerformLayout(); };
            strip = new ScrollStrip(page);
            page.Moved += Pin;
            page.TabIndex = 0;
            line.TabIndex = 1;
            root.Dock = DockStyle.Fill;
            root.Controls.Add(strip);       // first is in front
            root.Controls.Add(line);
            root.Controls.Add(page);
            root.Controls.Add(keys);
            root.Layout += delegate { Stack(); };
            Controls.Add(root);

            Rectangle screen = Screen.PrimaryScreen.WorkingArea;
            Fit();
            StartPosition = FormStartPosition.CenterScreen;
            if (Width > screen.Width || Height > screen.Height) WindowState = FormWindowState.Maximized;

            Poll();
            timer.Interval = Often;
            timer.Tick += delegate { Poll(); };
            timer.Start();
        }

        void Fit()
        {
            MinimumSize = Size.Empty;
            ClientSize = new Size(Ui.S(1200), Ui.S(760));
            MinimumSize = SizeFromClientSize(new Size(Ui.S(360), Ui.S(420)));
        }

        // The message lies over the page, next to the switches; on a narrow window it has a strip of its own above it.
        void Stack()
        {
            int w = root.Width;
            if (w < Ui.S(200)) return;       // minimised
            int left = shown != null ? 0 : Page.StageLeft(w), top = 0;
            page.Visible = shown == null;
            line.Visible = shown == null || line.Pinned;      // over Music and DJ start only what he must act on
            if (left == 0 && (shown == null || line.Pinned)) top = line.Arrange(0, w);
            ((Control)shown ?? page).SetBounds(0, top, w, Math.Max(0, root.Height - top));
            if (left > 0) line.Arrange(left, page.ClientSize.Width - left);
            strip.Sync();
            Pin();
            keys.Fit(new Rectangle(Ui.S(8), Ui.S(8), Math.Min(Ui.S(420), w - Ui.S(16)), root.Height - Ui.S(16)));
        }

        // Calm words next to the switches go with the page; what he must act on, and a test with its Cancel, stay in sight.
        void Pin()
        {
            if (line.Left == 0) return;
            line.Over = line.Pinned && page.AutoScrollPosition.Y < 0;
            line.Top = line.Pinned ? 0 : page.AutoScrollPosition.Y;
        }

        bool Away { get { return WindowState == FormWindowState.Minimized || IsHandleCreated && !Visible; } }

        public void Poll()
        {
            string done = lights.Update();
            if (done.Length > 0) line.Done(done);
            if (lights.Failed != lightsFault) Fault(lightsFault = lights.Failed);
            done = mic.Update();
            if (mic.Failed != micFault) Fault(done = micFault = mic.Failed);
            if (done.Length > 0) line.Done(done);
            done = sending.Update();
            if (done.Length > 0) line.Done(done);
            int? code = setup.Update();
            if (code != null) Equalized(code.Value);
            Mark(lights.Exists, lights.On, engine.Playing, mic.Exists && lights.Busy.Length == 0, mic.On);
            page.Returned();      // also while minimised or hidden, and before "is back" is said
            Sounds.Sync(engine);
            line.Tuning = page.Tuning;
            line.Sync();     // first: Cancel must be there before the test buttons grey out and focus moves on
            remote.Write(engine);      // also then: that is when the lights window is in front
            if (Away) return;
            if (shown == null)
            {
                SayMusic(songs);      // an import by itself can end at any moment
                page.Sync(line.Out);
                strip.Sync();
                Pin();
            }
            else if (line.Visible != line.Pinned) root.PerformLayout();
            keys.Tick(Environment.TickCount);
            if (keys.Visible)
                keys.Set(engine.Playing, engine.Testing.Length > 0, (int)Math.Round(Remote.Loudest(engine) * 100), Remote.Limited(engine),
                         !lights.Exists ? "not found" : lights.Busy.Length > 0 ? "..." : lights.Running ? "on" : "off");
        }

        // The menu at the icon. Only when something changed: even reading its items makes garbage.
        void Mark(bool there, bool lit, bool playing, bool canListen, bool listens)
        {
            int now = (there ? 1 : 0) | (lit ? 2 : 0) | (playing ? 4 : 0) | (canListen ? 8 : 0) | (listens ? 16 : 0);
            if (now == marks) return;
            marks = now;
            trayLights.Enabled = there;
            trayLights.Checked = lit;
            trayPlay.Checked = playing;
            trayMic.Enabled = canListen;
            trayMic.Checked = listens;
        }

        // One path for his keys, the switches and the lights window's keys.
        void Run(int command)
        {
            List<Speaker> speakers = engine.Speakers;
            bool any = speakers.Exists(delegate(Speaker s) { return Remote.Ticked(engine, s); });
            switch (command)
            {
                case Remote.PlayStop:
                    bool was = engine.Playing;
                    if (was) engine.Stop();
                    else engine.Play();
                    if (engine.Playing != was && !Remote.Waiting(engine)) line.Done(was ? "Speakers off" : "Speakers on");
                    break;
                case Remote.Quieter:
                case Remote.Louder:
                    // from silence the balance he had comes back, which a factor alone cannot do
                    float before = Remote.Loudest(engine);
                    if (command == Remote.Louder && before <= 0) page.SetAll(0.05f);
                    else
                    {
                        Remote.Scale(engine, command == Remote.Louder);
                        page.Turned(before, Remote.Loudest(engine));
                    }
                    line.Done(any ? "Speakers " + (int)Math.Round(Remote.Loudest(engine) * 100) + "%" : "Add a speaker first");
                    break;
                case Remote.SyncSpeakers:
                    if (engine.Testing.Length > 0) engine.CancelTest();
                    else engine.Sync();
                    break;
                case Remote.AutoEq:
                    if (engine.Testing.Length == 0) engine.AutoEq(null);
                    break;
                case Remote.Limiter:
                    bool on = Remote.Limited(engine) != 1;
                    foreach (Speaker s in speakers)
                        if (Remote.Ticked(engine, s)) Sounds.Limit(engine, s, on);
                    line.Done(!any ? "Add a speaker first" : on ? "Limiter on" : "Limiter off");
                    break;
                case Remote.BringUp:
                    Show();
                    if (WindowState == FormWindowState.Minimized) ShowWindow(Handle, 9);
                    TopMost = true;      // above the lights even when Windows will not hand over the keyboard
                    TopMost = false;
                    Activate();
                    break;
                case Remote.CloseNow:
                    sure = true;
                    Close();
                    return;
                default:
                    return;
            }
            Poll();
        }

        // ---- Music and DJ start ----

        MusicWork Work { get { return work ?? (work = new MusicWork()); } }

        public void StartAuto() 
        {
            if (!Work.Here) return;
            Work.AnalyseNew();
            Work.Auto.Start();
        }

        // The app is ending. What has not begun to write stops; a write into rekordbox's files, by a press or by itself, ends first.
        void FinishMusic()
        {
            if (work == null) return;
            if (musicPage != null) musicPage.Ending = true;
            System.Threading.Thread jobs = new System.Threading.Thread(() => Auto.ByHand(() => { })) { IsBackground = true };      // its turn comes when nothing runs any more
            jobs.Start();
            bool said = false;
            for (int idle = 0; !jobs.Join(100) && idle < 3000; idle = work.Writing ? 0 : idle + 100)
            {
                if (said || !work.Writing) continue;
                said = true;
                DisableProcessWindowsGhosting();      // or it turns white and "not responding" after 5 s
                ShutdownBlockReasonCreate(Handle, MusicPage.Finishing);
                if (musicPage == null) SayMusic(MusicPage.Finishing);
                Show();      // it may be at its icon only
                Refresh();
            }
            if (said) ShutdownBlockReasonDestroy(Handle);
            if (musicPage != null) musicPage.Ending = false;
            else if (said) SayMusic(Songs);
        }

        void SayMusic(string state)
        {
            songs = state;
            if (page.Music.Parent == null) return;      // no Music in this copy
            float part = musicPage == null ? 0 : musicPage.Part;
            page.Music.Set("Music", Work.Warning == "" ? state : Auto.DoNotOpen, part < 1 ? part : 0, false);      // all white means on, here
        }

        void SayDj(string state) { page.Dj.Set("DJ start", state, dj.IsOn ? 1 : 0, false); }

        void OpenMusic()
        {
            if (musicPage == null)
            {
                musicPage = new MusicPage(Work) { Back = delegate { ClosePage(); } };
                musicPage.Changed = delegate { SayMusic(musicPage.State); };
            }
            Open(musicPage);
            musicPage.Start();
            SayMusic(musicPage.State);
        }

        void OpenDj()
        {
            if (djPage == null)
            {
                djPage = new DjStartPage(dj, delegate { return Work.Laptop; }, delegate(bool v) { Work.Laptop = v; }) { Leave = delegate { ClosePage(); } };
                djPage.Changed = delegate { SayDj(djPage.State); };
            }
            Open(djPage);
            djPage.Start();
            SayDj(djPage.State);
        }

        void Open(Panel one)
        {
            laptop = Work.Laptop;
            if (engine.EarTest != null) engine.ByEar(null);
            shown = one;
            root.Controls.Add(one);      // lays it out
            one.Visible = true;
        }

        // False: none was open.
        bool ClosePage()
        {
            if (shown == null) return false;
            bool music = shown == musicPage;
            if (music) musicPage.Stop();
            else djPage.Stop();
            Panel old = shown;
            shown = null;
            root.PerformLayout();
            old.Visible = false;
            page.PerformLayout();      // the letters may have another size since
            (music ? page.Music : page.Dj).Focus();
            // He said that this is the other computer: what stood under the other one is old, and is read anew when it comes up.
            if (Work.Laptop != laptop)
            {
                if (!music) SayMusic(Songs);
                else if (!dj.IsOn) SayDj(Ready);
            }
            Poll();
            return true;
        }

        // ---- our equalizer inside Windows ----

        // Adding takes every ticked speaker that is there, taking out takes all of them.
        void Equalize(bool add)
        {
            if (setup.Busy) return;
            setup.Busy = true;
            if (!Ask(add ? Ui.App + " can run the equalizer inside Windows, so it adds no delay. Windows asks for permission once, and all sound stops for a few seconds."
                         : "Take the equalizer out of Windows? Windows asks for permission once, and all sound stops for a few seconds.", false))
            {
                setup.Busy = false;
                return;
            }
            replay = engine.Playing;
            engine.Stop();
            job = add ? "add " + string.Join(",", engine.Speakers.FindAll(delegate(Speaker s) { return Remote.Ticked(engine, s) && s.Connected; })
                                                        .ConvertAll(delegate(Speaker s) { return s.Id; })) + " -Restart"
                      : "remove -Restart";
            setup.Launch(job);
            Poll();
        }

        void Equalized(int code)
        {
            if (code == 3 && Away) Run(Remote.BringUp);
            if (code == 3 && Ask("Windows only accepts sound add-ons signed by Microsoft unless a setting is changed. Allow it for this PC? Other programs could then add unsigned sound add-ons too. You can undo this by removing the equalizer.", true))
            {
                setup.Launch(job + " -AllowUnsigned");
                return;
            }
            setup.Busy = false;
            bool add = job.StartsWith("add");
            if (code == 7) setup.Stuck = true;
            else if (!add && (code == 0 || code == 3010)) setup.Stuck = false;
            if (replay) engine.Play();
            // The sound service has restarted: a Bluetooth headset can then stay silent although Windows plays to it, and nobody can see that.
            bool radio = engine.Speakers.Exists(delegate(Speaker s) { return s.Connected && s.Kind == SpeakerKind.Bluetooth; });
            line.Done(code == 0 ? radio ? "Done. Is a Bluetooth speaker silent? Switch it off and on." : add ? "Done. The equalizer adds no delay now." : "Done. The equalizer is out of Windows."
                    : code == InsideSetup.Refused ? "You said no to Windows. Nothing was changed."
                    : code == 3 ? "Nothing was changed."
                    : code == 1 ? "It did not work. Everything is as before."
                    : code == 5 ? "Another program already changes the sound of a speaker. It was left alone."
                    : code == 6 ? "It is not possible on one of the speakers."
                    : code == 7 ? "Not everything was put back. Please try again."
                    : code == 3010 ? "Restart the PC to finish."
                    : "It did not work.", radio ? 12000 : 6000);
        }

        // With the window away nobody sees its line, so the icon says it.
        void Fault(string what) { if (Away && what.Length > 0) Tell(Ui.App, what); }

        void ToggleLights()
        {
            lightsFault = "";      // the same fault again is said again
            if (lights.Exists) lights.Toggle();
            else
            {
                line.Done(Ui.NoLights);
                Fault(Ui.NoLights);
            }
            Poll();
        }

        // While the lights start or close it is not known who writes their settings.
        void ToggleMic()
        {
            micFault = "";
            if (mic.Exists && lights.Busy.Length == 0) mic.Toggle();
            Poll();
        }

        void Quit()
        {
            if (quit) return;      // the question is open
            quit = true;
            if (On) Run(Remote.BringUp);
            Close();
            quit = false;          // he said no
        }

        bool On { get { return lights.On || engine.Playing; } }

        void ToggleKeys()
        {
            keys.Toggle();
            Poll();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            // A held Enter or Space presses once, also when focus moves on to another button or switch.
            bool held = (msg.LParam.ToInt64() & 0x40000000) != 0;
            if ((keyData == Keys.Enter || keyData == Keys.Space) && held) return true;
            Keys key = keyData & Keys.KeyCode;
            Control target = Control.FromHandle(msg.HWnd);
            if (keys.Visible) keys.Touch();
            if ((keyData & (Keys.Control | Keys.Alt)) == 0 && Shortcut(key, (keyData & Keys.Shift) != 0, held)) return true;
            if (key == Keys.Tab || key == Keys.Left || key == Keys.Right || key == Keys.Up || key == Keys.Down)
            {
                Ctl.Keyboard = true;
                if (target != null) target.Invalidate();
            }
            // Space is Play / Stop, unless he has moved to a button or switch with the keyboard.
            if (keyData == Keys.Space && !(target is Pressable && Ctl.Keyboard))
            {
                Run(Remote.PlayStop);
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        // Only the volume keys repeat while held.
        bool Shortcut(Keys key, bool shift, bool held)
        {
            if (keys.Visible && key == Keys.Tab) { keys.Step(shift ? -1 : 1); return true; }
            if (keys.Visible && key == Keys.Escape) { keys.Toggle(); return true; }
            switch (key)
            {
                case Keys.Escape: return ClosePage() || page.CloseTune();
                case Keys.OemMinus:
                case Keys.Subtract: Run(Remote.Quieter); return true;
                case Keys.Oemplus:
                case Keys.Add: Run(Remote.Louder); return true;
                case Keys.H:
                case Keys.F1: if (!held) ToggleKeys(); return true;
                case Keys.P: if (!held) Run(Remote.PlayStop); return true;
                case Keys.N: if (!held) Run(Remote.SyncSpeakers); return true;
                case Keys.E: if (!held) Run(Remote.AutoEq); return true;
                case Keys.O: if (!held) Run(Remote.Limiter); return true;
                case Keys.L: if (!held) ToggleLights(); return true;
                default: return false;
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            page.FocusSpeakers();      // Enter at start-up means the speakers, never the projector
            sending.Resume();
        }

        // Minimised or hidden, only the lights window still needs a word from here now and then.
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            timer.Interval = Away ? Seldom : Often;
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            timer.Interval = Away ? Seldom : Often;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int dark = 1;
            DwmSetWindowAttribute(Handle, 20, ref dark, 4);
            int dpi = (int)GetDpiForWindow(Handle);      // DeviceDpi is always the main screen's here
            if (dpi == Ui.Dpi) return;
            Ui.SetDpi(dpi);
            Fit();
        }

        // WM_DPICHANGED: WinForms only raises OnDpiChanged for exes that opt in through a target framework and config.
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == remote.Message) { Run(unchecked((int)m.WParam.ToInt64())); return; }
            if (m.Msg != 0x02E0) { base.WndProc(ref m); return; }
            int[] b = new int[4];
            Marshal.Copy(m.LParam, b, 0, 4);
            Ui.SetDpi((int)(m.WParam.ToInt64() & 0xFFFF));
            MinimumSize = Size.Empty;
            Bounds = Rectangle.FromLTRB(b[0], b[1], b[2], b[3]);
            MinimumSize = SizeFromClientSize(new Size(Ui.S(360), Ui.S(420)));
            root.PerformLayout();
            ((Control)shown ?? page).PerformLayout();
            Invalidate(true);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (e.Cancel) return;
            if (engine.EarTest != null) engine.ByEar(null);
            if (e.CloseReason == CloseReason.UserClosing && !sure && !quit && !leaving.Quits)
            {
                e.Cancel = true;
                Hide();
                if (!leaving.New) return;
                Tell(Ui.App + " is still running", "Its icon is next to the clock, maybe behind the small arrow. Click it to open the window, right click it to quit.");
                leaving.Quits = false;
                return;
            }
            if (e.CloseReason == CloseReason.WindowsShutDown) FinishMusic();      // Windows waits for this answer; after its next message it may end the app at any moment
            if (e.CloseReason == CloseReason.WindowsShutDown || !On) return;
            if (!sure && !Confirm()) e.Cancel = true;
            // shortcut: lights that are still starting have no window to close yet and stay; wait for it if that happens to him
            else if (lights.On) lights.TurnOff();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            sending.Rest();
            // Windows may end the process before Run returns, so put things back now.
            if (e.CloseReason == CloseReason.WindowsShutDown) engine.Dispose();
            FinishMusic();
            if (work != null) work.End();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                timer.Dispose();
                remote.Dispose();
                if (Tray.ContextMenuStrip != null) Tray.ContextMenuStrip.Dispose();      // a form can be disposed twice
                Tray.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    // What X does: the app goes on at its icon next to the clock, or quits. A small file remembers it.
    sealed class Leaving
    {
        public static string Memory = System.IO.Path.Combine(Settings.Folder, "close.txt");
        string what = "";      // "" until the first X

        public Leaving()
        {
            try { if (System.IO.File.Exists(Memory)) what = System.IO.File.ReadAllText(Memory); }
            catch (System.IO.IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public bool New { get { return what.Length == 0; } }

        public bool Quits
        {
            get { return what == "quit"; }
            set
            {
                what = value ? "quit" : "keep";
                try { System.IO.File.WriteAllText(Memory, what); }
                catch (System.IO.IOException) { }      // then only the next start does not remember it
                catch (UnauthorizedAccessException) { }
            }
        }
    }

    // The one message place. What needs him is black on white and stays; else what is being worked on, what was just done (2 s),
    // and at rest what is true now, or that a newer version is out: then the switch already says that the speakers are off.
    sealed class MessageLine : Drawn
    {
        const int Must = 1, Working = 2, Finished = 3;
        const int Stays = 2000;

        readonly Engine engine;
        readonly Lights lights;
        readonly Sending sending;
        readonly News news;
        readonly Link cancel = new Link("Cancel", "Cancel the test"), get = new Link("Get it", "Get the new version");
        public Action Resized;
        string message = "", done = "", rest = "", text = "";
        bool problem, playing, phone, found, over, byEar;
        int kind = Finished, until, bar, left, room, ticked, there;
        readonly HashSet<Speaker> away = new HashSet<Speaker>();      // ticked ones that are not connected
        Speaker gone, late;
        string trouble = "";
        float size;
        List<string> lines = new List<string>();

        public bool Out;        // not in step, or nobody knows
        public bool Tuning;     // the equalizer is open

        public MessageLine(Engine engine, Lights lights, Sending sending, News news, Action changed)
        {
            this.engine = engine;
            this.lights = lights;
            this.sending = sending;
            AccessibleRole = AccessibleRole.StaticText;
            this.news = news;
            cancel.Visible = get.Visible = false;
            cancel.Pressed += delegate { engine.CancelTest(); changed(); };
            get.Pressed += delegate
            {
                try { using (Process.Start(news.Site)) { } }
                catch (Exception) { Done("The browser did not open"); }
            };
            Controls.Add(cancel);
            Controls.Add(get);
        }

        public bool Pinned { get { return kind == Must || engine.Testing.Length > 0; } }

        // Over a scrolled page it covers its whole strip.
        public bool Over { set { if (over != value) { over = value; Arrange(left, room); } } }

        // As big as fits on one line, else in small lines. Calm, it is only as wide as its words: the ring is behind it.
        public int Arrange(int x, int width)
        {
            left = x;
            room = width;
            phone = x == 0;
            int pad = Ui.S(phone ? 14 : 18), after = 0;
            Link act = cancel.Visible ? cancel : get.Visible ? get : null;
            if (act != null) after = act.Place(0, 0) + Ui.S(8);
            float brand = Ui.Width(Ui.App, Cut.Bold, Ui.F(15)) + Ui.S(phone ? 14 : 24);
            float free = width - pad - after - (kind == Must && phone ? pad : kind == Must || phone ? brand + Ui.S(14) : Ui.S(210));
            size = Ui.F(phone ? 24 : 36);
            float wide = Ui.Width(text, Cut.Bold, size), least = Ui.F(phone ? 17 : 22);
            if (wide > free) size = Math.Max(least, size * free / wide);
            if (Ui.Width(text, Cut.Bold, size) > free + 1)
            {
                size = Ui.F(phone ? 15 : 17);
                lines = Ui.Wrap(text, Cut.Bold, size, free, 5);
            }
            else lines = new List<string> { text };
            int tall = Math.Max(Ui.S(phone ? 50 : 48), lines.Count > 1 ? lines.Count * Ui.S(20) + Ui.S(8) : 0);
            float used = 0;
            foreach (string l in lines) used = Math.Max(used, Ui.Width(l, Cut.Bold, size));
            if (act != null) act.Location = new Point(pad + (int)used + Ui.S(8), (tall - act.Height) / 2);
            SetBounds(x, 0, phone || over || kind == Must ? width : pad + (int)used + Ui.S(4) + after, tall + (kind == Must && !phone ? Ui.S(6) : 0));
            Invalidate();
            return tall;
        }

        // A small notice. It never takes the place of one that needs him, and is not kept for later either.
        public void Done(string what, int stays = Stays)
        {
            done = what;
            until = Environment.TickCount + stays;
        }

        public void Sync()
        {
            string m = engine.Message, t = engine.Testing;
            bool p = engine.MessageIsProblem, first = rest.Length == 0;
            if (m != message && !p && m.Length > 0) Done(m);
            message = m;

            int count = 0, here = 0;              // ticked, and of those connected
            bool some = false, dropped = false;   // there to be ticked; one has just gone
            Speaker g = null, l = null;
            List<Speaker> all = engine.Speakers;
            for (int i = 0; i < all.Count; i++)
            {
                Speaker s = all[i];
                some |= s.Id.Length == 0 || s.Id != engine.SourceId;
                if (!Remote.Ticked(engine, s)) { away.Remove(s); continue; }      // adding it later is no return
                count++;
                if (s.Connected) here++;
                if (!s.Connected) dropped |= away.Add(s);
                else if (away.Remove(s) && engine.Playing) Done(s.Name + " is back");
                if (g == null && (!s.Connected || s.Problem.Length > 0)) g = s;
                if (l == null && s.Connected && (!s.Measured || s.NotSure)) l = s;
            }
            if (dropped) done = "";               // that is news: no short notice stands before it
            bool ear = l != null && l.NotSure && here > 1;
            if (first || g != gone || l != late || ear != byEar || engine.Playing != playing || p != problem || count != ticked || here != there || some != found || g != null && g.Problem != trouble)
            {
                gone = g;
                late = l;
                byEar = ear;
                problem = p;
                ticked = count;
                there = here;
                found = some;
                playing = engine.Playing;
                trouble = g == null ? "" : g.Problem;
                rest = !some ? "No speaker found. Connect one and it shows up here." : count == 0 ? "Add a speaker to start"
                    : !playing ? (news.Newer.Length > 0 ? "Version " + news.Newer + " is out" : "Press Speakers to start")
                    : ear ? "Set " + l.Name + " by ear" : l != null ? "Press Sync to line up " + l.Name : "Playing in sync";
                if (g == null || !playing) missing = "";
                else if (g.Connected) missing = g.Name + ": " + trouble;
                else
                {
                    string how = g.Kind == SpeakerKind.Bluetooth ? "Switch it on." : g.Kind == SpeakerKind.Screen ? "Switch it on or check the cable." : "Check the cable.";
                    missing = here > 0 ? g.Name + " is not connected. " + how : count == 1 ? "Waiting for " + g.Name + ". " + how
                        : "Waiting for your speakers. They play as soon as one connects.";
                }
            }
            Out = t.Length > 0 || missing.Length > 0 || l != null;

            if (done.Length > 0 && Environment.TickCount - until >= 0) done = "";
            int k = Finished;
            string now = done, busy = lights.Busy;
            if (lights.Failed.Length > 0) { k = Must; now = lights.Failed; }
            else if (sending.Failed.Length > 0) { k = Must; now = sending.Failed; }
            else if (p && m.Length > 0) { k = Must; now = m; }
            else if (t.Length > 0) { k = Working; now = t; }
            else if (busy.Length > 0) { k = Working; now = busy == "Starting" ? "Starting the lights" : "Closing the lights"; }
            else if (missing.Length > 0 && done.Length == 0) { k = Must; now = missing; }      // a short notice goes first, 2 s
            if (k == Must) done = "";      // it must not turn up once that is solved

            string show = now.Length > 0 ? now : Tuning ? "Equalizer: drag a bar up for more" : rest;
            bool offer = news.Newer.Length > 0 && count > 0 && !playing && !Tuning && now.Length == 0;
            if (show != text || k != kind || cancel.Visible != t.Length > 0 || get.Visible != offer)
            {
                kind = k;
                text = show;
                cancel.Visible = t.Length > 0;
                get.Visible = offer;
                AccessibleName = text;
                if (IsHandleCreated) AccessibilityNotifyClients(AccessibleEvents.NameChange, -1);
                int before = Height;
                if (room > 0) Arrange(left, room);
                if (phone && Height != before) Resized();
            }
            int px = t.Length > 0 ? (int)(Math.Max(0, Math.Min(1, engine.TestProgress)) * Width) : 0;
            if (px == bar) return;
            bar = px;
            Invalidate(new Rectangle(0, Height - Ui.S(4), Width, Ui.S(4)));
        }

        string missing = "";

        protected override void Draw(Graphics g, Rectangle clip)
        {
            bool must = kind == Must;
            Brush ink = must ? Ui.Black : Ui.White;
            int tall = Height - (must && !phone ? Ui.S(6) : 0), pad = Ui.S(phone ? 14 : 18);
            if (must) g.FillRectangle(Ui.White, 0, 0, Width, tall);
            float y = tall / 2f - (lines.Count - 1) * Ui.S(10);
            foreach (string l in lines) { Ui.Write(g, l, Cut.Bold, size, ink, pad, y); y += Ui.S(20); }
            if (must && !phone || phone && !must) Ui.WriteRight(g, Ui.App, Cut.Bold, Ui.F(15), ink, Width - Ui.S(phone ? 14 : 24), Ui.S(24));
            if (bar > 0) g.FillRectangle(Ui.White, 0, Height - Ui.S(4), bar, Ui.S(4));
        }
    }

    // Everything under the message: places it all for the size of the window, and scrolls when that is too small.
    sealed class Page : ScrollPage
    {
        public const int Phone = 760;       // narrower than this, everything stands under each other
        const int Low = 44;                 // no row gets lower than a finger needs
        const int Head = 32, Between = 9;   // a line with the names of the columns; the space between two rows, with a line in it

        const string For = "The lights hear the room, for music from another computer";

        readonly Engine engine;
        readonly Lights lights;
        readonly Microphone mic;
        readonly Switch room = new Switch("Microphone mode", "Microphone mode, on or off", For);      // hangs on Lights
        public readonly Block Music = new Block(), Dj = new Block();      // each opens a page of its own
        readonly Switch show = new Switch("Lights", "Lights, on or off"), play = new Switch("Speakers", "Speakers, play or stop");
        readonly Stage stage;
        readonly Tune tune;
        readonly Row all;
        readonly List<Row> rows = new List<Row>();
        readonly List<Pick> picks = new List<Pick>();      // with nobody added yet: whom he can add
        public readonly Print Print = new Print();
        readonly Foot foot;
        readonly Dictionary<Speaker, float> share = new Dictionary<Speaker, float>();    // each volume as a part of the loudest one
        float set;                          // what "All speakers" was last set to
        float stood;                        // and where that left the loudest one, which is less once the loudest has left
        // For each one away while "All speakers" was used: where it stood when it was first used after that one left.
        readonly Dictionary<Speaker, float> missed = new Dictionary<Speaker, float>();
        bool held, arranging;
        public Action Moved;

        public Page(Engine engine, Lights lights, Microphone mic, Sending sending, Leaving leaving, InsideSetup setup, Action<int> run,
                    Action toggleLights, Action toggleMic, Action toggleKeys, Action<bool> equalize)
        {
            this.mic = mic;
            this.engine = engine;
            this.lights = lights;
            AccessibleName = "Speakers";
            stage = new Stage(engine, delegate { run(Remote.SyncSpeakers); }, delegate { run(Remote.AutoEq); });
            tune = new Tune(engine, setup, equalize, delegate { CloseTune(); });
            foot = new Foot(engine, sending, leaving, toggleKeys);
            all = new Row(null);
            all.Changed += delegate { SetAll(all.Value); };
            show.Pressed += delegate { toggleLights(); };
            room.Pressed += delegate { toggleMic(); };
            play.Pressed += delegate { run(Remote.PlayStop); };
            tune.Visible = false;
            stage.Controls.Add(tune);
            Controls.Add(show);
            Controls.Add(room);
            Controls.Add(play);
            Controls.Add(Music);
            Controls.Add(Dj);
            Controls.Add(stage);
            Controls.Add(all);
            Controls.Add(foot);
            foot.LocationChanged += delegate { if (Moved != null) Moved(); };      // scrolling moves it, and is heard of at once
            stage.TabIndex = 10;
            all.TabIndex = 11;
            foot.TabIndex = 1000;
            AutoScroll = true;      // last: it lays out at once
        }

        public void FocusSpeakers() { play.Focus(); }
        public bool Tuning { get { return tune.Speaker != null; } }

        // ---- the volume of everything ----

        // Everybody keeps his part of the loudest one. The parts are read again only when he changed one of them himself: not during
        // a drag, and not at zero, where they could not be read back.
        public void SetAll(float volume)
        {
            float top = Remote.Loudest(engine), part;
            List<Speaker> speakers = engine.Speakers;
            if (top > 0 && !(all.Dragging && held) && !InStep())
            {
                share.Clear();
                foreach (Speaker s in speakers) if (Counts(s)) share[s] = engine.GetVolume(s) / top;
            }
            // parts that are all nothing could never be turned up again
            if (!speakers.Exists(delegate(Speaker s) { float p; return Counts(s) && (!share.TryGetValue(s, out p) || p > 0); })) share.Clear();
            held = all.Dragging;
            set = volume;
            foreach (Speaker s in speakers)
            {
                if (!Counts(s)) continue;
                if (!share.TryGetValue(s, out part))
                {
                    if (top > 0) continue;      // it came back in the middle of a drag: it keeps its volume until the next one
                    share[s] = part = 1;
                }
                engine.SetVolume(s, volume * part);
            }
            Turned(top, Remote.Loudest(engine));
            foreach (Row r in rows) if (!r.Dragging) r.Value = engine.GetVolume(r.Speaker);
        }

        bool Counts(Speaker s) { return Remote.Ticked(engine, s) && s.Connected; }

        // "All speakers" took the loudest one from one level to another: those away have to follow when they are back.
        public void Turned(float from, float to)
        {
            if (!engine.Speakers.Exists(delegate(Speaker s) { return Counts(s); })) return;      // nobody there, so no level
            float was;
            if (from > 0)
                foreach (Speaker s in engine.Speakers)
                {
                    if (s.Connected || !Remote.Ticked(engine, s)) continue;
                    if (!missed.TryGetValue(s, out was)) missed[s] = from;
                    // a row moved, or the loudest dropped out, since "All speakers" was last used: that does not count
                    else if (stood > 0 && Math.Abs(from - stood) >= 0.02f) missed[s] = was * from / stood;
                }
            stood = to;
        }

        // Down only, by as much as "All speakers" stands lower than then.
        public void Returned()
        {
            float was;
            foreach (Speaker s in engine.Speakers)
            {
                if (!s.Connected || !missed.TryGetValue(s, out was)) continue;
                if (stood < was && Remote.Ticked(engine, s)) engine.SetVolume(s, engine.GetVolume(s) * stood / was);
                missed.Remove(s);
            }
        }

        // Windows rounds a volume a little, so nearly the same is the same. Without the one whose part is everything the parts
        // are old: the slider shows the loudest one, and has to move that one to where it says.
        bool InStep()
        {
            float most = 0;
            foreach (Speaker s in engine.Speakers)
            {
                float part;
                if (!Counts(s)) continue;
                if (!(share.TryGetValue(s, out part) && Math.Abs(engine.GetVolume(s) - part * set) < 0.02f)) return false;
                most = Math.Max(most, part);
            }
            return most == 1;
        }

        // ---- the equalizer ----

        void Open(Row row)
        {
            if (tune.Speaker == row.Speaker) { CloseTune(); return; }
            foreach (Row r in rows) r.Link.Open = r == row;
            tune.Show(row.Speaker);
            stage.Open = true;
            PerformLayout();
        }

        public bool CloseTune()
        {
            if (tune.Speaker == null) return false;
            Row row = rows.Find(delegate(Row r) { return r.Speaker == tune.Speaker; });
            if (row != null)
            {
                row.Link.Open = false;
                if (tune.ContainsFocus) row.Link.Focus();
            }
            tune.Show(null);
            stage.Open = false;
            PerformLayout();
            return true;
        }

        // ---- up to date ----

        public void Sync(bool outOfStep)
        {
            bool waiting = Remote.Waiting(engine);
            play.Checked = engine.Playing;
            play.Under = !engine.Playing ? "Off" : waiting ? "Waiting" : "On";
            bool there = lights.Exists;
            show.Enabled = there;
            show.Checked = lights.On;
            show.Under = !there ? "Not found" : lights.Busy.Length > 0 ? lights.Busy : lights.Running ? "On" : "Off";
            show.AccessibleDescription = there ? show.Under : Ui.NoLights;
            room.Enabled = there && lights.Busy.Length == 0;
            room.Checked = mic.On;
            room.Under = mic.Busy.Length > 0 ? "Wait" : mic.On ? "On" : "Off";
            room.Note = mic.Failed.Length > 0 ? mic.Failed : mic.On && engine.Playing ? "Waits while Speakers is on: the lights follow the speakers" : For;

            bool arrange = Match();
            play.Next = !engine.Playing && rows.Count > 0;
            arrange |= stage.Sync(outOfStep);
            if (tune.Speaker != null) arrange |= tune.Sync();      // before the rows: they set the limiter's reading back
            float longest = 0, most = 0, loud = 0;
            int here = 0;
            for (int i = 0; i < rows.Count; i++) if (rows[i].Speaker.Connected) { longest = Math.Max(longest, Reach(rows[i].Speaker)); here++; }
            for (int i = 0; i < rows.Count; i++) most = Math.Max(most, Wait(rows[i].Speaker, longest));
            for (int i = 0; i < rows.Count; i++) loud = Math.Max(loud, rows[i].Sync(engine, (int)Math.Round(Wait(rows[i].Speaker, longest)), most >= 0.5f, here > 1));
            all.Silent = !engine.Playing || waiting;
            all.Visible = rows.Count > 0;
            if (!all.Dragging)
            {
                all.Value = Remote.Loudest(engine);
                held = false;
            }
            all.SetLevel(loud);

            if (foot.Sync())
            {
                Offer();
                arrange = true;
            }
            if (arrange) PerformLayout();
        }

        public static float Reach(Speaker s) { return s.LateMs - s.NudgeMs; }

        // How long this one waits for the others: while playing the engine knows, before that it is the difference.
        float Wait(Speaker s, float longest)
        {
            return !s.Connected || s.Direct ? 0 : engine.Playing ? s.HoldMs : longest - Reach(s);
        }

        // One row per ticked speaker. A new one goes last, so nothing moves under his mouse.
        bool Match()
        {
            List<Speaker> list = engine.Speakers;
            bool changed = false, first = rows.Count == 0;
            for (int i = rows.Count - 1; i >= 0; i--)
            {
                Row row = rows[i];
                if (Remote.Ticked(engine, row.Speaker) && list.Contains(row.Speaker)) continue;
                if (tune.Speaker == row.Speaker) CloseTune();
                rows.RemoveAt(i);
                Controls.Remove(row);
                row.Dispose();
                changed = true;
            }
            for (int i = 0; i < list.Count; i++)
            {
                if (!Remote.Ticked(engine, list[i])) continue;
                int at = 0;
                while (at < rows.Count && rows[at].Speaker != list[i]) at++;
                if (at < rows.Count) continue;
                rows.Add(Make(list[i]));
                changed = true;
            }
            if (!changed) return false;
            // Bluetooth, wired, screens, virtual outputs
            if (first) rows.Sort(delegate(Row a, Row b)
            {
                int by = (int)a.Speaker.Kind - (int)b.Speaker.Kind;
                return by != 0 ? by : engine.Speakers.IndexOf(a.Speaker) - engine.Speakers.IndexOf(b.Speaker);
            });
            SuspendLayout();      // one that is not on the page yet does not know how wide that is
            for (int i = 0; i < rows.Count; i++)
            {
                rows[i].TabIndex = 12 + i;
                if (rows[i].Parent == null) Controls.Add(rows[i]);
            }
            ResumeLayout(false);
            return true;
        }

        // With nobody added yet the speakers fill the page; programs only if there is no real one.
        void Offer()
        {
            Pick held = picks.Find(delegate(Pick p) { return p.Focused; });
            foreach (Pick p in picks) p.Dispose();
            picks.Clear();
            foot.Offered.Clear();
            if (rows.Count == 0)
            {
                List<Speaker> free = engine.Speakers.FindAll(delegate(Speaker s) { return s.Id.Length == 0 || s.Id != engine.SourceId; });
                List<Speaker> real = free.FindAll(delegate(Speaker s) { return s.Connected && s.Kind != SpeakerKind.Virtual; });
                foot.Offered.AddRange(real.Count > 0 ? real : free);
            }
            foreach (Speaker s in foot.Offered)
            {
                Speaker one = s;
                Pick p = new Pick(s.Name);
                p.TabIndex = 12 + picks.Count;
                p.Pressed += delegate { engine.SetOn(one, true); };
                picks.Add(p);
                Controls.Add(p);
            }
            if (held == null) return;
            PerformLayout();      // first, or the page scrolls to where the new one is not yet
            ((Control)picks.Find(delegate(Pick p) { return p.Text == held.Text; }) ?? play).Focus();      // added: the switch is what he presses next
        }

        Row Make(Speaker s)
        {
            Row row = new Row(s);
            row.Changed += delegate { engine.SetVolume(s, row.Value); };
            row.Link.Pressed += delegate { Open(row); };
            row.Ear.Pressed += delegate { if (tune.Speaker != s) Open(row); tune.Listen(); };
            return row;
        }

        // ---- layout ----

        static int Gap { get { return Ui.S(6); } }

        // Whether what c stands in is as narrow as a phone. Its own width also loses the scroll bar.
        public static bool Narrow(Control c) { return c.Parent != null && c.Parent.Width < Ui.S(Phone); }

        // Where the part next to the switches begins; 0 on a narrow window, where it stands under them.
        public static int StageLeft(int width) { return width < Ui.S(Phone) ? 0 : (width - Gap) / 3 + Gap; }

        protected override void OnLayout(LayoutEventArgs e)
        {
            if (arranging || Width < Ui.S(200)) return;
            arranging = true;
            bool bar = VerticalScroll.Visible;
            int thick = bar ? Width - ClientSize.Width : SystemInformation.VerticalScrollBarWidth;
            int total = Place(bar ? Width - thick : Width);
            if ((total > Height) != bar) total = Place(bar ? Width : Width - thick);
            AutoScrollMinSize = new Size(0, total);
            base.OnLayout(e);
            arranging = false;
            if (Moved != null) Moved();
        }

        // Places everything for this width and says how tall it is.
        int Place(int width)
        {
            int up = AutoScrollPosition.Y, y = up, stageLeft = StageLeft(Width), below = foot.Arrange(width);
            bool open = tune.Speaker != null, small = stageLeft == 0, none = rows.Count == 0;
            int count = none ? picks.Count : rows.Count, between = Ui.S(Between), names = Ui.S(Head), head, top, unit;
            int right = small ? width : stageLeft - Gap, low = room.Need(For, right);
            Print.Clear();
            if (small)
            {
                Blocks(ref y, right, Ui.S(84), low);
                head = open ? tune.Need(width) : stage.Need(width);
                top = Ui.S(Row.Bar);
                unit = none ? Ui.S(Row.Bar) : Ui.S(Row.Bar + Low);
            }
            else
            {
                int free = Height - below - between * (count + (none ? 0 : 1)) - between / 2 - names * (none ? 1 : 2);
                int least = count * Ui.S(Low) + (none ? 0 : Ui.S(Low) * 8 / 5), closed = Math.Max(Math.Max(stage.Need(width - stageLeft), Height * 28 / 100), low + Gap + 2 * Ui.S(72));
                // open, the bands get more room to be set exactly, as far as the rows can spare it
                head = !open ? closed : Math.Max(Math.Max(closed, tune.Need(width - stageLeft) + Ui.S(48)), Math.Min(Height * 42 / 100, free - least));
                int left = Math.Max(least, free - head);
                unit = none ? Math.Min(Ui.S(84), left / Math.Max(1, count)) : Math.Max(Ui.S(Low), (int)(left / (count + 1.6f)));
                top = left - count * unit;
                int at = y;
                Blocks(ref at, right, (head - low - Gap) / 2, low);
            }
            stage.SetBounds(stageLeft, y, width - stageLeft, head);
            tune.SetBounds(0, small ? 0 : Ui.S(48), stage.Width, stage.Height - (small ? 0 : Ui.S(48)));
            tune.PerformLayout();      // its words can change while its size stays
            y += head + between;

            int margin = Ui.S(small ? 14 : 24), volume = width - margin + Ui.S(6) - Print.Wide("Volume");
            if (none)
            {
                if (count > 0) Names(ref y, up, width, margin, "Press a speaker to add it");
                foreach (Pick p in picks) Put(p, ref y, up, width, unit, p != picks[0]);
            }
            else
            {
                string drag = "Drag a bar to change its volume.", moves = drag + " The bright part moves with the music.";
                Names(ref y, up, width, margin, margin + Print.Wide(moves) < volume ? moves : drag, volume, "Volume");
                Put(all, ref y, up, width, top, false);
                if (small) Names(ref y, up, width, margin, "Speaker", volume, "Volume");
                else Names(ref y, up, width, margin, "Speaker", width - Ui.S(Row.Facts), "Delay", width - Ui.S(Row.Sound), "Sound", volume, "Volume");
                foreach (Row row in rows) Put(row, ref y, up, width, unit, row != rows[0]);
            }
            y -= between - between / 2;
            foot.SetBounds(0, small ? y : Math.Max(y, up + Height - below), width, below);
            Invalidate();
            return foot.Bottom - up;
        }

        // Two above two, and between them what hangs on Lights: it touches that one only.
        void Blocks(ref int y, int right, int tall, int low)
        {
            int mid = (right + Gap) / 2, under = y + tall, second = under + low + Gap;
            Set(show, 0, y, mid - Gap, under);
            Set(play, mid, y, right, under - Gap);
            Set(room, 0, under, right, under + low);
            y = second + tall;
            Set(Music, 0, second, mid - Gap, y);
            Set(Dj, Music.Parent == null ? 0 : mid, second, right, y);      // no Music in this copy: its place too
        }

        // A thin line and the names of the columns under it: each one after its place.
        void Names(ref int y, int up, int width, params object[] names)
        {
            Print.Line(0, y - up - Ui.S(Between) / 2 - 1, width);
            for (int i = 0; i < names.Length; i += 2) Print.Say((string)names[i + 1], Ui.Grey, (int)names[i], y - up + Ui.S(Head) / 2f);
            y += Ui.S(Head);
        }

        void Put(Control c, ref int y, int up, int width, int tall, bool line)
        {
            if (line) Print.Line(0, y - up - Ui.S(Between) / 2 - 1, width);
            c.SetBounds(0, y, width, tall);
            y = c.Bottom + Ui.S(Between);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Ui.Begin(e.Graphics);
            e.Graphics.TranslateTransform(0, AutoScrollPosition.Y);
            Print.Draw(e.Graphics);
        }

        static void Set(Control c, int left, int top, int right, int bottom) { c.SetBounds(left, top, right - left, bottom - top); }
    }

    // Windows draws its scroll bar in grey, so this one lies over it.
    sealed class ScrollStrip : Drawn
    {
        readonly Page page;
        int at, all, seen, grab = -1;       // grab: where on the thumb he holds it
        bool over;

        public ScrollStrip(Page page)
        {
            this.page = page;
            Visible = false;
            AccessibleRole = AccessibleRole.ScrollBar;
            AccessibleName = "Scroll";
            page.Moved = Sync;
        }

        public void Sync()
        {
            int bar = page.VerticalScroll.Visible ? page.Width - page.ClientSize.Width : 0;
            if (bar > 0) SetBounds(page.Right - bar, page.Top, bar, page.Height);
            Visible = bar > 0 && page.Visible;
            int y = -page.AutoScrollPosition.Y, total = page.DisplayRectangle.Height, part = page.ClientSize.Height;
            if (y == at && total == all && part == seen) return;
            at = y;
            all = total;
            seen = part;
            Invalidate();
        }

        int Room { get { return Height - Ui.S(8); } }

        Rectangle Thumb()
        {
            int h = Math.Min(Room, Math.Max(Ui.S(32), (int)((long)Room * seen / Math.Max(1, all))));
            int y = all > seen ? (int)((long)(Room - h) * at / (all - seen)) : 0;
            return new Rectangle((Width - Ui.S(6)) / 2, Ui.S(4) + y, Ui.S(6), h);
        }

        void To(int y)
        {
            page.AutoScrollPosition = new Point(0, y);
            Sync();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Rectangle t = Thumb();
            if (e.Y < t.Top) To(at - seen);
            else if (e.Y >= t.Bottom) To(at + seen);
            else grab = e.Y - t.Top;
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int free = Room - Thumb().Height;
            if (grab >= 0 && free > 0) To((int)((long)(e.Y - grab - Ui.S(4)) * (all - seen) / free));
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            grab = -1;
            Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e) { To(at - e.Delta); }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); over = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); over = false; Invalidate(); }

        protected override void Draw(Graphics g, Rectangle clip)
        {
            g.FillRectangle(over || grab >= 0 ? Ui.White : Ui.Grey, Thumb());
        }
    }

    // What the big number means, the number, what the microphone can do, and the eclipse: the dark disc slips off the light when the
    // speakers are out of step.
    sealed class Stage : Drawn
    {
        const int Ring = 150;       // what the eclipse takes at most of the width

        readonly Engine engine;
        readonly Link sync = new Link("Sync speakers", "Sync speakers", "Uses the microphone, so all play at the same time"),
            auto = new Link("Auto EQ for all", "Auto EQ all speakers", "Uses the microphone, so the sound fits the room");
        readonly GraphicsPath light = new GraphicsPath(), dark = new GraphicsPath();
        float slip;             // 0 in place, 1 slipped
        int total = -2;         // -1: no added speaker is connected, so there is no delay
        bool measured, open, added;
        string sentence;
        public string Sentence { get { return sentence; } }
        List<string> words = new List<string>();
        int wordsAt, line;      // line: where the words end and what is under them begins
        float size;             // of the number

        public Stage(Engine engine, Action pressed, Action autoEq)
        {
            this.engine = engine;
            AccessibleRole = AccessibleRole.StaticText;
            sync.Pressed += delegate { pressed(); };
            auto.Pressed += delegate { autoEq(); };
            Controls.Add(sync);
            Controls.Add(auto);
        }

        bool Small { get { return Page.Narrow(this); } }

        public bool Open        // the equalizer lies over the number and the ring
        {
            set { open = value; sync.Visible = auto.Visible = added && !open; Invalidate(); }
        }

        // True: it needs to be laid out again.
        public bool Sync(bool outOfStep)
        {
            int ms = -1;
            bool any = false, arrange = false;
            List<Speaker> speakers = engine.Speakers;
            for (int i = 0; i < speakers.Count; i++)
            {
                if (!Remote.Ticked(engine, speakers[i])) continue;
                any = true;
                if (speakers[i].Connected) ms = (int)Math.Round(engine.TotalMs);
            }
            if (sentence == null || ms != total || engine.TotalMeasured != measured || any != added)
            {
                total = ms;
                measured = engine.TotalMeasured;
                added = any;
                AccessibleName = ms < 0 ? "Total delay: no speaker connected" : "Total delay " + ms + " ms" + (measured ? "" : ", estimated");
                string says = !added ? (speakers.Count > 0 ? "Then press Speakers to start. You can add more later." : "")
                    : ms < 0 ? "No speaker is connected." : Heard(ms) + (measured ? "" : " Estimated until all speakers are timed.");
                arrange = says != sentence;
                sentence = says;
                Open = open;
            }
            sync.Enabled = auto.Enabled = engine.Testing.Length == 0;
            float to = outOfStep ? 1 : 0;
            if (slip == to) return arrange;
            slip = Math.Abs(to - slip) < 0.02f ? to : slip + (to - slip) * 0.4f;      // a short snap: some eight steps
            Eclipse();
            return arrange;
        }

        // The number in words.
        static string Heard(int ms)
        {
            if (ms < 30) return "Too short to hear.";
            string part = ms < 75 ? "a twentieth of a" : ms < 135 ? "a tenth of a" : ms < 183 ? "a sixth of a" : ms < 225 ? "a fifth of a" : ms < 290 ? "a quarter of a"
                : ms < 415 ? "a third of a" : ms < 750 ? "half a" : "a";
            return "You hear everything about " + part + " second late.";
        }

        void Eclipse()
        {
            if (Small) return;
            float d = Math.Max(Ui.S(120), Math.Min(Ui.S(Ring) / 0.68f, (added ? sync.Top : Height) / 0.56f)), edge = d * 0.092f, inner = d - edge * 2;      // it ends above the links
            float x = Width - d * 0.68f, y = -d * 0.44f;
            light.Reset();
            light.AddEllipse(x, y, d, d);
            dark.Reset();
            dark.AddEllipse(x + edge + inner * 0.34f * slip, y + edge - inner * 0.14f * slip, inner, inner);
            Invalidate(new Rectangle((int)x - 1, 0, Width, Height));
        }

        // Breaks its words for this width and says how tall it has to be.
        public int Need(int width)
        {
            bool s = Small;
            wordsAt = Ui.S(s ? 14 : 18) + (total < 0 ? 0 : Print.Wide("Delay") + Ui.S(4));
            words = Ui.Wrap(sentence ?? "", Cut.Text, Ui.F(15), width - wordsAt - Ui.S(s ? 14 : Ring), 3);
            line = Ui.S(s ? 14 : 52) + words.Count * Ui.S(20);
            int most = s ? width : Math.Max(Ui.S(200), width * 46 / 100);
            sync.Place(0, 0, most);
            auto.Place(0, 0, most);
            return line + Ui.S(6) + (added ? sync.Height + auto.Height + Ui.S(4) : 0) + (s && total >= 0 ? Ui.S(84) : 0);
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (Width < Ui.S(100)) return;
            bool s = Small;
            int pad = Ui.S(s ? 14 : 18), links = Math.Max(sync.Width, auto.Width), high = s ? Ui.S(84) : Height - line;
            // as wide as three digits get, so that nothing moves when the number changes
            float one = (Ui.Width("888", Cut.Normal, 100) + Ui.Width("ms", Cut.Normal, 42) + 5) / 100;
            size = Math.Min(high / 0.8f, (Width - pad * 2 - (s ? 0 : links + Ui.S(20))) / one);
            int x = s ? Ui.S(4) : pad + (int)(size * one) + Ui.S(24);
            auto.Location = new Point(x, Height - auto.Height);
            sync.Location = new Point(x, auto.Top - sync.Height);
            Eclipse();
            Invalidate();
        }

        protected override void Draw(Graphics g, Rectangle clip)
        {
            bool s = Small;
            g.FillRectangle(Ui.Black, clip);
            float right = Width - Ui.S(24), x = Ui.S(s ? 14 : 18), first = Ui.S(s ? 18 : 60);
            if (!open)
            {
                if (total >= 0)
                {
                    Ui.Write(g, "Delay", Cut.Narrow, Ui.F(15), Ui.Grey, x, first);
                    float baseline = (s ? line + Ui.S(78) : Height - Ui.S(4)), wide = Ui.Width(total.ToString(CultureInfo.InvariantCulture), Cut.Normal, size);
                    Ui.Write(g, total.ToString(CultureInfo.InvariantCulture), Cut.Normal, size, Ui.White, x, baseline - size * 0.334f);
                    Ui.Write(g, "ms", Cut.Normal, size * 0.42f, Ui.White, x + wide + size * 0.05f, baseline - size * 0.42f * 0.334f);
                }
                for (int i = 0; i < words.Count; i++) Ui.Write(g, words[i], Cut.Text, Ui.F(15), Ui.White, wordsAt, first + i * Ui.S(20));
                if (added && !s) g.FillRectangle(Ui.Rule, sync.Left - Ui.S(8), sync.Top, 1, Height - sync.Top);
            }
            if (s) return;      // the message has the name then
            if (open) { Ui.WriteRight(g, Ui.App, Cut.Bold, Ui.F(15), Ui.White, right, Ui.S(24)); return; }
            g.FillPath(Ui.White, light);
            g.FillPath(Ui.Black, dark);
            // the name is white, and black exactly where the light passes under it
            Ui.WriteRight(g, Ui.App, Cut.Bold, Ui.F(15), Ui.White, right, Ui.S(24));
            GraphicsState before = g.Save();
            g.SetClip(light, CombineMode.Intersect);
            g.SetClip(dark, CombineMode.Exclude);
            Ui.WriteRight(g, Ui.App, Cut.Bold, Ui.F(15), Ui.Black, right, Ui.S(24));
            g.Restore(before);
        }
    }

    // A speaker to add, as big as a row.
    sealed class Pick : Pressable
    {
        public Pick(string name) { Text = name; AccessibleName = "Add " + name; }

        protected override AccessibleRole Role { get { return AccessibleRole.PushButton; } }

        protected override void Draw(Graphics g, Rectangle clip)
        {
            bool lit = hover || Marked, small = Page.Narrow(this);
            g.Clear(lit ? Color.White : Color.Black);
            Brush ink = lit ? Ui.Black : Ui.White;
            float pad = Ui.S(small ? 14 : 24), add = Width - pad - Ui.Width("Add", Cut.Text, Ui.F(15)), size = Height * 0.88f;
            string name = Text;
            Cut cut = Cut.Expanded;
            Ui.Fit(ref name, ref cut, ref size, Ui.F(22), add - pad * 2);
            Ui.Write(g, name, cut, size, ink, pad, Height / 2f);
            Ui.WriteLink(g, "Add", Cut.Text, ink, add, Height / 2f);
            if (Marked) g.FillRectangle(Ui.Red, 0, Height - Ui.S(6), Width, Ui.S(6));
        }
    }

    // One volume. The bar on the left is the slider: red up to the white grip, the brighter red what plays right now, all of it dark while
    // nothing plays. The name on it is drawn in pieces, each in the colour that shows there. Beside it, or under it on a phone, the facts.
    sealed class Row : Slider
    {
        public const int Bar = 60, Facts = 458, Sound = 278;      // the bar's height on a phone; where the columns begin, from the right

        public readonly Speaker Speaker;        // null: the volume of all
        public readonly Link Link, Ear;         // opens the equalizer; the same, with the test by ear, for one that could not be timed
        string title;
        string[] info = { "", "", "" };         // the delay, what goes with it, and the delay with the word Delay
        bool silent = true, gone;
        float meter;                            // 0..1 on a dB scale
        int late, wait, state;
        Rectangle bar;
        string name;
        Cut nameCut;
        float nameSize, percentSize;

        public Row(Speaker speaker)
        {
            Speaker = speaker;
            title = speaker == null ? "All speakers" : speaker.Name;
            AccessibleName = title + " volume";
            if (speaker == null) return;
            Link = new Link("Equalizer", title + " equalizer");
            Link.Cut = Cut.Narrow;
            Controls.Add(Link);
            Ear = new Link("Set by ear", title + " set by ear") { Cut = Cut.Narrow, Visible = false };
            Controls.Add(Ear);
        }

        public override string ValueText { get { return (int)Math.Round(Value * 100) + "%"; } }
        public Rectangle Fill { get { return bar; } }

        protected override bool Locked { get { return Speaker != null && !Speaker.Connected; } }      // one with a problem can still be turned
        protected override float FromText(float v) { return v / 100; }
        protected override float Snap(float v) { return (float)Math.Round(v * 100) / 100; }
        protected override float PerPixel { get { return 1f / Math.Max(1, bar.Width); } }

        // Only the bar can be taken hold of, not the words beside it, and only while it is drawn.
        protected override void OnMouseDown(MouseEventArgs e) { if (!gone && bar.Contains(e.Location)) base.OnMouseDown(e); }

        // A click goes down to where he clicked, but up by 5 points at most. None counts right after a press on a button or link:
        // the second click of a double click there would set the row that has moved under the mouse.
        protected override float At(Point p)
        {
            if ((uint)(Environment.TickCount - Clicked) <= (uint)SystemInformation.DoubleClickTime) return float.NaN;
            return Math.Min((float)Math.Floor(Value * 100 + 5.001f) / 100, p.X * PerPixel);
        }

        public bool Silent { set { if (silent != value) { silent = value; Invalidate(); } } }

        // ---- what it says ----

        // Brings the row up to date and says how loud the music is on it. waits: ms it waits for the others. company: another one is there.
        public float Sync(Engine engine, int waits, bool others, bool company)
        {
            Speaker s = Speaker;
            Silent = !engine.Playing;
            if (s.Name != title)
            {
                title = s.Name;
                AccessibleName = title + " volume";
                Link.AccessibleName = title + " equalizer";
                Ear.AccessibleName = title + " set by ear";
                OnSizeChanged(EventArgs.Empty);      // fits the new name
            }
            int now = !s.Connected ? 1 : s.Problem.Length > 0 ? 2 : s.NotSure && company ? 6 : !s.Measured ? 3 : others ? 4 : 5, l = Math.Max(0, (int)Math.Round(s.LateMs));      // set by ear it can come out below 0
            if (state != now || l != late || waits != wait || now == 2 && info[1] != s.Problem)
            {
                state = now;
                late = l;
                wait = waits;
                gone = Link.OnWhite = now < 3;
                Ear.Visible = now == 6;
                bool blue = s.Kind == SpeakerKind.Bluetooth;
                info = now == 1 ? new string[] { "Not connected", "Comes back by itself", "Not connected" }
                    : now == 2 ? new string[] { "Does not play", s.Problem, "Does not play" }
                    : now == 6 ? new string[] { "Not timed", "", "Not timed" }
                    : now == 3 ? new string[] { "About " + l + " ms", "Not measured, press Sync", "Delay about " + l + " ms" }
                    : new string[] { l + " ms", waits > 0 ? "Waits " + waits + " ms to match" : now == 4 ? (blue ? "Bluetooth, the slowest" : "The slowest")
                        : blue ? "Bluetooth" : "", "Delay " + l + " ms" };
                AccessibleDescription = info[2] + ". " + info[1];
                Invalidate();
            }
            if (!Dragging) Value = engine.GetVolume(s);
            float level = gone || !engine.Playing ? 0 : s.Level;
            s.Level = 0;
            s.ReductionDb = 0;          // the player only raises it
            SetLevel(level);
            return level;
        }

        // ---- the picture ----

        // Called about 15 times a second: falls slowly, jumps up at once, repaints only the piece that changed.
        public void SetLevel(float level)
        {
            float to = level <= 0.004f ? 0 : (float)((20 * Math.Log10(Math.Min(1f, level)) + 48) / 48);
            int before = Lit;
            meter = Math.Max(Math.Max(0, to), meter - 0.07f);
            int after = Lit;
            if (after != before && !silent) Invalidate(new Rectangle(Math.Min(before, after), 0, Math.Abs(after - before), bar.Height));
        }

        int Lit { get { return (int)(meter * Value * bar.Width); } }
        int Grip { get { return Ui.S(Dragging ? 24 : hover ? 18 : 12); } }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (Width < Ui.S(200) || Height == 0) return;
            bool small = Page.Narrow(this);
            int pad = Ui.S(small ? 14 : 24), room = Ui.S(small ? 92 : Speaker == null ? 250 : 156);
            percentSize = Math.Min(Height * 0.88f, Ui.F(100) * room / Ui.Width("100%", Cut.Condensed, Ui.F(100)));
            bar = small ? new Rectangle(0, 0, Width - pad - room - Ui.S(10), Ui.S(Bar)) : new Rectangle(0, 0, Width - Ui.S(Facts + 20), Height);
            name = title;
            nameCut = Cut.Expanded;
            nameSize = Math.Min(bar.Height * 0.88f, small ? bar.Height : Width * (Speaker == null ? 0.14f : 0.078f));
            Ui.Fit(ref name, ref nameCut, ref nameSize, Ui.F(small ? 17 : 22), bar.Width - pad - Ui.S(small ? 20 : 48));
            if (Link != null) Link.Place(Width - (small ? pad - Ui.S(10) + Link.Place(0, 0) : Ui.S(Sound + 10)), small ? bar.Bottom : (Height - Ui.S(Link.Tall)) / 2);
            if (Ear != null) Ear.Place(small ? Ui.S(14) + Print.Wide("Not timed", Cut.Bold) : Width - Ui.S(Facts - 6) + (int)Ui.Width("Not timed", Cut.Bold, Ui.F(17)), Link.Top);
            Invalidate();
        }

        protected override void Draw(Graphics g, Rectangle clip)
        {
            g.FillRectangle(gone ? Ui.White : Ui.Black, clip);
            if (gone) Title(g, clip, Ui.Black, 0, Width);
            else
            {
                int grip = Grip, edge = Math.Max(grip, Math.Min(bar.Width, (int)Math.Round(Value * bar.Width) + grip / 2)), start = edge - grip;
                g.FillRectangle(Track, bar);
                g.FillRectangle(silent ? Still : Ui.Rest, 0, 0, start, bar.Height);
                if (!silent) g.FillRectangle(Ui.Red, 0, 0, Math.Min(start, Lit), bar.Height);
                g.FillRectangle(Ui.White, start, 0, grip, bar.Height);
                Title(g, clip, silent ? Ui.White : Ui.Black, 0, start);
                Title(g, clip, Ui.Black, start, edge);      // on the grip too, or it would hide a letter
                Title(g, clip, Ui.White, edge, bar.Width);
            }
            g.SetClip(clip);
            if (Marked) Ui.Frame(g, gone ? Ui.Black : Ui.White, Ui.S(5), bar.Width, bar.Height);
            if (clip.Right <= bar.Right && clip.Bottom <= bar.Bottom) return;      // only the music moved

            bool small = Page.Narrow(this);
            Brush ink = gone ? Ui.Black : Ui.White, quiet = gone ? Ui.Black : Ui.Grey;
            float middle = bar.Height / 2f, x = Width - Ui.S(Facts);
            if (Speaker == null || Speaker.Connected) Ui.WriteRight(g, ValueText, Cut.Condensed, percentSize, ink, Width - Ui.S(small ? 14 : 24), middle);
            if (Speaker == null)
            {
                if (small) return;
                Ui.Write(g, "Turns every speaker up", Cut.Narrow, Ui.F(15), quiet, x, middle - Ui.S(10));
                Ui.Write(g, "or down together", Cut.Narrow, Ui.F(15), quiet, x, middle + Ui.S(10));
            }
            else if (small)
            {
                middle = Link.Top + Link.Height / 2f;
                Ui.Write(g, info[2], Cut.Bold, Ui.F(15), ink, Ui.S(14), middle);
                Fact(g, info[1], Cut.Narrow, 15, quiet, Ui.S(14) + Print.Wide(info[2], Cut.Bold), middle, Link.Left);
            }
            else
            {
                float apart = info[1].Length == 0 ? 0 : Ui.S(10);
                Fact(g, info[0], Cut.Bold, 17, ink, x, middle - apart, Link.Left);
                Fact(g, info[1], Cut.Narrow, 15, quiet, x, middle + apart, Link.Left);
            }
        }

        static void Fact(Graphics g, string text, Cut cut, float size, Brush brush, float x, float middle, float right)
        {
            size = Ui.F(size);
            Ui.Fit(ref text, ref cut, ref size, Ui.F(13), right - x);
            Ui.Write(g, text, cut, size, brush, x, middle);
        }

        void Title(Graphics g, Rectangle clip, Brush brush, int from, int to)
        {
            Rectangle part = Rectangle.Intersect(clip, Rectangle.FromLTRB(from, 0, Math.Max(from, to), bar.Height));
            if (part.Width == 0 || part.Height == 0 || name == null) return;
            g.SetClip(part);
            Ui.Write(g, name, nameCut, nameSize, brush, Ui.S(Page.Narrow(this) ? 14 : 24), bar.Height / 2f);
        }
    }

    // The equalizer of one speaker, always in the same place: over the number and the ring, under the message. The bands, and beside or
    // under them one line for each thing that can be done.
    sealed class Tune : Drawn
    {
        const int Side = 352, Narrowest = 36, Heads = 20;       // the lines beside the bands, the least width of a band next to them, Bass to Treble
        static int Start { get { return Ui.S(Link.Tall + Heads); } }      // of the bands: under the choices and Bass to Treble

        readonly Engine engine;
        readonly BandSlider[] bands = new BandSlider[Equalizer.Bands];
        readonly Link auto = new Link("Auto EQ", ""), close = new Link("Close", "Close the equalizer"),
            earlier = new Link("Earlier", ""), later = new Link("Later", ""), limiter = new Link("Limiter off", ""),
            back = new Link("Bring back my bars", ""), ear = new Link("Test by ear", ""), one = new Link("It is one click", ""), stop = new Link("Stop", "Stop the test by ear");
        readonly Choice[] choices = Array.ConvertAll(Sounds.Names, delegate(string name) { return new Choice(name); });
        readonly Link windows = new Link("", "");      // into Windows, or out again
        readonly Link again = new Link("No sound? Reconnect", "");      // only for a Bluetooth one
        readonly NudgeSlider nudge = new NudgeSlider();
        readonly InsideSetup setup;
        readonly Print print = new Print();
        string says = "";               // about the delay of the equalizer
        List<string> notes = new List<string>();      // the same, in lines
        bool works, busy, takeOut;      // what was last seen of the equalizer inside Windows
        int read;                       // and when
        public Speaker Speaker;
        Speaker with;                   // the other one that clicks in the test by ear
        bool testing, company;          // that test runs on this one; there is another one to compare it with
        int held;                       // for how many looks Earlier or Later has been held down
        const int Hold = 7;             // about half a second: from then on it goes on by itself
        float[] eq;
        bool direct, isFlat;
        int tenths, stay;               // what the limiter takes off, in 0.1 dB, and how long that is still shown
        PointF nameAt, limitsAt;

        public Tune(Engine engine, InsideSetup setup, Action<bool> equalize, Action shut)
        {
            this.engine = engine;
            this.setup = setup;
            AccessibleRole = AccessibleRole.Grouping;
            foreach (Choice c in choices)
            {
                string name = c.Text;
                c.Pressed += delegate { Sounds.Choose(engine, Speaker, name); };
                Controls.Add(c);
            }
            for (int i = 0; i < bands.Length; i++)
            {
                int at = i;
                bands[i] = new BandSlider(i);
                bands[i].Changed += delegate { BandMoved(at); };
                Controls.Add(bands[i]);
            }
            foreach (Control c in new Control[] { close, auto, back, earlier, nudge, later, ear, one, stop, limiter, again, windows }) Controls.Add(c);
            for (int i = 0; i < Controls.Count; i++) Controls[i].TabIndex = i;
            auto.Pressed += delegate { engine.AutoEq(Speaker); };
            back.Pressed += delegate { Sounds.Back(engine, Speaker); };
            limiter.Pressed += delegate { Sounds.Limit(engine, Speaker, !Speaker.LimiterOn); };
            earlier.Pressed += delegate { if (held <= Hold) nudge.By(-Step); };      // letting go after holding it is no press more
            later.Pressed += delegate { if (held <= Hold) nudge.By(Step); };
            nudge.Changed += delegate { engine.SetNudge(Speaker, (int)nudge.Value); };
            ear.Pressed += delegate { engine.ByEar(Speaker); };      // again: ends it
            one.Pressed += delegate { engine.EarDone(); };
            stop.Pressed += delegate { engine.ByEar(null); };
            again.Pressed += delegate { engine.Again(Speaker); };
            back.Visible = ear.Visible = one.Visible = stop.Visible = again.Visible = false;
            close.Pressed += delegate { shut(); };
            windows.Visible = false;
            windows.Pressed += delegate { equalize(!takeOut); };
        }

        int Step { get { return testing || (ModifierKeys & Keys.Shift) != 0 ? 5 : 1; } }

        public void Listen()
        {
            if (engine.EarTest != Speaker) engine.ByEar(Speaker);
            later.Focus();      // scrolls to it
        }

        public void Show(Speaker s)
        {
            if (Speaker != null && Speaker != s && engine.EarTest == Speaker) engine.ByEar(null);
            Speaker = s;
            Visible = s != null;
            if (s == null) return;
            AccessibleName = s.Name + ", equalizer panel";
            for (int i = 0; i < bands.Length; i++) bands[i].AccessibleName = s.Name + " " + Equalizer.Centres[i].ToString("0", CultureInfo.InvariantCulture) + " Hz";
            auto.AccessibleName = s.Name + " auto EQ";
            back.AccessibleName = s.Name + " bring back my bars";
            foreach (Choice c in choices) c.AccessibleName = s.Name + " sound: " + c.Text;
            earlier.AccessibleName = s.Name + " earlier";
            later.AccessibleName = s.Name + " later";
            nudge.AccessibleName = s.Name + " fine-tune timing";
            limiter.AccessibleName = s.Name + " limiter";
            ear.AccessibleName = s.Name + " test by ear";
            one.AccessibleName = s.Name + " is one click";
            again.AccessibleName = s.Name + " no sound, reconnect";
            eq = null;
            limiter.Text = windows.Text = "";      // so that both get this one's words, also when they are the same
            read = setup.Now - 1000;
            Sync();
            Invalidate();
        }

        // Only the band he moved: the other sliders may be older than an Auto EQ that has just finished.
        void BandMoved(int at)
        {
            float[] db = (float[])Speaker.Eq.Clone();
            db[at] = bands[at].Value;
            Sounds.Move(engine, Speaker, db);
        }

        // True: it needs to be laid out again.
        public bool Sync()
        {
            Speaker s = Speaker;
            bool arrange = s.Direct != direct;
            direct = s.Direct;
            bool runs = engine.EarTest == s, other = false;
            for (int i = 0; i < engine.Speakers.Count; i++) other |= engine.Speakers[i] != s && engine.Speakers[i].Connected && Remote.Ticked(engine, engine.Speakers[i]);
            if (runs != testing || other != company || runs && engine.EarWith != with)
            {
                testing = one.Visible = stop.Visible = ear.Open = runs;
                company = ear.Visible = other;
                with = runs ? engine.EarWith : null;
                arrange = true;
            }
            bool blue = s.Kind == SpeakerKind.Bluetooth && !runs, going = engine.Reconnecting(s);
            string press = going ? "Reconnecting..." : "No sound? Reconnect";
            if (again.Visible != blue || again.Text != press) { again.Visible = blue; again.Text = press; arrange = true; }
            again.Enabled = s.Connected && !going && engine.Testing.Length == 0;
            Link down = !testing ? null : earlier.Capture ? earlier : later.Capture ? later : null;
            if (down == null) held = 0;
            else if (++held > Hold && held % 3 == 0) nudge.By(down == later ? Step : -Step);      // five times a second
            if (s.Eq != eq)
            {
                bool was = isFlat;
                isFlat = true;
                eq = s.Eq;
                for (int i = 0; i < bands.Length; i++)
                {
                    bands[i].Value = i < eq.Length ? eq[i] : 0;
                    isFlat &= bands[i].Value == 0;
                }
                arrange |= isFlat != was;
            }
            for (int i = 0; i < choices.Length; i++) choices[i].Open = choices[i].Text == s.Sound;
            if (back.Visible != (s.Sound == Sounds.Manual && s.Before != null)) { back.Visible = !back.Visible; arrange = true; }
            // It reads a file, so twice a second.
            if (arrange || setup.Busy != busy || setup.Now - read >= 500) arrange |= Look(s);
            windows.Enabled = !setup.Busy && engine.Testing.Length == 0 && (takeOut || s.Connected);
            auto.Enabled = s.Connected && engine.Testing.Length == 0 && !testing;
            ear.Enabled = s.Connected && engine.Testing.Length == 0;
            nudge.Value = s.NudgeMs;

            bool can = !direct || works, limits = can && s.LimiterOn && engine.Playing;
            int t = limits ? (int)Math.Round(Math.Abs(s.ReductionDb) * 10) : 0;
            // the highest of about a second stays, so that it can be read
            if (limits && t < tenths && --stay > 0) t = tenths;
            else stay = 15;
            string text = s.LimiterOn ? "Limiter on" : "Limiter off";
            if (arrange || t != tenths || limiter.Text != text)
            {
                arrange |= limiter.Text != text;
                tenths = t;
                limiter.Visible = can && !testing;
                limiter.Text = text;
                limiter.AccessibleDescription = !can ? "No limiter: the PC plays straight into this speaker" : !s.LimiterOn ? "loud music may distort"
                    : "softens loud peaks" + (t > 0 ? ", now " + (t / 10f).ToString("0.0", CultureInfo.InvariantCulture) + " dB" : "");
                if (arrange) Invalidate();
                else Invalidate(new Rectangle((int)limitsAt.X, (int)limitsAt.Y - Ui.S(12), Width, Ui.S(24)));      // it can change at every tick
            }
            return arrange;
        }

        // What to say about the delay of the equalizer, and what the link offers. True: it needs to be laid out again.
        bool Look(Speaker s)
        {
            read = setup.Now;
            busy = setup.Busy;
            bool was = works, can = setup.Present;      // can: the app has the part that goes into Windows
            works = setup.Working(s.Id);
            takeOut = can && (setup.Stuck || setup.Attached(s.Id));
            bool old = can && !takeOut && setup.Old(s.Id);
            string say = old ? "After the update the equalizer has to be switched on again." : !takeOut ? (can || direct && isFlat ? "On your slowest speaker the equalizer adds about 75 ms of delay." : "")
                : setup.Stuck ? "A part of the equalizer is still in Windows."
                : s.InsideFailed ? "Windows is not using this equalizer, so it adds the delay again." : "Adds no delay";
            string press = !can ? "" : busy ? "Working..." : takeOut ? "Take it out of Windows" : old ? "Switch it on again" : "Remove that delay";
            windows.Visible = can && !testing;
            if (say == says && press == windows.Text && works == was) return false;
            says = say;
            windows.Text = press;
            windows.AccessibleName = s.Name + " " + press;
            windows.AccessibleDescription = say;
            return true;
        }

        static int Line { get { return Ui.S(Link.Tall) + 1; } }      // with the grey line above it
        static bool Beside(int width) { return width - Ui.S(Side) >= Ui.S(Narrowest) * Equalizer.Bands; }

        int Lines { get { return testing ? 3 : again.Visible ? 5 : 4; } }      // above the last one: the test takes the place of the limiter and of the delay

        // The height of the last line, about the delay: its link stands after short words and under long ones. Or about the test by ear.
        int Last(int width)
        {
            int room = (Beside(width) ? Ui.S(Side - 22) : width - Ui.S(8)) - Ui.S(20);
            string say = !testing ? says : "You hear a click from " + Speaker.Name + " and from " + (with == null ? "another speaker" : with.Name) + ". Press Earlier or Later until it is one click.";
            notes = say.Length == 0 ? new List<string>() : Ui.Wrap(say, Cut.Narrow, Ui.F(15), room, testing ? 6 : 3);
            if (!windows.Visible && !testing) return notes.Count * Ui.S(20) + Ui.S(notes.Count > 0 ? 24 : 0);
            return After(room) ? Line : notes.Count * Ui.S(20) + Ui.S(8 + Link.Tall);
        }

        bool After(int room) { return !testing && Print.Wide(says) + windows.Place(0, 0) <= room + Ui.S(10); }

        // The least height it can work with at this width.
        public int Need(int width)
        {
            int high = Start + Ui.S(BandSlider.Above + BandSlider.Below + 192), lines = Line * Lines + Last(width);
            return Beside(width) ? Math.Max(high, lines) : high + Ui.S(8) + lines;
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (Speaker == null || Width < Ui.S(100)) return;
            bool beside = Beside(Width);
            int gap = Ui.S(beside ? 6 : 3), tall = Ui.S(Link.Tall), left = beside ? Width - Ui.S(Side) + Ui.S(8) : Ui.S(4), right = Width - Ui.S(beside ? 14 : 4);
            int last = Last(Width), top = Start, room = beside ? Width - Ui.S(Side) : Width + gap;
            int high = Height - top - (beside ? 0 : Line * Lines + last + Ui.S(8));
            for (int i = 0; i < bands.Length; i++) bands[i].SetBounds(room * i / bands.Length, top, room * (i + 1) / bands.Length - room * i / bands.Length - gap, high);
            print.Clear();
            int x = beside ? 0 : left + Ui.S(2);
            foreach (Choice c in choices)
            {
                c.Cut = beside ? Cut.Text : Cut.Narrow;
                c.Pad = beside ? 10 : 8;        // so all five fit on a phone
                x = c.Place(x, 0);
            }
            Above("Bass", 0);
            Above("Voices", 4);
            Above("Treble", 8);

            int y = beside ? 0 : top + high + Ui.S(8), step = beside ? Math.Min(Ui.S(56), (Height - last) / Lines) : Line, pad = left + Ui.S(10), end = right - Ui.S(10);
            float middle = step / 2f;
            for (int i = 1; i < Lines + (notes.Count > 0 ? 1 : 0); i++) print.Line(pad, y + step * i, end - pad);
            int down = (step - tall) / 2 + 1;
            close.Location = new Point(right - close.Place(0, 0), y + down);
            nameAt = new PointF(pad, y + middle);
            y += step;
            int said = auto.Place(left, y + down);
            if (back.Visible) back.Location = new Point(right - back.Place(0, 0), y + down);      // no room for both
            else print.Say("with the microphone", Ui.Grey, said, y + middle);
            y += step;
            nudge.SetBounds(earlier.Place(print.Say("Play it", Ui.Grey, pad, y + middle), y + down), y + down, Ui.S(62), tall);
            later.Place(nudge.Right, y + down);
            ear.Location = new Point(right - ear.Place(0, 0), y + down);
            y += step;
            if (!testing)
            {
                limitsAt = new PointF(limiter.Visible ? limiter.Place(left, y + down) : pad, y + middle);
                y += step;
                if (again.Visible) { again.Place(left, y + down); y += step; }
            }
            bool after = windows.Visible && After(end - pad);
            for (int i = 0; i < notes.Count; i++) print.Say(notes[i], Ui.Grey, pad, y + (after ? tall / 2f : Ui.S(16 + 20 * i)));
            if (after) windows.Location = new Point(right - windows.Width, y + 1);
            else windows.Place(left, y + Ui.S(6 + 20 * notes.Count));
            stop.Place(one.Place(left, windows.Top), windows.Top);
            Invalidate();
        }

        // Over the middle of this band and the next.
        void Above(string text, int band)
        {
            print.Say(text, Ui.Grey, (bands[band].Left + bands[band + 1].Right - Ui.Width(text, Cut.Narrow, Ui.F(15))) / 2, Start - Ui.S(Heads) / 2f);
        }

        protected override void Draw(Graphics g, Rectangle clip)
        {
            print.Draw(g);
            float size = Ui.F(36);
            string text = Speaker.Name;
            Cut cut = Cut.Condensed;
            Ui.Fit(ref text, ref cut, ref size, Ui.F(20), close.Left - nameAt.X);
            Ui.Write(g, text, cut, size, Ui.White, nameAt.X, nameAt.Y);
            if (testing) return;
            text = limiter.AccessibleDescription ?? "";
            cut = Cut.Narrow;
            size = Ui.F(15);
            Ui.Fit(ref text, ref cut, ref size, Ui.F(13), close.Right - Ui.S(10) - limitsAt.X);
            Ui.Write(g, text, cut, size, Ui.Grey, limitsAt.X, limitsAt.Y);
        }
    }

    // The quiet things: where the sound comes from and the other computer on the left, adding and removing speakers on the right, the keys.
    sealed class Foot : Drawn
    {
        readonly Engine engine;
        readonly Sending sending;
        readonly Leaving leaving;
        readonly Picker source = new Picker();
        readonly Link send = new Link("", ""), close = new Link("", ""), keys = new Link("Keyboard shortcuts", "Show the keys");
        readonly Dictionary<Speaker, Link> names = new Dictionary<Speaker, Link>();
        public readonly List<Speaker> Offered = new List<Speaker>();      // stand big above, so not here
        public readonly Print Print = new Print();
        ContextMenuStrip menu;
        int state, asked = Environment.TickCount - 1000;
        string says = "", busy = "", plays = "";
        List<SoundSource> sources;
        bool there;

        public Foot(Engine engine, Sending sending, Leaving leaving, Action toggleKeys)
        {
            this.leaving = leaving;
            this.engine = engine;
            this.sending = sending;
            AccessibleRole = AccessibleRole.Grouping;
            source.Pressed += delegate { Choose(); };
            send.Pressed += delegate
            {
                if (sending.On) sending.TurnOff();
                else sending.TurnOn();
                asked = Environment.TickCount - 1000;
            };
            close.Pressed += delegate { leaving.Quits = !leaving.Quits; };
            keys.Pressed += delegate { toggleKeys(); };
            Controls.Add(source);
            Controls.Add(send);
            Controls.Add(close);
            Controls.Add(keys);
            send.TabIndex = close.TabIndex = 1;
            keys.TabIndex = 1000;
        }

        void Choose()
        {
            if (menu != null) menu.Dispose();
            menu = MenuLook.Menu();
            foreach (SoundSource s in engine.Sources)
            {
                string id = s.Id;
                MenuLook.Add(menu, s.Name, delegate { engine.SetSource(id); }).Checked = id == engine.SourceId;
            }
            menu.Show(source, Point.Empty, ToolStripDropDownDirection.AboveRight);
        }

        // True: it needs to be laid out again.
        public bool Sync()
        {
            List<Speaker> speakers = engine.Speakers;
            int now = speakers.Count;
            for (int i = 0; i < speakers.Count; i++) now = now * 31 + speakers[i].GetHashCode() + speakers[i].Name.GetHashCode() + (speakers[i].On ? 1 : 0) + (speakers[i].Connected ? 2 : 0);
            now = now * 31 + engine.SourceId.GetHashCode() + (leaving.Quits ? 1 : 0);
            string b = sending.Busy, text = says;
            if (sending.Exists && Environment.TickCount - asked >= 1000)      // it reads a file
            {
                asked = Environment.TickCount;
                text = sending.Text;
            }
            if (now == state && sources == engine.Sources && there == sending.Exists && b == busy && text == says) return false;
            state = now;
            sources = engine.Sources;
            there = sending.Exists;
            busy = b;
            says = text;

            source.Choice = sources.Count == 0 ? "" : "Not connected";      // none listed yet: the engine is still looking
            foreach (SoundSource s in sources) if (s.Id == engine.SourceId) source.Choice = s.Name;
            plays = engine.SourceId.Length == 0 ? "Plays everything from this PC" : source.Choice == "Not connected" ? "The sound source is not connected" : "Plays only " + source.Choice;
            send.Visible = there;
            send.Text = sending.On ? "Stop" : "Send my sound";
            send.AccessibleName = (sending.On ? "Stop sending" : "Send") + " my sound to the other computer";
            send.AccessibleDescription = busy.Length > 0 ? busy : says;
            close.Text = leaving.Quits ? "Keep it running" : "Quit instead";
            close.AccessibleName = leaving.Quits ? "Keep it running when this window is closed" : "Quit when this window is closed";
            foreach (Speaker s in new List<Speaker>(names.Keys))
                if (!speakers.Contains(s)) { names[s].Dispose(); names.Remove(s); }
            for (int i = 0; i < speakers.Count; i++)
            {
                Speaker s = speakers[i];
                Link link;
                if (!names.TryGetValue(s, out link))
                {
                    names[s] = link = new Link(s.Name, "");
                    link.Pressed += delegate { engine.SetOn(s, !s.On); };
                    Controls.Add(link);
                }
                bool isSource = s.Id.Length > 0 && s.Id == engine.SourceId;
                link.Enabled = !isSource;
                link.AccessibleName = (s.On ? "Remove " : "Add ") + s.Name;
                link.AccessibleDescription = isSource ? "The sound comes from here, so it cannot also play it" : "";
                link.TabIndex = 2 + i + (s.On ? 200 : s.Kind == SpeakerKind.Virtual ? 100 : 0);
            }
            return true;
        }

        // Places everything for this width and says how tall it is.
        public int Arrange(int width)
        {
            bool small = Page.Narrow(this);
            int margin = Ui.S(small ? 14 : 24), line = Ui.S(Link.Tall), left = small ? width : Math.Max(Page.StageLeft(width), Ui.S(364)), edge = left - Ui.S(small ? 4 : 10), y = 1;
            Print.Clear();
            Print.Line(0, 0, width);
            string from = Ui.Trim(plays, Cut.Text, Ui.F(15), edge - margin - source.Place(0, 0));
            source.Location = new Point(Print.Say(from, Ui.White, margin, y + line / 2f, Cut.Text), y);
            keys.Place(0, 0);
            if (small)
            {
                y = Rule(y + line, width);
                if (there) y = Rule(Other(margin, y, edge), width);
                y = Rule(Names(false, margin, y, edge), width);
                y = Rule(Names(true, margin, y, edge), width);
                y = Rule(Closing(margin, y), width);
                keys.Location = new Point(margin - Ui.S(10), y);
                y += line;
            }
            else
            {
                int x = left + Ui.S(18), right = width - margin + Ui.S(10);
                y = Rule(Names(false, x, y, right), width);
                y = Math.Max(Names(true, x, y, right - keys.Width), Closing(margin, there ? Other(margin, y, edge) : y));
                keys.Location = new Point(right - keys.Width, y - line);
                Print.Line(left - Ui.S(3), 0, 1, y);
            }
            Invalidate();
            return y;
        }

        int Closing(int margin, int y)
        {
            close.Place(Print.Say(leaving.Quits ? "Closing quits" : "Closing keeps it running", Ui.White, margin, y + Ui.S(Link.Tall) / 2f, Cut.Text), y);
            return close.Bottom;
        }

        int Rule(int y, int width)
        {
            Print.Line(0, y, width);
            return y + 1;
        }

        // Who can be added, real speakers before programs, or removed. Says where the last line ends.
        int Names(bool on, int x, int y, int right)
        {
            int line = Ui.S(Link.Tall), from = x + Print.Wide("Remove a speaker", Cut.Bold) + Ui.S(6);
            Print.Say(on ? "Remove a speaker" : "Add a speaker", Ui.White, x, y + (Page.Narrow(this) ? Ui.S(16) : line / 2f), Cut.Bold);
            if (Page.Narrow(this)) { from = x; y += Ui.S(28); }
            int start = from - Ui.S(10), at = start;
            bool any = false, programs = false;
            for (int group = on ? 1 : 0; group < 2; group++)
                foreach (Speaker s in engine.Speakers)
                {
                    Link link;
                    bool program = s.Kind == SpeakerKind.Virtual && !on;
                    if (s.On != on || !on && program != (group == 1) || !names.TryGetValue(s, out link)) continue;
                    link.Visible = !Offered.Contains(s);
                    if (!link.Visible) continue;
                    // the sound source is grey and says why; its name makes the room, so the reason is never cut off
                    link.Text = s.Id.Length > 0 && s.Id == engine.SourceId
                        ? Ui.Trim(s.Name, link.Cut, Ui.F(15), Ui.S(220) - Ui.Width(" (source)", link.Cut, Ui.F(15))) + " (source)" : s.Name;
                    int wide = link.Place(0, 0, Ui.S(240)), word = program && !programs ? Ui.S(10) + Print.Wide("Programs") : 0;
                    if (at > start && at + word + wide > right) { at = start; y += line; }
                    if (word > 0) at = Print.Say("Programs", Ui.Grey, at + Ui.S(10), y + line / 2f);
                    programs |= program;
                    any = true;
                    link.Location = new Point(at, y);
                    at += wide;
                }
            if (!any) Print.Say(on ? "None added yet" : Offered.Count > 0 ? "Press one above" : engine.Speakers.Count == 0 ? "None found" : "All are added", Ui.Grey, from, y + line / 2f);
            return y + line;
        }

        // Its words can tell him what to do on the other computer, so when they are long they get lines of their own.
        int Other(int margin, int y, int edge)
        {
            int line = Ui.S(Link.Tall), x = Print.Say("Lights on another computer?", Ui.White, margin, y + line / 2f, Cut.Text);
            string state = busy.Length > 0 ? busy : says;
            bool fits = x + Print.Wide(state) + send.Place(0, 0) <= edge + Ui.S(10);
            if (fits && state.Length > 0) x = Print.Say(state, Ui.Grey, x, y + line / 2f);
            send.Location = new Point(x, y);
            y += line;
            if (fits || state.Length == 0) return y;
            foreach (string l in Ui.Wrap(state, Cut.Narrow, Ui.F(15), edge - margin, 6))
            {
                Print.Say(l, Ui.Grey, margin, y);
                y += Ui.S(20);
            }
            return y;
        }

        protected override void Draw(Graphics g, Rectangle clip) { Print.Draw(g); }

        protected override void Dispose(bool disposing)
        {
            if (disposing && menu != null) menu.Dispose();
            base.Dispose(disposing);
        }
    }
}
