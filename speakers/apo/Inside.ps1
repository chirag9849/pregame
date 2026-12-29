# Attaches our equalizer (RaveEq.dll) to chosen outputs inside Windows' sound engine, checks it, takes it away again.
#   Inside.ps1 add <ids> [-AllowUnsigned] [-Restart]     administrator
#   Inside.ps1 remove [ids] [-Restart]                   administrator, no ids = everything
#   Inside.ps1 plan <ids>                                prints what add would change, changes nothing
#   Inside.ps1 check                                     per connected output: output, id, name, state, sound, reason (tab separated)
#     state: attached, not-attached, taken, damaged, not-possible.   sound: running, silent, - (not attached)
# Exit codes: 0 done, 3010 done but the sound service has to restart first, 1 failed and undone, 2 wrong call,
#   3 needs the person's yes (-AllowUnsigned), 4 needs an administrator, 5 an output was left alone (taken, or its effects are off),
#   6 not possible on that output or PC, 7 something could not be put back or deleted yet: run remove again.
# With 3010, 5 or 6 some outputs can be attached and others left alone: ask check. Settings files and positions: CONTRACT.md. Reasons: FACTS.md.
param(
    [Parameter(Position = 0)][string]$Do,
    [Parameter(Position = 1, ValueFromRemainingArguments = $true)][string[]]$Ids,
    [switch]$AllowUnsigned, [switch]$Restart, [string]$Dll, [string]$DllHash,      # the DLL's SHA-256, written AA-BB-...: another file is refused
    [string]$TestRoot, [string]$TestFolder, [int]$FailAt, $TestSound      # InsideCheck.ps1 only: a key under HKCU, a folder, the step that fails, a service
)
$env:PSModulePath = "$PSHOME\Modules"      # or any program could slip its own commands into a run as administrator
$ErrorActionPreference = 'Stop'
if (!$Dll) { $Dll = "$PSScriptRoot\RaveEq.dll" }

$Ours = '{9144195B-3B69-44FE-B43D-630A7832B781}'
$DefaultMode = '{C18E2F7E-933D-4965-B7D1-1EEF228D2AF3}'
$Fx = '{d04e05a6-594b-4fb6-a80d-01af5eed7d1d}'
$Slot = "$Fx,7"
$Modes = '{d3993a3f-99c2-4402-b5ec-a92a0367664b},7'
$Off = '{1da5d803-d492-4edd-8c23-e0c0ffee7f0e},5'
$Joined = '{b3f8fa53-0004-438e-9003-51a46e139bfc},41'
$Render = 'SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render'
$Audio = 'SOFTWARE\Microsoft\Windows\CurrentVersion\Audio'
$Classes = 'SOFTWARE\Classes\CLSID'
$Engine = 'SOFTWARE\Classes\AudioEngine\AudioProcessingObjects'

# Registry64: the real registry also when a 32 bit process started us.
if ($TestRoot) {
    $me = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
    $base = [Microsoft.Win32.RegistryKey]::OpenBaseKey('CurrentUser', 'Registry64').OpenSubKey($TestRoot, $true)
    $programs = "$TestFolder\Program Files"; $common = "$TestFolder\ProgramData"; $boss = $me; $bosses = $me
} else {
    $base = [Microsoft.Win32.RegistryKey]::OpenBaseKey('LocalMachine', 'Registry64')
    $programs = $base.OpenSubKey('SOFTWARE\Microsoft\Windows\CurrentVersion').GetValue('ProgramFilesDir')
    $common = [Environment]::GetFolderPath('CommonApplicationData'); $boss = 'BA'; $bosses = 'S-1-5-32-544', 'S-1-5-18'
}
$programDir = "$programs\Pregame"; $dllPath = "$programDir\RaveEq.dll"
$dataDir = "$common\Pregame"; $before = "$dataDir\before.json"
$oldProgram = "$programs\RaveScreen"; $oldData = "$common\RaveScreen"; $oldBefore = "$oldData\before.json"      # before the app had its name
$folderRights = "O:${boss}D:P(A;OICI;FA;;;SY)(A;OICI;FA;;;$boss)(A;OICI;0x1200a9;;;BU)"
$fileRights = "O:${boss}D:P(A;;FA;;;SY)(A;;FA;;;$boss)(A;;0x12019f;;;BU)(A;;0x12019f;;;LS)"      # LS: the account audiodg runs as

$script:undo = New-Object Collections.ArrayList
$script:left = @(); $script:later = $false; $script:steps = 0

