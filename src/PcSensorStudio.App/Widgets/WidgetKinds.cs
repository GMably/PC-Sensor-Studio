using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.App.Widgets;

/// <summary>Nom, description et icône d'un type de widget.</summary>
public sealed record WidgetKindInfo(WidgetKind Kind, string Title, string Description, string Glyph);

/// <summary>Présentation des types de widgets (catalogue, liste, éditeur).</summary>
public static class WidgetKinds
{
    public static IReadOnlyList<WidgetKindInfo> All { get; } =
    [
        new(WidgetKind.Panoramic, "Barre panoramique", "L'heure et les mesures essentielles côte à côte : processeur, carte graphique, mémoire, réseau.", "\uE7F4"),
        new(WidgetKind.Gauge, "Jauge", "Un capteur en grand, sur un arc de 270° (utilisation du processeur au départ).", "\uEC48"),
        new(WidgetKind.Text, "Valeurs texte", "Quelques valeurs sobres, empilées (températures du processeur et de la carte graphique au départ).", "\uE8D2"),
        new(WidgetKind.Graph, "Courbes", "L'évolution de chaque capteur, d'une minute à une heure (utilisation du processeur et de la carte graphique au départ).", "\uE9D2"),
        new(WidgetKind.Detailed, "Fiche détaillée", "Valeur actuelle, minimum, moyenne et maximum de HWiNFO, avec une petite courbe (processeur au départ).", "\uE8FD"),
        new(WidgetKind.Panel, "Panneau", "Plusieurs capteurs, des textes, l'heure et des courbes dans un même cadre, placés où vous voulez.", "\uF246"),
        new(WidgetKind.Backdrop, "Fond", "Un simple fond, à étirer derrière plusieurs panneaux.", "\uE7FB"),
        new(WidgetKind.Volume, "Volume", "Le volume de Windows, sur une barre fine : molette pour le régler, icône au survol pour couper le son.", "\uE767"),
        new(WidgetKind.Custom, "Personnalisé", "Composez librement : pour chaque capteur, une valeur, une barre ou une courbe, et l'heure si vous le souhaitez.", "\uE771"),
    ];

    /// <summary>Types proposés dans l'éditeur (un fond ou un volume n'a pas de capteur : le changer de type n'aurait pas de sens).</summary>
    public static IReadOnlyList<WidgetKindInfo> Choices { get; } = All.Where(k => k.Kind is not (WidgetKind.Backdrop or WidgetKind.Volume)).ToList();

    /// <summary>Types du catalogue général ; les panneaux et les fonds ont leur propre section.</summary>
    public static IReadOnlyList<WidgetKindInfo> Classic { get; } = All.Where(k => k.Kind is not (WidgetKind.Backdrop or WidgetKind.Panel)).ToList();

    /// <summary>Nom d'un capteur dans une liste d'éléments : la courbe d'un capteur se distingue de sa valeur.</summary>
    public static string LabelFor(WidgetItem item)
    {
        var label = item.Label ?? item.LabelHint ?? "Capteur";
        return item.Panel is null ? label : item.Display switch
        {
            WidgetItemDisplay.Graph => $"{label} (courbe)",
            WidgetItemDisplay.Bar => $"{label} (barre)",
            _ => label,
        };
    }

    public static WidgetKindInfo For(WidgetKind kind) => All.FirstOrDefault(k => k.Kind == kind) ?? All[2];
}
