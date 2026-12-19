<#
.SYNOPSIS
    Génère l'icône de l'application (src/PcSensorStudio.App/Assets/AppIcon.ico).

.DESCRIPTION
    Dessine le logo de PC Sensor Studio (carré arrondi en dégradé cyan → bleu → violet, symbole blanc)
    à chaque taille utilisée par Windows, puis assemble un fichier .ico (images PNG, Windows Vista et suivants).
    À relancer seulement si le logo change ; le fichier .ico généré est enregistré dans le dépôt.
    Nécessite PowerShell 7 sous Windows (WPF) et la police Segoe Fluent Icons (Windows 11).
#>
[CmdletBinding()]
param(
    [string] $OutputPath = (Join-Path $PSScriptRoot '..\src\PcSensorStudio.App\Assets\AppIcon.ico')
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore, PresentationFramework, WindowsBase

function New-LogoPng([int] $size) {
    $visual = [System.Windows.Media.DrawingVisual]::new()
    $dc = $visual.RenderOpen()

    $gradient = [System.Windows.Media.LinearGradientBrush]::new()
    $gradient.StartPoint = [System.Windows.Point]::new(0, 0)
    $gradient.EndPoint = [System.Windows.Point]::new(1, 1)
    $gradient.GradientStops.Add([System.Windows.Media.GradientStop]::new([System.Windows.Media.Color]::FromRgb(0x4F, 0xD1, 0xE8), 0))
    $gradient.GradientStops.Add([System.Windows.Media.GradientStop]::new([System.Windows.Media.Color]::FromRgb(0x6B, 0x97, 0xFF), 0.5))
    $gradient.GradientStops.Add([System.Windows.Media.GradientStop]::new([System.Windows.Media.Color]::FromRgb(0xA7, 0x8B, 0xFA), 1))

    # Petites tailles : marge réduite pour garder un symbole lisible.
    $margin = if ($size -le 20) { 0 } else { [math]::Round($size * 0.04) }
    $rect = [System.Windows.Rect]::new($margin, $margin, $size - 2 * $margin, $size - 2 * $margin)
    $radius = $rect.Width * 0.28
    $dc.DrawRoundedRectangle($gradient, $null, $rect, $radius, $radius)

    $typeface = [System.Windows.Media.Typeface]::new('Segoe Fluent Icons')
    $emSize = $rect.Width * 0.56
    $text = [System.Windows.Media.FormattedText]::new(
        [string][char]0xE9D9,
        [Globalization.CultureInfo]::InvariantCulture,
        [System.Windows.FlowDirection]::LeftToRight,
        $typeface,
        $emSize,
        [System.Windows.Media.Brushes]::White,
        1.0)
    $origin = [System.Windows.Point]::new(($size - $text.Width) / 2, ($size - $text.Height) / 2)
    $dc.DrawText($text, $origin)
    $dc.Close()

    $bitmap = [System.Windows.Media.Imaging.RenderTargetBitmap]::new($size, $size, 96, 96, [System.Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($visual)
    $encoder = [System.Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $stream = [IO.MemoryStream]::new()
    $encoder.Save($stream)
    return , $stream.ToArray()
}

$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$images = foreach ($size in $sizes) { , (New-LogoPng $size) }

$output = [IO.MemoryStream]::new()
$writer = [IO.BinaryWriter]::new($output)
$writer.Write([uint16]0)              # réservé
$writer.Write([uint16]1)              # type : icône
$writer.Write([uint16]$sizes.Count)   # nombre d'images

$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $size = $sizes[$i]
    $writer.Write([byte]($size % 256))  # 0 signifie 256
    $writer.Write([byte]($size % 256))
    $writer.Write([byte]0)              # pas de palette
    $writer.Write([byte]0)
    $writer.Write([uint16]1)            # plans
    $writer.Write([uint16]32)           # bits par pixel
    $writer.Write([uint32]$images[$i].Length)
    $writer.Write([uint32]$offset)
    $offset += $images[$i].Length
}
foreach ($image in $images) { $writer.Write($image) }
$writer.Flush()

$fullPath = [IO.Path]::GetFullPath($OutputPath)
[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($fullPath)) | Out-Null
[IO.File]::WriteAllBytes($fullPath, $output.ToArray())
Write-Host "Icône générée : $fullPath ($($output.Length) octets, tailles $($sizes -join ', '))"
