using PcSensorStudio.Core.Sensors;

namespace PcSensorStudio.Core.Widgets;

/// <summary>
/// Détermine l'échelle d'une jauge (minimum et maximum) quand l'utilisateur ne l'a pas fixée.
/// </summary>
public static class GaugeRange
{
    /// <summary>Échelle de la jauge pour ce relevé.</summary>
    public static (double Minimum, double Maximum) For(SensorReading reading, double? minimum = null, double? maximum = null)
    {
        ArgumentNullException.ThrowIfNull(reading);

        var min = minimum ?? 0;
        var max = maximum ?? reading.Unit switch
        {
            "%" => 100,
            "°C" => Math.Max(100, NiceCeiling(reading.Maximum)),
            "Yes/No" => 1,
            _ => NiceCeiling(Math.Max(reading.Maximum, reading.Value)),
        };

        return max > min ? (min, max) : (min, min + 1);
    }

    /// <summary>Position de la valeur dans l'échelle, entre 0 et 1.</summary>
    public static double Fraction(double value, double minimum, double maximum)
    {
        if (!double.IsFinite(value) || maximum <= minimum)
        {
            return 0;
        }

        return Math.Clamp((value - minimum) / (maximum - minimum), 0, 1);
    }

    /// <summary>Arrondit vers le haut à une valeur « ronde » (1, 2, 2,5 ou 5 × une puissance de 10).</summary>
    public static double NiceCeiling(double value)
    {
        if (!double.IsFinite(value) || value <= 0)
        {
            return 1;
        }

        var magnitude = Math.Pow(10, Math.Floor(Math.Log10(value)));
        foreach (var step in new[] { 1, 2, 2.5, 5, 10 })
        {
            if (value <= step * magnitude)
            {
                return step * magnitude;
            }
        }

        return 10 * magnitude;
    }
}
