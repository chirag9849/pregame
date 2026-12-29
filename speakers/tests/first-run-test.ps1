# first-run.ps1 with a pretend installer and probe: needs no administrator, makes no sound, changes nothing in Windows.
#   & .\tests\first-run-test.ps1
$dir = Join-Path $env:TEMP "ravespeakers-first-run-$PID"
$null = New-Item -ItemType Directory $dir
# Both write what they were asked to do. What goes wrong is in wrong.txt: "<call that starts with this> <exit code, or hang>".
$pretend = @'
$call = "$args"
Add-Content "$PSScriptRoot\calls.txt" $call
if ($args[0] -eq 'state') { "volume`t{1}`tMy screen`t1`t0", "volume`t{2}`tSlow one`t1`t0", "volume`t{3}`tA TV`t1`t0" | Set-Content $args[1] }
foreach ($line in Get-Content "$PSScriptRoot\wrong.txt") {
    $what, $how = $line -split '='
    if ($call -like "$what*") { if ($how -eq 'hang') { Start-Sleep 60 }; "pretend: this goes wrong"; exit [int]$how }
}
"pretend: $call"
exit 0
'@
Set-Content "$dir\Inside.ps1" $pretend; Set-Content "$dir\Probe.ps1" $pretend
$failures = 0
function Case($title, $wrong, $expected, $end, [switch]$Leave) {
    Remove-Item "$dir\calls.txt", "$dir\n.*" -ErrorAction SilentlyContinue
    Set-Content "$dir\wrong.txt" $wrong
    $parent = Start-Process powershell.exe '-NoProfile -Command Start-Sleep 60' -WindowStyle Hidden -PassThru
    $p = Start-Process powershell.exe "-NoProfile -ExecutionPolicy Bypass -File `"$PSScriptRoot\first-run.ps1`" $($parent.Id) `"$dir\n`" screen `"slow,TV`" -Inside `"$dir\Inside.ps1`" -Exe `"$dir\Probe.ps1`" -Limit 6" -WindowStyle Hidden -PassThru
    for ($i = 0; $i -lt 200 -and -not ((Test-Path "$dir\n.first.txt") -and (Select-String ' (ready|end)$' "$dir\n.first.txt" -Quiet)); $i++) { Start-Sleep -Milliseconds 100 }
    $before = @(Get-Content "$dir\calls.txt")
    $from = Get-Date
    if ($Leave) { $parent.Kill() } else { Set-Content "$dir\n.go" '' }
    $ended = $p.WaitForExit(60000)
    $calls = (@(Get-Content "$dir\calls.txt") | Select-Object -Skip 1 | ForEach-Object { $_ -replace ' \S*\\n\.state\.txt', '' }) -join '; '
    $last = (Get-Content "$dir\n.first.txt" -Tail 2) -replace '^\S+ ' -join '; '
    $good = $ended -and $before.Count -eq 1 -and $calls -eq $expected -and $last -eq "$end; end"
    if (-not $good) { $script:failures++ }
    '{0}{1} ({2:0.0} s)' -f $(if ($good) { 'ok    ' } else { 'FAIL  ' }), $title, ((Get-Date) - $from).TotalSeconds
    if (-not $good) { "      asked: $calls"; "      wanted: $expected"; Get-Content "$dir\n.first.txt" | ForEach-Object { "      $_" } }
    if (-not $parent.HasExited) { $parent.Kill() }
}
$one = 'add {1} -Restart; inside screen 5'; $all = "$one; add {2},{3} -Restart; inside slow 2"; $gone = 'NOT good: taken away again'
Case 'all well' @() "$all; put" 'good: it is attached and works'
Case 'one of the others left alone' 'add {2}=5' "$all; put" 'good: it is attached and works'
Case 'not working on the spare screen' 'inside screen=1' "$one; remove -Restart; put" $gone
Case 'not working on the slowest' 'inside slow=1' "$all; remove -Restart; put" $gone
Case 'the installer fails' 'add {1}=1' 'add {1} -Restart; remove -Restart; put' $gone
Case 'the sound service does not come back' 'add {1}=3010' 'add {1} -Restart; remove -Restart; put' $gone
Case 'the probe hangs' 'inside screen=hang' "$one; remove -Restart; put" $gone
Case 'taking away fails, and so once more' @('inside screen=1', 'remove=7') "$one; remove -Restart; remove -Restart; put" $gone
Case 'live.ps1 ends before it says go' @() '' 'nothing was changed' -Leave
Remove-Item $dir -Recurse
"$failures failures"
exit $failures
