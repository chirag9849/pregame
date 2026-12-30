// While we play, every other program must be captured but not heard directly, or the room would hear it twice.
//
// "Everything" as the source: each program's channels go down to Mark, far too quiet to hear, and the capture turns them up
// again by 1 / Mark. Nothing is lost (measured: noise 175 dB down) and the sliders in the Windows mixer keep working.
//
// Windows remembers that level for each program, also after a crash. Mark is a value nobody else would set, so whatever
// still stands at Mark was ours: RestoreAll finds it in running programs and in the registry, where the closed ones are kept.
// RestoreAll runs when we stop, when we start, from a small helper process if we are killed, and at the next sign-in after
// a power cut.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;

namespace RaveSpeakers
{
    [ComVisible(true)]
    sealed class SessionNews : IAudioSessionNotification
    {
        readonly Action tell;
        public SessionNews(Action a) { tell = a; }
        public int OnSessionCreated(IntPtr s) { tell(); return 0; }
    }

    sealed class QuietApps
    {
        public const float Mark = 0.0000123f;
        public const string Name = "Local\\RaveSpeakers";     // held by the running app
        const string Saved = @"Software\Microsoft\Internet Explorer\LowRegistry\Audio\PolicyConfig\PropertyStore";
        const string Once = @"Software\Microsoft\Windows\CurrentVersion\RunOnce";

        sealed class Watched { public IAudioSessionManager2 Manager; public SessionNews News; }

        readonly Dictionary<string, Watched> outputs = new Dictionary<string, Watched>();
        readonly Dictionary<string, float[]> before = new Dictionary<string, float[]>();    // only where it was not simply 1
        readonly Action news;
        static readonly int me = Process.GetCurrentProcess().Id;
        static bool guarded;

        // What the last Poll saw: which programs make sound (as loud as they play it, also while turned down; what only keeps a
        // speaker awake does not count) and on which output, and whether any program has an output open.
        public readonly List<KeyValuePair<string, uint>> Sounding = new List<KeyValuePair<string, uint>>();
        public bool AnyOpen;

        public QuietApps(Action onNewSession) { news = onNewSession; }

        // Looks at every program, and turns down whatever is not down yet, or up whatever still is. Called again and again while playing.
        public void Poll(bool down)
        {
            Sounding.Clear(); AnyOpen = false;
            List<Device> outs = Devices.List(Native.Render, true);
            foreach (string id in new List<string>(outputs.Keys))
                if (!outs.Exists(delegate(Device d) { return d.Id == id; })) Forget(id);
            foreach (Device d in outs)
            {
                Watched w;
                if (!outputs.TryGetValue(d.Id, out w))
                {
                    w = new Watched();
                    try
                    {
                        w.Manager = Manager(d.Id);
                        w.News = new SessionNews(news);
                        w.Manager.RegisterSessionNotification(w.News);
                    }
                    catch (AudioException) { continue; }    // unplugged just now
                    outputs[d.Id] = w;
                }
                // An output that went away and came back needs a new manager; the old one never sees its programs.
                if (!Each(w.Manager, delegate(IAudioSessionControl2 s)
                {
                    uint pid; int state; float peak;
                    if (s.GetProcessId(out pid) >= 0 && pid == me) return;
                    AnyOpen |= s.GetState(out state) >= 0 && state == 1;
                    if (((IAudioMeterInformation)s).GetPeakValue(out peak) >= 0 && peak > 0.0005f) Sounding.Add(new KeyValuePair<string, uint>(d.Id, pid));
                    if (down) Down(s); else Up(s, before);
                })) Forget(d.Id);
            }
        }

        // Does this program itself make sound? One that only listens to an output (a wallpaper that moves to the music) has what that
        // output plays on its meter, ours too. Its own sound is then pure silence. Takes up to 0.3 s. Not known: yes.
        public static unsafe bool Plays(uint pid)
        {
            IAudioClient c = null; IAudioCaptureClient r = null;
            try
            {
                c = Wasapi.ActivateProcessLoopback((int)pid, false);
                Wasapi.Initialize(c, WaveFormat.Float(48000, 2, 3), Native.FlagLoopback, 5000000, "listen to a program");
                r = Wasapi.Service<IAudioCaptureClient>(c);
                Wasapi.Check(c.Start(), "listen to a program");
                for (double end = Clock.Now() + 0.3; Clock.Now() < end; Thread.Sleep(10))
                {
                    IntPtr p; uint n, flags; ulong at, when;
                    while (r.GetNextPacketSize(out n) >= 0 && n > 0)
                    {
                        Wasapi.Check(r.GetBuffer(out p, out n, out flags, out at, out when), "listen to a program");
                        bool heard = false;
                        if ((flags & Native.BufSilent) == 0) for (uint i = 0; i < n * 2; i++) heard |= Math.Abs(((float*)p)[i]) > 0.00001f;
                        r.ReleaseBuffer(n);
                        if (heard) return true;
                    }
                }
                return false;
            }
            catch (AudioException) { return true; }
            finally { if (c != null) c.Stop(); Wasapi.Release(r); Wasapi.Release(c); }
        }

