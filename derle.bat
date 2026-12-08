@echo off
rem OtoKurulum - kaynaktan derler (build\OtoKurulum.exe + build\OtoKurulum-cli.exe)
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1"
echo.
pause