function Fail($code, $text) { $e = New-Object Exception $text; $e.Data['code'] = $code; throw $e }

# Every change goes through here: plan prints it, add can undo it (undo is noted first, so it also covers a half done change).
function Step($text, $action, $undoAction, $undoWith) {
    if ($Do -eq 'plan') { Write-Host $text; return }
    $script:steps++
    if ($FailAt -eq $script:steps) { throw 'Test: this step fails on purpose.' }
    if ($undoAction) { $script:undo.Insert(0, @{ action = $undoAction; with = $undoWith }) }
    & $action
}

# --- registry ---
function Read-Value($path, $name) {
    $k = $base.OpenSubKey($path)
    if (!$k -or $k.GetValueNames() -notcontains $name) { return $null }      # a real null: JSON turns an empty answer into {}
    $v = $k.GetValue($name, $null, 'DoNotExpandEnvironmentNames')
    if ($v -is [byte[]]) { $v = [Convert]::ToBase64String($v) }
    [pscustomobject]@{ name = $name; kind = "$($k.GetValueKind($name))"; value = $v }
}

function Read-Text($path, $name) { @((Read-Value $path $name).value) -join '|' }

# $v empty: take the value away. Asks only for the right to set values, as administrators have no more on an output's key.
function Write-Value($path, $name, $v) {
    $k = $base.OpenSubKey($path, [Microsoft.Win32.RegistryKeyPermissionCheck]::ReadWriteSubTree,
        [Security.AccessControl.RegistryRights]'QueryValues, SetValue')
    if (!$k) { if ($v) { throw "The key $path is gone." } else { return } }
    try {
        if (!$v) { $k.DeleteValue($name, $false); return }
        $data = $v.value
        if ($v.kind -eq 'MultiString') { $data = [string[]]@($data) }
        elseif ($v.kind -in 'Binary', 'None') { $data = [Convert]::FromBase64String($data) }
        elseif ($v.kind -eq 'QWord') { $data = [long]$data }
        $k.SetValue($name, $data, $v.kind)
    } finally { $k.Close() }
}

