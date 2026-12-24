using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.Core.Configuration;

/// <summary>
/// Thème créé par l'utilisateur : quelques couleurs « #RRVVBB » dont toutes les autres sont déduites
/// (texte secondaire, bordures, survol…).
/// </summary>
public sealed record CustomTheme
{
    public static string DefaultName => L.T("Mon thème");

    /// <summary>Contraste minimal conseillé entre le texte et son fond (recommandation WCAG AA).</summary>
    public const double MinContrast = 4.5;

    public Guid Id { get; init; } = Guid.NewGuid();

    public string Name { get; init; } = DefaultName;

    /// <summary>Fond de la fenêtre. Décide aussi si le thème est traité comme clair ou sombre.</summary>
    public string Background { get; init; } = "#0B1120";

    /// <summary>Panneaux et menus.</summary>
    public string Panel { get; init; } = "#141C2E";

    public string Text { get; init; } = "#EEF2FA";

    /// <summary>Boutons, sélection et interrupteurs.</summary>
    public string Button { get; init; } = "#6B97FF";

    /// <summary>Détails mis en valeur.</summary>
    public string Accent { get; init; } = "#4FD1E8";

    /// <summary>Fond des widgets qui suivent le thème de l'application.</summary>
    public string WidgetBackground { get; init; } = "#0F1625";

    /// <summary>Thème intégré qui sert de base (cadre de fenêtre, avertissements).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public AppTheme Base => ColorMath.Luminance(Background) > 0.179 ? AppTheme.Light : AppTheme.Dark;

    /// <summary>Contraste le plus faible entre le texte et les fonds sur lesquels il s'affiche.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public double TextContrast => ContrastOf(Text);

    /// <summary>Couleurs de départ d'un nouveau thème, proches d'un thème intégré.</summary>
    public static CustomTheme From(AppTheme theme) => theme == AppTheme.Light
        ? new CustomTheme
        {
            Background = "#EEF0F3",
            Panel = "#FFFFFF",
            Text = "#161B26",
            Button = "#3B6EF0",
            Accent = "#0B93AD",
            WidgetBackground = "#F5F5F2",
        }
        : new CustomTheme();

    /// <summary>Même thème avec un texte presque noir ou blanc, selon ce qui se lit le mieux.</summary>
    public CustomTheme WithReadableText() =>
        this with { Text = ContrastOf("#FFFFFF") >= ContrastOf("#101010") ? "#FFFFFF" : "#101010" };

    public CustomTheme Normalize()
    {
        var fallback = new CustomTheme();
        return this with
        {
            Id = Id == Guid.Empty ? Guid.NewGuid() : Id,
            Name = WidgetDefinition.CleanText(Name) ?? DefaultName,
            Background = Valid(Background, fallback.Background),
            Panel = Valid(Panel, fallback.Panel),
            Text = Valid(Text, fallback.Text),
            Button = Valid(Button, fallback.Button),
            Accent = Valid(Accent, fallback.Accent),
            WidgetBackground = Valid(WidgetBackground, fallback.WidgetBackground),
        };
    }

    private static string Valid(string? color, string fallback) => ColorMath.TryParseHex(color, out var valid) ? valid : fallback;

    private double ContrastOf(string text) => Math.Min(
        ColorMath.Contrast(text, Background),
        Math.Min(ColorMath.Contrast(text, Panel), ColorMath.Contrast(text, WidgetBackground)));
}
