using PcSensorStudio.Core.Sensors;

namespace PcSensorStudio.Core.Widgets;

/// <summary>
/// Crée les éléments de widget et retrouve les relevés qu'ils désignent.
/// </summary>
public static class WidgetItemFactory
{
    /// <summary>Élément de widget pour un relevé, avec les indices permettant de le retrouver plus tard.</summary>
    public static WidgetItem FromReading(SensorSnapshot snapshot, SensorReading reading, string? label = null)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(reading);

        var device = reading.DeviceIndex >= 0 && reading.DeviceIndex < snapshot.Devices.Count
            ? snapshot.Devices[reading.DeviceIndex]
            : null;

        return new WidgetItem
        {
            Kind = WidgetItemKind.Sensor,
            Sensor = reading.Key.ToString(),
            Label = label ?? reading.Label,
            DeviceHint = device?.OriginalName,
            LabelHint = reading.OriginalLabel,
        };
    }

    /// <summary>
    /// Retrouve le relevé désigné par un élément : par son identifiant, sinon par le nom du composant et le
    /// libellé d'origine mémorisés. Retourne <c>null</c> si le capteur n'existe plus.
    /// </summary>
    public static SensorReading? Resolve(SensorSnapshot snapshot, WidgetItem item)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(item);

        if (item.Kind != WidgetItemKind.Sensor)
        {
            return null;
        }

        if (ReadingKey.TryParse(item.Sensor, out var key) && snapshot.TryGetReading(key, out var reading))
        {
            return reading;
        }

        if (string.IsNullOrEmpty(item.LabelHint))
        {
            return null;
        }

        foreach (var candidate in snapshot.Readings)
        {
            if (!string.Equals(candidate.OriginalLabel, item.LabelHint, StringComparison.Ordinal))
            {
                continue;
            }

            var device = candidate.DeviceIndex >= 0 ? snapshot.Devices[candidate.DeviceIndex] : null;
            if (item.DeviceHint is null || string.Equals(device?.OriginalName, item.DeviceHint, StringComparison.Ordinal))
            {
                return candidate;
            }
        }

        return item.DeviceHint?.Contains(": ", StringComparison.Ordinal) == true ? ResolveFromHwinfo(snapshot, item.LabelHint, item.DeviceHint) : null;
    }

    /// <summary>
    /// Capteur d'un widget créé avec HWiNFO, qui nommait les composants autrement (« GPU [#0]: NVIDIA GeForce RTX 4070: ASUS… »).
    /// En cas de doute (deux cartes graphiques identiques, plusieurs cartes réseau), rien n'est choisi : le widget reste tel quel et
    /// affiche « — », jamais la valeur d'un autre composant.
    /// </summary>
    private static SensorReading? ResolveFromHwinfo(SensorSnapshot snapshot, string label, string device)
    {
        // Mêmes mesures, nommées autrement.
        var name = label switch
        {
            "GPU Utilization" => "GPU Core Load",
            "GPU Memory Controller Utilization" => "GPU Memory Controller Load",
            "GPU Hotspot Temperature" => "GPU Hot Spot Temperature",
            "GPU Core Voltage (VDDCR_GFX)" => "GPU Core Voltage",
            "Virtual Memory Committed" => "Virtual Memory Used",
            "Total DL" => "Data Downloaded",
            "Total UP" => "Data Uploaded",
            _ => label,
        };

        var candidates = snapshot.Readings
            .Where(r => r.OriginalLabel == name
                && (r.Category is SensorCategory.Cpu or SensorCategory.Memory or SensorCategory.Network
                    || device.Contains(snapshot.Devices[r.DeviceIndex].OriginalName, StringComparison.OrdinalIgnoreCase)))
            .Take(2)
            .ToList();
        return candidates.Count == 1 ? candidates[0] : null;
    }
}
