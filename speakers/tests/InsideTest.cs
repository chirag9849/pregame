// The app's side of the equalizer inside Windows, on settings files in a temp folder. The test plays the add-on with
// plain offsets from apo\CONTRACT.md, none of the class's own. No sound, nothing outside the temp folder.
// test.bat InsideTest Inside.cs Equalizer.cs Limiter.cs Brand.cs
using System;
using System.Diagnostics;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Reflection;
using System.Threading;

namespace RaveSpeakers
{
    static class InsideTest
    {
        sealed class Addon
        {
            public readonly string Id, File;
            public readonly MemoryMappedViewAccessor V;

            public Addon(Guid guid)
            {
                Id = "{0.0.0.00000000}." + guid.ToString("B").ToUpperInvariant();
                File = Path.Combine(folder, "eq-" + guid.ToString("B") + ".bin");
                System.IO.File.WriteAllBytes(File, Fresh(1024, 0x51455352, 1));
                using (FileStream s = new FileStream(File, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete))
                using (MemoryMappedFile map = MemoryMappedFile.CreateFromFile(s, null, 0, MemoryMappedFileAccess.ReadWrite, null, HandleInheritability.None, true))
                    V = map.CreateViewAccessor(0, 1024);
            }

            public uint U(int at) { return V.ReadUInt32(at); }
            public float F(int at) { return V.ReadSingle(at); }
            public byte[] Bytes(int at, int count) { byte[] b = new byte[count]; V.ReadArray(at, b, 0, count); return b; }
        }

        static string folder;
        static int bad;
        static readonly float[] Mixed = { 6, -3, 12, 0, -12, 4, 4, -8, 2, 9 }, Other = { -2, 5, 0, 7, 1, -9, 3, 3, -4, -6 };

        static void Check(bool ok, string what) { Console.WriteLine((ok ? "ok    " : "FAIL  ") + what); if (!ok) bad++; }

        static byte[] Fresh(int length, uint magic, uint version)
        {
            byte[] b = new byte[length];
            if (length >= 8) { BitConverter.GetBytes(magic).CopyTo(b, 0); BitConverter.GetBytes(version).CopyTo(b, 4); }
            return b;
        }

        static bool Until(Func<bool> done, int ms)
        {
            for (Stopwatch w = Stopwatch.StartNew(); w.ElapsedMilliseconds < ms; Thread.Sleep(10))
                if (done()) return true;
            return done();
        }

        static bool Zero(byte[] b) { foreach (byte x in b) if (x != 0) return false; return true; }

        static bool Same(byte[] a, byte[] b)
        {
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        static bool Beating() { return typeof(Inside).GetField("beat", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null) != null; }

        // Runs the written numbers as the add-on would (a click in) and reads the level of what comes out: the largest
        // distance in dB from what Equalizer.ResponseDb promises.
        static double Far(Addon a, float[] bands, int rate)
        {
            int n = (int)a.U(36);
            double[] f = new double[n * 5], s = new double[1 << 16];
            a.V.ReadArray(64, f, 0, f.Length);
            s[0] = 1;
            for (int j = 0; j < f.Length; j += 5)
            {
                double x1 = 0, x2 = 0, y1 = 0, y2 = 0;
                for (int i = 0; i < s.Length; i++)
                {
                    double x = s[i], y = f[j] * x + f[j + 1] * x1 + f[j + 2] * x2 - f[j + 3] * y1 - f[j + 4] * y2;
                    x2 = x1; x1 = x; y2 = y1; y1 = y; s[i] = y;
                }
            }
            double worst = 0;
            for (double hz = 20; hz < 0.49 * rate; hz *= 1.4)
            {
                double w = 2 * Math.PI * hz / rate, re = 0, im = 0;
                for (int i = 0; i < s.Length; i++) { re += s[i] * Math.Cos(w * i); im -= s[i] * Math.Sin(w * i); }
                worst = Math.Max(worst, Math.Abs(10 * Math.Log10(re * re + im * im) - Equalizer.ResponseDb(bands, rate, hz)));
            }
            return worst;
        }

        static int Handles()
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            using (Process p = Process.GetCurrentProcess()) return p.HandleCount;
        }

