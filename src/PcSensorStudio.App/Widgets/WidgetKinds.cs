using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.App.Widgets;

/// <summary>Nom, description et icône d'un type de widget.</summary>
public sealed record WidgetKindInfo(WidgetKind Kind, string Title, string Description, string Glyph);

/// <summary>Présentation des types de widgets (catalogue, liste, éditeur).</summary>
public static class WidgetKinds
{
    public static IReadOnlyList<WidgetKindInfo> All =>
    [
        new(WidgetKind.Panoramic, L.T("Barre panoramique"), L.T("L'heure et les mesures essentielles côte à côte : processeur, carte graphique, mémoire, réseau."), "\uE7F4"),
        new(WidgetKind.Gauge, L.T("Jauge"), L.T("Un capteur en grand, sur un arc de 270° (utilisation du processeur au départ)."), "\uEC48"),
        new(WidgetKind.Text, L.T("Valeurs texte"), L.T("Quelques valeurs sobres, empilées (températures du processeur et de la carte graphique au départ)."), "\uE8D2"),
        new(WidgetKind.Graph, L.T("Courbes"), L.T("L'évolution de chaque capteur, d'une minute à une heure (utilisation du processeur et de la carte graphique au départ)."), "\uE9D2"),
        new(WidgetKind.Detailed, L.T("Fiche détaillée"), L.T("Valeur actuelle, minimum, moyenne et maximum, avec une petite courbe (processeur au départ)."), "\uE8FD"),
        new(WidgetKind.Panel, L.T("Panneau"), L.T("Plusieurs capteurs, des textes, l'heure et des courbes dans un même cadre, placés où vous voulez."), "\uF246"),
        new(WidgetKind.Backdrop, L.T("Fond"), L.T("Un simple fond, à étirer derrière plusieurs panneaux."), "\uE7FB"),
        new(WidgetKind.Volume, L.T("Volume"), L.T("Le volume de Windows, sur une barre fine : molette pour le régler, icône au survol pour couper le son."), "\uE767"),
        new(WidgetKind.Taskbar, L.T("Barre des tâches"), L.T("Quelques valeurs dans la barre des tâches de Windows, sur l'écran de votre choix ou sur tous. En mode édition, faites-le glisser le long de la barre."), "\uE90E"),
        new(WidgetKind.Custom, L.T("Personnalisé"), L.T("Composez librement : pour chaque capteur, une valeur, une barre ou une courbe, et l'heure si vous le souhaitez."), "\uE771"),
    ];

    /// <summary>Types proposés dans l'éditeur (un fond ou un volume n'a pas de capteur, et la barre des tâches n'est pas le bureau : les changer de type n'aurait pas de sens).</summary>
    public static IReadOnlyList<WidgetKindInfo> Choices => All.Where(k => k.Kind is not (WidgetKind.Backdrop or WidgetKind.Volume or WidgetKind.Taskbar)).ToList();

    /// <summary>Types du catalogue général ; les panneaux et les fonds ont leur propre section.</summary>
    public static IReadOnlyList<WidgetKindInfo> Classic => All.Where(k => k.Kind is not (WidgetKind.Backdrop or WidgetKind.Panel)).ToList();

    /// <summary>Nom d'un capteur dans une liste d'éléments : la courbe d'un capteur se distingue de sa valeur.</summary>
    public static string LabelFor(WidgetItem item)
    {
        var label = item.Label ?? item.LabelHint ?? L.T("Capteur");
        return item.Panel is null ? label : item.Display switch
        {
            WidgetItemDisplay.Graph => L.T("{0} (courbe)", label),
            WidgetItemDisplay.Bar => L.T("{0} (barre)", label),
            _ => label,
        };
    }

    public static WidgetKindInfo For(WidgetKind kind) => All.FirstOrDefault(k => k.Kind == kind) ?? All[2];
}
