// The ready-made sounds, his own curve, and what goes along to another computer. Made-up speakers and a folder of its own.
// test.bat SoundsTest tests\StubEngine.cs Window.cs Controls.cs Brand.cs Remote.cs Lights.cs Model.cs Equalizer.cs Settings.cs Sounds.cs Limiter.cs Inside.cs InsideSetup.cs music\*.cs
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using RaveSpeakers;

static class SoundsTest
{
    const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Static;
    static int bad;
    static string folder;

    static void Check(string what, bool ok) { Console.WriteLine((ok ? "ok   " : "FAIL ") + what); if (!ok) bad++; }
    static bool Is(float[] a, params float[] b) { for (int i = 0; i < b.Length; i++) if (a[i] != b[i]) return false; return a.Length == b.Length; }
    static void Put(Type t, string field, object v) { t.GetField(field, Hidden).SetValue(null, v); }

    // As after a restart, on the computer whose files are called 'pc'.
    static Engine On(string pc)
    {
        Sounds.Memory = Path.Combine(folder, pc + ".txt");
        Put(typeof(Sounds), "lines", null);
        ((HashSet<string>)typeof(Sounds).GetField("twice", Hidden).GetValue(null)).Clear();
        Engine e = new Engine();
        e.Speakers.Clear();
        return e;
    }
    static Speaker Add(Engine e, string id, string key = "")
    {
        Speaker s = e.Add(id, id, SpeakerKind.Bluetooth, true, 0.5f, 200, 0);
        s.Key = key;
        return s;
    }
    static float[] Bars(float first, float last = 0) { return new float[] { first, 0, 0, 0, 0, 0, 0, 0, 0, last }; }

    // One look, and the file is written.
    static void Look(Engine e)
    {
        Sounds.Sync(e);
        Put(typeof(Sounds), "saveAt", Environment.TickCount);
        Sounds.Sync(e);
    }

    static string Line(string key, long time, string sound, long made, string own, string limiter) { return string.Join("\t", key, time.ToString(), sound, limiter, made.ToString(), own); }

