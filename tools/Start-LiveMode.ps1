# Mode live : lance la version Dev de PC Sensor Studio et la met à jour à chaque modification du code.
# Code C# : appliqué par « dotnet watch » dans l'application ouverte, ou relance si c'est impossible à chaud.
# Interface (XAML) et projet : « dotnet watch » ne sait pas les appliquer, ce script relance donc l'application lui-même.
# La version Dev a ses propres réglages et widgets (%APPDATA%\PC Sensor Studio Dev) ; la version installée n'est pas touchée.
# -Background : ouvre l'application derrière les autres fenêtres dès le premier lancement (les relances le font toujours).
param([switch]$Background)
$ErrorActionPreference = 'Stop'
$Root = Split-Path -Parent $PSScriptRoot
$Project = Join-Path $Root 'src\PcSensorStudio.App\PcSensorStudio.App.csproj'
$Source = Join-Path $env:APPDATA 'PC Sensor Studio'
$Target = Join-Path $env:APPDATA 'PC Sensor Studio Dev'

# Premier lancement : copie des réglages, profils et widgets installés, widgets décalés pour ne pas recouvrir les vrais.
if (-not (Test-Path $Target) -and (Test-Path $Source)) {
    Copy-Item $Source $Target -Recurse
    $widgets = Join-Path $Target 'widgets.json'
    if (Test-Path $widgets) {
        $json = [IO.File]::ReadAllText($widgets)
        $json = [regex]::Replace($json, '("top":\s*)(-?\d+)', { param($m) $m.Groups[1].Value + ([int]$m.Groups[2].Value + 60) })
        [IO.File]::WriteAllText($widgets, $json)
    }
}

Write-Host 'PC Sensor Studio - Mode live' -ForegroundColor Cyan
Write-Host "Gardez cette fenêtre ouverte : l'application Dev suit les modifications toute seule."
Write-Host "Pour arrêter : Ctrl+C ici."
Write-Host ''

# Une modification impossible à appliquer à chaud relance l'application sans poser de question.
$env:DOTNET_WATCH_RESTART_ON_RUDE_EDIT = 'true'
# Processus de compilation propres au mode live : les arrêter ne coupe pas une autre compilation en cours.
$env:MSBUILDDISABLENODEREUSE = '1'
# Lu par la version Dev : « 1 » ouvre sa fenêtre derrière les autres.
$env:PCSENSORSTUDIO_BEHIND = if ($Background) { '1' } else { '0' }
Set-Location $Root

# État des fichiers qui imposent une relance : change dès que l'un d'eux est modifié, ajouté ou supprimé.
# Les projets « _wpftmp » sont des fichiers temporaires créés par chaque compilation : ils ne comptent pas.
function Get-LayoutState([string[]]$Include = @('*.xaml', '*.csproj')) {
    $files = Get-ChildItem (Join-Path $Root 'src') -Recurse -File -Include $Include -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -notmatch '\\(bin|obj)\\|_wpftmp\.csproj$' } | Sort-Object FullName
    ($files | ForEach-Object { "$($_.FullName)|$($_.LastWriteTimeUtc.Ticks)" }) -join "`n"
}

# Arrête une version Dev restée ouverte (elle bloquerait la compilation) ; jamais la version installée.
function Stop-DevApp {
    $devDir = Join-Path $Root 'src\PcSensorStudio.App\bin\Debug\'
    Get-Process -Name 'PcSensorStudio' -ErrorAction SilentlyContinue |
        Where-Object { $_.Path -and $_.Path.StartsWith($devDir, [StringComparison]::OrdinalIgnoreCase) } |
        ForEach-Object { Stop-Process -InputObject $_ -Force -ErrorAction SilentlyContinue; $_ | Wait-Process -Timeout 10 -ErrorAction SilentlyContinue }
}

function Stop-Watch($process) {
    if ($process -and -not $process.HasExited) {
        & cmd.exe /c "taskkill /PID $($process.Id) /T /F >nul 2>&1"
        $process.WaitForExit(10000) | Out-Null
    }
    Stop-DevApp
}

$watch = $null
try {
    Stop-DevApp
    $restart = $true
    while ($restart) {
        $restart = $false
        $state = Get-LayoutState
        $arguments = "watch --non-interactive --project `"$Project`" run -c Debug"
        $watch = Start-Process dotnet -ArgumentList $arguments -NoNewWindow -PassThru
        $env:PCSENSORSTUDIO_BEHIND = '1'
        while (-not $watch.HasExited) {
            Start-Sleep -Milliseconds 500
            $current = Get-LayoutState
            if ($current -ne $state) {
                # Attend la fin des écritures avant de relancer.
                do { $state = $current; Start-Sleep -Milliseconds 700; $current = Get-LayoutState } while ($current -ne $state)
                Write-Host 'Interface modifiée : relance de la version Dev...' -ForegroundColor Cyan
                Stop-Watch $watch
                $restart = $true
                break
            }
        }

        if (-not $restart) {
            # Compilation en échec ou arrêt imprévu : nouvel essai à la prochaine modification du code.
            Write-Host 'Version Dev arrêtée. Elle repartira à la prochaine modification.' -ForegroundColor Yellow
            $all = @('*.cs', '*.xaml', '*.csproj')
            $state = Get-LayoutState $all
            while ((Get-LayoutState $all) -eq $state) { Start-Sleep -Milliseconds 700 }
            Start-Sleep -Milliseconds 700
            Stop-Watch $watch
            $restart = $true
        }
    }
}
finally {
    Stop-Watch $watch
}
