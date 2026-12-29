// The app's side of our equalizer inside Windows' sound engine (apo\CONTRACT.md): one small mapped file per output,
// made by the installer and never here. Missing, locked or damaged counts as not attached.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Threading;

namespace RaveSpeakers
{
    static class Inside
    {
        const int Size = 1024;
        const uint Magic = 0x51455352, Version = 1;
        const int TurnAt = 8, BeatAt = 12, OnAt = 16, RateAt = 20, LevelAt = 24, LimiterAt = 28, CeilingAt = 32, CountAt = 36, FiltersAt = 64;
        const int BlocksAt = 512, RunsAt = 516, StateAt = 524, ReductionAt = 528;       // written by the add-on
        const int BeatMs = 250;

        static readonly string common = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        public static string Folder = Path.Combine(common, Place.Name), OldFolder = Path.Combine(common, Place.OldLights);

        sealed class Held
        {
            public MemoryMappedViewAccessor View;
            public float[] Bands;
            public bool LimiterOn, Moved;
            public int MixRate, MovedAt;
            public uint Blocks;
        }

        static readonly object gate = new object();
        static readonly Dictionary<string, Held> used = new Dictionary<string, Held>();     // switched on, by file path
        static Timer beat;                                                                   // only while one is

        public static bool Attached(string outputId)
        {
            string path = PathOf(outputId);
            lock (gate) if (used.ContainsKey(path)) return true;      // Tick lets go of one that is gone
            using (MemoryMappedViewAccessor view = Open(path)) return view != null;
        }

        // Still in the folder from before the new name, where the app no longer reaches it.
        public static bool Old(string outputId) { return File.Exists(Path.Combine(OldFolder, Path.GetFileName(PathOf(outputId)))); }

        // mixRate counts until the add-on has said what rate it runs at. False: not attached, nothing written.
        public static bool Set(string outputId, float[] bandsDb, bool limiterOn, int mixRate)
        {
            lock (gate)
            {
                string path = PathOf(outputId);
                Held h;
                bool first = !used.TryGetValue(path, out h);
                if (first)
                {
                    MemoryMappedViewAccessor view = Open(path);
                    if (view == null) return false;
                    h = new Held { View = view, Blocks = view.ReadUInt32(BlocksAt) };
                    used.Add(path, h);
                    if (beat == null) beat = new Timer(Tick, null, BeatMs, BeatMs);
                }
                h.Bands = (float[])bandsDb.Clone();
                h.LimiterOn = limiterOn;
                h.MixRate = mixRate;
                Write(h);
                if (first) Beat(h);         // it starts only once it has seen a beat: now, not up to 250 ms into the music
                return true;
            }
        }

        public static void Off(string outputId)
        {
            lock (gate) SwitchOff(PathOf(outputId));
        }

        public static void OffAll()
        {
            lock (gate)
                foreach (string path in new List<string>(used.Keys)) SwitchOff(path);
        }

        // The add-on has handled sound within the last second and says it is working.
        public static bool Working(string outputId) { return Doing(outputId) != null; }

        // The curve it is doing there right now, or null. A new array for every change.
        public static float[] Doing(string outputId)
        {
            lock (gate)
            {
                Held h;
                if (!used.TryGetValue(PathOf(outputId), out h)) return null;
                Look(h);
                if (h.Moved && unchecked(Environment.TickCount - h.MovedAt) <= 1000 && h.View.ReadUInt32(StateAt) == 1) return h.Bands;
                Beat(h);                    // one just loaded takes the first beat it reads as its starting point: so until it answers
                return null;
            }
        }

        // 0 untouched or not attached, 1 working, 2 wrong rate, 3 refused values, 4 app is gone.
        public static int State(string outputId)
        {
            return Read(outputId, delegate(MemoryMappedViewAccessor view) { return (int)view.ReadUInt32(StateAt); });
        }

        public static float ReductionDb(string outputId)
        {
            float db = Read(outputId, delegate(MemoryMappedViewAccessor view) { return view.ReadSingle(ReductionAt); });
            return db > 0 && db < float.MaxValue ? db : 0;
        }

