namespace PcSensorStudio.Core.Widgets;

/// <summary>
/// Échelle verticale d'une courbe, choisie selon l'unité et les valeurs visibles.
/// </summary>
public static class GraphScale
{
    /// <summary>
    /// Bornes de la courbe. Pourcentages : 0 à 100. Grandeurs qui ne descendent jamais vers zéro (températures,
    /// fréquences, tensions, vitesses de rotation) : échelle resserrée autour des valeurs visibles, pour que les
    /// variations restent lisibles. Autres grandeurs (puissance, débit, mémoire) : de 0 à un maximum arrondi.
    /// </summary>
    public static (double Minimum, double Maximum) For(string unit, double visibleMinimum, double visibleMaximum)
    {
        if (unit == "%")
        {
            return (0, Math.Max(100, GaugeRange.NiceCeiling(visibleMaximum)));
        }

        if (unit == "Yes/No")
        {
            return (0, 1);
        }

        if (!double.IsFinite(visibleMinimum) || !double.IsFinite(visibleMaximum))
        {
            return (0, 1);
        }

        if (unit is "°C" or "°F" or "MHz" or "V" or "RPM" or "x")
        {
            var spread = Math.Max(visibleMaximum - visibleMinimum, Math.Max(Math.Abs(visibleMaximum) * 0.1, 1e-3));
            var step = NiceStep(spread / 2);
            var minimum = Math.Floor((visibleMinimum - (spread * 0.1)) / step) * step;
            var maximum = Math.Ceiling((visibleMaximum + (spread * 0.1)) / step) * step;
            if (visibleMinimum >= 0)
            {
                minimum = Math.Max(0, minimum);
            }

            return (minimum, maximum > minimum ? maximum : minimum + step);
        }

        var low = Math.Min(0, visibleMinimum);
        var high = GaugeRange.NiceCeiling(Math.Max(visibleMaximum, low + 1e-6));
        return (low < 0 ? -GaugeRange.NiceCeiling(-low) : 0, high);
    }

    /// <summary>Pas arrondi (1, 2, 2,5 ou 5 multiplié par une puissance de dix) proche de <paramref name="value"/>.</summary>
    public static double NiceStep(double value)
    {
        if (!double.IsFinite(value) || value <= 0)
        {
            return 1;
        }

        var magnitude = Math.Pow(10, Math.Floor(Math.Log10(value)));
        var normalized = value / magnitude;
        var step = normalized <= 1 ? 1 : normalized <= 2 ? 2 : normalized <= 2.5 ? 2.5 : normalized <= 5 ? 5 : 10;
        return step * magnitude;
    }
}
