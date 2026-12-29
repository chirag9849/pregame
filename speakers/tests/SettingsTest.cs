// test.bat SettingsTest Settings.cs Model.cs Brand.cs
// A settings file that is held or read-only must not stop the app, and must not lose what was in it.
using System;
using System.IO;
using System.Reflection;
using System.Threading;
using RaveSpeakers;

static class SettingsTest
{
    static int bad;
    static void Check(string what, bool ok) { Console.WriteLine((ok ? "ok   " : "FAIL ") + what); if (!ok) bad++; }

    static int Main()
    {
        string folder = Path.Combine(Path.GetTempPath(), "ravespeakers-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, "settings.txt");
        foreach (Type t in new Type[] { typeof(Settings), typeof(Speaker).Assembly.GetType("RaveSpeakers.Log") })
            t.GetField("file", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, t == typeof(Settings) ? file : Path.Combine(folder, "log.txt"));
        try
        {
            Settings s = Settings.Load();
            Speaker p = new Speaker(); p.Id = "a"; p.Name = "One"; p.NudgeMs = 12; p.On = true;
            s.Speakers["a"] = p;
            Check("saves", s.Save());
            Check("comes back", Settings.Load().Speakers["a"].NudgeMs == 12);

            p.NudgeMs = 34;
            File.SetAttributes(file, FileAttributes.ReadOnly);
            bool saved = s.Save();
            File.SetAttributes(file, FileAttributes.Normal);
            Check("read-only: says whether it was saved", saved == (Settings.Load().Speakers["a"].NudgeMs == 34));

            using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None)) Check("held: not saved, no crash", !s.Save());
            Check("saved once it is free", s.Save() && Settings.Load().Speakers["a"].NudgeMs == 34);

            FileStream hold = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None);
            new Thread(delegate() { Thread.Sleep(300); hold.Dispose(); }).Start();
            Check("held for a moment at the start: read after all", Settings.Load().Speakers.ContainsKey("a"));

            Settings none;
            using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None)) none = Settings.Load();
            Check("held for long: starts empty", none.Speakers.Count == 0);
            Check("keeps a copy of what it could not read", none.Save() && File.ReadAllText(file + ".old").Contains("One"));
        }
        finally { Directory.Delete(folder, true); }
        Console.WriteLine(bad == 0 ? "all passed" : bad + " failed");
        return bad;
    }
}
