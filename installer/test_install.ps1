# Tries install, update (also out of 2.x's folder) and uninstall, without touching the real Pregame.
# Build the pack first:  python installer\build_pack.py --out C:\temp\pregame-tests\installer-one\out --rclone <rclone.exe> --google-key <key file>
# It runs COPIES of the scripts, in which the registry keys, the shortcut folders and the AppData folders are test ones,
# and both exes are replaced by a harmless stand-in. The real exes are never started. Keep this file ASCII only.
# The parts run at the same time, each in a box of its own (folders and registry key).
param([string]$Root = 'C:\temp\pregame-tests\installer-one', [string]$Part = '')
$ErrorActionPreference = 'Stop'

$parts = 'install', 'remove', 'equalizer', 'move', 'window'
$test = Join-Path $Root 'test'
$box = Join-Path $test $Part
$pack = Join-Path $box 'pack\PregamePack'
$app = Join-Path $box 'app'
$appSpeakers = Join-Path $app 'speakers'
$places = Join-Path $box 'places'
$appdata = Join-Path $box 'appdata'
$drive = Join-Path $box 'profile\.pregame'      # stands for %USERPROFILE%\.pregame
$settings = Join-Path $appdata 'RaveSpeakers'
$calls = Join-Path $box 'calls.txt'
$answer = Join-Path $box 'answer.txt'
$testKeys = 'HKCU:\Software\RaveScreenInstallerTest'
$keyRoot = "$testKeys\$Part".TrimEnd('\')
$key = $keyRoot + '\Uninstall\RaveScreen'
$aloneKey = $keyRoot + '\Uninstall\RaveSpeakers'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$script:failed = 0

function Check([string]$what, $ok) {
    if ($ok) { Write-Host "ok    $what" } else { Write-Host "FAIL  $what"; $script:failed++ }
}

# ---- only processes that run from the test folder (a part: from its own box) are ever looked at or closed
function Get-Mine([string]$name) {
    @(Get-Process -Name $name -ErrorAction SilentlyContinue |
        Where-Object { $_.Path -and $_.Path.StartsWith($box.TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase) })
}
function Stop-Mine { foreach ($p in @(Get-Mine 'RaveScreen') + @(Get-Mine 'RaveSpeakers')) { $p.Kill(); [void]$p.WaitForExit(5000) } }

# ======== the run as a whole: makes the pack copy and the stand-in once, starts the parts, adds up
if (-not $Part) {
# ---- his real things, looked at only, to show at the end that nothing moved
function Get-Real {
    $r = @()
    $p = Get-ItemProperty -LiteralPath 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\RaveScreen' -ErrorAction SilentlyContinue
    if ($p) { $r += ($p | Select-Object DisplayVersion, InstallLocation, DisplayIcon | Out-String) }
    foreach ($place in 'Programs', 'Desktop') {
        foreach ($n in 'Pregame.lnk', 'Pregame Send.lnk', 'RaveScreen.lnk', 'RaveScreen Send.lnk') {
            $l = Join-Path ([Environment]::GetFolderPath($place)) $n
            if (Test-Path -LiteralPath $l) { $r += "$l $((Get-Item -LiteralPath $l).LastWriteTimeUtc.Ticks)" }
        }
    }
    $f = Join-Path $env:APPDATA 'RaveSpeakers\settings.txt'
    if (Test-Path -LiteralPath $f) { $r += "$((Get-Item -LiteralPath $f).LastWriteTimeUtc.Ticks)" }
    foreach ($d in "$env:LOCALAPPDATA\RaveScreen", "$env:LOCALAPPDATA\Pregame", "$env:APPDATA\RaveScreen", "$env:APPDATA\Pregame") {
        $r += "$d $(if (Test-Path -LiteralPath $d) { (Get-Item -LiteralPath $d).LastWriteTimeUtc.Ticks })"
    }
    $r += (Get-ItemProperty -LiteralPath 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -ErrorAction SilentlyContinue).'RaveScreen Send'
    return ($r -join "`n")
}
$real = Get-Real

    $real = Get-Real

    # the scripts under test tell a running sender to end, and that event is not a test one
    $sender = $true
    try { [Threading.EventWaitHandle]::OpenExisting('Local\RaveScreen.Send.Stop').Dispose() } catch { $sender = $false }
    if ($sender) { Write-Host 'A real RaveScreen sender is running, and this test would end it. Nothing was run.'; exit 1 }

    $clock = [Diagnostics.Stopwatch]::StartNew()
    Stop-Mine
    if (Test-Path -LiteralPath $test) { Remove-Item -LiteralPath $test -Recurse -Force }
    if (Test-Path -LiteralPath $testKeys) { Remove-Item -LiteralPath $testKeys -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $test | Out-Null
    New-Item -Path $testKeys -Force | Out-Null

    # ---- the pack as built
    $zip = Join-Path $Root 'work\PregamePack.zip'
    Expand-Archive -LiteralPath $zip -DestinationPath (Join-Path $test 'pack')
    $inSpeakers = @(Get-ChildItem -LiteralPath "$pack\App\speakers" -Recurse -File -Force | ForEach-Object { $_.FullName.Substring("$pack\App\speakers\".Length) } | Sort-Object)
    Check 'pack: speakers\ holds the exe, its config, the two equalizer files, the library reader and its licence, nothing else' (($inSpeakers -join ',') -eq 'e_sqlcipher.dll,e_sqlcipher-licences.txt,inside\Inside.ps1,inside\RaveEq.dll,RaveSpeakers.exe,RaveSpeakers.exe.config')
    Check 'pack: the lights are where they were' ((Test-Path "$pack\App\RaveScreen.exe") -and (Test-Path "$pack\App\shaders"))
    Check 'pack: Close-App.ps1 sits beside the uninstaller' ((Test-Path "$pack\App\Close-App.ps1") -and (Test-Path "$pack\App\Uninstall-RaveScreen.ps1"))
    Check 'pack: the uninstall window is there, and no .cmd or README for unzipping by hand' ((Test-Path "$pack\App\Uninstall-Pregame.exe") -and -not (Test-Path "$pack\*.cmd") -and -not (Test-Path "$pack\README.txt"))

    # ---- the stand-in: a window nobody sees. --close asks it to end, --restore takes a moment, --equalizer-off ends with
    # the number in $answer; all are written down.
    $source = @'
using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
class StandIn : Form {
  protected override bool ShowWithoutActivation { get { return true; } }
  static string Box { get { return Environment.GetEnvironmentVariable("PREGAME_TEST"); } }
  static void Note(string s) { File.AppendAllText(Box + @"\calls.txt", s + "\r\n"); }
  [STAThread] static void Main(string[] args) {
    string name = Path.GetFileNameWithoutExtension(Application.ExecutablePath);
    bool first;
    EventWaitHandle close = new EventWaitHandle(false, EventResetMode.ManualReset, "RaveScreenInstallerTest-" + Application.ExecutablePath.ToLowerInvariant().Replace('\\', '/'), out first);
    if (args.Length == 1 && args[0] == "--close") { Note("close " + name); close.Set(); return; }
    if (args.Length == 1 && args[0] == "--restore") { Note("restore begun"); Thread.Sleep(1500); Note("restore done"); return; }
    if (args.Length == 1 && args[0] == "--equalizer-off") { Note("equalizer off"); Environment.ExitCode = int.Parse(File.ReadAllText(Box + @"\answer.txt")); return; }
    close.Reset();
    StandIn f = new StandIn();
    f.Text = "stand-in"; f.FormBorderStyle = FormBorderStyle.SizableToolWindow; f.Opacity = 0; f.StartPosition = FormStartPosition.Manual; f.Location = new Point(-32000, -32000);
    int life = 0;
    System.Windows.Forms.Timer t = new System.Windows.Forms.Timer();
    t.Interval = 100;
    t.Tick += delegate { if (close.WaitOne(0) || ++life > 900) f.Close(); };
    t.Start();
    Application.Run(f);
    Note("ended " + name);
  }
}
'@
    $source | Set-Content -LiteralPath "$test\standin.cs" -Encoding ASCII
    & $csc /nologo /target:winexe "/out:$test\standin.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll "$test\standin.cs" | Out-Null
    if ($LASTEXITCODE) { throw 'the stand-in did not build' }
    Copy-Item "$test\standin.exe" "$pack\App\RaveScreen.exe" -Force
    Copy-Item "$test\standin.exe" "$pack\App\speakers\RaveSpeakers.exe" -Force

    # ---- the parts
    try {
        $run = @(foreach ($n in $parts) {
            $p = Start-Process -FilePath powershell.exe -NoNewWindow -PassThru -RedirectStandardOutput "$test\$n.txt" -RedirectStandardError "$test\$n.err" `
                -ArgumentList '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSCommandPath`"", '-Root', "`"$Root`"", '-Part', $n
            $null = $p.Handle
            $p
        })
        for ($i = 0; $i -lt $parts.Count; $i++) {
            if (-not $run[$i].WaitForExit(240000)) { $run[$i].Kill() }
            $said = @(Get-Content -LiteralPath "$test\$($parts[$i]).txt")
            Write-Host "---- $($parts[$i])"
            $said | Write-Host
            Get-Content -LiteralPath "$test\$($parts[$i]).err" | Write-Host
            $bad = @($said | Where-Object { $_ -like 'FAIL*' }).Count
            if (-not $bad -and $run[$i].ExitCode -ne 0) { $bad = 1; Write-Host "FAIL  the $($parts[$i]) part did not finish" }
            $script:failed += $bad
        }
    }
    finally {
        Stop-Mine
        if (Test-Path -LiteralPath $testKeys) { Remove-Item -LiteralPath $testKeys -Recurse -Force }
    }
    Check 'the real entry, shortcuts, folders and speaker settings did not change' ((Get-Real) -ceq $real)
    Write-Host "$($script:failed) failed, in $([int]$clock.Elapsed.TotalSeconds) s"
    exit $script:failed
}

# ======== one part, in its own box
function Start-Mine([string]$exe) {
    $p = Start-Process -FilePath $exe -PassThru
    for ($i = 0; $i -lt 50; $i++) { $p.Refresh(); if ($p.MainWindowHandle -ne 0) { break }; Start-Sleep -Milliseconds 100 }
    return $p
}
New-Item -ItemType Directory -Force -Path $box, "$places\Programs", "$places\Desktop" | Out-Null
Copy-Item -LiteralPath (Join-Path $test 'pack') -Destination $box -Recurse
$env:PREGAME_TEST = $box
$env:TEMP = $env:TMP = (New-Item -ItemType Directory -Force -Path (Join-Path $box 'temp')).FullName
$standin = (Get-FileHash "$test\standin.exe").Hash

# ---- the scripts as they are in the repository now, pointed at the test places
function Copy-Script([string]$from, [string]$to) {
    $t = Get-Content -Raw -LiteralPath $from
    $t = $t.Replace('HKCU:\Software\Microsoft\Windows\CurrentVersion\RunOnce', "$keyRoot\RunOnce").Replace('HKCU:\Software\Microsoft\Windows\CurrentVersion\Run', "$keyRoot\Run")
    $t = $t.Replace('HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\RaveScreen', $key)
    $t = $t.Replace('HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\RaveSpeakers', $aloneKey)
    $t = $t.Replace("[Environment]::GetFolderPath('Programs')", "'$places\Programs'")
    $t = $t.Replace("[Environment]::GetFolderPath('Desktop')", "'$places\Desktop'")
    $t = $t.Replace('[Environment]::GetFolderPath($place)', "(Join-Path '$places' `$place)")
    $t = $t.Replace('$env:APPDATA', "'$appdata'").Replace('$env:LOCALAPPDATA', "'$box\localappdata'")
    $t = $t.Replace('$env:ProgramW6432', "'$box\programfiles'")
    $t = $t.Replace('$env:USERPROFILE', "'$box\profile'")
    if ($t -match 'CurrentVersion\\(Uninstall|Run)|GetFolderPath|\$env:((LOCAL)?APPDATA|Program|USERPROFILE|HOME)|\$HOME\b|HKLM:') { throw "$from still names a real place; not run" }
    Set-Content -LiteralPath $to -Value $t -Encoding ASCII
}
$here = $PSScriptRoot
Copy-Script "$here\Install-RaveScreen.ps1" "$pack\Install-RaveScreen.ps1"
Copy-Script "$here\Uninstall-RaveScreen.ps1" "$pack\App\Uninstall-RaveScreen.ps1"
Copy-Script "$here\..\speakers\installer\Close-App.ps1" "$pack\App\Close-App.ps1"
if ((Get-FileHash "$pack\App\RaveScreen.exe").Hash -ne $standin -or (Get-FileHash "$pack\App\speakers\RaveSpeakers.exe").Hash -ne $standin) {
    throw 'a real exe is still in the test pack'
}

function Invoke-Script([string]$file, [string[]]$more, [string]$target = $app) {
    if ($target) { $more = @('-Target', $target) + $more }
    $out = & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $file @more | Out-String
    return New-Object psobject -Property @{ Code = $LASTEXITCODE; Text = $out }
}
function Install([string[]]$more = @('-Silent'), [string]$from = "$pack\Install-RaveScreen.ps1", [string]$target = $app) { Invoke-Script $from $more $target }
function Uninstall { Invoke-Script "$app\Uninstall-RaveScreen.ps1" @('-Silent') }

$shell = New-Object -ComObject WScript.Shell
function Get-Link([string]$place, [string]$name = 'Pregame') { $shell.CreateShortcut("$places\$place\$name.lnk") }
function Set-Link([string]$place, [string]$to, [string]$name = 'Pregame') { $l = Get-Link $place $name; $l.TargetPath = $to; $l.Save() }
function Test-Link([string]$place) {
    $l = Get-Link $place
    $l.TargetPath -eq "$appSpeakers\RaveSpeakers.exe" -and $l.WorkingDirectory -eq $appSpeakers -and $l.IconLocation -eq "$app\RaveScreen.exe,0"
}

try {
    if ($Part -eq 'install') {
    # ---- first install
    $r = Install
    Check 'install: succeeds' ($r.Code -eq 0)
    Check 'install: lights, speakers, uninstaller and Close-App.ps1 are there' (@('RaveScreen.exe', 'speakers\RaveSpeakers.exe',
        'speakers\RaveSpeakers.exe.config', 'speakers\inside\Inside.ps1', 'speakers\inside\RaveEq.dll', 'Uninstall-RaveScreen.ps1', 'Close-App.ps1' | Where-Object { -not (Test-Path "$app\$_") }).Count -eq 0)
    Check 'install: Start menu shortcut opens the speakers window, with the RaveScreen icon' (Test-Link 'Programs')
    Check 'install: Desktop shortcut too' (Test-Link 'Desktop')
    Check 'install: entry under the test key' ((Get-ItemProperty -LiteralPath $key).InstallLocation -eq $app)
    Check 'install: no note about old Windows on this PC' ($r.Text -notmatch '2004')

    # ---- update over a made-up older, lights-only install
    Remove-Item -LiteralPath $app -Recurse -Force
    New-Item -ItemType Directory -Force -Path "$app\shaders" | Out-Null
    Copy-Item "$test\standin.exe" "$app\RaveScreen.exe"
    Set-Content "$app\ravescreen.ini" 'Screen=known-line'
    Set-Content "$app\shaders\gone.frag" 'old'
    Set-Content "$app\installed_files.txt" 'RaveScreen.exe', 'shaders\gone.frag'
    New-ItemProperty -LiteralPath $key -Name DisplayVersion -Value '1.0.0' -Force | Out-Null
    Remove-Item -LiteralPath "$places\Programs\Pregame.lnk", "$places\Desktop\Pregame.lnk"
    Set-Link 'Programs' "$app\RaveScreen.exe" 'RaveScreen'
    Set-Link 'Desktop' "$app\RaveScreen.exe" 'RaveScreen'
    $r = Install
    Check 'update: succeeds and says Updating' ($r.Code -eq 0 -and $r.Text -match 'Updating')
    Check 'update: ravescreen.ini untouched' ((Get-Content "$app\ravescreen.ini") -eq 'Screen=known-line')
    Check 'update: speakers added' (Test-Path "$appSpeakers\RaveSpeakers.exe")
    Check 'update: both old shortcuts are now Pregame and open the speakers window' ((Test-Link 'Programs') -and (Test-Link 'Desktop'))
    Check 'update: the old RaveScreen shortcuts are gone' (-not (Test-Path "$places\Programs\RaveScreen.lnk") -and -not (Test-Path "$places\Desktop\RaveScreen.lnk"))
    Check 'update: a file the new version lacks is gone' (-not (Test-Path "$app\shaders\gone.frag"))
    Check 'update: same entry, new version' ((Get-ItemProperty -LiteralPath $key).DisplayVersion -ne '1.0.0')

    Set-Link 'Desktop' "$test\standin.exe"
    Set-Link 'Programs' "$test\standin.exe" 'RaveScreen'
    $r = Install
    Check 'update: a Pregame shortcut to something else is left alone' ($r.Code -eq 0 -and (Get-Link 'Desktop').TargetPath -eq "$test\standin.exe")
    Check 'update: a RaveScreen shortcut to something else is left alone' ((Get-Link 'Programs' 'RaveScreen').TargetPath -eq "$test\standin.exe")
    Remove-Item -LiteralPath "$places\Programs\RaveScreen.lnk"
    Set-Link 'Desktop' "$appSpeakers\RaveSpeakers.exe"

    # ---- running programs
    $lights = Start-Mine "$app\RaveScreen.exe"
    $window = Start-Mine "$appSpeakers\RaveSpeakers.exe"
    Remove-Item -LiteralPath $calls -ErrorAction SilentlyContinue
    $r = Install
    Check 'lights running: refused' ($r.Code -eq 1 -and $r.Text -match 'Pregame is running')
    Check 'lights running: neither program touched' (-not $lights.HasExited -and -not $window.HasExited -and -not (Test-Path $calls))
    $lights.Kill(); [void]$lights.WaitForExit(5000)

    $r = Install
    Check 'speakers window open: asked to close with --close, then installed' ($r.Code -eq 0 -and $window.HasExited -and ((Get-Content $calls) -contains 'close RaveSpeakers'))
    Check 'silent update does not open it again' (@(Get-Mine 'RaveSpeakers').Count -eq 0)

    $window = Start-Mine "$appSpeakers\RaveSpeakers.exe"
    $r = Install @()
    Start-Sleep -Milliseconds 800
    $again = @(Get-Mine 'RaveSpeakers')
    Check 'update by hand opens the window again if it was open' ($r.Code -eq 0 -and $window.HasExited -and $again.Count -eq 1 -and $again[0].Id -ne $window.Id)
    Check 'the lights were not started' (@(Get-Mine 'RaveScreen').Count -eq 0)
    Stop-Mine

    # ---- older Windows: the same script told it is on Windows 10 1909
    $t = (Get-Content -Raw "$pack\Install-RaveScreen.ps1").Replace('[Environment]::OSVersion.Version.Build', '18363')
    Set-Content -LiteralPath "$pack\Install-old.ps1" -Value $t -Encoding ASCII
    $r = Install -from "$pack\Install-old.ps1"
    Check 'older Windows: installs, with one line about the speakers' ($r.Code -eq 0 -and @($r.Text -split "`n" | Where-Object { $_ -match '2004' }).Count -eq 1)
    }
    if ($Part -eq 'remove') {
    [void](Install)
    # MusicPage looks from the speakers folder into ..\music
    Check 'install: rclone.exe and the key are where RaveSpeakers.exe looks' ((Test-Path "$appSpeakers\..\music\rclone.exe") -and (Test-Path "$appSpeakers\..\music\google-key.json"))
    # ---- uninstall with both open and one volume that cannot be put back
    New-Item -ItemType Directory -Force -Path $settings | Out-Null
    foreach ($n in 'settings.txt', 'settings.txt.new', 'settings.txt.old', 'log.txt', 'close.txt', 'send.txt', 'borrowed.txt.new', 'borrowed.txt') { Set-Content "$settings\$n" 'x' }
    New-Item -ItemType Directory -Force -Path "$appdata\Pregame", "$appdata\RaveScreen" | Out-Null
    foreach ($f in 'Pregame\settings.txt', 'Pregame\ravescreen.ini', 'RaveScreen\ravescreen.ini', 'RaveScreen\ravescreen.log') { Set-Content "$appdata\$f" 'x' }
    $lights = Start-Mine "$app\RaveScreen.exe"
    $window = Start-Mine "$appSpeakers\RaveSpeakers.exe"
    Remove-Item -LiteralPath $calls -ErrorAction SilentlyContinue
    New-Item -ItemType Directory -Force -Path $drive | Out-Null
    foreach ($n in 'rclone.conf', 'rclone.conf.new', 'rclone.conf123456789', 'rclone.conf.bak', 'other.txt') { Set-Content "$drive\$n" 'x' }
    $r = Uninstall
    $said = @(Get-Content $calls)
    Check 'uninstall: succeeds' ($r.Code -eq 0)
    Check 'uninstall: closes both' ($window.HasExited -and $lights.HasExited -and $said -contains 'ended RaveScreen' -and $said -contains 'ended RaveSpeakers')
    Check 'uninstall: runs --restore after the window has ended, and waits for it' ($said -contains 'restore done' -and
        [array]::IndexOf($said, 'restore begun') -gt [array]::IndexOf($said, 'ended RaveSpeakers'))
    Check 'uninstall: app folder gone' (-not (Test-Path $app))
    Check 'uninstall: no equalizer DLL in Program Files, so the switch is not run' ($said -notcontains 'equalizer off')
    Check 'uninstall: shortcuts and entry gone' (-not (Test-Path "$places\Programs\Pregame.lnk") -and -not (Test-Path "$places\Desktop\Pregame.lnk") -and -not (Test-Path $key))
    Check 'uninstall: speaker settings and log gone, borrowed.txt kept' ((@(Get-ChildItem $settings | ForEach-Object { $_.Name }) -join ',') -eq 'borrowed.txt')
    Check 'uninstall: settings under the new name and the old lights folder gone too' (-not (Test-Path "$appdata\Pregame") -and -not (Test-Path "$appdata\RaveScreen"))
    Check 'uninstall: says a volume could not be put back' ($r.Text -match 'could not be put back')
    Check 'uninstall: the Google sign-in and rclone''s leftover are gone, other files stay' ((@(Get-ChildItem $drive -Force | ForEach-Object { $_.Name } | Sort-Object) -join ',') -eq 'other.txt,rclone.conf.bak')

    # ---- and with nothing left to put back
    Remove-Item -LiteralPath "$settings\borrowed.txt"
    Set-Content "$settings\settings.txt" 'x'
    Remove-Item -LiteralPath "$drive\other.txt", "$drive\rclone.conf.bak"
    Set-Content "$drive\rclone.conf" 'x'
    $music = "$appdata\Pregame\music"
    New-Item -ItemType Directory -Force -Path "$music\settings\backup\one" | Out-Null
    foreach ($f in 'settings\backup\one\rekordbox.settings', 'settings\last-applied.json', 'songs.txt') { Set-Content "$music\$f" 'x' }
    [void](Install)
    # a sign-in file held by another program: it stops while it can still be run again
    $held = [IO.File]::Open("$drive\rclone.conf", 'Open', 'Read', 'None')
    try { $r = Uninstall } finally { $held.Close() }
    Check 'uninstall, sign-in file held: stops, the script, the file list and the entry are still there' ($r.Code -eq 1 -and
        (Test-Path "$app\Uninstall-RaveScreen.ps1") -and (Test-Path "$app\installed_files.txt") -and (Test-Path $key))
    $r = Uninstall
    Check 'uninstall, run again: everything goes' ($r.Code -eq 0 -and -not (Test-Path $app) -and -not (Test-Path $key))
    Check 'uninstall: the rekordbox settings backup is gone, nothing else in music\' (-not (Test-Path "$music\settings\backup") -and
        (Test-Path "$music\settings\last-applied.json") -and (Test-Path "$music\songs.txt"))
    Remove-Item -LiteralPath "$appdata\Pregame" -Recurse -Force
    Check 'uninstall: the sign-in was alone, so its folder goes too' (-not (Test-Path $drive))
    Check 'uninstall: no borrowed volume, no note, settings folder gone' ($r.Code -eq 0 -and $r.Text -notmatch 'put back' -and -not (Test-Path $settings))

    # ---- RaveSpeakers is also installed on its own and uses the same settings
    New-Item -ItemType Directory -Force -Path $settings | Out-Null
    Set-Content "$settings\settings.txt" 'x'
    New-Item -Path $aloneKey -Force | Out-Null
    [void](Install)
    Remove-Item -LiteralPath $calls -ErrorAction SilentlyContinue
    New-Item -ItemType Directory -Force -Path $drive | Out-Null
    Set-Content "$drive\rclone.conf" 'x'
    $r = Invoke-Script "$app\Uninstall-RaveScreen.ps1" @('-Silent', '-KeepDrive')
    Check 'uninstall with the tick off (-KeepDrive): the sign-in stays' ($r.Code -eq 0 -and (Test-Path "$drive\rclone.conf"))
    Check 'uninstall: the equalizer stays for a RaveSpeakers installed on its own' ((Get-Content $calls) -notcontains 'equalizer off')
    Check 'uninstall: settings kept for a RaveSpeakers installed on its own' ($r.Code -eq 0 -and (Test-Path "$settings\settings.txt") -and (Test-Path $aloneKey))
    }
    if ($Part -eq 'equalizer') {
    # ---- the equalizer inside Windows: a made-up DLL in the test's Program Files, the stand-in answers for the switch
    New-Item -ItemType Directory -Force -Path "$box\programfiles\RaveScreen" | Out-Null
    Set-Content "$box\programfiles\RaveScreen\RaveEq.dll" 'x'
    [void](Install)
    $had = @(Get-ChildItem -LiteralPath $app -Recurse -File).Count
    Set-Content $answer '1223'
    Remove-Item -LiteralPath $calls -ErrorAction SilentlyContinue
    $r = Uninstall
    Check 'uninstall, administrator refused: stops and says what to do' ($r.Code -eq 1 -and $r.Text -match 'equalizer is still inside Windows.*answer Yes' -and
        (Get-Content $calls) -contains 'equalizer off')
    Check 'uninstall, administrator refused: nothing deleted' (@(Get-ChildItem -LiteralPath $app -Recurse -File).Count -eq $had -and
        (Test-Path "$places\Programs\Pregame.lnk") -and (Test-Path "$places\Desktop\Pregame.lnk") -and (Test-Path $key))
    foreach ($n in 0, 3010) {
        [void](Install)
        Set-Content $answer $n
        Remove-Item -LiteralPath $calls -ErrorAction SilentlyContinue
        $r = Uninstall
        $said = @(Get-Content $calls)
        Check "uninstall, switch ends with $($n): run after --restore, then everything removed" ($r.Code -eq 0 -and -not (Test-Path $app) -and -not (Test-Path $key) -and
            [array]::IndexOf($said, 'equalizer off') -gt [array]::IndexOf($said, 'restore done'))
        Check "uninstall, switch ends with $($n): a restart is mentioned only for 3010" (($r.Text -match 'Restart the PC') -eq ($n -eq 3010))
    }
    }
    if ($Part -eq 'move') {
    # ---- the move from 2.x's folder. No -Target: the scripts find the folders in the box's own AppData and registry
    $old = "$box\localappdata\RaveScreen"
    $new = "$box\localappdata\Pregame"
    function New-Old {
        foreach ($x in $old, $new, $keyRoot) { if (Test-Path -LiteralPath $x) { Remove-Item -LiteralPath $x -Recurse -Force } }
        New-Item -ItemType Directory -Force -Path "$old\speakers", "$old\shaders\themes\mine" | Out-Null
        Copy-Item "$test\standin.exe" "$old\RaveScreen.exe"
        Copy-Item "$test\standin.exe" "$old\speakers\RaveSpeakers.exe"
        Set-Content "$old\shaders\gone.frag" 'old'
        Set-Content "$old\installed_files.txt" 'RaveScreen.exe', 'speakers\RaveSpeakers.exe', 'shaders\gone.frag'
        Set-Content "$old\ravescreen.ini" 'Screen=known-line'
        Set-Content "$old\shaders\themes\mine\scene.frag" 'my look'
        New-Item -Path $key, "$keyRoot\Run" -Force | Out-Null
        New-ItemProperty -LiteralPath $key -Name InstallLocation -Value $old | Out-Null
        New-ItemProperty -LiteralPath "$keyRoot\Run" -Name 'RaveScreen Send' -Value "`"$old\RaveScreen.exe`" --send --min" | Out-Null
        Get-ChildItem -LiteralPath "$places\Programs", "$places\Desktop" | Remove-Item -Force
        Set-Link 'Programs' "$old\RaveScreen.exe" 'RaveScreen'
        Set-Link 'Desktop' "$old\RaveScreen.exe" 'RaveScreen'
        Set-Link 'Programs' "$old\RaveScreen.exe" 'RaveScreen Send'
    }
    function Get-Where { (Get-ItemProperty -LiteralPath $key).InstallLocation }
    function Get-Start { (Get-ItemProperty -LiteralPath "$keyRoot\Run").'RaveScreen Send' }

    New-Old
    New-Item -ItemType Directory -Force -Path "$new\speakers" | Out-Null
    Set-Content "$new\installed_files.txt" 'speakers\RaveSpeakers.exe'
    Set-Content "$new\speakers\RaveSpeakers.exe" 'held'
    $had = @(Get-ChildItem -LiteralPath $old -Recurse -File | ForEach-Object { "$($_.FullName) $((Get-FileHash -LiteralPath $_.FullName).Hash)" }) -join ';'
    $held = [IO.File]::Open("$new\speakers\RaveSpeakers.exe", 'Open', 'Read', 'None')
    try { $r = Install -from "$pack\Install-RaveScreen.ps1" -target '' } finally { $held.Close() }
    Check 'update fails half way: says so' ($r.Code -eq 1 -and $r.Text -match 'NOT installed')
    Check 'update fails half way: the old folder is as it was' (($had -eq (@(Get-ChildItem -LiteralPath $old -Recurse -File | ForEach-Object { "$($_.FullName) $((Get-FileHash -LiteralPath $_.FullName).Hash)" }) -join ';')))
    Check 'update fails half way: the entry, shortcuts and Start with Windows still point to the old one' ((Get-Where) -eq $old -and
        (Get-Link 'Programs' 'RaveScreen').TargetPath -eq "$old\RaveScreen.exe" -and (Get-Start) -eq "`"$old\RaveScreen.exe`" --send --min")
    $p = Start-Mine "$old\RaveScreen.exe"
    Check 'update fails half way: the old one still starts' (-not $p.HasExited -and $p.MainWindowHandle -ne 0)
    Stop-Mine

    $r = Install -from "$pack\Install-RaveScreen.ps1" -target ''
    Check 'update from the old folder (the next try): succeeds, the old folder is gone' ($r.Code -eq 0 -and (Test-Path "$new\RaveScreen.exe") -and -not (Test-Path $old))
    Check 'update from the old folder: entry, shortcuts and Start with Windows point to the new place' ((Get-Where) -eq $new -and
        (Get-ItemProperty -LiteralPath $key).UninstallString -eq "`"$new\Uninstall-Pregame.exe`"" -and
        (Get-Link 'Programs').TargetPath -eq "$new\speakers\RaveSpeakers.exe" -and (Get-Link 'Desktop').TargetPath -eq "$new\speakers\RaveSpeakers.exe" -and
        (Get-Link 'Programs' 'Pregame Send').TargetPath -eq "$new\RaveScreen.exe" -and -not (Test-Path "$places\Programs\RaveScreen.lnk") -and
        -not (Test-Path "$places\Desktop\RaveScreen.lnk") -and -not (Test-Path "$places\Programs\RaveScreen Send.lnk") -and
        (Get-Start) -eq "`"$new\RaveScreen.exe`" --send --min")
    Check 'files he added are carried over, the old version''s own are not' ((Get-Content "$new\ravescreen.ini") -eq 'Screen=known-line' -and
        (Get-Content "$new\shaders\themes\mine\scene.frag") -eq 'my look' -and -not (Test-Path "$new\shaders\gone.frag"))

    New-Item -ItemType Directory -Force -Path $old | Out-Null
    Set-Content "$old\installed_files.txt" 'stuck.dll'
    Set-Content "$old\stuck.dll" 'x'
    $r = Invoke-Script "$new\Uninstall-RaveScreen.ps1" @('-Silent') ''
    Check 'uninstall: what a move left in the old folder is gone, only his own look stays in the new one' ($r.Code -eq 0 -and -not (Test-Path $old) -and -not (Test-Path $key) -and
        ((@(Get-ChildItem -LiteralPath $new -Recurse -File | ForEach-Object { $_.Name }) -join ',') -eq 'scene.frag'))

    New-Old
    Set-ItemProperty -LiteralPath $key -Name InstallLocation -Value $app
    New-Item -ItemType Directory -Force -Path $app | Out-Null
    Copy-Item "$test\standin.exe" "$app\RaveScreen.exe"
    $r = Install -from "$pack\Install-RaveScreen.ps1" -target ''
    Check 'update of an install elsewhere: stays there' ($r.Code -eq 0 -and (Get-Where) -eq $app -and -not (Test-Path $new))
    }
    if ($Part -eq 'window') {
    # ---- the two small windows as Setup.cs is now, run with -Silent only: the pack above (test scripts, stand-ins) goes inside
    $window = @("$here\Setup.cs", "$here\..\speakers\Brand.cs", '/r:System.IO.Compression.dll', '/r:System.IO.Compression.FileSystem.dll')
    & $csc /nologo /target:winexe "/out:$pack\App\Uninstall-Pregame.exe" @window | Out-Null
    if ($LASTEXITCODE) { throw 'the uninstall window did not build' }
    Compress-Archive -LiteralPath $pack -DestinationPath "$box\testpack.zip"
    & $csc /nologo /target:winexe "/out:$box\Pregame-Setup.exe" "/resource:$box\testpack.zip,pack.zip" @window | Out-Null
    if ($LASTEXITCODE) { throw 'the setup window did not build' }

    # ---- the setup file and the uninstall window, with no window
    function Invoke-Exe([string]$exe, [string[]]$words) {
        $p = Start-Process -FilePath $exe -ArgumentList $words -PassThru
        $null = $p.Handle
        if (-not $p.WaitForExit(20000)) { $p.Kill(); return -1 }      # a window came up: it is closed, nothing pressed
        return $p.ExitCode
    }
    $code = Invoke-Exe "$box\Pregame-Setup.exe" '/picture', "$box\pictures"
    Check 'Setup.exe with a word it does not know: exit 2, nothing installed' ($code -eq 2 -and -not (Test-Path $app) -and -not (Test-Path $key))
    $p = Start-Process -FilePath "$box\Pregame-Setup.exe" -ArgumentList '-Silent', '-Target', "`"$app`"" -PassThru -Wait
    Check 'Setup.exe -Silent: installs' ($p.ExitCode -eq 0 -and (Test-Path "$app\RaveScreen.exe") -and (Test-Path "$app\Uninstall-Pregame.exe") -and (Test-Path "$places\Programs\Pregame.lnk"))
    $entry = Get-ItemProperty -LiteralPath $key
    Check 'the entry: Uninstall opens the window, quiet uninstall runs the script' ($entry.UninstallString -eq "`"$app\Uninstall-Pregame.exe`"" -and
        $entry.QuietUninstallString -match 'Uninstall-RaveScreen\.ps1" -Silent$')
    $code = Invoke-Exe "$app\Uninstall-Pregame.exe" '/S'
    Check 'Uninstall-Pregame.exe with a word it does not know: exit 2, nothing removed' ($code -eq 2 -and (Test-Path "$app\RaveScreen.exe") -and (Test-Path $key))
    Start-Process -FilePath "$app\Uninstall-Pregame.exe" -ArgumentList '-Silent' -Wait      # it goes on from a copy in the test Temp
    for ($i = 0; $i -lt 300 -and ((Test-Path -LiteralPath $app) -or (Test-Path -LiteralPath $key)); $i++) { Start-Sleep -Milliseconds 200 }
    Check 'Uninstall-Pregame.exe -Silent: removes itself with everything else' (-not (Test-Path $app) -and -not (Test-Path $key) -and -not (Test-Path "$places\Programs\Pregame.lnk"))
    }
}
finally {
    Stop-Mine
}
exit $script:failed