        // The running streams of other programs on all outputs or microphones, as (which of those, the program). Throws when it cannot
        // see them all.
        public static List<KeyValuePair<string, uint>> Streams(int flow)
        {
            List<KeyValuePair<string, uint>> found = new List<KeyValuePair<string, uint>>();
            foreach (Device d in Devices.List(flow, true, true))          // the hidden ones too: a headset's call side
            {
                IAudioSessionManager2 m = Manager(d.Id);
                bool looked = Each(m, delegate(IAudioSessionControl2 s)
                {
                    uint pid; int state;
                    Wasapi.Check(s.GetState(out state), "look at a stream");
                    if (state != 1) return;
                    Wasapi.Check(s.GetProcessId(out pid), "look at a stream");
                    if (pid != me) found.Add(new KeyValuePair<string, uint>(d.Id, pid));
                });
                Wasapi.Release(m);
                if (!looked) throw new AudioException("look at the streams", 0);
            }
            return found;
        }

        void Forget(string id)
        {
            Watched w = outputs[id];
            outputs.Remove(id);
            w.Manager.UnregisterSessionNotification(w.News);
            Wasapi.Release(w.Manager);
        }

        void Down(IAudioSessionControl2 s)
        {
            IChannelAudioVolume v = s as IChannelAudioVolume;
            uint n; int state; float now;
            if (v == null || s.GetState(out state) < 0 || state == 2 || v.GetChannelCount(out n) < 0 || n == 0) return;
            if (v.GetChannelVolume(0, out now) < 0 || now == Mark) return;
            float[] was = new float[n];
            bool plain = true;
            for (uint i = 0; i < n; i++) { v.GetChannelVolume(i, out was[i]); plain &= was[i] == 1; }
            string id;
            if (s.GetSessionInstanceIdentifier(out id) >= 0) { if (plain) before.Remove(id); else before[id] = was; }
            for (uint i = 0; i < n; i++) v.SetChannelVolume(i, Mark, IntPtr.Zero);
        }

        // What is still at Mark was turned down by us, also if we no longer know how loud it was.
        static void Up(IAudioSessionControl2 s, Dictionary<string, float[]> before)
        {
            IChannelAudioVolume v = s as IChannelAudioVolume;
            uint n; float now; string id; float[] was = null;
            if (v == null || v.GetChannelCount(out n) < 0 || n == 0) return;
            if (v.GetChannelVolume(0, out now) < 0 || now != Mark) return;
            if (s.GetSessionInstanceIdentifier(out id) >= 0 && before.TryGetValue(id, out was)) before.Remove(id);
            for (uint i = 0; i < n; i++) v.SetChannelVolume(i, was != null && i < was.Length ? was[i] : 1, IntPtr.Zero);
        }

        public void End()
        {
            foreach (string id in new List<string>(outputs.Keys)) Forget(id);
            RestoreAll(before);
        }

        static IAudioSessionManager2 Manager(string id)
        {
            IMMDevice d = Devices.Open(id);
            try { return Wasapi.Activate<IAudioSessionManager2>(d); }
            finally { Wasapi.Release(d); }
        }

        static bool Each(IAudioSessionManager2 m, Action<IAudioSessionControl2> work)
        {
            IAudioSessionEnumerator e; int n;
            if (m.GetSessionEnumerator(out e) < 0) return false;
            bool all = e.GetCount(out n) >= 0;
            for (int i = 0; i < n; i++)
            {
                IAudioSessionControl2 s;
                if (e.GetSession(i, out s) < 0) { all = false; continue; }
                work(s);
                Wasapi.Release(s);
            }
            Wasapi.Release(e);
            return all;
        }

