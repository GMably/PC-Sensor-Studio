<#
.SYNOPSIS
    Installe (ou met à jour) PC Sensor Studio pour l'utilisateur courant, à partir du code source.

.DESCRIPTION
    1. Compile l'application en version Release (le SDK .NET 10 est nécessaire).
    2. Ferme PC Sensor Studio s'il est ouvert.
    3. Copie l'application dans %LOCALAPPDATA%\Programs\PC Sensor Studio.
    4. Crée le raccourci du menu Démarrer et l'entrée « Applications installées » des Paramètres Windows
       (d'où l'application peut être désinstallée).
    5. Si le lancement au démarrage de Windows était activé, le fait pointer vers la version installée.
    6. Lance la version installée.

    Aucun droit administrateur n'est nécessaire. Les réglages, widgets et profils
    (%APPDATA%\PC Sensor Studio) ne sont jamais modifiés.

    Compatible Windows PowerShell 5.1 (présent sur tous les Windows) et PowerShell 7.

.PARAMETER NoLaunch
    Ne pas lancer l'application à la fin.
#>
[CmdletBinding()]
param([switch]$NoLaunch)

$ErrorActionPreference = 'Stop'
$AppName = 'PC Sensor Studio'
$ExeName = 'PcSensorStudio.exe'
$Root = Split-Path -Parent $PSScriptRoot
$Project = Join-Path $Root 'src\PcSensorStudio.App\PcSensorStudio.App.csproj'
$PublishDir = Join-Path $Root 'artifacts\publish'
$InstallDir = Join-Path $env:LOCALAPPDATA "Programs\$AppName"
$StartMenu = Join-Path ([Environment]::GetFolderPath('Programs')) "$AppName.lnk"
$UninstallKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\PCSensorStudio'
$SetupKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{6E0C5C0B-4B7D-4C63-9C0F-7A1E5D2B8F31}_is1'
$RunKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'

function Write-Step([string]$text) { Write-Host "`n> $text" -ForegroundColor Cyan }

try {
    Write-Host "Installation de $AppName" -ForegroundColor White

    # 1. Outils nécessaires.
    Write-Step 'Vérification de .NET'
    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
        throw "Le SDK .NET 10 est introuvable. Installez-le depuis https://dotnet.microsoft.com/download/dotnet/10.0 puis relancez l'installation."
    }
    $runtimes = & dotnet --list-runtimes
    if (-not ($runtimes -match '^Microsoft\.WindowsDesktop\.App 10\.')) {
        throw "Le composant « .NET Desktop Runtime 10 » est introuvable. Installez le SDK .NET 10 puis relancez l'installation."
    }

    # 2. Compilation.
    Write-Step 'Compilation (version Release)'
    if (Test-Path $PublishDir) { Remove-Item $PublishDir -Recurse -Force }
    & dotnet publish $Project -c Release -o $PublishDir --nologo -v quiet -p:GenerateDocumentationFile=false
    if ($LASTEXITCODE -ne 0) { throw "La compilation a échoué (code $LASTEXITCODE)." }
    if (-not (Test-Path (Join-Path $PublishDir $ExeName))) { throw "La compilation n'a pas produit $ExeName." }

    # 3. Fermeture de l'application si elle est ouverte (ses réglages sont enregistrés au fil de l'eau).
    #    La version Dev du « Mode live » (compilation Debug du projet) reste ouverte.
    $devDir = Join-Path $Root 'src\PcSensorStudio.App\bin\Debug\'
    $running = @(Get-Process -Name 'PcSensorStudio' -ErrorAction SilentlyContinue |
        Where-Object { -not ($_.Path -and $_.Path.StartsWith($devDir, [StringComparison]::OrdinalIgnoreCase)) })
    if ($running.Count -gt 0) {
        Write-Step "Fermeture de $AppName (ouvert actuellement)"
        $running | Stop-Process -Force
        $running | Wait-Process -Timeout 10 -ErrorAction SilentlyContinue
        Start-Sleep -Seconds 1   # le temps que Windows libère les fichiers du programme
    }

    # 4. Copie : le dossier d'installation devient une copie exacte de la compilation.
    Write-Step "Copie vers $InstallDir"
    New-Item -ItemType Directory -Force -Path $InstallDir | Out-Null
    # « unins* » : programme de désinstallation posé par l'installateur (.exe), à garder.
    & robocopy $PublishDir $InstallDir /MIR /XF unins* /NFL /NDL /NJH /NJS /NP /R:2 /W:1 | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "La copie a échoué (robocopy, code $LASTEXITCODE)." }
    Copy-Item (Join-Path $PSScriptRoot 'Uninstall-PcSensorStudio.ps1') (Join-Path $InstallDir 'Desinstaller.ps1') -Force
    $exe = Join-Path $InstallDir $ExeName
    $version = (Get-Item $exe).VersionInfo.ProductVersion -replace '\+.*$', ''

    # 5. Raccourci du menu Démarrer.
    Write-Step 'Raccourci du menu Démarrer'
    $shell = New-Object -ComObject WScript.Shell
    $link = $shell.CreateShortcut($StartMenu)
    $link.TargetPath = $exe
    $link.WorkingDirectory = $InstallDir
    $link.IconLocation = "$exe,0"
    $link.Description = 'Widgets de bureau pour le monitoring matériel (données HWiNFO)'
    $link.Save()

    # 6. Entrée « Applications installées » (désinstallation depuis les Paramètres Windows).
    Write-Step 'Inscription dans les applications installées'
    $uninstallCommand = "powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"$InstallDir\Desinstaller.ps1`""
    $size = [int]((Get-ChildItem $InstallDir -Recurse -File | Measure-Object Length -Sum).Sum / 1KB)
    New-Item -Path $UninstallKey -Force | Out-Null
    $values = @{
        DisplayName     = $AppName
        DisplayVersion  = $version
        Publisher       = $AppName
        DisplayIcon     = "$exe,0"
        InstallLocation = $InstallDir
        UninstallString = $uninstallCommand
        InstallDate     = (Get-Date -Format 'yyyyMMdd')
    }
    foreach ($name in $values.Keys) { Set-ItemProperty -Path $UninstallKey -Name $name -Value $values[$name] }
    New-ItemProperty -Path $UninstallKey -Name EstimatedSize -Value $size -PropertyType DWord -Force | Out-Null
    New-ItemProperty -Path $UninstallKey -Name NoModify -Value 1 -PropertyType DWord -Force | Out-Null
    New-ItemProperty -Path $UninstallKey -Name NoRepair -Value 1 -PropertyType DWord -Force | Out-Null
    # Déjà inscrit par l'installateur (.exe) : une seule entrée suffit.
    if (Test-Path $SetupKey) { Remove-Item $UninstallKey -Recurse -Force }

    # 7. Lancement au démarrage de Windows : seulement s'il était déjà activé.
    $run = Get-ItemProperty -Path $RunKey -Name $AppName -ErrorAction SilentlyContinue
    if ($run) {
        Set-ItemProperty -Path $RunKey -Name $AppName -Value "`"$exe`" --background"
        Write-Step 'Lancement au démarrage de Windows : pointe maintenant vers la version installée'
    }

    Write-Host "`n$AppName $version est installé dans :" -ForegroundColor Green
    Write-Host "  $InstallDir"
    Write-Host "Raccourci : menu Démarrer > $AppName"
    Write-Host "Désinstallation : Paramètres > Applications > Applications installées > $AppName"

    if (-not $NoLaunch) {
        Start-Process -FilePath $exe -WorkingDirectory $InstallDir
    }
}
catch {
    Write-Host "`nL'installation n'a pas abouti : $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}
