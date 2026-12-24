using System.Globalization;
using System.Net;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using PcSensorStudio.Core.Configuration;
using PcSensorStudio.Core.Localization;
using PcSensorStudio.Core.Profiles;
using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.Core.Tests;

/// <summary>La langue affichée est commune à toute l'application : ces tests ne tournent jamais en même temps que les autres.</summary>
[CollectionDefinition(nameof(LocalizationTests), DisableParallelization = true)]
public sealed class LocalizationCollection;

[Collection(nameof(LocalizationTests))]
public sealed partial class LocalizationTests : IDisposable
{
    private readonly CultureInfo _culture = CultureInfo.CurrentCulture;
    private readonly CultureInfo _uiCulture = CultureInfo.CurrentUICulture;

    public static TheoryData<string> Translated => [.. L.Languages.Select(l => l.Code).Where(c => c != L.SourceLanguage)];

    public void Dispose()
    {
        L.Use(L.SourceLanguage);
        CultureInfo.CurrentCulture = _culture;
        CultureInfo.CurrentUICulture = _uiCulture;
        CultureInfo.DefaultThreadCurrentCulture = null;
        CultureInfo.DefaultThreadCurrentUICulture = null;
    }

    [Theory]
    [MemberData(nameof(Translated))]
    public void Tous_les_textes_de_l_application_sont_traduits(string code)
    {
        var used = TextsInSource();
        var translated = L.Load(code).Keys.ToHashSet();

        Assert.True(used.Count > 500, $"Seulement {used.Count} textes trouvés dans le code.");
        Assert.Empty(used.Except(translated));
        Assert.Empty(translated.Except(used).Except(Enum.GetValues<SensorPreset>().Select(SensorPresets.FrenchLabel)).Except(NamesInSource()));
    }

    [Theory]
    [MemberData(nameof(Translated))]
    public void Une_traduction_garde_les_valeurs_du_texte_et_n_est_jamais_vide(string code)
    {
        foreach (var (french, text) in L.Load(code))
        {
            Assert.False(string.IsNullOrWhiteSpace(text), french);
            Assert.Equal(Placeholders(french), Placeholders(text));
        }
    }

    [Theory]
    [MemberData(nameof(Translated))]
    public void Les_noms_enregistres_sont_traduits_et_reviennent_en_francais(string code)
    {
        var widget = WidgetFactory.CreateGauge(null, SensorPreset.CpuTemperature) with
        {
            Items =
            [
                new WidgetItem { Label = "Temp. CPU" },
                new WidgetItem { Label = "Ma sonde" },
                WidgetItem.Clock() with { Panel = new PanelElement { Format = "d MMMM yyyy" } },
            ],
        };

        var translated = DefaultTexts.Translate(widget, "fr", code);

        Assert.Equal(L.In(code, "Temp. CPU"), translated.Items[0].Label);
        Assert.Contains(L.In(code, "Temp. CPU"), translated.Name, StringComparison.Ordinal);
        Assert.Equal("Ma sonde", translated.Items[1].Label);
        Assert.Equal(L.In(code, "d MMMM yyyy"), translated.Items[2].Panel!.Format);

        var back = DefaultTexts.Translate(translated, code, "fr");
        Assert.Equal(widget.Name, back.Name);
        Assert.Equal("Temp. CPU", back.Items[0].Label);
        Assert.Equal("d MMMM yyyy", back.Items[2].Panel!.Format);
    }

    [Theory]
    [InlineData("de", "fr-FR", "de")]
    [InlineData(null, "fr-CA", "fr")]
    [InlineData(null, "pt-PT", "pt")]
    [InlineData(null, "zh-TW", "zh")]
    [InlineData(null, "sv-SE", "en")]
    [InlineData("klingon", "ja-JP", "ja")]
    public void La_langue_vient_du_reglage_puis_de_Windows_puis_de_l_anglais(string? setting, string windows, string expected) =>
        Assert.Equal(expected, L.Resolve(setting, CultureInfo.GetCultureInfo(windows)));

