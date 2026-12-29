@echo off
rem test.bat <TestName> <source files...>   compiles tests\<TestName>.cs with those sources and runs it
setlocal
cd /d "%~dp0"
set NAME=%1
set SRC=
:next
shift
if not "%1"=="" (set SRC=%SRC% %1& goto next)
if not exist tests\bin mkdir tests\bin
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /unsafe /optimize /platform:x64 /nowarn:0649 /out:tests\bin\%NAME%.exe tests\%NAME%.cs %SRC%
if errorlevel 1 exit /b 1
tests\bin\%NAME%.exe
