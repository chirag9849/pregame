// Turns the captured sound into one speaker's sound: right moment, right rate, equalizer, limiter.
// No Windows calls in here, so tests can run it with made-up clocks.
//
// Timing: a frame that arrived at time T must be heard at T + Plan.Delay from every speaker. This one is heard LateMs after
// its sound card says the frame was played, so at play time P it needs the frame that arrived at P + Late - Delay.
using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace RaveSpeakers
{
    // From the arrival of a frame to the moment the room hears it. One for all speakers.
    sealed class Plan
    {
        double delay;
        public double Delay { get { return Volatile.Read(ref delay); } set { Volatile.Write(ref delay, value); } }
    }

    // A sound of our own, played through one speaker instead of the music.
    sealed class TestSound
    {
        public readonly Ring Sound;
        double startedAt = double.NaN;
        public TestSound(Ring sound) { Sound = sound; }
        public double StartedAt { get { return Volatile.Read(ref startedAt); } set { Volatile.Write(ref startedAt, value); } }
    }

    // Reads a ring at any speed: 32-tap windowed sinc, 256 steps between two samples, straight lines between the steps.
    unsafe sealed class Sinc : IDisposable
    {
        public const int Taps = 32;
        const int Steps = 256;
        readonly float* table;

        public Sinc(int from, int to)
        {
            table = (float*)Marshal.AllocHGlobal((Steps + 1) * Taps * 4);
            double cut = 0.97 * Math.Min(1.0, to / (double)from), beta = 7;
            for (int s = 0; s <= Steps; s++)
            {
                double sum = 0;
                for (int t = 0; t < Taps; t++)
                {
                    double x = t - (Taps / 2 - 1) - s / (double)Steps, u = x / (Taps / 2);
                    double v = Math.Abs(u) >= 1 ? 0 : Bessel(beta * Math.Sqrt(1 - u * u)) / Bessel(beta);
                    v *= Math.Abs(x) < 1e-9 ? cut : Math.Sin(Math.PI * cut * x) / (Math.PI * x);
                    table[s * Taps + t] = (float)v;
                    sum += v;
                }
                for (int t = 0; t < Taps; t++) table[s * Taps + t] /= (float)sum;
            }
        }

        static double Bessel(double x)
        {
            double sum = 1, term = 1;
            for (int k = 1; k < 30; k++) { term *= x / (2 * k) * (x / (2 * k)); sum += term; }
            return sum;
        }

        public void Read(Ring ring, double pos, double step, float* to, int frames)
        {
            for (int i = 0; i < frames; i++, pos += step)
            {
                double whole = Math.Floor(pos), at = (pos - whole) * Steps;
                int s = (int)at;
                float f = (float)(at - s), l = 0, r = 0;
                float* a = table + s * Taps, b = a + Taps, x = ring.Data + 2 * (((long)whole - (Taps / 2 - 1)) & Ring.Mask);
                for (int t = 0; t < Taps; t++)
                {
                    float c = a[t] + f * (b[t] - a[t]);
                    l += c * x[2 * t];
                    r += c * x[2 * t + 1];
                }
                to[2 * i] = l;
                to[2 * i + 1] = r;
            }
        }

        public void Dispose() { Marshal.FreeHGlobal((IntPtr)table); }
    }

    unsafe sealed class Player : IDisposable
    {
        const double Kp = 0.4, Ki = 0.04;                     // settles in some ten seconds, without overshoot
        const double MaxDrift = 0.0005, MaxPull = 0.0008;     // speed changes this small cannot be heard
        const double JumpAt = 0.004;                          // seconds off before it jumps instead of drifting back
        const int Blend = 240, Most = 8192;                   // frames

        public readonly Equalizer Eq;
        public readonly Limiter Limit;
        public volatile bool Music;                           // false = silent, but keeps time
        public volatile TestSound Test;
        public volatile int Starved;                          // times the sound was needed before it had arrived

        readonly Speaker speaker;
        readonly Ring ring;
        readonly Plan plan;
        readonly int rate;
        readonly Sinc sinc, testSinc;
        readonly float* extra;
        double need = double.MinValue;
        double read, drift, smooth, lastDelay, lastLate, testAt;
        bool going;
        int risen = Blend;                                    // frames of the fade-in done so far
        float lastL, lastR, holdL, holdR;                     // the last sample; where the fade-in starts from
        int off;
        float gain;
        TestSound testing;

        public Player(Speaker s, Ring source, Plan p, int deviceRate)
        {
            speaker = s; ring = source; plan = p; rate = deviceRate;
            Eq = new Equalizer(rate); Eq.SetGains(s.Eq);
            Limit = new Limiter(rate); Limit.On = s.LimiterOn; Limit.Reset();
            sinc = new Sinc(ring.Rate, rate);
            testSinc = new Sinc(Measure.Rate, rate);
            extra = (float*)Marshal.AllocHGlobal(Most * 8);
        }

        // The shortest Plan.Delay this speaker could have worked with since the last call. MinValue: nothing played yet.
        public double TakeNeed() { return Interlocked.Exchange(ref need, double.MinValue); }

        // Fills the next frames; the first of them will be played at playAt (Clock seconds).
        public void Fill(float* o, int frames, double playAt)
        {
            while (frames > Most) { Block(o, Most, playAt); o += 2 * Most; frames -= Most; playAt += Most / (double)rate; }
            Block(o, frames, playAt);
        }

        void Block(float* o, int frames, double playAt)
        {
            double delay = plan.Delay, late = (speaker.LateMs - speaker.NudgeMs) / 1000.0;
            double want = ring.FrameAt(playAt + late - delay), speed = ring.Rate / (double)rate;
            double error = (read - want) / ring.Rate;         // seconds; positive = reading too far ahead

            // A new plan, or the clock moved: go straight there. One odd clock reading is not enough.
            bool moved = delay != lastDelay || late != lastLate;
            off = Math.Abs(error) > JumpAt ? off + 1 : 0;
            bool jump = !going || moved || off >= 3;
            double before = read, oldStep = speed * (1 - drift);
            if (jump) { read = want; error = 0; off = 0; smooth = 0; lastDelay = delay; lastLate = late; }
            drift = Clamp(drift + error * Ki * frames / rate, MaxDrift);
            smooth += (error - smooth) * Math.Min(1, frames / (0.5 * rate));    // the clock's jitter must not wobble the pitch
            double step = speed * (1 - Clamp(drift + smooth * Kp, MaxPull));

            bool idle = ring.Idle;
            double newest = ring.TimeOf(ring.Written) + (idle ? Ring.IdleGap : 0), needed = playAt + frames / (double)rate + Sinc.Taps / 2 / (double)ring.Rate + late - newest;
            if (needed > need) Interlocked.Exchange(ref need, needed);

            bool silent = !Music && gain == 0;
            if (silent) Clear(o, frames);
            else
            {
                AddMusic(o, frames, read, step, idle);
                if (jump && going)
                {
                    int n = Math.Min(Blend, frames);
                    sinc.Read(ring, before, oldStep, extra, n);
                    for (int i = 0; i < n; i++)
                    {
                        float k = (i + 1f) / n;
                        o[2 * i] = extra[2 * i] + k * (o[2 * i] - extra[2 * i]);
                        o[2 * i + 1] = extra[2 * i + 1] + k * (o[2 * i + 1] - extra[2 * i + 1]);
                    }
                }
                Fade(o, frames);
            }
            read += step * frames;
            going = true;

            Eq.Process(o, frames);
            AddTest(o, frames, playAt);
            Limit.Process(o, frames);

            float peak = 0;
            for (int i = 0; i < 2 * frames; i++) { float v = Math.Abs(o[i]); if (v > peak) peak = v; }
            if (peak > speaker.Level) speaker.Level = peak;
            float less = Limit.ReductionDb;
            Limit.ReductionDb = 0;
            if (less > speaker.ReductionDb) speaker.ReductionDb = less;
        }

        void AddMusic(float* o, int frames, double from, double step, bool idle)
        {
            int ready = (int)Math.Max(0, Math.Min(frames, Math.Floor((ring.Written - Sinc.Taps / 2 - from) / step)));
            sinc.Read(ring, from, step, o, ready);
            for (int i = 0; i < ready && risen < Blend; i++, risen++) { float k = risen / (float)Blend; o[2 * i] = holdL + k * (o[2 * i] - holdL); o[2 * i + 1] = holdR + k * (o[2 * i + 1] - holdR); }
            if (ready > 0) { lastL = o[2 * ready - 2]; lastR = o[2 * ready - 1]; }
            if (ready == frames) return;
            // Nothing there yet: let the last sample die away, as a sudden stop is a click.
            for (int i = ready; i < frames; i++)
            {
                lastL = Math.Abs(lastL) > 1e-6f ? lastL * 0.98f : 0; lastR = Math.Abs(lastR) > 1e-6f ? lastR * 0.98f : 0;
                o[2 * i] = lastL; o[2 * i + 1] = lastR;
            }
            if (idle) return;
            risen = 0; holdL = lastL; holdR = lastR;
            Starved++;
        }

        void Fade(float* o, int frames)
        {
            float to = Music ? 1f : 0f, step = 1f / (0.03f * rate);
            if (gain == to) return;
            for (int i = 0; i < frames; i++)
            {
                gain = to > gain ? Math.Min(to, gain + step) : Math.Max(to, gain - step);
                o[2 * i] *= gain; o[2 * i + 1] *= gain;
            }
        }

        // After the equalizer, so a test hears the bare speaker; before the limiter, so its look-ahead is part of the delay.
        void AddTest(float* o, int frames, double playAt)
        {
            TestSound t = Test;
            if (t != testing) { testing = t; testAt = 0; if (t != null) t.StartedAt = playAt; }
            if (t == null || testAt >= t.Sound.Written) return;
            double step = t.Sound.Rate / (double)rate;
            testSinc.Read(t.Sound, testAt, step, extra, frames);
            for (int i = 0; i < 2 * frames; i++) o[i] += extra[i];
            testAt += step * frames;
        }

        static void Clear(float* p, int frames) { for (int i = 0; i < 2 * frames; i++) p[i] = 0; }
        static double Clamp(double v, double most) { return v > most ? most : v < -most ? -most : v; }

        public void Dispose() { sinc.Dispose(); testSinc.Dispose(); Marshal.FreeHGlobal((IntPtr)extra); }
    }
}
