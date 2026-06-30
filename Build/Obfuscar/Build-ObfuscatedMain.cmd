@echo off
setlocal
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Build-ObfuscatedMain.ps1"
exit /b %ERRORLEVEL%
