// RaveScreen's keys for RaveSpeakers, and how the speakers are set now, for the shortcut table. The wire is laid out in
// speakers\docs\ONE-APP.md; the other end of it is speakers\Remote.cs.
using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace RaveScreen
{
    // Look and Send may be called from different threads. Times are Environment.TickCount.
    // Nothing is allocated while nothing changes.
    public sealed class SpeakerKeys : IDisposable
    {
        public const string Block = "Local\\RaveSpeakers.State", Closed = "Speakers window is closed";
        public const int PlayStop = 1, Quieter = 2, Louder = 3, SyncSpeakers = 4, AutoEq = 5, Limiter = 6, BringUp = 7;
        const int Magic = 0x54534C52, Version = 1, Size = 512, LookMs = 1000;
        const uint MapRead = 4;

        public bool Open, Playing, Limited;   // Open = the speakers window is there, and the rest is its
        public int Ticked, Volume;

        readonly string block;
        readonly IntPtr window;
        readonly int message = RegisterWindowMessage("RaveSpeakers.Command");
        IntPtr handle, view;
        int looked;
        bool tried;
        string volume = "";

        // The other way round: the speakers window tells every window to have the microphone on (wParam 1) or off (2).
        public static readonly int MicOrder = RegisterWindowMessage("RaveScreen.Command");
        // True when that is not how it is, so ToggleMic is due.
        public static bool MicFlips(IntPtr order, bool on) { return order == (IntPtr)(on ? 2 : 1); }

        public SpeakerKeys() : this(Block, (IntPtr)0xFFFF) { }   // to every window: HWND_BROADCAST

        public SpeakerKeys(string block, IntPtr window) { this.block = block; this.window = window; }

        // The command a key stands for, the same keys as in the speakers window; 0 = not one of theirs.
        public static int Command(Keys k)
        {
            switch (k)
            {
                case Keys.P: return PlayStop;
                case Keys.OemMinus: case Keys.Subtract: return Quieter;
                case Keys.Oemplus: case Keys.Oemplus | Keys.Shift: case Keys.Add: return Louder;
                case Keys.N: return SyncSpeakers;
                case Keys.E: return AutoEq;
                case Keys.O: return Limiter;
                case Keys.W: return BringUp;
                default: return 0;
            }
        }

        // The "Now" column of the shortcut table: P, - and +, O.
        public string PlayNow { get { return !Open ? "" : Playing ? "playing" : "stopped"; } }
        public string VolumeNow { get { return Open ? volume : ""; } }
        public string LimiterNow { get { return !Open ? "" : Limited ? "on" : "off"; } }

        // Call it every frame.
        public void Look(int now) { lock (this) Read(now); }

        // False = nothing was sent, the speakers window is closed.
        public bool Send(int command, int now)
        {
            lock (this)
            {
                Read(now);
                if (!Open) return false;
                if (command == BringUp) AllowSetForegroundWindow(-1);   // or Windows may not give that window the keyboard
                return PostMessage(window, message, (IntPtr)command, IntPtr.Zero);
            }
        }

        void Read(int now)
        {
            // A new look once a second, letting go first: the block of a crashed window then goes, magic and all.
            if (!tried || unchecked((uint)(now - looked)) >= LookMs)
            {
                tried = true;
                looked = now;
                Unmap();
                handle = OpenFileMapping(MapRead, false, block);
                if (handle != IntPtr.Zero) view = MapViewOfFile(handle, MapRead, 0, 0, (IntPtr)Size);
            }
            if (view == IntPtr.Zero || Marshal.ReadInt32(view, 0) != Magic || Marshal.ReadInt32(view, 4) != Version)
            {
                Open = false;
                return;
            }
            Open = true;
            Playing = Marshal.ReadInt32(view, 8) != 0;
            Ticked = Marshal.ReadInt32(view, 12);
            Limited = Marshal.ReadInt32(view, 20) != 0;
            int percent = Marshal.ReadInt32(view, 16);
            if (percent != Volume || volume.Length == 0) { Volume = percent; volume = percent + "%"; }
        }

        void Unmap()
        {
            if (view != IntPtr.Zero) UnmapViewOfFile(view);
            if (handle != IntPtr.Zero) CloseHandle(handle);
            view = handle = IntPtr.Zero;
        }

        public void Dispose() { lock (this) Unmap(); }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr OpenFileMapping(uint access, bool inherit, string name);
        [DllImport("kernel32.dll")] static extern IntPtr MapViewOfFile(IntPtr mapping, uint access, uint offsetHigh, uint offsetLow, IntPtr bytes);
        [DllImport("kernel32.dll")] static extern bool UnmapViewOfFile(IntPtr view);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string name);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window, int message, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int process);
    }
}
