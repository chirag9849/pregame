// The send switch against the real stop event and a real file, with a made-up sender. No sound, no network, no RaveScreen.exe.
// test.bat PartsTest Lights.cs Settings.cs Model.cs Brand.cs
using System;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;

namespace RaveSpeakers
{
    static class PartsTest
    {
        sealed class Pretend : Sending
        {
            public int Clock, Starts;
            public bool Gone;                  // no RaveScreen.exe
            public EventWaitHandle Sender;
            public static readonly string File = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "send-test.txt");

            protected override bool Present() { return !Gone; }
            protected override int Now { get { return Clock; } }
            protected override string Wanted { get { return File; } }
            protected override void Start() { Starts++; }

            public void Run() { Sender = new EventWaitHandle(false, EventResetMode.ManualReset, "Local\\RaveScreen.Send.Stop"); }
            public string Later() { Clock += 1000; return Update(); }
        }

        // The files of both programs come into the one new folder.
        static void Moving()
        {
            string root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "place-test");
            if (Directory.Exists(root)) Directory.Delete(root, true);
            string speakers = Directory.CreateDirectory(Path.Combine(root, "RaveSpeakers")).FullName, lights = Directory.CreateDirectory(Path.Combine(root, "RaveScreen")).FullName;
            string settings = Path.Combine(speakers, "settings.txt"), log = Path.Combine(speakers, "log.txt"), ini = Path.Combine(lights, "ravescreen.ini");
            File.WriteAllText(settings, "old");
            File.WriteAllText(log, "old log");
            File.WriteAllText(ini, "Mic=True");
            string now = Path.Combine(root, "Pregame");
            Directory.CreateDirectory(now);
            File.WriteAllText(Path.Combine(now, "log.txt"), "new log");
            using (new FileStream(settings, FileMode.Open, FileAccess.Read, FileShare.Read)) Check(Place.Open(root) == now, "a held file does not stop the start");
            Check(File.ReadAllText(settings) == "old" && !File.Exists(Path.Combine(now, "settings.txt")), "it stays where it was");
            Check(File.ReadAllText(Path.Combine(now, "ravescreen.ini")) == "Mic=True" && !Directory.Exists(lights), "the lights' file is moved, their empty folder goes");
            Place.Open(root);
            Check(File.ReadAllText(Path.Combine(now, "settings.txt")) == "old" && !File.Exists(settings), "let go: moved at the next start");
            Check(File.ReadAllText(Path.Combine(now, "log.txt")) == "new log" && File.ReadAllText(log) == "old log", "the same name twice: both stay as they are");
            File.Delete(log);
            Place.Open(root);
            Check(!Directory.Exists(speakers) && Directory.GetFiles(now).Length == 3, "the last old folder goes, the new files stay");
            Place.Open(root);
            Check(Directory.GetFiles(now).Length == 3, "only the new folder: nothing to do");
            Directory.Delete(root, true);
            File.WriteAllText(root, "");
            Check(Place.Open(root) == now, "no folder can be made: no crash");
            File.Delete(root);
        }

        // The real settings files in two folders of the test's own.
        sealed class Listens : Microphone
        {
            public static string Next, Data;
            public Listens() : base(new Lights()) { Update(); }
            protected override string Beside { get { return Next; } }
            protected override string Home { get { return Data; } }
            protected override bool Present() { return true; }
        }

        static void Folders()
        {
            string root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "folder-test");
            if (Directory.Exists(root)) Directory.Delete(root, true);
            Listens.Next = Directory.CreateDirectory(Path.Combine(root, "beside")).FullName;
            Listens.Data = Path.Combine(root, "appdata");
            string beside = Path.Combine(Listens.Next, "ravescreen.ini"), log = Path.Combine(Listens.Next, "ravescreen.log"), data = Path.Combine(Listens.Data, "ravescreen.ini");

            // as under Program Files: nothing new can be made there, but what is there can be read
            File.WriteAllText(beside, "Mic=True\r\n");
            DirectoryInfo folder = new DirectoryInfo(Listens.Next);
            DirectorySecurity shut = folder.GetAccessControl();
            shut.AddAccessRule(new FileSystemAccessRule(WindowsIdentity.GetCurrent().User, FileSystemRights.CreateFiles, AccessControlType.Deny));
            folder.SetAccessControl(shut);
            try
            {
                Listens m = new Listens();
                Check(!m.On && !File.Exists(log), "a folder that cannot be written: the old file beside the lights is not theirs");
                m.TurnOn();
                m.Update();
                Check(m.On && File.ReadAllText(data) == "Mic=True\r\n" && new Listens().On, "written to AppData and read from there");
                m.TurnOff();
                m.Update();
                Check(!m.On && File.ReadAllText(data) == "Mic=False\r\n" && File.ReadAllText(beside) == "Mic=True\r\n", "off again there, the old one is untouched");
            }
            finally
            {
                shut.RemoveAccessRuleAll(new FileSystemAccessRule(WindowsIdentity.GetCurrent().User, FileSystemRights.CreateFiles, AccessControlType.Deny));
                folder.SetAccessControl(shut);
            }

            File.Delete(beside);
            File.WriteAllText(data, "Mic=True\r\n");
            File.WriteAllText(log, "a line of the lights");
            Listens w = new Listens();
            Check(!w.On, "a folder that can be written: an old file in AppData is not theirs");
            w.TurnOn();
            w.Update();
            Check(w.On && File.ReadAllText(beside) == "Mic=True\r\n", "written beside the lights");
            Check(File.ReadAllText(log) == "a line of the lights", "their log is not emptied");
            using (new FileStream(log, FileMode.Open, FileAccess.Write, FileShare.Read)) Check(new Listens().On, "also while they write in it");
            Directory.Delete(root, true);
        }

        // Hidden, as the window is after X.
        sealed class Listener : System.Windows.Forms.Form
        {
            [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern int RegisterWindowMessage(string name);
            static readonly int message = RegisterWindowMessage("RaveSpeakers.PartsTest");
            public int Heard;

            public Listener() { CreateHandle(); }
            protected override void WndProc(ref System.Windows.Forms.Message m)
            {
                if (m.Msg == message) Heard = (int)m.WParam;
                else base.WndProc(ref m);
            }
        }

        static int bad;
        static void Check(bool ok, string what) { Console.WriteLine((ok ? "ok    " : "FAIL  ") + what); if (!ok) bad++; }

        static int Main()
        {
            EventWaitHandle real;
            if (EventWaitHandle.TryOpenExisting("Local\\RaveScreen.Send.Stop", out real)) { Console.WriteLine("a real sender runs, not tested"); return 1; }
            File.Delete(Pretend.File);

            Pretend s = new Pretend();
            s.Later();
            Check(!s.On && s.Text == "" && s.Exists, "off at first");
            s.Resume();
            Check(s.Starts == 0, "not asked for before: opening the window starts nothing");
            s.TurnOn();
            Check(s.Starts == 1 && s.On && s.Busy == "Starting" && File.Exists(Pretend.File), "on: started and remembered");
            Check(s.Later() == "" && s.Busy == "Starting", "waits for the sender");
            s.Run();
            Check(s.Later() == "Sending on" && s.Running && s.Text != "", "it is there");
            s.Rest();
            Check(s.Sender.WaitOne(0) && File.Exists(Pretend.File), "window closed: asked to end, still remembered");
            s.Sender.Dispose();
            s.Later();
            Check(!s.On, "gone");
            s.Resume();
            Check(s.Starts == 2 && s.Busy == "Starting", "window opened again: started by itself");
            s.Run();
            s.Later();
            s.TurnOff();
            Check(s.Sender.WaitOne(0) && !File.Exists(Pretend.File) && s.Busy == "Closing", "off: asked to end and forgotten");
            s.Sender.Dispose();
            Check(s.Later() == "Sending off" && !s.On, "it is off");
            s.Run();
            s.Rest();
            Check(!s.Sender.WaitOne(0), "a sender he started himself is left alone");
            s.Sender.Dispose();
            s.TurnOn();
            for (int i = 0; i < 20; i++) s.Later();
            Check(!s.On && s.Failed == "The sender did not start.", "20 s and nothing: says so");
            int starts = s.Starts;
            s.Gone = true;
            s.Resume();
            Check(s.Starts == starts && s.Busy == "", "no RaveScreen.exe: opening the window starts nothing");
            File.Delete(Pretend.File);

            Lights lights = new Lights();
            lights.Update();
            Check(!lights.On, "no lights window, so the lights are off");

            Moving();
            Folders();

            using (Listener ear = new Listener())
            {
                Part.Post("RaveSpeakers.PartsTest", 2);
                System.Windows.Forms.Application.DoEvents();
                Check(ear.Heard == 2, "an order reaches a window nobody sees: " + ear.Heard);
            }

            // This test's own version is 0.0.0.0.
            string exe = System.Reflection.Assembly.GetExecutingAssembly().Location, ini = Path.Combine(Path.GetDirectoryName(exe), "update.ini");
            File.Delete(ini);
            Check(News.Read(exe).Newer == "", "no update file: nothing to say");
            File.WriteAllText(ini, "0.0.1\nhttps://example.com/x\n");
            Check(News.Read(exe).Newer == "0.0.1" && News.Read(exe).Site == "https://example.com/x", "a newer version, with its page");
            File.WriteAllText(ini, "0.0.0\nhttps://example.com/\n");
            Check(News.Read(exe).Newer == "", "the version he has");
            foreach (string wrong in new string[] { "", "0.0.1", "soon\nhttps://example.com/", "0.0.1\nhttp://example.com/", "0.0.1\nC:\\Windows\\notepad.exe" })
            {
                File.WriteAllText(ini, wrong);
                Check(News.Read(exe).Newer == "", "left alone: " + wrong.Replace("\n", " | "));
            }
            File.Delete(ini);

            Console.WriteLine(bad + " failed");
            return bad;
        }
    }
}
