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

        return new WidgetDefinition { Kind = WidgetKind.Panoramic, Name = "Barre panoramique", Items = items };
    }

    /// <summary>Jauge d'un capteur classique (utilisation du processeur par défaut).</summary>
    public static WidgetDefinition CreateGauge(SensorSnapshot? snapshot, SensorPreset preset = SensorPreset.CpuUsage)
    {
        var item = snapshot is null ? null : SensorPresets.CreateItem(snapshot, preset);
        return new WidgetDefinition
        {
            Kind = WidgetKind.Gauge,
            Name = $"Jauge {SensorPresets.ShortLabel(preset)}",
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

        return new WidgetDefinition { Kind = WidgetKind.Text, Name = "Températures", Items = items };
    }

    /// <summary>Widget créé depuis un relevé choisi par l'utilisateur.</summary>
    public static WidgetDefinition CreateForReading(SensorSnapshot snapshot, SensorReading reading, WidgetKind kind)
    {
        var item = WidgetItemFactory.FromReading(snapshot, reading);
        return new WidgetDefinition
        {
            Kind = kind,
            Name = reading.Label,
            Items = kind == WidgetKind.Panoramic ? [WidgetItem.Clock(), item] : [item],
        };
    }
}
