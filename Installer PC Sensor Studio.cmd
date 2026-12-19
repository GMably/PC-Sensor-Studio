@echo off
rem Installe ou met à jour PC Sensor Studio (double-clic). Voir tools\Install-PcSensorStudio.ps1.
chcp 65001 >nul
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\Install-PcSensorStudio.ps1"
echo.
pause
