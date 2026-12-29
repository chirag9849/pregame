# Installs or updates RaveScreen for the signed-in person. No administrator needed, no questions. Pregame-Setup.exe runs it and reads the lines it writes (PROGRESS, NOTE, CODE, "Pregame is NOT installed").
#   Install-RaveScreen.ps1            an update opens the window again if it was open
# A 2.x install in %LOCALAPPDATA%\RaveScreen moves to %LOCALAPPDATA%\Pregame: the old one is not touched until the new one
# is complete and checked, so a failure half way leaves it working.
#   Install-RaveScreen.ps1 -Silent    the app is never started
# One app: the lights (RaveScreen.exe) and the window with the Lights and Speakers switches (speakers\RaveSpeakers.exe).
# ravescreen.ini (your settings) is not part of the pack, so an upgrade never touches it.
# Keep this file ASCII only: Windows PowerShell 5.1 misreads anything else.
param(
    [string]$Target = '',          # default: where it is installed now, else %LOCALAPPDATA%\Pregame
    [switch]$Silent,
    [switch]$NoDesktopIcon         # first install only; an update keeps what you have
)
$ErrorActionPreference = 'Stop'

function Say([string]$text) { Write-Host ('  ' + $text) }
trap { Write-Host ''; Say ('CODE ' + ($_.Exception.HResult -band 0xFFFF)); Write-Host ('  Pregame is NOT installed: ' + $_.Exception.Message) -ForegroundColor Red; exit 1 }

$Key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\RaveScreen'
$source = Join-Path $PSScriptRoot 'App'

if (-not [Environment]::Is64BitOperatingSystem) { throw 'Pregame needs a 64-bit Windows.' }
foreach ($f in 'RaveScreen.exe', 'Uninstall-Pregame.exe', 'pack_version.json', 'Close-App.ps1', 'speakers\RaveSpeakers.exe') {
    if (-not (Test-Path -LiteralPath (Join-Path $source $f))) { throw "the download is damaged: $f is missing." }
}
$stamp = Get-Content -Raw -LiteralPath (Join-Path $source 'pack_version.json') | ConvertFrom-Json
. (Join-Path $source 'Close-App.ps1')
if ([Environment]::OSVersion.Version.Build -lt 19041) {
    Say 'NOTE: the speakers need Windows 10 version 2004 or newer, so they will not work on this PC. The lights will.'
}

