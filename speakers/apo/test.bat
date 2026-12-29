@echo off
rem test.bat        checks RaveEq.dll offline: no sound, no registry, no administrator. About a minute.
rem test.bat asan   the same with the compiler's memory and arithmetic checks built in (slower)
rem Needs the compiler of build.bat and Microsoft's sound headers from the NuGet package Microsoft.Windows.SDK.CPP 10.0.28000.3231.
setlocal
if "%LLVM_MINGW%"=="" set LLVM_MINGW=C:\temp\pregame-tests\tools\llvm-mingw-20261215\llvm-mingw-20261215-ucrt-x86_64
if "%SDK_HEADERS%"=="" set SDK_HEADERS=C:\temp\pregame-tests\tools\winsdk-headers-10.0.28000.3231
cd /d "%~dp0"
if not exist bin mkdir bin
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /unsafe /optimize /platform:x64 /nowarn:0649 /out:bin\Reference.exe Reference.cs ..\Equalizer.cs ..\Limiter.cs ..\Inside.cs ..\Brand.cs
if errorlevel 1 exit /b 1
bin\Reference.exe bin\reference.bin
if errorlevel 1 exit /b 1
set CXX="%LLVM_MINGW%\bin\x86_64-w64-mingw32-clang++.exe" -std=c++17 -O2 -Wall -fms-extensions -isystem "%SDK_HEADERS%"
if "%1"=="asan" goto asan
%CXX% -static -o bin\HostTest.exe HostTest.cpp -lole32 -luuid -lpsapi -lwinmm
if errorlevel 1 exit /b 1
bin\HostTest.exe RaveEq.dll bin\reference.bin
exit /b
:asan
if not exist bin\asan mkdir bin\asan
set PATH=%LLVM_MINGW%\x86_64-w64-mingw32\bin;%PATH%
set CHECKS=-g -fsanitize=address,undefined -fno-sanitize-recover=undefined
%CXX% %CHECKS% -fno-exceptions -fno-rtti -fno-strict-aliasing -Wno-dll-attribute-on-redeclaration -shared -o bin\asan\RaveEq.dll RaveEq.cpp -lole32
if errorlevel 1 exit /b 1
%CXX% %CHECKS% -o bin\asan\HostTest.exe HostTest.cpp -lole32 -luuid -lpsapi -lwinmm
if errorlevel 1 exit /b 1
bin\asan\HostTest.exe bin\asan\RaveEq.dll bin\reference.bin
