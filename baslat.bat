@echo off
rem OtoKurulum - arayuzu baslatir
cd /d "%~dp0build"
if not exist "OtoKurulum.exe" (
    echo OtoKurulum.exe bulunamadi. Once derle.bat dosyasini calistirin.
    pause
    exit /b 1
)
start "" "OtoKurulum.exe"
