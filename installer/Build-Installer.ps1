<#
.SYNOPSIS
    Fabrique l'installateur de PC Sensor Studio : artifacts\setup\PC-Sensor-Studio-Setup-<version>.exe.

.DESCRIPTION
    L'application est compilée avec .NET inclus : rien d'autre à installer sur le PC de destination.
    La version vient de Directory.Build.props. Nécessite le SDK .NET 10 et Inno Setup 6.3 ou plus récent.
    Lancé par GitHub (.github/workflows/release.yml) à chaque nouvelle version.
#>
$ErrorActionPreference = 'Stop'
$Root = Split-Path -Parent $PSScriptRoot
$AppDir = Join-Path $Root 'artifacts\app'
$SetupDir = Join-Path $Root 'artifacts\setup'
$Version = ([xml](Get-Content (Join-Path $Root 'Directory.Build.props') -Raw)).SelectSingleNode('//Version').InnerText

$compiler = @(
    (Get-Command iscc -ErrorAction SilentlyContinue).Source
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (-not $compiler) { throw 'Inno Setup 6 est introuvable (https://jrsoftware.org/isinfo.php).' }

foreach ($dir in $AppDir, $SetupDir) { if (Test-Path $dir) { Remove-Item $dir -Recurse -Force } }
& dotnet publish (Join-Path $Root 'src\PcSensorStudio.App') -c Release -r win-x64 --self-contained true -o $AppDir --nologo -v quiet `
    -p:PublishReadyToRun=true -p:SatelliteResourceLanguages=fr -p:DebugType=none -p:GenerateDocumentationFile=false
if ($LASTEXITCODE -ne 0) { throw "La compilation a échoué (code $LASTEXITCODE)." }

& $compiler /Qp "/DAppVersion=$Version" "/DSourceDir=$AppDir" "/O$SetupDir" (Join-Path $PSScriptRoot 'PcSensorStudio.iss')
if ($LASTEXITCODE -ne 0) { throw "Inno Setup a échoué (code $LASTEXITCODE)." }
$size = (Get-ChildItem $AppDir -Recurse -File | Measure-Object Length -Sum).Sum / 1MB
Get-ChildItem $SetupDir -Filter *.exe | ForEach-Object { '{0} : {1:N1} Mo (application installée : {2:N1} Mo)' -f $_.Name, ($_.Length / 1MB), $size }
