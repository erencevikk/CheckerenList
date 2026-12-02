@echo off
chcp 65001 >nul
cd /d "%~dp0\.."
if exist "docs\simtest\kayitlar\dur" del /q "docs\simtest\kayitlar\dur"
echo CheckerenList SimKayit baslatiliyor (8 saatlik salt-okunur telemetri kaydi)...
echo Kayit klasoru: %~dp0docs\simtest\kayitlar
echo Durdurmak icin bu pencerede Ctrl+C basabilir veya TestKayit_Durdur.bat calistirabilirsiniz.
dotnet run --project "tools\SimKayit" -c Release --no-build -- 480
