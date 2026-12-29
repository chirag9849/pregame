// Stereo-linked look-ahead peak limiter, so that EQ boosts and sudden loud songs cannot blast a speaker.
// Needed gain -> sliding minimum over the look-ahead -> release -> moving average over the same window.
// Every averaged value already allows for the sample leaving the delay line, so the ceiling is never passed.
using System;

namespace RaveSpeakers
{
    sealed class Limiter
    {
        public const float CeilingDb = -1f;                    // full scale minus 1 dB
        public volatile bool On = true;                        // switched live from the window thread
        public readonly int DelayFrames;                       // look-ahead, the same whether On or off
        public volatile float ReductionDb;                     // strongest reduction since the meter last set it to 0
        internal int ClampHits;                                // for the test: times the hard clamp changed a sample

        static readonly float Ceiling = (float)Math.Pow(10, CeilingDb / 20.0);
        static readonly float Aim = Ceiling * 0.9999f;         // a hair under, so float rounding cannot reach the clamp

        // Release: hold, so the gain does not ride each half wave of a bass note (crackle); then a quick return so a
        // single kick does not pump; and a slow second stage that builds up only when the music stays too loud,
        // so it settles at a steady level instead of swinging on every beat.
        const double HoldSec = 0.020, FastSec = 0.080, SlowDownSec = 0.400, SlowUpSec = 0.800, GlideSec = 0.010;

        readonly float[] delay;                                // interleaved stereo, DelayFrames long
        readonly float[] box;                                  // last DelayFrames + 1 released gains
        readonly float[] minGain;                              // sliding minimum: rising gains and when they arrived
        readonly int[] minAt;
        readonly int window, mask, holdFrames;
        readonly double fast, slowDown, slowUp;
        readonly float glide;
        int delayPos, boxPos, head, tail, clock, hold;
        double sum, env, slow;
        float mix;                                             // 0 = off, 1 = on

        public Limiter(int sampleRate)
        {
            DelayFrames = (int)Math.Round(sampleRate * 0.0015);
            window = DelayFrames + 1;
            int size = 1;
            while (size <= window) size *= 2;
            mask = size - 1;
            delay = new float[DelayFrames * 2];
            box = new float[window];
            minGain = new float[size];
            minAt = new int[size];
            holdFrames = (int)(sampleRate * HoldSec);
            fast = 1 - Math.Exp(-1 / (sampleRate * FastSec));
            slowDown = 1 - Math.Exp(-1 / (sampleRate * SlowDownSec));
            slowUp = 1 - Math.Exp(-1 / (sampleRate * SlowUpSec));
            glide = (float)(1 / (sampleRate * GlideSec));
            Reset();
        }

        // Only while the stream is stopped.
        public void Reset()
        {
            Array.Clear(delay, 0, delay.Length);
            for (int i = 0; i < box.Length; i++) box[i] = 1f;
            sum = window;
            env = slow = 1;
            delayPos = boxPos = head = tail = clock = hold = 0;
            mix = On ? 1f : 0f;
            ReductionDb = 0f;
        }

        public unsafe void Process(float* stereo, int frames)
        {
            float target = On ? 1f : 0f;
            float lowest = 1f;
            for (int i = 0; i < frames; i++)
            {
                float l = Clean(stereo[2 * i]), r = Clean(stereo[2 * i + 1]);
                float peak = Math.Max(Math.Abs(l), Math.Abs(r));
                float need = peak > Aim ? Aim / peak : 1f;

                // Lowest needed gain of the last `window` frames (clock may wrap, differences stay right).
                while (tail != head && minGain[(tail - 1) & mask] >= need) tail--;
                minGain[tail & mask] = need;
                minAt[tail & mask] = clock;
                tail++;
                if (unchecked(clock - minAt[head & mask]) >= window) head++;
                clock++;
                double least = minGain[head & mask];

                if (least <= env) { env = least; hold = holdFrames; }
                else if (hold > 0) hold--;
                else
                {
                    env += (1 - env) * fast;
                    if (env > 0.9999) env = 1;
                    if (env > least) env = least;
                }
                slow += (env - slow) * (env < slow ? slowDown : slowUp);
                if (slow > 0.9999) slow = 1;

                // Stored as float so the running sum in double stays exact and can never drift.
                float released = (float)Math.Min(env, slow);
                sum += (double)released - box[boxPos];
                box[boxPos] = released;
                if (++boxPos == window) boxPos = 0;
                float g = (float)(sum / window);

                if (mix < target) mix = Math.Min(target, mix + glide);
                else if (mix > target) mix = Math.Max(target, mix - glide);
                float gain = mix >= 1f ? g : 1f - mix * (1f - g);
                float limit = 1f - mix * (1f - Ceiling);
                if (gain < lowest) lowest = gain;

                float outL = delay[delayPos] * gain, outR = delay[delayPos + 1] * gain;
                delay[delayPos] = l;
                delay[delayPos + 1] = r;
                delayPos += 2;
                if (delayPos == delay.Length) delayPos = 0;

                if (outL > limit) { outL = limit; ClampHits++; }
                else if (outL < -limit) { outL = -limit; ClampHits++; }
                if (outR > limit) { outR = limit; ClampHits++; }
                else if (outR < -limit) { outR = -limit; ClampHits++; }
                stereo[2 * i] = outL;
                stereo[2 * i + 1] = outR;
            }
            if (lowest < 1f)
            {
                float db = (float)(-20 * Math.Log10(lowest));
                if (db > ReductionDb) ReductionDb = db;
            }
        }

        // NaN and infinity become 0, so do near-zero values (denormals are slow); absurd levels are capped.
        static float Clean(float v)
        {
            if (v > 1e-20f || v < -1e-20f)
            {
                if (v >= -float.MaxValue && v <= float.MaxValue) return v > 1000f ? 1000f : v < -1000f ? -1000f : v;
            }
            return 0f;
        }
    }
}
