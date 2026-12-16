@echo off
setlocal DisableDelayedExpansion
cd /d "%~dp0"
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File "%~dp0RxRecord_Build.ps1"
set "RC=%ERRORLEVEL%"
pause
exit /b %RC%
