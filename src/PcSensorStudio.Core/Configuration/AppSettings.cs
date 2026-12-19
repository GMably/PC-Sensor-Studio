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

    /// <summary>Thème visuel.</summary>
    public AppTheme Theme { get; init; } = AppTheme.Dark;

    /// <summary>Intervalle de lecture des capteurs, en millisecondes.</summary>
    public int RefreshIntervalMs { get; init; } = DefaultRefreshIntervalMs;

    /// <summary>Tous les widgets sont masqués temporairement.</summary>
    public bool WidgetsHidden { get; init; }

    /// <summary>Le message « l'application continue en arrière-plan » a déjà été montré.</summary>
    public bool BackgroundHintShown { get; init; }

    /// <summary>
    /// Notification Windows quand HWiNFO coupe le partage de ses données (limite de 12 heures de la version gratuite)
    /// et quand les données reviennent.
    /// </summary>
    public bool NotifySharingChanges { get; init; } = true;

    /// <summary>Fichier du dernier profil appliqué ou enregistré (nom du fichier dans le dossier des profils).</summary>
    public string? ActiveProfile { get; init; }

    /// <summary>Ramène chaque valeur dans un intervalle valide (fichier modifié à la main, ancienne version…).</summary>
    public AppSettings Normalize() => this with
    {
        Theme = Enum.IsDefined(Theme) ? Theme : AppTheme.Dark,
        RefreshIntervalMs = Math.Clamp(RefreshIntervalMs, MinRefreshIntervalMs, MaxRefreshIntervalMs),
    };
}