        static void RestoreAll(Dictionary<string, float[]> before)
        {
            foreach (Device d in Devices.List(Native.Render, true))
            {
                IAudioSessionManager2 m;
                try { m = Manager(d.Id); } catch (AudioException) { continue; }
                Each(m, delegate(IAudioSessionControl2 s) { Up(s, before); });
                Wasapi.Release(m);
            }
            RestoreClosed();
        }

        // Programs that were closed while turned down: Windows keeps their level in the registry and reads it at their next start.
        static void RestoreClosed()
        {
            byte[] one = BitConverter.GetBytes(1f);
            using (RegistryKey all = Registry.CurrentUser.OpenSubKey(Saved))
            {
                if (all == null) return;
                foreach (string app in all.GetSubKeyNames())
                {
                    string path = app + @"\{219ED5A0-9CBF-4F3A-B927-37C9E5C5F14F}";
                    byte[] b;
                    using (RegistryKey k = all.OpenSubKey(path)) b = k == null ? null : k.GetValue("4") as byte[];
                    if (b == null) continue;
                    bool ours = false;
                    for (int i = 0; i + 4 <= b.Length; i += 4)
                        if (BitConverter.ToSingle(b, i) == Mark) { Array.Copy(one, 0, b, i, 4); ours = true; }
                    if (!ours) continue;
                    using (RegistryKey k = all.OpenSubKey(path, true)) if (k != null) k.SetValue("4", b, RegistryValueKind.Binary);
                }
            }
        }

        // ---- the output we listen to becomes the one Windows plays to; with hush ("Only <one output>") it also goes silent ----

        // One line per output we took, the latest first: id, volume, mute (both empty if we never touched them). The first line also has
        // what Windows used for sound, media and calls before. A "-" in front: given back, though an output we took is not there.
        static readonly string file = Path.Combine(Settings.Folder, "borrowed.txt");

        internal sealed class Taken
        {
            public readonly List<string[]> Outputs = new List<string[]>();
            public readonly string[] Before = { "", "", "" };

            public static Taken Load()
            {
                Taken l = new Taken();
                if (File.Exists(file))
                    foreach (string line in File.ReadAllLines(file)) { string[] a = line.Split('\t'); if (a.Length == 6) l.Outputs.Add(a); }
                if (l.Outputs.Count > 0) Array.Copy(l.Outputs[0], 3, l.Before, 0, 3);
                return l;
            }

            public void Save()
            {
                if (Outputs.Count == 0) { File.Delete(file); return; }
                foreach (string[] a in Outputs) a[3] = a[4] = a[5] = "";
                Before.CopyTo(Outputs[0], 3);
                File.WriteAllLines(file + ".new", Outputs.ConvertAll(delegate(string[] a) { return string.Join("\t", a); }));
                if (File.Exists(file)) File.Replace(file + ".new", file, null); else File.Move(file + ".new", file);
            }

            // Is 'now' the Windows output because of us? Yes if we took it, or if ours went away and Windows had to take another. Once
            // that is put right, any other is his own choice.
            bool Ours(string now, int role, Predicate<string> here)
            {
                return Outputs.Exists(delegate(string[] a) { return a[0] == now; }) || Before[role][0] != '-' && !here(Outputs[0][0]);
            }

            // What Windows used before the first one stays noted from one to the next, whatever Windows fell back to in between.
            public string[] Take(string id, Func<int, string> windows, Predicate<string> here)
            {
                for (int role = 0; role < 3; role++)
                {
                    string now = windows(role);
                    Before[role] = Before[role] != "" && (now == id && Before[role][0] != '-' || Ours(now, role, here)) ? Before[role].TrimStart('-') : now;
                }
                string[] own = Outputs.Find(delegate(string[] a) { return a[0] == id; }) ?? new[] { id, "", "", "", "", "" };
                Outputs.RemoveAll(delegate(string[] a) { return a == own || a[1] == "" && here(a[0]); });
                Outputs.Insert(0, own);
                return own;
            }

