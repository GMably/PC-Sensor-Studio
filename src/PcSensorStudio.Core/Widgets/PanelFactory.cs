using System.Globalization;
using PcSensorStudio.Core.Sensors;

namespace PcSensorStudio.Core.Widgets;

/// <summary>Panneaux prêts à l'emploi proposés dans le catalogue.</summary>
public enum PanelTemplate
{
    Empty,
    Cpu,
    Gpu,
    Ram,
    Vram,
    DateTime,
    Backdrop,
}

/// <summary>
/// Compose les panneaux de départ à partir des capteurs réellement détectés (les absents sont omis). Les couleurs
/// restent celles du thème appliqué. Les panneaux n'ont pas de fond : c'est le rôle du widget « Fond », posé derrière.
/// </summary>
public static class PanelFactory
{
    private const double Width = PanelLayout.DefaultWidth;
    private const double Left = PanelLayout.Margin;
    private const double Right = Width - PanelLayout.Margin;
    private const double TitleSize = 14;
    private const double DetailSize = 12.5;

    // Lignes de texte sous la courbe.
    private const double Line1 = 48;
    private const double Line2 = 67;
    private const double Line3 = 84;

    public static WidgetDefinition Create(PanelTemplate template, SensorSnapshot? snapshot) => template switch
    {
        PanelTemplate.Cpu => Panel("CPU", CpuItems(snapshot)),
        PanelTemplate.Gpu => Panel("GPU", GpuItems(snapshot)),
        PanelTemplate.Ram => Panel("RAM", RamItems(snapshot)),
        PanelTemplate.Vram => Panel("vRAM", VramItems(snapshot)),
        PanelTemplate.DateTime => Panel(L.T("Date et heure"), DateItems()) with { Width = 240, Height = 132 },
        PanelTemplate.Backdrop => new WidgetDefinition { Kind = WidgetKind.Backdrop, Name = L.T("Fond"), Width = 480, Height = 260 },
        _ => Panel(L.T("Panneau"), []),
    };

    private static WidgetDefinition Panel(string name, IEnumerable<WidgetItem?> items) => new()
    {
        Kind = WidgetKind.Panel,
        Name = name,
        Width = Width,
        Height = PanelLayout.DefaultHeight,
        Items = items.OfType<WidgetItem>().ToList(),
        Appearance = new WidgetAppearance { BackgroundOpacity = 0, ShowBorder = false },
    };

    private static IEnumerable<WidgetItem?> CpuItems(SensorSnapshot? snapshot) =>
    [
        Graph(snapshot, SensorPreset.CpuUsage),
        Title(snapshot, SensorPreset.CpuUsage, "CPU: "),
        Value(snapshot, SensorPreset.CpuVoltage, Left, Line2, PanelAlignment.Left, PanelTone.Secondary),
        Value(snapshot, SensorPreset.CpuPower, Left, Line3, PanelAlignment.Left, PanelTone.Secondary, decimals: 0),

        // Température réelle des cœurs (CCD1), puis celle que suivent les ventilateurs (Tctl/Tdie).
        Value(snapshot, SensorPreset.CpuCcdTemperature, Right - 40, Line1, PanelAlignment.Right, decimals: 0, suffix: " /"),
        Value(snapshot, SensorPreset.CpuTemperature, Right, Line1, PanelAlignment.Right, decimals: 0),
        Value(snapshot, SensorPreset.CpuClock, Right, Line2, PanelAlignment.Right),
    ];

    private static IEnumerable<WidgetItem?> GpuItems(SensorSnapshot? snapshot) =>
    [
        Graph(snapshot, SensorPreset.GpuUsage),
        Title(snapshot, SensorPreset.GpuUsage, "GPU: "),
        Value(snapshot, SensorPreset.GpuVoltage, Left, Line2, PanelAlignment.Left, PanelTone.Secondary),
        Value(snapshot, SensorPreset.GpuPower, Left, Line3, PanelAlignment.Left, PanelTone.Secondary, decimals: 0),
        Value(snapshot, SensorPreset.GpuTemperature, Right - 40, Line1, PanelAlignment.Right, decimals: 0, suffix: " /"),
        Value(snapshot, SensorPreset.GpuHotspot, Right, Line1, PanelAlignment.Right, decimals: 0),
        Value(snapshot, SensorPreset.GpuClock, Right, Line2, PanelAlignment.Right),
    ];

