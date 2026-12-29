// One speaker's stream to Windows. Its own thread wakes each time the sound card has taken a block and fills the next one.
using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace RaveSpeakers
{
    unsafe sealed class Output
    {
        public readonly Speaker Speaker;
        public volatile Player Player;         // null until the stream is open
        public volatile bool Settled;          // the card's clock is known well enough to play in step
        public volatile bool Running;          // the card is playing it
        public volatile bool Ended;
        public volatile string Error;          // null while well
        public volatile int Glitches;          // times the card ran dry
        public int Rate, BufferFrames;

        Ring ring;
        readonly object swap = new object();   // held while the player or its ring is in use
        readonly Plan plan;
        readonly Action wake;
        readonly Thread thread;
        volatile bool stop;

        public Output(Speaker s, Ring ring, Plan plan, Action wake)
        {
            Speaker = s; this.ring = ring; this.plan = plan; this.wake = wake;
            thread = new Thread(Run); thread.IsBackground = true; thread.Name = "speaker";
            thread.Start();
        }

        // Goes on with another source, without closing the speaker: opening it again would take over a second of silence.
        public void Listen(Ring to)
        {
            lock (swap) { ring = to; if (Player == null) return; }
            Player next = new Player(Speaker, to, plan, Rate);      // takes some ms, which the sound card would not wait
            lock (swap) { Player.Dispose(); Player = next; }
        }

        void Run()
        {
            IAudioClient client = null; IAudioRenderClient writer = null; Silence still = null;
            AutoResetEvent ready = new AutoResetEvent(false);
            float* stereo = null;
            uint index = 0;
            IntPtr boost = Native.AvSetMmThreadCharacteristicsW("Pro Audio", ref index);
            try
            {
                IMMDevice d = Devices.Open(Speaker.Id);
                client = Wasapi.Activate<IAudioClient>(d);
                still = new Silence(d);
                Wasapi.Release(d);
                WaveFormat f = Wasapi.MixFormat(client);
                Wasapi.Initialize(client, f, Native.FlagEvent, 0, "open");
                Wasapi.Check(client.SetEventHandle(ready.SafeWaitHandle.DangerousGetHandle()), "open");
                writer = Wasapi.Service<IAudioRenderClient>(client);
                uint size, used; IntPtr p;
                client.GetBufferSize(out size);
                long usual, least;
                Wasapi.Check(client.GetDevicePeriod(out usual, out least), "open");
                Rate = (int)f.Rate; BufferFrames = (int)size;
                stereo = (float*)Marshal.AllocHGlobal(BufferFrames * 8);
                lock (swap) Player = new Player(Speaker, ring, plan, Rate);
                int period = (int)Math.Round(usual * 1e-7 * Rate), queue = Math.Min(BufferFrames, period + Rate / 500);
                Wasapi.Check(writer.GetBuffer((uint)queue, out p), "start");
                writer.ReleaseBuffer((uint)queue, Native.BufSilent);
                Wasapi.Check(client.Start(), "start");

                long sent = queue;
                double opened = Clock.Now();
                Steady zero = new Steady();    // when this stream's frame 0 was played
                int quiet = 0;
                while (!stop)
                {
                    if (!ready.WaitOne(100))
                    {
                        Wasapi.Check(client.GetCurrentPadding(out used), "play");      // a speaker that is gone says so only here
                        if (++quiet == 20) throw new AudioException("no longer takes sound", unchecked((int)0x88890004));
                        continue;
                    }
                    quiet = 0;
                    Wasapi.Check(client.GetCurrentPadding(out used), "play");
                    if (used == 0) Glitches++;
                    queue = Queue(queue, used, period, BufferFrames);
                    int n = queue - (int)used;
                    if (n <= 0) continue;

                    // This stream's own clock is up to 9 ms wrong after some openings, though all go the same way to the card. The silent one's is not.
                    double seen = Clock.Now() - (sent - used) / (double)Rate, lead = still.Lead();
                    if (!double.IsNaN(lead)) { zero.Add(seen + lead / 1000); Running = true; }
                    if (zero.Reads == 100 || Clock.Now() > opened + 4) Settled = true;

                    Wasapi.Check(writer.GetBuffer((uint)n, out p), "play");
                    lock (swap) Player.Fill(stereo, n, zero.Reads > 0 ? zero.At + sent / (double)Rate : Clock.Now() + used / (double)Rate);
                    Spread(stereo, (float*)p, n, f.Channels);
                    Wasapi.Check(writer.ReleaseBuffer((uint)n, 0), "play");
                    sent += n;
                }
            }
            catch (AudioException e) { Error = e.Message; }
            catch (Exception e) { Error = e.Message; Log.Write(Speaker.Name + ": " + e); }
            finally
            {
                if (client != null) client.Stop();
                if (still != null) still.Dispose();
                Wasapi.Release(writer); Wasapi.Release(client);
                if (stereo != null) Marshal.FreeHGlobal((IntPtr)stereo);
                ready.Dispose();
                if (boost != IntPtr.Zero) Native.AvRevertMmThreadCharacteristics(boost);
                Ended = true;
                wake();
            }
        }

        // A moment, evened out over its readings. Three odd ones in a row are a real change (the card ran dry), one is noise.
        internal struct Steady
        {
            public double At;
            public int Reads;
            int odd;

            public void Add(double seen)
            {
                odd = Reads > 0 && Math.Abs(seen - At) > 0.003 ? odd + 1 : 0;
                if (Reads == 0 || odd == 3) { At = seen; Reads = 1; odd = 0; }
                else if (odd == 0) At += (seen - At) * Math.Max(1.0 / ++Reads, 0.005);
            }
        }

        // Frames to keep waiting at the card. Windows takes one period at a time, so a little more than that is enough; a card that
        // found nothing there gets one period more.
        internal static int Queue(int queue, uint used, int period, int size) { return used > 0 ? queue : Math.Min(size, queue + period); }

        // Left and right to the first two channels; the others of a surround output stay silent.
        static void Spread(float* from, float* to, int frames, int channels)
        {
            for (int i = 0; i < frames; i++, to += channels)
            {
                if (channels == 1) { to[0] = (from[2 * i] + from[2 * i + 1]) * 0.5f; continue; }
                to[0] = from[2 * i];
                to[1] = from[2 * i + 1];
                for (int c = 2; c < channels; c++) to[c] = 0;
            }
        }

        public void Close()
        {
            stop = true;
            thread.Join();
            if (Player != null) Player.Dispose();
            Speaker.Level = 0; Speaker.ReductionDb = 0; Speaker.HoldMs = 0;
        }
    }
}
