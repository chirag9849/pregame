# Removes RaveScreen: its files (lights and speakers), their settings and logs, its two shortcuts and its entry in
# Windows Settings, Apps.
# Only files the installer listed are deleted, so anything you added to the folder stays.
# Music's Google sign-in on this computer goes too, unless -KeepDrive.
#   Uninstall-RaveScreen.ps1 -Silent    Uninstall-Pregame.exe asks first, then runs this and reads the lines it writes
# Keep this file ASCII only: Windows PowerShell 5.1 misreads anything else.
param([string]$Target = '', [switch]$Silent, [switch]$KeepDrive)
$ErrorActionPreference = 'Stop'

function Say([string]$text) { Write-Host ('  ' + $text) }
trap { Write-Host ''; Say ('CODE ' + ($_.Exception.HResult -band 0xFFFF)); Write-Host ('  Pregame was not removed completely: ' + $_.Exception.Message) -ForegroundColor Red; exit 1 }
# it asks nothing itself, so it does not run by accident
if (-not $Silent) { Say 'Remove Pregame in Windows Settings, Apps.'; exit 1 }

$Key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\RaveScreen'
if (-not $Target) {
    if (Test-Path -LiteralPath (Join-Path $PSScriptRoot 'installed_files.txt')) { $Target = $PSScriptRoot }
    else { $Target = (Get-ItemProperty -LiteralPath $Key -ErrorAction SilentlyContinue).InstallLocation }
    if (-not $Target) { $Target = Join-Path $env:LOCALAPPDATA 'Pregame' }
}
$Target = [IO.Path]::GetFullPath($Target).TrimEnd('\')
$list = Join-Path $Target 'installed_files.txt'
if (-not (Test-Path -LiteralPath $list)) { throw "No installed Pregame in $Target. Nothing was removed." }
# what the move from 2.x could not clear away goes too
$folders = @($Target)
$before = Join-Path $env:LOCALAPPDATA 'RaveScreen'
if ($Target -eq (Join-Path $env:LOCALAPPDATA 'Pregame') -and (Test-Path -LiteralPath (Join-Path $before 'installed_files.txt'))) { $folders += $before }
function Test-In([string]$path) { return [bool]($folders | Where-Object { $path.StartsWith($_ + '\', [StringComparison]::OrdinalIgnoreCase) }) }

# the sender first: the speakers window closes "the lights" along with itself, and the sender is a RaveScreen.exe too
try { [void][Threading.EventWaitHandle]::OpenExisting('Local\RaveScreen.Send.Stop').Set(); Start-Sleep -Seconds 4 } catch {}
Say 'PROGRESS 10'
. (Join-Path $PSScriptRoot 'Close-App.ps1')
$speakers = Join-Path $Target 'speakers'
foreach ($f in $folders) { Close-RaveSpeakers (Join-Path $f 'speakers') }
$running = @(Get-Process -Name 'RaveScreen' -ErrorAction SilentlyContinue | Where-Object { $_.Path -and (Test-In $_.Path) })
foreach ($p in $running) {
    [void]$p.CloseMainWindow()
    if (-not $p.WaitForExit(15000)) { throw 'Pregame is still running. Close it (Alt+F4), then try again.' }
}
Say 'PROGRESS 30'
# puts back the volume of other programs, if an earlier run left it changed, while the program is still here to do it
$exe = Join-Path $speakers 'RaveSpeakers.exe'
if (Test-Path -LiteralPath $exe) {
    $r = Start-Process -FilePath $exe -ArgumentList '--restore' -PassThru
    if (-not $r.WaitForExit(30000)) { throw 'Pregame is still putting volumes back. Try again in a minute.' }
}
Say 'PROGRESS 50'
# the equalizer inside Windows comes out before anything is deleted, as only the program can take it out.
# A RaveSpeakers installed on its own goes on using it, and its settings below.
$alone = Test-Path -LiteralPath 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\RaveSpeakers'
if (-not $alone -and ('Pregame', 'RaveScreen' | Where-Object { Test-Path -LiteralPath (Join-Path $env:ProgramW6432 "$_\RaveEq.dll") })) {
    $r = Start-Process -FilePath $exe -ArgumentList '--equalizer-off' -PassThru
    $null = $r.Handle      # without this Windows PowerShell 5.1 has no exit code afterwards
    $r.WaitForExit()       # no time limit: Windows may be asking for an administrator
    if ($r.ExitCode -notin 0, 3010) { throw 'Nothing was removed, because the sound equalizer is still inside Windows: run the uninstall again and answer Yes.' }
    if ($r.ExitCode -eq 3010) { Say 'NOTE: The sound equalizer is out. Restart the PC to finish that.' }
}
Say 'PROGRESS 70'
# Music's private files go first: if one is held by another program this stops while the script and the file list are still
# there, so the uninstall can be run again.
# the copies of rekordbox's settings hold sign-in values; nothing else in music\ is touched
$backup = Join-Path $env:APPDATA 'Pregame\music\settings\backup'
if (Test-Path -LiteralPath $backup) { Remove-Item -LiteralPath $backup -Recurse -Force }
# the Google sign-in: rclone.conf, its half written form, what rclone leaves when killed while saving (digits), and the
# folder only when nothing else is in it
$drive = Join-Path $env:USERPROFILE '.pregame'
if (-not $KeepDrive -and (Test-Path -LiteralPath $drive)) {
    Get-ChildItem -LiteralPath $drive -Force | Where-Object { -not $_.PSIsContainer -and $_.Name -match '^rclone\.conf(\.new|[0-9]+)?$' } |
        ForEach-Object { Remove-Item -LiteralPath $_.FullName -Force }
    if (-not (Get-ChildItem -LiteralPath $drive -Force)) { Remove-Item -LiteralPath $drive -Force }
}

# a current folder inside the install would keep it from being deleted
Set-Location -LiteralPath ([IO.Path]::GetTempPath()); [Environment]::CurrentDirectory = [IO.Path]::GetTempPath()

$shell = New-Object -ComObject WScript.Shell
foreach ($link in (Join-Path ([Environment]::GetFolderPath('Programs')) 'Pregame.lnk'), (Join-Path ([Environment]::GetFolderPath('Desktop')) 'Pregame.lnk'), (Join-Path ([Environment]::GetFolderPath('Programs')) 'RaveScreen.lnk'), (Join-Path ([Environment]::GetFolderPath('Desktop')) 'RaveScreen.lnk'), (Join-Path ([Environment]::GetFolderPath('Programs')) 'RaveScreen Send.lnk'), (Join-Path ([Environment]::GetFolderPath('Programs')) 'Pregame Send.lnk')) {
    if ((Test-Path -LiteralPath $link) -and (Test-In $shell.CreateShortcut($link).TargetPath)) {
        Remove-Item -LiteralPath $link -Force
    }
}

# "Start with Windows" of the sender, only if it points into this install
$run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$start = (Get-ItemProperty -LiteralPath $run -ErrorAction SilentlyContinue).'RaveScreen Send'
if ($start -and (Test-In $start.TrimStart('"'))) { Remove-ItemProperty -LiteralPath $run -Name 'RaveScreen Send' }

$lights = 'ravescreen.ini', 'ravescreen.log', 'bench.txt', 'pair.ini', 'send.ini', 'send-status.txt', 'send.log', 'update.ini'      # written beside the exe
foreach ($folder in $folders) {
    $mine = @(Get-Content -LiteralPath (Join-Path $folder 'installed_files.txt') | Where-Object { $_ -and -not $_.Contains('..') -and -not [IO.Path]::IsPathRooted($_) })
    $dirs = @{}
    foreach ($rel in $mine + $lights + 'installed_files.txt') {
        $file = Join-Path $folder $rel
        foreach ($f in $file, ($file + '.new')) { if (Test-Path -LiteralPath $f -PathType Leaf) { Remove-Item -LiteralPath $f -Force } }
        for ($d = Split-Path $file -Parent; $d.Length -gt $folder.Length; $d = Split-Path $d -Parent) { $dirs[$d] = $true }
    }
    foreach ($d in @($dirs.Keys | Sort-Object Length -Descending) + $folder) {
        if ((Test-Path -LiteralPath $d) -and -not (Get-ChildItem -LiteralPath $d -Force)) { Remove-Item -LiteralPath $d -Force }
    }
}

Say 'PROGRESS 90'
# settings and logs in AppData, under the new name and the old ones. borrowed.txt stays: it is the only note of a volume
# still to be put back. The speakers' files are kept when RaveSpeakers is also installed on its own: it uses the same ones.
$names = @($lights) + 'ravescreen.ini.new'
if (-not $alone) { $names += 'settings.txt', 'settings.txt.new', 'settings.txt.old', 'log.txt', 'close.txt', 'send.txt', 'borrowed.txt.new' }
$borrowed = $false
foreach ($settings in 'Pregame', 'RaveSpeakers', 'RaveScreen' | ForEach-Object { Join-Path $env:APPDATA $_ }) {
    foreach ($n in $names) {
        $f = Join-Path $settings $n
        if (Test-Path -LiteralPath $f -PathType Leaf) { Remove-Item -LiteralPath $f -Force }
    }
    if (Test-Path -LiteralPath (Join-Path $settings 'borrowed.txt')) { $borrowed = $true }
    elseif ((Test-Path -LiteralPath $settings) -and -not (Get-ChildItem -LiteralPath $settings -Force)) { Remove-Item -LiteralPath $settings -Force }
}
if ($borrowed) { Say 'NOTE: one sound output is unplugged, so its volume could not be put back. If it is silent later, unmute it in Windows.' }

$had = (Get-ItemProperty -LiteralPath $Key -ErrorAction SilentlyContinue).InstallLocation
if ($had -and $had.TrimEnd('\') -eq $Target) { Remove-Item -LiteralPath $Key -Recurse -Force }

Say 'Pregame was removed.'
if (Test-Path -LiteralPath $Target) { Say "NOTE: Files that are not Pregame's own were left in $Target." }
exit 0