            // One that is not there stays on the list: Windows may go over to it when it comes back.
            public void Return(Func<int, string> windows, Predicate<string> here, Func<string, int, bool> set, Action<string[]> volume)
            {
                bool away = Outputs.Exists(delegate(string[] a) { return !here(a[0]); }), moved = false, open = false;
                for (int role = 0; role < 3; role++)
                {
                    if (Before[role] == "") continue;
                    string now = windows(role), was = Before[role].TrimStart('-');
                    if (now != was && Ours(now, role, here))
                    {
                        if (!here(was) || !set(was, role)) { open = true; continue; }
                        moved = true; now = was;
                    }
                    Before[role] = away ? "-" + now : "";
                }
                foreach (string[] a in Outputs)
                {
                    if (a[1] == "" || !here(a[0])) continue;
                    if (moved) { Thread.Sleep(300); moved = false; }     // the programs need a moment to move, or they would be heard there
                    volume(a);
                }
                if (!open) Outputs.RemoveAll(delegate(string[] a) { return a[1] == "" && here(a[0]); });
            }
        }

        static void GiveVolume(string[] a)
        {
            try { Devices.SetVolume(a[0], float.Parse(a[1], Settings.Plain), a[2] != "0"); }
            catch (AudioException) { return; }
            catch (FormatException) { }
            a[1] = a[2] = "";
        }

        static Predicate<string> Here()
        {
            List<Device> outs = Devices.List(Native.Render, true);
            return delegate(string id) { return outs.Exists(delegate(Device d) { return d.Id == id; }); };
        }

        static string Default(int role) { return Devices.DefaultId(Native.Render, role); }

        public static void Borrow(string id, bool hush)
        {
            Taken l = Taken.Load();
            Predicate<string> here = Here();
            string[] own = l.Take(id, Default, here);
            if (hush && own[1] == "")                           // or its own volume is on the list, not on the output
            {
                IMMDevice d = Devices.Open(id);
                IAudioEndpointVolume v = Wasapi.Activate<IAudioEndpointVolume>(d);
                float level; int mute;
                Wasapi.Check(v.GetMasterVolumeLevelScalar(out level), "read volume");
                Wasapi.Check(v.GetMute(out mute), "read volume");
                Wasapi.Release(v); Wasapi.Release(d);
                own[1] = level.ToString("R", Settings.Plain); own[2] = mute.ToString();
            }
            l.Save();
            if (hush) Devices.SetVolume(id, 1, true);           // over HDMI the captured sound follows the volume, not the mute
            for (int role = 0; role < 3; role++) if (!Devices.SetDefault(id, role)) throw new AudioException("change over", 0);
            foreach (string[] a in l.Outputs) if (a[1] != "" && here(a[0]) && !(hush && a == own)) GiveVolume(a);
            l.Save();
        }

        public static void GiveBack()
        {
            Taken l = Taken.Load();
            if (l.Outputs.Count == 0) return;
            l.Return(Default, Here(), Devices.SetDefault, GiveVolume);
            l.Save();
        }

        // ---- if we never get to stop properly ----

        public static void Guard(bool on)
        {
            AtSignIn(on);
            if (!on || guarded) return;
            Launch("--guard " + me);
            guarded = true;
        }

        static void AtSignIn(bool on)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Once))
                if (on || File.Exists(file)) k.SetValue("RaveSpeakers", "\"" + Process.GetCurrentProcess().MainModule.FileName + "\" --restore");
                else k.DeleteValue("RaveSpeakers", false);
        }

        // Task Manager ends a program together with the ones it started. So the first helper only starts the second and ends.
        public static void Launch(string args)
        {
            ProcessStartInfo i = new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName, args);
            i.UseShellExecute = false; i.CreateNoWindow = true;
            Process.Start(i).Dispose();
        }

        // Runs in the helper process: waits for the app to end, however it ends.
        public static void Watch(int pid)
        {
            try { using (Process p = Process.GetProcessById(pid)) p.WaitForExit(); }
            catch (ArgumentException) { }       // gone already
            if (Again()) return;
            Engine.Try(Restore);
            // shortcut: waits an hour for a speaker that was gone just then; after that the next start or sign-in does it.
            for (int i = 0; i < 1800 && File.Exists(file); i++)
            {
                Thread.Sleep(2000);
                if (Again()) return;
                Engine.Try(GiveBack);
            }
            AtSignIn(false);
        }

        // Opened again meanwhile: that one puts things back itself.
        static bool Again()
        {
            Mutex m;
            if (!Mutex.TryOpenExisting(Name, out m)) return false;
            m.Dispose();
            return true;
        }

        public static void Restore()
        {
            Engine.Try(delegate { RestoreAll(new Dictionary<string, float[]>()); });
            Engine.Try(GiveBack);
            AtSignIn(false);
        }
    }
}
