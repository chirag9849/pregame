// PrefsTest.cs: Prefs on made-up rekordbox folders, and, when a folder "pc" sits beside the exe (or is given as the
// first argument), on a copy of the real allowed files too. It writes only inside its own folder beside the exe,
// deleted at the end, and fails if Prefs tries to write anywhere else. rekordbox is never started.
// One line per check; the exit code is the number of failures.
// csc /out:PrefsTest.exe /r:System.Web.Extensions.dll /r:System.Xml.Linq.dll music\Prefs.cs music\PrefsTest.cs music\Music.cs
//   music\Library.cs      (with the flags the app is built with: /unsafe /platform:x64)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using RaveSpeakers;

static class PrefsTest
{
    static int failures, outside;
    static string root;
    const string Settings = "rekordbox3.settings", Play = "PlaySettings.xml", Sampler = "SamplerSettings1.xml";
    const string Keys = "KeyMappings/rekordbox_0000000000000.mappings", Midi = "MidiMappings/DDJ-FLX4.midi.csv";

    static void Check(bool ok, string text)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + text);
        if (!ok) failures++;
    }

    static void Guard(string path)
    {
        if (path.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase)) return;
        outside++;
        throw new UnauthorizedAccessException("write outside the test folder: " + path);
    }

    static string At(string folder, string name) { return Path.Combine(folder, name.Replace('/', '\\')); }

    static void Put(string folder, string name, string text)
    {
        Guard(At(folder, name));
        Directory.CreateDirectory(Path.GetDirectoryName(At(folder, name)));
        File.WriteAllText(At(folder, name), text);
    }

    static string Xml(params string[] pairs)
    {
        var s = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\r\n\r\n<PROPERTIES>\r\n");
        for (int i = 0; i < pairs.Length; i += 2) s.AppendFormat("  <VALUE name=\"{0}\" val=\"{1}\"/>\r\n", pairs[i], pairs[i + 1]);
        return s.Append("</PROPERTIES>\r\n").ToString();
    }

    static string Get(string folder, string file, string key)
    {
        Match m = Regex.Match(File.ReadAllText(At(folder, file)), "name=\"" + Regex.Escape(key) + "\" val=\"([^\"]*)\"");
        return m.Success ? m.Groups[1].Value : null;
    }

    static void Set(string folder, string file, string key, string value)
    {
        string text = File.ReadAllText(At(folder, file)), line = "<VALUE name=\"" + key + "\" val=\"" + value + "\"/>";
        var old = new Regex("<VALUE name=\"" + Regex.Escape(key) + "\" val=\"[^\"]*\"/>");
        Put(folder, file, old.IsMatch(text) ? old.Replace(text, line) : text.Replace("</PROPERTIES>", line + "\r\n</PROPERTIES>"));
    }

    static string Snap(string folder)
    {
        return string.Join("\n", Directory.GetFiles(folder, "*", SearchOption.AllDirectories).OrderBy(f => f)
            .Select(f => f.Substring(folder.Length) + " " + Convert.ToBase64String(File.ReadAllBytes(f))).ToArray());
    }

    static string Track(int idx, string name, string url)
    {
        return "<Track idx=\"" + idx + "\" id=\"5\" name=\"" + name + "\" url=\"" + url.Replace('\\', '/') +
            "\" length=\"10\" gain=\"50.0\"/>";
    }

    static string Slots(params string[] tracks)
    {
        return Xml("sync", "0").Replace("</PROPERTIES>", "<VALUE name=\"SamplerSet\"><SamplerSet>" +
            string.Join("", tracks) + "</SamplerSet></VALUE></PROPERTIES>");
    }

    static string Wav(string folder, string name, string sound)
    {
        Put(folder, name, "RIFF0000WAVE" + sound);
        return At(folder, name);
    }

    // a PC and a laptop that differ in seven things that travel and several that must not
    static string Make(out string pc, out string laptop, out string ours)
    {
        string here = Path.Combine(root, Guid.NewGuid().ToString("N"));
        pc = here + "\\pc"; laptop = here + "\\laptop"; ours = here + "\\ours";
        Put(pc, Settings, Xml("LaunchedVersion", "70300", "KeyStringSetting", "2", "DeckQuantize", "5", "PadFxColorV.BRAKE(RFX)",
            "1", "Layout", "skins", "volume", "0.8", "SpotifyAccessToken", "SECRET-TOKEN", "rbMail", "not-an-address"));
        Put(laptop, Settings, Xml("LaunchedVersion", "70300", "KeyStringSetting", "0", "PadFxColorV.BRAKE(RFX)", "1", "Layout",
            "laptop", "volume", "0.1", "SpotifyAccessToken", "LAPTOP-TOKEN"));
        Put(pc, Play, Xml("TempoRange0", "16", "Tempo0", "-0.36"));
        Put(laptop, Play, Xml("TempoRange0", "6", "Tempo0", "5"));
        Put(pc, "PadFxSettings.xml", Xml("pad", "pc"));
        Put(laptop, "PadFxSettings.xml", Xml("pad", "laptop"));
        Put(pc, Keys, Xml("keyMappingName", "Performance 1"));
        Put(pc, Midi, "@file,1,DDJ-FLX4\n");
        Put(pc, "rbtkn", "SECRET-TOKEN");
        Put(pc, Sampler, Slots(Track(0, "gone", here + "\\nowhere\\gone.wav"), Track(4, "call me", Wav(here, "s\\call.wav", "pc"))));
        Put(laptop, Sampler, Slots(Track(0, "mine", Wav(here, "s\\mine.wav", "own"))));
        return here + "\\sent.json";
    }

    // sent by one computer, taken in by another: the two have different names
    static PrefsResult Export(string pc, string sent)
    {
        Prefs.Computer = () => "made-up-pc";
        try { return Prefs.Export(pc, sent); }
        finally { Prefs.Computer = () => "made-up-laptop"; }
    }

    static PrefsResult Sync(string pc, string laptop, string ours, string sent, IDictionary<string, bool> answers = null)
    {
        Export(pc, sent);
        return Prefs.Import(laptop, sent, ours, answers);
    }

    static void Carry()
    {
        string pc, laptop, ours, sent = Make(out pc, out laptop, out ours), pcBefore = Snap(pc), before = Snap(laptop);
        PrefsResult e = Export(pc, sent);
        string json = File.ReadAllText(sent);
        Check(e.Stop == null && e.Skipped.Count == 1 && e.Skipped[0].Contains("\"gone\"") && Snap(pc) == pcBefore,
            "export: the slot with no sound is named, the PC is left as it was");
        Check(json.Contains("KeyStringSetting") && !json.Contains("\"Date\"") && !Regex.IsMatch(json, "SECRET|Token|example\\.com|Layout|volume|Tempo0|file:|" +
            Regex.Escape(Path.GetFileName(root)), RegexOptions.IgnoreCase), "export: no token, mail, path, screen or live value");

        PrefsResult r = Prefs.Import(laptop, sent, ours);
        Check(r.Stop == null && r.FirstRun && r.Changed == 7 && r.Questions.Count == 0 && r.Skipped.Count == 1,
            "first import: 7 differences counted (" + r.Stop + r.Changed + ")");
        Check(Get(laptop, Settings, "KeyStringSetting") == "2" && Get(laptop, Settings, "DeckQuantize") == "5"
            && Get(laptop, Play, "TempoRange0") == "16", "first import: changed and new keys are the PC's");
        Check(Get(laptop, Settings, "Layout") == "laptop" && Get(laptop, Settings, "volume") == "0.1" && Get(laptop, Play, "Tempo0") == "5"
            && Get(laptop, Settings, "SpotifyAccessToken") == "LAPTOP-TOKEN", "first import: layout, volume, live state, sign-in stay");
        Check(File.Exists(At(laptop, Keys)) && File.Exists(At(laptop, Midi)), "first import: shortcuts and controller mapping arrive");
        string slots = File.ReadAllText(At(laptop, Sampler));
        Match url = Regex.Match(slots, "name=\"call me\"[^>]*url=\"([^\"]*)\"");
        Check(slots.Contains("name=\"mine\"") && url.Success && url.Groups[1].Value.StartsWith(ours.Replace('\\', '/') + "/samples/")
            && File.Exists(url.Groups[1].Value), "first import: sound in our folder, laptop's own slot kept");
        string backup = Directory.GetDirectories(ours + "\\backup").Single();
        Check(Directory.GetFiles(backup, "*", SearchOption.AllDirectories).Select(f => f.Substring(backup.Length + 1))
            .OrderBy(f => f, StringComparer.Ordinal).SequenceEqual(new[] { "PadFxSettings.xml", "PlaySettings.xml",
            "SamplerSettings1.xml", "new.txt", "rekordbox3.settings" }), "backup: only the files that were replaced");

        string after = Snap(laptop);
        r = Sync(pc, laptop, ours, sent);
        Check(!r.FirstRun && r.Changed == 0 && r.Questions.Count == 0 && Snap(laptop) == after
            && Directory.GetDirectories(ours + "\\backup").Length == 1, "same settings twice changes nothing");

        r = Prefs.Undo(laptop, ours);
        Check(r.Stop == null && Snap(laptop) == before, "undo gives the same bytes back");
        r = Sync(pc, laptop, ours, sent);
        Check(r.Changed == 0 && Snap(laptop) == before, "after undo the next import does not redo it");
    }

    static void ThreeWay()
    {
        string pc, laptop, ours, sent = Make(out pc, out laptop, out ours);
        Sync(pc, laptop, ours, sent);

        Set(pc, Settings, "AutoGain", "1");
        PrefsResult r = Sync(pc, laptop, ours, sent);
        Check(r.Changed == 1 && Get(laptop, Settings, "AutoGain") == "1", "a new key arrives");

        Set(laptop, Settings, "KeyStringSetting", "1");
        r = Sync(pc, laptop, ours, sent);
        Check(r.Changed == 0 && r.Questions.Count == 0 && Get(laptop, Settings, "KeyStringSetting") == "1", "laptop-only change is kept");

        Set(pc, Settings, "DeckQuantize", "3");
        Put(pc, Keys, Xml("keyMappingName", "changed on PC"));
        r = Sync(pc, laptop, ours, sent);
        Check(r.Changed == 2 && Get(laptop, Settings, "DeckQuantize") == "3" && File.ReadAllText(At(laptop, Keys)).Contains("changed on PC"),
            "PC-only change is taken, key and file");

        Set(pc, Settings, "AutoGain", "2");                        // changed on the PC only: it does not wait for his answers
        Set(pc, Settings, "DeckQuantize", "7");
        Set(laptop, Settings, "DeckQuantize", "9");
        Put(pc, "PadFxSettings.xml", Xml("pad", "pc 2"));
        Put(laptop, "PadFxSettings.xml", Xml("pad", "laptop 2"));
        Put(pc, Sampler, Slots(Track(4, "call me", Wav(pc + "\\..", "s\\new.wav", "pc 2"))));
        Put(laptop, Sampler, File.ReadAllText(At(laptop, Sampler)).Replace("name=\"call me\"", "name=\"renamed\""));
        string[] backups = Directory.GetDirectories(ours + "\\backup");
        r = Sync(pc, laptop, ours, sent);
        Check(r.Changed == 1 && Get(laptop, Settings, "AutoGain") == "2" && Get(laptop, Settings, "DeckQuantize") == "9"
            && File.ReadAllText(At(laptop, "PadFxSettings.xml")).Contains("laptop 2") && File.ReadAllText(At(laptop, Sampler)).Contains("renamed")
            && r.Questions.Select(q => q.Unit).OrderBy(u => u)
            .SequenceEqual(new[] { "file:PadFxSettings.xml", "setting:DeckQuantize", "slot:4" })
            && Directory.GetDirectories(ours + "\\backup").Except(backups).Count() == 1,
            "changed on both: three questions, only the setting without one is written");
        string before = Snap(laptop);
        r = Sync(pc, laptop, ours, sent);
        Check(r.Changed == 0 && r.Questions.Count == 3 && Snap(laptop) == before, "not answered: asked again, nothing written twice");
        backups = Directory.GetDirectories(ours + "\\backup");

        r = Sync(pc, laptop, ours, sent, new Dictionary<string, bool>
            { { "setting:DeckQuantize", false }, { "file:PadFxSettings.xml", true }, { "slot:4", true } });
        Check(r.Changed == 2 && r.Questions.Count == 0 && Get(laptop, Settings, "DeckQuantize") == "9"
            && Get(laptop, Settings, "AutoGain") == "2" && Directory.GetDirectories(ours + "\\backup").Except(backups).Count() == 1
            && File.ReadAllText(At(laptop, "PadFxSettings.xml")).Contains("pc 2")
            && File.ReadAllText(At(laptop, Sampler)).Contains("name=\"call me\""), "his answers are carried out");
        r = Sync(pc, laptop, ours, sent);
        Check(r.Changed == 0 && r.Questions.Count == 0 && Get(laptop, Settings, "DeckQuantize") == "9", "and not asked again");
        Set(pc, Settings, "DeckQuantize", "8");
        Set(laptop, Settings, "DeckQuantize", "5");
        before = Snap(laptop);
        r = Sync(pc, laptop, ours, sent);
        Check(r.Changed == 0 && r.Questions.Count == 1 && r.Questions[0].Unit == "setting:DeckQuantize" && Snap(laptop) == before,
            "a later change on both: that one question, nothing written");
        r = Sync(pc, laptop, ours, sent, new Dictionary<string, bool> { { "setting:DeckQuantize", true } });
        Check(r.Changed == 1 && Get(laptop, Settings, "DeckQuantize") == "8", "answered with the PC's: the PC's value arrives");
    }

    // Each computer has its own: it never travels, not even from a PC that still sends it, and Undo leaves it.
    static void Analysis()
    {
        const string High = "HighPrecisionBeatAnalyze", Mode = "trackAnalysisMode", Precise = "trackHiPrecisionBeatAnalysisMode";
        string[] own = { High, Mode, Precise, "StemWaveformDisplay" }, can;
        string pc, laptop, ours, sent = Make(out pc, out laptop, out ours), apart = ours + "\\analysis";
        foreach (string key in own) Set(pc, Settings, key, "1");
        foreach (string key in own) Set(laptop, Settings, key, "0");
        Export(pc, sent);
        Check(!own.Any(File.ReadAllText(sent).Contains), "what each computer has its own of is not sent");
        var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        var all = json.Deserialize<Dictionary<string, object>>(File.ReadAllText(sent));
        foreach (string key in own) ((Dictionary<string, object>)all["Settings"])[key] = "1";
        Put(Path.GetDirectoryName(sent), "sent.json", json.Serialize(all));
        PrefsResult r = Prefs.Import(laptop, sent, ours);
        Check(r.Changed == 7 && own.All(k => Get(laptop, Settings, k) == "0"), "from an older Pregame: the rest comes in, these stay " + r.Stop);

        Check(Prefs.Analysis(laptop, out can) == "Normal" && !can.Contains("Dynamic"), "high precision off: Normal, and Dynamic cannot be set without its number");
        Set(laptop, Settings, Mode, "1");
        Check(Prefs.Analysis(laptop, out can) == "", "a number nobody has measured is not called Dynamic");
        string before = File.ReadAllText(At(laptop, Settings));
        Check(Said(Prefs.Analyse(laptop, apart, "Dynamic"), "does not know yet") && File.ReadAllText(At(laptop, Settings)) == before && !Directory.Exists(apart), "nor written");
        Set(laptop, Settings, Mode, "0");
        Set(laptop, Settings, High, "1");
        Set(laptop, Settings, Precise, "1");
        Check(Prefs.Analysis(laptop, out can) == "Dynamic" && string.Join(",", can) == "Normal,Dynamic", "high precision on: 1 is Dynamic, as measured, and both can be chosen");
        Set(laptop, Settings, Precise, "2");
        Check(Prefs.Analysis(laptop, out can) == "" && Said(Prefs.Analyse(laptop, apart, "Auto"), "does not know yet"), "Auto has no number: neither claimed nor written");
        Set(laptop, Settings, Precise, "0");
        Set(laptop, Settings, High, "0");

        // made-up numbers for what was not measured
        Prefs.Numbers[Mode]["Dynamic"] = "5";
        Prefs.Numbers[Precise]["Auto"] = "8";
        before = File.ReadAllText(At(laptop, Settings));
        Prefs.Running = () => true;
        Check(Said(Prefs.Analyse(laptop, apart, "Dynamic"), "open") && File.ReadAllText(At(laptop, Settings)) == before, "not while rekordbox is open");
        Prefs.Running = () => false;
        Check(Prefs.Analyse(laptop, apart, "Dynamic").Changed == 1 && File.ReadAllText(At(laptop, Settings)) == before.Replace("\"" + Mode + "\" val=\"0", "\"" + Mode + "\" val=\"5")
            && File.ReadAllText(Directory.GetFiles(apart, Settings, SearchOption.AllDirectories).Single()) == before, "high precision off: that one value, after a backup");
        Check(Prefs.Undo(laptop, ours).Changed > 0 && Get(laptop, Settings, "KeyStringSetting") == "0" && Prefs.Analysis(laptop, out can) == "Dynamic", "Undo takes back the PC's settings, not this");
        Check(Prefs.Analyse(laptop, apart, "Dynamic").Changed == 0 && Directory.GetDirectories(apart + "\\backup").Length == 1, "the same again writes nothing");
        Set(laptop, Settings, High, "1");
        Check(Prefs.Analysis(laptop, out can) == "Normal" && Prefs.Analyse(laptop, apart, "Dynamic").Changed == 1 && Get(laptop, Settings, Precise) == "1"
            && Get(laptop, Settings, Mode) == "5" && Get(laptop, Settings, High) == "1", "high precision on: the other value counts, and only that is written");
        Set(laptop, Settings, Precise, "8");
        Check(Prefs.Analysis(laptop, out can) == "Auto" && Prefs.Analyse(laptop, apart, "Normal").Changed == 1 && Prefs.Analysis(laptop, out can) == "Normal", "Auto is Auto, and he can leave it");
        Set(laptop, Settings, High, "x");
        Check(Prefs.Analysis(laptop, out can) == "" && can.Length == 0 && Prefs.Analyse(laptop, apart, "Normal").Stop != null, "without a clear switch nothing is claimed or written");
        Put(laptop, Settings, "\0\0\0");
        Check(Prefs.Analysis(laptop, out can) == null && Said(Prefs.Analyse(laptop, apart, "Dynamic"), "damaged"), "a damaged file is left alone");
        File.Delete(At(laptop, Settings));
        Check(Prefs.Analysis(laptop, out can) == null && Prefs.Analyse(laptop, apart, "Normal").Stop == Prefs.NoRekordbox && !File.Exists(At(laptop, Settings)), "no file is made where there is none");
    }

    static void Refusals()
    {
        string pc, laptop, ours, sent = Make(out pc, out laptop, out ours), before = Snap(laptop);
        Set(pc, Settings, "LaunchedVersion", "70400");
        PrefsResult r = Sync(pc, laptop, ours, sent);
        Check(r.Stop != null && r.Stop.Contains("on the laptop") && Snap(laptop) == before, "older laptop refused: " + r.Stop);
        Set(pc, Settings, "LaunchedVersion", "70200");
        r = Sync(pc, laptop, ours, sent);
        Check(r.Stop != null && r.Stop.Contains("on the PC") && Snap(laptop) == before, "older PC refused");
        Set(pc, Settings, "LaunchedVersion", "70309");
        Export(pc, sent);

        Prefs.Running = () => true;
        Check(Prefs.Import(laptop, sent, ours).Stop.Contains("open") && Prefs.Undo(laptop, ours).Stop.Contains("open")
            && Snap(laptop) == before, "rekordbox open: import and undo refused");
        Prefs.Running = () => false;

        var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        string good = File.ReadAllText(sent), xml = Convert.ToBase64String(Encoding.UTF8.GetBytes(Xml("a", "b")));
        Func<string, Action<Dictionary<string, object>>, bool> refused = (part, spoil) =>
        {
            var all = json.Deserialize<Dictionary<string, object>>(good);
            spoil(part == "Slots" ? (Dictionary<string, object>)((System.Collections.ArrayList)all[part])[0]
                : (Dictionary<string, object>)all[part]);
            Put(Path.GetDirectoryName(sent), "sent.json", json.Serialize(all));
            return Prefs.Import(laptop, sent, ours).Stop != null && Snap(laptop) == before && !Directory.Exists(ours);
        };
        Check(refused("Settings", d => d["audioDeviceManager"] = "x"), "refused: an extra key");
        Check(refused("Settings", d => d["SpotifyAccessToken"] = "x"), "refused: a token name");
        Check(refused("Play", d => d["Tempo0"] = "1"), "refused: live state");
        foreach (string name in new[] { "../evil.xml", "..\\..\\evil.xml", "C:/Windows/x.xml", "KeyMappings/../x.mappings",
            "KeyMappings/rekordbox_0000000000000.mappings\n", "rbtkn", "rekordbox3.settings" })
            Check(refused("Files", d => d[name] = xml), "refused: file name " + name.Trim());
        Check(refused("Files", d => d["MFXSettings.xml"] = Convert.ToBase64String(new byte[] { 1, 2 })), "refused: broken XML");
        Check(refused("Files", d => d[Midi] = Convert.ToBase64String(new byte[40])), "refused: a zeroed controller mapping");
        Check(refused("Slots", d => ((Dictionary<string, object>)d["Track"])["url"] = "C:/example/x.wav"), "refused: a path in a slot");
        Check(refused("Slots", d => ((Dictionary<string, object>)d["Track"])["idx"] = "../1"), "refused: a bad slot number");
        Check(refused("Slots", d => d["Wav"] = xml), "refused: a sound that is not a wav");
        Put(Path.GetDirectoryName(sent), "sent.json", "not ours");
        Check(Prefs.Import(laptop, sent, ours).Stop != null && Snap(laptop) == before, "refused: not our file");
        using (var big = new FileStream(sent, FileMode.Create)) big.SetLength(65 << 20);
        Check(Prefs.Import(laptop, sent, ours).Stop != null && Snap(laptop) == before, "refused: too big");
        Check(Prefs.Undo(laptop, ours).Stop != null, "nothing to undo says so");
    }

    static void Crash()
    {
        foreach (string at in new[] { "\\new.txt", "\\laptop\\" + Settings, "\\laptop\\" + Sampler })
        {
            string pc, laptop, ours, sent = Make(out pc, out laptop, out ours), before = Snap(laptop);
            Export(pc, sent);
            bool dead = false;
            Prefs.Writing = path =>
            {
                Guard(path);
                if (dead || path.EndsWith(at)) { dead = true; throw new IOException("power cut"); }
            };
            PrefsResult r = Prefs.Import(laptop, sent, ours);
            Prefs.Writing = Guard;
            Check(r.Stop != null && !File.Exists(ours + "\\last-applied.json"), "power cut at " + at + ": a sentence, nothing saved");
            Prefs.Undo(laptop, ours);
            Check(Kept(laptop) == before, "power cut at " + at + ": the old settings are all there");
            r = Prefs.Import(laptop, sent, ours);
            Check(r.Stop == null && Get(laptop, Settings, "KeyStringSetting") == "2", "power cut at " + at + ": the next import works");
        }
    }

    // the folder without the temporary files a failed write can leave behind
    static string Kept(string folder)
    {
        return string.Join("\n", Snap(folder).Split('\n').Where(l => !l.Split(' ')[0].EndsWith(".new")).ToArray());
    }

    static FileStream Hold(string folder, string name, FileShare share)
    {
        return new FileStream(At(folder, name), FileMode.Open, FileAccess.Read, share);
    }

    static bool Said(PrefsResult r, string part)
    {
        return r.Stop != null && r.Stop.Contains(part) && !r.Stop.Contains("\n");
    }

    static void Reopened()
    {
        foreach (int closedChecks in new[] { 1, 2 })
        {
            string pc, laptop, ours, sent = Make(out pc, out laptop, out ours), before = Snap(laptop), when = closedChecks == 1
                ? "before the first write" : "before the record is saved";
            Export(pc, sent);
            int calls = 0;
            Prefs.Running = () => ++calls > closedChecks;
            PrefsResult r = Prefs.Import(laptop, sent, ours);
            Prefs.Running = () => false;
            Check(r.Stop == "rekordbox was opened in between. Close it and press again." && Snap(laptop) == before
                && !File.Exists(ours + "\\last-applied.json") && Said(Prefs.Undo(laptop, ours), "nothing to undo"),
                "rekordbox opened " + when + ": all put back, nothing saved");
            Check(Prefs.Import(laptop, sent, ours).Changed == 7, "and the next press carries all of it");
        }
    }

    static void LaterUndo()
    {
        string pc, laptop, ours, sent = Make(out pc, out laptop, out ours), before = Snap(laptop);
        Sync(pc, laptop, ours, sent);
        Set(laptop, Settings, "KeyStringSetting", "1");
        string newer = Snap(laptop);
        int calls = 0;
        Prefs.Running = () => ++calls > 1;
        Check(Said(Prefs.Undo(laptop, ours), "opened in between") && Snap(laptop) == newer, "rekordbox opened during undo: unchanged");
        Prefs.Running = () => false;
        Check(Prefs.Undo(laptop, ours).Stop == null && Snap(laptop) == before, "a late undo puts the old settings back");
        Check(Prefs.Undo(laptop, ours).Stop == null && Snap(laptop) == newer, "and the newer ones were kept: undo again");
    }

    static void Troubles()
    {
        string pc, laptop, ours, sent = Make(out pc, out laptop, out ours), before = Snap(laptop);
        Export(pc, sent);
        using (Hold(laptop, Settings, FileShare.None))
            Check(Said(Prefs.Import(laptop, sent, ours), "could not be read"), "locked laptop file: a sentence");
        using (Hold(laptop, "PadFxSettings.xml", FileShare.Read))    // readable, not replaceable: two files are in by then
            Check(Said(Prefs.Import(laptop, sent, ours), "could not be read") && Kept(laptop) == before
                && !File.Exists(ours + "\\last-applied.json"), "file locked half way: the first ones are put back");
        using (Hold(pc, "PadFxSettings.xml", FileShare.None))
            Check(Said(Export(pc, sent), "could not be read"), "locked PC file: export says so");
        using (Hold(Path.GetDirectoryName(sent), "sent.json", FileShare.None))
            Check(Said(Prefs.Import(laptop, sent, ours), "nothing was changed") && Kept(laptop) == before, "locked sent file");
        Check(Said(Prefs.Import(laptop, sent + ".not", ours), "missing"), "missing sent file");
        Check(Export(pc + ".not", sent).Stop == Prefs.NoRekordbox, "missing rekordbox folder: the one Stop to stay silent about");
        Put(pc, Settings, Xml("KeyStringSetting", "2"));
        PrefsResult odd = Export(pc, sent);
        Check(odd.Stop != Prefs.NoRekordbox && Said(odd, "which version"), "settings with no version: a sentence to show");
        Put(pc, Midi, "\0\0\0");
        Put(pc, Settings, Xml("LaunchedVersion", "70300"));
        Check(Said(Export(pc, sent), "DDJ-FLX4.midi.csv is damaged"), "damaged controller mapping on the PC: nothing is sent");

        foreach (string name in new[] { Settings, Play, "PadFxSettings.xml", Sampler })
            foreach (bool zeros in new[] { false, true })
            {
                sent = Make(out pc, out laptop, out ours);
                Export(pc, sent);
                byte[] whole = File.ReadAllBytes(At(laptop, name));
                Put(laptop, name, zeros ? new string('\0', whole.Length) : Encoding.UTF8.GetString(whole, 0, whole.Length - 20));
                before = Snap(laptop);
                Check(Said(Prefs.Import(laptop, sent, ours), "nothing was changed") && Snap(laptop) == before,
                    (zeros ? "zeros" : "cut short") + " on the laptop: " + name);
            }
        sent = Make(out pc, out laptop, out ours);
        Put(pc, Settings, File.ReadAllText(At(pc, Settings)).Substring(0, 150));
        Check(Said(Export(pc, sent), "damaged") && !File.Exists(sent), "cut short on the PC: nothing is sent");

        sent = Make(out pc, out laptop, out ours);
        Sync(pc, laptop, ours, sent);
        foreach (string broken in new[] { "", "\0\0\0", "{\"a\":" })
        {
            Put(ours, "last-applied.json", broken);
            before = Snap(laptop);
            Check(Said(Prefs.Import(laptop, sent, ours), "record of the last import") && Snap(laptop) == before,
                "damaged record of " + broken.Length + " bytes");
        }
        using (Hold(laptop, Settings, FileShare.Read))
            Check(Said(Prefs.Undo(laptop, ours), "could not be read") && Kept(laptop) == before, "locked file during undo");
        Put(Directory.GetDirectories(ours + "\\backup").Single(d => File.Exists(d + "\\new.txt")), Settings, "\0\0");
        Check(Said(Prefs.Undo(laptop, ours), "damaged") && Kept(laptop) == before, "a zeroed backup is not put back");
    }

    static void BigSounds()
    {
        string pc, laptop, ours, sent = Make(out pc, out laptop, out ours);
        string big = Wav(pc + "\\..", "s\\long.wav", "");
        using (var file = new FileStream(big, FileMode.Open)) file.SetLength(50 << 20);
        Put(pc, Sampler, Slots(Track(1, "long", big), Track(4, "call me", Wav(pc + "\\..", "s\\short.wav", "pc"))));
        PrefsResult e = Export(pc, sent);
        Check(e.Stop == null && e.Skipped.Count == 1 && e.Skipped[0].Contains("\"long\" is too big")
            && new FileInfo(sent).Length < 1 << 20, "a sound over the limit stays, the rest is sent " + e.Stop);
        PrefsResult r = Prefs.Import(laptop, sent, ours);
        Check(r.Stop == null && r.Skipped.Count == 1 && Get(laptop, Settings, "KeyStringSetting") == "2"
            && File.ReadAllText(At(laptop, Sampler)).Contains("call me"), "and the laptop gets the rest");
    }

    // File.Replace can fail with the old file already gone (error 1176)
    static void Vanished()
    {
        foreach (bool forGood in new[] { false, true })
        {
            string pc, laptop, ours, sent = Make(out pc, out laptop, out ours), before = Snap(laptop);
            Export(pc, sent);
            int hits = 0;
            Prefs.Writing = path =>
            {
                Guard(path);
                if (!path.EndsWith("\\laptop\\PadFxSettings.xml") || hits++ > 0 && !forGood) return;
                File.Delete(path);
                throw new IOException("replace failed");
            };
            PrefsResult r = Prefs.Import(laptop, sent, ours);
            Prefs.Writing = Guard;
            if (!forGood)
            {
                Check(Said(r, "nothing was changed") && Kept(laptop) == before, "a file lost by a failed write is put back");
                continue;
            }
            Check(Said(r, "could not be put back"), "when it cannot be put back, that is what is said: " + r.Stop);
            Check(Prefs.Undo(laptop, ours).Stop == null && Kept(laptop) == before, "and Undo still can");
        }
    }

    static void NewerStays()
    {
        string pc, laptop, ours, sent = Make(out pc, out laptop, out ours);
        Sync(pc, laptop, ours, sent);
        Set(laptop, Settings, "SpotifyAccessToken", "NEW-SIGN-IN");     // January: a new sign-in and sound card
        Set(laptop, Settings, "audioDeviceName", "new card");
        Set(laptop, Play, "Tempo0", "3");
        PrefsResult r = Prefs.Undo(laptop, ours);
        Check(r.Stop == null && Get(laptop, Settings, "SpotifyAccessToken") == "NEW-SIGN-IN"
            && Get(laptop, Settings, "audioDeviceName") == "new card" && Get(laptop, Play, "Tempo0") == "3",
            "undo leaves what does not travel as it is now");
        Check(Get(laptop, Settings, "KeyStringSetting") == "0" && Get(laptop, Settings, "DeckQuantize") == null
            && Get(laptop, Play, "TempoRange0") == "6", "undo takes back what travelled");
    }

    static void OwnPack()
    {
        string pc, laptop, ours, sent = Make(out pc, out laptop, out ours), before = Snap(laptop);
        Export(pc, sent);
        Prefs.Computer = () => "made-up-pc";
        Check(Said(Prefs.Import(laptop, sent, ours), "saved on this computer") && Snap(laptop) == before
            && !Directory.Exists(ours), "this computer's own file is not taken in");
        var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        var pack = json.Deserialize<Dictionary<string, object>>(File.ReadAllText(sent));
        pack.Remove("From");
        Put(Path.GetDirectoryName(sent), "sent.json", json.Serialize(pack));
        Check(Prefs.Import(laptop, sent, ours).Changed == 7, "a file from before the computer's name was kept still comes in");
        Prefs.Computer = () => "made-up-laptop";
    }

    static void EffectsStay()
    {
        const string Fx = "FxUnitSettings7.xml";
        string pc, laptop, ours, sent = Make(out pc, out laptop, out ours);
        Put(pc, Fx, Xml("fx", "echo"));
        Sync(pc, laptop, ours, sent);
        Put(pc, Fx, Xml("fx", "reverb"));
        Sync(pc, laptop, ours, sent);
        Check(File.ReadAllText(At(laptop, Fx)).Contains("reverb"), "effects changed on the PC only arrive");
        Put(pc, Fx, Xml("fx", "flanger"));
        Put(laptop, Fx, Xml("fx", "phaser"));
        PrefsResult r = Sync(pc, laptop, ours, sent);
        Check(r.Stop == null && r.Questions.Count == 0 && r.Changed == 0 && File.ReadAllText(At(laptop, Fx)).Contains("phaser"),
            "effects changed on both: the laptop's stay, no question");
    }

    static void OldBackups()
    {
        string pc, laptop, ours, sent = Make(out pc, out laptop, out ours), mine = ours + "\\backup\\my own";
        Put(mine, "keep.txt", "mine");
        Sync(pc, laptop, ours, sent);
        string first = Directory.GetDirectories(ours + "\\backup").Single(d => d != mine);
        for (int i = 1; i <= 4; i++)
        {
            Set(pc, Settings, "AutoGain", i.ToString());
            Sync(pc, laptop, ours, sent);
        }
        Check(Directory.GetDirectories(ours + "\\backup").Length == 4 && !Directory.Exists(first) && File.Exists(mine + "\\keep.txt"),
            "the newest 3 backups stay, and what is not a backup");
        Check(Prefs.Undo(laptop, ours).Stop == null && Get(laptop, Settings, "AutoGain") == "3", "and Undo takes the newest");
    }

    // the copy of his own files: how much travels, what the sent file holds, how long it takes
    static void Real(string pc)
    {
        string here = root + "\\real", laptop = here + "\\laptop", ours = here + "\\ours", sent = here + "\\sent.json";
        Put(laptop, Settings, Xml("LaunchedVersion", "70300", "Layout", "laptop"));
        string before = Snap(laptop);

        var clock = Stopwatch.StartNew();
        PrefsResult e = Export(pc, sent);
        long export = clock.ElapsedMilliseconds;
        PrefsResult r = Prefs.Import(laptop, sent, ours);
        long both = clock.ElapsedMilliseconds;
        long memory = Process.GetCurrentProcess().PeakWorkingSet64 >> 20;

        var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        var pack = json.Deserialize<PrefsPack>(File.ReadAllText(sent));
        Console.WriteLine("      carried: {0} settings, {1} play settings, {2} files, {3} sampler slots, skipped: {4}; {5:n0} bytes",
            pack.Settings.Count, pack.Play.Count, pack.Files.Count, pack.Slots.Count, string.Join(", ", e.Skipped.ToArray()),
            new FileInfo(sent).Length);
        Check(e.Stop == null && r.Stop == null && r.Changed == pack.Settings.Count + pack.Play.Count + pack.Files.Count
            + pack.Slots.Count, "real copy: everything arrives on an empty laptop (" + r.Changed + ")");
        Check(both < 5000 && memory < 500, "real copy: export " + export + " ms, import " + (both - export) +
            " ms, peak memory " + memory + " MB");

        var latin = Encoding.GetEncoding(28591);
        var held = new List<string> { File.ReadAllText(sent) };
        held.AddRange(pack.Files.Values.Select(v => latin.GetString(Convert.FromBase64String(v))));
        held.AddRange(pack.Slots.Select(s => latin.GetString(Convert.FromBase64String(s.Wav))));
        string bad = "\\b" + Regex.Escape(Environment.UserName) + "\\b|[\\\\/]Users[\\\\/]|[A-Z]:[\\\\/]|(?<=[A-Za-z0-9._%+-]{2})@" +
            "[A-Za-z0-9-]{2,63}\\.[A-Za-z]{2,24}|token|password";
        string[] found = held.SelectMany((text, i) => Regex.Matches(text, i > pack.Files.Count
            ? bad.Replace("|[A-Z]:[\\\\/]", "") : bad, RegexOptions.IgnoreCase).Cast<Match>().Select(m => "file " + i)).ToArray();
        Check(found.Length == 0, "real copy: no user name, path, mail or token in what is sent " + string.Join(" ", found));

        string after = Snap(laptop);
        r = Sync(pc, laptop, ours, sent);
        Check(r.Changed == 0 && r.Questions.Count == 0 && Snap(laptop) == after, "real copy: second time changes nothing");
        Prefs.Undo(laptop, ours);
        Check(Snap(laptop) == before, "real copy: undo gives the laptop back");
    }

    static int Main(string[] args)
    {
        string home = AppDomain.CurrentDomain.BaseDirectory;
        root = Path.Combine(home, "prefs-test-" + Guid.NewGuid().ToString("N"));
        Prefs.Writing = Guard;
        Prefs.Running = () => false;
        try
        {
            string pc = args.Length > 0 ? args[0] : Path.Combine(home, "pc");
            if (Directory.Exists(pc)) Real(pc);
            else Console.WriteLine("      no copy of real files at " + pc + ", made-up ones only");
            Carry();
            ThreeWay();
            Analysis();
            Refusals();
            Crash();
            Reopened();
            LaterUndo();
            Troubles();
            BigSounds();
            Vanished();
            NewerStays();
            OwnPack();
            EffectsStay();
            OldBackups();
            Check(outside == 0, "nothing tried to write outside the test folder");
            string a, b, c;
            Make(out a, out b, out c);
            Check(Said(Export(a, Path.Combine(home, "outside.json")), "outside the test folder") && !File.Exists(Path.Combine(home, "outside.json")), "and the guard does stop such a write");
        }
        catch (Exception e) { Check(false, e.ToString()); }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        Console.WriteLine(failures == 0 ? "all passed" : failures + " failed");
        return failures;
    }
}
