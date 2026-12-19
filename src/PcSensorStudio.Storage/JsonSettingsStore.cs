using PcSensorStudio.Core.Configuration;

namespace PcSensorStudio.Storage;

/// <summary>
/// Enregistre les paramètres généraux dans un fichier JSON lisible (voir <see cref="JsonFile"/>).
/// </summary>
public sealed class JsonSettingsStore
{
    /// <summary>Version du format du fichier, pour les migrations futures.</summary>
    public const int CurrentSchemaVersion = 1;

    public JsonSettingsStore(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        FilePath = filePath;
    }

    /// <summary>Chemin du fichier de paramètres.</summary>
    public string FilePath { get; }

    /// <summary>Message décrivant le dernier problème de lecture, s'il y en a eu un.</summary>
    public string? LastLoadProblem { get; private set; }

    /// <summary>Charge les paramètres, ou les valeurs par défaut si le fichier est absent ou illisible.</summary>
    public AppSettings Load()
    {
        var document = JsonFile.Load<SettingsDocument>(FilePath, out var problem);
        LastLoadProblem = problem;
        return (document?.Settings ?? new AppSettings()).Normalize();
    }

    /// <summary>Enregistre les paramètres.</summary>
    public void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        JsonFile.Save(FilePath, new SettingsDocument { SchemaVersion = CurrentSchemaVersion, Settings = settings.Normalize() });
    }

    private sealed class SettingsDocument
    {
        public int SchemaVersion { get; set; }

        public AppSettings? Settings { get; set; }
    }
}
