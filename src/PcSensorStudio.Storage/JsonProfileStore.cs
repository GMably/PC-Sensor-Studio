using System.Text.Json;
using PcSensorStudio.Core.Profiles;

namespace PcSensorStudio.Storage;

/// <summary>Profil enregistré et le fichier qui le contient.</summary>
public sealed record StoredProfile(string FilePath, WidgetProfile Profile)
{
    /// <summary>Nom du fichier, qui sert d'identifiant au profil.</summary>
    public string FileName => Path.GetFileName(FilePath);
}

/// <summary>Import impossible : fichier illisible, trop grand ou d'un autre format.</summary>
public sealed class ProfileImportException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// Profils enregistrés, un fichier JSON par profil dans <c>%APPDATA%\PC Sensor Studio\profiles</c>.
/// Le même format sert à l'export et à l'import, ce qui permet d'échanger un profil entre deux PC.
/// </summary>
public sealed class JsonProfileStore
{
    public const int CurrentSchemaVersion = 1;

    /// <summary>Identifiant du format, pour reconnaître un fichier de profil.</summary>
    public const string FormatName = "pc-sensor-studio-profile";

    /// <summary>Taille maximale d'un fichier importé (un profil normal pèse quelques kilo-octets).</summary>
    public const long MaxFileSize = 2 * 1024 * 1024;

    private const int MaxProfiles = 200;

    public JsonProfileStore(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        Directory = directory;
    }

    public string Directory { get; }

    /// <summary>Problèmes rencontrés lors de la dernière lecture de la liste (fichiers ignorés).</summary>
    public IReadOnlyList<string> LastListProblems { get; private set; } = [];

    /// <summary>Profils enregistrés, par ordre alphabétique. Un fichier illisible est ignoré et signalé.</summary>
    public IReadOnlyList<StoredProfile> List()
    {
        var problems = new List<string>();
        var result = new List<StoredProfile>();
        if (System.IO.Directory.Exists(Directory))
        {
            foreach (var path in System.IO.Directory.EnumerateFiles(Directory, "*.json").Take(MaxProfiles))
            {
                try
                {
                    result.Add(new StoredProfile(path, Read(path)));
                }
                catch (ProfileImportException ex)
                {
                    problems.Add($"{Path.GetFileName(path)} : {ex.Message}");
                }
            }
        }

        LastListProblems = problems;
        return result.OrderBy(p => p.Profile.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>
    /// Enregistre un profil. Sans <paramref name="existingPath"/>, un nouveau fichier est créé à partir du nom.
    /// </summary>
    public StoredProfile Save(WidgetProfile profile, string? existingPath = null)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var normalized = profile.Normalize();
        var path = existingPath ?? UniquePath(normalized.Name);
        Write(path, normalized);
        return new StoredProfile(path, normalized);
    }

    /// <summary>Supprime le fichier d'un profil (s'il est bien dans le dossier des profils).</summary>
    public void Delete(StoredProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (IsInDirectory(profile.FilePath) && File.Exists(profile.FilePath))
        {
            File.Delete(profile.FilePath);
        }
    }

    /// <summary>Écrit un profil dans un fichier choisi par l'utilisateur.</summary>
    public static void Export(WidgetProfile profile, string path) => Write(path, profile.Normalize());

    /// <summary>Lit un profil exporté. Le profil est vérifié et nettoyé (valeurs hors limites ramenées).</summary>
    public static WidgetProfile Read(string path)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists)
            {
                throw new ProfileImportException(L.T("le fichier est introuvable."));
            }

            if (info.Length > MaxFileSize)
            {
                throw new ProfileImportException(L.T("le fichier est trop volumineux pour être un profil."));
            }

            using var stream = File.OpenRead(path);
            var document = JsonSerializer.Deserialize<ProfileDocument>(stream, JsonFile.Options);
            if (document is null || document.Format != FormatName || document.Profile is null)
            {
                throw new ProfileImportException(L.T("ce fichier n'est pas un profil PC Sensor Studio."));
            }

            if (document.SchemaVersion > CurrentSchemaVersion)
            {
                throw new ProfileImportException(L.T("ce profil a été créé par une version plus récente de PC Sensor Studio."));
            }

            return document.Profile.Normalize();
        }
        catch (JsonException ex)
        {
            throw new ProfileImportException(L.T("le contenu du fichier est illisible."), ex);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new ProfileImportException(L.T("lecture impossible ({0}).", ex.Message), ex);
        }
    }

    /// <summary>Ajoute un profil importé à la liste (sous un nom libre).</summary>
    public StoredProfile Import(string path)
    {
        var profile = Read(path);
        var existing = List().Select(p => p.Profile.Name).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        var name = profile.Name;
        for (var i = 2; existing.Contains(name); i++)
        {
            name = $"{profile.Name} ({i})";
        }

        return Save(profile with { Name = name });
    }

    private static void Write(string path, WidgetProfile profile) =>
        JsonFile.Save(path, new ProfileDocument { Format = FormatName, SchemaVersion = CurrentSchemaVersion, Profile = profile });

    private string UniquePath(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var safe = new string(name.Select(c => invalid.Contains(c) || c == '.' ? '_' : c).ToArray()).Trim();
        if (safe.Length == 0)
        {
            safe = "profil";
        }

        var path = Path.Combine(Directory, safe + ".json");
        for (var i = 2; File.Exists(path); i++)
        {
            path = Path.Combine(Directory, $"{safe} ({i}).json");
        }

        return path;
    }

    private bool IsInDirectory(string path) =>
        string.Equals(Path.GetDirectoryName(Path.GetFullPath(path)), Path.GetFullPath(Directory).TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase);

    private sealed class ProfileDocument
    {
        public string? Format { get; set; }

        public int SchemaVersion { get; set; }

        public WidgetProfile? Profile { get; set; }
    }
}
