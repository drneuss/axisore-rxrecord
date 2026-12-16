@echo off
cd /d "%~dp0"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Setup_7Zip.ps1" -Root "%~dp0." -ChooseNew
pause
