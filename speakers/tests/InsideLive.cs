// Does Windows really use our add-on on one output? Plays noise at -100 dB there, records that output, and changes no volume.
// Part of tests\DirectTest.cs (its noise, its recording). For apo\Inside.ps1 "add"; first-run.ps1 starts it as administrator,
// as only then Windows tells how much processor time the sound engine takes.
//   InsideLive inside <output> <seconds>     a part of its name; the seconds of both processor times. Exit code 0: loaded, working, no crash
// csc ... /out:tests\bin\InsideLive.exe tests\InsideLive.cs tests\DirectTest.cs <the sources DirectTest needs>
// The limiter can't be shown to work this way: its ceiling is -20 dB at the least, and nothing this quiet reaches it.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace RaveSpeakers
{
    static unsafe partial class DirectTest
    {
        static uint Word(string id, int at)
        {
            using (FileStream f = new FileStream((string)typeof(Inside).GetMethod("PathOf", Any).Invoke(null, new object[] { id }), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                byte[] b = new byte[1024];
                f.Read(b, 0, b.Length);
                return BitConverter.ToUInt32(b, at);
            }
        }

        // The sound engine's processes and the processor time they have used, NaN when Windows does not tell.
        static string SoundEngine(out double cpu)
        {
            cpu = 0;
            string ids = "";
            foreach (Process p in Process.GetProcessesByName("audiodg"))
            {
                ids += p.Id + " ";
                try { cpu += p.TotalProcessorTime.TotalSeconds; } catch (Win32Exception) { cpu = double.NaN; } catch (InvalidOperationException) { }
            }
            return ids;
        }

        static double Load(double seconds)
        {
            double before, after, from = Clock.Now();
            SoundEngine(out before);
            Thread.Sleep((int)(seconds * 1000));
            SoundEngine(out after);
            return (after - before) / (Clock.Now() - from) * 100;
        }

        // The level at one frequency in the last 1.5 s: 10 ms at a time, as noise has no steady phase.
        static double Tone(Ring r, double hz)
        {
            double from = Clock.Now() - 1.6, sum = 0;
            for (int k = 0; k < 150; k++)
            {
                double re = 0, im = 0;
                for (int i = 0; i < 480; i++)
                {
                    double v = At(r, from + (k * 480 + i) / 48000.0) * (1 - Math.Cos(2 * Math.PI * i / 480)), turn = 2 * Math.PI * hz * i / 48000;
                    re += v * Math.Cos(turn); im += v * Math.Sin(turn);
                }
                sum += re * re + im * im;
            }
            return 10 * Math.Log10(sum + 1e-30);
        }

        static partial void Probe(string output, double seconds, ref int code)
        {
            Device d = null;
            if (!Wait(15, delegate { d = Devices.List(Native.Render, true).Find(delegate(Device o) { return Has(o.Name, output); }); return d != null; })) { Console.WriteLine(output + " is not there"); return; }
            if (!Inside.Attached(d.Id)) { Console.WriteLine(d.Name + ": the add-on is not attached"); return; }
            float[] curve = new float[Equalizer.Bands];
            curve[5] = 6;                                                  // 1 kHz
            using (EventWaitHandle stop = new EventWaitHandle(false, EventResetMode.ManualReset, StopName))
            {
                Thread noise = new Thread(delegate() { Noise(d.Id, Amp, 1); });
                noise.Start();
                try
                {
                    Inside.Set(d.Id, curve, false, 48000);
                    Check(Wait(6, delegate { return Inside.Working(d.Id); }), d.Name + ": loaded and working, state " + Inside.State(d.Id) + ", " + Word(d.Id, 516) + " Hz, " + Word(d.Id, 520) + " channels");
                    // Only now: a recording that runs when the sound service starts can keep the add-on from being loaded.
                    using (Source ear = new Source(d.Id, false, new Speaker { Name = d.Name }, new Plan(), delegate { }))
                    {
                        Thread.Sleep(500);
                        double none, from = Clock.Now();
                        uint blocks = Word(d.Id, 512);
                        string first = SoundEngine(out none);
                        double with = Load(seconds);
                        double moved = unchecked(Word(d.Id, 512) - blocks) / (Clock.Now() - from);
                        double heard = Db(ear.Ring, Clock.Now() - 1.6, 1.5), at1k = Tone(ear.Ring, 1000), at125 = Tone(ear.Ring, 125);
                        Check(moved > 20 && Inside.Working(d.Id), "it handles " + N(moved) + " blocks a second");
                        Inside.Off(d.Id);
                        Thread.Sleep(300);
                        double without = Load(seconds);
                        at1k -= Tone(ear.Ring, 1000); at125 -= Tone(ear.Ring, 125);
                        string last = SoundEngine(out none);
                        Check(first != "" && first == last, "the sound engine did not crash: process " + first + "before, " + last + "after");
                        Console.WriteLine("      processor time of the sound engine: " + with.ToString("0.00") + " % of one core with the curve, " + without.ToString("0.00") + " % with the add-on only passing through");
                        Console.WriteLine("      6 dB more at 1 kHz makes the recording " + N(at1k) + " dB louder there, " + N(at125) + " dB at 125 Hz (level " + N(heard) + " dB): the recording "
                            + (heard < -135 ? "heard nothing" : at1k - at125 > 3.5 ? "CONTAINS the curve, and so the add-on's 1.5 ms" : at1k - at125 < 1.5 ? "does not contain the curve" : "can't be judged"));
                    }
                }
                finally { Inside.Off(d.Id); stop.Set(); noise.Join(2000); }
            }
            code = failures == 0 ? 0 : 1;
        }
    }
}
