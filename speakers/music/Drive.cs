// Music's Google Drive sign-in. rclone and our Google key come with the app, so a new computer needs one click.
// The sign-in is kept in rclone.conf, for his Windows user only. What rclone says is never passed on or logged: its
// normal output holds the token, its error text the sign-in address.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace RaveSpeakers
{
    sealed class Drive
    {
        internal static string GoogleHost = "accounts.google.com";      // the tests point this somewhere else
        const string NoNet = "There is no internet, so connect and try again.";
        // Beside the song folder, not in it: the window takes every folder in there for songs.
        const string SoundsFolder = "pregame:Pregame Sounds";
        readonly string key;

        // The one place rclone, the key and the sign-in are.
        public Drive() : this(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\music"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".pregame")) { }

        public Drive(string app, string home)
        {
            Rclone = Path.GetFullPath(Path.Combine(app, "rclone.exe"));
            key = Path.Combine(app, "google-key.json");
            Config = Path.GetFullPath(Path.Combine(home, "rclone.conf"));
        }

        public string Rclone { get; private set; }
        public string Config { get; private set; }
        public bool Here { get { return File.Exists(Rclone) && File.Exists(key); } }      // a copy of the app without these two has no Music
        public bool SignedIn { get { return Token() != null; } }

        // Blocks: call it on a background thread. Null when signed in, else one sentence.
        public string SignIn(CancellationToken stop)
        {
            try
            {
                if (!Here) return "A part of Pregame is missing, so install Pregame again.";
                // Without internet rclone would open a dead page and wait for ever.
                try { Dns.GetHostEntry(GoogleHost); }
                catch (SocketException) { return NoNet; }
                Prepare();
                StringBuilder error = new StringBuilder();
                int code = Run("config reconnect pregame: --auto-confirm", stop.ThrowIfCancellationRequested, 0, null, error);
                return code == 0 && SignedIn ? null : Why(error, "Google sign-in did not work, so try again.");
            }
            catch (OperationCanceledException) { return "The sign-in was stopped."; }
            // Never the exception's own words: they could quote the key.
            catch (Exception) { return "Google sign-in did not work, so try again."; }
        }

        // Null with free and total both -1: Google answered, but did not say (an account with no limit of its own).
        public string Space(out long free, out long total)
        {
            free = total = 0;
            if (!SignedIn) return "Sign in to Google Drive first.";
            const string failed = "Google did not say how much space is left, so try again.";
            try
            {
                StringBuilder output = new StringBuilder(), error = new StringBuilder();
                if (Run("about pregame: --json --contimeout 10s --retries 1 --low-level-retries 2", () => { }, 60,
                    output, error) != 0) return Why(error, failed);
                Dictionary<string, object> about = Json(output.ToString());
                object left, all;
                if (about.TryGetValue("free", out left) & about.TryGetValue("total", out all))
                {
                    free = Convert.ToInt64(left);
                    total = Convert.ToInt64(all);
                }
                else free = total = -1;
                return null;
            }
            catch (Exception) { free = total = 0; return failed; }
        }

        // The speakers' sounds, both ways. The others' files come first, each given to merge (it keeps the newer line per
        // speaker); then this computer's goes up under its own name, so no computer writes over another's. Only these
        // text files are named, never a song. Blocks up to two minutes: never on the window's thread. Quiet without a
        // sign-in or internet. True: merge changed something.
        public bool CarrySounds(string mine, Func<string, bool> merge, string computer = null)
        {
            bool changed = false;
            try
            {
                if (!SignedIn) return false;
                // A computer's name can hold anything: written so that it leads nowhere else and no two share a file.
                string name = Regex.Replace(computer ?? Environment.MachineName, "[^A-Za-z0-9-]",
                    m => "_" + ((int)m.Value[0]).ToString("x4")) + ".txt";
                const string limits = " --contimeout 10s --retries 1 --low-level-retries 2";
                string others = Path.Combine(Path.GetDirectoryName(Config), "sounds");
                StringBuilder error = new StringBuilder();
                int code = Run("copy \"" + SoundsFolder + "\" \"" + others + "\" --include /*.txt --max-size 100k" + limits,
                    () => { }, 60, null, error);
                if (code != 0 && code != 3) return false;      // 3: no computer has sent any yet
                if (Directory.Exists(others))
                    foreach (string file in Directory.GetFiles(others, "*.txt"))
                        try { if (!string.Equals(Path.GetFileName(file), name, StringComparison.OrdinalIgnoreCase)) changed |= merge(file); }
                        catch (Exception) { }          // an odd file from elsewhere never stops the rest
                if (File.Exists(mine))
                    Run("copyto \"" + mine + "\" \"" + SoundsFolder + "/" + name + "\"" + limits, () => { }, 60,
                        null, error);
            }
            catch (Exception) { }                              // next time
            return changed;
        }

        // This computer only. Nothing is told to Google: both computers share one permission, and ending it there would
        // sign the other one out too.
        public string SignOut()
        {
            try
            {
                // rclone.conf, ours half written (.new), and what rclone leaves when killed while saving (digits).
                foreach (string f in Directory.GetFiles(Path.GetDirectoryName(Config), "rclone.conf*"))
                    if (Regex.IsMatch(Path.GetFileName(f), @"^rclone\.conf(\.new|[0-9]+)?$", RegexOptions.IgnoreCase))
                        File.Delete(f);
            }
            catch (DirectoryNotFoundException) { }
            catch (Exception) { return "The sign-in could not be removed, so close Pregame and try again."; }
            return null;
        }

        // Null when there is none, or the file cannot be read.
        string Token()
        {
            try
            {
                return File.ReadAllLines(Config).Select(l => Regex.Match(l, @"^token\s*=\s*(\S.*)"))
                    .Where(m => m.Success).Select(m => m.Groups[1].Value).FirstOrDefault();
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        static Dictionary<string, object> Json(string text)
        {
            return (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(text);
        }

        // A file with our lines and nothing odd is kept, with its sign-in. Anything else is written anew.
        void Prepare()
        {
            Dictionary<string, object> k = (Dictionary<string, object>)Json(File.ReadAllText(key))["installed"];
            string[] lines = { "[pregame]", "type = drive", "client_id = " + k["client_id"],
                "client_secret = " + k["client_secret"], "scope = drive.file" };
            if (File.Exists(Config))
            {
                string[] has = File.ReadAllLines(Config);
                if (!lines.Except(has).Any() && has.All(l => l == "" || l == "[pregame]" || Regex.IsMatch(l, @"^\w+ =")))
                {
                    Lock();
                    return;
                }
            }
            Directory.CreateDirectory(Path.GetDirectoryName(Config));
            string fresh = Config + ".new";
            File.Delete(fresh);
            byte[] bytes = Encoding.UTF8.GetBytes(string.Join("\n", lines) + "\n");
            using (FileStream f = new FileStream(fresh, FileMode.CreateNew, FileSystemRights.Write, FileShare.None, 4096,
                FileOptions.None, OnlyHim()))
            {
                f.Write(bytes, 0, bytes.Length);
                f.Flush(true);
            }
            if (File.Exists(Config)) File.Replace(fresh, Config, null);
            else File.Move(fresh, Config);
            Lock();                                       // Replace keeps the rights of the file it replaced
        }

        static FileSecurity OnlyHim()
        {
            FileSecurity rights = new FileSecurity();
            rights.SetAccessRuleProtection(true, false);
            rights.AddAccessRule(new FileSystemAccessRule(WindowsIdentity.GetCurrent().User, FileSystemRights.FullControl,
                AccessControlType.Allow));
            return rights;
        }

        // Also after every rclone run: it saves by writing a new file, which takes the folder's rights.
        // shortcut: a renewal during Music's own rclone runs does the same until the next call here; his profile folder
        // still keeps other users out.
        void Lock()
        {
            if (File.Exists(Config)) File.SetAccessControl(Config, OnlyHim());
        }

        // output is null for a sign-in: that output carries the token and is thrown away.
        // Every run of rclone on the sign-in. go throws to stop it.
        internal int Run(string words, Action go, int seconds, StringBuilder output, StringBuilder error,
            ProcessPriorityClass priority = ProcessPriorityClass.Normal)
        {
            go();
            try
            {
                return Music.Rclone(Rclone, words + " --ask-password=false --config \"" + Config + "\"",
                    go, output, line => error.AppendLine(line), seconds, priority);
            }
            finally { Lock(); }
        }

        static string Why(StringBuilder error, string otherwise)
        {
            string said = error.ToString();
            if (said.Contains("auth webserver"))
                return "Another sign-in is still open, so close it or restart the computer and try again.";
            if (said.Contains("access_denied")) return "You pressed Cancel at Google, so this computer was not signed in.";
            if (said.Contains("invalid_grant")) return Music.SignedOut;
            return Regex.IsMatch(said, "dial tcp|no such host|i/o timeout|deadline exceeded") ? NoNet : otherwise;
        }
    }
}
