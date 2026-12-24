using PcSensorStudio.Core.Sensors;

namespace PcSensorStudio.Core.Widgets;

/// <summary>Capteurs « classiques » recherchés automatiquement pour composer les widgets par défaut.</summary>
public enum SensorPreset
{
    CpuUsage,
    CpuTemperature,
    CpuPower,
    GpuUsage,
    GpuTemperature,
    GpuHotspot,
    GpuPower,
    VramUsed,
    RamLoad,
    RamUsed,
    NetworkDownload,
    NetworkUpload,
    CpuCcdTemperature,
    CpuVoltage,
    CpuClock,
    GpuVoltage,
    GpuClock,
    RamAvailable,
    VramActivity,
    VramTemperature,
    VramClock,
}

/// <summary>
/// Retrouve les capteurs classiques parmi ceux exposés par HWiNFO, d'après leurs libellés d'origine.
/// </summary>
/// <remarks>
/// <para>Les libellés diffèrent selon le matériel (AMD, Intel, NVIDIA…) : chaque capteur a une liste de libellés
/// essayés dans l'ordre. Si aucun n'existe, le capteur est simplement absent (jamais de valeur inventée).</para>
/// <para>« GPU Memory Usage » n'est volontairement pas utilisé pour la VRAM : sur certaines cartes AMD
/// (RX 7900 XT notamment), HWiNFO l'expose en Mo avec une valeur incohérente (plus de 170 000 Mo).</para>
/// </remarks>
public static class SensorPresets
{
    private sealed record Rule(SensorCategory Category, string[] Labels, string? RequiredUnit = null);

    private static readonly Dictionary<SensorPreset, Rule[]> Rules = new()
    {
        [SensorPreset.CpuUsage] = [new(SensorCategory.Cpu, ["Total CPU Usage"])],
        [SensorPreset.CpuTemperature] =
            [new(SensorCategory.Cpu, ["CPU (Tctl/Tdie)", "CPU Package", "CPU (Tctl)", "CPU Die (average)", "Core Max", "CPU"])],
        [SensorPreset.CpuPower] = [new(SensorCategory.Cpu, ["CPU Package Power", "CPU PPT", "CPU Power"])],
        [SensorPreset.GpuUsage] = [new(SensorCategory.Gpu, ["GPU Utilization", "GPU Core Load", "GPU D3D Usage"])],
        [SensorPreset.GpuTemperature] = [new(SensorCategory.Gpu, ["GPU Temperature"])],
        [SensorPreset.GpuHotspot] = [new(SensorCategory.Gpu, ["GPU Hot Spot Temperature", "GPU Hotspot Temperature"])],
        [SensorPreset.GpuPower] =
            [new(SensorCategory.Gpu, ["Total Board Power (TBP)", "GPU Power", "Total Graphics Power (TGP)", "GPU Board Power"])],
        [SensorPreset.VramUsed] =
        [
            new(SensorCategory.Gpu, ["GPU Memory Allocated", "GPU D3D Memory Dedicated"]),
        ],
        [SensorPreset.RamLoad] = [new(SensorCategory.Memory, ["Physical Memory Load"])],
        [SensorPreset.RamUsed] = [new(SensorCategory.Memory, ["Physical Memory Used"])],
        [SensorPreset.NetworkDownload] = [new(SensorCategory.Network, ["Current DL rate"])],
        [SensorPreset.NetworkUpload] = [new(SensorCategory.Network, ["Current UP rate"])],
        [SensorPreset.CpuCcdTemperature] = [new(SensorCategory.Cpu, ["CPU CCD1 (Tdie)"])],
        [SensorPreset.CpuVoltage] =
        [
            new(SensorCategory.Cpu, ["CPU VDDCR_VDD Voltage (SVI3 TFN)", "CPU Core Voltage (SVI3 TFN)", "CPU Core Voltage (SVI2 TFN)"]),
            new(SensorCategory.Motherboard, ["Vcore"]),
            new(SensorCategory.Cpu, ["Core 0 VID", "P-core 0 VID"]),
        ],
        [SensorPreset.CpuClock] = [new(SensorCategory.Cpu, ["Average Effective Clock", "Core 0 Clock", "P-core 0 Clock"])],
        [SensorPreset.GpuVoltage] = [new(SensorCategory.Gpu, ["GPU Core Voltage (VDDCR_GFX)", "GPU Core Voltage"])],
        [SensorPreset.GpuClock] = [new(SensorCategory.Gpu, ["GPU Clock", "GPU Front End Clock"])],
        [SensorPreset.RamAvailable] = [new(SensorCategory.Memory, ["Physical Memory Available"])],
        [SensorPreset.VramActivity] = [new(SensorCategory.Gpu, ["GPU Memory Controller Utilization", "GPU Memory Controller Load"])],
        [SensorPreset.VramTemperature] = [new(SensorCategory.Gpu, ["GPU Memory Junction Temperature"])],
        [SensorPreset.VramClock] = [new(SensorCategory.Gpu, ["GPU Memory Clock"])],
    };

