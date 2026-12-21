namespace PcSensorStudio.Storage;

/// <summary>
/// Emplacements des fichiers de l'application.
/// </summary>
/// <remarks>
/// La version de développement (compilation Debug, « Mode live ») a son propre nom, donc ses propres fichiers :
/// elle tourne à côté de la version installée sans jamais toucher à ses réglages ni à ses widgets.
/// </remarks>
public static class AppPaths
{
#if DEBUG
    /// <summary>
    /// Nom de cette version de l'application (fenêtre, dossiers, démarrage avec Windows). Les tests d'interface
    /// (tools/Invoke-HiddenTest.ps1) ont le leur, pour tourner à côté de la version Dev sans toucher à ses réglages.
    /// </summary>
    public static readonly string AppName =
        Environment.GetEnvironmentVariable("PCSENSORSTUDIO_TEST") == "1" ? "PC Sensor Studio Test" : "PC Sensor Studio Dev";
#else
    /// <summary>Nom de cette version de l'application (fenêtre, dossiers, démarrage avec Windows).</summary>
    public const string AppName = "PC Sensor Studio";
#endif

    private static readonly string FolderName = AppName;

    /// <summary>Paramètres et profils (suivent le compte utilisateur) : <c>%APPDATA%\PC Sensor Studio</c>.</summary>
    public static string ConfigurationDirectory { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), FolderName);

    /// <summary>Journaux (propres à la machine) : <c>%LOCALAPPDATA%\PC Sensor Studio\logs</c>.</summary>
    public static string LogDirectory { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), FolderName, "logs");

    /// <summary>Fichier des paramètres généraux.</summary>
    public static string SettingsFile { get; } = Path.Combine(ConfigurationDirectory, "settings.json");

    /// <summary>Fichier des widgets.</summary>
    public static string WidgetsFile { get; } = Path.Combine(ConfigurationDirectory, "widgets.json");

    /// <summary>Fichiers des polices ajoutées (un sous-dossier par police).</summary>
    public static string FontsDirectory { get; } = Path.Combine(ConfigurationDirectory, "fonts");

    /// <summary>Dossier des profils (un fichier JSON par profil).</summary>
    public static string ProfilesDirectory { get; } = Path.Combine(ConfigurationDirectory, "profiles");
}