    private static IEnumerable<WidgetItem?> RamItems(SensorSnapshot? snapshot)
    {
        yield return Graph(snapshot, SensorPreset.RamLoad);
        yield return Title(snapshot, SensorPreset.RamLoad, "RAM: ");
        if (snapshot is null)
        {
            yield break;
        }

        // HWiNFO ne donne pas la mémoire totale : c'est la mémoire utilisée plus la mémoire disponible.
        var total = SensorPresets.Find(snapshot, SensorPreset.RamUsed) is { } used
            && SensorPresets.Find(snapshot, SensorPreset.RamAvailable) is { } available
            && used.Unit == available.Unit
                ? PanelText.ForSensor(new PanelElement { Decimals = 0 }, used.Value + available.Value, used.Unit, CultureInfo.CurrentCulture)
                : null;
        yield return Value(snapshot, SensorPreset.RamUsed, Right, Line1, PanelAlignment.Right, suffix: total is null ? null : $" / {total}");

        // Une température par barrette.
        var modules = snapshot.Readings
            .Where(r => r.Category == SensorCategory.Memory && r.Type == SensorReadingType.Temperature)
            .Take(4)
            .ToList();
        for (var i = 0; i < modules.Count; i++)
        {
            yield return WidgetItemFactory.FromReading(snapshot, modules[i], L.T("Temp. RAM {0}", i + 1)) with
            {
                Panel = new PanelElement
                {
                    X = Left + (i * 48),
                    Y = Line2,
                    FontSize = DetailSize,
                    Tone = PanelTone.Secondary,
                    Decimals = 0,
                    Suffix = i < modules.Count - 1 ? " /" : null,
                },
            };
        }
    }

    private static IEnumerable<WidgetItem?> VramItems(SensorSnapshot? snapshot) =>
    [
        Graph(snapshot, SensorPreset.VramUsed),
        Title(snapshot, SensorPreset.VramActivity, "vRAM: "),
        Value(snapshot, SensorPreset.VramUsed, Right, Line1, PanelAlignment.Right),
        Value(snapshot, SensorPreset.VramTemperature, Left, Line2, PanelAlignment.Left, PanelTone.Secondary, decimals: 0),
        Value(snapshot, SensorPreset.VramClock, Right, Line2, PanelAlignment.Right),
    ];

    private static IEnumerable<WidgetItem?> DateItems() =>
    [
        Clock("dddd", 4, 30, bold: true, PanelTone.Primary),
        Clock(L.T("d MMMM yyyy"), 47, 16, bold: false, PanelTone.Secondary),
        Clock("HH:mm", 74, 34, bold: true, PanelTone.Primary),
    ];

    private static WidgetItem Clock(string format, double y, double size, bool bold, PanelTone tone) => WidgetItem.Clock() with
    {
        Panel = new PanelElement { X = 120, Y = y, Alignment = PanelAlignment.Center, FontSize = size, Bold = bold, Tone = tone, Format = format },
    };

    private static WidgetItem? Graph(SensorSnapshot? snapshot, SensorPreset preset) => Item(snapshot, preset) is { } item
        ? item with
        {
            Display = WidgetItemDisplay.Graph,
            Panel = new PanelElement { X = Left, Y = 6, Width = Right - Left, Height = 36, Tone = PanelTone.Accent },
        }
        : null;

    private static WidgetItem? Title(SensorSnapshot? snapshot, SensorPreset preset, string prefix) => Item(snapshot, preset) is { } item
        ? item with { Panel = new PanelElement { X = Left, Y = Line1 - 1, FontSize = TitleSize, Bold = true, Prefix = prefix, Decimals = 0 } }
        : null;

    private static WidgetItem? Value(
        SensorSnapshot? snapshot,
        SensorPreset preset,
        double x,
        double y,
        PanelAlignment alignment,
        PanelTone tone = PanelTone.Primary,
        int? decimals = null,
        string? suffix = null) => Item(snapshot, preset) is { } item
        ? item with
        {
            Panel = new PanelElement { X = x, Y = y, Alignment = alignment, FontSize = DetailSize, Tone = tone, Decimals = decimals, Suffix = suffix },
        }
        : null;

    private static WidgetItem? Item(SensorSnapshot? snapshot, SensorPreset preset) =>
        snapshot is null ? null : SensorPresets.CreateItem(snapshot, preset);
}
