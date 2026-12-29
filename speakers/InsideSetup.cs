// Puts our equalizer into Windows and takes it out again: runs inside\Inside.ps1, whose header lists the commands and exit codes.
// The window starts a run and picks the exit code up on its timer, so closing the app in the middle breaks nothing.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace RaveSpeakers
{
    class InsideSetup
    {
        public const int Refused = 1223;      // Windows' number for "no" to the administrator question
        static readonly string Folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "inside");      // next to the exe
        static readonly string Script = Path.Combine(Folder, "Inside.ps1"), Dll = Path.Combine(Folder, "RaveEq.dll");

        public bool Busy;       // the window's: from its first question until the last result
        public bool Stuck;      // a run could not put everything back, so taking it out is offered again
        volatile bool ended;
        int code;

        public virtual bool Present { get { return File.Exists(Script) && File.Exists(Dll); } }
        public virtual bool Attached(string id) { return Inside.Attached(id); }
        public virtual bool Old(string id) { return Inside.Old(id); }
        public virtual bool Working(string id) { return Inside.Working(id); }
        public virtual int Now { get { return Environment.TickCount; } }

        public virtual void Launch(string args) { new Thread(delegate() { End(Run(args)); }) { IsBackground = true }.Start(); }

        protected void End(int exitCode) { code = exitCode; ended = true; }

        // The exit code of a run that has ended, once; else null.
        public int? Update()
        {
            if (!ended) return null;
            ended = false;
            return code;
        }

        // For the uninstaller: 0 at once and without a question when nothing of ours is there. The script makes this file first and deletes it last;
        // the key is for when somebody deleted the file.
        public static int Off()
        {
            using (RegistryKey ours = Registry.LocalMachine.OpenSubKey("SOFTWARE\\Classes\\CLSID\\{9144195B-3B69-44FE-B43D-630A7832B781}"))
                return ours != null || File.Exists(Path.Combine(Inside.Folder, "before.json")) || File.Exists(Path.Combine(Inside.OldFolder, "before.json")) ? Run("remove -Restart") : 0;
        }

        // Any program can change the files beside the exe. So the command names the SHA-256 of both, from the copies built into the exe. The script
        // is read once, compared, and run from memory; it does the same with the DLL. The module path comes first: it could be planted too.
        internal static string Command(string args)
        {
            string words = "";
            foreach (string word in args.Split(' ')) words += " " + (word.StartsWith("-") ? word : Quoted(word));
            return "-NoProfile -Command \"$env:PSModulePath = $PSHOME + '\\Modules'; $b = [IO.File]::ReadAllBytes(" + Quoted(Script) + "); "
                + "if ([BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash($b)) -ne '" + Hash("Inside.ps1") + "') { exit 1 }; "
                + "& ([ScriptBlock]::Create([Text.Encoding]::ASCII.GetString($b)))" + words + " -Dll " + Quoted(Dll) + " -DllHash '" + Hash("RaveEq.dll") + "'\"";
        }

        // PowerShell takes the curly ones for quotes as well.
        static string Quoted(string text) { return "'" + Regex.Replace(text, "['\u2018-\u201b]", "$0$0") + "'"; }

        static string Hash(string name)
        {
            using (Stream built = typeof(InsideSetup).Assembly.GetManifestResourceStream(name))
            {
                if (built == null) throw new FileNotFoundException(name + " is not built into this exe");
                using (SHA256 sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(built));
            }
        }

        // Everything but check needs an administrator, and Windows asks him for that.
        static int Run(string args)
        {
            bool admin = !args.StartsWith("check");
            try
            {
                ProcessStartInfo start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "WindowsPowerShell\\v1.0\\powershell.exe"), Command(args));
                start.UseShellExecute = admin;
                start.Verb = admin ? "runas" : "";
                start.CreateNoWindow = true;
                start.WindowStyle = ProcessWindowStyle.Hidden;
                using (Process run = Process.Start(start))
                {
                    run.WaitForExit();
                    return run.ExitCode;
                }
            }
            catch (Exception e)
            {
                Win32Exception no = e as Win32Exception;
                if (no != null && no.NativeErrorCode == Refused) return Refused;
                Log.Write("inside: " + e.Message);
                return -1;
            }
        }
    }
}
