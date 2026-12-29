@echo off
setlocal enabledelayedexpansion
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
set RES=
for %%f in (shaders\*.frag speakers\fonts\*.ttf) do set RES=!RES! /resource:%%f,%%~nxf
"%CSC%" /nologo /optimize /platform:x64 /target:winexe /win32manifest:app.manifest /win32icon:logo.ico /resource:logo-lights.ico /out:RaveScreen.exe ^
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Security.dll %RES% *.cs speakers\Brand.cs
if errorlevel 1 (echo BUILD FAILED & exit /b 1)
rem Optional file: turns the background GC thread off. The exe also runs without it.
> RaveScreen.exe.config echo ^<configuration^>^<runtime^>^<gcConcurrent enabled="false"/^>^</runtime^>^</configuration^>
echo Built RaveScreen.exe
