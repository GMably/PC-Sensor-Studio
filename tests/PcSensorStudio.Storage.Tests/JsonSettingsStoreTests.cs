using PcSensorStudio.Core.Configuration;

namespace PcSensorStudio.Storage.Tests;

public sealed class JsonSettingsStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "PcSensorStudio.Tests", Guid.NewGuid().ToString("N"));

    private string SettingsPath => Path.Combine(_directory, "settings.json");

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void Missing_file_gives_defaults()
    {
        var store = new JsonSettingsStore(SettingsPath);

        var settings = store.Load();

        Assert.Equal(new AppSettings(), settings);
        Assert.Null(store.LastLoadProblem);
    }

    [Fact]
    public void Saved_settings_are_loaded_back()
    {
        var store = new JsonSettingsStore(SettingsPath);
        var saved = new AppSettings { Theme = AppTheme.Light, RefreshIntervalMs = 2000 };

        store.Save(saved);
        var loaded = new JsonSettingsStore(SettingsPath).Load();

        Assert.Equal(saved, loaded);
        Assert.False(File.Exists(SettingsPath + ".tmp"));
    }

    [Fact]
    public void Custom_themes_are_loaded_back()
    {
        var theme = new CustomTheme { Name = "Forêt", Background = "#102015", Button = "#3FCF7A" };
        new JsonSettingsStore(SettingsPath).Save(new AppSettings().WithTheme(theme));

        var loaded = new JsonSettingsStore(SettingsPath).Load();

        Assert.Equal(theme, Assert.Single(loaded.CustomThemes));
        Assert.Equal(theme.Id, loaded.ActiveCustomTheme);
    }

    [Fact]
    public void Added_fonts_are_loaded_back_and_unsafe_folders_are_dropped()
    {
        var file = new AddedFont("Inter", Guid.NewGuid().ToString("N"));
        var system = new AddedFont("Impact", null);
        new JsonSettingsStore(SettingsPath).Save(new AppSettings
        {
            AppFont = "Inter",
            AddedFonts = [file, system, new AddedFont("inter", null), new AddedFont("Piège", @"..\..\Windows"), new AddedFont(" ", null)],
        });

        var loaded = new JsonSettingsStore(SettingsPath).Load();

        Assert.Equal("Inter", loaded.AppFont);
        Assert.Equal([file, system], loaded.AddedFonts);
    }

    [Fact]
    public void File_is_readable_json_with_schema_version()
    {
        new JsonSettingsStore(SettingsPath).Save(new AppSettings { Theme = AppTheme.Light });

        var json = File.ReadAllText(SettingsPath);

        Assert.Contains("\"schemaVersion\": 1", json, StringComparison.Ordinal);
        Assert.Contains("\"theme\": \"light\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public void Corrupt_file_gives_defaults_and_is_set_aside()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(SettingsPath, "{ ceci n'est pas du JSON");
        var store = new JsonSettingsStore(SettingsPath);

        var settings = store.Load();

        Assert.Equal(new AppSettings(), settings);
        Assert.NotNull(store.LastLoadProblem);
        Assert.False(File.Exists(SettingsPath));
        Assert.Single(Directory.GetFiles(_directory, "settings.json.corrompu-*"));
    }

    [Fact]
    public void Out_of_range_values_are_normalized_on_load()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(SettingsPath, """{ "schemaVersion": 1, "settings": { "theme": "dark", "refreshIntervalMs": 5 } }""");

        var settings = new JsonSettingsStore(SettingsPath).Load();

        Assert.Equal(AppSettings.MinRefreshIntervalMs, settings.RefreshIntervalMs);
    }
}
