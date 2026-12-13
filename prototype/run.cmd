@echo off
setlocal

rem ===========================================================================
rem  WhaleSong prototype launcher  (THROWAWAY)
rem
rem  This file is deliberately ASCII-ONLY. cmd.exe decodes .cmd files with the
rem  OEM codepage (CP936 on Chinese Windows). UTF-8 Chinese bytes get mangled,
rem  and a mangled multi-byte sequence can swallow the following quote or
rem  newline -- which merges lines and produces "not recognized as an internal
rem  or external command" errors. `chcp 65001` does not help: cmd parses the
rem  file as it reads it, so the chcp line is too late.
rem
rem  Chinese documentation lives in README.md instead.
rem ===========================================================================

set "ROOT=%~dp0"
set "PROJ=%ROOT%WhaleSongPrototype\WhaleSongPrototype.csproj"
set "OUTDIR=%ROOT%WhaleSongPrototype\bin\Debug\net10.0-windows"
set "OUT=%OUTDIR%\WhaleSongPrototype.exe"

echo [1/2] Building...
dotnet build "%PROJ%" -v q --nologo
if errorlevel 1 goto buildfail

if not exist "%OUT%" goto nooutput

echo [2/2] Starting...
rem Run from %TEMP% so the Sogou IME stops dropping its debug.log into the repo.
cd /d "%TEMP%"

rem Use PowerShell's Start-Process instead of cmd's `start`.
rem Reason: `start` lets the child inherit the parent's stdio handles. When this
rem script is invoked with redirected output (CI, a capturing shell, a pipe),
rem the GUI process keeps that pipe open forever and the caller hangs with no
rem output. Start-Process gives the child its own handles instead.
powershell -NoProfile -ExecutionPolicy Bypass -Command "Start-Process -FilePath '%OUT%'"

echo.
echo Started. An always-on-top bar should appear on screen.
echo The process name "WhaleSongPrototype" is what shows up in OOPZ more-sources.
exit /b 0

:buildfail
echo.
echo Build failed. Send the errors above to the developer.
pause
exit /b 1

:nooutput
echo.
echo Build output not found: %OUT%
pause
exit /b 1
