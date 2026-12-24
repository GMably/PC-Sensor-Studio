using PcSensorStudio.Core.Sensors;

namespace PcSensorStudio.Core.Widgets;

/// <summary>
/// Compose les widgets proposés par défaut à partir des capteurs réellement détectés.
/// </summary>
public static class WidgetFactory
{
    private static readonly SensorPreset[] PanoramicPresets =
    [
        SensorPreset.CpuUsage,
        SensorPreset.CpuTemperature,
        SensorPreset.GpuUsage,
        SensorPreset.GpuTemperature,
        SensorPreset.RamLoad,
        SensorPreset.VramUsed,
        SensorPreset.NetworkDownload,
        SensorPreset.NetworkUpload,
    ];

    /// <summary>Barre panoramique : heure, puis les capteurs classiques trouvés (les absents sont omis).</summary>
    public static WidgetDefinition CreatePanoramic(SensorSnapshot? snapshot)
    {
        var items = new List<WidgetItem> { WidgetItem.Clock() };
        if (snapshot is not null)
        {
            foreach (var preset in PanoramicPresets)
            {
                if (SensorPresets.CreateItem(snapshot, preset) is { } item)
                {
                    items.Add(item);
                }
            }
        }

        return new WidgetDefinition { Kind = WidgetKind.Panoramic, Name = L.T("Barre panoramique"), Items = items };
    }

    /// <summary>Jauge d'un capteur classique (utilisation du processeur par défaut).</summary>
    public static WidgetDefinition CreateGauge(SensorSnapshot? snapshot, SensorPreset preset = SensorPreset.CpuUsage)
    {
        var item = snapshot is null ? null : SensorPresets.CreateItem(snapshot, preset);
        return new WidgetDefinition
        {
            Kind = WidgetKind.Gauge,
            Name = L.T("Jauge {0}", SensorPresets.ShortLabel(preset)),
            Items = item is null ? [] : [item],
        };
    }

    /// <summary>Widget texte : températures du processeur et de la carte graphique par défaut.</summary>
    public static WidgetDefinition CreateText(SensorSnapshot? snapshot)
    {
        var items = new List<WidgetItem>();
        if (snapshot is not null)
        {
            foreach (var preset in new[] { SensorPreset.CpuTemperature, SensorPreset.GpuTemperature })
            {
                if (SensorPresets.CreateItem(snapshot, preset) is { } item)
                {
                    items.Add(item);
                }
            }
        }

        return new WidgetDefinition { Kind = WidgetKind.Text, Name = L.T("Températures"), Items = items };
    }

    /// <summary>Courbes de l'utilisation du processeur et de la carte graphique.</summary>
    public static WidgetDefinition CreateGraph(SensorSnapshot? snapshot, params SensorPreset[] presets) => new()
    {
        Kind = WidgetKind.Graph,
        Name = L.T("Courbes"),
        Items = Items(snapshot, presets.Length > 0 ? presets : [SensorPreset.CpuUsage, SensorPreset.GpuUsage]),
    };

    /// <summary>Fiche détaillée du processeur : utilisation, température, puissance.</summary>
    public static WidgetDefinition CreateDetailed(SensorSnapshot? snapshot, string? name = null, params SensorPreset[] presets) => new()
    {
        Kind = WidgetKind.Detailed,
        Name = name ?? L.T("Processeur"),
        Items = Items(snapshot, presets.Length > 0 ? presets : [SensorPreset.CpuUsage, SensorPreset.CpuTemperature, SensorPreset.CpuPower]),
    };

    /// <summary>Widget personnalisé : un exemple de chaque affichage, à modifier dans l'éditeur.</summary>
    public static WidgetDefinition CreateCustom(SensorSnapshot? snapshot)
    {
        var items = new List<WidgetItem>();
        if (snapshot is not null)
        {
            Add(SensorPreset.CpuUsage, WidgetItemDisplay.Graph);
            Add(SensorPreset.CpuTemperature, WidgetItemDisplay.Bar);
            Add(SensorPreset.GpuTemperature, WidgetItemDisplay.Bar);
            Add(SensorPreset.RamUsed, WidgetItemDisplay.Value);
        }

        return new WidgetDefinition { Kind = WidgetKind.Custom, Name = L.T("Personnalisé"), Items = items };

        void Add(SensorPreset preset, WidgetItemDisplay display)
        {
            if (SensorPresets.CreateItem(snapshot!, preset) is { } item)
            {
                items.Add(item with { Display = display });
            }
        }
    }

    /// <summary>Volume de Windows : sans fond, comme les panneaux, pour se poser sur le même « Fond ».</summary>
    public static WidgetDefinition CreateVolume() => new()
    {
        Kind = WidgetKind.Volume,
        Name = L.T("Volume"),
        Width = PanelLayout.DefaultWidth,
        Height = PanelLayout.VolumeHeight,
        Appearance = new WidgetAppearance { BackgroundOpacity = 0, ShowBorder = false, CornerRadius = 10 },
    };

    /// <summary>Barre des tâches : utilisation et température du processeur et de la carte graphique.</summary>
    public static WidgetDefinition CreateTaskbar(SensorSnapshot? snapshot) => new()
    {
        Kind = WidgetKind.Taskbar,
        Name = L.T("Barre des tâches"),
        Items = Items(snapshot, [SensorPreset.CpuUsage, SensorPreset.CpuTemperature, SensorPreset.GpuUsage, SensorPreset.GpuTemperature]),
        Appearance = new WidgetAppearance { ShowBorder = false, CornerRadius = 8 },
    };

    /// <summary>Widget d'un type donné, avec ses capteurs par défaut.</summary>
    public static WidgetDefinition Create(WidgetKind kind, SensorSnapshot? snapshot) => kind switch
    {
        WidgetKind.Panoramic => CreatePanoramic(snapshot),
        WidgetKind.Gauge => CreateGauge(snapshot),
        WidgetKind.Graph => CreateGraph(snapshot),
        WidgetKind.Detailed => CreateDetailed(snapshot),
        WidgetKind.Custom => CreateCustom(snapshot),
        WidgetKind.Panel => PanelFactory.Create(PanelTemplate.Empty, snapshot),
        WidgetKind.Backdrop => PanelFactory.Create(PanelTemplate.Backdrop, snapshot),
        WidgetKind.Volume => CreateVolume(),
        WidgetKind.Taskbar => CreateTaskbar(snapshot),
        _ => CreateText(snapshot),
    };

    /// <summary>Éléments correspondant aux capteurs classiques trouvés (les absents sont omis).</summary>
    public static List<WidgetItem> Items(SensorSnapshot? snapshot, IEnumerable<SensorPreset> presets)
    {
        var items = new List<WidgetItem>();
        if (snapshot is not null)
        {
            foreach (var preset in presets)
            {
                if (SensorPresets.CreateItem(snapshot, preset) is { } item)
                {
                    items.Add(item);
                }
            }
        }

        return items;
    }

    /// <summary>Widget créé depuis un relevé choisi par l'utilisateur.</summary>
    public static WidgetDefinition CreateForReading(SensorSnapshot snapshot, SensorReading reading, WidgetKind kind)
    {
        var item = WidgetItemFactory.FromReading(snapshot, reading);
        return new WidgetDefinition
        {
            Kind = kind,
            Name = reading.Label,
            Items = kind == WidgetKind.Panoramic ? [WidgetItem.Clock(), item]
                : kind == WidgetKind.Custom ? [item with { Display = WidgetItemDisplay.Graph }]
                : [item],
        };
    }
}