    /// <summary>Libellé court proposé pour l'affichage dans un widget.</summary>
    public static string ShortLabel(SensorPreset preset) => L.T(FrenchLabel(preset));

    /// <summary>Ce libellé en français, clé de ses traductions.</summary>
    internal static string FrenchLabel(SensorPreset preset) => preset switch
    {
        SensorPreset.CpuUsage => "CPU",
        SensorPreset.CpuTemperature => "Temp. CPU",
        SensorPreset.CpuPower => "Conso. CPU",
        SensorPreset.GpuUsage => "GPU",
        SensorPreset.GpuTemperature => "Temp. GPU",
        SensorPreset.GpuHotspot => "Hotspot GPU",
        SensorPreset.GpuPower => "Conso. GPU",
        SensorPreset.VramUsed => "VRAM",
        SensorPreset.RamLoad => "RAM",
        SensorPreset.RamUsed => "RAM utilisée",
        SensorPreset.NetworkDownload => "Réception",
        SensorPreset.NetworkUpload => "Envoi",
        SensorPreset.CpuCcdTemperature => "Temp. CCD1",
        SensorPreset.CpuVoltage => "Tension CPU",
        SensorPreset.CpuClock => "Fréquence CPU",
        SensorPreset.GpuVoltage => "Tension GPU",
        SensorPreset.GpuClock => "Fréquence GPU",
        SensorPreset.RamAvailable => "RAM disponible",
        SensorPreset.VramActivity => "Activité VRAM",
        SensorPreset.VramTemperature => "Temp. VRAM",
        SensorPreset.VramClock => "Fréquence VRAM",
        _ => preset.ToString(),
    };

    /// <summary>Cherche le capteur correspondant, ou <c>null</c> s'il n'est pas exposé par HWiNFO.</summary>
    public static SensorReading? Find(SensorSnapshot snapshot, SensorPreset preset)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        foreach (var rule in Rules[preset])
        {
            foreach (var label in rule.Labels)
            {
                // S'il y a plusieurs candidats (plusieurs cartes réseau…), on garde le plus actif.
                SensorReading? best = null;
                foreach (var reading in snapshot.Readings)
                {
                    if (reading.Category == rule.Category
                        && string.Equals(reading.OriginalLabel, label, StringComparison.OrdinalIgnoreCase)
                        && (rule.RequiredUnit is null || reading.Unit == rule.RequiredUnit)
                        && (best is null || reading.Maximum > best.Maximum))
                    {
                        best = reading;
                    }
                }

                if (best is not null)
                {
                    return best;
                }
            }
        }

        return null;
    }

    /// <summary>Crée l'élément de widget correspondant à un capteur classique, s'il existe.</summary>
    public static WidgetItem? CreateItem(SensorSnapshot snapshot, SensorPreset preset) =>
        Find(snapshot, preset) is { } reading ? WidgetItemFactory.FromReading(snapshot, reading, ShortLabel(preset)) : null;
}
