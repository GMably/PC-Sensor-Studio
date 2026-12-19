using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PcSensorStudio.Storage;

/// <summary>
/// Lecture et écriture sûres de fichiers JSON lisibles.
/// </summary>
/// <remarks>
/// <para>L'écriture passe par un fichier temporaire puis un remplacement : une coupure en pleine écriture
/// ne laisse jamais un fichier à moitié écrit.</para>
/// <para>Un fichier illisible n'empêche pas le démarrage : il est mis de côté (<c>.corrompu-…</c>)
/// et l'appelant utilise ses valeurs par défaut.</para>
/// </remarks>
internal static class JsonFile
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>Lit le fichier. Retourne <c>null</c> s'il est absent ou illisible (le problème est décrit dans <paramref name="problem"/>).</summary>
    public static T? Load<T>(string path, out string? problem)
        where T : class
    {
        problem = null;
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            using var stream = File.OpenRead(path);
            return JsonSerializer.Deserialize<T>(stream, Options);
        }
        catch (JsonException ex)
        {
            problem = $"Fichier illisible, valeurs par défaut utilisées ({Path.GetFileName(path)}) : {ex.Message}";
            SetAside(path);
            return null;
        }
        catch (IOException ex)
        {
            problem = $"Lecture impossible ({Path.GetFileName(path)}) : {ex.Message}";
            return null;
        }
        catch (UnauthorizedAccessException ex)
        {
            problem = $"Lecture refusée ({Path.GetFileName(path)}) : {ex.Message}";
            return null;
        }
    }

    /// <summary>Écrit le fichier de façon atomique.</summary>
    public static void Save<T>(string path, T document)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var temporary = path + ".tmp";
        using (var stream = File.Create(temporary))
        {
            JsonSerializer.Serialize(stream, document, Options);
        }

        File.Move(temporary, path, overwrite: true);
    }

    private static void SetAside(string path)
    {
        try
        {
            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            File.Move(path, $"{path}.corrompu-{stamp}", overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Si le fichier ne peut pas être déplacé, il sera simplement remplacé au prochain enregistrement.
        }
    }
}
