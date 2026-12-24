<#
.SYNOPSIS
    Désinstalle PC Sensor Studio pour l'utilisateur courant.

.DESCRIPTION
    Copié par l'installation dans le dossier de l'application sous le nom « Desinstaller.ps1 », et lancé par
    Paramètres > Applications > Applications installées > PC Sensor Studio > Désinstaller.

    Retire : l'application, le raccourci du menu Démarrer, l'entrée des applications installées et le lancement
    au démarrage de Windows, ainsi que le service facultatif de lecture des capteurs s'il est installé (Windows
    demande alors une autorisation administrateur). Les réglages, widgets et profils (%APPDATA%\PC Sensor Studio) et le journal
    (%LOCALAPPDATA%\PC Sensor Studio) ne sont supprimés que si l'utilisateur le demande.

.PARAMETER RemoveData
    Supprimer aussi les réglages, widgets, profils et le journal, sans poser la question.

.PARAMETER KeepData
    Garder les réglages, widgets, profils et le journal, sans poser la question.
#>
[CmdletBinding()]
param([switch]$RemoveData, [switch]$KeepData)

$ErrorActionPreference = 'Stop'
$AppName = 'PC Sensor Studio'
$InstallDir = Join-Path $env:LOCALAPPDATA "Programs\$AppName"
$StartMenu = Join-Path ([Environment]::GetFolderPath('Programs')) "$AppName.lnk"
$UninstallKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\PCSensorStudio'
$RunKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$ApprovedKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run'
$DataDirs = @((Join-Path $env:APPDATA $AppName), (Join-Path $env:LOCALAPPDATA $AppName))

try {
    Write-Host "Désinstallation de $AppName" -ForegroundColor White

    # Ferme uniquement la copie installée (une copie de développement lancée ailleurs n'est pas touchée).
    Get-Process -Name 'PcSensorStudio' -ErrorAction SilentlyContinue |
        Where-Object { $_.Path -and $_.Path.StartsWith($InstallDir, [StringComparison]::OrdinalIgnoreCase) } |
        ForEach-Object { $_ | Stop-Process -Force; $_ | Wait-Process -Timeout 10 -ErrorAction SilentlyContinue }

    # Service facultatif de lecture des capteurs. Sans autorisation il reste, mais ne démarre jamais tout seul.
    $service = Join-Path $InstallDir 'PcSensorStudio.SensorService.exe'
    if ((Test-Path 'HKLM:\SYSTEM\CurrentControlSet\Services\PcSensorStudioSensors') -and (Test-Path $service)) {
        Write-Host 'Retrait du service de lecture des capteurs : répondez Oui à la demande de Windows.'
        try {
            $removal = Start-Process -FilePath $service -ArgumentList '--uninstall' -Verb RunAs -Wait -PassThru
            if ($removal.ExitCode -ne 0) { throw "code $($removal.ExitCode)" }
        }
        catch { Write-Host "Le service n'a pas été retiré : $($_.Exception.Message)" -ForegroundColor Yellow }
    }

    # Lancement au démarrage : retiré seulement s'il désigne la copie installée.
    $run = Get-ItemProperty -Path $RunKey -Name $AppName -ErrorAction SilentlyContinue
    if ($run -and $run.$AppName -like "*$InstallDir*") {
        Remove-ItemProperty -Path $RunKey -Name $AppName
        Remove-ItemProperty -Path $ApprovedKey -Name $AppName -ErrorAction SilentlyContinue
    }

    if (Test-Path $StartMenu) { Remove-Item $StartMenu -Force }
    if (Test-Path $UninstallKey) { Remove-Item $UninstallKey -Recurse -Force }
    # Windows peut garder les fichiers d'un programme tout juste fermé verrouillés un court instant.
    for ($attempt = 1; Test-Path $InstallDir; $attempt++) {
        try { Remove-Item $InstallDir -Recurse -Force -ErrorAction Stop }
        catch {
            if ($attempt -ge 20) { throw "Le dossier $InstallDir n'a pas pu être supprimé : $($_.Exception.Message)" }
            Start-Sleep -Milliseconds 500
        }
    }
    Write-Host "$AppName est désinstallé." -ForegroundColor Green

    $existing = @($DataDirs | Where-Object { Test-Path $_ })
    if ($existing.Count -gt 0 -and -not $KeepData) {
        $remove = $RemoveData
        if (-not $remove) {
            Write-Host "`nVos réglages, widgets et profils sont conservés dans :"
            $existing | ForEach-Object { Write-Host "  $_" }
            $answer = Read-Host 'Les supprimer aussi ? (o = oui, Entrée = non)'
            $remove = $answer -match '^\s*o'
        }

        if ($remove) {
            $existing | ForEach-Object { Remove-Item $_ -Recurse -Force }
            Write-Host 'Réglages, widgets et profils supprimés.'
        }
        else {
            Write-Host 'Réglages, widgets et profils conservés : ils seront repris si vous réinstallez.'
        }
    }
}
catch {
    Write-Host "`nLa désinstallation n'a pas abouti : $($_.Exception.Message)" -ForegroundColor Red
    if (-not $RemoveData -and -not $KeepData) { Read-Host 'Appuyez sur Entrée pour fermer' | Out-Null }
    exit 1
}

if (-not $RemoveData -and -not $KeepData) {
    Read-Host "`nAppuyez sur Entrée pour fermer" | Out-Null
}
