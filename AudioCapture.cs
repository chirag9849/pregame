// WASAPI shared-mode capture: listens to whatever a Windows OUTPUT device is playing (loopback), or to an INPUT.
// When another program holds the output in exclusive mode, loopback cannot open. rekordbox does that with a DDJ controller, and
// takes the controller's input too. Its PC MASTER OUT plays the same music on a second output though, so we listen there until
// the first one is free again: see StandInFor.
// Vtable order, IIDs and slots below follow mmdeviceapi.idl, audioclient.idl and propsys.idl.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace RaveScreen
{
    public class SoundSource { public string Id; public string Name; public bool IsInput; public bool IsDefault; public bool IsMic, IsVirtual, IsBluetooth; }

    // Called on the capture thread. The buffer is reused, so copy anything you keep.
    public delegate void SamplesHandler(float[] mono, int count, int sampleRate);

    public sealed partial class AudioCapture : IDisposable
    {
        const int PollMs = 8;
        const long BufferHns = 100 * 10000;  // capacity only: it is drained every poll, so it adds no latency

        public volatile SamplesHandler OnSamples;
        public volatile string CurrentName = "";
        public volatile string LastError = "";   // "" while capture is healthy
        public volatile bool Running;            // true while a stream is open, false while retrying
        public volatile bool Wireless;           // the open output is a Bluetooth one, which plays what we hear a good part of a second later
        public volatile bool Room;               // the open source is an input that hears the room (a microphone)
        public volatile bool Raw;                // that microphone comes without Windows' noise suppression, which takes music for noise
        readonly RoomEar ear = new RoomEar();

        // One per Start(), so a thread that is slow to exit can never touch a newer run.
        sealed class Run
        {
            public string WantedId, StandInId, StandInName;   // StandIn: the last output that stood in for a locked one
            public Thread Thread, Previous;
            public readonly ManualResetEvent Wake = new ManualResetEvent(false);
            public volatile bool Stop;
        }

        enum SampleKind { None, Float32, Pcm16, Pcm24, Pcm32 }

        volatile Run _run;

        public static volatile AudioCapture Current;   // the one the show listens with
        public AudioCapture() { Current = this; }

        /// Active outputs first, then active inputs.
        public static List<SoundSource> ListSources()
        {
            List<SoundSource> list = new List<SoundSource>();
            AddSources(list, false);
            AddSources(list, true);
            return list;
        }

        static void AddSources(List<SoundSource> list, bool input)
        {
            IMMDeviceEnumerator en = null;
            IMMDeviceCollection col = null;
            try
            {
                en = (IMMDeviceEnumerator)new MMDeviceEnumeratorClass();
                int flow = input ? Native.ECapture : Native.ERender;
                string def = DefaultId(en, flow);
                if (en.EnumAudioEndpoints(flow, Native.DeviceStateActive, out col) < 0 || col == null) return;
                uint n;
                if (col.GetCount(out n) < 0) return;
                for (uint i = 0; i < n; i++)
                {
                    IMMDevice dev = null;
                    try
                    {
                        string id;
                        if (col.Item(i, out dev) < 0 || dev == null || dev.GetId(out id) < 0) continue;
                        SoundSource d = new SoundSource();
                        d.Id = id;
                        d.IsInput = input;
                        d.Name = FriendlyName(dev);
                        d.IsDefault = SameId(id, def);
                        d.IsMic = HearsRoom(dev);
                        string bus = Text(dev, 24) ?? "";
                        d.IsVirtual = bus.StartsWith("ROOT", StringComparison.OrdinalIgnoreCase) || bus.StartsWith("SWD", StringComparison.OrdinalIgnoreCase);
                        d.IsBluetooth = IsWireless(dev);
                        list.Add(d);
                    }
                    catch (Exception) { }
                    finally { Release(dev); }
                }
            }
            catch (Exception) { }
            finally { Release(col); Release(en); }
        }

        // Call Start, Stop and Dispose from one thread (the UI thread). Start returns at once: the new thread waits for the old one.
        public void Start(string deviceIdOrNull)
        {
            Run old = _run;
            Run r = new Run();
            if (old != null) { old.Stop = true; old.Wake.Set(); r.Previous = old.Thread; }
            r.WantedId = string.IsNullOrEmpty(deviceIdOrNull) ? null : deviceIdOrNull;
            r.Thread = new Thread(ThreadMain);
            r.Thread.IsBackground = true;
            r.Thread.Name = "AudioCapture";
            r.Thread.Priority = ThreadPriority.AboveNormal;
            r.Thread.TrySetApartmentState(ApartmentState.MTA);
            _run = r;
            LastError = ""; CurrentName = ""; Running = false; Linked = false;
            r.Thread.Start(r);
        }

        public void Stop()
        {
            Run r = _run;
            if (r == null) return;
            _run = null;
            r.Stop = true;
            r.Wake.Set();
            // A driver can hang inside an open; do not hang the UI with it. The thread is a background thread.
            if (r.Thread != Thread.CurrentThread && r.Thread.Join(2000)) r.Wake.Close();
            Running = false;
            CurrentName = "";
        }

        public void Dispose() { Stop(); }

        void ThreadMain(object state)
        {
            Run r = (Run)state;
            bool timer = false;
            try
            {
                if (r.Previous != null) { r.Previous.Join(2000); r.Previous = null; }   // a driver can hang; do not wait for ever
                // Without this an 8 ms wait lasts up to 15.6 ms.
                try { timer = Native.timeBeginPeriod(1) == 0; } catch (Exception) { }
                while (!r.Stop)
                {
                    int waitMs = 1000;
                    try { Follow(r); if (!r.Stop) waitMs = CaptureOnce(r); }
                    catch (Exception ex) { SetError(r, ex.Message); }
                    if (_run == r) Running = false;
                    if (r.Stop) break;
                    if (waitMs > 0) r.Wake.WaitOne(waitMs);
                }
            }
            catch (Exception ex) { SetError(r, ex.Message); }
            finally
            {
                if (timer) { try { Native.timeEndPeriod(1); } catch (Exception) { } }
            }
        }

        // Opens the device and pumps it until something changes. Returns the wait before the next try, in ms.
        int CaptureOnce(Run r)
        {
            IMMDeviceEnumerator en = null;
            IMMDevice dev = null, locked = null;    // locked: the output we want but another program holds, while dev stands in for it
            IAudioClient client = null;
            IAudioCaptureClient cap = null;
            IntPtr fmt = IntPtr.Zero;
            bool started = false;
            try
            {
                en = (IMMDeviceEnumerator)new MMDeviceEnumeratorClass();
                string note = "";
                bool missing = false;               // the chosen source is not there, so the Windows default stands in for it
                if (r.WantedId != null && !IsActive(en.GetDevice(r.WantedId, out dev), dev))
                {
                    missing = true;
                    note = (dev == null ? "The chosen sound source" : FriendlyName(dev)) + " is not connected. Listening to the Windows default until it is back.";
                    Release(dev); dev = null;
                }
                if ((r.WantedId == null || missing) && !IsActive(en.GetDefaultAudioEndpoint(Native.ERender, Native.EConsole, out dev), dev))
                    return Fail(r, "No Windows output device found", 0);

                int hr;
                string targetId;
                if ((hr = dev.GetId(out targetId)) < 0) return Fail(r, "Cannot read device id", hr);
                string name = FriendlyName(dev);
                bool input = IsInput(dev);

                bool unprocessed = HearsRoom(dev);
                hr = Open(dev, input, ref unprocessed, out client, out fmt);
                Via via = Via.Wanted;
                int holder = 0;
                if (hr == Native.EDeviceInUse && !input)
                {
                    holder = HolderOf(dev);
                    string blocked = Blocked(dev, holder);
                    locked = dev;
                    dev = StandInFor(r, en, locked, targetId, holder, out via, out client, out fmt);
                    if (dev == null)
                    {
                        bool gone = r.StandInId != null && !IsBack(en, r.StandInId);
                        return Fail(r, gone ? r.StandInName + " has dropped out. Reconnect it, or pick another sound source." : blocked, 0);
                    }
                    name = FriendlyName(dev) + (via == Via.Line ? ", recording input" : "");
                    if (via == Via.Holder) { r.StandInName = name; dev.GetId(out r.StandInId); }
                    if (via == Via.Loud && note == "") note = blocked;
                    hr = 0;
                }
                if (hr < 0) return Fail(r, "Cannot listen to " + name, hr);
                int channels, rate;
                SampleKind kind = ParseFormat(fmt, out channels, out rate);
                if (kind == SampleKind.None) return Fail(r, "Unsupported audio format on " + name, 0);
                uint bufFrames;
                if ((hr = client.GetBufferSize(out bufFrames)) < 0) return Fail(r, "Cannot listen to " + name, hr);

                object o;
                Guid iid = typeof(IAudioCaptureClient).GUID;
                hr = client.GetService(ref iid, out o);
                cap = o as IAudioCaptureClient;
                if (hr < 0 || cap == null) { if (cap == null) Release(o); return Fail(r, "Cannot listen to " + name, hr); }

                Array raw = NewRaw(kind, (int)bufFrames * channels);
                float[] mono = new float[(int)bufFrames];

                if ((hr = client.Start()) < 0) return Fail(r, "Cannot start " + name, hr);
                started = true;
                if (_run == r)
                {
                    ear.Reset();
                    Room = HearsRoom(dev); Raw = unprocessed;
                    Wireless = !IsInput(dev) && IsWireless(dev);
                    CurrentName = name; LastError = note; Running = true;
                }

                int lastCheck = Environment.TickCount, lastSound = lastCheck, checks = 0, free = 0;
                int transient = 0;
                while (!r.Stop)
                {
                    if (LinkLive(r)) return 0;   // RaveSpeakers has started: close the device and follow it
                    // Drain every waiting packet. No packets at all is normal when nothing is playing.
                    uint next;
                    hr = cap.GetNextPacketSize(out next);
                    while (hr >= 0 && next > 0 && !r.Stop)
                    {
                        IntPtr data;
                        uint frames, flags;
                        hr = cap.GetBuffer(out data, out frames, out flags, IntPtr.Zero, IntPtr.Zero);
                        if (hr < 0 || frames == 0) break;
                        int n = (int)frames;
                        if (n > mono.Length) { mono = new float[n]; raw = NewRaw(kind, n * channels); }
                        if ((flags & Native.BufferFlagsSilent) != 0 || data == IntPtr.Zero) Array.Clear(mono, 0, n);
                        else ToMono(data, kind, channels, n, raw, mono);
                        hr = cap.ReleaseBuffer(frames);

                        if (locked != null) for (int i = 0; i < n; i++) if (mono[i] > Quiet || mono[i] < -Quiet) { lastSound = Environment.TickCount; break; }
                        Deliver(r, mono, n, rate);
                        if (hr >= 0) hr = cap.GetNextPacketSize(out next);
                    }

                    if (hr >= 0) transient = 0;
                    else if ((hr == Native.EBufferError || hr == Native.EBufferOperationPending) && ++transient < 50) { }
                    else return Lost(r);   // unplugged, reconfigured, format changed, taken by another program...

                    int now = Environment.TickCount;
                    if (unchecked(now - lastCheck) >= 1000)
                    {
                        lastCheck = now;
                        if (r.WantedId == null || missing)
                        {
                            string def = DefaultId(en, Native.ERender);
                            if (def != null && !SameId(def, targetId)) return 0;   // default moved: reopen at once
                        }
                        if (missing && IsBack(en, r.WantedId)) return 0;
                        uint devState;
                        if (dev.GetState(out devState) < 0 || devState != Native.DeviceStateActive) return Lost(r);
                        if (locked != null)
                        {
                            bool silent = unchecked(now - lastSound) > 3000;
                            if (++checks % 2 == 0)
                            {
                                // Three times free, two seconds apart: a player that only reopens its output does not make us hop.
                                free = IsLocked(locked) ? 0 : free + 1;
                                if (free == 3) return 0;
                                if (via == Via.Holder && !ActivePids(dev).Contains(holder)) return 0;   // PC MASTER OUT switched off
                                if (via == Via.Loud && silent) return 0;
                                if (silent && free == 0)
                                {
                                    string id, best = HolderOutput(en, targetId, HolderOf(locked), dev.GetId(out id) < 0 ? null : id);
                                    if (best != null && !SameId(best, id)) return 0;
                                }
                            }
                            // Said, not hidden: this input may carry nothing, and the lights would stand still without a reason.
                            if (via == Via.Line && note == "" && _run == r)
                                LastError = unchecked(now - lastSound) < 10000 ? "" : "No sound yet from " + name + ". Another app has locked the output.";
                        }
                    }
                    r.Wake.WaitOne(PollMs);
                }
                return 0;
            }
            finally
            {
                if (started) { try { client.Stop(); } catch (Exception) { } }
                if (fmt != IntPtr.Zero) Marshal.FreeCoTaskMem(fmt);
                Release(cap);      // services go before their client
                Release(client);
                Release(locked);
                Release(dev);
                Release(en);
            }
        }

        // Opens a shared stream: loopback on an output, plain capture on an input. Hands back nothing when it fails.
        static int Open(IMMDevice dev, bool input, out IAudioClient client, out IntPtr fmt)
        {
            bool raw = false;
            return Open(dev, input, ref raw, out client, out fmt);
        }

        // raw: in, asks for the stream without the driver's processing; out, whether that is what was opened.
        static int Open(IMMDevice dev, bool input, ref bool raw, out IAudioClient client, out IntPtr fmt)
        {
            fmt = IntPtr.Zero;
            object o;
            Guid iid = typeof(IAudioClient).GUID;
            int hr = dev.Activate(ref iid, Native.ClsCtxAll, IntPtr.Zero, out o);
            client = o as IAudioClient;
            if (hr >= 0 && client == null) hr = Native.EFail;
            if (hr >= 0 && raw)   // has to be said before the format is asked for
            {
                IAudioClient2 two = o as IAudioClient2;
                AudioClientProperties p = new AudioClientProperties();
                p.Size = 16; p.Options = 1;   // AUDCLNT_STREAMOPTIONS_RAW
                hr = two == null ? Native.EFail : two.SetClientProperties(ref p);
            }
            if (hr >= 0) hr = client.GetMixFormat(out fmt);
            if (hr >= 0) hr = client.Initialize(Native.ShareModeShared, input ? 0 : Native.StreamFlagsLoopback, BufferHns, 0, fmt, IntPtr.Zero);
            if (hr >= 0) return hr;
            if (fmt != IntPtr.Zero) { Marshal.FreeCoTaskMem(fmt); fmt = IntPtr.Zero; }
            Release(o); client = null;
            if (!raw) return hr;
            raw = false;   // refused: the plain stream, on a fresh client
            return Open(dev, input, ref raw, out client, out fmt);
        }

        static bool IsLocked(IMMDevice output)
        {
            IAudioClient c; IntPtr f;
            int hr = Open(output, false, out c, out f);
            if (f != IntPtr.Zero) Marshal.FreeCoTaskMem(f);
            Release(c);
            return hr == Native.EDeviceInUse;
        }

        enum Via { Wanted, Holder, Line, Loud }

        // Where the music of a locked output can still be heard, opened, or null. In order:
        // 1. another output the program with the lock is playing on too (rekordbox: PC MASTER OUT);
        // 2. the recording input of the same device, if that program left it free;
        // 3. an output that really has had sound on it for a second. An open but silent stream, as a voice assistant keeps, never counts.
        static IMMDevice StandInFor(Run r, IMMDeviceEnumerator en, IMMDevice locked, string lockedId, int holder, out Via via, out IAudioClient client, out IntPtr fmt)
        {
            for (via = Via.Holder; via <= Via.Loud; via++)
            {
                IMMDevice d = null;
                if (via == Via.Line) d = RecordingInputOf(en, locked);
                else
                {
                    string id = via == Via.Holder ? HolderOutput(en, lockedId, holder, null) : LoudOutput(r, en, lockedId);
                    if (id != null) en.GetDevice(id, out d);
                }
                if (d == null) continue;
                if (Open(d, via == Via.Line, out client, out fmt) >= 0) return d;
                Release(d);
            }
            client = null; fmt = IntPtr.Zero;
            return null;
        }

        // The program that plays on an exclusively held output; 0 if Windows does not name exactly one.
        static int HolderOf(IMMDevice locked)
        {
            List<int> pids = ActivePids(locked);
            return pids.Count == 1 ? pids[0] : 0;
        }

        // The other output the holder plays on. With several, the loudest now; prefer wins a tie, so silence never makes us hop.
        static string HolderOutput(IMMDeviceEnumerator en, string lockedId, int holder, string prefer)
        {
            string best = null; float top = -1;
            if (holder == 0) return null;
            foreach (string id in Outputs(en, lockedId))
            {
                IMMDevice d = null;
                try
                {
                    if (en.GetDevice(id, out d) < 0 || d == null || !ActivePids(d).Contains(holder)) continue;
                    float v = Peak(d);
                    if (v > top || (v == top && SameId(id, prefer))) { top = v; best = id; }
                }
                finally { Release(d); }
            }
            return best;
        }

        static string LoudOutput(Run r, IMMDeviceEnumerator en, string lockedId)
        {
            List<string> ids = Outputs(en, lockedId);
            List<IMMDevice> devs = new List<IMMDevice>();
            int[] loud = new int[ids.Count];
            try
            {
                foreach (string id in ids) { IMMDevice d; en.GetDevice(id, out d); devs.Add(d); }
                for (int k = 0; k < 20 && !r.Stop; k++)
                {
                    for (int i = 0; i < ids.Count; i++) if (devs[i] != null && Peak(devs[i]) > 0.001f) loud[i]++;
                    r.Wake.WaitOne(50);
                }
                int best = -1;
                for (int i = 0; i < ids.Count; i++) if (loud[i] >= 17 && (best < 0 || loud[i] > loud[best])) best = i;
                return best < 0 ? null : ids[best];
            }
            finally { foreach (IMMDevice d in devs) Release(d); }
        }

        static List<string> Outputs(IMMDeviceEnumerator en, string exceptId)
        {
            List<string> l = new List<string>();
            IMMDeviceCollection col = null;
            try
            {
                uint n;
                if (en.EnumAudioEndpoints(Native.ERender, Native.DeviceStateActive, out col) < 0 || col == null || col.GetCount(out n) < 0) return l;
                for (uint i = 0; i < n; i++)
                {
                    IMMDevice d; string id;
                    if (col.Item(i, out d) < 0 || d == null) continue;
                    if (d.GetId(out id) >= 0 && !SameId(id, exceptId)) l.Add(id);
                    Release(d);
                }
            }
            finally { Release(col); }
            return l;
        }

        // Programs with a running stream on this device, silent or not. Not the system sounds (0) and not us.
        static List<int> ActivePids(IMMDevice d)
        {
            List<int> l = new List<int>();
            object o = null; IAudioSessionEnumerator e = null;
            try
            {
                Guid iid = typeof(IAudioSessionManager2).GUID;
                IAudioSessionManager2 m;
                int n;
                if (d.Activate(ref iid, Native.ClsCtxAll, IntPtr.Zero, out o) < 0 || (m = o as IAudioSessionManager2) == null) return l;
                if (m.GetSessionEnumerator(out e) < 0 || e == null || e.GetCount(out n) < 0) return l;
                for (int i = 0; i < n; i++)
                {
                    object s;
                    if (e.GetSession(i, out s) < 0) continue;
                    IAudioSessionControl2 c = s as IAudioSessionControl2;
                    int state; uint pid;
                    if (c != null && c.GetState(out state) >= 0 && state == 1 && c.GetProcessId(out pid) >= 0 && pid != 0 && pid != Self && !l.Contains((int)pid)) l.Add((int)pid);
                    Release(s);
                }
            }
            catch (Exception) { }
            finally { Release(e); Release(o); }
            return l;
        }
        static readonly int Self = Process.GetCurrentProcess().Id;

        // The level on an output at this moment, 0..1.
        static float Peak(IMMDevice d)
        {
            object o = null;
            try
            {
                Guid iid = typeof(IAudioMeterInformation).GUID;
                float v;
                if (d.Activate(ref iid, Native.ClsCtxAll, IntPtr.Zero, out o) < 0) return 0;
                IAudioMeterInformation m = o as IAudioMeterInformation;
                return m != null && m.GetPeakValue(out v) >= 0 ? v : 0;
            }
            finally { Release(o); }
        }

        // One line that says who is in the way and what to do.
        static string Blocked(IMMDevice locked, int holder)
        {
            string who = null, box = Value(locked, AdapterKey, 2) as string ?? FriendlyName(locked);
            try { if (holder != 0) using (Process p = Process.GetProcessById(holder)) who = p.ProcessName; } catch (Exception) { }
            int i = 0;                                          // Windows writes "2- DDJ-FLX4" for a second plug-in
            while (i < box.Length && char.IsDigit(box[i])) i++;
            if (i > 0 && box.Substring(i).StartsWith("- ")) box = box.Substring(i + 2);
            string text = (who ?? "Another app") + " has locked the " + box + ". ";
            return text + (string.Equals(who, "rekordbox", StringComparison.OrdinalIgnoreCase) ? "In rekordbox, turn on PC MASTER OUT (top right)." : "Pick another sound source.");
        }

        // The line-level input in the same box as this output (Windows gives both one container id). Never a microphone, a headset or
        // anything else that hears the room, and never a sound card inside the PC: those all share one container.
        static IMMDevice RecordingInputOf(IMMDeviceEnumerator en, IMMDevice output)
        {
            object box = Value(output, ContainerKey, 2);
            if (!(box is Guid) || (Guid)box == Guid.Empty || (Guid)box == InsideThePc) return null;
            IMMDeviceCollection col = null;
            try
            {
                uint n;
                if (en.EnumAudioEndpoints(Native.ECapture, Native.DeviceStateActive, out col) < 0 || col == null || col.GetCount(out n) < 0) return null;
                for (uint i = 0; i < n; i++)
                {
                    IMMDevice d;
                    if (col.Item(i, out d) < 0 || d == null) continue;
                    if (box.Equals(Value(d, ContainerKey, 2)) && LineLevel.Equals(Value(d, EndpointKey, 0))) return d;
                    Release(d);
                }
            }
            finally { Release(col); }
            return null;
        }

        static bool IsActive(int hr, IMMDevice d)
        {
            uint state;
            return hr >= 0 && d != null && d.GetState(out state) >= 0 && state == Native.DeviceStateActive;
        }

        static bool IsBack(IMMDeviceEnumerator en, string id)
        {
            IMMDevice d = null;
            try { return IsActive(en.GetDevice(id, out d), d); }
            finally { Release(d); }
        }

        // An input that is not a line or digital one: what it brings has been through the air.
        static bool HearsRoom(IMMDevice d)
        {
            if (!IsInput(d)) return false;
            object form = Value(d, EndpointKey, 0);   // EndpointFormFactor: 2 line level, 7 digital passthrough, 8 S/PDIF, 9 display audio
            return !(form is uint && ((uint)form == 2 || (uint)form >= 7 && (uint)form <= 9));
        }

        static bool IsInput(IMMDevice d)
        {
            int flow;
            IMMEndpoint e = d as IMMEndpoint;
            return e != null && e.GetDataFlow(out flow) >= 0 && flow == Native.ECapture;
        }

        void Deliver(Run r, float[] mono, int n, int rate)
        {
            SamplesHandler h = OnSamples;
            if (h == null || _run != r) return;
            try { if (Room) ear.Process(mono, n, rate); h(mono, n, rate); }
            catch (Exception ex) { SetError(r, "Audio handler: " + ex.Message); }
        }

        int Fail(Run r, string what, int hr)
        {
            SetError(r, hr < 0 ? what + ": " + Describe(hr) : what);
            if (_run == r) CurrentName = "";
            return 1000;
        }

        // The stream broke off. No message: the next try is a moment away and knows why.
        int Lost(Run r) { if (_run == r) CurrentName = ""; return 200; }

        void SetError(Run r, string text) { if (_run == r) LastError = text; }

        static string Describe(int hr)
        {
            switch (unchecked((uint)hr))
            {
                case 0x88890004: return "device was unplugged or its format changed";
                case 0x8889000A: return "another program is using it in exclusive mode";
                case 0x8889000F: return "the device could not be opened";
                case 0x88890010: return "the Windows Audio service is not running";
                case 0x88890026: return "the audio stream was reset";
                case 0x80070005: return "Windows blocks the microphone. In Windows Settings, Privacy, Microphone, allow desktop apps to use it";
                default: return "error 0x" + hr.ToString("X8");
            }
        }

        // WAVEFORMATEX is byte packed: tag 0, channels 2, rate 4, blockAlign 12, bits 14, cbSize 16;
        // WAVEFORMATEXTENSIBLE adds validBits 18, channelMask 20, SubFormat GUID 24 (its first field is the plain tag).
        static SampleKind ParseFormat(IntPtr p, out int channels, out int rate)
        {
            int tag = (ushort)Marshal.ReadInt16(p, 0);
            channels = (ushort)Marshal.ReadInt16(p, 2);
            rate = Marshal.ReadInt32(p, 4);
            int align = (ushort)Marshal.ReadInt16(p, 12);
            int bits = (ushort)Marshal.ReadInt16(p, 14);
            if (tag == 0xFFFE && (ushort)Marshal.ReadInt16(p, 16) >= 22) tag = Marshal.ReadInt32(p, 24);
            if (channels < 1 || rate < 1 || align != channels * (bits / 8)) return SampleKind.None;
            if (tag == 3 && bits == 32) return SampleKind.Float32;
            if (tag != 1) return SampleKind.None;
            // 24 valid bits in a 32-bit container are left justified, so they read correctly as PCM32.
            return bits == 16 ? SampleKind.Pcm16 : bits == 24 ? SampleKind.Pcm24 : bits == 32 ? SampleKind.Pcm32 : SampleKind.None;
        }

        static Array NewRaw(SampleKind kind, int samples)
        {
            switch (kind)
            {
                case SampleKind.Float32: return new float[samples];
                case SampleKind.Pcm16: return new short[samples];
                case SampleKind.Pcm24: return new byte[samples * 3];
                default: return new int[samples];
            }
        }

        // Averages the first two channels (front left and right); a mono device uses its only channel.
        static void ToMono(IntPtr src, SampleKind kind, int ch, int frames, Array raw, float[] mono)
        {
            int total = frames * ch, r = ch > 1 ? 1 : 0;
            switch (kind)
            {
                case SampleKind.Float32:
                    float[] f = (float[])raw;
                    Marshal.Copy(src, f, 0, total);
                    for (int i = 0, k = 0; i < frames; i++, k += ch)
                    {
                        float v = (f[k] + f[k + r]) * 0.5f;
                        mono[i] = v > -16f && v < 16f ? v : 0f;   // also drops NaN, which would poison the filters
                    }
                    break;
                case SampleKind.Pcm16:
                    short[] s = (short[])raw;
                    Marshal.Copy(src, s, 0, total);
                    for (int i = 0, k = 0; i < frames; i++, k += ch) mono[i] = (s[k] + s[k + r]) * (0.5f / 32768f);
                    break;
                case SampleKind.Pcm24:
                    byte[] b = (byte[])raw;
                    Marshal.Copy(src, b, 0, total * 3);
                    for (int i = 0, k = 0; i < frames; i++, k += ch * 3)
                    {
                        int q = k + r * 3;
                        int a = b[k] | b[k + 1] << 8 | (sbyte)b[k + 2] << 16;
                        int c = b[q] | b[q + 1] << 8 | (sbyte)b[q + 2] << 16;
                        mono[i] = (a + c) * (0.5f / 8388608f);
                    }
                    break;
                default:
                    int[] w = (int[])raw;
                    Marshal.Copy(src, w, 0, total);
                    for (int i = 0, k = 0; i < frames; i++, k += ch) mono[i] = ((float)w[k] + (float)w[k + r]) * (0.5f / 2147483648f);
                    break;
            }
        }

        static bool SameId(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

        static string DefaultId(IMMDeviceEnumerator en, int flow)
        {
            IMMDevice d = null;
            try
            {
                string id;
                if (en.GetDefaultAudioEndpoint(flow, Native.EConsole, out d) < 0 || d == null) return null;
                return d.GetId(out id) < 0 ? null : id;
            }
            finally { Release(d); }
        }

        static string FriendlyName(IMMDevice dev) { return Text(dev, 14) ?? "Unnamed device"; }   // PKEY_Device_FriendlyName

        // PKEY_Device_EnumeratorName says how it is connected: BTHENUM and BTHHFENUM are Bluetooth; others are HDAUDIO, USB and so on.
        static bool IsWireless(IMMDevice dev)
        {
            string bus = Text(dev, 24);
            return bus != null && bus.StartsWith("BTH", StringComparison.OrdinalIgnoreCase);
        }

        static readonly Guid DeviceKey = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0");      // PKEY_Device_...
        static readonly Guid ContainerKey = new Guid("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c");   // 2 = PKEY_Device_ContainerId
        static readonly Guid EndpointKey = new Guid("1da5d803-d492-4edd-8c23-e0c0ffee7f0e");    // 0 = PKEY_AudioEndpoint_FormFactor
        static readonly Guid AdapterKey = new Guid("026e516e-b814-414b-83cd-856d6fef4822");     // 2 = PKEY_DeviceInterface_FriendlyName
        static readonly Guid InsideThePc = new Guid("00000000-0000-0000-ffff-ffffffffffff");
        static readonly object LineLevel = 2u;   // EndpointFormFactor; a microphone is 4, a headset 5
        const float Quiet = 0.0001f;

        static string Text(IMMDevice dev, uint pid) { return Value(dev, DeviceKey, pid) as string; }

        // A string, a uint or a Guid; null when the device does not say.
        static object Value(IMMDevice dev, Guid fmtId, uint pid)
        {
            IPropertyStore ps = null;
            try
            {
                if (dev.OpenPropertyStore(Native.StgmRead, out ps) >= 0 && ps != null)
                {
                    PropertyKey key = new PropertyKey();
                    key.FmtId = fmtId;
                    key.Pid = pid;
                    PropVariant v;
                    if (ps.GetValue(ref key, out v) >= 0)
                    {
                        object x = null;
                        if (v.Vt == Native.VtLpwstr) { string t = Marshal.PtrToStringUni(v.Ptr); if (!string.IsNullOrEmpty(t)) x = t; }
                        else if (v.Vt == Native.VtUi4) x = unchecked((uint)v.Ptr.ToInt64());
                        else if (v.Vt == Native.VtClsid) x = Marshal.PtrToStructure(v.Ptr, typeof(Guid));
                        Native.PropVariantClear(ref v);
                        return x;
                    }
                }
            }
            catch (Exception) { }
            finally { Release(ps); }
            return null;
        }

        static void Release(object o)
        {
            if (o == null) return;
            try { if (Marshal.IsComObject(o)) Marshal.ReleaseComObject(o); } catch (Exception) { }
        }
    }

    // ---- COM interop. Method order IS the vtable: never reorder, and keep the unused slots. ----

    static class Native
    {
        public const int ERender = 0, ECapture = 1, EConsole = 0, ShareModeShared = 0, ClsCtxAll = 23, StgmRead = 0;
        public const uint DeviceStateActive = 1, StreamFlagsLoopback = 0x00020000, BufferFlagsSilent = 2;
        public const ushort VtUi4 = 19, VtLpwstr = 31, VtClsid = 72;
        public const int EFail = unchecked((int)0x80004005), EDeviceInUse = unchecked((int)0x8889000A);
        public const int EBufferOperationPending = unchecked((int)0x8889000B), EBufferError = unchecked((int)0x88890018);

        [DllImport("ole32.dll")] public static extern int PropVariantClear(ref PropVariant v);
        [DllImport("winmm.dll")] public static extern uint timeBeginPeriod(uint ms);
        [DllImport("winmm.dll")] public static extern uint timeEndPeriod(uint ms);
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    struct PropertyKey { public Guid FmtId; public uint Pid; }

    // 24 bytes on x64: the union is as large as its counted-array members (count + pointer).
    [StructLayout(LayoutKind.Sequential)]
    struct PropVariant { public ushort Vt, R1, R2, R3; public IntPtr Ptr; public IntPtr Ptr2; }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    class MMDeviceEnumeratorClass { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, uint stateMask, out IMMDeviceCollection devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
        [PreserveSig] int RegisterEndpointNotificationCallback(IntPtr client);
        [PreserveSig] int UnregisterEndpointNotificationCallback(IntPtr client);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int Item(uint index, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object obj);
        [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore store);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetState(out uint state);
    }

    [ComImport, Guid("1BE09788-6894-4089-8586-9A2A6C265AC5"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMEndpoint
    {
        [PreserveSig] int GetDataFlow(out int dataFlow);
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int GetAt(uint index, out PropertyKey key);
        [PreserveSig] int GetValue(ref PropertyKey key, out PropVariant value);
        [PreserveSig] int SetValue(ref PropertyKey key, ref PropVariant value);
        [PreserveSig] int Commit();
    }

    [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient
    {
        [PreserveSig] int Initialize(int shareMode, uint streamFlags, long bufferDuration, long periodicity, IntPtr format, IntPtr sessionGuid);
        [PreserveSig] int GetBufferSize(out uint frames);
        [PreserveSig] int GetStreamLatency(out long latency);
        [PreserveSig] int GetCurrentPadding(out uint frames);
        [PreserveSig] int IsFormatSupported(int shareMode, IntPtr format, out IntPtr closestMatch);
        [PreserveSig] int GetMixFormat(out IntPtr format);
        [PreserveSig] int GetDevicePeriod(out long defaultPeriod, out long minimumPeriod);
        [PreserveSig] int Start();
        [PreserveSig] int Stop();
        [PreserveSig] int Reset();
        [PreserveSig] int SetEventHandle(IntPtr handle);
        [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object obj);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct AudioClientProperties { public uint Size; public int IsOffload, Category, Options; }

    // IAudioClient's twelve methods again (a COM interface cannot inherit them here), then its own.
    [ComImport, Guid("726778CD-F60A-4EDA-82DE-E47610CD78AA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient2
    {
        [PreserveSig] int Initialize(int shareMode, uint streamFlags, long bufferDuration, long periodicity, IntPtr format, IntPtr sessionGuid);
        [PreserveSig] int GetBufferSize(out uint frames);
        [PreserveSig] int GetStreamLatency(out long latency);
        [PreserveSig] int GetCurrentPadding(out uint frames);
        [PreserveSig] int IsFormatSupported(int shareMode, IntPtr format, out IntPtr closestMatch);
        [PreserveSig] int GetMixFormat(out IntPtr format);
        [PreserveSig] int GetDevicePeriod(out long defaultPeriod, out long minimumPeriod);
        [PreserveSig] int Start();
        [PreserveSig] int Stop();
        [PreserveSig] int Reset();
        [PreserveSig] int SetEventHandle(IntPtr handle);
        [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object obj);
        [PreserveSig] int IsOffloadCapable(int category, out int capable);
        [PreserveSig] int SetClientProperties(ref AudioClientProperties properties);
        [PreserveSig] int GetBufferSizeLimits(IntPtr format, int eventDriven, out long minimum, out long maximum);
    }

    [ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioCaptureClient
    {
        [PreserveSig] int GetBuffer(out IntPtr data, out uint frames, out uint flags, IntPtr devicePosition, IntPtr qpcPosition);
        [PreserveSig] int ReleaseBuffer(uint frames);
        [PreserveSig] int GetNextPacketSize(out uint frames);
    }

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionManager2
    {
        [PreserveSig] int GetAudioSessionControl(IntPtr sessionGuid, uint flags, out IntPtr control);
        [PreserveSig] int GetSimpleAudioVolume(IntPtr sessionGuid, uint flags, out IntPtr volume);
        [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator sessions);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionEnumerator
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetSession(int index, [MarshalAs(UnmanagedType.IUnknown)] out object session);
    }

    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionControl2
    {
        [PreserveSig] int GetState(out int state);              // 1 = a stream is running
        [PreserveSig] int GetDisplayName(out IntPtr name);
        [PreserveSig] int SetDisplayName(IntPtr name, IntPtr context);
        [PreserveSig] int GetIconPath(out IntPtr path);
        [PreserveSig] int SetIconPath(IntPtr path, IntPtr context);
        [PreserveSig] int GetGroupingParam(out Guid group);
        [PreserveSig] int SetGroupingParam(IntPtr group, IntPtr context);
        [PreserveSig] int RegisterAudioSessionNotification(IntPtr events);
        [PreserveSig] int UnregisterAudioSessionNotification(IntPtr events);
        [PreserveSig] int GetSessionIdentifier(out IntPtr id);
        [PreserveSig] int GetSessionInstanceIdentifier(out IntPtr id);
        [PreserveSig] int GetProcessId(out uint pid);
    }

    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioMeterInformation
    {
        [PreserveSig] int GetPeakValue(out float peak);
    }
}
