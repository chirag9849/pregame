// Start-up: one copy at a time, and the two small jobs that put things back when the app could not do it itself.
using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle(RaveSpeakers.Ui.App)]      // the name Windows shows for the exe

namespace RaveSpeakers
{
    static class Program
    {
        [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int process);

        [STAThread]
        static void Main(string[] args)
        {
            // Before the one-copy check: it runs while the window's copy holds the mutex.
            if (args.Length == 1 && args[0] == "--lights")
            {
                try { Lights.Launch(); }
                catch (Exception e) { Log.Write("lights: " + e); }
                return;
            }
            // From the installer: closes the window without the question.
            if (args.Length == 1 && args[0] == "--close") { Part.Post(Remote.MessageName, Remote.CloseNow); return; }
            // From the uninstaller.
            if (args.Length == 1 && args[0] == "--equalizer-off") { Environment.ExitCode = InsideSetup.Off(); return; }
            if (args.Length == 2 && args[0] == "--guard") { QuietApps.Launch("--watch " + args[1]); return; }
            if (args.Length == 2 && args[0] == "--watch") { Apart(delegate { QuietApps.Watch(int.Parse(args[1])); }); return; }

            bool first;
            using (Mutex one = new Mutex(true, QuietApps.Name, out first))
            {
                if (!first)
                {
                    if (Remote.Listening)
                    {
                        AllowSetForegroundWindow(-1);      // he started this one, so only it may hand over the keyboard
                        Part.Post(Remote.MessageName, Remote.BringUp);
                        return;
                    }
                    if (args.Length > 0) return;
                    // No window: the other copy is still closing, or is a --restore. Wait for it to end.
                    try { if (!one.WaitOne(12000)) return; }
                    catch (AbandonedMutexException) { }
                }
                Place.Open(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));      // before anything reads a file there
                if (args.Length == 1 && args[0] == "--restore") { Apart(QuietApps.Restore); return; }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e) { Log.Write("window: " + e.Exception); };
                Lights lights = new Lights();
                using (Engine engine = new Engine())
                // His speakers' sounds to and from his other computer, at the start and every 10 minutes. Closing does not wait for it.
                using (new System.Threading.Timer(delegate { new Drive().CarrySounds(Sounds.Memory, Sounds.Merge); }, null, 0, 600000))
                {
                    MusicWork music = new MusicWork();
                    DjStart.Speakers = engine.Fresh;
                    DjStart.Writing = () => music.Writing;
                    DjStart.Warning = () => music.Warning;
                    MainWindow window = new MainWindow(engine, lights, new Microphone(lights), new Sending(), News.Read(Part.Exe), work: music);
                    window.StartAuto();
                    window.Tray.Visible = true;
                    Application.Run(window);
                }
                GC.KeepAlive(one);
            }
        }

        // Windows audio wants a thread outside the window's apartment.
        static void Apart(ThreadStart job)
        {
            Thread t = new Thread(delegate() { try { job(); } catch (Exception e) { Log.Write("putting back: " + e); } });
            t.SetApartmentState(ApartmentState.MTA);
            t.Start();
            t.Join();
        }
    }
}
