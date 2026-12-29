// SpeakerKeys against the speakers' real writer (speakers\Remote.cs, with their stub engine). Commands go to a window made here,
// never to every window, and the block has another name, so an open RaveSpeakers is left alone. No sound.
// Build (PowerShell, from the repository root), with a folder of your own for $o:
//   $o='C:\temp\pregame-tests\speaker-keys'; (gc speakers\Remote.cs) -replace 'RaveSpeakers\.State','RaveSpeakers.TestState' | sc "$o\Remote.cs"
//   & $env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /optimize /unsafe /platform:x64 /nowarn:0649 /out:$o\SpeakerKeys.exe `
//     tests\SpeakerKeys.cs SpeakerKeys.cs "$o\Remote.cs" speakers\tests\StubEngine.cs speakers\Model.cs speakers\Lights.cs speakers\Settings.cs speakers\Brand.cs `
//     speakers\InsideSetup.cs speakers\Inside.cs speakers\Equalizer.cs speakers\Limiter.cs
// Run from the repository root (it reads the font there): SpeakerKeys.exe     Returns the number of failures.
using System;
using System.Collections.Generic;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using RaveSpeakers;

namespace RaveScreen {
  sealed class Catcher : NativeWindow {
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string name);
    readonly int message = RegisterWindowMessage(Remote.MessageName);
    public readonly List<int> Got = new List<int>();
    public Catcher() { CreateHandle(new CreateParams()); }
    protected override void WndProc(ref Message m) {
      if (m.Msg == message) Got.Add((int)m.WParam);
      base.WndProc(ref m);
    }
  }

  static class SpeakerKeysTest {
    static int failed;

    static void Check(string what, bool ok) { Console.WriteLine((ok ? "ok    " : "FAIL  ") + what); if (!ok) failed++; }

    static void Poke(int at, int value) {
      using (MemoryMappedFile f = MemoryMappedFile.OpenExisting(Remote.BlockName))
      using (MemoryMappedViewAccessor v = f.CreateViewAccessor()) v.Write(at, value);
    }

    static int Main() {
      Check("default block is the speakers' own", Remote.BlockName == SpeakerKeys.Block.Replace(".State", ".TestState"));
      Check("mic order: 1 turns it on, 2 off, else nothing", SpeakerKeys.MicFlips((IntPtr)1, false) && SpeakerKeys.MicFlips((IntPtr)2, true)
            && !SpeakerKeys.MicFlips((IntPtr)1, true) && !SpeakerKeys.MicFlips((IntPtr)2, false) && !SpeakerKeys.MicFlips((IntPtr)3, false) && !SpeakerKeys.MicFlips((IntPtr)0, true));
      Catcher window = new Catcher();
      SpeakerKeys k = new SpeakerKeys(Remote.BlockName, window.Handle);
      int t = int.MaxValue - 3000;   // the tick count wraps in the middle of the run

      k.Look(t);
      Check("no block: closed, empty texts", !k.Open && k.PlayNow == "" && k.VolumeNow == "" && k.LimiterNow == "");
      Check("send while closed: not sent", !k.Send(SpeakerKeys.PlayStop, t));
      t += 5000;   // so that the next call is a fresh look

      k.Look(t);
      Engine engine = new Engine();
      Remote remote = new Remote();
      remote.Write(engine);
      k.Look(t + 999);
      Check("a missing block is not tried again within the second", !k.Open);
      k.Look(t += 1000);
      Check("then found", k.Open);
      Check("values: " + k.PlayNow + ", " + k.VolumeNow + ", limiter " + k.LimiterNow + ", " + k.Ticked + " ticked",
            !k.Playing && k.PlayNow == "stopped" && k.Volume == 72 && k.VolumeNow == "72%" && !k.Limited && k.LimiterNow == "off" && k.Ticked == 5);
      engine.Play();
      foreach (Speaker s in engine.Speakers) { s.LimiterOn = true; engine.SetVolume(s, 0.5f); }
      remote.Write(engine);
      k.Look(t);
      Check("new values: " + k.PlayNow + ", " + k.VolumeNow + ", limiter " + k.LimiterNow, k.PlayNow == "playing" && k.VolumeNow == "50%" && k.LimiterNow == "on");

      AppDomain.MonitoringIsEnabled = true;
      k.Look(t);
      long before = AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize;
      for (int i = 0; i < 200000; i++) { k.Look(t + i / 20); if (k.VolumeNow == null || k.PlayNow == null) return 99; }
      long grew = AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize - before;
      Check("200000 quiet polls over 10 s allocate " + grew + " bytes", grew < 20000);
      t += 10000;

      for (int c = 1; c <= 7; c++) k.Send(c, t);
      Application.DoEvents();
      Check("commands 1 to 7 arrive: " + string.Join(" ", window.Got), string.Join(" ", window.Got) == "1 2 3 4 5 6 7");

      MemoryMappedFile held = MemoryMappedFile.OpenExisting(Remote.BlockName);
      remote.Dispose();   // the window closes while the block is still held by somebody
      k.Look(t);
      Check("magic 0: closed", !k.Open && k.VolumeNow == "");
      remote = new Remote();
      remote.Write(engine);
      k.Look(t);
      Check("back again: open", k.Open && k.VolumeNow == "50%");
      Poke(4, 2);
      k.Look(t);
      Check("wrong version: closed", !k.Open);
      Poke(4, Remote.Version);
      k.Look(t);
      Check("right again: open", k.Open);

      held.Dispose();
      remote.Dispose();
      k.Look(t += 1000);
      Check("block gone: closed", !k.Open);
      // A crash: the writer lets go of the block without writing magic 0.
      using (MemoryMappedFile f = MemoryMappedFile.CreateNew(Remote.BlockName, Remote.Size))
      using (MemoryMappedViewAccessor v = f.CreateViewAccessor()) {
        v.Write(0, Remote.Magic); v.Write(4, Remote.Version);
        k.Look(t += 1000);
        Check("another block: open", k.Open);
      }
      k.Look(t += 1000);
      Check("crashed window: closed by the next look", !k.Open);

      Keys[] keys = { Keys.P, Keys.OemMinus, Keys.Subtract, Keys.Oemplus, Keys.Oemplus | Keys.Shift, Keys.Add, Keys.N, Keys.E, Keys.O, Keys.W,
                      Keys.P | Keys.Control, Keys.O | Keys.Shift, Keys.Y, Keys.Oemcomma, Keys.OemPeriod, Keys.D, Keys.K, Keys.Escape };
      string got = string.Join("", Array.ConvertAll(keys, delegate(Keys key) { return SpeakerKeys.Command(key).ToString(); }));
      Check("keys to commands, the lights' own keys left alone: " + got, got == "122333456700000000");

      Console.WriteLine(failed + " failed");
      return failed;
    }
  }
}
