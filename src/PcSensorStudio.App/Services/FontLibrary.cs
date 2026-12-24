using System.IO;
using System.Windows;
using System.Windows.Media;
using PcSensorStudio.App.Infrastructure;
using PcSensorStudio.Core.Configuration;
using PcSensorStudio.Storage;

namespace PcSensorStudio.App.Services;

/// <summary>Police proposée dans une liste (<paramref name="Name"/> vide : choix par défaut).</summary>
public sealed record FontOption(string? Name, string Title, FontFamily Family)
{
    /// <summary>Nom lu par les lecteurs d'écran dans la liste.</summary>
    public override string ToString() => Title;
}

/// <summary>Ajout impossible ; le message est destiné à l'utilisateur.</summary>
public sealed class FontImportException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// Polices de l'application et des widgets : polices proposées d'office, polices de Windows et fichiers ajoutés
/// par l'utilisateur. À utiliser depuis le fil de l'interface.
/// </summary>
/// <remarks>
/// Les fichiers ajoutés sont copiés dans <see cref="AppPaths.FontsDirectory"/>, un sous-dossier par police, sans
/// installation dans Windows. Le contenu d'un sous-dossier ne change jamais : WPF garde en mémoire les polices lues
/// et ne verrait pas un fichier ajouté ensuite. Un dossier retiré peut rester verrouillé jusqu'à la fermeture :
/// il est effacé au lancement suivant.
/// </remarks>
public static class FontLibrary
{
    private const long MaxFileSize = 64 * 1024 * 1024;

    /// <summary>Polices proposées d'office (seules celles installées sur ce PC sont affichées).</summary>
    private static readonly string[] Suggested =
        ["Segoe UI", "Bahnschrift", "Cascadia Mono", "Consolas", "Calibri", "Arial", "Verdana", "Trebuchet MS", "Georgia"];

    private static readonly string[] Extensions = [".ttf", ".otf", ".ttc"];
    private static readonly FontFamily DefaultFont = new("Segoe UI Variable Display, Segoe UI");
    private static readonly Dictionary<string, FontFamily> Families = new(StringComparer.OrdinalIgnoreCase);