$from = $null      # the 2.x folder, when the install moves out of it
if (-not $Target) {
    $before = Join-Path $env:LOCALAPPDATA 'RaveScreen'
    $new = Join-Path $env:LOCALAPPDATA 'Pregame'
    $had = (Get-ItemProperty -LiteralPath $Key -ErrorAction SilentlyContinue).InstallLocation
    $Target = $new
    if ($had -and (Test-Path -LiteralPath (Join-Path $had 'RaveScreen.exe'))) { $Target = $had }
    elseif (-not (Test-Path -LiteralPath (Join-Path $new 'RaveScreen.exe')) -and (Test-Path -LiteralPath (Join-Path $before 'RaveScreen.exe'))) { $Target = $before }
    if ([IO.Path]::GetFullPath($Target).TrimEnd('\') -eq $before) {
        # a Pregame folder that is not ours is not written into
        if ((Get-ChildItem -LiteralPath $new -Force -ErrorAction SilentlyContinue) -and -not (Test-Path -LiteralPath (Join-Path $new 'installed_files.txt'))) {
            Say "NOTE: $new holds something else, so Pregame stays in $before."
        }
        else { $from = (Get-Item -LiteralPath $before).FullName; $Target = $new }
    }
}
$Target = [IO.Path]::GetFullPath($Target).TrimEnd('\')
$folders = @($Target, $from | Where-Object { $_ })
function Test-In([string]$path) { return [bool]($folders | Where-Object { $path.StartsWith($_ + '\', [StringComparison]::OrdinalIgnoreCase) }) }
$isUpdate = $from -or (Test-Path -LiteralPath (Join-Path $Target 'RaveScreen.exe'))
Say ("{0} Pregame {1} in {2}" -f $(if ($isUpdate) { 'Updating' } else { 'Installing' }), $stamp.label, $Target)

# The sender (RaveScreen.exe --send) runs beside no show: it is asked to end, and starts again with Windows or from the Start menu.
try { [void][Threading.EventWaitHandle]::OpenExisting('Local\RaveScreen.Send.Stop').Set(); Start-Sleep -Seconds 4 } catch {}

# A running show is never closed: the person closes it. Only a RaveScreen that runs from this folder counts.
if (@(Get-Process -Name 'RaveScreen' -ErrorAction SilentlyContinue | Where-Object { $_.Path -and (Test-In $_.Path) })) {
    throw 'Pregame is running. Close it, then run this again.'
}
# the speakers window has its own way to close without a question (only after the check above: it takes the lights along)
$speakers = Join-Path $Target 'speakers'
# Open = the app itself runs, not only one of its helpers. Not told by its window: hidden next to the clock, it has none.
$wasOpen = [bool](Get-CimInstance Win32_Process -Filter "Name='RaveSpeakers.exe'" -ErrorAction SilentlyContinue |
    Where-Object { $_.ExecutablePath -and (Test-In $_.ExecutablePath) -and $_.CommandLine -notmatch ' --(guard|watch|lights)\b' })
Say 'PROGRESS 10'
foreach ($f in $folders) { Close-RaveSpeakers (Join-Path $f 'speakers') }

# ---- files: each one is written whole under another name, then moved into place; the version stamp goes last
$root = (Get-Item -LiteralPath $source).FullName.TrimEnd('\')
$files = @(Get-ChildItem -LiteralPath $source -Recurse -File | ForEach-Object { $_.FullName.Substring($root.Length + 1) })
$list = Join-Path $Target 'installed_files.txt'
$old = @()
if (Test-Path -LiteralPath $list) { $old = @(Get-Content -LiteralPath $list) }

New-Item -ItemType Directory -Force -Path $Target | Out-Null
# the list comes first and names the old files too, so an install cut off half way can still be removed completely
Set-Content -LiteralPath $list -Value @(($files + $old) | Sort-Object -Unique) -Encoding UTF8
$i = 0
foreach ($rel in @($files | Where-Object { $_ -ne 'pack_version.json' }) + 'pack_version.json') {
    Say ('PROGRESS ' + (10 + [int](80 * ($i++) / $files.Count)))
    $dest = Join-Path $Target $rel
    New-Item -ItemType Directory -Force -Path (Split-Path $dest -Parent) | Out-Null
    Copy-Item -LiteralPath (Join-Path $source $rel) -Destination ($dest + '.new') -Force
    Move-Item -LiteralPath ($dest + '.new') -Destination $dest -Force
}
# files an older version had and this one does not (a removed look would otherwise stay in the list of looks)
foreach ($rel in $old) {
    if (-not $rel -or $files -contains $rel -or $rel.Contains('..') -or [IO.Path]::IsPathRooted($rel)) { continue }
    $gone = Join-Path $Target $rel
    if (Test-Path -LiteralPath $gone -PathType Leaf) { Remove-Item -LiteralPath $gone -Force }
    $dir = Split-Path $gone -Parent
    if ($dir -ne $Target -and (Test-Path -LiteralPath $dir) -and -not (Get-ChildItem -LiteralPath $dir -Force)) { Remove-Item -LiteralPath $dir -Force }
}
Set-Content -LiteralPath $list -Value $files -Encoding UTF8
Say "Copied $($files.Count) files."

# ---- the move: what you added yourself comes along, then both are compared, before anything points to the new place
if ($from) {
    $listed = @(Get-Content -LiteralPath (Join-Path $from 'installed_files.txt') -ErrorAction SilentlyContinue)
    $carried = @(Get-ChildItem -LiteralPath $from -Recurse -File -Force | ForEach-Object { $_.FullName.Substring($from.Length + 1) } |
        Where-Object { $listed -notcontains $_ -and $files -notcontains $_ -and $_ -ne 'installed_files.txt' })
    foreach ($rel in $carried) {
        $dest = Join-Path $Target $rel
        New-Item -ItemType Directory -Force -Path (Split-Path $dest -Parent) | Out-Null
        Copy-Item -LiteralPath (Join-Path $from $rel) -Destination $dest -Force
    }
    foreach ($rel in $files + $carried) {
        $was = Join-Path $(if ($files -contains $rel) { $source } else { $from }) $rel
        if ((Get-FileHash -LiteralPath $was).Hash -ne (Get-FileHash -LiteralPath (Join-Path $Target $rel)).Hash) { throw "$rel did not arrive whole in $Target." }
    }
}

# ---- shortcuts: they open the window with the switches, with the lights' circle logo. A "Pregame" shortcut that opens
# something outside this folder is left alone.
$exe = Join-Path $speakers 'RaveSpeakers.exe'
$icon = (Join-Path $Target 'RaveScreen.exe') + ',0'
$shell = New-Object -ComObject WScript.Shell
$startLink = Join-Path ([Environment]::GetFolderPath('Programs')) 'Pregame.lnk'
$deskLink = Join-Path ([Environment]::GetFolderPath('Desktop')) 'Pregame.lnk'
# up to 2.x they were called RaveScreen: ours (into this folder) give way to the new ones, any other of that name stays
$oldStart = Join-Path ([Environment]::GetFolderPath('Programs')) 'RaveScreen.lnk'
$oldDesk = Join-Path ([Environment]::GetFolderPath('Desktop')) 'RaveScreen.lnk'
$oldSend = Join-Path ([Environment]::GetFolderPath('Programs')) 'RaveScreen Send.lnk'
function Test-Ours([string]$path) {
    return ((Test-Path -LiteralPath $path) -and (Test-In $shell.CreateShortcut($path).TargetPath))
}

function Test-Free([string]$path) {
    if (-not (Test-Path -LiteralPath $path)) { return $true }
    $to = $shell.CreateShortcut($path).TargetPath
    return ((-not $to) -or (Test-In $to) -or -not (Test-Path -LiteralPath $to))
}
function New-Link([string]$path, [string]$to = $exe, [string]$arguments = '', [string]$about = 'Pregame lights and speakers') {
    if (-not (Test-Free $path)) { Say "NOTE: $path opens another Pregame, so it was left as it is."; return }
    $l = $shell.CreateShortcut($path)
    $l.TargetPath = $to
    $l.WorkingDirectory = Split-Path $to -Parent
    $l.IconLocation = $icon
    $l.Arguments = $arguments
    $l.Description = $about
    $l.Save()
}

$desk = (Test-Path -LiteralPath $deskLink) -or (Test-Ours $oldDesk)
if (-not $isUpdate) {
    $desk = -not $NoDesktopIcon
}
New-Link $startLink
New-Link (Join-Path ([Environment]::GetFolderPath('Programs')) 'Pregame Send.lnk') (Join-Path $Target 'RaveScreen.exe') '--send' 'Send this computer''s sound to Pregame on the other one'
if ($desk) { New-Link $deskLink }
foreach ($l in $oldStart, $oldDesk, $oldSend) { if (Test-Ours $l) { Remove-Item -LiteralPath $l -Force } }

# ---- the entry in Windows Settings, Apps (this user only)
# Windows Settings opens the small window; an unattended removal runs the script itself
$quiet = 'powershell.exe -NoProfile -ExecutionPolicy Bypass -File "' + (Join-Path $Target 'Uninstall-RaveScreen.ps1') + '" -Silent'
$size = [int](((Get-ChildItem -LiteralPath $Target -Recurse -File | Measure-Object -Property Length -Sum).Sum) / 1KB)
New-Item -Path $Key -Force | Out-Null
$values = @{ DisplayName = 'Pregame'; DisplayVersion = [string]$stamp.label; Publisher = 'Pregame'; InstallLocation = $Target
             DisplayIcon = $icon; UninstallString = ('"' + (Join-Path $Target 'Uninstall-Pregame.exe') + '"'); QuietUninstallString = $quiet }
foreach ($n in $values.Keys) { New-ItemProperty -LiteralPath $Key -Name $n -Value $values[$n] -PropertyType String -Force | Out-Null }
foreach ($n in @{ EstimatedSize = $size; NoModify = 1; NoRepair = 1 }.GetEnumerator()) {
    New-ItemProperty -LiteralPath $Key -Name $n.Key -Value $n.Value -PropertyType DWord -Force | Out-Null
}

# ---- the move, last: what Windows starts by itself points to the new place, then the old folder's own files go
if ($from) {
    foreach ($s in @(('HKCU:\Software\Microsoft\Windows\CurrentVersion\Run', 'RaveScreen Send'), ('HKCU:\Software\Microsoft\Windows\CurrentVersion\RunOnce', 'RaveSpeakers'))) {
        $v = (Get-ItemProperty -LiteralPath $s[0] -ErrorAction SilentlyContinue).($s[1])
        if ($v -and $v.StartsWith('"' + $from + '\', [StringComparison]::OrdinalIgnoreCase)) {
            Set-ItemProperty -LiteralPath $s[0] -Name $s[1] -Value ('"' + $Target + $v.Substring($from.Length + 1))
        }
    }
    try {
        foreach ($rel in $listed + $carried + 'installed_files.txt') {
            if (-not $rel -or $rel.Contains('..') -or [IO.Path]::IsPathRooted($rel)) { continue }
            $gone = Join-Path $from $rel
            if (Test-Path -LiteralPath $gone -PathType Leaf) { Remove-Item -LiteralPath $gone -Force }
        }
        foreach ($d in @(Get-ChildItem -LiteralPath $from -Recurse -Directory -Force | Sort-Object { $_.FullName.Length } -Descending) + (Get-Item -LiteralPath $from)) {
            if (-not (Get-ChildItem -LiteralPath $d.FullName -Force)) { Remove-Item -LiteralPath $d.FullName -Force }
        }
    } catch {}
    if (Test-Path -LiteralPath $from) { Say "NOTE: some old files are still in $from." }
}

Write-Host ''
Write-Host '  Pregame is installed. It is in the Start menu.' -ForegroundColor Green
Say 'PROGRESS 100'
if ($wasOpen -and -not $Silent) {
    Start-Process -FilePath $exe -WorkingDirectory $speakers
}
exit 0
