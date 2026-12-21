using PcSensorStudio.Core.Configuration;
using PcSensorStudio.Core.Sensors;
using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.Core.Profiles;

/// <summary>
/// Profil : une disposition complète (widgets, positions, tailles, capteurs, apparence) et, si on le souhaite,
/// le thème de l'application.
/// </summary>
public sealed record WidgetProfile
{
    /// <summary>Nombre maximal de widgets dans un profil (protège contre un fichier importé démesuré).</summary>
    public const int MaxWidgets = 64;

    /// <summary>Longueur maximale de la description.</summary>
    public const int MaxDescriptionLength = 300;

    public string Name { get; init; } = string.Empty;

    /// <summary>Courte description (profils prêts à l'emploi).</summary>
    public string? Description { get; init; }

    public DateTimeOffset CreatedAt { get; init; }

    public DateTimeOffset UpdatedAt { get; init; }

    /// <summary>Thème de l'application appliqué avec le profil. Vide : le thème n'est pas modifié.</summary>
    public AppTheme? Theme { get; init; }

    /// <summary>Thème personnalisé appliqué avec le profil (inclus en entier, pour suivre le profil sur un autre PC).</summary>
    public CustomTheme? CustomTheme { get; init; }

    public IReadOnlyList<WidgetDefinition> Widgets { get; init; } = [];

    public WidgetProfile Normalize() => this with
    {
        Name = WidgetDefinition.CleanText(Name) ?? "Profil",
        Description = WidgetDefinition.CleanText(Description, MaxDescriptionLength),
        Theme = Theme is { } theme && Enum.IsDefined(theme) ? theme : null,
        CustomTheme = CustomTheme?.Normalize(),
        Widgets = Widgets?
            .Where(w => w is not null)
            .Take(MaxWidgets)
            .Select(w => w.Normalize())
            .ToList() ?? [],
    };

    /// <summary>
    /// Widgets prêts à être affichés : chaque widget reçoit un nouvel identifiant, pour qu'appliquer deux fois
    /// le même profil ou importer un profil d'un autre PC ne crée jamais de doublon.
    /// </summary>
    public IReadOnlyList<WidgetDefinition> InstantiateWidgets() =>
        Widgets.Select(w => w with { Id = Guid.NewGuid() }).ToList();
}

/// <summary>
/// Profils prêts à l'emploi, composés à partir des capteurs réellement détectés : un capteur absent est omis,
/// jamais remplacé par une valeur inventée.
/// </summary>
public static class ProfileTemplates
{
    public static IReadOnlyList<WidgetProfile> Create(SensorSnapshot? snapshot)
    {
        var now = DateTimeOffset.Now;
        return
        [
            Profile(
                "Minimaliste",
                "Quatre valeurs essentielles, sans fond, discrètes sur le bureau.",
                new WidgetDefinition
                {
                    Kind = WidgetKind.Text,
                    Name = "Essentiel",
                    Items = WidgetFactory.Items(snapshot, [SensorPreset.CpuUsage, SensorPreset.CpuTemperature, SensorPreset.GpuTemperature, SensorPreset.RamLoad]),
                    Appearance = new WidgetAppearance { BackgroundOpacity = 0, ShowBorder = false },
                }),
            Profile(
                "Monitoring complet",
                "Barre panoramique, courbes et fiches détaillées du processeur et de la carte graphique.",
                WidgetFactory.CreatePanoramic(snapshot),
                WidgetFactory.CreateGraph(snapshot, SensorPreset.CpuUsage, SensorPreset.GpuUsage, SensorPreset.NetworkDownload),
                WidgetFactory.CreateDetailed(snapshot),
                WidgetFactory.CreateDetailed(snapshot, "Carte graphique", SensorPreset.GpuUsage, SensorPreset.GpuTemperature, SensorPreset.GpuHotspot, SensorPreset.GpuPower)),
            Profile(
                "Gaming",
                "Un petit bandeau toujours visible par-dessus les jeux (mode fenêtré ou plein écran fenêtré), qui laisse passer les clics.",
                new WidgetDefinition
                {
                    Kind = WidgetKind.Text,
                    Name = "Jeu",
                    Layer = WidgetLayer.Topmost,
                    ClickThrough = true,
                    Scale = 0.9,
                    Items = WidgetFactory.Items(snapshot, [SensorPreset.GpuUsage, SensorPreset.GpuTemperature, SensorPreset.VramUsed, SensorPreset.CpuUsage, SensorPreset.CpuTemperature]),
                    Appearance = new WidgetAppearance { BackgroundOpacity = 0.6 },
                }),
            Profile(
                "Bureau",
                "L'heure, le processeur, la mémoire et le réseau, dans une barre sobre.",
                new WidgetDefinition
                {
                    Kind = WidgetKind.Panoramic,
                    Name = "Bureau",
                    Items = [WidgetItem.Clock(), .. WidgetFactory.Items(snapshot, [SensorPreset.CpuUsage, SensorPreset.RamLoad, SensorPreset.NetworkDownload, SensorPreset.NetworkUpload])],
                }),
            Profile(
                "Températures",
                "Jauges des températures du processeur et de la carte graphique, et leurs courbes sur 15 minutes.",
                WidgetFactory.CreateGauge(snapshot, SensorPreset.CpuTemperature),
                WidgetFactory.CreateGauge(snapshot, SensorPreset.GpuTemperature),
                WidgetFactory.CreateGraph(snapshot, SensorPreset.CpuTemperature, SensorPreset.GpuTemperature, SensorPreset.GpuHotspot) with
                {
                    Name = "Températures",
                    HistorySeconds = 900,
                }),
        ];

        WidgetProfile Profile(string name, string description, params WidgetDefinition[] widgets) => new WidgetProfile
        {
            Name = name,
            Description = description,
            CreatedAt = now,
            UpdatedAt = now,
            Widgets = widgets,
        }.Normalize();
    }
}
