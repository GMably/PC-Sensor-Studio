<#
.SYNOPSIS
    Essaie l'installateur de bout en bout sur la machine neuve de GitHub : reprise d'une ancienne installation,
    ouverture, mise à jour pendant que l'application est ouverte, puis désinstallation.
.PARAMETER Report
    Dossier du compte rendu (journaux et image de l'assistant d'installation).
#>
param([Parameter(Mandatory)][string]$Report)
$ErrorActionPreference = 'Stop'
if (-not $env:GITHUB_ACTIONS) { throw 'Réservé à GitHub : ce test installe et désinstalle vraiment l''application.' }

$Root = Split-Path -Parent $PSScriptRoot
$Setup = (Get-ChildItem (Join-Path $Root 'artifacts\setup') -Filter *.exe).FullName
$Version = ([xml](Get-Content (Join-Path $Root 'Directory.Build.props') -Raw)).SelectSingleNode('//Version').InnerText
$App = "$env:LOCALAPPDATA\Programs\PC Sensor Studio"
$Exe = "$App\PcSensorStudio.exe"
$Settings = "$env:APPDATA\PC Sensor Studio"
$Log = "$env:LOCALAPPDATA\PC Sensor Studio\logs\app.log"
$Link = "$([Environment]::GetFolderPath('Programs'))\PC Sensor Studio.lnk"
$Run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$Uninstall = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall'
$Entry = "$Uninstall\{6E0C5C0B-4B7D-4C63-9C0F-7A1E5D2B8F31}_is1"
$Service = "$App\PcSensorStudio.SensorService.exe"
$ServiceDir = "$env:ProgramFiles\PC Sensor Studio"
$script:failures = 0

