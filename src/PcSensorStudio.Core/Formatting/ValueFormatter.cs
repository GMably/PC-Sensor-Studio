using System.Globalization;

namespace PcSensorStudio.Core.Formatting;

/// <summary>
/// Met en forme les valeurs des capteurs selon leur unité (nombre de décimales, cas particuliers).
/// </summary>
public static class ValueFormatter
{
    /// <summary>Texte affiché quand une valeur n'est pas disponible.</summary>
    public const string Unavailable = "—";

    private const string YesNoUnit = "Yes/No";

    /// <summary>Nombre de décimales adapté à l'unité, ou <c>null</c> si l'unité n'est pas connue.</summary>
    public static int? DecimalsForUnit(string unit) => unit switch
    {
        "°C" or "°F" => 1,
        "%" => 1,
        "V" => 3,
        "A" => 2,
        "W" => 1,
        "MHz" => 0,
        "GHz" => 2,
        "RPM" => 0,
        "MB" or "KB" => 0,
        "GB" or "TB" => 1,
        "MB/s" or "KB/s" or "GB/s" => 1,
        "FPS" => 0,
        "ms" => 1,
        "x" => 1,
        "T" => 0,
        _ => null,
    };

    /// <summary>Met en forme une valeur selon son unité. L'unité n'est pas incluse dans le résultat.</summary>
    public static string FormatValue(double value, string unit, CultureInfo? culture = null)
    {
        ArgumentNullException.ThrowIfNull(unit);
        culture ??= CultureInfo.CurrentCulture;

        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            return Unavailable;
        }

        if (unit == YesNoUnit)
        {
            return value != 0 ? L.T("Oui") : L.T("Non");
        }

        var decimals = DecimalsForUnit(unit) ?? DefaultDecimals(value);
        var rounded = Math.Round(value, decimals, MidpointRounding.AwayFromZero);

        // Évite l'affichage « -0,0 ».
        if (rounded == 0)
        {
            rounded = 0;
        }

        return rounded.ToString("N" + decimals.ToString(CultureInfo.InvariantCulture), culture);
    }

    /// <summary>
    /// Convertit vers une unité plus lisible pour les widgets : 1 450 KB/s → 1,4 MB/s, 18 468 MB → 18,0 GB.
    /// La liste des capteurs garde les unités d'origine de HWiNFO.
    /// </summary>
    public static (double Value, string Unit) Humanize(double value, string unit)
    {
        ArgumentNullException.ThrowIfNull(unit);
        if (!double.IsFinite(value))
        {
            return (value, unit);
        }

        return unit switch
        {
            "KB/s" when Math.Abs(value) >= 1000 => Humanize(value / 1024, "MB/s"),
            "MB/s" when Math.Abs(value) >= 1000 => (value / 1024, "GB/s"),
            "MB" when Math.Abs(value) >= 1024 => Humanize(value / 1024, "GB"),
            "GB" when Math.Abs(value) >= 1024 => (value / 1024, "TB"),
            _ => (value, unit),
        };
    }

    /// <summary>Unité à afficher à côté de la valeur (vide pour les relevés Oui/Non).</summary>
    public static string FormatUnit(string unit)
    {
        ArgumentNullException.ThrowIfNull(unit);
        return unit == YesNoUnit ? string.Empty : unit;
    }

    private static int DefaultDecimals(double value)
    {
        var magnitude = Math.Abs(value);
        return magnitude >= 100 ? 0 : magnitude >= 10 ? 1 : 2;
    }
}
