@echo off
rem OtoKurulum - tum uygulamalari sessizce kurar (gerekirse yonetici izni istenir)
cd /d "%~dp0build"
if not exist "OtoKurulum-cli.exe" (
    echo OtoKurulum-cli.exe bulunamadi. Once derle.bat dosyasini calistirin.
    pause
    exit /b 1
)
"OtoKurulum-cli.exe" --hepsi
set KOD=%errorlevel%
echo.
echo Islem bitti (cikis kodu %KOD%).
pause
