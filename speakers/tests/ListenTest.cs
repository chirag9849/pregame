// Tells a program that plays from one that only listens to an output. Noise at -80 dB on the Windows output: nobody hears it. 6 s.
// test.bat ListenTest Ring.cs Player.cs Equalizer.cs Limiter.cs Measure.cs Model.cs Engine.cs Source.cs Output.cs Devices.cs Wasapi.cs QuietApps.cs Settings.cs RaveLink.cs Mic.cs Inside.cs Brand.cs SpeakerKey.cs
using System;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using RaveSpeakers;

static unsafe class ListenTest
{
    static int failures;
    static void Check(bool ok, string text) { Console.WriteLine((ok ? "ok    " : "FAIL  ") + text); if (!ok) failures++; }

    // 6 s as a program that plays, or as one that listens.
    static void Be(bool plays)
    {
        IMMDevice d = Devices.Open(Devices.DefaultId(Native.Render, 1));
        IAudioClient c = Wasapi.Activate<IAudioClient>(d);
        WaveFormat f = Wasapi.MixFormat(c);
        Wasapi.Initialize(c, f, plays ? 0 : Native.FlagLoopback, 5000000, "open");
        IAudioRenderClient w = plays ? Wasapi.Service<IAudioRenderClient>(c) : null;
        IAudioCaptureClient r = plays ? null : Wasapi.Service<IAudioCaptureClient>(c);
        Random random = new Random(5);
        c.Start();
        for (double end = Clock.Now() + 6; Clock.Now() < end; Thread.Sleep(10))
        {
            IntPtr p; uint n, flags; ulong at, when;
            if (plays)
            {
                c.GetCurrentPadding(out n); n = f.Rate / 10 > n ? f.Rate / 10 - n : 0;
                if (n == 0 || w.GetBuffer(n, out p) < 0) continue;
                for (uint i = 0; i < n * f.Channels; i++) ((float*)p)[i] = (float)(random.NextDouble() - 0.5) * 2e-4f;
                w.ReleaseBuffer(n, 0);
            }
            else while (r.GetNextPacketSize(out n) >= 0 && n > 0 && r.GetBuffer(out p, out n, out flags, out at, out when) >= 0) r.ReleaseBuffer(n);
        }
        c.Stop();
    }

    static Process Start(string what)
    {
        ProcessStartInfo s = new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, what);
        s.UseShellExecute = false; s.CreateNoWindow = true;
        return Process.Start(s);
    }

    [MTAThread]
    static int Main(string[] a)
    {
        if (a.Length > 0) { Be(a[0] == "play"); return 0; }
        using (Process plays = Start("play")) using (Process listens = Start("listen"))
        {
            Thread.Sleep(1500);
            double at = Clock.Now();
            Check(QuietApps.Plays((uint)plays.Id), "a program that plays is heard (" + (int)((Clock.Now() - at) * 1000) + " ms)");
            at = Clock.Now();
            Check(!QuietApps.Plays((uint)listens.Id), "one that only listens to the same output is not (" + (int)((Clock.Now() - at) * 1000) + " ms)");
            foreach (Process p in Process.GetProcessesByName("wallpaper64")) Check(!QuietApps.Plays((uint)p.Id), "nor is Wallpaper Engine, which moves to the music");
            Check(!plays.HasExited && !listens.HasExited, "both were still going");
            plays.WaitForExit(); listens.WaitForExit();
        }
        return failures;
    }
}
