# Used by the installer and the uninstaller. Keep this file ASCII only.
# Asks a RaveSpeakers that runs from $Dir to close, with its lights, and waits for it and for its --guard helper.
# It is never killed: while closing it puts the volume of other programs back.
function Close-RaveSpeakers([string]$Dir) {
    $left = 0
    for ($i = 0; ; $i++) {
        $p = @(Get-Process -Name 'RaveSpeakers' -ErrorAction SilentlyContinue |
            Where-Object { $_.Path -and $_.Path.StartsWith($Dir + '\', [StringComparison]::OrdinalIgnoreCase) })
        if (-not $p) { return }
        if ($p.Count -lt $left) { $i = 0 }      # the app has ended: its helper gets the same 10 s
        $left = $p.Count
        if ($i -ge 50) { throw 'Pregame is still open. Right-click its icon next to the clock, choose Quit, then try again.' }
        # its own --close skips the "close?" question; again every 2 s, in case the window was not open yet
        if ($i % 10 -eq 0) { Start-Process -FilePath (Join-Path $Dir 'RaveSpeakers.exe') -ArgumentList '--close' -Wait }
        Start-Sleep -Milliseconds 200
    }
}
