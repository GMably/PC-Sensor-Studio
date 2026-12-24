namespace PcSensorStudio.Core.Widgets;

/// <summary>Côté d'un élément de panneau qui reste fixe quand son texte change de longueur.</summary>
public enum PanelAlignment
{
    Left,
    Center,
    Right,
}

/// <summary>Couleur d'un élément de panneau, prise dans le thème appliqué.</summary>
public enum PanelTone
{
    /// <summary>Couleur du texte principal.</summary>
    Primary,

    /// <summary>Texte secondaire, plus discret.</summary>
    Secondary,

    /// <summary>Texte le plus discret.</summary>
    Tertiary,

    /// <summary>Couleur d'accent du widget ou, à défaut, du thème.</summary>
    Accent,
}

/// <summary>Majuscules d'une date ou d'une heure.</summary>
public enum PanelTextCase
{
    /// <summary>Comme Windows l'écrit (« lundi »).</summary>
    Normal,

    /// <summary>Une majuscule à chaque mot (« Lundi »).</summary>
    Capitalized,

    /// <summary>Tout en majuscules (« LUNDI »).</summary>
    Upper,
}

/// <summary>
/// Place et présentation d'un élément dans un panneau. Les distances sont en pixels du panneau à 100 %.
/// </summary>
public sealed record PanelElement
{
    public const double MinFontSize = 6;
    public const double MaxFontSize = 120;
    public const double MinLength = 2;
    public const double MaxThickness = 8;
    public const int MaxDecimals = 3;
    public const double DefaultFillOpacity = 0.85;

    /// <summary>Longueur maximale d'un texte ajouté avant ou après la valeur, ou d'un format de date.</summary>
    public const int MaxAffixLength = 40;

    /// <summary>
    /// Position horizontale du point d'ancrage : bord gauche, centre ou bord droit de l'élément selon
    /// <see cref="Alignment"/>.
    /// </summary>
    public double X { get; init; }

    /// <summary>Position du haut de l'élément.</summary>
    public double Y { get; init; }

    /// <summary>Largeur d'une courbe ou d'une barre (un texte prend la place qu'il lui faut).</summary>
    public double Width { get; init; } = 204;

    /// <summary>Hauteur d'une courbe ou d'une barre.</summary>
    public double Height { get; init; } = 36;

    public PanelAlignment Alignment { get; init; }

    public double FontSize { get; init; } = 13;

    public bool Bold { get; init; }

    /// <summary>Police de l'élément. Vide : celle du widget.</summary>
    public string? FontFamily { get; init; }

    public PanelTone Tone { get; init; }

    /// <summary>Couleur libre « #RRVVBB ». Vide : couleur du thème (<see cref="Tone"/>).</summary>
    public string? Color { get; init; }

    /// <summary>Texte affiché avant la valeur, espaces compris (« CPU: »).</summary>
    public string? Prefix { get; init; }

    /// <summary>Texte affiché après la valeur et son unité, espaces compris (« / »).</summary>
    public string? Suffix { get; init; }

    public bool ShowUnit { get; init; } = true;

    /// <summary>Garder l'unité du capteur (18 007 MB) au lieu de la plus lisible (17,6 GB).</summary>
    public bool KeepUnit { get; init; }

    /// <summary>Nombre de décimales. Vide : selon l'unité.</summary>
    public int? Decimals { get; init; }

    /// <summary>Format de l'heure ou de la date (« HH:mm », « dddd »).</summary>
    public string? Format { get; init; }

    public PanelTextCase TextCase { get; init; } = PanelTextCase.Capitalized;

    /// <summary>Courbe arrondie, sans angles.</summary>
    public bool Smooth { get; init; } = true;

    /// <summary>Dégradé sous la courbe.</summary>
    public bool Fill { get; init; } = true;

    /// <summary>Opacité du dégradé au plus haut point de la courbe (il s'efface jusqu'en bas).</summary>
    public double FillOpacity { get; init; } = DefaultFillOpacity;

    /// <summary>Valeur en bas de la courbe, dans l'unité du capteur. Vide : automatique.</summary>
    public double? ScaleMinimum { get; init; }

    /// <summary>Valeur en haut de la courbe, dans l'unité du capteur. Vide : automatique.</summary>
    public double? ScaleMaximum { get; init; }

    /// <summary>Épaisseur du trait de la courbe.</summary>
    public double Thickness { get; init; } = 1.5;

    public PanelElement Normalize() => this with
    {
        X = Clamp(X, -PanelLayout.MaxWidth, PanelLayout.MaxWidth, 0),
        Y = Clamp(Y, -PanelLayout.MaxHeight, PanelLayout.MaxHeight, 0),
        Width = Clamp(Width, MinLength, PanelLayout.MaxWidth, 204),
        Height = Clamp(Height, MinLength, PanelLayout.MaxHeight, 36),
        Alignment = Enum.IsDefined(Alignment) ? Alignment : PanelAlignment.Left,
        FontSize = Clamp(FontSize, MinFontSize, MaxFontSize, 13),
        FontFamily = WidgetDefinition.CleanText(FontFamily),
        Tone = Enum.IsDefined(Tone) ? Tone : PanelTone.Primary,
        Color = WidgetAppearance.IsColor(Color) ? Color!.ToUpperInvariant() : null,
        Prefix = CleanAffix(Prefix),
        Suffix = CleanAffix(Suffix),
        Decimals = Decimals is { } decimals ? Math.Clamp(decimals, 0, MaxDecimals) : null,
        Format = CleanAffix(Format),
        TextCase = Enum.IsDefined(TextCase) ? TextCase : PanelTextCase.Capitalized,
        FillOpacity = double.IsFinite(FillOpacity) ? Math.Clamp(Math.Round(FillOpacity, 2), 0, 1) : DefaultFillOpacity,
        ScaleMinimum = ScaleMinimum is { } low && double.IsFinite(low) ? low : null,
        ScaleMaximum = ScaleMaximum is { } high && double.IsFinite(high) ? high : null,
        Thickness = Clamp(Thickness, 0.5, MaxThickness, 1.5),
    };

    /// <summary>Texte sans caractères de contrôle ; les espaces sont gardés, ils séparent le texte de la valeur.</summary>
    private static string? CleanAffix(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        var cleaned = new string(text.Where(c => !char.IsControl(c)).Take(MaxAffixLength).ToArray());
        return cleaned.Length == 0 ? null : cleaned;
    }

    private static double Clamp(double value, double minimum, double maximum, double fallback) =>
        double.IsFinite(value) ? Math.Clamp(Math.Round(value, 1), minimum, maximum) : fallback;
}
