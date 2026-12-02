@echo off
chcp 65001 >nul
cd /d "%~dp0\.."
type nul > "docs\simtest\kayitlar\dur"
echo SimKayit durdurma isareti gonderildi.
timeout /t 2 >nul
