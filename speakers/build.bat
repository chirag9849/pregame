@echo off
setlocal
cd /d "%~dp0"
setlocal enabledelayedexpansion
set FONTS=
for %%f in (fonts\*.ttf) do set FONTS=!FONTS! /resource:%%f,%%~nxf
rem The equalizer inside Windows. Without these two files the app does not offer it. They are also built in: InsideSetup.cs compares.
if not exist inside mkdir inside
copy /y apo\Inside.ps1 inside\ >nul
copy /y apo\RaveEq.dll inside\ >nul || echo No apo\RaveEq.dll: the app will not offer the equalizer inside Windows.
set INSIDE=
for %%f in (inside\Inside.ps1 inside\RaveEq.dll) do if exist %%f set INSIDE=!INSIDE! /resource:%%f,%%~nxf
rem Music and DJ start, without their tests. The library that reads rekordbox's database is loaded from beside the exe.
set MUSIC=
for /f %%f in ('dir /b music\*.cs ^| findstr /v "Test.cs Trial.cs"') do set MUSIC=!MUSIC! music\%%f
copy /y native\e_sqlcipher.dll . >nul || echo No native\e_sqlcipher.dll: Music cannot read rekordbox.
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /unsafe /optimize /platform:x64 /nowarn:0649 /target:winexe ^
  /win32manifest:app.manifest /win32icon:logo.ico /resource:logo.ico %FONTS% %INSIDE% /out:RaveSpeakers.exe *.cs %MUSIC%
if errorlevel 1 (echo BUILD FAILED & exit /b 1)
rem Optional file: turns the background GC thread off. The exe also runs without it.
> RaveSpeakers.exe.config echo ^<configuration^>^<runtime^>^<gcConcurrent enabled="false"/^>^</runtime^>^</configuration^>
echo Built RaveSpeakers.exe