        static int Main()
        {
            Stopwatch all = Stopwatch.StartNew();
            folder = Path.Combine(Path.GetTempPath(), "RaveInsideTest-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            Inside.Folder = folder;

            Inside.OldFolder = Path.Combine(folder, "old");
            Directory.CreateDirectory(Inside.OldFolder);
            string aged = "{0.0.0.00000000}." + Guid.NewGuid().ToString("B").ToUpperInvariant();
            File.WriteAllText(Path.Combine(Inside.OldFolder, "eq-" + aged.Substring(17).ToLowerInvariant() + ".bin"), "");
            Check(Inside.Old(aged) && !Inside.Attached(aged) && !Inside.Old("x") && !Inside.Old(null), "in the folder from before the new name: old, not attached");
            Directory.Delete(Inside.OldFolder, true);

            // Nothing there.
            string none = "{0.0.0.00000000}." + Guid.NewGuid().ToString("B");
            foreach (string id in new string[] { none, null, "", "x", "..\\..\\x", "{0.0.0.00000000}.{nonsense}" })
            {
                Inside.Off(id);
                Check(!Inside.Attached(id) && !Inside.Set(id, Mixed, true, 48000) && !Inside.Working(id) && Inside.State(id) == 0
                    && Inside.ReductionDb(id) == 0, "not attached: " + (id ?? "null"));
            }
            Inside.OffAll();
            Check(!Beating() && Directory.GetFiles(folder).Length == 0, "nothing attached: nothing runs, no file made");

            // Damaged.
            Guid guid = Guid.NewGuid();
            string broken = "{0.0.0.00000000}." + guid.ToString("B"), file = Path.Combine(folder, "eq-" + guid.ToString("B") + ".bin");
            byte[][] wrong = { new byte[0], Fresh(1023, 0x51455352, 1), Fresh(1024, 0x51455351, 1), Fresh(1024, 0x51455352, 2) };
            string[] names = { "empty", "too short", "wrong magic", "wrong version" };
            for (int i = 0; i < wrong.Length; i++)
            {
                File.WriteAllBytes(file, wrong[i]);
                Inside.Off(broken);
                Check(!Inside.Attached(broken) && !Inside.Set(broken, Mixed, true, 48000) && Inside.State(broken) == 0
                    && Same(File.ReadAllBytes(file), wrong[i]) && new FileInfo(file).Length == wrong[i].Length, names[i] + ": not attached, left as it is");
            }
            File.WriteAllBytes(file, Fresh(1024, 0x51455352, 1));
            using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Inside.Off(broken);
                Check(!Inside.Attached(broken) && !Inside.Set(broken, Mixed, true, 48000), "locked: not attached");
            }
            File.SetAttributes(file, FileAttributes.ReadOnly);
            Check(!Inside.Attached(broken) && !Inside.Set(broken, Mixed, true, 48000), "read only: not attached");
            File.SetAttributes(file, FileAttributes.Normal);
            Check(!Beating(), "still nothing runs");

            // Right bytes at the right places.
            Addon a = new Addon(Guid.NewGuid()), b = new Addon(Guid.NewGuid());
            Check(Inside.Attached(a.Id) && Inside.Attached(a.Id.ToLowerInvariant()), "attached, id in either case");
            Check(Inside.Set(a.Id, Mixed, true, 48000) && Beating() && a.U(12) == 1, "set: taken, the first beat at once");
            Check(a.U(0) == 0x51455352 && a.U(4) == 1, "magic and version untouched");
            Check(a.U(8) == 2, "turn even");
            Check(a.U(16) == 1 && a.U(20) == 48000 && a.F(24) == 1f && a.U(28) == 1, "on, rate, level, limiter");
            Check(Math.Abs(a.F(32) - 0.891251f) < 1e-6, "ceiling is -1 dB: " + a.F(32));
            Check(a.U(36) == 10, "ten filters");
            Check(Zero(a.Bytes(40, 24)) && Zero(a.Bytes(464, 560)), "nothing written elsewhere");
            a.V.Write(8, 7u);
            Inside.Set(a.Id, Mixed, false, 48000);
            Check(a.U(8) == 8 && a.F(24) == 1f && a.U(28) == 0, "half written by a dead app: put right; limiter off");

            foreach (int rate in new int[] { 32000, 44100, 48000, 96000 })
            {
                double worst = 0;
                foreach (float[] bands in new float[][] { Mixed, Other })
                {
                    Inside.Set(a.Id, bands, true, rate);
                    worst = Math.Max(worst, Far(a, bands, rate));
                }
                Check(worst < 0.01 && a.U(20) == rate, rate + " Hz, " + a.U(36) + " filters: written numbers match the curve within " + worst.ToString("0.000000") + " dB");
            }

            // Never half a set.
            Inside.Set(a.Id, Other, false, 48000);
            byte[] second = a.Bytes(16, 448);
            Inside.Set(a.Id, Mixed, true, 48000);
            byte[] first = a.Bytes(16, 448);
            bool stop = false;
            int seen = 0, odd = 0, torn = 0;
            Thread reader = new Thread(delegate()
            {
                while (!Volatile.Read(ref stop))
                {
                    uint before = a.U(8);
                    if ((before & 1) != 0) { odd++; continue; }
                    Thread.MemoryBarrier();
                    byte[] copy = a.Bytes(16, 448);
                    Thread.MemoryBarrier();
                    if (a.U(8) != before) continue;
                    seen++;
                    if (!Same(copy, first) && !Same(copy, second)) torn++;
                }
            });
            reader.Start();
            int writes = 0;
            for (Stopwatch w = Stopwatch.StartNew(); w.ElapsedMilliseconds < 1500; writes += 2)
            {
                Inside.Set(a.Id, Other, false, 48000);
                Inside.Set(a.Id, Mixed, true, 48000);
            }
            Volatile.Write(ref stop, true);
            reader.Join();
            Check(torn == 0 && seen > 100 && (a.U(8) & 1) == 0, writes + " writes, " + seen + " sets read, " + odd + " times caught writing, " + torn + " half written");

            // Beat, two outputs.
            b.V.Write(516, 96000u);
            Inside.Set(b.Id, Other, false, 48000);
            Check(b.U(20) == 96000 && Far(b, Other, 96000) < 0.01, "add-on already reports a rate: used at once");
            Check(a.U(20) == 48000 && a.U(28) == 1 && b.U(28) == 0, "two outputs, each its own settings");
            uint beatA = a.U(12), beatB = b.U(12), turn = a.U(8);
            Thread.Sleep(2000);
            uint da = a.U(12) - beatA, db = b.U(12) - beatB;
            Check(da >= 7 && da <= 9 && db >= 7 && db <= 9, "beats in 2 s: " + da + " and " + db);
            Check(a.U(8) == turn, "the beat alone does not rewrite the filters");

            // Working, state, reduction.
            a.V.Write(524, 1u);
            uint asked = a.U(12);
            Check(!Inside.Working(a.Id) && a.U(12) != asked, "state 1 but no blocks yet: not working, and another beat at once");
            Check(Until(delegate { a.V.Write(512, a.U(512) + 1); return Inside.Working(a.Id); }, 800), "blocks move and state 1: working");
            Check(!Inside.Working(b.Id) && Inside.Doing(b.Id) == null, "the other one is not");
            float[] doing = Inside.Doing(a.Id);
            Check(string.Join(" ", doing) == string.Join(" ", Mixed) && Inside.Doing(a.Id) == doing, "the curve it does, the same array until the next change");
            Thread.Sleep(1400);
            Check(!Inside.Working(a.Id), "no block for 1.4 s: not working");
            a.V.Write(524, 2u);
            a.V.Write(512, a.U(512) + 1);
            Check(!Inside.Working(a.Id) && Inside.State(a.Id) == 2, "blocks move, state 2: not working, state given");
            a.V.Write(528, 3.5f);
            Check(Inside.ReductionDb(a.Id) == 3.5f, "reduction read");
            a.V.Write(528, float.NaN);
            Check(Inside.ReductionDb(a.Id) == 0, "reduction that is no number: 0");

            // Rate changes with nothing done by the caller.
            foreach (uint runs in new uint[] { 44100, 96000, 5, 192000, 0 })
            {
                uint want = runs < 8000 ? 48000 : runs, before = a.U(8);
                bool same = a.U(20) == want;
                a.V.Write(516, runs);
                if (same) Thread.Sleep(600);
                bool done = Until(delegate { return a.U(20) == want && (a.U(8) & 1) == 0; }, 700);
                Check(done && (same || a.U(8) != before) && Far(a, Mixed, (int)want) < 0.01 && b.U(20) == 96000,
                    "add-on reports " + runs + ": filters for " + want);
            }

            // Off.
            Inside.Off(a.Id);
            beatA = a.U(12); beatB = b.U(12);
            Thread.Sleep(600);
            Check(a.U(16) == 0 && (a.U(8) & 1) == 0 && a.U(12) == beatA && b.U(16) == 1 && b.U(12) != beatB, "off: one off and quiet, the other goes on");
            Inside.Set(a.Id, Mixed, true, 48000);
            Inside.OffAll();
            beatA = a.U(12); beatB = b.U(12);
            Thread.Sleep(600);
            Check(a.U(16) == 0 && b.U(16) == 0 && a.U(12) == beatA && b.U(12) == beatB && !Beating(), "off for all: nothing runs");
            a.V.Write(16, 1u);
            Inside.Off(a.Id);
            Check(a.U(16) == 0, "left on by an earlier run: off reaches it");

            // Damaged or removed while in use.
            Inside.Set(a.Id, Mixed, true, 48000);
            a.V.Write(0, 0u);
            Check(Until(delegate { return !Beating(); }, 700) && !Inside.Attached(a.Id) && a.U(16) == 0, "magic lost while in use: switched off and let go");
            a.V.Write(0, 0x51455352u);
            Addon c = new Addon(Guid.NewGuid());                  // Windows has it loaded, also without its file
            string gone = c.Id, goneFile = c.File;
            Inside.Set(gone, Mixed, true, 48000);
            string refused = "";
            try { File.Delete(goneFile); }
            catch (Exception e) { refused = e.GetType().Name; }
            if (refused == "")
                Check(Until(delegate { return !Beating(); }, 700) && !File.Exists(goneFile) && !Inside.Attached(gone) && c.U(16) == 0, "file removed while in use: switched off and let go, not made again");
            else
            {
                Console.WriteLine("note  Windows does not let a file in use be deleted (" + refused + "): off first");
                Inside.Off(gone);
                File.Delete(goneFile);
                Check(!Inside.Attached(gone), "removed after off: not attached, not made again");
            }
            c.V.Dispose();

            // Nothing piles up. Each round opens and closes a file in every way there is, a refused one too.
            File.WriteAllBytes(file, wrong[2]);
            Action round = delegate
            {
                Inside.Set(a.Id, Mixed, true, 48000);
                Inside.Attached(a.Id); Inside.Working(a.Id); Inside.State(a.Id); Inside.ReductionDb(b.Id);
                Inside.OffAll();
                Inside.Set(broken, Mixed, true, 48000);
            };
            for (int i = 0; i < 20; i++) round();
            int start = Handles();
            for (int i = 0; i < 1000; i++) round();
            int grown = Handles() - start;
            Check(grown < 20, "1,000 rounds, handles grown by " + grown);

            a.V.Dispose();
            b.V.Dispose();
            foreach (string f in new string[] { file, a.File, b.File }) File.Delete(f);
            Directory.Delete(folder);
            Check(all.Elapsed.TotalSeconds < 20, "took " + all.Elapsed.TotalSeconds.ToString("0.0") + " s");
            Console.WriteLine(bad + " failed");
            return bad;
        }
    }
}
