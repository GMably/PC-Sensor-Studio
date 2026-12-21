@echo off
rem Lance la version Dev, mise à jour automatiquement à chaque modification (double-clic). Voir tools\Start-LiveMode.ps1.
chcp 65001 >nul
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\Start-LiveMode.ps1" %*
echo.
pause
