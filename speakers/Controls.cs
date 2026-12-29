// The window's owner-drawn controls. Everything here runs on the window's thread.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RaveSpeakers
{
    // A control that draws itself on black and cannot be focused.
    abstract class Drawn : Control
    {
        // The empty part of a bar, and the volume while nothing plays: the same red, only dark.
        protected static readonly Brush Track = new SolidBrush(Color.FromArgb(0x1C, 0x1C, 0x1C)), Still = new SolidBrush(Color.FromArgb(0x6E, 0x15, 0x0B));

        protected Drawn()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw
                | ControlStyles.CacheText, true);      // or every look at Text asks Windows and makes a new string
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            BackColor = Color.Black;
        }

        protected abstract void Draw(Graphics g, Rectangle clip);

        protected override void OnPaint(PaintEventArgs e)
        {
            Ui.Begin(e.Graphics);
            Draw(e.Graphics, e.ClipRectangle);
            base.OnPaint(e);
        }
    }

    // Words that are only read, and the thin grey lines between the groups.
    sealed class Print
    {
        struct Word { public string Text; public Cut Cut; public Brush Ink; public float X, Middle; }

        readonly List<Word> words = new List<Word>();
        readonly List<Rectangle> lines = new List<Rectangle>();

        public void Clear() { words.Clear(); lines.Clear(); }
        public void Line(int x, int y, int width, int height = 1) { lines.Add(new Rectangle(x, y, width, height)); }

        // Says where the next word can begin.
        public int Say(string text, Brush ink, float x, float middle, Cut cut = Cut.Narrow)
        {
            Word w;
            w.Text = text; w.Cut = cut; w.Ink = ink; w.X = x; w.Middle = middle;
            words.Add(w);
            return (int)x + Wide(text, cut);
        }

        public static int Wide(string text, Cut cut = Cut.Narrow) { return (int)Math.Ceiling(Ui.Width(text, cut, Ui.F(15))) + Ui.S(6); }

        public void Draw(Graphics g)
        {
            foreach (Rectangle r in lines) g.FillRectangle(Ui.Rule, r);
            foreach (Word w in words) Ui.Write(g, w.Text, w.Cut, Ui.F(15), w.Ink, w.X, w.Middle);
        }

        public override string ToString() { return string.Join("|", words.ConvertAll(delegate(Word w) { return w.Text; })); }
    }

    // A page on black that scrolls when the window is too small for it.
    class ScrollPage : Panel
    {
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr window, string app, string ids);

        protected ScrollPage()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            BackColor = Color.Black;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            SetWindowTheme(Handle, "DarkMode_Explorer", null);      // the bar under our own one
        }

        // A click must not scroll the page under the mouse; the keyboard brings its control into view.
        protected override Point ScrollToControl(Control active) { return Ctl.Keyboard ? base.ScrollToControl(active) : DisplayRectangle.Location; }
    }

    // Music and DJ start: a headline at the top, and print between the controls.
    abstract class HeadedPage : ScrollPage
    {
        protected readonly Print print = new Print();
        protected List<string> headLines = new List<string>();
        protected float headSize;
        protected int headHigh;
        protected bool must, arranging;

        // Places everything for this width and says how tall it is.
        protected abstract int Place(int width);

        // How far apart the lines of the headline stand.
        protected virtual int HeadStep { get { return 20; } }

        protected override void OnLayout(LayoutEventArgs e)
        {
            if (arranging || Width < Ui.S(200)) return;
            arranging = true;
            int width = ClientSize.Width;
            AutoScrollMinSize = new Size(0, Place(width));
            base.OnLayout(e);
            if (ClientSize.Width != width)      // the scroll bar came or went
            {
                AutoScrollMinSize = new Size(0, Place(ClientSize.Width));
                base.OnLayout(e);      // or a bar along the bottom stays
            }
            arranging = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.Begin(g);
            g.TranslateTransform(0, AutoScrollPosition.Y);
            if (must) g.FillRectangle(Ui.White, 0, 0, Width, headHigh);
            int step = Ui.S(HeadStep), left = Ui.S(Width < Ui.S(Page.Phone) ? 14 : 24);
            for (int i = 0; i < headLines.Count; i++)
                Ui.Write(g, headLines[i], Cut.Bold, headSize, must ? Ui.Black : Ui.White, left, headHigh / 2f + (i - (headLines.Count - 1) / 2f) * step);
            print.Draw(g);
        }
    }

    // Base of every control he can use: focusable, spoken by a screen reader.
    abstract class Ctl : Drawn
    {
        public static bool Keyboard;                 // the focus shows while he uses the keyboard
        public static int Clicked = -100000;         // tick count of the last click on a button or link
        protected bool hover;
        int wheel;

        protected Ctl()
        {
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
        }

        protected bool Marked { get { return Focused && Keyboard; } }

        protected abstract AccessibleRole Role { get; }
        public virtual string ValueText { get { return null; } }
        public virtual void SetValueText(string text) { }
        public virtual string Action { get { return null; } }
        public virtual void DoAction() { }
        public virtual AccessibleStates ExtraState { get { return AccessibleStates.None; } }

        // Whole wheel notches so far. A touchpad sends many small moves that have to add up.
        protected int Notches(int delta)
        {
            wheel += delta;
            int n = wheel / 120;
            wheel -= n * 120;
            return n;
        }

        protected override AccessibleObject CreateAccessibilityInstance() { return new Spoken(this); }

        sealed class Spoken : ControlAccessibleObject
        {
            readonly Ctl c;
            public Spoken(Ctl owner) : base(owner) { c = owner; }
            public override AccessibleRole Role { get { return c.Role; } }
            public override AccessibleStates State { get { return base.State | c.ExtraState; } }
            public override string Value
            {
                get { return c.ValueText; }
                set { c.SetValueText(value); }
            }
            public override string DefaultAction { get { return c.Action; } }
            public override void DoDefaultAction() { if (c.Enabled) c.DoAction(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Keyboard = false;
            Focus();
            Invalidate();
            base.OnMouseDown(e);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
    }

    // Something he presses: with the mouse, Space or Enter.
    abstract class Pressable : Ctl
    {
        public event EventHandler Pressed;
        static Pressable last;      // what the mouse pressed last, and where on the screen
        static Point lastAt;

        public override string Action { get { return "Press"; } }
        public override void DoAction() { Press(); }

        public void Press()
        {
            if (Enabled && Pressed != null) Pressed(this, EventArgs.Empty);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left || !ClientRectangle.Contains(e.Location)) return;
            Point at = PointToScreen(e.Location);
            Size near = SystemInformation.DoubleClickSize;
            // The second click of a double click, on something else that has moved under the mouse, is not meant. Unsigned: the count
            // turns negative after 25 days.
            bool slid = last != this && (uint)(Environment.TickCount - Clicked) <= (uint)SystemInformation.DoubleClickTime
                && Math.Abs(at.X - lastAt.X) <= near.Width && Math.Abs(at.Y - lastAt.Y) <= near.Height;
            Clicked = Environment.TickCount;
            if (slid) return;
            last = this;
            lastAt = at;
            Press();
        }

        protected override bool IsInputKey(Keys keyData)
        {
            return keyData == Keys.Enter || keyData == Keys.Space || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
            {
                e.Handled = true;
                Press();
            }
            base.OnKeyDown(e);
        }
    }

    // Underlined words he can press, with a quiet line under them where they need one. White with black letters under the mouse, with the
    // keyboard on it, or while what it opened is open.
    class Link : Pressable
    {
        public const int Tall = 44;
        public Cut Cut = Cut.Text;
        public int Pad = 10;            // beside its words
        readonly string note;
        List<string> notes = new List<string>();
        bool open, onWhite;

        public Link(string text, string spoken, string note = "")
        {
            Text = text;
            AccessibleName = spoken;
            this.note = note;
            if (note.Length > 0) AccessibleDescription = note;
        }

        protected override AccessibleRole Role { get { return AccessibleRole.PushButton; } }
        public override AccessibleStates ExtraState { get { return open ? AccessibleStates.Expanded : AccessibleStates.None; } }

        public bool Open
        {
            get { return open; }
            set { if (open != value) { open = value; Invalidate(); } }
        }

        public bool OnWhite { set { if (onWhite != value) { onWhite = value; Invalidate(); } } }

        // Puts it there, as wide as its words, and says where it ends.
        public int Place(int x, int y, int most = 10000)
        {
            float room = Math.Max(Ui.S(24), most - Ui.S(2 * Pad)), wide = Ui.Width(Text, Cut, Ui.F(15));
            if (note.Length > 0) notes = Ui.Wrap(note, Cut.Narrow, Ui.F(15), room, 3);
            foreach (string n in notes) wide = Math.Max(wide, Ui.Width(n, Cut.Narrow, Ui.F(15)));
            SetBounds(x, y, (int)Math.Ceiling(Math.Min(room, wide)) + Ui.S(2 * Pad), notes.Count == 0 ? Ui.S(Tall) : Ui.S(28 + 20 * notes.Count));
            return Right;
        }

        protected override void Draw(Graphics g, Rectangle clip)
        {
            bool lit = Enabled && (hover || open || Marked), white = lit != onWhite;
            g.Clear(white ? Color.White : Color.Black);
            Brush ink = !Enabled ? Ui.Grey : white ? Ui.Black : Ui.White;
            float x = Ui.S(Pad), middle = notes.Count == 0 ? Height / 2f : Ui.S(14);
            string text = Ui.Trim(Text, Cut, Ui.F(15), Width - Ui.S(2 * Pad) + 1);
            if (lit || !Enabled) Ui.Write(g, text, Cut, Ui.F(15), ink, x, middle);
            else Ui.WriteLink(g, text, Cut, ink, x, middle);
            foreach (string n in notes) Ui.Write(g, n, Cut.Narrow, Ui.F(15), lit ? ink : Ui.Grey, x, middle += Ui.S(20));
            if (Marked) g.FillRectangle(Ui.Red, 0, Height - Ui.S(6), Width, Ui.S(6));
        }
    }

    // One of a few that stand side by side: the chosen one is white with black letters.
    sealed class Choice : Link
    {
        public Choice(string text) : base(text, "") { }

        protected override AccessibleRole Role { get { return AccessibleRole.RadioButton; } }
        public override AccessibleStates ExtraState { get { return Open ? AccessibleStates.Checked : AccessibleStates.None; } }
    }

    // The "Sound from" choice: a link that opens a menu.
    sealed class Picker : Link
    {
        public string Choice = "";      // what is chosen; the link itself only says Change

        public Picker() : base("Change", "Sound from") { }

        protected override AccessibleRole Role { get { return AccessibleRole.ComboBox; } }
        public override string ValueText { get { return Choice; } }
        public override string Action { get { return "Open"; } }

        protected override bool IsInputKey(Keys keyData)
        {
            return (keyData & Keys.KeyCode) == Keys.Down || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Down)
            {
                e.Handled = true;
                Press();
            }
            base.OnKeyDown(e);
        }
    }

    // One of the big blocks: a whole block of warm white when on, an empty frame when off. Under its name it says what it is and what a press
    // does. With a note it is a low one that belongs to the block above it, and the note says what it is for.
    sealed class Switch : Pressable
    {
        bool isOn;
        string under = "", note;
        bool next;

        public Switch(string text, string spoken, string note = null) { Text = text; AccessibleName = spoken; Note = note; }

        protected override AccessibleRole Role { get { return AccessibleRole.CheckButton; } }
        public override AccessibleStates ExtraState { get { return isOn ? AccessibleStates.Checked : AccessibleStates.None; } }
        public override string ValueText { get { return isOn ? "On" : "Off"; } }

        public string Under
        {
            get { return under; }
            set { if (under != value) { under = value; Invalidate(); } }
        }

        public string Note { set { if (note != value) { AccessibleDescription = note = value; Invalidate(); } } }

        int Pad { get { return Ui.S(Page.Narrow(this) ? 14 : 24); } }
        List<string> Notes(string text, int width) { return Ui.Wrap(text, Cut.Narrow, Ui.F(15), width - Pad * 2, 3); }

        // How tall the low kind has to be for this note.
        public int Need(string longest, int width) { return Ui.S(44) + Notes(longest, width).Count * Ui.S(20); }

        public bool Next { set { if (next != value) { next = value; Invalidate(); } } }      // the one to press now: a thick frame

        public bool Checked
        {
            get { return isOn; }
            set
            {
                if (isOn == value) return;
                isOn = value;
                Invalidate();
                if (IsHandleCreated) AccessibilityNotifyClients(AccessibleEvents.StateChange, -1);
            }
        }

        protected override void Draw(Graphics g, Rectangle clip)
        {
            bool lit = isOn && Enabled, small = Page.Narrow(this);
            Brush ink = lit ? Ui.Black : Enabled ? Ui.White : Ui.Grey;
            if (lit) g.FillRectangle(Ui.Paper, 0, 0, Width, Height);
            float pad = Pad, room = Width - pad * 2 + 2;
            if (note != null) Low(g, ink, pad);
            else Big(g, ink, pad, room, small);
            if (Marked) Ui.Frame(g, Ui.Red, Ui.S(6), Width, Height);
            else if (!lit) Ui.Frame(g, !Enabled ? Ui.Rule : next || hover ? Ui.White : Ui.Grey, Ui.S(next ? 5 : 2), Width, Height);
        }

        void Low(Graphics g, Brush ink, float pad)
        {
            string text = Text;
            Cut cut = Cut.Bold;
            float size = Ui.F(20), y = Ui.S(23);
            Ui.Fit(ref text, ref cut, ref size, Ui.F(15), Width - pad * 2 - Ui.Width(under, Cut.Bold, size) - Ui.S(12));
            g.FillRectangle(Ui.Black, 0, 0, Width, Ui.S(2));      // or it runs into the block above while both are on
            Ui.Write(g, text, cut, size, ink, pad, y);
            Ui.WriteRight(g, under, Cut.Bold, size, ink, Width - pad, y);
            y += Ui.S(4);
            foreach (string l in Notes(note, Width)) Ui.Write(g, l, Cut.Narrow, Ui.F(15), ink, pad, y += Ui.S(20));
        }

        void Big(Graphics g, Brush ink, float pad, float room, bool small)
        {
            string text = Text;
            Cut cut = small ? Cut.Condensed : Cut.Normal;
            float size = Math.Min((Height - Ui.S(36)) / 0.94f, small ? Parent.Width * 0.116f : Width * 0.174f);
            Ui.Fit(ref text, ref cut, ref size, Ui.F(16), room);
            float baseline = (Height - size * 0.94f - Ui.S(16)) / 2 + size * 0.72f;      // the two lines together stand in the middle
            Ui.Write(g, text, cut, size, ink, pad, baseline - size * 0.334f);

            string state = under + ". ", press = !Enabled ? "" : under == "Off" ? "Press to turn on" : under == "On" || under == "Waiting" ? "Press to turn off" : "";
            float words = Ui.F(15), wide = Ui.Width(state, Cut.Bold, words) + Ui.Width(press, Cut.Text, words);
            if (wide > room) words *= room / wide;
            float middle = baseline + size * 0.22f + Ui.S(9);
            Ui.Write(g, state, Cut.Bold, words, ink, pad, middle);
            Ui.Write(g, press, Cut.Text, words, ink, pad + Ui.Width(state, Cut.Bold, words), middle);
        }
    }

    // Base of everything he drags. A drag moves the value from where it is, so a grab never jumps; a plain click goes to that place,
    // where At allows it.
    abstract class Slider : Ctl
    {
        protected float Min, Max = 1, Step = 0.02f, BigStep = 0.1f;
        public event EventHandler Changed;          // only for changes he makes
        float val, from;
        int grabbed;
        bool dragging, moved, click;    // click: let go where it was pressed, it counts as one

        protected override AccessibleRole Role { get { return AccessibleRole.Slider; } }
        public bool Dragging { get { return dragging; } }

        protected virtual bool Upright { get { return false; } }
        protected virtual bool Locked { get { return false; } }
        protected abstract float PerPixel { get; }
        protected abstract float At(Point p);       // the value at that place; NaN: a click means nothing
        protected abstract float Snap(float v);

        public float Value
        {
            get { return val; }
            set { Take(value); }
        }

        bool Take(float v)
        {
            if (float.IsNaN(v)) return false;
            v = Math.Max(Min, Math.Min(Max, v));
            if (v == val) return false;
            val = v;
            Invalidate();
            if (IsHandleCreated) AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1);
            return true;
        }

        protected void UserSet(float v)
        {
            if (Enabled && !Locked && Take(Snap(v)) && Changed != null) Changed(this, EventArgs.Empty);
        }

        public override void SetValueText(string text)
        {
            float v;
            if (text != null && float.TryParse(text.Replace("%", "").Replace("dB", "").Replace("ms", "").Trim(), out v)) UserSet(FromText(v));
        }

        protected virtual float FromText(float v) { return v; }

        int Along(Point p) { return Upright ? -p.Y : p.X; }

        public void Grab(Point p, bool asClick)
        {
            click = asClick;
            from = val;
            grabbed = Along(p);
            moved = false;
            Capture = true;
            dragging = true;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && !(e.Clicks > 1 && Reset())) Grab(e.Location, e.Clicks == 1);
        }

        // Double click puts it back, where there is a safe place to go back to.
        protected virtual bool Reset() { return false; }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!dragging) return;
            int by = Along(e.Location) - grabbed;
            moved |= Math.Abs(by) > Ui.S(3);
            if (moved) UserSet(from + by * PerPixel);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (dragging && click && !moved && e.Button == MouseButtons.Left && ClientRectangle.Contains(e.Location)) UserSet(At(e.Location));
            dragging = false;
            Invalidate();
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (Capture || !dragging) return;
            dragging = false;
            Invalidate();
        }

        // On a page that scrolls, the wheel belongs to the page: sliders are most of it.
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            for (Control c = Parent; c != null; c = c.Parent)
            {
                ScrollableControl page = c as ScrollableControl;
                if (page != null && page.VerticalScroll.Visible) return;
            }
            base.OnMouseWheel(e);
            HandledMouseEventArgs h = e as HandledMouseEventArgs;
            if (h != null) h.Handled = true;
            UserSet(val + Step * Notches(e.Delta));
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys k = keyData & Keys.KeyCode;
            return k == Keys.Left || k == Keys.Right || k == Keys.Up || k == Keys.Down
                || k == Keys.Home || k == Keys.End || k == Keys.PageUp || k == Keys.PageDown || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            e.Handled = true;
            if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Right) UserSet(val + Step);
            else if (e.KeyCode == Keys.Down || e.KeyCode == Keys.Left) UserSet(val - Step);
            else if (e.KeyCode == Keys.PageUp) UserSet(val + BigStep);
            else if (e.KeyCode == Keys.PageDown) UserSet(val - BigStep);
            else if (e.KeyCode == Keys.Home) UserSet(Min);
            else if (e.KeyCode == Keys.End) UserSet(Max);
            else e.Handled = false;
            base.OnKeyDown(e);
        }
    }

    // One upright equalizer band: the bar is the handle.
    sealed class BandSlider : Slider
    {
        static readonly string[] Labels = { "31", "63", "125", "250", "500", "1k", "2k", "4k", "8k", "16k" };
        public const int Above = 26, Below = 22;      // room for the dB above and the hertz below
        readonly int band;

        public BandSlider(int band)
        {
            this.band = band;
            Min = -Equalizer.MaxDb;
            Max = Equalizer.MaxDb;
            Step = 1;
            BigStep = 3;
        }

        string Short { get { return (Value > 0 ? "+" : "") + Math.Round(Value); } }
        public override string ValueText { get { return Short + " dB"; } }

        int Travel { get { return Math.Max(1, Height - Ui.S(Above) - Ui.S(Below)); } }
        protected override bool Upright { get { return true; } }
        protected override float PerPixel { get { return (Max - Min) / Travel; } }
        protected override float At(Point p)
        {
            int y = p.Y - Ui.S(Above);
            return y < 0 || y > Travel ? float.NaN : Max - y * PerPixel;
        }

        protected override float Snap(float v) { return (float)Math.Round(v); }

        protected override bool Reset()
        {
            UserSet(0);
            return true;
        }

        // Left and right walk along the bands, up and down move the band.
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Left && e.KeyCode != Keys.Right)
            {
                base.OnKeyDown(e);
                return;
            }
            int to = band + (e.KeyCode == Keys.Left ? -1 : 1);
            foreach (Control c in Parent.Controls)
            {
                BandSlider other = c as BandSlider;
                if (other != null && other.band == to) other.Focus();
            }
            e.Handled = true;
        }

        void Centre(Graphics g, string text, Cut cut, float size, Brush brush, float middle)
        {
            Ui.Write(g, text, cut, size, brush, (Width - Ui.Width(text, cut, size)) / 2, middle);
        }

        protected override void Draw(Graphics g, Rectangle clip)
        {
            Brush ink = Marked ? Ui.Black : Ui.White;
            if (Marked) g.Clear(Color.White);
            int top = Ui.S(Above), bar = (int)Math.Round((Value - Min) / PerPixel);
            if (!Marked) g.FillRectangle(Track, 0, top, Width, Travel);
            g.FillRectangle(Ui.Red, 0, top + Travel - bar, Width, bar);
            g.FillRectangle(ink, 0, top + Travel / 2 - 1, Width, Ui.S(2));
            bool wide = Ui.Width("+12 dB", Cut.Bold, Ui.F(20)) < Width;
            Centre(g, Dragging && wide ? ValueText : Short, Cut.Bold, Ui.F(Width < Ui.S(34) ? 15 : 20), ink, Ui.S(12));
            Centre(g, Labels[band], Cut.Text, Ui.F(Width < Ui.S(34) ? 13 : 15), ink, Height - Ui.S(Below) / 2f);
        }
    }

    // His own timing correction in ms, between Earlier and Later. It can also be dragged, turned with the wheel or typed with the arrows.
    sealed class NudgeSlider : Slider
    {
        public NudgeSlider()
        {
            Min = -200;
            Max = 200;
            Step = 1;
            BigStep = 5;
        }

        public override string ValueText { get { return (Value > 0 ? "+" : "") + Value + " ms"; } }
        protected override float PerPixel { get { return 0.5f * 96 / Ui.Dpi; } }
        protected override float At(Point p) { return float.NaN; }
        protected override float Snap(float v) { return (float)Math.Round(v); }
        public void By(int ms) { UserSet(Value + ms); }

        protected override void Draw(Graphics g, Rectangle clip)
        {
            if (Marked) g.Clear(Color.White);
            float size = Ui.F(15);
            Ui.Write(g, ValueText, Cut.Text, size, Marked ? Ui.Black : Ui.White, (Width - Ui.Width(ValueText, Cut.Text, size)) / 2, Height / 2f);
        }
    }

    // The keys, in a small ruled table over the bottom left corner: most used first, the rest in closed drop-downs.
    sealed class Shortcuts : Drawn
    {
        public const int Idle = 30000;      // closes by itself after this long without use

        static readonly string[] Main = {   // key, what it does
            "P  Space", "Speakers on / off",  "-  +", "All speakers quieter / louder",  "N", "Sync speakers (again: cancel)",  "L", "Lights on / off" };
        static readonly string[] Sections = { "Speakers: sound", "This window" };
        static readonly string[][] Rows = {
            new string[] { "E", "Auto EQ for all",  "O", "Limiter on / off for all" },
            new string[] { "H  F1", "Show or hide this table",  "Esc", "Close this table, the equalizer or a page" } };

        Rectangle area;                     // it grows upwards from the bottom left of this
        int open = -1, used;
        bool playing, testing;
        int volume, limited;
        string lights = "";

        public Shortcuts()
        {
            Visible = false;
            AccessibleName = "Shortcuts";
            AccessibleRole = AccessibleRole.Table;
        }

        public int Open { get { return open; } }

        public void Toggle()
        {
            if (!Visible) { open = -1; Touch(); Fit(area); BringToFront(); }
            Visible = !Visible;
        }

        public void Touch() { used = Environment.TickCount; }

        public void Tick(int now)
        {
            if (Visible && now - used >= Idle) Visible = false;
        }

        // The next drop-down, one at a time, and after the last one all closed again.
        public void Step(int by)
        {
            int n = Sections.Length + 1;
            Show((open + 1 + by + n) % n - 1);
        }

        void Show(int section)
        {
            open = section;
            Fit(area);
            Invalidate();
        }

        int Line { get { return Ui.S(25); } }
        int Count { get { return 2 + Main.Length / 2 + Sections.Length + (open < 0 ? 0 : Rows[open].Length / 2); } }

        public void Fit(Rectangle space)
        {
            area = space;
            int h = Count * Line + 1;
            SetBounds(area.X, area.Bottom - h, area.Width, h);
        }

        // What the "Now" column says. Called often: it repaints only when something changed.
        public void Set(bool isPlaying, bool isTesting, int percent, int limiter, string lightsNow)
        {
            if (isPlaying == playing && isTesting == testing && percent == volume && limiter == limited && lightsNow == lights) return;
            playing = isPlaying;
            testing = isTesting;
            volume = percent;
            limited = limiter;
            lights = lightsNow;
            Invalidate();
        }

        // The drop-down name under the mouse, or -1.
        int Under(int y)
        {
            int row = y / Line - 1 - Main.Length / 2;
            for (int i = 0; i < Sections.Length && row >= 0; i++)
            {
                if (row == 0) return i;
                row -= 1 + (open == i ? Rows[i].Length / 2 : 0);
            }
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e) { Touch(); base.OnMouseMove(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Touch();
            int n = Under(e.Y);
            if (n >= 0) Show(open == n ? -1 : n);
            base.OnMouseDown(e);
        }

        protected override void Draw(Graphics g, Rectangle clip)
        {
            int y = 0;
            Row(g, "Key", "What it does", "Now", Ui.Grey, ref y);
            for (int i = 0; i < Main.Length; i += 2)
            {
                string now = i == 0 ? (playing ? "on" : "off") : i == 2 ? volume + "%" : i == 4 ? (testing ? "testing" : "") : lights;
                Row(g, Main[i], Main[i + 1], now, Ui.White, ref y);
            }
            for (int i = 0; i < Sections.Length; i++)
            {
                float cx = Ui.S(14), cy = y + Line / 2f, d = Ui.S(4);     // the arrow: to the side when closed, down when open
                g.FillPolygon(Ui.White, open == i
                    ? new PointF[] { new PointF(cx - d, cy - d / 2), new PointF(cx + d, cy - d / 2), new PointF(cx, cy + d * 0.7f) }
                    : new PointF[] { new PointF(cx - d / 2, cy - d), new PointF(cx - d / 2, cy + d), new PointF(cx + d * 0.7f, cy) });
                Ui.Write(g, Sections[i], Cut.Bold, Ui.F(14), Ui.White, Ui.S(26), cy);
                y += Line;
                g.FillRectangle(Ui.Rule, 0, y - 1, Width, 1);
                for (int j = 0; open == i && j < Rows[i].Length; j += 2)
                {
                    string now = i == 0 && j == 2 ? (limited > 0 ? "on" : limited < 0 ? "mixed" : "off") : "";
                    Row(g, Rows[i][j], Rows[i][j + 1], now, Ui.White, ref y);
                }
            }
            Ui.Write(g, "H closes this. A click or Tab opens a line.", Cut.Narrow, Ui.F(14), Ui.Grey, Ui.S(8), y + Line / 2f);
            Ui.Frame(g, Ui.White, Ui.S(2), Width, Height);
        }

        void Row(Graphics g, string key, string what, string now, Brush ink, ref int y)
        {
            int one = Ui.S(74), two = Width - Ui.S(74), pad = Ui.S(8);
            float size = Ui.F(14), middle = y + Line / 2f;
            Ui.Write(g, key, Cut.Narrow, size, ink, pad, middle);
            Ui.Write(g, Ui.Trim(what, Cut.Narrow, size, two - one - pad * 1.5f), Cut.Narrow, size, ink, one + pad, middle);
            Ui.Write(g, now, Cut.Narrow, size, ink, two + pad, middle);
            g.FillRectangle(Ui.Rule, one, y, 1, Line);
            g.FillRectangle(Ui.Rule, two, y, 1, Line);
            y += Line;
            g.FillRectangle(Ui.Rule, 0, y - 1, Width, 1);
        }
    }

    // Black and white for the menus: the line under the mouse and the chosen one are marked.
    sealed class MenuLook : ToolStripProfessionalRenderer
    {
        sealed class Colours : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return Color.Black; } }
            public override Color MenuBorder { get { return Color.White; } }
            public override Color MenuItemBorder { get { return Color.White; } }
            public override Color MenuItemSelected { get { return Color.White; } }
            public override Color ImageMarginGradientBegin { get { return Color.Black; } }
            public override Color ImageMarginGradientMiddle { get { return Color.Black; } }
            public override Color ImageMarginGradientEnd { get { return Color.Black; } }
        }

        public MenuLook() : base(new Colours()) { RoundedEdges = false; }

        public static ContextMenuStrip Menu() { return new ContextMenuStrip { Renderer = new MenuLook(), Font = Ui.MenuFont() }; }

        public static ToolStripMenuItem Add(ContextMenuStrip menu, string text, Action click)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(text.Replace("&", "&&"));
            item.Padding = new Padding(0, Ui.S(6), 0, Ui.S(6));
            item.Click += delegate { click(); };
            menu.Items.Add(item);
            return item;
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = !e.Item.Enabled ? Color.Gray : e.Item.Selected ? Color.Black : Color.White;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Rectangle r = e.ImageRectangle;
            int d = Ui.S(10);
            e.Graphics.FillRectangle(e.Item.Selected ? Ui.Black : Ui.White, r.X + (r.Width - d) / 2, r.Y + (r.Height - d) / 2, d, d);
        }
    }
}
