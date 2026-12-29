// The parts that are a program of their own: the lights, and the sender for the lights on another computer. Both are
// RaveScreen.exe one folder up. A part is started here, asked to close and watched; another one needs only a class like Sending.
// The lights' microphone mode is watched in the same way.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace RaveSpeakers
{
    abstract class Part
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string name);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window, int message, IntPtr w, IntPtr l);

        const int Look = 1000;

        readonly string name, who;
        readonly int giveUp;
        bool there, running, waiting, wantOn;
        int looked, asked;
        bool seen;

        protected Part(string name, string who, int giveUp = 20000) { this.name = name; this.who = who; this.giveUp = giveUp; }

        // To every window there is, also hidden ones: only the program that knows this message listens.
        public static void Post(string message, int command) { PostMessage((IntPtr)0xFFFF, RegisterWindowMessage(message), (IntPtr)command, IntPtr.Zero); }

        public string Failed = "";          // "" or why the last click came to nothing

        public static string Exe
        {
            get { return Path.GetFullPath(Path.Combine(Application.StartupPath, "..\\RaveScreen.exe")); }
        }

        public bool Exists { get { return there; } }
        protected virtual bool Present() { return File.Exists(Exe); }
        protected virtual int Now { get { return Environment.TickCount; } }

        protected abstract bool Find();
        protected abstract void Start();
        protected abstract void Close();
        protected virtual string Why(bool on) { return who + (on ? " did not start." : " did not close."); }

        public bool Running { get { return running; } }
        public string Busy { get { return !waiting ? "" : wantOn ? "Starting" : "Closing"; } }
        public bool On { get { return waiting ? wantOn : running; } }      // what the switch shows

        public void TurnOn() { Ask(true); }
        public void TurnOff() { Ask(false); }
        public void Toggle() { if (!waiting) Ask(!running); }

        protected virtual void Ask(bool on)
        {
            Failed = "";
            waiting = true;
            wantOn = on;
            asked = Now;
            seen = false;      // looked at again at once
            try
            {
                if (on) Start();
                else Close();
            }
            catch (Exception)
            {
                waiting = false;
                Failed = Why(on);
            }
        }

        // Called about 15 times a second. Returns "Lights on" or "Lights off", say, when a click has come true, else "".
        public string Update()
        {
            int now = Now;
            if (!seen || now - looked >= Look)
            {
                seen = true;
                looked = now;
                there = Present();
                running = there && Find();
                if (!waiting && running == wantOn) Failed = "";
            }
            if (!waiting) return "";
            if (running == wantOn)
            {
                waiting = false;
                return name + (wantOn ? " on" : " off");
            }
            if (now - asked >= giveUp)
            {
                waiting = false;
                Failed = Why(wantOn);
            }
            return "";
        }
    }

    class Lights : Part
    {
        public Lights() : base("Lights", "The lights") { }

        // The job of the short-lived "RaveSpeakers.exe --lights": the lights must not be a child of the speakers program.
        public static void Launch()
        {
            ProcessStartInfo start = new ProcessStartInfo(Exe, "--no-taskbar");      // this window has the button
            start.WorkingDirectory = Path.GetDirectoryName(Exe);
            using (Process.Start(start)) { }
        }

        // By window: the sender is a RaveScreen.exe too, without one or with this at the end of its title.
        static bool Shows(Process p) { return p.MainWindowHandle != IntPtr.Zero && !p.MainWindowTitle.EndsWith(" Send"); }

        protected override bool Find()
        {
            bool any = false;
            foreach (Process p in Process.GetProcessesByName("RaveScreen"))
                using (p) any |= Shows(p);
            return any;
        }

        protected override void Start()
        {
            ProcessStartInfo start = new ProcessStartInfo(Application.ExecutablePath, "--lights");
            start.UseShellExecute = false;
            using (Process.Start(start)) { }
        }

        // As if its X was pressed. Never killed: it saves its settings while closing.
        protected override void Close()
        {
            foreach (Process p in Process.GetProcessesByName("RaveScreen"))
                using (p) if (Shows(p)) p.CloseMainWindow();
        }
    }

    // Whether the lights listen to the room: one line in their settings file. While they run only they write it, asked by a message.
    class Microphone : Part
    {
        const int SharingViolation = unchecked((int)0x80070020);
        readonly Lights lights;

        public Microphone(Lights lights) : base("Microphone mode", "", 4000) { this.lights = lights; }

        protected virtual string Beside { get { return Path.GetDirectoryName(Exe); } }
        protected virtual string Home { get { return Settings.Folder; } }

        // Where the lights keep their settings, by their own test (Log in their Settings.cs): beside them if their log can be written there.
        // Tried once, and without emptying the log as they do.
        string ini;
        string Ini
        {
            get
            {
                if (ini != null) return ini;
                string folder = Beside;
                try { using (new FileStream(Path.Combine(folder, "ravescreen.log"), FileMode.OpenOrCreate, FileAccess.Write, FileShare.ReadWrite)) { } }
                catch (Exception e) { if (Marshal.GetHRForException(e) != SharingViolation) folder = Home; }      // that one: the lights write in it just now
                return ini = Path.Combine(folder, "ravescreen.ini");
            }
        }

        protected virtual void Tell(int order) { Post("RaveScreen.Command", order); }

        protected override void Start() { Set(true); }
        protected override void Close() { Set(false); }
        protected override string Why(bool on) { return on && lights.Running ? "No microphone found" : "Microphone mode did not change"; }

        static bool Named(string line) { return line.Split('=')[0].Trim() == "Mic"; }

        // Opened so that the lights can write meanwhile. Caught in the middle of that, it stays as it was.
        protected override bool Find()
        {
            if (!File.Exists(Ini)) return false;
            try
            {
                using (StreamReader r = new StreamReader(new FileStream(Ini, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)))
                {
                    string text = r.ReadToEnd();
                    return text.Length == 0 ? Running : Array.Exists(text.Split('\n'), delegate(string l) { return Named(l) && l.Trim().EndsWith("True"); });
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return Running;
        }

        void Set(bool on)
        {
            if (lights.Running) { Tell(on ? 1 : 2); return; }
            Directory.CreateDirectory(Path.GetDirectoryName(Ini));
            bool old = File.Exists(Ini);
            List<string> lines = new List<string>(old ? File.ReadAllLines(Ini) : new string[0]);
            int at = lines.FindIndex(Named);
            if (at < 0) lines.Add("Mic=" + on);
            else lines[at] = "Mic=" + on;
            File.WriteAllLines(Ini + ".new", lines);      // so that a crash leaves the old one whole
            if (old) File.Replace(Ini + ".new", Ini, null);
            else File.Move(Ini + ".new", Ini);
        }
    }

    // This computer's sound for the lights on another one: RaveScreen.exe --send. It plays nothing and shows no window.
    class Sending : Part
    {
        const string StopEvent = "Local\\RaveScreen.Send.Stop";      // there while a sender runs; setting it ends the sender

        public Sending() : base("Sending", "The sender") { }

        // A file that is there while he wants to send, so that it starts by itself next time.
        protected virtual string Wanted { get { return Path.Combine(Settings.Folder, "send.txt"); } }

        // What the sender says about itself, in plain words. "" while it is off.
        public string Text
        {
            get
            {
                if (!Running) return "";
                try
                {
                    foreach (string line in File.ReadAllLines(Path.Combine(Path.GetDirectoryName(Exe), "send-status.txt")))
                        if (line.StartsWith("text=")) return line.Substring(5);
                }
                catch (IOException) { }                      // it is writing just now
                catch (UnauthorizedAccessException) { }
                return "On";
            }
        }

        protected override void Ask(bool on)
        {
            base.Ask(on);
            try { if (on) File.WriteAllText(Wanted, ""); else File.Delete(Wanted); }
            catch (IOException) { }                          // then only the next start does not remember it
            catch (UnauthorizedAccessException) { }
        }

        // With the window: opened, it goes on where he left it; closed, it rests. A sender he started himself is left alone.
        public void Resume() { if (Present() && File.Exists(Wanted) && !Find()) base.Ask(true); }
        public void Rest() { if (File.Exists(Wanted)) Close(); }

        protected override bool Find()
        {
            EventWaitHandle stop;
            if (!EventWaitHandle.TryOpenExisting(StopEvent, out stop)) return false;
            stop.Dispose();
            return true;
        }

        protected override void Start()
        {
            ProcessStartInfo start = new ProcessStartInfo(Exe, "--send --hidden");
            start.UseShellExecute = false;
            using (Process.Start(start)) { }
        }

        protected override void Close()
        {
            EventWaitHandle stop;
            if (!EventWaitHandle.TryOpenExisting(StopEvent, out stop)) return;
            using (stop) stop.Set();
        }
    }

    // An update: update.ini beside RaveScreen.exe holds the newest version on the website, then the website.
    class News
    {
        public string Newer = "", Site = "";      // both "" while there is nothing to say

        public static News Read(string exe)
        {
            News news = new News();
            try
            {
                string[] line = File.ReadAllLines(Path.Combine(Path.GetDirectoryName(exe), "update.ini"));
                Version newest = new Version(line[0].Trim());
                Uri site = new Uri(line[1].Trim());
                if (newest > new Version(FileVersionInfo.GetVersionInfo(exe).FileVersion) && site.Scheme == Uri.UriSchemeHttps)      // it gets opened: a web page and nothing else
                {
                    news.Newer = newest.ToString();
                    news.Site = site.AbsoluteUri;
                }
            }
            catch (Exception) { }                            // no such file, or nothing that can be read in it
            return news;
        }
    }
}