    [Fact]
    public void Changer_de_langue_change_les_textes_et_les_formats()
    {
        L.Use("fr");
        var changes = 0;
        EventHandler count = (_, _) => changes++;
        L.Changed += count;
        try
        {
            L.Use("de");
            Assert.Equal("Abbrechen", L.T("Annuler"));
            Assert.Equal("3 Widgets", L.T("{0} widgets", 3));
            Assert.Equal("de", CultureInfo.CurrentCulture.TwoLetterISOLanguageName);
            Assert.Equal("Rundanzeige CPU", WidgetFactory.CreateGauge(null).Name);

            L.Use("de");
            Assert.Equal(1, changes);

            L.Use("fr");
            Assert.Equal("Annuler", L.T("Annuler"));
            Assert.Equal(2, changes);
        }
        finally
        {
            L.Changed -= count;
        }
    }

    [Fact]
    public void Un_texte_sans_traduction_reste_lisible()
    {
        L.Use("ja");
        Assert.Equal("Texte inconnu", L.T("Texte inconnu"));
    }

    [Theory]
    [MemberData(nameof(Translated))]
    public void Les_formats_de_date_sont_valides(string code)
    {
        L.Use(code);
        var date = new DateTime(2026, 12, 24, 14, 5, 0);
        foreach (var format in new[] { "d MMMM yyyy à HH:mm", "d MMMM yyyy", "ddd d MMM" })
        {
            Assert.Contains("24", date.ToString(L.T(format), L.Culture), StringComparison.Ordinal);
        }

        Assert.EndsWith("14:05", date.ToString(L.T("d MMMM yyyy à HH:mm"), L.Culture), StringComparison.Ordinal);
    }

    [Fact]
    public void Un_profil_francais_s_applique_dans_la_langue_affichee()
    {
        var profile = new WidgetProfile { Name = "Jeux", Widgets = [WidgetFactory.CreateGraph(null), new WidgetDefinition { Name = "Mon PC" }] };

        L.Use("en");

        Assert.Equal(["Graphs", "Mon PC"], profile.InstantiateWidgets().Select(w => w.Name));
    }

    [Fact]
    public void Une_langue_inconnue_dans_les_parametres_est_ignoree()
    {
        Assert.Null(new AppSettings { Language = "xx", WidgetsLanguage = "yy" }.Normalize().Language);
        Assert.Equal("es", new AppSettings { Language = "es" }.Normalize().Language);
    }

    private static string[] Placeholders(string text) => [.. PlaceholderPattern().Matches(text).Select(m => m.Value).Order(StringComparer.Ordinal)];

    private static IEnumerable<string> NamesInSource() =>
        Regex.Matches(File.ReadAllText(Path.Combine(Source(), "PcSensorStudio.Core", "Localization", "DefaultTexts.cs")), "\"([^\"]+)\"").Select(m => m.Groups[1].Value);

    /// <summary>Textes entre « L.T(…) » dans le code et « {l:T …} » dans les vues.</summary>
    private static HashSet<string> TextsInSource()
    {
        var texts = new HashSet<string>();
        foreach (var file in Directory.EnumerateFiles(Source(), "*.*", SearchOption.AllDirectories))
        {
            if (file.Split(Path.DirectorySeparatorChar) is var parts && (parts.Contains("obj") || parts.Contains("bin")))
            {
                continue;
            }

            if (file.EndsWith(".xaml", StringComparison.Ordinal))
            {
                var view = Regex.Replace(File.ReadAllText(file), "<!--.*?-->", string.Empty, RegexOptions.Singleline);
                texts.UnionWith(ViewPattern().Matches(view).Select(m => WebUtility.HtmlDecode(m.Groups[1].Value.Replace("\\'", "'", StringComparison.Ordinal))));
            }
            else if (file.EndsWith(".cs", StringComparison.Ordinal))
            {
                var code = string.Join('\n', File.ReadLines(file).Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal)));
                texts.UnionWith(CodePattern().Matches(code).Select(m => m.Groups[1].Value));
            }
        }

        return texts;
    }

    private static string Source([CallerFilePath] string path = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, "..", "..", "src"));

    [GeneratedRegex(@"\{l:T '((?:[^'\\]|\\.)*)'\}")]
    private static partial Regex ViewPattern();

    [GeneratedRegex(@"L\.T\(\s*""((?:[^""\\]|\\.)*)""")]
    private static partial Regex CodePattern();

    [GeneratedRegex(@"\{[^}]*\}")]
    private static partial Regex PlaceholderPattern();
}
