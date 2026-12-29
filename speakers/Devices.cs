// The PC's outputs and inputs: names he recognises, what kind each is, volume, and which one Windows uses.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace RaveSpeakers
{
    sealed class Device { public string Id, Name; public SpeakerKind Kind; public bool Hidden; }

    // Windows tells when an output or input comes or goes.
    [ComVisible(true)]
    sealed class DeviceNews : IMMNotificationClient
    {
        readonly Action tell;
        public DeviceNews(Action a) { tell = a; }
        public int OnDeviceStateChanged(IntPtr id, uint state) { tell(); return 0; }
        public int OnDeviceAdded(IntPtr id) { return 0; }           // always followed by its state
        public int OnDeviceRemoved(IntPtr id) { tell(); return 0; }
        public int OnDefaultDeviceChanged(int flow, int role, IntPtr id) { return 0; }
        public int OnPropertyValueChanged(IntPtr id, PropertyKey key) { return 0; }
    }

    static class Devices
    {
        static readonly IMMDeviceEnumerator all = (IMMDeviceEnumerator)new MMDeviceEnumeratorClass();
        static readonly Dictionary<string, Device> seen = new Dictionary<string, Device>();    // reading names is the slow part

        static DeviceNews told;                // Windows does not hold on to it itself, and would call into nothing

        public static void Tell(Action changed) { all.RegisterEndpointNotificationCallback(told = new DeviceNews(changed)); }

        public static IMMDevice Open(string id)
        {
            IMMDevice d;
            Wasapi.Check(all.GetDevice(id, out d), "find device");
            return d;
        }

        public static string DefaultId(int flow, int role)
        {
            IMMDevice d; string id;
            if (all.GetDefaultAudioEndpoint(flow, role, out d) < 0) return "";
            d.GetId(out id);
            Wasapi.Release(d);
            return id;
        }

        public static bool SetDefault(string id, int role)
        {
            IPolicyConfig p = (IPolicyConfig)new PolicyConfigClass();
            p.SetDefaultEndpoint(id, role);
            Wasapi.Release(p);
            // Windows goes on naming the old one for some 15 ms, and that one would then be remembered as his choice.
            for (int i = 0; i < 50; i++) { if (DefaultId(Native.Render, role) == id) return true; System.Threading.Thread.Sleep(10); }
            return false;
        }

        // For an output that nobody may be playing on. A speaker that does its own volume (Bluetooth, USB) can miss a change that
        // comes while it gets no sound, and Windows would never know, so it gets some silence meanwhile.
        public static void SetVolume(string id, float level, bool mute)
        {
            IMMDevice d = Open(id);
            IAudioEndpointVolume v = Wasapi.Activate<IAudioEndpointVolume>(d);
            Silence s = null;
            try
            {
                uint own; v.QueryHardwareSupport(out own);
                if ((own & 1) != 0) s = new Silence(d);
                for (int i = 0; s != null && !s.Running && i < 100; i++) System.Threading.Thread.Sleep(10);
                Volume.Change(v, level, mute);
                if (s != null) System.Threading.Thread.Sleep(200);
            }
            finally { if (s != null) s.Dispose(); Wasapi.Release(v); Wasapi.Release(d); }
        }

        // The Bluetooth side of an output, or null.
        public static IKsControl Radio(string id)
        {
            IConnector c; string radio;
            if (Wasapi.Activate<IDeviceTopology>(Open(id)).GetConnector(0, out c) < 0 || c.GetDeviceIdConnectedTo(out radio) < 0 || !radio.Contains("bthenum")) return null;
            return Wasapi.Activate<IKsControl>(Open(radio));
        }

        // Ends or makes the connection of a Bluetooth output. False: Windows still shows it as it was.
        public static bool Connect(IKsControl radio, string id, bool on)
        {
            for (int i = 0; i < 3; i++)
            {
                KsProperty p = new KsProperty(); int got;
                p.Set = new Guid("7FA06C40-B8F6-4C7E-8556-E8C33A12E54D"); p.Id = on ? 0 : 1; p.Flags = 1;        // KSPROPSETID_BtAudio: 0 reconnects, 1 disconnects
                radio.KsProperty(ref p, 24, IntPtr.Zero, 0, out got);
                for (double until = Clock.Now() + 6; Clock.Now() < until; System.Threading.Thread.Sleep(20)) if (There(id) == on) return true;
            }
            return false;
        }

        static bool There(string id) { return List(Native.Render).Exists(delegate(Device d) { return d.Id == id; }); }

        // A new connection for a Bluetooth output, with exactly the volume it had. About 8 s, up to 36: not for a thread that others
        // wait for. False: it did not come back. NotSupportedException: not Bluetooth, so nothing was tried. Any other: it never went.
        public static bool Reconnect(string id, string name, string why)
        {
            double began = Clock.Now();
            IKsControl radio = Radio(id);
            if (radio == null) throw new NotSupportedException("Windows offers no reconnect for it");
            float was, now = 0; int mute;
            IAudioEndpointVolume v = Wasapi.Activate<IAudioEndpointVolume>(Open(id));
            Wasapi.Check(v.GetMasterVolumeLevelScalar(out was), "read volume");
            v.GetMute(out mute);
            Wasapi.Release(v);
            bool gone = Connect(radio, id, false), back = Connect(radio, id, true);
            if (back)
                try
                {
                    SetVolume(id, was, mute != 0);
                    v = Wasapi.Activate<IAudioEndpointVolume>(Open(id));
                    v.GetMasterVolumeLevelScalar(out now);
                    Wasapi.Release(v);
                }
                catch (AudioException e) { Log.Write(name + ": its volume could not be put back: " + e.Message); }
            Log.Write(string.Format("{0}: new Bluetooth connection, {1}: {2} after {3:0.0} s, volume {4:0.00} before, {5:0.00} after{6}", name, why,
                !back ? "NOT back" : gone ? "back" : "it never went,", Clock.Now() - began, was, now, mute != 0 ? ", muted" : ""));
            if (back && !gone) throw new InvalidOperationException("Windows did not end the old one");
            return back;
        }

        // The physical thing an output or microphone is part of: a headset has one, also for its call side. "": it does not say.
        public static string Body(string id)
        {
            IMMDevice d = Open(id);
            try { return Wasapi.GetGuid(d, Wasapi.KeyContainer); }
            finally { Wasapi.Release(d); }
        }

        // Everything plugged in right now. The hidden ones are of no use as a speaker, but programs can play on them.
        // must: throws when Windows cannot list them, where an empty list would read as "there is none".
        public static List<Device> List(int flow, bool hidden = false, bool must = false)
        {
            List<Device> list = new List<Device>();
            IMMDeviceCollection c; uint n = 0;
            lock (seen)
            {
                int hr = all.EnumAudioEndpoints(flow, Native.Active, out c);
                if (hr >= 0) hr = c.GetCount(out n);
                if (must) Wasapi.Check(hr, "list devices");
                if (hr < 0) return list;
                for (uint i = 0; i < n; i++)
                {
                    IMMDevice d; string id; Device dev;
                    int got = c.Item(i, out d);
                    if (must) Wasapi.Check(got, "list devices");
                    if (got < 0) continue;
                    d.GetId(out id);
                    if (!seen.TryGetValue(id, out dev)) seen[id] = dev = Describe(d, id);
                    if (hidden || !dev.Hidden) list.Add(dev);
                    Wasapi.Release(d);
                }
                Wasapi.Release(c);
            }
            return list;
        }

        static Device Describe(IMMDevice d, string id)
        {
            string bus = Wasapi.GetString(d, Wasapi.KeyEnumerator).ToUpperInvariant();
            string what = Clean(Wasapi.GetString(d, Wasapi.KeyDescription)), card = Clean(Wasapi.GetString(d, Wasapi.KeyAdapter));
            int form = Wasapi.GetInt(d, Wasapi.KeyFormFactor);
            Device dev = new Device();
            dev.Id = id;
            dev.Kind = bus.StartsWith("BTH") ? SpeakerKind.Bluetooth : bus == "ROOT" || bus == "SWD" ? SpeakerKind.Virtual
                : form == 9 ? SpeakerKind.Screen : SpeakerKind.Wired;
            dev.Name = card != "" && (what == "" || Generic(what)) ? card : what;
            if (dev.Name == "") dev.Name = "Unnamed output";
            // The telephone side of a Bluetooth headset: mono, poor sound, and the music side is listed too.
            dev.Hidden = bus == "BTHHFENUM";
            return dev;
        }

        static string Clean(string s) { return s.Replace("*00", "").Trim(); }

        static bool Generic(string s)
        {
            foreach (string g in new[] { "speaker", "headphone", "headset", "earphone", "digital audio", "digital output", "line", "microphone", "s/pdif", "spdif" })
                if (s.StartsWith(g, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        // The best ear for the test sounds. Never a Bluetooth one: opening it would switch that speaker to telephone sound.
        // Never a virtual one if a real one is there: noise removal would eat the test sound.
        public static Device Microphone()
        {
            string def = DefaultId(Native.Capture, 0);
            Device best = null;
            foreach (Device d in List(Native.Capture))
            {
                if (d.Kind == SpeakerKind.Bluetooth) continue;
                if (best == null || Rank(d, def) > Rank(best, def)) best = d;
            }
            return best;
        }

        static int Rank(Device d, string def) { return (d.Kind == SpeakerKind.Virtual ? 0 : 2) + (d.Id == def ? 1 : 0); }
    }

    // A silent stream. An output with nothing playing hands over nothing at all to those who listen to it.
    sealed class Silence : IDisposable
    {
        readonly IAudioClient client;
        readonly IAudioRenderClient writer;
        readonly IAudioClock clock;
        readonly int rate;
        readonly ulong freq;
        long fed;

        public Silence(IMMDevice d)
        {
            client = Wasapi.Activate<IAudioClient>(d);
            WaveFormat f = Wasapi.MixFormat(client);
            rate = (int)f.Rate;
            Wasapi.Initialize(client, f, 0, 10000000, "open");
            writer = Wasapi.Service<IAudioRenderClient>(client);
            clock = Wasapi.Service<IAudioClock>(client);
            clock.GetFrequency(out freq);
            Feed(0);
            Wasapi.Check(client.Start(), "start");
        }

        void Feed(uint left)
        {
            IntPtr p; int n = rate / 10 - (int)left;
            if (n > 0 && writer.GetBuffer((uint)n, out p) >= 0 && writer.ReleaseBuffer((uint)n, Native.BufSilent) >= 0) fed += n;
        }

        public bool Running { get { ulong pos, when; return clock.GetPosition(out pos, out when) >= 0 && pos > 0; } }

        // How many ms after Windows mixed it the card plays a sound, right now. To be called often. NaN: not known.
        public double Lead()
        {
            uint left; ulong pos, when;
            if (client.GetCurrentPadding(out left) < 0 || clock.GetPosition(out pos, out when) < 0 || pos == 0) return double.NaN;
            double lead = ((fed - left) / (double)rate - pos / (double)freq - (Clock.Now() - when * 1e-7)) * 1000;
            Feed(left);
            return lead;
        }

        public void Dispose() { client.Stop(); Wasapi.Release(clock); Wasapi.Release(writer); Wasapi.Release(client); }
    }

    // One output's Windows volume. The window reads Level at any time; the control thread does the talking to Windows.
    sealed class Volume
    {
        readonly string id;
        readonly IAudioEndpointVolume v;
        public volatile float Level;
        volatile bool wanted;
        readonly uint own;                     // what the card does itself: 1 = volume, 2 = mute

        public Volume(string id)
        {
            this.id = id;
            IMMDevice d = Devices.Open(id);
            v = Wasapi.Activate<IAudioEndpointVolume>(d);
            Wasapi.Release(d);
            v.QueryHardwareSupport(out own);
            Poll();
        }

        public bool Waiting { get { return wanted; } }
        public void Want(float level) { Level = Math.Max(0, Math.Min(1, level)); wanted = true; }

        // Muted shows as 0, and moving the slider up takes the mute off. False: this output went away. If it is back by now, it
        // needs a new Volume. 'streaming': we have it open.
        public bool Poll(bool streaming = true)
        {
            int mute; float now;
            if (v.GetMute(out mute) < 0) return false;
            if (wanted)
            {
                wanted = false;
                float to = Level;
                if (streaming || (own & 1) == 0) Change(v, to, mute != 0 && to == 0);
                else try { Devices.SetVolume(id, to, mute != 0 && to == 0); } catch (AudioException) { return false; }
                return true;
            }
            if (v.GetMasterVolumeLevelScalar(out now) >= 0 && !wanted) Level = mute != 0 ? 0 : now;
            return true;
        }

        // The only place that sets a volume. Always a real change, as Windows may not pass on a number it already has, and never
        // louder on the way than at the end.
        internal static void Change(IAudioEndpointVolume v, float level, bool mute)
        {
            float now;
            if (mute) v.SetMute(1, IntPtr.Zero);
            if (v.GetMasterVolumeLevelScalar(out now) >= 0 && Math.Abs(now - level) < 0.005f) v.SetMasterVolumeLevelScalar(level > 0.02f ? level - 0.02f : 0.02f, IntPtr.Zero);
            v.SetMasterVolumeLevelScalar(level, IntPtr.Zero);
            if (!mute) v.SetMute(0, IntPtr.Zero);
        }

        // It is back, or its stream has just started: no louder than 'most', which is what it had before it went away (0 also when it
        // was muted). A speaker with a volume of its own is told again even if Windows shows the right one.
        public void Remind(float most)
        {
            if (Level <= most && (own & 1) == 0 || Level == 0 && most > 0) return;
            Level = Math.Min(Level, most);
            Change(v, Level, Level == 0);
        }

        // What we capture from an output comes after Windows' volume (HDMI) but before the card's own (USB, Bluetooth). This is how
        // many times louder it must be made to be as the programs played it. Infinite when there is nothing left of it.
        public float Lift()
        {
            float db = 0; int mute = 0;
            if ((own & 1) == 0) v.GetMasterVolumeLevel(out db);
            if ((own & 2) == 0) v.GetMute(out mute);
            return mute != 0 ? float.PositiveInfinity : (float)Math.Pow(10, -db / 20);
        }

        // For the output we listen to: the volume keys would take the mute off, at full volume.
        public void Hush()
        {
            int mute;
            if (v.GetMute(out mute) >= 0 && mute == 0) v.SetMute(1, IntPtr.Zero);
        }

        public void Close() { Wasapi.Release(v); }
    }
}