    private static readonly Lazy<IReadOnlyList<string>> Installed = new(() =>
        [.. Fonts.SystemFontFamilies.Select(f => f.Source).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.CurrentCultureIgnoreCase)]);

    private static readonly Lazy<HashSet<string>> InstalledSet = new(() => Installed.Value.ToHashSet(StringComparer.OrdinalIgnoreCase));

    private static SettingsService? _settings;

    /// <summary>La police de l'application ou la liste des polices a changé.</summary>
    public static event EventHandler? Changed;

    /// <summary>Police choisie pour l'application (vide : celle de Windows 11).</summary>
    public static string? AppFont => _settings?.Current.AppFont;

    /// <summary>Toutes les polices installées dans Windows, par ordre alphabétique.</summary>
    public static IReadOnlyList<string> InstalledFonts => Installed.Value;

    private static IReadOnlyList<AddedFont> Added => _settings?.Current.AddedFonts ?? [];

    /// <summary>Applique la police enregistrée et efface les fichiers des polices retirées.</summary>
    public static void Initialize(SettingsService settings)
    {
        _settings = settings;
        DeleteUnusedFolders();
        ApplyToApplication();
    }

    /// <summary>Polices proposées : le choix par défaut, les polices courantes, puis celles ajoutées par l'utilisateur.</summary>
    public static IReadOnlyList<FontOption> Options(string defaultTitle, FontFamily? defaultFamily = null)
    {
        var names = Suggested.Where(InstalledSet.Value.Contains)
            .Concat(Added.Select(f => f.Name))
            .Distinct(StringComparer.OrdinalIgnoreCase);
        return [new FontOption(null, defaultTitle, defaultFamily ?? DefaultFont), .. names.Select(n => new FontOption(n, n, Resolve(n)))];
    }

    /// <summary>Police ajoutée par l'utilisateur, qui peut donc être retirée.</summary>
    public static bool IsAdded(string? name) => FindAdded(name) is not null;

    /// <summary>Police à afficher pour un nom enregistré. Vide ou introuvable : police de l'application.</summary>
    public static FontFamily Resolve(string? name)
    {
        if (name is null || !IsKnown(name))
        {
            return AppFont is { } appFont && IsKnown(appFont) ? Load(appFont) : DefaultFont;
        }

        return Load(name);
    }

    public static void SetAppFont(string? name)
    {
        if (_settings is null || string.Equals(name, AppFont, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _settings.Update(s => s with { AppFont = name });
        OnChanged();
    }

    /// <summary>Ajoute à la liste une police déjà installée dans Windows.</summary>
    public static void AddInstalled(string name)
    {
        if (!HasLetters(new FontFamily(Escape(name))))
        {
            throw new FontImportException(L.T("« {0} » ne contient que des symboles : les textes seraient illisibles.", name));
        }

        if (!IsAdded(name))
        {
            Register(new AddedFont(name, null));
        }
    }

    /// <summary>
    /// Copie des fichiers de police et ajoute les polices qu'ils contiennent. Les fichiers d'une même police
    /// (normal, gras…) sont réunis. Retourne les noms ajoutés.
    /// </summary>
    public static IReadOnlyList<string> AddFiles(IReadOnlyList<string> paths)
    {
        try
        {
            // Tout est vérifié avant le premier ajout : un fichier refusé n'en laisse pas la moitié.
            var found = paths.Select(p => (Path: p, Name: ReadName(p))).GroupBy(f => f.Name, StringComparer.OrdinalIgnoreCase).ToList();
            foreach (var group in found)
            {
                var files = group.Select(f => f.Path).ToList();
                if (FindAdded(group.Key) is { Folder: { } existing } && Directory.Exists(FolderPath(existing)))
                {
                    var names = files.Select(Path.GetFileName).ToHashSet(StringComparer.OrdinalIgnoreCase);
                    files.AddRange(Directory.EnumerateFiles(FolderPath(existing)).Where(f => !names.Contains(Path.GetFileName(f))));
                }

                Register(new AddedFont(group.Key, CopyToNewFolder(files)));
            }

            return [.. found.Select(g => g.Key)];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new FontImportException(L.T("Copie impossible : {0}", ex.Message), ex);
        }
    }

    /// <summary>Retire une police ajoutée. Les textes qui l'utilisaient reprennent la police par défaut.</summary>
    public static void Remove(string name)
    {
        _settings?.Update(s => s with
        {
            AddedFonts = [.. s.AddedFonts.Where(f => !IsSame(f.Name, name))],
            AppFont = IsSame(s.AppFont, name) ? null : s.AppFont,
        });
        Families.Remove(name);
        DeleteUnusedFolders();
        OnChanged();
    }

    private static void Register(AddedFont font)
    {
        _settings?.Update(s => s with { AddedFonts = [.. s.AddedFonts.Where(f => !IsSame(f.Name, font.Name)), font] });
        Families.Remove(font.Name);
        OnChanged();
    }

    private static bool IsSame(string? first, string? second) => string.Equals(first, second, StringComparison.OrdinalIgnoreCase);

    private static AddedFont? FindAdded(string? name) => Added.FirstOrDefault(f => IsSame(f.Name, name));

    private static bool IsKnown(string name) => IsAdded(name) || InstalledSet.Value.Contains(name);

    private static FontFamily Load(string name)
    {
        if (!Families.TryGetValue(name, out var family))
        {
            // Segoe UI complète les caractères absents de la police.
            family = FindAdded(name) is { Folder: { } folder }
                ? new FontFamily(FolderUri(FolderPath(folder)), $"./#{Escape(name)}, Segoe UI")
                : new FontFamily($"{Escape(name)}, Segoe UI");
            Families[name] = family;
        }

        return family;
    }

    /// <summary>Dans un nom de police WPF, la virgule sépare plusieurs polices : elle se double pour être littérale.</summary>
    private static string Escape(string name) => name.Replace(",", ",,", StringComparison.Ordinal);

    private static string FolderPath(string folder) => Path.Combine(AppPaths.FontsDirectory, folder);

    private static Uri FolderUri(string path) => new(path + Path.DirectorySeparatorChar);

    /// <summary>Vérifie un fichier et lit le nom de la police. Passe par une copie : WPF peut garder le fichier ouvert.</summary>
    private static string ReadName(string path)
    {
        var fileName = Path.GetFileName(path);
        if (!Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
        {
            throw new FontImportException(L.T("« {0} » n'est pas un fichier de police (.ttf, .otf ou .ttc).", fileName));
        }

        if (new FileInfo(path).Length > MaxFileSize)
        {
            throw new FontImportException(L.T("« {0} » est trop volumineux pour une police.", fileName));
        }

        var folder = CopyToNewFolder([path]);
        try
        {
            var family = Fonts.GetFontFamilies(FolderUri(FolderPath(folder)).AbsoluteUri).FirstOrDefault();
            var name = family?.Source.Split('#', 2).ElementAtOrDefault(1);
            if (family is null || string.IsNullOrWhiteSpace(name))
            {
                throw new FontImportException(L.T("« {0} » est illisible ou abîmé.", fileName));
            }

            return HasLetters(family)
                ? name
                : throw new FontImportException(L.T("« {0} » ne contient que des symboles : les textes seraient illisibles.", name));
        }
        catch (Exception ex) when (ex is NotSupportedException or ArgumentException or FormatException)
        {
            throw new FontImportException(L.T("« {0} » est illisible ou abîmé.", fileName), ex);
        }
    }

    private static bool HasLetters(FontFamily family) => family.GetTypefaces().Any(t =>
        t.TryGetGlyphTypeface(out var glyphs) && !glyphs.Symbol && "aA0".All(c => glyphs.CharacterToGlyphMap.ContainsKey(c)));

    private static string CopyToNewFolder(IEnumerable<string> files)
    {
        var folder = Guid.NewGuid().ToString("N");
        var directory = FolderPath(folder);
        Directory.CreateDirectory(directory);
        foreach (var file in files)
        {
            File.Copy(file, Path.Combine(directory, Path.GetFileName(file)), overwrite: true);
        }

        return folder;
    }

    private static void DeleteUnusedFolders()
    {
        if (!Directory.Exists(AppPaths.FontsDirectory))
        {
            return;
        }

        var used = Added.Select(f => f.Folder).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var directory in Directory.GetDirectories(AppPaths.FontsDirectory))
        {
            // Seulement les dossiers créés ici (nommés par un identifiant), jamais un dossier posé à la main.
            var name = Path.GetFileName(directory);
            if (used.Contains(name) || !Guid.TryParseExact(name, "N", out _))
            {
                continue;
            }

            try
            {
                Directory.Delete(directory, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Police encore ouverte : le dossier sera effacé au prochain lancement.
            }
        }
    }

    private static void OnChanged()
    {
        ApplyToApplication();
        Changed?.Invoke(null, EventArgs.Empty);
    }

    private static void ApplyToApplication()
    {
        var resources = Application.Current.Resources;
        if (AppFont is { } name && IsKnown(name))
        {
            resources["TextFont"] = resources["DisplayFont"] = Load(name);
            return;
        }

        if (AppFont is not null)
        {
            AppLog.Info("Police de l'application introuvable : police par défaut utilisée.");
        }

        // Les valeurs d'origine (Themes/Controls.xaml) reprennent le dessus.
        resources.Remove("TextFont");
        resources.Remove("DisplayFont");
    }
}
