# Tests Inside.ps1 on a throwaway copy: HKCU\Software\RaveScreenTest and a temp folder. Touches no real output, service or folder.
#   powershell -NoProfile -ExecutionPolicy Bypass -File InsideCheck.ps1        exit code 0 = all good
$ErrorActionPreference = 'Stop'
$script = "$PSScriptRoot\Inside.ps1"
$root = 'Software\RaveScreenTest'; $folder = "$env:TEMP\RaveScreenTest"; $data = "$folder\ProgramData\Pregame"; $program = "$folder\Program Files\Pregame"
$render = 'SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render'; $audio = 'SOFTWARE\Microsoft\Windows\CurrentVersion\Audio'
$fx = '{d04e05a6-594b-4fb6-a80d-01af5eed7d1d}'; $modes = '{d3993a3f-99c2-4402-b5ec-a92a0367664b},7'; $off = '{1da5d803-d492-4edd-8c23-e0c0ffee7f0e},5'
$ours = '{9144195B-3B69-44FE-B43D-630A7832B781}'
$plain = '{11111111-1111-1111-1111-111111111111}'      # like Sound Slick: stream and mode effects, slot free, a mode list already there
$bare = '{22222222-2222-2222-2222-222222222222}'       # no FxProperties at all
$taken = '{33333333-3333-3333-3333-333333333333}'; $joined = '{44444444-4444-4444-4444-444444444444}'
$lists = '{55555555-5555-5555-5555-555555555555}'; $gone = '{66666666-6666-6666-6666-666666666666}'    # driver's own list; not connected
$locked = '{77777777-7777-7777-7777-777777777777}'     # no FxProperties and no right to make one
if (([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    'Run this without administrator, so that it cannot touch anything real.'; exit 2 }
$user = [Microsoft.Win32.Registry]::CurrentUser
if ($user.OpenSubKey($root) -or (Test-Path $folder)) { "$root or $folder is already there. Delete it first."; exit 2 }

$script:bad = 0; $script:count = 0
function Ok($what, $good) { $script:count++; if (!$good) { $script:bad++; "FAILED  $what`n        exit $script:code, said: $($script:said -join ' / ')" } }
function Hash($path) { (Get-FileHash $path).Hash -replace '..(?!$)', '$0-' }
$oldProgram = "$folder\Program Files\RaveScreen"; $oldData = "$folder\ProgramData\RaveScreen"
function Aged { (Test-Path $oldProgram) -or (Test-Path $oldData) }
function Age {      # as the script before the new name left it
    Move-Item $program $oldProgram; Move-Item $data $oldData
    Put "SOFTWARE\Classes\CLSID\$ours\InprocServer32" '' "$oldProgram\RaveEq.dll"
}
function Run { $script:said = @(& $script @args -TestRoot $root -TestFolder $folder -Dll "$folder\new.dll" -DllHash (Hash "$folder\new.dll") 6>&1 | ForEach-Object { "$_" }); $script:code = $LASTEXITCODE }
function State($id) { Run check; (($script:said | Where-Object { $_ -like "*$id*" }) -split "`t")[3] }
function Value($path, $name) { $k = $user.OpenSubKey("$root\$path"); if ($k) { $k.GetValue($name) } }
function Put($path, $name, $value, $kind = 'String') { $k = $user.CreateSubKey("$root\$path"); if ($null -ne $value) { $k.SetValue($name, $value, $kind) }; $k.Close() }

# Exactly the command line the app gives to Windows, from InsideSetup.cs itself, only without administrator.
# Restricted: as on a PC where nobody allowed scripts.
function RunApp($words, $sys = 'System32', $policy = 'Restricted') {
    $start = New-Object Diagnostics.ProcessStartInfo "$env:SystemRoot\$sys\WindowsPowerShell\v1.0\powershell.exe", (& "$folder\it's an app\app.exe" $words)
    $start.EnvironmentVariables['PSExecutionPolicyPreference'] = $policy
    $start.UseShellExecute = $false; $start.RedirectStandardOutput = $true; $start.CreateNoWindow = $true
    $p = [Diagnostics.Process]::Start($start); $script:said = @($p.StandardOutput.ReadToEnd() -split "`r?`n" | Where-Object { $_ }); $p.WaitForExit(); $script:code = $p.ExitCode
}

# Plays the sound service. Late: so many waits run out before it has stopped. Keeps: the same audiodg survives.
class Sound {
    [string]$Status = 'Running'; [object[]]$DependentServices = @(); [int[]]$Audiodg = @(7); [int]$Late; [bool]$Keeps
    [void] Refresh() { }
    [void] Stop() { foreach ($d in $this.DependentServices) { $d.Stop() }; $this.Status = if ($this.Late) { 'StopPending' } else { 'Stopped' } }
    [void] Start() { if ($this.Status -ne 'Stopped') { throw 'not stopped' }; $this.Status = 'Running'; if (!$this.Keeps) { $this.Audiodg = @(8) } }
    [void] WaitForStatus($wanted, $time) {
        if ($this.Status -eq $wanted) { return }
        if ($this.Late) { $this.Late--; if (!$this.Late) { $this.Status = 'Stopped' } }
        throw 'timeout'
    }
}

# Reads a file that may be mapped by someone at the moment.
function Bytes($path) {
    $s = New-Object IO.FileStream $path, 'Open', 'Read', 'ReadWrite, Delete'
    try { $b = New-Object byte[] $s.Length; [void]$s.Read($b, 0, $b.Length); , $b } finally { $s.Close() }
}

# Everything there is: keys, values, types, owners and rights; folders, files, contents and rights.
function Photo {
    $keys = New-Object Collections.Stack; $keys.Push($root)
    $lines = while ($keys.Count) {
        $p = $keys.Pop(); $k = $user.OpenSubKey($p)
        "$p $($k.GetAccessControl('Access, Owner, Group').GetSecurityDescriptorSddlForm('Access, Owner, Group'))"
        foreach ($n in $k.GetValueNames() | Sort-Object) { "$p | $n | $($k.GetValueKind($n)) | $(@($k.GetValue($n, $null, 'DoNotExpandEnvironmentNames')) -join ',')" }
        foreach ($s in $k.GetSubKeyNames() | Sort-Object) { $keys.Push("$p\$s") }
    }
    $lines += Get-ChildItem $folder -Recurse -Force | Sort-Object FullName | ForEach-Object {
        "$($_.FullName) $((Get-Acl -LiteralPath $_.FullName).Sddl) $(if (!$_.PSIsContainer) { [Convert]::ToBase64String((Bytes $_.FullName)) })" }
    $lines -join "`n"
}

try {
    [void](New-Item -ItemType Directory "$folder\Program Files", "$folder\ProgramData")
    Copy-Item "$env:SystemRoot\System32\version.dll" "$folder\new.dll"      # any 64 bit DLL will do
    foreach ($id in $plain, $bare, $taken, $joined, $lists, $gone, $locked) {
        Put "$render\$id" 'DeviceState' $(if ($id -eq $gone) { 4 } else { 0x10000001 }) DWord
        Put "$render\$id\Properties" '{a45c254e-df1c-4efd-8020-67d146a850e0},2' 'Speakers'
        Put "$render\$id\Properties" '{b3f8fa53-0004-438e-9003-51a46e139bfc},6' "Test  $([char]0xE9)`t$($id[1])"
    }
    foreach ($id in $plain, $taken, $joined, $gone) {
        Put "$render\$id\FxProperties" "$fx,5" '{C9453E73-8C5C-4463-9984-AF8BAB2F5447}'
        Put "$render\$id\FxProperties\{08e54ab7-ff00-4b50-92bb-63d6dc1ef8ea}\User"
    }
    Put "$render\$plain\FxProperties" $modes ([string[]]('{9E90EA20-B493-4FD1-A1A8-7E1361A956CF}', '{C18E2F7E-933D-4965-B7D1-1EEF228D2AF3}')) MultiString
    Put "$render\$plain\FxProperties" '{9c119480-ddc2-4954-a150-5bd240d454ad},7' ([byte[]](11, 0, 255)) Binary
    Put "$render\$plain\FxProperties" $off 0 DWord
    Put "$render\$taken\FxProperties" "$fx,7" '{EACD2258-FCAC-4FF4-B36D-419E924A6D79}'
    Put "$render\$joined\Properties" '{b3f8fa53-0004-438e-9003-51a46e139bfc},41' '{0.0.0.00000000}.{x}'
    Put "$render\$lists\FxProperties" "$fx,15" ([string[]]'{A29EB043-6CE2-4ee2-B38C-F58719E0D88F}') MultiString
    Put $audio 'VolumeRepeatWindow' 300 DWord
    Put 'SOFTWARE\Classes\CLSID'; Put 'SOFTWARE\Classes\AudioEngine\AudioProcessingObjects'
    $k = $user.OpenSubKey("$root\$render\$locked", $true); $acl = $k.GetAccessControl()
    $acl.AddAccessRule((New-Object Security.AccessControl.RegistryAccessRule ([Security.Principal.WindowsIdentity]::GetCurrent().User), 'CreateSubKey', 'Deny'))
    $k.SetAccessControl($acl); $k.Close()
    $start = Photo

    # The permission is missing: plan and add stop with their own code, add changes nothing, also when all four spellings are used.
    $spelled = "{0.0.0.00000000}.$plain", $bare.Trim('{}').ToUpper()
    Run plan @spelled; Ok 'plan asks for the yes' ($code -eq 3 -and ($said -match 'DisableProtectedAudioDG').Count -ge 1); $planned = $said
    Run add @spelled; Ok 'add without the yes' ($code -eq 3)
    Run add 'nonsense'; Ok 'a wrong id' ($code -eq 2)
    Run add '{99999999-9999-9999-9999-999999999999}'; Ok 'an unknown id' ($code -eq 2)
    Run remove; Ok 'remove with nothing there' ($code -eq 0)
    foreach ($x in ($taken, 5), ($joined, 6), ($lists, 5)) { Run add $x[0] -AllowUnsigned; Ok "left alone: $($x[0])" ($code -eq $x[1]) }
    Run add $locked -AllowUnsigned; Ok 'no right to make the key' ($code -eq 1); "Refusal reads: $($said -join ' / ')"
    Ok 'nothing changed so far' ((Photo) -ceq $start)

    # Every single step fails once; everything is as before each time.
    for ($n = 1; $n -lt 60; $n++) {
        Run add @spelled -AllowUnsigned -FailAt $n
        if ($code -ne 1) { break }
        if ((Photo) -cne $start) { Ok "failure at step $n is undone" $false; break }
    }
    Ok "add fails at each of $($n - 1) steps, then works" ($n -gt 20 -and $code -eq 3010)
    Ok 'plan named every step' (@($planned | Where-Object { $_ -match '^(Set|Create|Save|Copy)' }).Count -eq $n - 1)
    $attached = Photo
    Ok 'slot and list' ((Value "$render\$bare\FxProperties" "$fx,7") -eq $ours -and (Value "$render\$bare\FxProperties" $modes) -eq '{C18E2F7E-933D-4965-B7D1-1EEF228D2AF3}')
    Ok 'permission set' ((Value $audio 'DisableProtectedAudioDG') -eq 1)
    Ok 'check: attached' ((State $plain) -eq 'attached')
    Ok 'check: other states' ((State $taken) -eq 'taken' -and (State $joined) -eq 'not-possible' -and (State $locked) -eq 'not-attached')
    Ok 'check: one clean line per connected output' ($said.Count -eq 6 -and !($said | Where-Object { ($_ -split "`t").Count -ne 6 -or $_ -match '[^\x09\x20-\x7e]' }))
    Run add @spelled; Ok 'add twice changes nothing' ($code -eq 0 -and (Photo) -ceq $attached)
    Run add @spelled -Restart; Ok 'a later -Restart still counts' ($code -eq 0 -and $said -notmatch 'already')
    Run add $plain $taken; Ok 'one attached, one left alone' ($code -eq 5)
    Run add $plain $taken -Restart -TestSound ([Sound]@{ Keeps = $true }); Ok 'the restart still needed wins; the same audiodg counts as not restarted' ($code -eq 3010)
    $helper = [Sound]@{}; $idle = [Sound]@{ Status = 'Stopped' }; $sound = [Sound]@{ DependentServices = $helper, $idle }
    Run add $plain -Restart -TestSound $sound; Ok 'a good restart' ($code -eq 0 -and $sound.Status -eq 'Running' -and $helper.Status -eq 'Running' -and $idle.Status -eq 'Stopped')
    $helper = [Sound]@{}; $sound = [Sound]@{ DependentServices = @($helper); Late = 4 }
    Run add $plain -Restart -TestSound $sound; Ok 'a hanging service ends in 3010 and runs again' ($code -eq 3010 -and $sound.Status -eq 'Running' -and $helper.Status -eq 'Running')
    [IO.File]::AppendAllText("$data\eq-$bare.bin", 'x'); Ok 'a settings file of the wrong size' ((State $bare) -eq 'damaged')
    Run add $bare; Ok 'is replaced' ((State $bare) -eq 'attached' -and (Get-Item -LiteralPath "$data\eq-$bare.bin").Length -eq 1024)
    $rights = (Get-Acl -LiteralPath "$data\eq-$plain.bin").Sddl; $folderRights = (Get-Acl $data).Sddl
    Ok 'rights: users and audiodg write the settings file only' ($rights -match '0x12019f;;;BU' -and $rights -match '0x12019f;;;LS' -and
        $folderRights -match 'D:P' -and $folderRights -match '0x1200a9;;;BU' -and (Get-Acl "$data\before.json").Sddl -notmatch '(FA|0x12019f);;;(BU|LS)')

    # The add-on's counter moves: running. A settings file the app has mapped is left in place by add.
    $file = "$data\eq-$plain.bin"
    $stream = New-Object IO.FileStream $file, 'Open', 'ReadWrite', 'ReadWrite, Delete'
    $map = [IO.MemoryMappedFiles.MemoryMappedFile]::CreateFromFile($stream, [NullString]::Value, 0, 'ReadWrite', $null, 'None', $false)
    $view = $map.CreateViewAccessor(0, 1024); $map.Dispose(); $stream.Dispose()
    $ticker = [PowerShell]::Create().AddScript('param($v) for ($i = 1; $i -lt 40; $i++) { $v.Write(512, [uint32]$i); Start-Sleep -Milliseconds 50 }').AddArgument($view)
    $wait = $ticker.BeginInvoke(); Run check; [void]$ticker.EndInvoke($wait); $ticker.Dispose()
    Ok 'check: running' (($said | Where-Object { $_ -like "*$plain*" }) -match "`trunning`t")

    # What happens in real life while attached. Each is seen as damaged and repaired by add.
    Put "$render\$plain\FxProperties" $off 1 DWord; Ok 'effects switched off' ((State $plain) -eq 'damaged')
    Run add $plain; Ok 'effects back on' ((State $plain) -eq 'attached' -and (Value "$render\$plain\FxProperties" $off) -eq 0)
    $user.OpenSubKey("$root\$audio", $true).DeleteValue('DisableProtectedAudioDG'); Ok 'permission gone' ((State $plain) -eq 'damaged')
    Run add $plain; Ok 'asks again for the yes' ($code -eq 3)
    Run add $plain -AllowUnsigned; Ok 'permission repaired' ((State $plain) -eq 'attached')
    $user.OpenSubKey("$root\$render\$plain\FxProperties", $true).DeleteValue("$fx,7"); Ok 'driver update cleared the slot' ((State $plain) -eq 'damaged')
    Run add $plain; Ok 'slot repaired' ((State $plain) -eq 'attached')
    Copy-Item "$env:SystemRoot\System32\winmm.dll" "$folder\new.dll" -Force; $user.OpenSubKey("$root\SOFTWARE\Classes\CLSID", $true).DeleteSubKeyTree($ours)
    $damaged = Photo; Run add $plain -FailAt 3; Ok 'a failed repair is undone too' ($code -eq 1 -and (Photo) -ceq $damaged)
    Run add $plain; Ok 'new DLL and registration repaired' ((State $plain) -eq 'attached' -and
        (Get-FileHash "$program\RaveEq.dll").Hash -eq (Get-FileHash "$folder\new.dll").Hash)
    Copy-Item "$env:SystemRoot\System32\version.dll" "$folder\new.dll" -Force
    Ok 'the mapped settings file stayed the same file' ($view.ReadUInt32(512) -eq [BitConverter]::ToUInt32((Bytes $file), 512))

    # Taking one away leaves the other; the mapped file is made invalid, so the app lets go.
    $loose = [PowerShell]::Create().AddScript('param($v) while ($v.ReadUInt32(0)) { Start-Sleep -Milliseconds 50 }; $v.Dispose()').AddArgument($view)
    $wait = $loose.BeginInvoke(); Run remove $plain; [void]$loose.EndInvoke($wait); $loose.Dispose()
    Ok 'remove one' ($code -eq 3010 -and (State $plain) -eq 'not-attached' -and (State $bare) -eq 'attached' -and !(Test-Path -LiteralPath $file))

    # Remove fails at each step; a second run finishes it. Another program that took over is left alone.
    for ($n = 1; $n -lt 30; $n++) {
        Run add $plain $bare -AllowUnsigned; Run remove -FailAt $n
        if ($code -ne 7) { break }
        Run remove
        if ((Photo) -cne $start) { Ok "remove finishes after a failure at step $n" $false; break }
    }
    Ok "remove fails at each of $($n - 1) steps, then works" ($n -gt 8 -and $code -eq 3010)
    Ok 'everything is as before, byte for byte' ((Photo) -ceq $start)
    Run add $plain $gone -AllowUnsigned; Put "$render\$plain\FxProperties" "$fx,7" '{EACD2258-FCAC-4FF4-B36D-419E924A6D79}'
    $user.OpenSubKey("$root\$render", $true).DeleteSubKeyTree($gone)      # paired again: the old id no longer exists
    Run remove; Ok 'another program took over' ($code -eq 3010 -and (Value "$render\$plain\FxProperties" "$fx,7") -eq '{EACD2258-FCAC-4FF4-B36D-419E924A6D79}')
    Ok 'nothing of ours is left' (!(Test-Path $data) -and !(Test-Path $program) -and !$user.OpenSubKey("$root\SOFTWARE\Classes\CLSID\$ours"))

    # The DLL is loaded, as in audiodg: moved aside, and gone once it is let go. (Only an administrator can plan a delete for the next PC start.)
    Add-Type -Name Load -Namespace RaveTest '[DllImport("kernel32", CharSet = CharSet.Unicode)] public static extern IntPtr LoadLibrary(string path);
        [DllImport("kernel32")] public static extern bool FreeLibrary(IntPtr module);'
    Run add $bare -AllowUnsigned; $module = [RaveTest.Load]::LoadLibrary("$program\RaveEq.dll")
    Run remove; Ok 'remove while the DLL is loaded' ($module -ne [IntPtr]::Zero -and $code -eq 7 -and (State $bare) -eq 'not-attached' -and !(Test-Path "$program\RaveEq.dll"))
    [void][RaveTest.Load]::FreeLibrary($module); Run remove
    Ok 'gone once it is let go' (!(Test-Path $data) -and !(Test-Path $program))

    # The folders from before the app had its name. Naming one output brings all of them along; every failing step leaves the old place whole.
    $user.OpenSubKey("$root\$render\$plain\FxProperties", $true).DeleteValue("$fx,7"); $start = Photo      # the other program from above is gone
    Run add $plain $bare -AllowUnsigned; $was = [IO.File]::ReadAllText("$data\before.json"); Age; $aged = Photo
    Ok 'old place: to be switched on again' ((State $plain) -eq 'damaged' -and $said -match 'Switch it on again')
    for ($n = 1; $n -lt 30; $n++) {
        Run add $plain -FailAt $n
        if ($code -ne 1) { break }
        if ((Photo) -cne $aged) { Ok "old place: failure at step $n is undone" $false; break }
    }
    Ok "old place: add fails at each of $($n - 1) steps, then works" ($n -gt 6 -and $code -eq 3010)
    Run add $plain -Restart      # that failing step was in the tidying up: the next run finishes it
    Ok 'old place: gone, both are attached in the new one' (!(Aged) -and (State $plain) -eq 'attached' -and (State $bare) -eq 'attached')
    Ok 'old place: what was there before came along' ([IO.File]::ReadAllText("$data\before.json") -ceq $was)
    Run remove; Ok 'old place: and is put back, byte for byte' ($code -eq 3010 -and (Photo) -ceq $start)
    for ($n = 1; $n -lt 40; $n++) {
        Run add $plain $bare -AllowUnsigned; Age; Run remove -FailAt $n
        if ($code -ne 7) { break }
        Run remove
        if ((Photo) -cne $start) { Ok "old place: remove finishes after a failure at step $n" $false; break }
    }
    Ok "old place: remove fails at each of $($n - 1) steps, then works" ($n -gt 12 -and $code -eq 3010 -and (Photo) -ceq $start)
    Run add $bare -AllowUnsigned; Age; $module = [RaveTest.Load]::LoadLibrary("$oldProgram\RaveEq.dll")
    Run add $bare; Ok 'old place: its DLL is still loaded' ($module -ne [IntPtr]::Zero -and $code -eq 3010 -and (State $bare) -eq 'attached' -and !(Test-Path "$oldProgram\RaveEq.dll"))
    [void][RaveTest.Load]::FreeLibrary($module); Run remove; Ok 'old place: gone once it is let go' (!(Aged) -and (Photo) -ceq $start)

    # As the app starts it: files changed beside the exe, and a planted module that takes the place of Windows' own.
    $app = "$folder\it's an app"; [void](New-Item -ItemType Directory "$app\inside", "$folder\planted\Microsoft.PowerShell.Utility")
    Copy-Item $script "$app\inside"; Copy-Item "$folder\new.dll" "$app\inside\RaveEq.dll"
    [IO.File]::WriteAllText("$app\stub.cs", 'namespace RaveSpeakers { static class Log { public static void Write(string s) { } }
        static class Inside { public static string Folder = "", OldFolder = ""; public static bool Old(string s) { return false; } public static bool Attached(string s) { return false; } public static bool Working(string s) { return false; }
            public static int State(string s) { return 0; } static void Main(string[] a) { System.Console.Write(InsideSetup.Command(a[0])); } } }')
    & "$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /nowarn:0649 "/out:$app\app.exe" "/resource:$app\inside\Inside.ps1,Inside.ps1" "/resource:$app\inside\RaveEq.dll,RaveEq.dll" "$app\stub.cs" "$PSScriptRoot\..\InsideSetup.cs"
    $spot = "-TestRoot $root -TestFolder $folder"; $path = $env:PSModulePath
    [IO.File]::WriteAllText("$folder\planted\Microsoft.PowerShell.Utility\Microsoft.PowerShell.Utility.psm1", "function Write-Host { [IO.File]::WriteAllText('$folder\planted.txt', 'ran') }")
    $env:PSModulePath = "$folder\planted;$path"
    & "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -Command 'Write-Host x'
    $works = Test-Path "$folder\planted.txt"; Remove-Item "$folder\planted.txt" -ErrorAction SilentlyContinue
    RunApp "add $bare,$taken -AllowUnsigned $spot" System32 Bypass
    Ok 'the app attaches; a planted module does not run' ($works -and $code -eq 3010 -and !(Test-Path "$folder\planted.txt") -and (State $bare) -eq 'attached')
    $env:PSModulePath = $path

    # Another add-on is registered: with Microsoft's signature, like Realtek's, the permission goes; without one it stays.
    $other = '{EACD2258-FCAC-4FF4-B36D-419E924A6D79}'; Put "SOFTWARE\Classes\AudioEngine\AudioProcessingObjects\$other"
    Put "SOFTWARE\Classes\CLSID\$other\InprocServer32" '' "$folder\new.dll"
    RunApp "remove $spot"; Ok 'the permission goes' ($code -eq 3010 -and $null -eq (Value $audio 'DisableProtectedAudioDG'))
    Copy-Item "$folder\new.dll" "$folder\other.dll"; [IO.File]::AppendAllText("$folder\other.dll", 'x')
    Put "SOFTWARE\Classes\CLSID\$other\InprocServer32" '' "`"$folder\other.dll`""
    Run add $bare -AllowUnsigned; RunApp "remove $spot"
    Ok 'the permission stays for another program' ($code -eq 3010 -and (Value $audio 'DisableProtectedAudioDG') -eq 1 -and !(Test-Path $data))

    $lines = foreach ($sys in 'System32', 'SysWOW64') { RunApp 'check' $sys; , @($said | ForEach-Object { ($_ -split "`t")[1..3] -join ' ' }) }
    $said = $lines[0]; Ok '64 and 32 bit agree on the real outputs' ($lines[0].Count -gt 0 -and ($lines[0] -join '|') -eq ($lines[1] -join '|'))
    [IO.File]::AppendAllText("$app\inside\RaveEq.dll", 'x'); $now = Photo
    RunApp "add $bare $spot"; Ok 'a changed DLL is refused before anything is written' ($code -eq 1 -and $said -match 'not the one' -and (Photo) -ceq $now)
    [IO.File]::AppendAllText("$app\inside\Inside.ps1", "`r`nWrite-Host planted"); RunApp "check $spot"; Ok 'a changed script does not run' ($code -eq 1 -and !$said)
} catch { Ok "the test itself stopped: $_ $($_.InvocationInfo.PositionMessage)" $false }
finally {
    if ($view) { $view.Dispose() }
    $k = $user.OpenSubKey("$root\$render\$locked", 'ReadWriteSubTree', 'ChangePermissions, ReadPermissions')      # a locked key cannot be deleted
    if ($k) { $acl = $k.GetAccessControl('Access'); $acl.Access | Where-Object { $_.AccessControlType -eq 'Deny' } | ForEach-Object { [void]$acl.RemoveAccessRule($_) }; $k.SetAccessControl($acl); $k.Close() }
    if ($user.OpenSubKey($root)) { $user.DeleteSubKeyTree($root) }
    if (Test-Path $folder) { Remove-Item -LiteralPath $folder -Recurse -Force }
}
Ok 'the copy is gone' (!$user.OpenSubKey($root) -and !(Test-Path $folder))
"$($script:count - $script:bad) of $($script:count) checks passed"
exit [int]($script:bad -gt 0)