function Check([string]$what, [bool]$ok) {
    Write-Output "$(if ($ok) { 'OK    ' } else { 'ECHEC ' }) $what"
    if (-not $ok) { $script:failures++ }
}
function Install([string]$name, [string[]]$options = @()) {
    $process = Start-Process $Setup -ArgumentList (@('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/LOG=`"$Report\$name.log`"") + $options) -PassThru
    # Pas « -Wait » : il attendrait aussi la fermeture de l'application rouverte par l'installateur.
    $null = $process.Handle
    $process.WaitForExit()
    Check "$name : l'installateur se termine sans erreur (code $($process.ExitCode))" ($process.ExitCode -eq 0)
}
function Get-App { Get-Process PcSensorStudio -ErrorAction SilentlyContinue | Where-Object Path -eq $Exe }
function Get-RunValue { (Get-ItemProperty $Run -Name 'PC Sensor Studio' -ErrorAction SilentlyContinue).'PC Sensor Studio' }

# Image de l'assistant, puis fermeture sans installer.
Add-Type -AssemblyName System.Drawing, System.Windows.Forms
Start-Process $Setup
Start-Sleep -Seconds 6
$screen = [Windows.Forms.Screen]::PrimaryScreen.Bounds
$image = [Drawing.Bitmap]::new($screen.Width, $screen.Height)
[Drawing.Graphics]::FromImage($image).CopyFromScreen($screen.Location, [Drawing.Point]::Empty, $screen.Size)
$image.Save("$Report\assistant.png")
Get-Process 'PC-Sensor-Studio-Setup*' | Stop-Process -Force
Start-Sleep -Seconds 1

# Ancienne installation faite depuis le code source, avec des réglages.
New-Item -ItemType Directory -Force $App, $Settings | Out-Null
Set-Content "$App\Ancien.dll" 'x'
Set-Content "$App\Desinstaller.ps1" 'x'
$saved = '{ "schemaVersion": 1, "settings": { "theme": "light", "refreshIntervalMs": 2000 } }'
Set-Content "$Settings\settings.json" $saved
New-Item "$Uninstall\PCSensorStudio" -Force | Out-Null
if (-not (Test-Path $Run)) { New-Item $Run -Force | Out-Null }
Set-ItemProperty $Run -Name 'PC Sensor Studio' -Value '"C:\ailleurs\PcSensorStudio.exe" --background'

Install 'installation'
Check "programme en version $Version" ((Test-Path $Exe) -and (Get-Item $Exe).VersionInfo.ProductVersion.Split('+')[0] -eq $Version)
Check 'raccourci du menu Démarrer' (Test-Path $Link)
Check 'entrée des applications installées' ((Get-ItemProperty $Entry -ErrorAction SilentlyContinue).DisplayVersion -eq $Version)
Check 'ancienne entrée retirée' (-not (Test-Path "$Uninstall\PCSensorStudio"))
Check 'anciens fichiers retirés' (-not (Test-Path "$App\Ancien.dll") -and -not (Test-Path "$App\Desinstaller.ps1"))
Check 'réglages conservés' ((Get-Content "$Settings\settings.json" -Raw).Trim() -eq $saved)
Check 'démarrage avec Windows vers la version installée' ((Get-RunValue) -eq "`"$Exe`" --background")

Start-Process $Exe -ArgumentList '--background' -WorkingDirectory $App
Start-Sleep -Seconds 8
Check "l'application s'ouvre et reste ouverte" (@(Get-App).Count -eq 1)
if (Test-Path $Log) { Get-Content $Log -Tail 6 -Encoding utf8 | ForEach-Object { "        $_" } }

Install 'mise-a-jour'
Check "l'application ouverte a été fermée pour la mise à jour" (@(Get-App).Count -eq 0)
Check 'programme toujours présent' (Test-Path $Exe)

# Mise à jour lancée depuis l'application : elle se rouvre toute seule.
Install 'mise-a-jour-depuis-l-application' '/RELANCER=1'
Start-Sleep -Seconds 5
Check "l'application s'est rouverte après la mise à jour" (@(Get-App).Count -eq 1)
Get-App | Stop-Process -Force
Start-Sleep -Seconds 1
Check 'une seule entrée dans les applications installées' (@(Get-ChildItem $Uninstall | Where-Object { $_.GetValue('DisplayName') -like 'PC Sensor Studio*' }).Count -eq 1)

# Service facultatif de lecture des capteurs. Cette machine n'a pas PawnIO : le service s'installe, démarre et répond qu'il manque.
$setup = Start-Process $Service -ArgumentList '--install' -Wait -PassThru
Check "service : installé, PawnIO annoncé absent (code $($setup.ExitCode))" ($setup.ExitCode -eq 2)
Get-Content "$ServiceDir\Sensors\setup.log" -Encoding utf8 -ErrorAction SilentlyContinue | ForEach-Object { "        $_" }
Start-Service PcSensorStudioSensors
$pipe = [IO.Pipes.NamedPipeClientStream]::new('.', 'PcSensorStudio.Sensors', [IO.Pipes.PipeDirection]::In)
$answer = ''
try {
    $pipe.Connect(15000)
    $reader = [IO.BinaryReader]::new($pipe)
    $answer = [Text.Encoding]::UTF8.GetString($reader.ReadBytes($reader.ReadInt32()))
}
catch { "        $($_.Exception.Message)" }
finally { $pipe.Dispose() }
Check "service : répond ($answer)" ($answer -like '*"IsDriverReady":false*')

Start-Process $Exe -ArgumentList '--background' -WorkingDirectory $App
Start-Sleep -Seconds 5
$command = (Get-ItemProperty $Entry).UninstallString.Trim('"')
Start-Process $command -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -Wait
for ($i = 0; $i -lt 20 -and (Test-Path $App); $i++) { Start-Sleep -Milliseconds 500 }
Check 'désinstallation : application fermée' (@(Get-App).Count -eq 0)
Check 'désinstallation : dossier retiré' (-not (Test-Path $App))
Check 'désinstallation : service retiré' (-not (Get-Service PcSensorStudioSensors -ErrorAction SilentlyContinue) -and -not (Test-Path $ServiceDir))
Check 'désinstallation : raccourci et entrée retirés' (-not (Test-Path $Link) -and -not (Test-Path $Entry))
Check 'désinstallation : démarrage avec Windows retiré' ($null -eq (Get-RunValue))
Check 'désinstallation : réglages conservés' (Test-Path "$Settings\settings.json")

if ($script:failures) { throw "$script:failures vérification(s) en échec." }
'Installateur vérifié.'
