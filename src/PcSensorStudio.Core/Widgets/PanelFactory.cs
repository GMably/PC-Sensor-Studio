namespace PcSensorStudio.Core.Widgets;

/// <summary>Panneaux de départ proposés dans le catalogue.</summary>
public enum PanelTemplate
{
    Empty,
    DateTime,
    Backdrop,
}

/// <summary>
/// Compose les panneaux de départ. Ils ont le même fond que les autres widgets, aux couleurs du thème appliqué ;
/// l'éditeur permet de le retirer, par exemple pour poser plusieurs panneaux sur un même widget « Fond ».
/// </summary>
public static class PanelFactory
{
    public static WidgetDefinition Create(PanelTemplate template) => template switch
    {
        PanelTemplate.DateTime => Panel(L.T("Date et heure"), DateItems()) with { Width = 240, Height = 132 },
        PanelTemplate.Backdrop => new WidgetDefinition { Kind = WidgetKind.Backdrop, Name = L.T("Fond"), Width = 480, Height = 260 },
        _ => Panel(L.T("Panneau"), []),
    };

    private static WidgetDefinition Panel(string name, IReadOnlyList<WidgetItem> items) => new()
    {
        Kind = WidgetKind.Panel,
        Name = name,
        Width = PanelLayout.DefaultWidth,
        Height = PanelLayout.DefaultHeight,
        Items = items,
    };

    private static IReadOnlyList<WidgetItem> DateItems() =>
    [
        Clock("dddd", 4, 30, bold: true, PanelTone.Primary),
        Clock(L.T("d MMMM yyyy"), 47, 16, bold: false, PanelTone.Secondary),
        Clock("HH:mm", 74, 34, bold: true, PanelTone.Primary),
    ];

    private static WidgetItem Clock(string format, double y, double size, bool bold, PanelTone tone) => WidgetItem.Clock() with
    {
        Panel = new PanelElement { X = 120, Y = y, Alignment = PanelAlignment.Center, FontSize = size, Bold = bold, Tone = tone, Format = format },
    };
}
