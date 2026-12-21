using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.Core.Sensors;

/// <summary>
/// Valeurs inventées, pour voir les courbes, barres et jauges bouger sans avoir à lancer un jeu. Chaque capteur suit un
/// relief lent, avec de petites variations à chaque étape et des pics isolés, dans un intervalle plausible pour son unité.
/// </summary>
/// <remarks>
/// La valeur ne dépend que du capteur et du numéro de l'étape : la courbe des étapes passées se recalcule donc sans
/// historique, et les vraies mesures ne sont jamais mélangées aux valeurs inventées.
/// </remarks>
public static class SensorSimulator
{
    /// <summary>Copie des capteurs avec des valeurs inventées pour l'étape donnée.</summary>
    /// <param name="snapshot">Capteurs réels (noms, unités, structure).</param>
    /// <param name="step">Numéro de l'étape ; il augmente d'un à chaque mise à jour.</param>
    /// <param name="capacity">Capacité d'une mémoire (voir <see cref="MemoryCapacity"/>).</param>
    public static SensorSnapshot Next(SensorSnapshot snapshot, long step, Func<SensorSnapshot, SensorReading, double?> capacity)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(capacity);
        var readings = snapshot.Readings.Select(r => r with { Value = Value(r, capacity(snapshot, r), step) }).ToArray();
        return new SensorSnapshot(snapshot.Devices, readings, snapshot.LayoutVersion, snapshot.Source);
    }

    /// <summary>Valeur inventée d'un capteur à une étape.</summary>
    public static double Value(SensorReading reading, double? capacity, long step)
    {
        ArgumentNullException.ThrowIfNull(reading);
        var level = Level(Seed(reading), step);
        if (reading.Unit == "Yes/No")
        {
            return level > 0.5 ? 1 : 0;
        }

        var (minimum, maximum) = Range(reading, capacity);
        return minimum + (level * (maximum - minimum));
    }

    /// <summary>Valeurs des <paramref name="count"/> dernières étapes, de la plus ancienne à l'étape actuelle.</summary>
    public static double[] Series(SensorReading reading, double? capacity, long step, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        var values = new double[count];
        for (var i = 0; i < count; i++)
        {
            values[i] = Value(reading, capacity, step - (count - 1 - i));
        }

        return values;
    }

    private static (double Minimum, double Maximum) Range(SensorReading reading, double? capacity)
    {
        var highest = Math.Max(Math.Abs(Finite(reading.Maximum)), Math.Abs(Finite(reading.Average)));
        return reading.Unit switch
        {
            "%" => (0, 100),
            "°C" => (30, 95),
            "°F" => (86, 203),
            "FPS" => (30, 165),
            "ms" => (6, 33),
            "V" => highest > 0 ? (highest * 0.8, highest) : (0.7, 1.3),
            "MHz" => (highest * 0.15, highest > 0 ? highest : 3000),
            "RPM" => (highest * 0.3, highest > 0 ? highest : 1500),
            _ => (0, capacity ?? (highest > 0 ? highest : 100)),
        };
    }

    private static double Finite(double value) => double.IsFinite(value) ? value : 0;

    /// <summary>La mémoire vive en pourcentage et en quantité varie ensemble, comme en vrai.</summary>
    private static uint Seed(SensorReading reading) => reading is { Category: SensorCategory.Memory, Unit: "%" or "MB" or "GB" }
        ? 1
        : Mix(reading.Key.SensorId, Mix(reading.Key.SensorInstance, reading.Key.ReadingId));

    /// <summary>
    /// Niveau entre 0 et 1 : une ondulation lente contrastée pour parcourir toute l'échelle, et par-dessus, comme un vrai
    /// capteur, une petite variation à chaque étape et de temps en temps un pic.
    /// </summary>
    private static double Level(uint seed, long step)
    {
        var slow = (0.7 * Noise(seed, step, 34)) + (0.3 * Noise(seed + 1, step, 9));
        var level = ((slow - 0.5) * 1.6) + 0.5;
        var jitter = (Noise(seed + 2, step, 1) - 0.5) * 0.12;
        var chance = Noise(seed + 3, step, 1);
        var peak = chance > 0.93 ? (0.15 + (0.2 * Noise(seed + 4, step, 1))) * (level > 0.6 ? -1 : 1) : 0;
        return Math.Clamp(level + jitter + peak, 0, 1);
    }

    /// <summary>Bruit régulier : une valeur au hasard (mais toujours la même) toutes les <paramref name="period"/> étapes, reliées en douceur.</summary>
    private static double Noise(uint seed, long step, int period)
    {
        var cell = Math.DivRem(step, period, out var offset);
        if (offset < 0)
        {
            cell--;
            offset += period;
        }

        var t = (double)offset / period;
        t = t * t * (3 - (2 * t));
        return (At(cell) * (1 - t)) + (At(cell + 1) * t);

        double At(long index) => Mix(seed, unchecked((uint)index)) / (double)uint.MaxValue;
    }

    private static uint Mix(uint a, uint b)
    {
        unchecked
        {
            var hash = (a * 0x9E3779B1u) ^ (b * 0x85EBCA77u);
            hash = (hash ^ (hash >> 15)) * 0x2C1B3C6Du;
            hash = (hash ^ (hash >> 12)) * 0x297A2D39u;
            return hash ^ (hash >> 15);
        }
    }
}
