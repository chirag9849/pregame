// RaveScreen's end of the link with RaveSpeakers: its clean sound before any delay, and how much later the room hears it.
// The block of shared memory is laid out at the top of RaveSpeakers' RaveLink.cs. AudioCapture's part of the link is below.
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace RaveScreen
{
    // Used from one thread only. Nothing is allocated after it is made, and a missing or odd block is just "no link".
    public sealed class SpeakerLink : IDisposable
    {
        const string Block = "Local\\RaveSpeakers.Link";
        const int Magic = 0x4B4E4C52, Version = 1, MaxRing = 96000, Head = 64;
        const uint MapRead = 4;

        public readonly float[] Samples = new float[4800];   // [0..Count) are the new ones after a Read that returned true
        public int Count, Rate;
        public float DelayMs;                                // from the newest sample to the moment the room hears it
        readonly float[] one = new float[1];
        IntPtr handle, view;
        long read, tried;
        bool on;

        // The lights' wait: the room's delay less the lead the lights need.
        public static int LightsWait(float roomMs, int lead) { return Math.Max(0, Math.Min(800, (int)Math.Round(roomMs) - lead)); }

        // The lead to save when the arrow keys move the wait by `step` ms. It changes only if the wait does, so no lead piles up unseen.
        public static int LeadAfter(float roomMs, int lead, int step)
        {
            int wait = LightsWait(roomMs, lead);
            int moved = Math.Max(-200, Math.Min(400, (int)Math.Round(roomMs) - Math.Max(0, Math.Min(800, wait + step))));
            return LightsWait(roomMs, moved) == wait ? lead : moved;
        }

        // False = no link. True = linked, with Count new mono samples (0 on the first read).
        public bool Read()
        {
            Count = 0;
            if (view == IntPtr.Zero && !Open()) return false;
            long written = Marshal.ReadInt64(view, 24);
            Thread.MemoryBarrier();   // the writer stores the samples before `written`, so they are there to copy
            int rate = Marshal.ReadInt32(view, 8), ring = Marshal.ReadInt32(view, 12);
            Marshal.Copy(IntPtr.Add(view, 20), one, 0, 1);
            if (Marshal.ReadInt32(view, 0) != Magic || Marshal.ReadInt32(view, 4) != Version || Marshal.ReadInt32(view, 16) != 1
                || Stopwatch.GetTimestamp() - Marshal.ReadInt64(view, 32) > Stopwatch.Frequency / 2
                || written < 0 || rate < 8000 || rate > 384000 || ring < 1 || ring > MaxRing || !(one[0] >= 0 && one[0] < 10000)) return on = false;
            if (!on || written < read || written - read > ring / 2) read = written;   // start, or start again, at the newest sound
            on = true; Rate = rate; DelayMs = one[0];
            Count = (int)Math.Min(written - read, Samples.Length);
            int at = (int)(read % ring), first = Math.Min(Count, ring - at);
            Marshal.Copy(IntPtr.Add(view, Head + at * 4), Samples, 0, first);
            if (Count > first) Marshal.Copy(IntPtr.Add(view, Head), Samples, first, Count - first);
            read += Count;
            return true;
        }

        // Nobody is listening for now: the next Read starts at the newest sample.
        public void Drop() { on = false; }

        // Tried about once a second while RaveSpeakers is not there.
        bool Open()
        {
            long now = Stopwatch.GetTimestamp();
            if (tried != 0 && now - tried < Stopwatch.Frequency) return false;
            tried = now;
            handle = OpenFileMapping(MapRead, false, Block);
            if (handle == IntPtr.Zero) return false;
            view = MapViewOfFile(handle, MapRead, 0, 0, (IntPtr)(Head + MaxRing * 4));   // fails here, not later, on a smaller block
            if (view == IntPtr.Zero) Dispose();
            return view != IntPtr.Zero;
        }

        public void Dispose()
        {
            if (view != IntPtr.Zero) UnmapViewOfFile(view);
            if (handle != IntPtr.Zero) CloseHandle(handle);
            view = handle = IntPtr.Zero; on = false;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr OpenFileMapping(uint access, bool inherit, string name);
        [DllImport("kernel32.dll")] static extern IntPtr MapViewOfFile(IntPtr mapping, uint access, uint offsetHigh, uint offsetLow, IntPtr bytes);
        [DllImport("kernel32.dll")] static extern bool UnmapViewOfFile(IntPtr view);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    }

    // While RaveSpeakers plays, its sound is listened to and no device is opened. A source picked by hand wins.
    public sealed partial class AudioCapture
    {
        public volatile bool Linked;           // what we hear comes from RaveSpeakers
        public volatile float LinkDelayMs;     // and the room hears it this much later
        readonly SpeakerLink link = new SpeakerLink();

        bool LinkLive(Run r)
        {
            if (r.WantedId == null) return link.Read();
            link.Drop();
            return false;
        }

        // Listens to the link for as long as it is alive.
        void Follow(Run r)
        {
            while (!r.Stop && LinkLive(r))
            {
                if (_run == r)
                {
                    LinkDelayMs = link.DelayMs;
                    if (!Linked) { CurrentName = RaveSpeakers.Ui.App + " speakers"; Room = Raw = false; LastError = ""; Running = true; Linked = true; }
                }
                if (link.Count > 0) Deliver(r, link.Samples, link.Count, link.Rate);
                r.Wake.WaitOne(PollMs);
            }
            if (_run == r && Linked) { CurrentName = ""; Linked = false; }
        }
    }
}
