// The lights' side door: their keys arrive as a registered window message, and they read what to show from shared memory.
// The layout and the command numbers are in docs\ONE-APP.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;

namespace RaveSpeakers
{
    sealed class Remote : IDisposable
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string name);

        public const string MessageName = "RaveSpeakers.Command", BlockName = "Local\\RaveSpeakers.State";
        public const int PlayStop = 1, Quieter = 2, Louder = 3, SyncSpeakers = 4, AutoEq = 5, Limiter = 6, BringUp = 7, CloseNow = 8;
        public const int Magic = 0x54534C52, Version = 1, Size = 512;

        public readonly int Message = RegisterWindowMessage(MessageName);
        readonly MemoryMappedFile file;
        readonly MemoryMappedViewAccessor view;

        public Remote()
        {
            file = MemoryMappedFile.CreateOrOpen(BlockName, Size);
            view = file.CreateViewAccessor();
            view.Write(4, Version);
        }

        // Whether a window is there to take a command, shown or hidden.
        public static bool Listening
        {
            get
            {
                try
                {
                    using (MemoryMappedFile f = MemoryMappedFile.OpenExisting(BlockName, MemoryMappedFileRights.Read))
                    using (MemoryMappedViewAccessor v = f.CreateViewAccessor(0, 4, MemoryMappedFileAccess.Read)) return v.ReadInt32(0) == Magic;
                }
                catch (FileNotFoundException) { return false; }
            }
        }

        // One factor for all of them keeps their balance; the loudest stops at 100%.
        public static void Scale(Engine engine, bool louder)
        {
            List<Speaker> all = engine.Speakers;
            float top = Loudest(engine);
            float by = louder ? 1.1f : 1 / 1.1f;
            if (louder && top * by > 1) by = 1 / top;
            for (int i = 0; i < all.Count; i++)
            {
                Speaker s = all[i];
                if (!Ticked(engine, s) || !s.Connected) continue;
                // all silent: a factor would keep them silent for ever
                engine.SetVolume(s, louder && top <= 0 ? 0.05f : Math.Min(1, engine.GetVolume(s) * by));
            }
        }

        public static bool Ticked(Engine engine, Speaker s)
        {
            return s.On && s.Id != engine.SourceId;
        }

        public static float Loudest(Engine engine)
        {
            List<Speaker> all = engine.Speakers;
            float top = 0;
            for (int i = 0; i < all.Count; i++)
                if (Ticked(engine, all[i]) && all[i].Connected) top = Math.Max(top, engine.GetVolume(all[i]));
            return top;
        }

        // Playing, but every ticked speaker is away: the engine starts one as soon as it connects.
        public static bool Waiting(Engine engine)
        {
            List<Speaker> all = engine.Speakers;
            bool any = false;
            for (int i = 0; i < all.Count; i++)
            {
                if (!Ticked(engine, all[i])) continue;
                if (all[i].Connected) return false;
                any = true;
            }
            return any && engine.Playing;
        }

        // 1: every ticked speaker has its limiter on. 0: none has, or nothing is ticked. -1: some.
        public static int Limited(Engine engine)
        {
            List<Speaker> all = engine.Speakers;
            bool on = false, off = false;
            for (int i = 0; i < all.Count; i++)
            {
                if (!Ticked(engine, all[i])) continue;
                if (all[i].LimiterOn) on = true;
                else off = true;
            }
            return on && off ? -1 : on ? 1 : 0;
        }

        public void Write(Engine engine)
        {
            List<Speaker> all = engine.Speakers;
            int ticked = 0;
            for (int i = 0; i < all.Count; i++) if (Ticked(engine, all[i])) ticked++;
            view.Write(8, engine.Playing ? 1 : 0);
            view.Write(12, ticked);
            view.Write(16, (int)Math.Round(Loudest(engine) * 100));
            view.Write(20, Limited(engine) == 1 ? 1 : 0);
            view.Write(0, Magic);
        }

        public void Dispose()
        {
            if (!view.CanWrite) return;       // a form can be disposed twice
            view.Write(0, 0);      // the lights may keep the block open after this window has gone
            view.Dispose();
            file.Dispose();
        }
    }
}
