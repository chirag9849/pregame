# Builds tests\bin\Live.exe, the real engine without the window.
Set-Location (Split-Path -Parent $PSScriptRoot)
$src = (Get-ChildItem *.cs, music\*.cs -Exclude *Test.cs, Trial.cs).FullName
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /unsafe /optimize /platform:x64 /nowarn:0649 /main:RaveSpeakers.Live /out:tests\bin\Live.exe tests\Live.cs $src
"exit $LASTEXITCODE"
