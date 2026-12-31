namespace PcSensorStudio.Core.Configuration;

/// <summary>Thème visuel de l'application.</summary>
public enum AppTheme
{
    Dark,
    Light,
}

/// <summary>
/// Paramètres généraux de l'application. Les widgets et les profils sont enregistrés à part.
/// </summary>
public sealed record AppSettings
{
    public const int DefaultRefreshIntervalMs = 1000;
    public const int MinRefreshIntervalMs = 250;
    public const int MaxRefreshIntervalMs = 5000;

    /// <summary>Nombre maximal de thèmes personnalisés.</summary>
    public const int MaxCustomThemes = 50;

    /// <summary>Nombre maximal de polices ajoutées.</summary>
    public const int MaxAddedFonts = 1000;

    /// <summary>Langue de l'application (« en », « de »…). Vide : celle de Windows.</summary>
    public string? Language { get; init; }

    /// <summary>Langue des noms donnés par l'application aux widgets enregistrés. Vide : français (versions 1.0).</summary>
    public string? WidgetsLanguage { get; init; }

    /// <summary>Thème visuel.</summary>
    public AppTheme Theme { get; init; } = AppTheme.Dark;

    /// <summary>Thèmes créés par l'utilisateur.</summary>
    public IReadOnlyList<CustomTheme> CustomThemes { get; init; } = [];

    /// <summary>Thème personnalisé utilisé. Vide : le thème intégré <see cref="Theme"/>.</summary>
    public Guid? ActiveCustomTheme { get; init; }

    /// <summary>Police de l'application, et des widgets qui n'en ont pas choisi une autre. Vide : celle de Windows 11.</summary>
    public string? AppFont { get; init; }

    /// <summary>Polices ajoutées par l'utilisateur à celles proposées d'office.</summary>
    public IReadOnlyList<AddedFont> AddedFonts { get; init; } = [];

    /// <summary>Intervalle de lecture des capteurs, en millisecondes.</summary>
    public int RefreshIntervalMs { get; init; } = DefaultRefreshIntervalMs;

    /// <summary>Ajoute les capteurs de HWiNFO à ceux que l'application lit elle-même.</summary>
    public bool UseHwinfo { get; init; }

    /// <summary>Lit aussi, par le service facultatif et le pilote PawnIO, le processeur, la carte mère et les ventilateurs.</summary>
    public bool UseDriver { get; init; }

    /// <summary>Tous les widgets sont masqués temporairement.</summary>
    public bool WidgetsHidden { get; init; }

    /// <summary>Le message « l'application continue en arrière-plan » a déjà été montré.</summary>
    public bool BackgroundHintShown { get; init; }

    /// <summary>Fichier du dernier profil appliqué ou enregistré (nom du fichier dans le dossier des profils).</summary>
    public string? ActiveProfile { get; init; }

    /// <summary>Ramène chaque valeur dans un intervalle valide (fichier modifié à la main, ancienne version…).</summary>
    public AppSettings Normalize()
    {
        IReadOnlyList<CustomTheme> themes = CustomThemes is { Count: > 0 }
            ? [.. CustomThemes.Where(t => t is not null).Select(t => t.Normalize()).DistinctBy(t => t.Id).Take(MaxCustomThemes)]
            : [];
        var active = themes.FirstOrDefault(t => t.Id == ActiveCustomTheme);
        return this with
        {
            Language = L.IsKnown(Language) ? Language : null,
            WidgetsLanguage = L.IsKnown(WidgetsLanguage) ? WidgetsLanguage : null,
            Theme = active?.Base ?? (Enum.IsDefined(Theme) ? Theme : AppTheme.Dark),
            CustomThemes = themes,
            ActiveCustomTheme = active?.Id,
            AppFont = string.IsNullOrWhiteSpace(AppFont) ? null : AppFont,
            AddedFonts = AddedFonts is { Count: > 0 }
                ? [.. AddedFonts.Where(f => f is { IsValid: true }).DistinctBy(f => f.Name, StringComparer.OrdinalIgnoreCase).Take(MaxAddedFonts)]
                : [],
            RefreshIntervalMs = Math.Clamp(RefreshIntervalMs, MinRefreshIntervalMs, MaxRefreshIntervalMs),
        };
    }

    /// <summary>Thème personnalisé utilisé, ou <c>null</c> si c'est un thème intégré.</summary>
    public CustomTheme? FindActiveCustomTheme() => CustomThemes.FirstOrDefault(t => t.Id == ActiveCustomTheme);

    /// <summary>Utilise un thème intégré.</summary>
    public AppSettings WithTheme(AppTheme theme) => this with { Theme = theme, ActiveCustomTheme = null };

    /// <summary>Utilise un thème personnalisé : l'ajoute, ou remplace celui qui a le même identifiant.</summary>
    public AppSettings WithTheme(CustomTheme theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        var themes = CustomThemes.ToList();
        var index = themes.FindIndex(t => t.Id == theme.Id);
        if (index >= 0)
        {
            themes[index] = theme;
        }
        else
        {
            themes.Add(theme);
        }

        return this with { CustomThemes = themes, ActiveCustomTheme = theme.Id, Theme = theme.Base };
    }
}
