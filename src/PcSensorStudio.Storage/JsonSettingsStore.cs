using System.Text.Json;
using System.Text.Json.Serialization;
using PcSensorStudio.Core.Configuration;

namespace PcSensorStudio.Storage;

/// <summary>
/// Enregistre les paramètres généraux dans un fichier JSON lisible.
/// </summary>
/// <remarks>
/// <para>L'écriture passe par un fichier temporaire puis un remplacement : une coupure en pleine écriture
/// ne laisse jamais un fichier à moitié écrit.</para>
/// <para>Un fichier illisible n'empêche pas le démarrage : il est mis de côté (<c>.corrompu-…</c>)
/// et les paramètres par défaut sont utilisés.</para>
/// </remarks>
public sealed class JsonSettingsStore
{
    /// <summary>Version du format du fichier, pour les migrations futures.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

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
        LastLoadProblem = null;

        if (!File.Exists(FilePath))
        {
            return new AppSettings();
        }

        try
        {
            using var stream = File.OpenRead(FilePath);
            var document = JsonSerializer.Deserialize<SettingsDocument>(stream, Options);
            return (document?.Settings ?? new AppSettings()).Normalize();
        }
        catch (JsonException ex)
        {
            LastLoadProblem = $"Fichier de paramètres illisible, valeurs par défaut utilisées : {ex.Message}";
            SetAsideCorruptFile();
            return new AppSettings();
        }
        catch (IOException ex)
        {
            LastLoadProblem = $"Lecture des paramètres impossible : {ex.Message}";
            return new AppSettings();
        }
        catch (UnauthorizedAccessException ex)
        {
            LastLoadProblem = $"Lecture des paramètres refusée : {ex.Message}";
            return new AppSettings();
        }
    }

    /// <summary>Enregistre les paramètres.</summary>
    public void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var directory = Path.GetDirectoryName(Path.GetFullPath(FilePath));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var document = new SettingsDocument { SchemaVersion = CurrentSchemaVersion, Settings = settings.Normalize() };
        var temporary = FilePath + ".tmp";

        using (var stream = File.Create(temporary))
        {
            JsonSerializer.Serialize(stream, document, Options);
        }

        File.Move(temporary, FilePath, overwrite: true);
    }

    private void SetAsideCorruptFile()
    {
        try
        {
            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
            File.Move(FilePath, $"{FilePath}.corrompu-{stamp}", overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Si le fichier ne peut pas être déplacé, il sera simplement remplacé au prochain enregistrement.
        }
    }

    private sealed class SettingsDocument
    {
        public int SchemaVersion { get; set; }

        public AppSettings? Settings { get; set; }
    }
}