        // From the view already open, so a meter may ask often. 0 when not attached.
        static T Read<T>(string outputId, Func<MemoryMappedViewAccessor, T> get)
        {
            lock (gate)
            {
                string path = PathOf(outputId);
                Held h;
                if (used.TryGetValue(path, out h)) return get(h.View);
                using (MemoryMappedViewAccessor view = Open(path)) return view == null ? default(T) : get(view);
            }
        }

        // "" for an id with no GUID at its end.
        static string PathOf(string outputId)
        {
            Guid guid;
            if (outputId == null || !Guid.TryParse(outputId.Substring(outputId.LastIndexOf('.') + 1), out guid)) return "";
            return Path.Combine(Folder, "eq-" + guid.ToString("B") + ".bin");
        }

        // Null unless the file is there, writable, long enough and ours. The view alone keeps the mapping: no handle stays open.
        static MemoryMappedViewAccessor Open(string path)
        {
            if (!File.Exists(path)) return null;
            try
            {
                using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (stream.Length != Size) return null;      // the add-on refuses any other size too
                    using (MemoryMappedFile map = MemoryMappedFile.CreateFromFile(stream, null, 0, MemoryMappedFileAccess.ReadWrite,
                        null, HandleInheritability.None, true))
                    {
                        MemoryMappedViewAccessor view = map.CreateViewAccessor(0, Size);
                        if (Ours(view)) return view;
                        view.Dispose();
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return null;
        }

        static bool Ours(MemoryMappedViewAccessor view)
        {
            return view.ReadUInt32(0) == Magic && view.ReadUInt32(4) == Version;
        }

        // The add-on's rate, if it has reported a believable one.
        static int RateFor(Held h)
        {
            uint runs = h.View.ReadUInt32(RunsAt);
            return runs >= 8000 && runs <= 768000 ? (int)runs : h.MixRate;
        }

        static void Write(Held h)
        {
            int rate = RateFor(h);
            double[] filters = Equalizer.Filters(h.Bands, rate);        // worked out first, so the turn is odd only briefly
            MemoryMappedViewAccessor view = h.View;
            Change(view, delegate
            {
                view.Write(OnAt, 1u);
                view.Write(RateAt, (uint)rate);
                view.Write(LevelAt, 1f);
                view.Write(LimiterAt, h.LimiterOn ? 1u : 0u);
                view.Write(CeilingAt, (float)Math.Pow(10, Limiter.CeilingDb / 20.0));
                view.Write(CountAt, (uint)(filters.Length / 5));
                view.WriteArray(FiltersAt, filters, 0, filters.Length);
            });
        }

        // The turn is odd while writing. "| 1" also recovers from an app that died half way.
        static void Change(MemoryMappedViewAccessor view, Action write)
        {
            uint turn = view.ReadUInt32(TurnAt) | 1;
            view.Write(TurnAt, turn);
            Thread.MemoryBarrier();
            write();
            Thread.MemoryBarrier();
            view.Write(TurnAt, unchecked(turn + 1));
        }

        static void SwitchOff(string path)
        {
            Held h;
            bool held = used.TryGetValue(path, out h);
            MemoryMappedViewAccessor view = held ? h.View : Open(path);
            if (view == null) return;
            Change(view, delegate { view.Write(OnAt, 0u); });
            view.Dispose();
            if (held) Forget(path);
        }

        static void Forget(string path)
        {
            used.Remove(path);
            if (used.Count > 0 || beat == null) return;
            beat.Dispose();
            beat = null;
        }

        static void Beat(Held h) { h.View.Write(BeatAt, unchecked(h.View.ReadUInt32(BeatAt) + 1)); }

        static void Look(Held h)
        {
            uint blocks = h.View.ReadUInt32(BlocksAt);
            if (blocks == h.Blocks) return;
            h.Blocks = blocks;
            h.MovedAt = Environment.TickCount;
            h.Moved = true;
        }

        static void Tick(object unused)
        {
            lock (gate)
                foreach (string path in new List<string>(used.Keys))
                {
                    Held h = used[path];
                    // Detached or damaged while in use. Windows may still have it loaded, and it would go on for 3 s.
                    if (!File.Exists(path) || !Ours(h.View)) { SwitchOff(path); continue; }
                    Beat(h);
                    if (h.View.ReadUInt32(RateAt) != (uint)RateFor(h)) Write(h);
                    Look(h);
                }
        }
    }
}
