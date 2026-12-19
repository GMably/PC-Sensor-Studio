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
        new(WidgetKind.Graph, "Courbes", "L'évolution de chaque capteur sur 1, 5, 15 ou 60 minutes (utilisation du processeur et de la carte graphique au départ).", "\uE9D2"),
        new(WidgetKind.Detailed, "Fiche détaillée", "Valeur actuelle, minimum, moyenne et maximum de HWiNFO, avec une petite courbe (processeur au départ).", "\uE8FD"),
        new(WidgetKind.Custom, "Personnalisé", "Composez librement : pour chaque capteur, une valeur, une barre ou une courbe, et l'heure si vous le souhaitez.", "\uE771"),
    ];

    public static WidgetKindInfo For(WidgetKind kind) => All.FirstOrDefault(k => k.Kind == kind) ?? All[2];
}
