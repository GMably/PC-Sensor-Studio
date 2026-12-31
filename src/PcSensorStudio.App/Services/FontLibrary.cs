using System.IO;
using System.Windows;
using System.Windows.Markup;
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
/// Chaque fichier ajouté est une police à part (« Inter Semibold », « Inter Heavy »…), même si les fichiers sont de la même
/// famille. Ils sont copiés dans <see cref="AppPaths.FontsDirectory"/>, un sous-dossier par police, sans
/// installation dans Windows. Le contenu d'un sous-dossier ne change jamais : WPF garde en mémoire les polices lues
/// et ne verrait pas un fichier ajouté ensuite. Un dossier retiré peut rester verrouillé jusqu'à la fermeture :
/// il est effacé au lancement suivant.
/// </remarks>
public static class FontLibrary
{
    private const long MaxFileSize = 64 * 1024 * 1024;

    /// <summary>
    /// Polices proposées d'office, en plus de celle par défaut : une étroite et une à chiffres de largeur fixe (seules celles
    /// installées sur ce PC sont affichées). Les autres s'ajoutent depuis la liste des polices du PC.
    /// </summary>
    private static readonly string[] Suggested = ["Bahnschrift", "Cascadia Mono"];

    private static readonly string[] Extensions = [".ttf", ".otf", ".ttc"];
    private static readonly FontFamily DefaultFont = new("Segoe UI Variable Display, Segoe UI");
    private static readonly Dictionary<string, FontOption> Loaded = new(StringComparer.OrdinalIgnoreCase);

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

    /// <summary>Polices proposées : le choix par défaut, les polices d'office, puis celles ajoutées par l'utilisateur.</summary>
    /// <param name="defaultTitle">Nom du choix par défaut.</param>
    /// <param name="current">Police déjà choisie : toujours dans la liste, même si elle n'est plus proposée d'office.</param>
    /// <param name="defaultFamily">Police du choix par défaut.</param>
    public static IReadOnlyList<FontOption> Options(string defaultTitle, string? current, FontFamily? defaultFamily = null)
    {
        var names = Suggested.Where(InstalledSet.Value.Contains)
            .Concat(Added.Select(f => f.Name))
            .Concat(current is not null && IsKnown(current) ? [current] : [])
            .Distinct(StringComparer.OrdinalIgnoreCase);
        return [new FontOption(null, defaultTitle, defaultFamily ?? DefaultFont), .. names.Select(Load)];
    }

    /// <summary>Police ajoutée par l'utilisateur, qui peut donc être retirée.</summary>
    public static bool IsAdded(string? name) => FindAdded(name) is not null;

    /// <summary>Police à afficher pour un nom enregistré. Vide ou introuvable : police de l'application.</summary>
    public static FontFamily Resolve(string? name)
    {
        if (name is null || !IsKnown(name))
        {
            return AppFont is { } appFont && IsKnown(appFont) ? Load(appFont).Family : DefaultFont;
        }

        return Load(name).Family;
    }

