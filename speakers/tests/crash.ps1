# Ends the engine the hard way while it plays, and looks whether everything comes back by itself. Makes sound.
#   & .\tests\crash.ps1 "play 'XB253Q' 60"                       programs must go back to 1
#   & .\tests\crash.ps1 "play 'Sound Slick' 60 only:Voicemeeter" the default output, its volume and mute must come back
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$live = Join-Path $here 'bin\Live.exe'
$out = Join-Path $here 'bin\crash-out.txt'
$beat = New-Object System.Media.SoundPlayer (Join-Path $here 'bin\beat.wav')
function Show-State($title) {
    Add-Content $out "==== $title" -Encoding utf8
    & (Join-Path $here '..\spikes\CaptureTest.exe') devices | Select-String -Pattern '^\*|volume' | ForEach-Object { $_.Line.Trim() } | Add-Content $out -Encoding utf8
    & $live apps | Group-Object { ($_ -split '\s+')[-1] } | ForEach-Object { "$($_.Count) programs at $($_.Name)" } | Add-Content $out -Encoding utf8
}
Set-Content $out "started" -Encoding utf8
$name = [regex]::Match($args[0], "'([^']*)'").Groups[1].Value
$volume = & $live volume $name               # the test turns the speaker down, and cannot put it back once it is killed
Show-State 'before'
$p = Start-Process $live ($args[0] -replace "'", '"') -PassThru -NoNewWindow -RedirectStandardOutput (Join-Path $here 'bin\crash-live.txt')
Start-Sleep 4
$beat.PlayLooping()                       # only now, so that it plays to the output that is the default by then
Start-Sleep 6
Show-State 'playing'
Stop-Process -Id $p.Id -Force
Start-Sleep 4
$beat.Stop()
& $live volume $name $volume | Out-Null
Show-State 'after the kill'
Get-Content (Join-Path $here 'bin\crash-live.txt') | Select-Object -Last 3 | Add-Content $out -Encoding utf8
Add-Content $out '==== done' -Encoding utf8
