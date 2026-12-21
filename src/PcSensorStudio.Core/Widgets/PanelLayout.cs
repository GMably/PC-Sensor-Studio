namespace PcSensorStudio.Core.Widgets;

/// <summary>Dimensions des panneaux et placement automatique des éléments qui n'ont pas encore de place.</summary>
public static class PanelLayout
{
    public const double DefaultWidth = 220;
    public const double DefaultHeight = 110;

    /// <summary>Hauteur de départ du widget de volume : la barre et son texte.</summary>
    public const double VolumeHeight = 40;

    public const double MinWidth = 20;
    public const double MinHeight = 10;
    public const double MaxWidth = 8000;
    public const double MaxHeight = 4500;

    /// <summary>Marge entre le bord du panneau et les éléments placés automatiquement.</summary>
    public const double Margin = 8;

    /// <summary>L'élément occupe un cadre de taille fixe (courbe ou barre), et non la place de son texte.</summary>
    public static bool HasFixedSize(WidgetItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.Kind == WidgetItemKind.Sensor && item.Display != WidgetItemDisplay.Value;
    }

    public static double CleanWidth(double? width) => Clean(width, DefaultWidth, MinWidth, MaxWidth);

    public static double CleanHeight(double? height) => Clean(height, DefaultHeight, MinHeight, MaxHeight);

    /// <summary>
    /// Donne une place aux éléments qui n'en ont pas (capteur ajouté depuis la liste, widget d'un autre type changé en
    /// panneau) : sous les autres, à gauche. Le panneau s'agrandit vers le bas s'il le faut.
    /// </summary>
    public static (IReadOnlyList<WidgetItem> Items, double Height) Place(IReadOnlyList<WidgetItem> items, double width, double height)
    {
        ArgumentNullException.ThrowIfNull(items);

        var bottom = items.Where(i => i.Panel is not null).Select(i => i.Panel!.Y + EstimateHeight(i)).DefaultIfEmpty(4).Max();
        var placed = new List<WidgetItem>(items.Count);
        var grown = height;
        foreach (var item in items)
        {
            if (item.Panel is { } panel)
            {
                placed.Add(item with { Panel = panel.Normalize() });
                continue;
            }

            var positioned = item with { Panel = Default(item, width) with { X = Margin, Y = Math.Round(bottom + 2) } };
            bottom = positioned.Panel!.Y + EstimateHeight(positioned);
            grown = Math.Max(grown, Math.Ceiling(bottom + 4));
            placed.Add(positioned with { Panel = positioned.Panel.Normalize() });
        }

        return (placed, Math.Min(grown, MaxHeight));
    }

    /// <summary>Hauteur approximative d'un élément (la hauteur exacte d'un texte dépend de sa police).</summary>
    public static double EstimateHeight(WidgetItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var panel = item.Panel ?? new PanelElement();
        return HasFixedSize(item) ? panel.Height : Math.Ceiling(panel.FontSize * 1.35);
    }

    private static PanelElement Default(WidgetItem item, double width) => item switch
    {
        { Kind: WidgetItemKind.Clock } => new PanelElement { FontSize = 24, Bold = true, Format = "HH:mm" },
        { Kind: WidgetItemKind.Text } => new PanelElement(),
        { Display: WidgetItemDisplay.Graph } => new PanelElement { Width = Math.Max(20, width - (2 * Margin)), Tone = PanelTone.Accent },
        { Display: WidgetItemDisplay.Bar } => new PanelElement { Width = Math.Max(20, width - (2 * Margin)), Height = 5, Tone = PanelTone.Accent },
        _ => new PanelElement { Prefix = DefaultPrefix(item.Label ?? item.LabelHint, width) },
    };

    /// <summary>Nom du capteur devant sa valeur, sauf s'il est trop long : la valeur sortirait du panneau.</summary>
    private static string? DefaultPrefix(string? label, double width)
    {
        // Environ une demi-hauteur de texte par caractère, en gardant la place d'une valeur et de son unité.
        const double characterWidth = 7;
        const int valueLength = 10;
        return label is not null && (label.Length + valueLength) * characterWidth <= width - (2 * Margin) ? $"{label}: " : null;
    }

    private static double Clean(double? value, double fallback, double minimum, double maximum) =>
        value is { } number && double.IsFinite(number) ? Math.Clamp(Math.Round(number), minimum, maximum) : fallback;
}
