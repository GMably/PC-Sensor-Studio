using System.Globalization;
using PcSensorStudio.Core.Formatting;

namespace PcSensorStudio.Core.Widgets;

/// <summary>Textes affichés par les éléments d'un panneau.</summary>
public static class PanelText
{
    public const string DefaultClockFormat = "HH:mm";

    /// <summary>
    /// Valeur d'un capteur avec ses textes avant et après. <paramref name="value"/> vide : capteur indisponible, affiché « — ».
    /// </summary>
    public static string ForSensor(PanelElement element, double? value, string unit, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(unit);
        ArgumentNullException.ThrowIfNull(culture);

        var text = ValueFormatter.Unavailable;
        if (value is { } number && double.IsFinite(number))
        {
            var (shown, shownUnit) = element.KeepUnit ? (number, unit) : ValueFormatter.Humanize(number, unit);
            var unitText = ValueFormatter.FormatUnit(shownUnit);

            // Un relevé Oui/Non a une unité mais n'en affiche pas : les décimales n'y ont pas de sens.
            var isText = unitText.Length == 0 && shownUnit.Length > 0;
            text = element.Decimals is { } decimals && !isText
                ? Round(shown, decimals).ToString("N" + decimals.ToString(CultureInfo.InvariantCulture), culture)
                : ValueFormatter.FormatValue(shown, shownUnit, culture);

            if (element.ShowUnit && unitText.Length > 0)
            {
                text = $"{text} {unitText}";
            }
        }

        return element.Prefix + text + element.Suffix;
    }

    /// <summary>Heure ou date selon le format choisi. Un format incorrect est affiché tel quel, pour pouvoir le corriger.</summary>
    public static string ForClock(PanelElement element, DateTime now, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(culture);

        var format = string.IsNullOrWhiteSpace(element.Format) ? DefaultClockFormat : element.Format;
        string text;
        try
        {
            // Une lettre seule serait lue comme un format complet (« d » : 21/12/2026) et non comme le jour.
            text = now.ToString(format.Length == 1 ? "%" + format : format, culture);
        }
        catch (FormatException)
        {
            return format;
        }

        return element.TextCase switch
        {
            PanelTextCase.Capitalized => Capitalize(text, culture),
            PanelTextCase.Upper => text.ToUpper(culture),
            _ => text,
        };
    }

    /// <summary>Majuscule à chaque mot, sauf au « de » des dates espagnoles et portugaises (« 24 de Dezembro de 2026 »).</summary>
    private static string Capitalize(string text, CultureInfo culture) => string.Join(
        ' ',
        text.Split(' ').Select(word => word.Length == 0 || word == "de" ? word : word[..1].ToUpper(culture) + word[1..]));

    private static double Round(double value, int decimals)
    {
        var rounded = Math.Round(value, decimals, MidpointRounding.AwayFromZero);
        return rounded == 0 ? 0 : rounded;
    }
}