    /// <summary>Nom à afficher pour une police enregistrée.</summary>
    public static string TitleOf(string name) => Load(name).Title;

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
    /// Copie des fichiers de police et ajoute une police par fichier. Retourne les noms enregistrés.
    /// </summary>
    public static IReadOnlyList<string> AddFiles(IReadOnlyList<string> paths)
    {
        try
        {
            // Tout est vérifié avant le premier ajout : un fichier refusé n'en laisse pas la moitié.
            var found = paths.Select(p => (Path: p, Content: Check(p))).DistinctBy(f => f.Content.Title, StringComparer.OrdinalIgnoreCase).ToList();
            var added = new List<string>();
            foreach (var (path, content) in found)
            {
                // Le Semibold et le Bold choisis en même temps servent aux valeurs et aux titres de la version normale : WPF en dessinerait de faux.
                var bold = content.HasRegular
                    ? found.Where(f => f.Content.IsBold && IsSame(f.Content.Family, content.Family)).Select(f => f.Path)
                    : [];
                var name = NameFor(content.Title);
                Register(new AddedFont(name, CopyToNewFolder([path, .. bold])));
                added.Add(name);
            }

            return added;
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
        Loaded.Remove(name);
        DeleteUnusedFolders();
        OnChanged();
    }

    private static void Register(AddedFont font)
    {
        _settings?.Update(s => s with { AddedFonts = [.. s.AddedFonts.Where(f => !IsSame(f.Name, font.Name)), font] });
        Loaded.Remove(font.Name);
        OnChanged();
    }

    private static bool IsSame(string? first, string? second) => string.Equals(first, second, StringComparison.OrdinalIgnoreCase);

    private static AddedFont? FindAdded(string? name) => Added.FirstOrDefault(f => IsSame(f.Name, name));

    private static bool IsKnown(string name) => IsAdded(name) || InstalledSet.Value.Contains(name);

    /// <summary>Nom sous lequel enregistrer une police : celui de la police affichée sous ce titre, sinon un nom libre.</summary>
    private static string NameFor(string title)
    {
        if (Added.FirstOrDefault(f => IsSame(TitleOf(f.Name), title)) is { } same)
        {
            return same.Name;
        }

        var name = title;
        for (var i = 2; IsAdded(name); i++)
        {
            name = $"{title} ({i})";
        }

        return name;
    }

    private static FontOption Load(string name)
    {
        if (!Loaded.TryGetValue(name, out var font))
        {
            font = FindAdded(name) is { Folder: { } folder }
                ? LoadFolder(name, FolderPath(folder))
                : new FontOption(name, name, new FontFamily($"{Escape(name)}, Segoe UI"));
            Loaded[name] = font;
        }

        return font;
    }

    private static FontOption LoadFolder(string name, string path)
    {
        // Segoe UI complète les caractères absents de la police.
        var content = ReadContent(path);
        return new FontOption(name, content?.Title ?? name, new FontFamily(FolderUri(path), $"./#{Escape(content?.Family ?? name)}, Segoe UI"));
    }

    /// <summary>Dans un nom de police WPF, la virgule sépare plusieurs polices : elle se double pour être littérale.</summary>
    private static string Escape(string name) => name.Replace(",", ",,", StringComparison.Ordinal);

    private static string FolderPath(string folder) => Path.Combine(AppPaths.FontsDirectory, folder);

    private static Uri FolderUri(string path) => new(path + Path.DirectorySeparatorChar);

    /// <summary>Vérifie un fichier et lit la police qu'il contient. Passe par une copie : WPF peut garder le fichier ouvert.</summary>
    private static FontContent Check(string path)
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

        var content = ReadContent(FolderPath(CopyToNewFolder([path])))
            ?? throw new FontImportException(L.T("« {0} » est illisible ou abîmé.", fileName));
        return content.HasLetters
            ? content
            : throw new FontImportException(L.T("« {0} » ne contient que des symboles : les textes seraient illisibles.", content.Title));
    }

    /// <summary>Lit la police d'un dossier ; vide si elle est illisible.</summary>
    private static FontContent? ReadContent(string path)
    {
        try
        {
            var family = Fonts.GetFontFamilies(FolderUri(path).AbsoluteUri).FirstOrDefault();
            var name = family?.Source.Split('#', 2).ElementAtOrDefault(1);
            if (family is null || string.IsNullOrWhiteSpace(name))
            {
                return null;
            }

            // WPF ajoute de faux gras et de faux italiques à ceux du fichier.
            var faces = family.GetTypefaces().Where(t => !t.IsBoldSimulated && !t.IsObliqueSimulated).OrderBy(t => t.Weight.ToOpenTypeWeight()).ToList();
            var hasRegular = faces.Any(t => t.Weight == FontWeights.Normal && t.Style == FontStyles.Normal && t.Stretch == FontStretches.Normal);
            var names = faces.Select(FaceName).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var title = hasRegular || names.Count == 0 ? name
                : names.Count == 1 ? $"{name} {names[0]}"
                : $"{name} ({string.Join(", ", names)})";
            var isBold = faces is [var only] && (only.Weight == FontWeights.SemiBold || only.Weight == FontWeights.Bold) && only.Style == FontStyles.Normal && only.Stretch == FontStretches.Normal;
            return new FontContent(name, title, hasRegular, isBold, HasLetters(family));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException or FormatException)
        {
            return null;
        }
    }

    /// <summary>Nom de la graisse (« Semibold », « Bold Italic »…), en anglais comme dans les noms de fichiers.</summary>
    private static string FaceName(Typeface face) =>
        face.FaceNames.TryGetValue(XmlLanguage.GetLanguage("en-us"), out var name) ? name : face.FaceNames.Values.FirstOrDefault() ?? face.Weight.ToString();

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
            resources["TextFont"] = resources["DisplayFont"] = Load(name).Family;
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

    /// <summary>Police lue dans un dossier.</summary>
    /// <param name="Family">Nom de la famille, commun à toutes ses graisses.</param>
    /// <param name="Title">Nom à afficher, avec la graisse si ce n'est pas la version normale.</param>
    /// <param name="HasRegular">Contient la version normale.</param>
    /// <param name="IsBold">Contient seulement le Semibold ou le Bold.</param>
    /// <param name="HasLetters">Contient des lettres et des chiffres.</param>
    private sealed record FontContent(string Family, string Title, bool HasRegular, bool IsBold, bool HasLetters);
}
