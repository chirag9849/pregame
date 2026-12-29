// Drive.cs against a made-up rclone, built here. Never Google, never a browser, never the real key or .pregame.
// From the music folder, in PowerShell:
//   C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /unsafe /optimize /platform:x64 /nowarn:0649
//     /out:C:\temp\pregame-tests\music\drive\DriveTest.exe /r:System.Web.Extensions.dll Drive.cs Music.cs DriveTest.cs
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using RaveSpeakers;

static class DriveTest
{
    const string Access = "made-up-access-7Qx", Refresh = "made-up-refresh-9Kz", State = "made-up-state-4Lm";
    const string Root = @"C:\temp\pregame-tests\music\drive";
    static int failed;
    static readonly List<string> said = new List<string>();

    // What it does is in FAKE_RCLONE. The error lines are rclone 1.76.1's own.
    const string Fake = @"
using System;
using System.IO;
using System.Threading;
class Fake {
  static int Main(string[] a) {
    string mode = Environment.GetEnvironmentVariable(""FAKE_RCLONE""), config = a[Array.IndexOf(a, ""--config"") + 1];
    string here = AppDomain.CurrentDomain.BaseDirectory;
    if (a[0] != ""x"") File.AppendAllText(here + ""calls.txt"", string.Join("" "", a) + ""\r\n"");
    Console.In.ReadToEnd();     // returns only because stdin is closed
    if (a[0] == ""copy"" || a[0] == ""copyto"") {      // ""remote:folder"" is a folder beside the fake
      if (mode == ""net"") return 1;
      Func<string, string> at = p => p.StartsWith(""pregame:"") ? here + ""cloud\\"" + p.Substring(8) : p;
      string from = at(a[1]), to = at(a[2]);
      if (a[0] == ""copyto"") { Directory.CreateDirectory(Path.GetDirectoryName(to)); File.Copy(from, to, true); return 0; }
      if (!Directory.Exists(from)) return 3;
      Directory.CreateDirectory(to);
      foreach (string f in Directory.GetFiles(from, ""*.txt"")) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
      return 0;
    }
    if (a[0] == ""about"") {
      if (mode == ""unlimited"") { Console.WriteLine(""{\""used\"": 5}""); return 0; }
      if (mode == ""junk"") { Console.WriteLine(""not json""); return 0; }
      if (mode == ""grant"") { Console.Error.WriteLine(""couldn't fetch token: invalid_grant: maybe token expired?""); return 1; }
      if (mode == ""net"") { Console.Error.WriteLine(""CRITICAL: Get about: dial tcp: lookup www.googleapis.com: no such host""); return 1; }
      Console.WriteLine(""{\n\t\""total\"": 16106127360,\n\t\""used\"": 5,\n\t\""free\"": 12345678901\n}""); return 0;
    }
    Console.WriteLine(""Paste this: {\""access_token\"":\""ACCESS\"",\""refresh_token\"":\""REFRESH\""}"");
    Console.Error.WriteLine(""NOTICE: Please go to the following link: http://127.0.0.1:53682/auth?state=STATE"");
    if (mode == ""port"") { Console.Error.WriteLine(""Error: config failed to refresh token: failed to start auth webserver: listen tcp 127.0.0.1:53682: bind: Only one usage""); return 2; }
    if (mode == ""denied"") { Console.Error.WriteLine(""Description: No code returned by remote server: access_denied""); return 2; }
    if (mode == ""net"") { Console.Error.WriteLine(""Error: failed to get token: Post: dial tcp: lookup oauth2.googleapis.com: no such host""); return 1; }
    if (mode == ""other"") { Console.Error.WriteLine(""Error: odd ACCESS REFRESH STATE""); return 1; }
    if (mode == ""hang"") { Thread.Sleep(60000); return 1; }
    if (mode == ""good"") {
      // as rclone saves: a new file in the same folder takes the old one's place
      File.WriteAllText(config + ""123"", File.ReadAllText(config) + ""token = {\""access_token\"":\""ACCESS\"",\""refresh_token\"":\""REFRESH\""}\n"");
      File.Delete(config); File.Move(config + ""123"", config);
    }
    return 0;
  }
}";

    static void Check(string what, bool ok)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok) failed++;
    }

    static string Say(string s) { if (s != null) said.Add(s); return s; }

    static void Mode(string mode) { Environment.SetEnvironmentVariable("FAKE_RCLONE", mode); }

    static bool OnlyMine(string file)
    {
        FileSecurity rights = File.GetAccessControl(file);
        var rules = rights.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().ToList();
        return rights.AreAccessRulesProtected && rules.Count == 1
            && rules[0].IdentityReference.Equals(WindowsIdentity.GetCurrent().User);
    }

    static List<Process> Fakes(string exe)
    {
        return Process.GetProcessesByName("rclone").Where(p =>
        {
            try { return !p.HasExited && string.Equals(p.MainModule.FileName, exe, StringComparison.OrdinalIgnoreCase); }
            catch (Exception) { return false; }
        }).ToList();
    }

