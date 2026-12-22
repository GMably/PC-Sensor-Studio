namespace PcSensorStudio.Core.Widgets;

/// <summary>
/// Échelle verticale d'une courbe, choisie selon l'unité et les valeurs visibles.
/// </summary>
public static class GraphScale
{
    /// <summary>Part des points hors d'une borne choisie à partir de laquelle cette borne n'est plus appliquée.</summary>
    private const double OutsideShare = 0.1;

    /// <summary>
    /// Bornes de la courbe. Pourcentages : 0 à 100. Grandeurs qui ne descendent jamais vers zéro (températures,
    /// fréquences, tensions, vitesses de rotation) : échelle resserrée autour des valeurs visibles, pour que les
    /// variations restent lisibles. Mémoire dont la capacité est connue : de 0 à cette capacité. Autres grandeurs
    /// (puissance, débit, images par seconde) : de 0 à un maximum arrondi.
    /// </summary>
    /// <param name="unit">Unité du relevé.</param>
    /// <param name="visibleMinimum">Plus petite valeur affichée.</param>
    /// <param name="visibleMaximum">Plus grande valeur affichée.</param>
    /// <param name="capacity">Mémoire totale (voir <see cref="MemoryCapacity"/>).</param>
    public static (double Minimum, double Maximum) For(string unit, double visibleMinimum, double visibleMaximum, double? capacity = null)
    {
        if (capacity is { } total && total > 0 && visibleMaximum <= total)
        {
            return (0, total);
        }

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

    /// <summary>
    /// Applique les bornes choisies par l'utilisateur ; une borne vide garde sa valeur automatique. Des bornes qui
    /// n'ont pas de sens ensemble (haut sous le bas) laissent toute l'échelle automatique.
    /// </summary>
    public static (double Minimum, double Maximum) Override((double Minimum, double Maximum) automatic, double? minimum, double? maximum)
    {
        var low = minimum ?? automatic.Minimum;
        var high = maximum ?? automatic.Maximum;
        return high > low ? (low, high) : automatic;
    }

    /// <summary>
    /// Même chose, sauf qu'une borne franchement dépassée par plus d'un point sur dix redevient automatique : la courbe
    /// resterait sinon écrasée contre le bord. Quelques pics isolés, eux, sont simplement coupés.
    /// </summary>
    public static (double Minimum, double Maximum) Override(
        (double Minimum, double Maximum) automatic, double? minimum, double? maximum, IReadOnlyCollection<double> visible)
    {
        ArgumentNullException.ThrowIfNull(visible);
        var (low, high) = Override(automatic, minimum, maximum);
        var margin = (high - low) * 0.05;
        var allowed = visible.Count * OutsideShare;
        return Override(
            automatic,
            visible.Count(v => v < low - margin) > allowed ? null : minimum,
            visible.Count(v => v > high + margin) > allowed ? null : maximum);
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