    static int Main()
    {
        folder = Path.Combine(Path.GetTempPath(), "ravespeakers-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        Put(typeof(Settings), "file", Path.Combine(folder, "settings.txt"));
        Put(typeof(Settings).Assembly.GetType("RaveSpeakers.Log"), "file", Path.Combine(folder, "log.txt"));
        try
        {
            Curves();
            Choosing();
            Kept();
            Limiter();
            Room();
            Restart();
            Carried();
            Tuned();
            Replaced();
            Merging();
        }
        finally { Directory.Delete(folder, true); }
        Console.WriteLine(bad == 0 ? "all passed" : bad + " failed");
        return bad;
    }

    static unsafe void Curves()
    {
        foreach (string name in Sounds.Names)
        {
            float[] db = Sounds.Curve(name);
            if (db == null) continue;
            double most = -99;
            for (double hz = 20; hz < 20000; hz *= 1.02) most = Math.Max(most, Equalizer.ResponseDb(db, 48000, hz));
            // the worst for it: full scale, where the curve lifts most
            Equalizer eq = new Equalizer(48000);
            Limiter limit = new Limiter(48000);
            eq.SetGains(db);
            float peak = 0;
            float[] block = new float[960];
            for (int n = 0; n < 200; n++)
            {
                for (int i = 0; i < 480; i++) block[2 * i] = block[2 * i + 1] = (float)(0.5 * Math.Sin((n * 480 + i) * 2 * Math.PI * 62.5 / 48000) + 0.5 * Math.Sin((n * 480 + i) * 2 * Math.PI * 8000 / 48000));
                fixed (float* p = block) { eq.Process(p, 480); limit.Process(p, 480); }
                foreach (float v in block) peak = Math.Max(peak, Math.Abs(v));
            }
            Check(name + ": at most " + most.ToString("0.0") + " dB, full scale comes out at " + peak.ToString("0.000") + ", nothing cut off", most < 6.6 && peak <= 0.892f && limit.ClampHits == 0);
        }
    }

    static void Choosing()
    {
        Engine e = On("choosing");
        Speaker s = Add(e, "a");
        Look(e);
        Check("a new speaker is Flat, and nothing is written about it", s.Sound == "Flat" && !File.Exists(Sounds.Memory));
        s.LimiterOn = false;
        Sounds.Choose(e, s, "Bass boost");
        Check("Bass boost sets the bars, and its limiter goes on", Is(s.Eq, Sounds.Curve("Bass boost")) && s.LimiterOn && s.Sound == "Bass boost");
        float[] db = (float[])s.Eq.Clone();
        db[9] = -3;
        Sounds.Move(e, s, db);
        Look(e);
        Check("a bar moved: Manual, from the curve on screen", s.Sound == "Manual" && Is(s.Eq, 5, 6, 4, 2, 0, 0, 0, 0, 0, -3) && Is(s.Own, s.Eq));
        foreach (string name in new string[] { "Movie", "Treble boost", "Flat" })
        {
            Sounds.Choose(e, s, name);
            Look(e);
            Check(name + " is on, his own is kept", s.Sound == name && Is(s.Eq, Sounds.Curve(name)) && s.Own[9] == -3);
        }
        Sounds.Choose(e, s, "Manual");
        Look(e);
        Check("Manual brings his own back", s.Sound == "Manual" && Is(s.Eq, 5, 6, 4, 2, 0, 0, 0, 0, 0, -3));
        Speaker t = Add(e, "b");
        Sounds.Choose(e, t, "Movie");
        Sounds.Choose(e, t, "Manual");
        Look(e);
        Check("Manual without an own curve starts from the one on screen", t.Sound == "Manual" && Is(t.Eq, Sounds.Curve("Movie")));
        Check("no sure key: still nothing written", !File.Exists(Sounds.Memory));
        t.Key = null;
        Look(e);
        Check("a key that is not known yet: no more than that", !File.Exists(Sounds.Memory));
    }

    static void Kept()
    {
        Engine e = On("kept");
        Speaker s = Add(e, "a");
        Sounds.Move(e, s, Bars(1));
        Sounds.Move(e, s, Bars(4));
        Check("his first bars took no place of others", s.Before == null);
        Sounds.Choose(e, s, "Movie");
        float[] notch = (float[])s.Eq.Clone();
        notch[3]++;
        Sounds.Move(e, s, notch);
        notch = (float[])notch.Clone();
        notch[3]++;
        Sounds.Move(e, s, notch);
        Look(e);
        Check("the wheel over Movie: Manual from there, and his bars are kept", s.Sound == "Manual" && Is(s.Eq, notch) && Is(s.Before, Bars(4)));
        Sounds.Back(e, s);
        Look(e);
        Check("they come back, and the others are kept for them", s.Sound == "Manual" && Is(s.Eq, Bars(4)) && Is(s.Own, Bars(4)) && Is(s.Before, notch));
        s.Before = null;
        e.SetEq(s, Bars(7));      // as Auto EQ does, on its own thread
        Look(e);
        Check("Auto EQ in Manual: its curve, and his bars are kept", s.Sound == "Manual" && Is(s.Own, Bars(7)) && Is(s.Before, Bars(4)));
        e.SetEq(s, Bars(8));
        Look(e);
        Check("Auto EQ again: still his bars", Is(s.Own, Bars(8)) && Is(s.Before, Bars(4)));
        Sounds.Back(e, s);
        Look(e);
        Sounds.Back(e, s);
        Check("back from Auto EQ", Is(s.Eq, Bars(4)) && !s.Room && s.Before == null);
    }

    static void Limiter()
    {
        Engine e = On("limiter");
        Speaker s = Add(e, "a", "bluetooth L");
        s.LimiterOn = false;
        foreach (string end in new string[] { "Flat", "Manual" })
        {
            Sounds.Choose(e, s, "Movie");
            Sounds.Choose(e, s, "Bass boost");
            bool on = s.LimiterOn;
            Look(e);
            Check("a boost has the limiter on, and " + end + " puts it off again", on && File.ReadAllText(Sounds.Memory).Contains("\tboost\t") && Off(e, s, end));
        }
        Sounds.Choose(e, s, "Movie");
        Sounds.Limit(e, s, false);
        Sounds.Limit(e, s, true);
        Check("switched on by himself it stays on", !Off(e, s, "Flat"));
    }
    static bool Off(Engine e, Speaker s, string sound) { Sounds.Choose(e, s, sound); return !s.LimiterOn; }

    static void Room()
    {
        Engine e = On("room");
        Speaker s = Add(e, "a", "bluetooth R");
        Sounds.Move(e, s, Bars(2));
        Look(e);
        string before = File.ReadAllText(Sounds.Memory);
        e.SetEq(s, Bars(9));
        Look(e);
        Check("Auto EQ's curve is Manual here and stays in this room", s.Sound == "Manual" && s.Room && File.ReadAllText(Sounds.Memory) == before);
        Sounds.Choose(e, s, "Movie");
        Look(e);
        Check("Movie goes along, with the bars he made himself", File.ReadAllText(Sounds.Memory).Contains("Movie") && File.ReadAllText(Sounds.Memory).Contains("\t2.0 "));
        Sounds.Choose(e, s, "Manual");
        Sounds.Move(e, s, Bars(9, 1));
        Look(e);
        Check("a bar moved: now it is his and goes along", !s.Room && File.ReadAllText(Sounds.Memory).Contains("\t9.0 "));
    }

    static void Restart()
    {
        string file = Path.Combine(folder, "settings.txt");
        Settings s = new Settings();
        Engine e = On("restart");
        Speaker p = Add(e, "a"), q = Add(e, "b");
        Sounds.Move(e, p, Bars(3, 2));
        p.Before = Bars(5);
        p.LimiterOn = false;
        Sounds.Choose(e, p, "Movie");
        e.SetEq(q, Bars(1.2f, 2));
        Look(e);
        s.Speakers["a"] = p; s.Speakers["b"] = q;
        s.Save();
        e = On("restart");
        Settings back = Settings.Load();
        Speaker a = back.Speakers["a"], b = back.Speakers["b"];
        e.Speakers.Add(a); e.Speakers.Add(b);
        Look(e);
        Check("after a restart: the same sound, and his own under Manual", a.Sound == "Movie" && Is(a.Eq, Sounds.Curve("Movie")) && a.Own[0] == 3 && a.Changed == p.Changed && a.OwnAt == p.OwnAt && Is(a.Before, Bars(5)) && a.Lifted);
        Check("after a restart: Manual, unchanged", b.Sound == "Manual" && Is(b.Eq, q.Eq) && b.Changed == q.Changed && b.Room);

        File.WriteAllLines(file, new string[] { "source\t",
            "speaker\told\tOld one\tBluetooth\t1\t0\t12\t200.00\t1\t0.0\t0.0\t0.0\t0.0\t0.0\t0.0\t0.0\t0.0\t0.0\t0.0",
            "speaker\thas\tHas one\tScreen\t1\t1\t0\t80.00\t1\t4.0\t0.0\t-2.5\t0.0\t0.0\t0.0\t0.0\t0.0\t0.0\t6.0" });
        back = Settings.Load();
        e = On("restart");
        e.Speakers.AddRange(back.Speakers.Values);
        Look(e);
        a = back.Speakers["old"]; b = back.Speakers["has"];
        Check("settings from before: all zero is Flat, the rest is there", a.Sound == "Flat" && a.NudgeMs == 12 && !a.LimiterOn && a.Changed == 0);
        Check("settings from before: a curve is Manual, unchanged, older than any other", b.Sound == "Manual" && Is(b.Eq, 4, 0, -2.5f, 0, 0, 0, 0, 0, 0, 6) && b.Changed == 1 && b.OwnAt == 1);
    }

    static void Carried()
    {
        Engine pc = On("pc");
        Speaker jbl = Add(pc, "pc-jbl", "bluetooth 1"), dac = Add(pc, "pc-dac");
        Sounds.Move(pc, jbl, Bars(6, 1));
        Sounds.Choose(pc, jbl, "Bass boost");
        Sounds.Limit(pc, jbl, false);
        Sounds.Choose(pc, dac, "Movie");
        Look(pc);
        string sent = Sounds.Memory;
        Check("one line, only for the one with a sure key", File.ReadAllLines(sent).Length == 1 && File.ReadAllText(sent).StartsWith("bluetooth 1\t"));

        Engine laptop = On("laptop");
        Speaker same = Add(laptop, "laptop-jbl", "bluetooth 1");
        Look(laptop);
        Check("the other computer takes it over", Sounds.Merge(sent));
        Look(laptop);
        Check("and plays it: sound, limiter and his own curve", same.Sound == "Bass boost" && Is(same.Eq, Sounds.Curve("Bass boost")) && !same.LimiterOn && same.Own[0] == 6);
        Check("not volume, delay or nudge", laptop.GetVolume(same) == 0.5f && same.LateMs == 200 && same.NudgeMs == 0);
        Check("the same file again changes nothing", !Sounds.Merge(sent));
        Sounds.Choose(laptop, same, "Manual");
        Look(laptop);
        Check("newer here: the older one there does not come back", !Sounds.Merge(sent) && same.Sound == "Manual" && same.Eq[0] == 6);
        string answer = Sounds.Memory;
        pc = On("pc");
        jbl = Add(pc, "pc-jbl", "bluetooth 1");
        Look(pc);
        Check("after a restart it comes from the file", jbl.Sound == "Bass boost");
        Check("and back it goes", Sounds.Merge(answer));
        Look(pc);
        Check("both the same", jbl.Sound == "Manual" && jbl.Changed == same.Changed);

        File.WriteAllText(answer, Line("bluetooth 1", DateTime.UtcNow.Ticks, "Movie", 0, "", "1"));
        Sounds.Merge(answer);
        Look(pc);
        Check("a newer one without an own curve does not take his away", jbl.Sound == "Movie" && jbl.Own[0] == 6);

        Speaker twin = Add(pc, "laptop-jbl", "bluetooth 1");
        string before = File.ReadAllText(Sounds.Memory);
        Sounds.Choose(pc, jbl, "Flat");
        Look(pc);
        Check("two outputs with one key: nothing goes along, either way", twin.Sound == "Flat" && File.ReadAllText(Sounds.Memory) == before);
        twin.Connected = false;
        Look(pc);
        Check("also not once one of them has gone", File.ReadAllText(Sounds.Memory) == before && jbl.Sound == "Flat");
    }

    // Tuned on the laptop, and after that only the limiter pressed on the PC.
    static void Tuned()
    {
        long now = DateTime.UtcNow.Ticks, hour = TimeSpan.TicksPerHour;
        string sent = Path.Combine(folder, "tuned.txt"), old = "1.0 0.0 0.0 0.0 0.0 0.0 0.0 0.0 0.0 0.0";
        File.WriteAllText(sent, Line("bluetooth T", now - hour, "Manual", now - hour, old.Replace("1.0", "5.0"), "1"));
        Engine e = On("tuned-pc");
        File.WriteAllText(Sounds.Memory, Line("bluetooth T", now - 2 * hour, "Manual", now - 2 * hour, old, "1"));
        Speaker s = Add(e, "t", "bluetooth T");
        Look(e);
        Sounds.Limit(e, s, false);
        Look(e);
        bool took = Sounds.Merge(sent);
        Look(e);
        Check("tuned there, then only the limiter pressed here: his newest bars and his newest limiter", took && s.Eq[0] == 5 && !s.LimiterOn);
        Check("the two together are in the file", File.ReadAllText(Sounds.Memory).Contains("\t0\t" + (now - hour) + "\t5.0 "));
    }

    // A newer curve from the other computer takes the place of his here: that one is kept too.
    static void Replaced()
    {
        Engine e = On("notch-pc");
        Sounds.Move(e, Add(e, "n", "bluetooth N"), Bars(6));
        Look(e);
        string pc = Sounds.Memory;
        e = On("notch-laptop");
        Speaker s = Add(e, "n", "bluetooth N");
        Sounds.Merge(pc);
        Look(e);
        Sounds.Choose(e, s, "Movie");
        float[] notch = (float[])s.Eq.Clone();
        notch[9]++;
        Sounds.Move(e, s, notch);
        Look(e);
        string laptop = Sounds.Memory;
        e = On("notch-pc");
        s = Add(e, "n", "bluetooth N");
        Look(e);
        Sounds.Merge(laptop);
        Look(e);
        Check("one notch over Movie on the laptop: here too, and his bars are kept", Is(s.Eq, notch) && Is(s.Before, Bars(6)));

        string ahead = Path.Combine(folder, "ahead.txt");
        long later = DateTime.UtcNow.Ticks + TimeSpan.TicksPerHour;
        File.WriteAllText(ahead, Line("bluetooth A", later, "Manual", later, Settings.Text(Bars(1)), "1"));
        e = On("ahead-pc");
        s = Add(e, "a", "bluetooth A");
        Sounds.Move(e, s, Bars(7));
        Look(e);
        Sounds.Merge(ahead);
        Look(e);
        Check("the laptop's clock an hour ahead: its curve wins once, his is kept", Is(s.Eq, Bars(1)) && Is(s.Before, Bars(7)));
        Sounds.Back(e, s);
        Look(e);
        Check("brought back, his is the newest", !Sounds.Merge(ahead) && Is(s.Eq, Bars(7)));
    }

    static void Merging()
    {
        string other = Path.Combine(folder, "other.txt"), own = "1.0 0.0 0.0 0.0 0.0 0.0 0.0 0.0 0.0 0.0";
        long now = DateTime.UtcNow.Ticks, hour = TimeSpan.TicksPerHour;
        File.WriteAllLines(other, new string[] {
            Line("usb 1", now - 2 * hour, "Movie", 0, "", "1"), Line("usb 1", now - hour, "Flat", 0, "", "1"), Line("usb 1", now - 3 * hour, "Bass boost", 0, "", "1"),
            "", "rubbish", Line("", now, "Movie", 0, "", "1"), "usb Y\tyesterday\tMovie\t1\t0\t", Line("usb Y", now, "Loud", 0, "", "1"), Line("usb Y", now, "Manual", 0, "", "1"),
            Line("usb Y", now, "Manual", now, "1 2 3", "1"), Line("usb Y", now, "Manual", now, own.Replace("1.0", "NaN"), "1"), "usb Y\t" + now,
            Line("bluetooth Z", now + 1000 * hour, "Manual", now + 1000 * hour, own.Replace("1.0", "900.0"), "1") });
        Engine e = On("merging");
        string later = "usb 9\t" + now + "\tConcert\tsomething of a later version";
        File.WriteAllLines(Sounds.Memory, new string[] { later, Line("usb 8", now, "Movie", 0, "", "1") + "\tone more" });
        Speaker x = Add(e, "x", "usb 1"), y = Add(e, "y", "usb Y"), z = Add(e, "z", "bluetooth Z");
        Sounds.Choose(e, x, "Treble boost");
        x.Changed = now - 90 * hour;
        Look(e);
        Check("newer and broken lines: taken over", Sounds.Merge(other));
        Look(e);
        Check("two lines for one key: the newest", x.Sound == "Flat" && x.Changed == now - hour);
        Check("broken ones are skipped", y.Sound == "Flat" && y.Changed == 0);
        Check("too much is cut to 12 dB", z.Eq[0] == 12);
        Sounds.Choose(e, z, "Movie");
        Look(e);
        Check("from a clock that is ahead: what he does next is newer all the same", !Sounds.Merge(other) && z.Sound == "Movie");
        Check("a file that is not there", !Sounds.Merge(Path.Combine(folder, "none.txt")));
        using (new FileStream(other, FileMode.Open, FileAccess.Read, FileShare.None)) Check("a file that is held", !Sounds.Merge(other));

        string mine = File.ReadAllText(Sounds.Memory);
        Check("lines of a later version stay as they are, those of another computer are left there", mine.StartsWith(later + "\r\n") && mine.Contains("\tone more\r\n") && !mine.Contains("rubbish"));
        e = On("merging");
        x = Add(e, "x", "usb 1");
        using (new FileStream(Sounds.Memory, FileMode.Open, FileAccess.Read, FileShare.None)) { Sounds.Choose(e, x, "Movie"); Look(e); Check("his own file held at the start: nothing is taken for empty", !Sounds.Merge(other)); }
        Look(e);
        Check("once it is free he has his change, and the others are still there", File.ReadAllText(Sounds.Memory).Contains("bluetooth Z\t") && File.ReadAllText(Sounds.Memory).Contains("Movie") && mine.Contains("bluetooth Z\t"));
    }
}
