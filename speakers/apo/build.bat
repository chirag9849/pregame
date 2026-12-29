@echo off
rem Builds RaveEq.dll. Needs only the portable compiler LLVM-MinGW 20261215 (ucrt, x86_64), nothing is installed:
rem   https://github.com/mstorsjo/llvm-mingw/releases  sha256 3a8a99a53ba23f48e8f9c41214e3170a97aeb1b0b7d9dd2eb4e2c514669a2797
rem The same compiler gives the same file, byte for byte. The finished DLL is kept in the repo, so the app builds without a compiler.
if "%LLVM_MINGW%"=="" set LLVM_MINGW=C:\temp\pregame-tests\tools\llvm-mingw-20261215\llvm-mingw-20261215-ucrt-x86_64
cd /d "%~dp0"
"%LLVM_MINGW%\bin\x86_64-w64-mingw32-clang++.exe" -std=c++17 -O2 -Wall -Wextra -Werror -Wno-dll-attribute-on-redeclaration -fms-extensions -fno-exceptions -fno-rtti -fno-strict-aliasing ^
  -shared -static -s -Wl,--no-insert-timestamp -o RaveEq.dll RaveEq.cpp -lole32
if errorlevel 1 (echo BUILD FAILED & exit /b 1)
echo Built RaveEq.dll
