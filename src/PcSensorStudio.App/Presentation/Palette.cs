using System.Windows.Media;
using PcSensorStudio.Core.Sensors;

namespace PcSensorStudio.App.Presentation;

/// <summary>
/// Couleurs et libellés associés aux catégories et aux états. Identiques dans les deux thèmes :
/// ce sont des repères visuels, choisis pour rester lisibles sur fond sombre comme sur fond clair.
/// </summary>
public static class Palette
{
    private static readonly Dictionary<SensorCategory, SolidColorBrush> CategoryBrushes = new()
    {
        [SensorCategory.Cpu] = Brush(0x5B, 0x8C, 0xFF),
        [SensorCategory.Gpu] = Brush(0xA7, 0x8B, 0xFA),
        [SensorCategory.Memory] = Brush(0x38, 0xC8, 0xE0),
        [SensorCategory.Motherboard] = Brush(0xF2, 0xB1, 0x3C),
        [SensorCategory.Fans] = Brush(0x3F, 0xCF, 0x7A),
        [SensorCategory.Storage] = Brush(0xEC, 0x6A, 0xAE),
        [SensorCategory.Network] = Brush(0x22, 0xC3, 0xAE),
        [SensorCategory.Battery] = Brush(0x9A, 0xD6, 0x2E),
        [SensorCategory.PowerSupply] = Brush(0xF5, 0x8A, 0x3C),
        [SensorCategory.System] = Brush(0x8E, 0x9C, 0xB3),
        [SensorCategory.Other] = Brush(0x7D, 0x87, 0x99),
    };

    private static readonly SolidColorBrush Good = Brush(0x3F, 0xCF, 0x7A);
    private static readonly SolidColorBrush Warning = Brush(0xF5, 0xB0, 0x24);
    private static readonly SolidColorBrush Bad = Brush(0xF0, 0x5D, 0x5D);
    private static readonly SolidColorBrush Neutral = Brush(0x8E, 0x9C, 0xB3);

    public static SolidColorBrush ForCategory(SensorCategory category) =>
        CategoryBrushes.TryGetValue(category, out var brush) ? brush : CategoryBrushes[SensorCategory.Other];

    public static SolidColorBrush ForState(SourceState state) => state switch
    {
        SourceState.Connected => Good,
        SourceState.Stale or SourceState.SharingDisabled => Warning,
        SourceState.SourceNotRunning or SourceState.Incompatible or SourceState.Error => Bad,
        _ => Neutral,
    };

    public static string NameOf(SensorCategory category) => category switch
    {
        SensorCategory.Cpu => L.T("Processeur"),
        SensorCategory.Gpu => L.T("Carte graphique"),
        SensorCategory.Memory => L.T("Mémoire"),
        SensorCategory.Motherboard => L.T("Carte mère"),
        SensorCategory.Fans => L.T("Ventilateurs"),
        SensorCategory.Storage => L.T("Stockage"),
        SensorCategory.Network => L.T("Réseau"),
        SensorCategory.Battery => L.T("Batterie"),
        SensorCategory.PowerSupply => L.T("Alimentation"),
        SensorCategory.System => L.T("Système"),
        _ => L.T("Autres"),
    };

    public static string ShortTextOf(SourceState state) => state switch
    {
        SourceState.Connected => L.T("Connecté"),
        SourceState.Stale => L.T("Données figées"),
        SourceState.SourceNotRunning => L.T("HWiNFO non lancé"),
        SourceState.SharingDisabled => L.T("Partage désactivé"),
        SourceState.Incompatible => L.T("Format incompatible"),
        SourceState.Error => L.T("Erreur de lecture"),
        _ => L.T("Connexion…"),
    };

    private static SolidColorBrush Brush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}
