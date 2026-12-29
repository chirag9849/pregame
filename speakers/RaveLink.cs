// Gives RaveScreen the clean sound before it is delayed, and how much later the room hears it.
// One block of shared memory, so there is no port, no file and nothing to set up. RaveScreen's side is SpeakerLink.cs.
//
//   0 int   magic 0x4B4E4C52      16 int   playing (1 or 0)
//   4 int   version 1             20 float delayMs: from the newest sample in the ring to the moment the room hears it
//   8 int   sample rate           24 long  written: frames written since the start, stored after the samples
//  12 int   ring length, frames   32 long  beat: Stopwatch.GetTimestamp() of the last write (the same clock in every program)
//  64 float mono samples, ring length long; frame n sits at n % ring length
//
// The reader trusts it only while playing is 1 and beat is less than half a second old.
using System;
using System.Diagnostics;
using System.IO.MemoryMappedFiles;
using System.Threading;

namespace RaveSpeakers
{
    unsafe sealed class RaveLink : IDisposable
    {
        public const string Name = "Local\\RaveSpeakers.Link";
        public const int Magic = 0x4B4E4C52, Version = 1, Ring = 96000, Head = 64;

        readonly MemoryMappedFile file;
        readonly MemoryMappedViewAccessor view;
        readonly byte* p;
        long written;

        public RaveLink(int rate)
        {
            file = MemoryMappedFile.CreateOrOpen(Name, Head + Ring * 4);
            view = file.CreateViewAccessor();
            view.SafeMemoryMappedViewHandle.AcquirePointer(ref p);
            *(int*)(p + 16) = 0;
            written = *(long*)(p + 24);      // carry on where an earlier run stopped, so a reader never sees time go back
            *(int*)(p + 4) = Version; *(int*)(p + 8) = rate; *(int*)(p + 12) = Ring;
            Thread.MemoryBarrier();
            *(int*)p = Magic;
        }

        // Capture thread.
        public void Write(float* stereo, int frames, double delayMs)
        {
            float* ring = (float*)(p + Head);
            for (int i = 0; i < frames; i++) ring[(written + i) % Ring] = (stereo[2 * i] + stereo[2 * i + 1]) * 0.5f;
            written += frames;
            *(float*)(p + 20) = (float)delayMs;
            Thread.MemoryBarrier();
            *(long*)(p + 24) = written;
            *(long*)(p + 32) = Stopwatch.GetTimestamp();
            *(int*)(p + 16) = 1;
        }

        public void Quiet() { *(int*)(p + 16) = 0; }

        public void Dispose()
        {
            Quiet();
            view.SafeMemoryMappedViewHandle.ReleasePointer();
            view.Dispose(); file.Dispose();
        }
    }
}
