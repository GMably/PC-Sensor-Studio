using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;

namespace PcSensorStudio.Core.Localization;

/// <summary>Langue proposée dans les paramètres.</summary>
/// <param name="Code">Code à deux lettres, qui est aussi le nom du fichier de traduction.</param>
/// <param name="Name">Nom de la langue, écrit dans cette langue.</param>
/// <param name="CultureName">Formats de date et de nombre utilisés si Windows est réglé dans une autre langue.</param>
public sealed record LanguageInfo(string Code, string Name, string CultureName);

/// <summary>
/// Textes de l'application dans la langue choisie.
/// </summary>
/// <remarks>
/// <para>Le texte français écrit dans le code sert de clé : <c>L.T("Annuler")</c>. Chaque autre langue a son fichier
/// <c>Languages/xx.json</c> (« texte français » : « traduction »). Un test vérifie qu'aucune traduction ne manque.</para>
/// <para>La langue peut changer pendant que l'application tourne : un texte se demande au moment de l'afficher et ne se garde pas
/// dans une constante ou un champ statique.</para>
/// </remarks>
public static class L
{
    /// <summary>Langue dans laquelle les textes sont écrits dans le code.</summary>
    public const string SourceLanguage = "fr";

    /// <summary>Langue utilisée quand Windows est dans une langue que l'application ne propose pas.</summary>
    public const string FallbackLanguage = "en";

    private static readonly CultureInfo WindowsLanguage = CultureInfo.CurrentUICulture;
    private static readonly CultureInfo WindowsFormats = CultureInfo.CurrentCulture;
    private static readonly ConcurrentDictionary<string, IReadOnlyDictionary<string, string>> Loaded = new();

    private static volatile string _current = SourceLanguage;
    private static volatile CultureInfo? _culture;

    /// <summary>La langue vient de changer.</summary>
    public static event EventHandler? Changed;

    /// <summary>Langues proposées, chacune sous son propre nom.</summary>
    public static IReadOnlyList<LanguageInfo> Languages { get; } =
    [
        new("en", "English", "en-US"),
        new("fr", "Français", "fr-FR"),
        new("de", "Deutsch", "de-DE"),
        new("es", "Español", "es-ES"),
        new("it", "Italiano", "it-IT"),
        new("pt", "Português", "pt-BR"),
        new("ru", "Русский", "ru-RU"),
        new("zh", "简体中文", "zh-CN"),
        new("ja", "日本語", "ja-JP"),
    ];

    /// <summary>Code de la langue affichée.</summary>
    public static string Current => _current;

    /// <summary>Formats de date et de nombre qui vont avec la langue affichée.</summary>
    public static CultureInfo Culture => _culture ?? CultureInfo.CurrentCulture;

    /// <summary>L'application propose cette langue.</summary>
    public static bool IsKnown(string? code) => Languages.Any(l => l.Code == code);

    /// <summary>Langue à afficher pour un réglage donné. Vide : celle de Windows, ou l'anglais si elle n'est pas proposée.</summary>
    public static string Resolve(string? setting) => Resolve(setting, WindowsLanguage);

    internal static string Resolve(string? setting, CultureInfo windows) =>
        IsKnown(setting) ? setting!
        : IsKnown(windows.TwoLetterISOLanguageName) ? windows.TwoLetterISOLanguageName
        : FallbackLanguage;

    /// <summary>Affiche l'application dans la langue demandée (vide : celle de Windows).</summary>
    public static void Use(string? setting)
    {
        var code = Resolve(setting);

        // Windows déjà dans cette langue : ses réglages régionaux (Canada, Suisse…) sont gardés.
        var culture = WindowsFormats.TwoLetterISOLanguageName == code
            ? WindowsFormats
            : CultureInfo.GetCultureInfo(Languages.First(l => l.Code == code).CultureName);
        var isChange = _culture is not null && _current != code;
        _current = code;
        _culture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        if (isChange)
        {
            Changed?.Invoke(null, EventArgs.Empty);
        }
    }

    /// <summary>Texte dans la langue affichée.</summary>
    /// <param name="french">Texte français, tel qu'il est écrit dans les fichiers de traduction.</param>
    public static string T(string french) => In(_current, french);

    /// <summary>Texte dans la langue affichée, avec des valeurs à la place de {0}, {1}…</summary>
    public static string T(string french, params object?[] values) => string.Format(Culture, T(french), values);

    /// <summary>Texte dans une langue précise.</summary>
    internal static string In(string code, string french) =>
        code == SourceLanguage ? french
        : Load(code).TryGetValue(french, out var text) ? text
        : Load(FallbackLanguage).GetValueOrDefault(french, french);

    /// <summary>Traductions d'une langue (vide pour le français, écrit dans le code).</summary>
    internal static IReadOnlyDictionary<string, string> Load(string code) => Loaded.GetOrAdd(code, static c =>
    {
        using var stream = typeof(L).Assembly.GetManifestResourceStream($"Languages.{c}.json");
        return (stream is null ? null : JsonSerializer.Deserialize<Dictionary<string, string>>(stream)) ?? new Dictionary<string, string>();
    });
}