    static int Main(string[] args)
    {
        // The app that is about to crash: signs in against the hanging rclone until it is killed.
        if (args.Length == 2)
        {
            Drive.GoogleHost = "localhost";
            new Drive(args[0], args[1]).SignIn(CancellationToken.None);
            return 0;
        }
        string app = Path.Combine(Root, "app"), home = Path.Combine(Root, "home");
        foreach (string d in new[] { app, home }) if (Directory.Exists(d)) Directory.Delete(d, true);
        Directory.CreateDirectory(app);
        File.WriteAllText(Path.Combine(Root, "fake.cs"), Fake.Replace("ACCESS", Access).Replace("REFRESH", Refresh)
            .Replace("STATE", State));
        string exe = Path.Combine(app, "rclone.exe"), calls = Path.Combine(app, "calls.txt");
        Process csc = Process.Start(new ProcessStartInfo(
            Environment.ExpandEnvironmentVariables(@"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"),
            "/nologo /out:\"" + exe + "\" \"" + Path.Combine(Root, "fake.cs") + "\"") { UseShellExecute = false });
        csc.WaitForExit();
        if (csc.ExitCode != 0) return 1;

        Drive drive = new Drive(app, home);
        Drive.GoogleHost = "localhost";
        CancellationToken go = CancellationToken.None;
        long free, total;

        Check("paths are the full ones", drive.Rclone == exe && drive.Config == Path.Combine(home, "rclone.conf"));
        Check("the installed app looks beside its own folder",
            new Drive().Rclone == Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\music\rclone.exe")));
        Check("new computer: not signed in, and nothing written", !drive.SignedIn && !Directory.Exists(home));
        Check("new computer: space asks to sign in", Say(drive.Space(out free, out total)).StartsWith("Sign in"));
        Check("no key: says a part is missing", !drive.Here && Say(drive.SignIn(go)).Contains("missing"));
        File.WriteAllText(Path.Combine(app, "google-key.json"), "not a key");
        Check("damaged key: one sentence, no file", drive.Here && Say(drive.SignIn(go)) != null && !File.Exists(drive.Config));
        File.WriteAllText(Path.Combine(app, "google-key.json"),
            "{\"installed\":{\"client_id\":\"fake-id.apps.example\",\"client_secret\":\"fake-secret\"}}");

        Drive.GoogleHost = "no-such-host.invalid";
        Mode("good");
        Check("no internet: says so, rclone is not started", Say(drive.SignIn(go)).Contains("no internet") && !File.Exists(calls));
        Drive.GoogleHost = "localhost";

        Mode("port");
        Check("port busy", Say(drive.SignIn(go)).StartsWith("Another sign-in"));
        Check("the file has our five lines and only he can read it", OnlyMine(drive.Config) && File.ReadAllText(drive.Config) ==
            "[pregame]\ntype = drive\nclient_id = fake-id.apps.example\nclient_secret = fake-secret\nscope = drive.file\n");
        Check("rclone was asked as agreed", File.ReadAllText(calls).StartsWith(
            "config reconnect pregame: --auto-confirm --ask-password=false --config " + drive.Config));
        Mode("denied");
        Check("Cancel at Google", Say(drive.SignIn(go)).StartsWith("You pressed Cancel"));
        Mode("net");
        Check("internet lost on the way", Say(drive.SignIn(go)).Contains("no internet"));
        Mode("other");
        Check("any other failure, even one that quotes secrets", Say(drive.SignIn(go)).StartsWith("Google sign-in did not"));
        Mode("notoken");
        Check("ends well but no token: not signed in", Say(drive.SignIn(go)) != null && !drive.SignedIn);

        Mode("hang");
        Process bystander = Process.Start(new ProcessStartInfo(exe, "x --config y")
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true });
        bystander.StandardInput.Close();
        CancellationTokenSource stop = new CancellationTokenSource(1500);
        Stopwatch clock = Stopwatch.StartNew();
        string cancelled = Say(drive.SignIn(stop.Token));
        Check("he closes the page and cancels: stopped within seconds", cancelled == "The sign-in was stopped."
            && clock.Elapsed.TotalSeconds < 6);
        List<Process> left = Fakes(exe);
        Check("cancel ends our rclone and no other", left.Count == 1 && left[0].Id == bystander.Id);
        bystander.Kill();
        bystander.WaitForExit();

        Mode("good");
        Check("sign-in works", Say(drive.SignIn(go)) == null && drive.SignedIn);
        Check("after rclone saved the file, still only he can read it", OnlyMine(drive.Config));
        Check("space", Say(drive.Space(out free, out total)) == null && free == 12345678901 && total == 16106127360);
        // The speakers' sounds. merge stands in for Sounds.Merge.
        string mine = Path.Combine(Root, "sounds.txt"), there = Path.Combine(app, @"cloud\Pregame Sounds");
        string up = Path.Combine(there, "DJ_0027s_0020PC_002e1-x.txt");
        List<string> merged = new List<string>();
        Func<string, bool> merge = f =>
        {
            if (File.ReadAllText(f).Contains("\0")) throw new FormatException("damaged");
            merged.Add(Path.GetFileName(f));
            return true;
        };
        File.WriteAllText(mine, "my sounds");
        int before = File.ReadAllLines(calls).Length;
        Check("sounds, not signed in: nothing, and rclone is not started",
            !new Drive(app, home + "-none").CarrySounds(mine, merge) && File.ReadAllLines(calls).Length == before);
        Check("sounds, the first computer: its own file goes up, its name made safe",
            !drive.CarrySounds(mine, merge, "DJ's PC.1-x") && File.ReadAllText(up) == "my sounds" && merged.Count == 0);
        File.WriteAllText(Path.Combine(there, "LAPTOP.txt"), "its sounds");
        File.WriteAllText(Path.Combine(there, "BROKEN.txt"), "\0\0\0");
        File.WriteAllText(mine, "my newer sounds");
        bool came = drive.CarrySounds(mine, merge, "DJ's PC.1-x");
        Check("sounds: the others come in, a damaged one stops nothing, only its own file is written",
            came && string.Join(",", merged) == "LAPTOP.txt" && File.ReadAllText(up) == "my newer sounds"
            && File.ReadAllText(Path.Combine(there, "LAPTOP.txt")) == "its sounds" && Directory.GetFiles(there).Length == 3);
        Mode("net");
        File.WriteAllText(mine, "while offline");
        Check("sounds without internet: quiet, nothing changed", !drive.CarrySounds(mine, merge, "DJ's PC.1-x")
            && File.ReadAllText(up) == "my newer sounds");
        Check("sounds: copy and copyto only, always with our own file of settings", File.ReadAllLines(calls).Skip(before)
            .All(l => (l.StartsWith("copy ") || l.StartsWith("copyto ")) && l.Contains("--config " + drive.Config)));

        Mode("unlimited");
        Check("Google names no limit: good, both unknown", Say(drive.Space(out free, out total)) == null
            && free == -1 && total == -1);
        Mode("junk");
        Check("an answer that cannot be read is still an error",
            Say(drive.Space(out free, out total)) != null && free == 0 && total == 0);
        Mode("grant");
        Check("signed out by Google", Say(drive.Space(out free, out total)).Contains("sign in again") && free == 0 && total == 0);
        Mode("net");
        Check("space without internet", Say(drive.Space(out free, out total)).Contains("no internet"));

        File.AppendAllText(drive.Config, "root_folder_id = kept\n");
        Mode("port");
        Say(drive.SignIn(go));
        Check("a good file is reused, a failed new sign-in keeps the old one",
            drive.SignedIn && File.ReadAllText(drive.Config).Contains("root_folder_id = kept"));
        foreach (string damage in new[] { "[pregame]\ntype = dri", "\0\0\0\0", File.ReadAllText(drive.Config) + "\0\0 rubbish" })
        {
            File.WriteAllText(drive.Config, damage);
            Say(drive.SignIn(go));
            Check("a damaged file is replaced", !drive.SignedIn && OnlyMine(drive.Config)
                && File.ReadAllLines(drive.Config).Length == 5);
        }

        Check("sign out on a computer with no sign-in folder: good", Say(new Drive(app, home + "-none").SignOut()) == null);
        Mode("good");
        Say(drive.SignIn(go));
        string[] ours = { drive.Config, drive.Config + ".new", drive.Config + "123456789" };
        string[] others = { drive.Config + ".bak", drive.Config + "12a", Path.Combine(home, "songs.txt") };
        foreach (string f in ours.Skip(1).Concat(others)) File.WriteAllText(f, "x");
        using (new FileStream(drive.Config, FileMode.Open, FileAccess.Read, FileShare.None))
            Check("sign out while the file is held: says so", Say(drive.SignOut()) != null && File.Exists(drive.Config));
        Check("sign out removes our file and rclone's leftovers", Say(drive.SignOut()) == null && !drive.SignedIn
            && !ours.Any(File.Exists));
        Check("and nothing else in the folder", others.All(File.Exists));
        Check("sign out when not signed in", Say(drive.SignOut()) == null);

        Mode("hang");
        Process crashing = Process.Start(new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName,
            "\"" + app + "\" \"" + home + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true });
        for (int i = 0; i < 100 && Fakes(exe).Count == 0; i++) Thread.Sleep(100);
        bool started = Fakes(exe).Count == 1;
        Thread.Sleep(500);
        crashing.Kill();
        crashing.WaitForExit();
        for (int i = 0; i < 50 && Fakes(exe).Count > 0; i++) Thread.Sleep(100);
        Check("the app is killed during a sign-in: its rclone goes too", started && Fakes(exe).Count == 0);

        Check("no token or sign-in address in any returned sentence (" + said.Count + " seen)",
            !said.Any(s => s.Contains(Access) || s.Contains(Refresh) || s.Contains(State) || s.Contains("fake-secret")));
        Check("every returned text is one sentence",
            said.All(s => s.EndsWith(".") && !s.TrimEnd('.').Contains(". ")));
        Check("no rclone is left running", Fakes(exe).Count == 0);
        Console.WriteLine(failed + " failed");
        return failed;
    }
}
