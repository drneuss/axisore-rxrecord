@echo off
setlocal DisableDelayedExpansion
cd /d "%~dp0"
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File "%~dp0RxRecord_Update_Existing.ps1"
if errorlevel 1 (
 echo Update not completed. Existing application and records are retained.
 pause
 exit /b 1
)
