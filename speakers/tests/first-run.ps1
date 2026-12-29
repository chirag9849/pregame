# The first real run of our equalizer inside Windows. Started once, as administrator, by live.ps1, before it pauses anything:
# this then waits for <notes>.go, so the administrator's click costs no silence.
# On the spare output first; only if it works there, on the others. Two processes: the second does the work, this one watches it.
# After an error, 90 s without progress, or when live.ps1 is gone, everything is taken away again. In every case the sound service
# runs, and the volumes and the Windows output are as before, when "end" is written to <notes>.first.txt.
#   first-run.ps1 <process of live.ps1> <notes> <spare output> <slowest speaker>,<others>
param([int]$Parent, [string]$Notes, [string]$Spare, [string]$Others, [switch]$Work, [switch]$Away,
    [string]$Inside = "$PSScriptRoot\..\apo\Inside.ps1", [string]$Exe = "$PSScriptRoot\bin\InsideLive.exe", [int]$Limit = 90)      # these three: tests\first-run-test.ps1 only
$ErrorActionPreference = 'Stop'
$log = "$Notes.first.txt"; $state = "$Notes.state.txt"
function Say($text) {
    for ($i = 0; ; $i++) { try { Add-Content $log "$(Get-Date -Format HH:mm:ss.f) $text"; return } catch { if ($i -eq 20) { throw }; Start-Sleep -Milliseconds 50 } }      # someone is reading it
}
function Ids($names) {
    $lines = Get-Content $state | Where-Object { $_ -like "volume`t*" } | ForEach-Object { , ($_ -split "`t") }
    @(foreach ($name in $names -split ',') {
        $found = @($lines | Where-Object { $_[2].IndexOf($name, [StringComparison]::OrdinalIgnoreCase) -ge 0 })
        if ($found.Count -ne 1) { throw "$($found.Count) outputs are called $name" }
        $found[0][1]
    }) -join ','
}

if ($Away) {
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $Inside remove -Restart | ForEach-Object { Say "  $_" }
    exit $LASTEXITCODE
}
if ($Work) {
    function Attach($names) {
        & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $Inside add (Ids $names) -Restart | ForEach-Object { Say "  $_" }
        if ($LASTEXITCODE -notin 0, 5, 6) { throw "Inside.ps1 add ended with $LASTEXITCODE" }      # 5, 6: one was left alone. The probe tells whether it matters
    }
    function Probe($name, $seconds) {
        & $Exe inside $name $seconds | ForEach-Object { Say "  $_" }
        if ($LASTEXITCODE) { throw "It does not work on $name" }
    }
    try {
        Say "add to $Spare"; Attach $Spare
        Say "try on $Spare"; Probe $Spare 5
        Say "add to $Others"; Attach $Others
        $slowest = ($Others -split ',')[0]
        Say "try on $slowest"; Probe $slowest 2
        exit 0
    }
    catch { Say $_.Exception.Message; exit 1 }
}

# Runs this script's -Work or -Away in its own process, and ends it when it stops writing to the log, or when $while no longer holds.
function Watch($job, $while) {
    $p = Start-Process powershell.exe "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" $Parent `"$Notes`" `"$Spare`" `"$Others`" $job -Inside `"$Inside`" -Exe `"$Exe`"" -WindowStyle Hidden -PassThru
    $null = $p.Handle                                        # or its exit code is not kept
    $since = Get-Date
    while (-not $p.WaitForExit(200)) {
        $last = (Get-Item $log).LastWriteTime; if ($last -gt $since) { $since = $last }
        $why = if (((Get-Date) - $since).TotalSeconds -gt $Limit) { "$Limit s without progress" } elseif (-not (& $while)) { 'live.ps1 is gone' }
        if ($why) { Say $why; taskkill.exe /PID $p.Id /T /F | Out-Null; return 1 }
    }
    $p.ExitCode
}

$began = $false; $ok = $false
try {
    & $Exe state $state | ForEach-Object { Say "  $_" }
    $null = Ids "$Spare,$Others"
    if (-not (Test-Path $Inside)) { throw "$Inside is missing" }
    $live = { [bool](Get-Process -Id $Parent -ErrorAction SilentlyContinue) }
    Say 'ready'
    for ($i = 0; $i -lt 600 -and -not (Test-Path "$Notes.go"); $i++) { if (-not (& $live)) { throw 'live.ps1 is gone' }; Start-Sleep -Milliseconds 100 }
    if ($i -eq 600) { throw 'live.ps1 did not say go' }
    $began = $true
    $ok = (Watch '-Work' $live) -eq 0
}
catch { Say $_.Exception.Message }
finally {
    if ($began) {
        if (-not $ok) {
            for ($i = 0; $i -lt 2; $i++) {
                Say 'take everything away'
                try { $code = Watch '-Away' { $true } } catch { $code = $_.Exception.Message }
                Say "Inside.ps1 remove ended with $code"
                if ($code -eq 0) { break }
            }
        }
        foreach ($name in 'AudioEndpointBuilder', 'audiosrv') {
            try {
                for ($i = 0; $i -lt 30 -and (Get-Service $name).Status -ne 'Running'; $i++) { try { Start-Service $name } catch { Say $_.Exception.Message }; Start-Sleep 1 }
                Say "$name $((Get-Service $name).Status)"
            } catch { Say $_.Exception.Message }
        }
        for ($i = 0; $i -lt 5; $i++) {
            try { & $Exe put $state | ForEach-Object { Say "  $_" }; if (-not $LASTEXITCODE) { break } } catch { Say $_.Exception.Message }
            Start-Sleep 1
        }
    }
    Say $(if ($ok) { 'good: it is attached and works' } elseif ($began) { 'NOT good: taken away again' } else { 'nothing was changed' })
    Say 'end'
}
