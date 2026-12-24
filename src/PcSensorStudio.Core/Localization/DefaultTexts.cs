using System.Globalization;
using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.Core.Localization;

/// <summary>
/// Noms que l'application donne elle-même aux widgets et aux capteurs (« Temp. CPU », « Carte graphique »…). Ils sont enregistrés
/// avec les widgets : au changement de langue, ceux que l'utilisateur n'a pas modifiés sont traduits, les autres ne bougent pas.
/// </summary>
public static class DefaultTexts
{
    private static readonly string[] Names =
    [
        "Barre panoramique", "Températures", "Courbes", "Processeur", "Carte graphique", "Personnalisé", "Volume",
        "Fond", "Panneau", "Date et heure", "Essentiel", "Jeu", "Bureau", "Texte", "Barre des tâches",
    ];

    /// <summary>Traduit un nom donné par l'application ; tout autre texte est rendu tel quel.</summary>
    /// <param name="text">Texte enregistré.</param>
    /// <param name="from">Langue dans laquelle il a été enregistré.</param>
    /// <param name="to">Langue voulue.</param>
    public static string? Translate(string? text, string from, string to) =>
        text is null || from == to || All(from).IndexOf(text) is not (>= 0 and var index) ? text : All(to)[index];

    /// <summary>Traduit les noms donnés par l'application dans un widget, et le format de ses dates.</summary>
    public static WidgetDefinition Translate(WidgetDefinition widget, string from, string to)
    {
        ArgumentNullException.ThrowIfNull(widget);
        return from == to ? widget : widget with
        {
            Name = Translate(widget.Name, from, to) ?? widget.Name,
            Items = [.. widget.Items.Select(i => i with
            {
                Label = Translate(i.Label, from, to),
                Panel = i.Panel is { Format: { } format } panel && format == L.In(from, "d MMMM yyyy")
                    ? panel with { Format = L.In(to, "d MMMM yyyy") }
                    : i.Panel,
            })],
        };
    }

    /// <summary>Tous ces noms dans une langue, toujours dans le même ordre.</summary>
    private static List<string> All(string code)
    {
        var labels = Enum.GetValues<SensorPreset>().Select(p => L.In(code, SensorPresets.FrenchLabel(p))).ToList();
        var gauge = L.In(code, "Jauge {0}");
        var module = L.In(code, "Temp. RAM {0}");
        return
        [
            .. labels,
            .. Names.Select(n => L.In(code, n)),
            .. labels.Select(l => string.Format(CultureInfo.InvariantCulture, gauge, l)),
            .. Enumerable.Range(1, 4).Select(i => string.Format(CultureInfo.InvariantCulture, module, i)),
        ];
    }
}
