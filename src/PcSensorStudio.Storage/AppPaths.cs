namespace PcSensorStudio.Storage;

/// <summary>
/// Emplacements des fichiers de l'application.
/// </summary>
public static class AppPaths
{
    private const string FolderName = "PC Sensor Studio";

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

    /// <summary>Dossier des profils (un fichier JSON par profil).</summary>
    public static string ProfilesDirectory { get; } = Path.Combine(ConfigurationDirectory, "profiles");
}
