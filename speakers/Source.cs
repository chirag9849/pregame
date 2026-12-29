// Captures the sound to play: everything the PC plays, one output, or an input. Fills the ring and feeds RaveScreen.
using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace RaveSpeakers
{
    unsafe sealed class Source : IDisposable
    {
        // Measured on Windows 11: capturing "all programs" hands the sound over this much later than capturing one output.
        public const float EverythingLagMs = 35, OutputLagMs = 1;
        // From Windows' mixing to the card: every sound of this PC needs it, with or without us, so TotalMs leaves it out.
        public const float CardMs = 20;
        // An output that the programs play into and we only follow: we get the sound that much before its card plays it, and it
        // is heard 1.5 ms sooner than its LateMs says, as it skips our limiter. What it really is, Lead finds out.
        public const float SkipMs = 1.5f, DirectLagMs = SkipMs - CardMs;
        public const float MostLift = 100000;  // a volume slider at 0 over HDMI is 96 dB, and all of it can be got back
        const float Boost = 1 / QuietApps.Mark;
        const float Loudest = 4;               // several loud programs together; anything above this was not turned down
        const int Most = 9600;                 // frames handled at a time

        public readonly Ring Ring;
        public volatile float LagMs;
        public volatile string Error;          // null while well
        public volatile bool ToRaveScreen;
        public volatile bool TooLoud;          // a program that is not turned down yet was heard; reset by the reader
        public volatile int Pauses;            // times the PC went silent
        public double HeardAt = Clock.Now();   // when something sounded last

        readonly bool everything;
        readonly Speaker direct;               // the speaker the programs play into, or null
        readonly Volume volume;                // its Windows volume
        readonly AutoResetEvent ask = new AutoResetEvent(false);
        readonly Thread asker;                 // asks for it and for the curve once per packet, so that the audio thread never waits for the answer
        volatile float asked;
        float lift, lift2;                     // of the last two packets
        readonly Equalizer undo;
        float[] undone;                        // the curve it takes out again
        readonly int channels;
        readonly IAudioClient client;
        readonly IAudioCaptureClient reader;
        readonly Silence keepAwake;
        int moved;
        double leads;
        readonly AutoResetEvent ready = new AutoResetEvent(false);
        readonly RaveLink link;
        readonly Plan plan;
        readonly Action wake;
        readonly float* stereo;
        readonly Thread thread;
        volatile bool stop;
        float gain = Boost;
        int skip;

        public Source(string id, bool input, Speaker direct, Plan plan, Action wake)
        {
            this.plan = plan; this.wake = wake; this.direct = direct;
            everything = id == "";
            WaveFormat f;
            uint flags = Native.FlagEvent;
            if (everything)
            {
                client = Wasapi.ActivateProcessLoopback(System.Diagnostics.Process.GetCurrentProcess().Id, true);
                f = WaveFormat.Float(48000, 2, 3);
                flags |= Native.FlagLoopback;
                LagMs = EverythingLagMs;
            }
            else
            {
                IMMDevice d = Devices.Open(id);
                client = Wasapi.Activate<IAudioClient>(d);
                f = Wasapi.MixFormat(client);
                if (!input)
                {
                    flags |= Native.FlagLoopback;
                    keepAwake = new Silence(d);
                }
                LagMs = direct != null ? DirectLagMs : OutputLagMs;
                if (direct != null) volume = new Volume(id);
                Wasapi.Release(d);
            }
            channels = f.Channels;
            Wasapi.Initialize(client, f, flags, 0, "open source");
            Wasapi.Check(client.SetEventHandle(ready.SafeWaitHandle.DangerousGetHandle()), "open source");
            reader = Wasapi.Service<IAudioCaptureClient>(client);
            Ring = new Ring((int)f.Rate);
            undo = new Equalizer(Ring.Rate);              // at the rate our add-on runs at too: only then it is the exact opposite
            link = new RaveLink((int)f.Rate);
            stereo = (float*)Marshal.AllocHGlobal(Most * 8);
            skip = everything ? (int)f.Rate / 5 : 0;      // sound from before the programs were turned down
            Wasapi.Check(client.Start(), "start source");
            if (volume != null)
            {
                asked = volume.Lift();
                asker = new Thread(delegate() { while (!stop) { Undo(Inside.Doing(direct.Id)); ask.WaitOne(); asked = volume.Lift(); } });
                asker.IsBackground = true; asker.Name = "asker";
                asker.Start();
            }
            thread = new Thread(Run); thread.IsBackground = true; thread.Name = "source";
            thread.Start();
        }

        void Run()
        {
            uint index = 0;
            IntPtr boost = Native.AvSetMmThreadCharacteristicsW("Pro Audio", ref index);
            try
            {
                Ring.StartAt(Clock.Now());
                Ring.Idle = true;              // the first packet then sets the clock right, as after a pause
                while (!stop)
                {
                    ready.WaitOne(Ring.Idle ? 10 : 20);
                    if (Drain()) continue;
                    // Nothing for a while (no program playing): keep time with silence, so the clocks stay in step.
                    double behind = Behind(0, Clock.Now());
                    if (!Ring.Idle && behind > Ring.Rate / 25) { Ring.Idle = true; Pauses++; }
                    behind -= Ring.IdleGap * Ring.Rate;
                    if (Ring.Idle && behind >= 1) Add(null, (int)Math.Min(Most, behind));
                }
            }
            catch (AudioException e) { Error = e.Message; wake(); }
            catch (Exception e) { Error = e.Message; Log.Write("source: " + e); wake(); }
            finally { link.Quiet(); if (boost != IntPtr.Zero) Native.AvRevertMmThreadCharacteristics(boost); }
        }

        // Frames the clock is ahead of the ring, once n more are in. After a long gap (the PC slept) both start afresh.
        double Behind(uint n, double now)
        {
            double behind = Ring.FrameAt(now) - Ring.Written - n;
            if (behind <= Ring.Rate) return behind;
            Ring.StartAt(now - n / (double)Ring.Rate);
            return 0;
        }

        bool Drain()
        {
            bool got = false;
            uint next;
            Wasapi.Check(reader.GetNextPacketSize(out next), "read source");
            while (next > 0)
            {
                IntPtr p; uint n, flags; ulong at, when;
                Wasapi.Check(reader.GetBuffer(out p, out n, out flags, out at, out when), "read source");
                if (n == 0) break;
                // Windows stamps each packet of "everything" to within a few microseconds; the others go by when they got here.
                double now = everything && (flags & Native.BufTimeError) == 0 ? when * 1e-7 + n / (double)Ring.Rate : Clock.Now();
                // After a pause filled with silence the counts still agree with the clock; after a real gap they would not.
                // Each time a program opens or closes an output, some milliseconds of "everything" go missing. Silence takes
                // their place, faded on both sides, or all that follows would come late.
                double behind = Behind(n, now);
                if (behind >= (Ring.Idle ? 1 : everything ? 96 : Ring.Rate / 25))
                {
                    Add(null, (int)Math.Min(Most, behind));
                    if (!Ring.Idle) gain = 0;
                }
                float* s = (flags & Native.BufSilent) != 0 ? null : (float*)p;
                for (uint done = 0; done < n; done += Most)
                    Add(s == null ? null : s + done * channels, (int)Math.Min(Most, n - done));
                reader.ReleaseBuffer(n);
                Ring.Stamp(now);
                Ring.Idle = false;
                got = true;
                Wasapi.Check(reader.GetNextPacketSize(out next), "read source");
            }
            if (got && direct != null) Lead();
            return got;
        }

        // How long before the direct speaker's card plays it we get the sound. Windows may put 10 ms more in between at any moment
        // and leave it there, and the others would then be that much early. The silent stream goes the same way, so it shows it.
        void Lead()
        {
            double lead = keepAwake.Lead();
            if (double.IsNaN(lead)) return;
            // Only what lasts a second counts, as every correction is a jump in the others.
            if (Math.Abs(SkipMs - lead - LagMs) < 3) { moved = 0; leads = 0; return; }
            leads += lead;
            if (++moved < 100) return;
            LagMs = SkipMs - (float)(leads / moved);
            moved = 0; leads = 0;
            string line = string.Format("{0}: its card now plays {1:0.0} ms after we hear it", direct.Name, SkipMs - LagMs);
            ThreadPool.QueueUserWorkItem(delegate { Log.Write(line); });      // a disk can take longer than the sound card waits
        }

        void Add(float* s, int n)
        {
            if (skip > 0) { skip -= n; s = null; }
            if (s != null)
            {
                float peak = 0;
                int right = channels > 1 ? 1 : 0;
                for (int i = 0; i < n; i++, s += channels)
                {
                    float l = s[0], r = s[right];
                    stereo[2 * i] = l; stereo[2 * i + 1] = r;
                    l = Math.Abs(l); r = Math.Abs(r);
                    if (l > peak) peak = l;
                    if (r > peak) peak = r;
                }
                if (peak > (everything ? QuietApps.Mark : 1) * 1e-5f) HeardAt = Clock.Now();      // 100 dB down is silence
                if (everything) TurnUp(n, peak);
                else if (direct != null) { Lift(n, peak); undo.Process(stereo, n); }
            }
            Ring.Write(s == null ? null : stereo, n);
            if (direct != null) Meter(n);
            if (!ToRaveScreen) link.Quiet();
            else
            {
                if (s == null) for (int i = 0; i < 2 * n; i++) stereo[i] = 0;
                link.Write(stereo, n, plan.Delay * 1000);
            }
        }

        // A program that has just started may still be at full level: then play as it is, never 80,000 times louder,
        // until the control thread has turned everything down again. Its fade-in may be quiet for a moment.
        void TurnUp(int n, float peak)
        {
            float to = !TooLoud && peak * Boost <= Loudest ? Boost : 1;
            if (to == 1 && !TooLoud) { TooLoud = true; wake(); }
            float from = Math.Min(gain, to), step = (to - from) / n;
            gain = to;
            for (int i = 0; i < n; i++)
            {
                from += step;
                stereo[2 * i] = Hold(stereo[2 * i] * from);
                stereo[2 * i + 1] = Hold(stereo[2 * i + 1] * from);
            }
        }

        // Takes the direct speaker's own volume out again, so that turning it down leaves the others as loud as they were. A new
        // volume reaches the captured sound up to two packets after it can be read, so louder waits that long; softer does not.
        void Lift(int n, float peak)
        {
            ask.Set();
            float now = Math.Min(MostLift, asked), to = Math.Min(now, Math.Min(lift, lift2));
            lift2 = lift; lift = now;
            if (peak * to > 1) to = 1 / peak;                 // Windows never mixes above full scale
            float from = Math.Min(gain, to), step = (to - from) / n;
            gain = to;
            if (from == 1 && to == 1) return;
            for (int i = 0; i < n; i++) { from += step; stereo[2 * i] *= from; stereo[2 * i + 1] *= from; }
        }

        // The equalizer inside Windows is in what we record of the direct speaker, but its curve is not for the others. Null: it does none.
        // What the limiter in there took off is lost: the others play such a peak softer too.
        public void Undo(float[] curve)
        {
            if (curve == undone) return;                  // every SetGains starts a glide
            undone = curve;
            undo.SetGains(curve == null ? new float[Equalizer.Bands] : Array.ConvertAll(curve, delegate(float db) { return -db; }));
        }

        // What the room hears of the direct speaker right now, but for its curve: for its level in the window.
        void Meter(int n)
        {
            long at = Ring.Written - n - (long)(plan.Delay * Ring.Rate);
            float peak = direct.Level;
            for (long i = at; i < at + n; i++) { float* p = Ring.Data + 2 * (i & Ring.Mask); peak = Math.Max(peak, Math.Max(Math.Abs(p[0]), Math.Abs(p[1]))); }
            direct.Level = peak;
        }

        static float Hold(float v) { return v > Loudest ? Loudest : v < -Loudest ? -Loudest : v; }

        // No more sound comes in after this; the ring stays readable until Dispose.
        public void Halt()
        {
            if (stop) return;
            stop = true; ready.Set(); thread.Join();
            client.Stop();
        }

        public void Dispose()
        {
            Halt();
            Wasapi.Release(reader); Wasapi.Release(client);
            if (keepAwake != null) keepAwake.Dispose();
            if (volume != null) { ask.Set(); asker.Join(); volume.Close(); }
            ask.Dispose();
            link.Dispose(); Ring.Dispose();
            Marshal.FreeHGlobal((IntPtr)stereo);
            ready.Dispose();
        }
    }
}
