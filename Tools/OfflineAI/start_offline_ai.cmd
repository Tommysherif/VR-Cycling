@echo off
cd /d "%~dp0"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0start_offline_ai.ps1" %*
if errorlevel 1 pause
