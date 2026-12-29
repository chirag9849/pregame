# The only way to start a test on his real speakers. Pauses what he plays and runs DirectTest. A second process, which outlives
# this one and the test, waits until every volume and the Windows output are as they were and plays again what was paused.
#   & .\tests\live.ps1 iFi SONY 'Sound Slick' dry      only turns down and puts back, a few seconds
#   & .\tests\live.ps1 iFi SONY 'Sound Slick' drop
#   & .\tests\live.ps1 iFi SONY 'Sound Slick' drop XB253Q    first-run.ps1 before it, on that spare output first: one administrator click
$exe = Join-Path $PSScriptRoot 'bin\DirectTest.exe'
$preview = 'C:\temp\pregame-tests\preview\app\speakers'

Add-Type -AssemblyName System.Runtime.WindowsRuntime
$null = [Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager, Windows.Media.Control, ContentType = WindowsRuntime]
$asTask = [System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' } | Select-Object -First 1
function Wait-Result($operation, [type]$type) {
    $task = $asTask.MakeGenericMethod($type).Invoke($null, @($operation))
    if (-not $task.Wait(5000)) { throw 'Windows did not answer' }
    $task.Result
}
# Asked for anew each time: a player object from before the test did not work any more after it.
function Get-Players($status) {
    $manager = Wait-Result ([Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager]::RequestAsync()) ([Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager])
    @($manager.GetSessions()) | Where-Object { "$($_.GetPlaybackInfo().PlaybackStatus)" -eq $status }
}

# ---- the second process: live.ps1 resume <process> <notes> <slowest speaker> ----
if ($args[0] -eq 'resume') {
    $parent = [int]$args[1]; $notes = $args[2]; $began = Get-Date
    function Say($text) { Add-Content "$notes.log" "$(Get-Date -Format HH:mm:ss.f) $text" }
    try {
        $null = @(Get-Players 'Playing')                      # it can see the players, or nothing gets paused
        Say 'ready'
        while (-not (Test-Path "$notes.over") -and (Get-Process -Id $parent -ErrorAction SilentlyContinue)) { Start-Sleep -Milliseconds 100 }
        # Stopped half way: the test has to end too, and its own keeper then puts the outputs back.
        if (-not (Test-Path "$notes.over")) { Get-CimInstance Win32_Process -Filter "ParentProcessId=$parent AND Name='DirectTest.exe'" | ForEach-Object { Stop-Process -Id $_.ProcessId -Force; Say 'test ended' } }
        # first-run.ps1 may still be restarting the sound service.
        while ((Test-Path "$notes.go") -and (Get-Process -Id (Get-Content "$notes.go") -ErrorAction SilentlyContinue)) { Start-Sleep -Milliseconds 100 }
        $paused = @(Get-Content "$notes.paused" -ErrorAction SilentlyContinue)
        $folder = Get-ChildItem $env:TEMP -Directory -Filter 'ravespeakers-direct-*' | Where-Object { $_.CreationTime -ge $began -and (Test-Path "$($_.FullName)\state.txt") } | Select-Object -First 1
        for ($i = 0; $folder -and $i -lt 450 -and -not (Test-Path "$($folder.FullName)\back.txt"); $i++) { Start-Sleep -Milliseconds 100 }
        if ($i -eq 450) { Say "outputs NOT as before, his video stays paused: $paused"; return }       # it could be on the wrong speaker, or too loud
        if ($folder) { Say 'outputs as before' }
        for ($i = 0; $paused.Count -and $i -lt 40; $i++) {
            try {
                $left = @(Get-Players 'Paused' | Where-Object { $paused -contains $_.SourceAppUserModelId })
                if (-not $left.Count) { break }
                foreach ($s in $left) { $null = Wait-Result $s.TryPlayAsync() ([bool]) }
            }
            catch { Say $_.Exception.GetBaseException().Message }
            Start-Sleep -Milliseconds 250
        }
        if ($i -eq 40) { Say "STILL PAUSED: $paused" }
        elseif ($paused.Count) {
            Say "plays again: $paused"
            & $exe heard $args[3] | ForEach-Object { Say $_ }
            if ($LASTEXITCODE) {                              # it can lose its sound when the sound service restarts: once more
                foreach ($s in @(Get-Players 'Playing' | Where-Object { $paused -contains $_.SourceAppUserModelId })) {
                    $null = Wait-Result $s.TryPauseAsync() ([bool]); Start-Sleep 1; $null = Wait-Result $s.TryPlayAsync() ([bool]) }
                & $exe heard $args[3] | ForEach-Object { Say $_ }
                if ($LASTEXITCODE) { Say 'NO SOUND: his video has to be loaded again' }
            }
        }
    }
    catch { Say $_.Exception.GetBaseException().Message }
    finally { Say 'end' }
    return
}

# Only the trial copy, and only by asking it to close. Its --close reaches any open copy, so not while his own is open too.
$open = @(Get-Process RaveSpeakers -ErrorAction SilentlyContinue)
if ($open -and -not ($open | Where-Object { -not $_.Path -or (Split-Path $_.Path) -ne $preview })) {
    . "$PSScriptRoot\..\installer\Close-App.ps1"
    try { Close-RaveSpeakers $preview } catch { $_.Exception.Message }
}
if (Get-Process RaveSpeakers, RaveScreen, DirectTest, InsideLive -ErrorAction SilentlyContinue) { 'RaveSpeakers, RaveScreen or a test is open. Nothing was tested.'; exit 3 }
# Always today's sources, never an older test left in bin.
$root = Split-Path $PSScriptRoot
$null = New-Item -ItemType Directory -Force (Split-Path $exe)
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /unsafe /optimize /platform:x64 /nowarn:0649 /main:RaveSpeakers.DirectTest "/out:$exe" "$PSScriptRoot\DirectTest.cs" "$PSScriptRoot\InsideLive.cs" (Get-ChildItem "$root\*.cs", "$root\music\*.cs" -Exclude *Test.cs, Trial.cs).FullName
if ($LASTEXITCODE) { 'The test does not compile. Nothing was tested.'; exit 3 }
$notes = Join-Path $env:TEMP "ravespeakers-live-$PID-$(Get-Date -Format HHmmss)"
# Started by Windows itself, so that whoever ends this process and all it started does not end that one too.
$null = Invoke-CimMethod Win32_Process Create -Arguments @{ CommandLine = "powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File `"$PSCommandPath`" resume $PID `"$notes`" `"$($args[2])`"" }
for ($i = 0; $i -lt 200 -and -not ((Test-Path "$notes.log") -and (Select-String ' ready$' "$notes.log" -Quiet)); $i++) { Start-Sleep -Milliseconds 100 }
if ($i -eq 200) { 'The process that plays his video again did not start. Nothing was paused or tested.'; Set-Content "$notes.over" ''; exit 3 }
$code = 1; $first = $null
if ($args[4]) {
    # The administrator's click comes before the pause. Without it, or if it does not work, the other test still goes on.
    try {
        $first = Start-Process powershell.exe "-NoProfile -ExecutionPolicy Bypass -File `"$PSScriptRoot\first-run.ps1`" $PID `"$notes`" `"$($args[4])`" `"$($args[2]),$($args[1]),$($args[0])`"" -Verb RunAs -WindowStyle Hidden -PassThru
        for ($i = 0; $i -lt 200 -and -not ((Test-Path "$notes.first.txt") -and (Select-String ' (ready|end)$' "$notes.first.txt" -Quiet)); $i++) { Start-Sleep -Milliseconds 100 }
    }
    catch { "first-run.ps1 was not started: $($_.Exception.Message)" }
}
try {
    $asked = @(Get-Players 'Playing')
    Set-Content "$notes.paused" @($asked | ForEach-Object { $_.SourceAppUserModelId })        # before the call, so that it plays again whatever happens
    foreach ($s in $asked) { $null = Wait-Result $s.TryPauseAsync() ([bool]) }
    if ($asked.Count) { Start-Sleep 1 }
    # Some programs say "Playing" for ever. Only what stopped is ours to start again; what still sounds ends the test by itself.
    $still = @(Get-Players 'Playing' | ForEach-Object { $_.SourceAppUserModelId })
    $paused = @(Get-Content "$notes.paused" | Where-Object { $still -notcontains $_ })
    Set-Content "$notes.paused" $paused
    "paused: $paused"
    if ($first -and (Select-String ' ready$' "$notes.first.txt" -Quiet)) {
        Set-Content "$notes.go" $first.Id
        while (Get-Process -Id $first.Id -ErrorAction SilentlyContinue) { Start-Sleep -Milliseconds 100 }       # it watches itself
    }
    & $exe $args[0..3]                                        # does nothing if there is still sound
    $code = $LASTEXITCODE
}
finally { Set-Content "$notes.over" '' }
for ($i = 0; $i -lt 600 -and -not (Select-String ' end$' "$notes.log" -Quiet); $i++) { Start-Sleep -Milliseconds 100 }
if ($first) { "$notes.first.txt"; Get-Content "$notes.first.txt" }
Get-Content "$notes.log"
"exit $code"
exit $code
