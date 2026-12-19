using System.Globalization;

namespace PcSensorStudio.Core.Widgets;

/// <summary>Couleur en teinte (0 à 360°), saturation (0 à 1) et luminosité (0 à 1).</summary>
public readonly record struct Hsv(double Hue, double Saturation, double Value);

/// <summary>
/// Conversions de couleurs pour le sélecteur de couleur personnalisée : code « #RRVVBB » et teinte, saturation,
/// luminosité (le modèle du carré de couleur et de la barre des teintes).
/// </summary>
public static class ColorMath
{
    /// <summary>
    /// Lit un code couleur saisi à la main : « #4FD1E8 », « 4fd1e8 » ou la forme courte « #4DE » (chaque chiffre
    /// doublé). Les espaces autour sont ignorés. Retourne la forme normalisée « #RRVVBB » en majuscules.
    /// </summary>
    public static bool TryParseHex(string? text, out string color)
    {
        color = string.Empty;
        var value = text?.Trim().TrimStart('#') ?? string.Empty;
        if (value.Length == 3)
        {
            value = string.Concat(value.Select(c => new string(c, 2)));
        }

        if (value.Length != 6 || !int.TryParse(value, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out _))
        {
            return false;
        }

        color = "#" + value.ToUpperInvariant();
        return true;
    }

    /// <summary>Composantes rouge, vert, bleu d'un code « #RRVVBB » valide.</summary>
    public static (byte R, byte G, byte B) ToRgb(string color)
    {
        if (!TryParseHex(color, out var normalized))
        {
            throw new FormatException($"Code couleur invalide : « {color} ».");
        }

        var number = int.Parse(normalized.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
        return ((byte)(number >> 16), (byte)(number >> 8), (byte)number);
    }

    /// <summary>Code « #RRVVBB » de composantes rouge, vert, bleu.</summary>
    public static string ToHex(byte r, byte g, byte b) => string.Create(CultureInfo.InvariantCulture, $"#{r:X2}{g:X2}{b:X2}");

    /// <summary>Teinte, saturation et luminosité d'une couleur. Pour un gris, la teinte vaut 0.</summary>
    public static Hsv ToHsv(byte r, byte g, byte b)
    {
        double red = r / 255.0, green = g / 255.0, blue = b / 255.0;
        var max = Math.Max(red, Math.Max(green, blue));
        var min = Math.Min(red, Math.Min(green, blue));
        var delta = max - min;

        double hue = 0;
        if (delta > 0)
        {
            if (max == red)
            {
                hue = 60 * (((green - blue) / delta) % 6);
            }
            else if (max == green)
            {
                hue = 60 * (((blue - red) / delta) + 2);
            }
            else
            {
                hue = 60 * (((red - green) / delta) + 4);
            }
        }

        if (hue < 0)
        {
            hue += 360;
        }

        return new Hsv(hue, max == 0 ? 0 : delta / max, max);
    }

    /// <summary>Teinte, saturation et luminosité d'un code « #RRVVBB ».</summary>
    public static Hsv ToHsv(string color)
    {
        var (r, g, b) = ToRgb(color);
        return ToHsv(r, g, b);
    }

    /// <summary>Code « #RRVVBB » d'une teinte, saturation et luminosité (valeurs hors bornes ramenées dans les bornes).</summary>
    public static string ToHex(Hsv hsv)
    {
        var hue = double.IsFinite(hsv.Hue) ? ((hsv.Hue % 360) + 360) % 360 : 0;
        var saturation = double.IsFinite(hsv.Saturation) ? Math.Clamp(hsv.Saturation, 0, 1) : 0;
        var value = double.IsFinite(hsv.Value) ? Math.Clamp(hsv.Value, 0, 1) : 0;

        var chroma = value * saturation;
        var x = chroma * (1 - Math.Abs(((hue / 60) % 2) - 1));
        var m = value - chroma;
        var (red, green, blue) = (int)(hue / 60) switch
        {
            0 => (chroma, x, 0.0),
            1 => (x, chroma, 0.0),
            2 => (0.0, chroma, x),
            3 => (0.0, x, chroma),
            4 => (x, 0.0, chroma),
            _ => (chroma, 0.0, x),
        };

        static byte Channel(double v) => (byte)Math.Clamp(Math.Round(v * 255), 0, 255);
        return ToHex(Channel(red + m), Channel(green + m), Channel(blue + m));
    }
}