function Set-Reg($path, $name, $kind, $value) {
    $old = Read-Value $path $name
    if ($old -and $old.kind -eq $kind -and (@($old.value) -join '|') -eq (@($value) -join '|')) { return }
    $new = [pscustomobject]@{ kind = $kind; value = $value }
    $label = if ($name) { $name } else { '(default)' }
    Step "Set value    HKLM\$path  $label = $(@($value) -join '|') ($kind)" { Write-Value $path $name $new } `
        { param($p, $n, $o) Write-Value $p $n $o } @($path, $name, $old)
}

function Use-Native {
    if ('RaveNative' -as [type]) { return }
    $env:TMP = $env:TEMP = $programs      # Add-Type builds there: only administrators can write to it
    Add-Type @'
using System; using System.ComponentModel; using System.Runtime.InteropServices; using Microsoft.Win32.SafeHandles;
public static class RaveNative {
    [DllImport("ntdll")] static extern int RtlAdjustPrivilege(int privilege, [MarshalAs(UnmanagedType.U1)] bool on,
        [MarshalAs(UnmanagedType.U1)] bool thread, [MarshalAs(UnmanagedType.U1)] out bool was);
    [DllImport("ntdll")] static extern int NtDeleteKey(SafeRegistryHandle key);
    [DllImport("advapi32", CharSet = CharSet.Unicode)] static extern int RegCreateKeyExW(SafeRegistryHandle parent, string name, int reserved,
        string type, int options, int rights, IntPtr security, out SafeRegistryHandle key, out int what);
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] public static extern bool MoveFileExW(string from, string to, int flags);
    // Windows lets nobody but itself make keys there. The administrators' restore privilege (18) does it without touching owner or rights.
    public static void Key(SafeRegistryHandle parent, string name, bool delete) {
        bool was; SafeRegistryHandle key; int what;
        RtlAdjustPrivilege(18, true, false, out was);
        try {
            int error = RegCreateKeyExW(parent, name, 0, null, 4, 0x100, IntPtr.Zero, out key, out what);
            if (error != 0) throw new Win32Exception(error);
            using (key) if (delete && NtDeleteKey(key) != 0) throw new Win32Exception(5);
        } finally { bool on; RtlAdjustPrivilege(18, was, false, out on); }
    }
}
'@
}

function Remove-EmptyKey($parent, $name) {
    $k = $base.OpenSubKey("$parent\$name")
    if (!$k) { return }
    $used = $k.ValueCount + $k.SubKeyCount; $k.Close()
    if ($used) { return }
    try { $base.OpenSubKey($parent, $true).DeleteSubKey($name) }
    catch { Use-Native; [RaveNative]::Key($base.OpenSubKey($parent).Handle, $name, $true) }
}

function Add-Key($parent, $name) {
    if ($base.OpenSubKey("$parent\$name")) { return }
    Step "Create key   HKLM\$parent\$name" {
        try { $base.OpenSubKey($parent, $true).CreateSubKey($name).Close() }
        catch { Use-Native; [RaveNative]::Key($base.OpenSubKey($parent).Handle, $name, $false) }
    } { param($p, $n) Remove-EmptyKey $p $n } @($parent, $name)
}

# --- files ---
# Deletes a file. One still in use (the DLL, until the sound service restarts) is moved out of the way and goes at the next PC start.
function Drop-File($path) {
    if (![IO.File]::Exists($path)) { return }
    for ($i = 0; $i -lt 20; $i++) { try { [IO.File]::Delete($path); return } catch { Start-Sleep -Milliseconds 100 } }
    try {
        $old = $path
        if ($path -notlike '*.old') { $old = "$path.$([guid]::NewGuid()).old"; [IO.File]::Move($path, $old) }
        Use-Native
        if ([RaveNative]::MoveFileExW($old, [NullString]::Value, 4)) { $script:later = $true } else { $script:left += $old }
    } catch { $script:left += $path }
}

function Drop-Folder($path) {
    if (![IO.Directory]::Exists($path)) { return }
    if (![IO.Directory]::GetFileSystemEntries($path)) { [IO.Directory]::Delete($path) }
    elseif ($script:later) { Use-Native; [void][RaveNative]::MoveFileExW($path, [NullString]::Value, 4) }      # goes only if empty by then
}

# before.json goes last, and only when nothing else is left: a second run needs it.
function Drop-Place($program, $data) {
    foreach ($f in ($program, 'RaveEq.dll*'), ($data, 'eq-*.bin*')) {
        if ([IO.Directory]::Exists($f[0])) { foreach ($file in [IO.Directory]::GetFiles($f[0], $f[1])) { Step '' { Drop-File $file } } } }
    if ($script:left) { return }
    foreach ($p in "$data\before.json", "$data\before.json.new") { if ([IO.File]::Exists($p)) { Step '' { [IO.File]::Delete($p) } } }
    Drop-Folder $program; Drop-Folder $data
}

function Put-File($path, $bytes, $rights, $text) {
    $old = "$path.$([guid]::NewGuid()).old"
    Step $text {
        if ([IO.File]::Exists($path)) { [IO.File]::Move($path, $old) }
        if ($rights) {
            $security = New-Object Security.AccessControl.FileSecurity
            $security.SetSecurityDescriptorSddlForm($rights)
            $stream = [IO.File]::Create($path, 4096, 'None', $security)
            try { $stream.Write($bytes, 0, $bytes.Length) } finally { $stream.Close() }
        } else { [IO.File]::WriteAllBytes($path, $bytes) }
    } {
        param($p, $o)
        Drop-File $p
        if ([IO.File]::Exists($o)) { [IO.File]::Move($o, $p) }
    } @($path, $old)
}

function Settings-Path($id) { "$dataDir\eq-$id.bin" }

# The 1024 bytes, or nothing if the file is missing, of another size or not ours. The app and the add-on may have it open.
function Read-Settings($id) {
    try { $s = New-Object IO.FileStream (Settings-Path $id), 'Open', 'Read', 'ReadWrite, Delete' } catch { return }
    try { $b = New-Object byte[] 1024; $n = if ($s.Length -eq 1024) { $s.Read($b, 0, 1024) } } finally { $s.Close() }
    if ($n -eq 1024 -and [BitConverter]::ToUInt32($b, 0) -eq 0x51455352 -and [BitConverter]::ToUInt32($b, 4) -eq 1) { , $b }
}

# --- what was there before ---
function Read-Record {
    $record = [pscustomobject]@{ outputs = @(); unsigned = $null }
    foreach ($p in $before, $oldBefore) {
        if (![IO.File]::Exists($p)) { continue }
        $r = [IO.File]::ReadAllText($p) | ConvertFrom-Json
        $record.outputs = @($record.outputs) + @($r.outputs | Where-Object { $_.id -notin $record.outputs.id })
        if (!$record.unsigned) { $record.unsigned = $r.unsigned }
    }
    $record
}

# In one move, so a power cut never leaves half a file.
function Save-Record($record, $text) {
    $old = if ([IO.File]::Exists($before)) { [IO.File]::ReadAllText($before) }
    Step $text {
        [IO.File]::WriteAllText("$before.new", (ConvertTo-Json $record -Depth 6))
        if ($old) { [IO.File]::Replace("$before.new", $before, [NullString]::Value) } else { [IO.File]::Move("$before.new", $before) }
    } {
        param($p, $o)
        [IO.File]::Delete("$p.new")
        if ($o) { [IO.File]::WriteAllText($p, $o) } else { [IO.File]::Delete($p) }
    } @($before, $old)
}

function Read-Before($o) {
    $path = "$Render\$($o.id)"; $k = $base.OpenSubKey("$path\FxProperties"); $here = [bool]$k
    $values = @(if ($k) { foreach ($n in $k.GetValueNames()) {
        if ($o.slot -ne $Ours -or $n -notin $Slot, $Modes, $Off) { Read-Value "$path\FxProperties" $n } } })      # never save our own as "before"
    if (!$k) { $k = $base.OpenSubKey($path) }
    [pscustomobject]@{ id = $o.id; name = $o.name; key = $here; values = $values
        rights = $k.GetAccessControl('Access, Owner, Group').GetSecurityDescriptorSddlForm('Access, Owner, Group') }
}

# before.json decides what an administrator writes back, so a folder someone else prepared is not trusted.
function Check-Folder {
    foreach ($d in $dataDir, $oldData) {
        if (![IO.Directory]::Exists($d)) { continue }
        $owner = [IO.Directory]::GetAccessControl($d).GetOwner([Security.Principal.SecurityIdentifier]).Value
        if ($owner -notin $bosses) { Fail 1 "The folder $d was made by another program. Rename or delete it, then try again. Nothing was changed." }
    }
}

function Make-Folder {
    if ([IO.Directory]::Exists($dataDir)) { return }
    Step "Create folder $dataDir (only administrators may change it)" {
        $security = New-Object Security.AccessControl.DirectorySecurity
        $security.SetSecurityDescriptorSddlForm($folderRights)
        [void][IO.Directory]::CreateDirectory($dataDir, $security)
    } { param($p) Drop-Folder $p } @($dataDir)
    if ($Do -ne 'plan') { Check-Folder }
}

# --- looking ---
function Is-Empty($clsid) { !$clsid -or $clsid -eq '{00000000-0000-0000-0000-000000000000}' }

function Clean-Id($text) {
    if ($text -notmatch '^(\{0\.0\.0\.00000000\}\.)?\{?([0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12})\}?$') {
        Fail 2 "'$text' is not the id of a sound output. Nothing was changed." }
    '{' + $Matches[2].ToLower() + '}'
}

function Look($id, $record) {
    $key = $base.OpenSubKey("$Render\$id")
    if (!$key) { return }
    $path = "$Render\$id\FxProperties"
    $o = @{ id = $id; connected = ($key.GetValue('DeviceState') -band 15) -eq 1; refuse = 0; why = ''
        slot = Read-Text $path $Slot; known = @($record.outputs | Where-Object { $_.id -eq $id }).Count -gt 0
        off = (Read-Text $path $Off) -notin '', '0'; joined = [bool](Read-Value "$Render\$id\Properties" $Joined)
        name = ('{0} ({1})' -f (Read-Text "$Render\$id\Properties" '{a45c254e-df1c-4efd-8020-67d146a850e0},2'),
            (Read-Text "$Render\$id\Properties" '{b3f8fa53-0004-438e-9003-51a46e139bfc},6')) -replace '\s+', ' ' -replace '[^\x20-\x7e]', '?' }
    $modern = @(5, 6 | Where-Object { !(Is-Empty (Read-Text $path "$Fx,$_")) })
    $old = @(1, 2 | Where-Object { !(Is-Empty (Read-Text $path "$Fx,$_")) })
    $lists = @(13, 14, 15 | Where-Object { !(Is-Empty (Read-Text $path "$Fx,$_")) })
    if ($o.slot -eq $Ours) {
        $o.state = 'damaged'
        if ($o.joined) { $o.why = 'Windows has joined this Bluetooth device with its microphone and now skips the equalizer.'; $o.refuse = 6 }
        elseif ($lists) { $o.why = 'The sound driver now uses its own list of effects, so Windows may skip the equalizer.'; $o.refuse = 5 }
        elseif ((Read-Text $Audio 'DisableProtectedAudioDG') -ne '1') {
            $o.why = 'Windows no longer allows the equalizer: another program took that permission away. Attach it again to repair it.' }
        elseif ($o.off) { $o.why = 'Windows has switched the sound effects of this output off. Attach the equalizer again to repair it.' }
        elseif ((Read-Text "$Classes\$Ours\InprocServer32" '') -eq "$oldProgram\RaveEq.dll") {
            $o.why = 'The equalizer is from before the update. Switch it on again.' }
        elseif (![IO.File]::Exists($dllPath) -or (Read-Text "$Classes\$Ours\InprocServer32" '') -ne $dllPath -or !$base.OpenSubKey("$Engine\$Ours")) {
            $o.why = 'Parts of the equalizer are missing. Attach it again to repair it.' }
        elseif ((Read-Text $path $Modes) -notmatch $DefaultMode -or !(Read-Settings $id)) {
            $o.why = 'The settings of the equalizer for this output are missing. Attach it again to repair it.' }
        else { $o.state = 'attached' }
    }
    elseif (!(Is-Empty $o.slot)) {
        $by = Read-Text "$Engine\$($o.slot)" 'FriendlyName'
        $o.state = 'taken'; $o.refuse = 5; $o.why = "Another program or driver already has this place: $(if ($by) { $by } else { $o.slot })."
    }
    elseif ($o.joined) {
        $o.state = 'not-possible'; $o.refuse = 6
        $o.why = 'Windows has joined this Bluetooth device with its microphone and skips equalizers there.'
    }
    elseif ($lists -or ($old -and !$modern)) {
        $o.state = 'taken'; $o.refuse = 5; $o.why = 'The sound driver of this output brings its own effects, and ours could switch them off.'
    }
    elseif ($o.known) { $o.state = 'damaged'; $o.why = 'Windows or a driver update has removed the equalizer. Attach it again to repair it.' }
    else {
        $o.state = 'not-attached'
        if ($o.off) { $o.refuse = 5; $o.why = 'Sound enhancements are off for this output. Turn them on in the Windows sound settings first.' }
    }
    $o
}

function Our-Outputs { $base.OpenSubKey($Render).GetSubKeyNames() | Where-Object { (Read-Text "$Render\$_\FxProperties" $Slot) -eq $Ours } }

# Another sound add-on that Microsoft did not sign would stop with the permission. Drivers like Realtek's are signed by Microsoft.
function Needed-ByOthers {
    foreach ($id in $base.OpenSubKey($Engine).GetSubKeyNames()) {
        $file = [Environment]::ExpandEnvironmentVariables((Read-Text "$Classes\$id\InprocServer32" '')).Trim('"')
        $file = [IO.Path]::Combine([Environment]::SystemDirectory, $file)      # a bare name means there
        if ($id -eq $Ours -or ![IO.File]::Exists($file)) { continue }
        $signed = Get-AuthenticodeSignature -LiteralPath $file
        if ($signed.Status -ne 'Valid' -or $signed.SignerCertificate.Subject -notmatch 'O=Microsoft Corporation') { return $true }
    }
    $false
}

# --- the four jobs ---
function Check {
    $record = try { Read-Record } catch { $null }
    $list = @($base.OpenSubKey($Render).GetSubKeyNames() | ForEach-Object { Look $_ $record } | Where-Object { $_.connected })
    $first = @{}
    foreach ($o in $list) { $b = if ($o.slot -eq $Ours) { Read-Settings $o.id }; if ($b) { $first[$o.id] = [BitConverter]::ToUInt32($b, 512) } }
    if ($first.Count) { Start-Sleep -Milliseconds 400 }
    foreach ($o in $list) {
        # The add-on counts the blocks it handles: proof that audiodg has it loaded, without being an administrator.
        $b = if ($first.ContainsKey($o.id)) { Read-Settings $o.id }
        $sound = if (!$b) { '-' } elseif ([BitConverter]::ToUInt32($b, 512) -ne $first[$o.id]) { 'running' } else { 'silent' }
        Write-Host ('output', $o.id, $o.name, $o.state, $sound, $o.why -join "`t")
    }
    0
}

