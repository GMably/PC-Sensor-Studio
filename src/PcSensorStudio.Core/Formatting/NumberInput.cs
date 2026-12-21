using System.Globalization;
using System.Text.RegularExpressions;

namespace PcSensorStudio.Core.Formatting;

/// <summary>Lit un nombre écrit par l'utilisateur : « 14 », « 14,5 », « 14.5 px », « 85 % », « -2 560 ».</summary>
public static partial class NumberInput
{
    /// <summary>Lit le nombre au début du texte ; une unité peut le suivre. Faux si le texte ne commence pas par un nombre.</summary>
    public static bool TryParse(string? text, out double value)
    {
        value = 0;
        if (text is null || Pattern().Match(text) is not { Success: true } match)
        {
            return false;
        }

        // Les espaces (ordinaires ou insécables) séparent les milliers ; la virgule et le point sont tous deux acceptés.
        var digits = string.Concat(match.Groups["number"].Value.Where(c => !char.IsWhiteSpace(c))).Replace(',', '.').Replace('\u2212', '-');
        return double.TryParse(digits, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value);
    }

    /// <summary>Ajoute <paramref name="delta"/> au nombre du texte, en gardant l'unité. Le texte est rendu tel quel s'il ne contient pas de nombre.</summary>
    public static string Nudge(string text, double delta, CultureInfo? culture = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!TryParse(text, out var value))
        {
            return text;
        }

        var match = Pattern().Match(text);
        return string.Create(culture ?? CultureInfo.CurrentCulture, $"{value + delta:0.###}") + match.Groups["unit"].Value;
    }

    [GeneratedRegex(@"^\s*(?<number>[+\-\u2212]?\s*(\d[\d\s]*([.,]\d+)?|[.,]\d+))(?<unit>\s*[^\d\s.,]*\s*)$", RegexOptions.ExplicitCapture)]
    private static partial Regex Pattern();
}
