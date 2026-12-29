// The captured sound, kept for a couple of seconds, with the moment each frame arrived.
// One writer (the capture thread), any number of readers, no locks.
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace RaveSpeakers
{
    static class Clock
    {
        // Seconds on the counter that Windows audio also stamps its positions with.
        public static double Now() { return Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency; }
    }

    unsafe sealed class Ring : IDisposable
    {
        public const int Size = 1 << 17, Mask = Size - 1;
        public const double IdleGap = 0.02;
        const int Spare = 64;             // the first frames again after the end, so a filter can read straight through

        // Nothing plays on the PC, so no packets come. Silence is filled in instead, IdleGap seconds behind the clock, which
        // leaves room for the first real packet.
        public volatile bool Idle;

        public readonly int Rate;
        public readonly float* Data;      // interleaved stereo
        long written;
        float lastL, lastR;
        double zero;                      // when frame 0 arrived
        double lateSince, least;          // since when every packet has been late, and by how much at least

        public Ring(int rate)
        {
            Rate = rate;
            int bytes = (Size + Spare) * 8;
            Data = (float*)Marshal.AllocHGlobal(bytes);
            for (int i = 0; i < bytes / 4; i++) Data[i] = 0;
        }

        public long Written { get { return Volatile.Read(ref written); } }

        // When frame n arrived, evened out over time.
        public double TimeOf(double n) { return Volatile.Read(ref zero) + n / Rate; }
        public double FrameAt(double time) { return (time - Volatile.Read(ref zero)) * Rate; }

        // null = silence, after the last sound has died away: a sudden stop is a click.
        public void Write(float* stereo, int frames)
        {
            long at = written;
            for (int i = 0; i < frames; i++)
            {
                int k = (int)((at + i) & Mask);
                float l = stereo == null ? Less(lastL) : stereo[2 * i], r = stereo == null ? Less(lastR) : stereo[2 * i + 1];
                lastL = l; lastR = r;
                Data[2 * k] = l; Data[2 * k + 1] = r;
                if (k < Spare) { Data[2 * (k + Size)] = l; Data[2 * (k + Size) + 1] = r; }
            }
            Volatile.Write(ref written, at + frames);
        }

        static float Less(float v) { return Math.Abs(v) > 1e-6f ? v * 0.98f : 0; }

        public void StartAt(double now) { Volatile.Write(ref zero, now - (double)written / Rate); }

        // Called after each packet. A thread can wake late but never early, so an early arrival counts for much more. But not one packet
        // in time for 0.2 s: then Windows lost a block, as when an output returns. All at once then, and the players blend over it.
        public void Stamp(double now)
        {
            double off = now - TimeOf(written);
            if (off < 0.005) lateSince = 0;
            else if (lateSince == 0) { lateSince = now; least = off; }
            else least = Math.Min(least, off);
            bool lost = lateSince != 0 && now > lateSince + 0.2;
            if (lost) { off = least; lateSince = 0; }
            Volatile.Write(ref zero, zero + off * (lost ? 1 : off < 0 ? 0.2 : 0.002));
        }

        public void Dispose() { Marshal.FreeHGlobal((IntPtr)Data); }
    }
}