function Add-Outputs {
    if (!$Ids) { Fail 2 'Name at least one sound output.' }
    if ([Microsoft.Win32.Registry]::GetValue('HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Session Manager\Environment',
        'PROCESSOR_ARCHITECTURE', '') -ne 'AMD64') { Fail 6 'The equalizer needs a 64 bit Windows on an Intel or AMD processor. Nothing was changed.' }
    Check-Folder
    $dllBytes = if ([IO.File]::Exists($Dll)) { [IO.File]::ReadAllBytes($Dll) }
    $good = $dllBytes -and $dllBytes.Length -gt 1024 -and $dllBytes[0] -eq 77 -and $dllBytes[1] -eq 90
    if ($good) { $at = [BitConverter]::ToInt32($dllBytes, 60); $good = $at -gt 0 -and $at + 6 -lt $dllBytes.Length -and [BitConverter]::ToUInt16($dllBytes, $at + 4) -eq 0x8664 }
    # These bytes are the ones written to Program Files later, so checking them here is enough.
    $text = if (!$good) { "The file $Dll is missing or is not a 64 bit DLL." }
    elseif ($DllHash -and [BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash($dllBytes)) -ne $DllHash) {
        "The file $Dll is not the one that belongs to this app." }
    if ($text) {
        if ($Do -eq 'plan') { Write-Host "Note: $text Until it is there, add stops here and changes nothing." } else { Fail 1 "$text Nothing was changed." }
    }
    $record = Read-Record
    $code = 0
    $todo = @(foreach ($id in $Ids) {
        $o = Look $id $record
        if (!$o) { Fail 2 "This PC has no sound output with the id $id. Nothing was changed." }
        if ($o.refuse) { Write-Host "$($o.name): left alone. $($o.why)"; $code = $o.refuse } else { $o }
    })
    if (!$todo) { return $code }
    $unsigned = Read-Value $Audio 'DisableProtectedAudioDG'
    if ("$($unsigned.value)" -ne '1' -and !$AllowUnsigned) {
        if ($Do -ne 'plan') { Fail 3 'Windows has to be told to accept sound add-ons without a Microsoft signature. That needs your yes first. Nothing was changed.' }
        Write-Host 'Note: the change to DisableProtectedAudioDG below is only made after the person said yes.'
        $code = 3
    }

    # 1. Remember what is there now. An output already in the file keeps its first entry.
    Make-Folder
    $new = @($todo | Where-Object { !$_.known } | ForEach-Object { Read-Before $_ })
    $setUnsigned = "$($unsigned.value)" -ne '1'
    if ($new -or ($setUnsigned -and !$record.unsigned) -or [IO.File]::Exists($oldBefore)) {
        $record.outputs = @($record.outputs) + $new
        if ($setUnsigned -and !$record.unsigned) { $record.unsigned = [pscustomobject]@{ was = $unsigned } }
        Save-Record $record "Save file    $before (what was there before, for: $(@($new.name) -join ', '))"
    }

    # 2. The DLL, and telling Windows about it.
    if (![IO.Directory]::Exists($programDir)) {
        Step "Create folder $programDir" { [void][IO.Directory]::CreateDirectory($programDir) } { param($p) Drop-Folder $p } @($programDir) }
    if (!$dllBytes -or ![IO.File]::Exists($dllPath) -or [Convert]::ToBase64String([IO.File]::ReadAllBytes($dllPath)) -ne [Convert]::ToBase64String($dllBytes)) {
        Put-File $dllPath $dllBytes $null "Copy file    $Dll to $dllPath" }
    Add-Key $Classes $Ours
    Set-Reg "$Classes\$Ours" '' String 'Pregame Equalizer'
    Add-Key "$Classes\$Ours" 'InprocServer32'
    Set-Reg "$Classes\$Ours\InprocServer32" '' String $dllPath
    Set-Reg "$Classes\$Ours\InprocServer32" 'ThreadingModel' String 'Both'
    Add-Key $Engine $Ours
    foreach ($v in ('FriendlyName', 'Pregame Equalizer'), ('Copyright', 'Pregame'), ('MajorVersion', 1), ('MinorVersion', 0), ('Flags', 15),
        ('MinInputConnections', 1), ('MaxInputConnections', 1), ('MinOutputConnections', 1), ('MaxOutputConnections', 1), ('MaxInstances', -1),
        ('NumAPOInterfaces', 1), ('APOInterface0', '{FD7F2B29-24D0-4B5C-B177-592C39F9CA10}')) {
        Set-Reg "$Engine\$Ours" $v[0] $(if ($v[1] -is [int]) { 'DWord' } else { 'String' }) $v[1] }
    if ($setUnsigned) { Set-Reg $Audio 'DisableProtectedAudioDG' DWord 1 }

    # 3. The outputs. The slot comes last: only then does Windows see us.
    $empty = New-Object byte[] 1024
    [BitConverter]::GetBytes([uint32]0x51455352).CopyTo($empty, 0); $empty[4] = 1
    foreach ($id in @($todo.id) + @(Our-Outputs) | Select-Object -Unique) {      # all of them: they share the DLL, which looks only in the new folder
        if (!(Read-Settings $id)) {
            Put-File (Settings-Path $id) $empty $fileRights "Create file  $(Settings-Path $id) (1024 bytes, users and the sound engine may write it)" }
    }
    foreach ($o in $todo) {
        $path = "$Render\$($o.id)\FxProperties"
        Add-Key "$Render\$($o.id)" 'FxProperties'
        Set-Reg $path $Modes MultiString @($DefaultMode)
        if ($o.off) {
            $was = @($record.outputs | Where-Object { $_.id -eq $o.id })[0].values | Where-Object { $_.name -eq $Off }
            Step "Put back     HKLM\$path  $Off (Windows had switched the effects off)" { Write-Value $path $Off $was } `
                { param($p, $n, $v) Write-Value $p $n $v } @($path, $Off, (Read-Value $path $Off))
        }
        Set-Reg $path $Slot String $Ours
    }
    if ($Do -eq 'plan') { Write-Host 'Then the Windows sound service has to restart once (a moment of silence in every program).'; return $code }
    if (!$script:steps -and !$Restart) { Write-Host 'Everything was already attached. Nothing was changed.'; return $code }
    $script:undo.Clear()
    $done = Finish-Restart
    Get-ChildItem -LiteralPath $programDir, $dataDir -Filter '*.old' | ForEach-Object { Drop-File $_.FullName }
    # The new folder has all of it now. What cannot go yet goes with the next add or remove: the equalizer is attached all the same.
    try { Drop-File $oldBefore; Drop-Place $oldProgram $oldData } catch { Write-Host $_.Exception.Message }
    foreach ($o in $todo) { Write-Host "$($o.name): the equalizer is attached." }
    if ($code -and $done -ne 3010) { $code } else { $done }
}

function Remove-Outputs {
    Check-Folder
    $record = Read-Record
    if ([IO.File]::Exists($oldBefore)) {
        Make-Folder
        Save-Record $record
        Step '' { [IO.File]::Delete($oldBefore) }
    }
    $attached = @(Our-Outputs)
    $known = @($record.outputs | ForEach-Object { $_.id })
    $list = if ($Ids) { $Ids } else { $attached + $known | Sort-Object -Unique }
    $files = @()
    foreach ($id in $list) {
        if ($id -notin $attached -and $id -notin $known) { Write-Host "$id is not attached. Nothing to do."; continue }
        $path = "$Render\$id\FxProperties"
        $entry = @($record.outputs | Where-Object { $_.id -eq $id })[0]
        $now = Read-Text $path $Slot
        $name = if ($entry) { $entry.name } else { $id }
        if ($now -ne $Ours -and !(Is-Empty $now)) { Write-Host "${name}: another program uses this place now, so its setting was left alone." }
        else {
            # Only what is still ours. The slot goes last, so a second run after a failure still knows the rest was ours.
            $mine = @(if ($now -eq $Ours -and (Read-Text $path $Off) -notin '', '0') { $Off }      # Windows sets this after ten failures of an add-on
                if ((Read-Text $path $Modes) -eq $DefaultMode) { $Modes }
                if ($now -eq $Ours) { $Slot })
            foreach ($n in $mine) { Step '' { Write-Value $path $n ($entry.values | Where-Object { $_.name -eq $n }) } }
            if ($entry -and !$entry.key) { Step '' { Remove-EmptyKey "$Render\$id" 'FxProperties' } }
        }
        foreach ($file in (Settings-Path $id), "$oldData\eq-$id.bin") {
            if (![IO.File]::Exists($file)) { continue }
            $files += $file
            Step '' {      # an invalid file: the app lets go of it within a moment, the sound engine at the restart
                try { $s = New-Object IO.FileStream $file, 'Open', 'Write', 'ReadWrite, Delete'; $s.Write((New-Object byte[] 4), 0, 4); $s.Close() } catch { }
            }
        }
        if ($entry) {
            $record.outputs = @($record.outputs | Where-Object { $_.id -ne $id })
            Save-Record $record
        }
        Write-Host "${name}: the equalizer is taken away."
    }
    $last = !$record.outputs -and !(Our-Outputs)
    if ($last) {
        if ($record.unsigned -and (Read-Text $Audio 'DisableProtectedAudioDG') -eq '1') {
            if (Needed-ByOthers) { Write-Host 'Windows keeps accepting unsigned sound add-ons, because another program has one.' }
            else { Step '' { Write-Value $Audio 'DisableProtectedAudioDG' $record.unsigned.was } } }
        foreach ($parent in $Classes, $Engine) {
            if ($base.OpenSubKey("$parent\$Ours")) { Step '' { $base.OpenSubKey($parent, $true).DeleteSubKeyTree($Ours) } } }
    }
    $done = if ($script:steps -or $Restart) { Finish-Restart } else { 0 }
    foreach ($f in $files) { Step '' { Drop-File $f } }
    if ($last) { Drop-Place $oldProgram $oldData; Drop-Place $programDir $dataDir }
    if (!$script:steps) { Write-Host 'The equalizer is not attached anywhere. Nothing was changed.' }
    if ($script:left) { $script:left | ForEach-Object { Write-Host "Still in use, could not be deleted yet: $_" }; return 7 }
    if ($script:later) { Write-Host 'A file still in use is deleted when the PC starts next time.' }
    $done
}

# 0: Windows has it now. 3010: it still needs the restart.
function Finish-Restart {
    if (!$Restart) { Write-Host 'Windows picks this up after its sound service restarts. That was not done.'; return 3010 }
    if ($TestRoot -and !$TestSound) { return 0 }
    $sound = if ($TestSound) { $TestSound } else { Get-Service audiosrv }
    $running = { if ($TestSound) { $TestSound.Audiodg } else { [Diagnostics.Process]::GetProcessesByName('audiodg') | ForEach-Object { $_.Id } } }
    $old = @(& $running)
    $all = @($sound) + @($sound.DependentServices | Where-Object { $_.Status -eq 'Running' })      # Stop takes these along
    $hung = $false
    # Every wait has an end and then says so (tests\first-run.ps1 gives up after 90 silent seconds), and whatever stopped is started again, also when it stops late.
    try { $sound.Stop(); $sound.WaitForStatus('Stopped', [TimeSpan]::FromSeconds(30)) }
    catch { $hung = $true; Write-Host "The Windows sound service did not stop: $($_.Exception.Message)" }
    foreach ($s in $all) {
        for ($i = 0; $i -lt 20; $i++) {
            try {
                $s.Refresh()
                if ($s.Status -eq 'Stopped') { $s.Start() }
                $s.WaitForStatus('Running', [TimeSpan]::FromSeconds(2))
                break
            } catch { Start-Sleep -Seconds 1 }
        }
        if ($i -eq 20) { Write-Host "$($s.DisplayName) does not start." }
    }
    # The same audiodg as before still has the old state.
    for ($i = 0; $i -lt 10 -and !$hung; $i++) {
        if (!(& $running | Where-Object { $_ -in $old }) -and !($all | Where-Object { $_.Status -ne 'Running' })) { return 0 }
        Start-Sleep -Milliseconds 500
    }
    Write-Host 'The Windows sound service did not restart properly. Please restart the PC.'
    3010
}

try {
    if ($Do -notin 'add', 'remove', 'check', 'plan') { Fail 2 'Say what to do: add, remove, check or plan.' }
    $Ids = @($Ids | ForEach-Object { $_ -split '[,\s]+' } | Where-Object { $_ } | ForEach-Object { Clean-Id $_ } | Select-Object -Unique)
    if (!$TestRoot -and $Do -in 'add', 'remove' -and !([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
        [Security.Principal.WindowsBuiltInRole]::Administrator)) { Fail 4 'This needs an administrator. Nothing was changed.' }
    $code = switch ($Do) { 'check' { Check } 'remove' { Remove-Outputs } default { Add-Outputs } }
} catch {
    $e = $_.Exception
    while ($e.InnerException -and !$e.Data['code']) { $e = $e.InnerException }
    $code = $e.Data['code']
    Write-Host $e.Message
    if (!$code -and $Do -eq 'remove') { $code = 7; Write-Host 'The equalizer was not taken away completely. Please run this again.' }
    elseif ($Do -eq 'add' -and $script:steps) {
        $code = 1; $failed = $false
        foreach ($u in $script:undo) {
            if (($failed -or $script:left) -and $u.with[0] -in $before, $dataDir) { continue }      # still needed to finish the job later
            $with = $u.with
            try { & $u.action @with } catch { $failed = $true; Write-Host $_.Exception.Message }
        }
        if ($failed -or $script:left) { $code = 7; Write-Host 'Not everything could be put back. Run remove to finish it.' }
        else { Write-Host 'It did not work. Everything was put back as it was.' }
    }
    elseif (!$code) { $code = 1 }
}
exit $code
