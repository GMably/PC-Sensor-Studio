using PcSensorStudio.Core.Sensors;

namespace PcSensorStudio.Core.Widgets;

/// <summary>
/// Mémoire totale à laquelle comparer une quantité de mémoire utilisée. Sans elle, 3 Go sur 20 rempliraient une courbe
/// ou une barre autant que 20 Go sur 32.
/// </summary>
public static class MemoryCapacity
{
    private static readonly string[] SystemMemory = ["Physical Memory Used", "Physical Memory Available"];

    private static readonly string[] VideoMemory = ["GPU D3D Memory Dedicated", "GPU Memory Allocated", "GPU Memory Available", "GPU Memory Usage"];

    /// <summary>Capacité dans l'unité du relevé, ou <c>null</c> si le relevé n'est pas une quantité de mémoire connue.</summary>
    /// <param name="snapshot">Capteurs.</param>
    /// <param name="reading">Relevé affiché.</param>
    /// <param name="videoMemory">Mémoire d'une carte graphique, en Mo, d'après son nom dans HWiNFO (qui ne la donne pas).</param>
    public static double? For(SensorSnapshot snapshot, SensorReading reading, Func<string, double?>? videoMemory = null)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(reading);
        if (reading.Unit is not ("MB" or "GB"))
        {
            return null;
        }

        if (reading.Category == SensorCategory.Memory && Matches(reading, SystemMemory))
        {
            // HWiNFO ne donne pas la mémoire totale : c'est la mémoire utilisée plus la mémoire disponible.
            var used = SensorPresets.Find(snapshot, SensorPreset.RamUsed);
            var available = SensorPresets.Find(snapshot, SensorPreset.RamAvailable);
            return used is not null && available is not null && used.Unit == reading.Unit && available.Unit == reading.Unit
                ? Positive(used.Value + available.Value)
                : null;
        }

        if (reading.Category == SensorCategory.Gpu && Matches(reading, VideoMemory)
            && reading.DeviceIndex >= 0 && reading.DeviceIndex < snapshot.Devices.Count
            && videoMemory?.Invoke(snapshot.Devices[reading.DeviceIndex].OriginalName) is { } megabytes)
        {
            return Positive(reading.Unit == "GB" ? megabytes / 1024 : megabytes);
        }

        return null;
    }

    private static bool Matches(SensorReading reading, string[] labels) => labels.Contains(reading.OriginalLabel, StringComparer.OrdinalIgnoreCase);

    private static double? Positive(double value) => double.IsFinite(value) && value > 0 ? value : null;
}
