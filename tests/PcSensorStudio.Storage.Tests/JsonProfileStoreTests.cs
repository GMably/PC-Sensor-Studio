using PcSensorStudio.Core.Configuration;
using PcSensorStudio.Core.Profiles;
using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.Storage.Tests;

public sealed class JsonProfileStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "PcSensorStudio.Tests", Guid.NewGuid().ToString("N"));

    private string ProfilesDirectory => Path.Combine(_root, "profiles");

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private static WidgetProfile Sample(string name = "Jeux") => new()
    {
        Name = name,
        CreatedAt = new DateTimeOffset(2026, 12, 19, 21, 0, 0, TimeSpan.FromHours(1)),
        UpdatedAt = new DateTimeOffset(2026, 12, 19, 21, 0, 0, TimeSpan.FromHours(1)),
        Theme = AppTheme.Light,
        Widgets =
        [
            new WidgetDefinition
            {
                Kind = WidgetKind.Custom,
                Name = "Perso",
                Left = -2400,
                Top = 80,
                HistorySeconds = 900,
                Appearance = new WidgetAppearance { Accent = "#A78BFA", BackgroundOpacity = 0.5, Theme = WidgetTheme.Dark },
                Items =
                [
                    WidgetItem.Clock(),
                    new WidgetItem { Sensor = "F0000300:0:07000000", LabelHint = "Total CPU Usage", Display = WidgetItemDisplay.Graph },
                ],
            },
        ],
    };

    [Fact]
    public void Missing_folder_gives_an_empty_list()
    {
        var store = new JsonProfileStore(ProfilesDirectory);

        Assert.Empty(store.List());
        Assert.Empty(store.LastListProblems);
    }

    [Fact]
    public void Saved_profile_is_listed_with_all_its_settings()
    {
        var store = new JsonProfileStore(ProfilesDirectory);

        var saved = store.Save(Sample());
        var listed = Assert.Single(store.List());

        Assert.Equal("Jeux.json", saved.FileName);
        Assert.Equal(saved.FilePath, listed.FilePath);
        var profile = listed.Profile;
        Assert.Equal("Jeux", profile.Name);
        Assert.Equal(AppTheme.Light, profile.Theme);
        var widget = Assert.Single(profile.Widgets);
        Assert.Equal(-2400, widget.Left);
        Assert.Equal(900, widget.HistorySeconds);
        Assert.Equal(Sample().Widgets[0].Appearance, widget.Appearance);
        Assert.Equal(Sample().Widgets[0].Items, widget.Items);
    }

    [Fact]
    public void Two_profiles_with_the_same_name_get_two_files()
    {
        var store = new JsonProfileStore(ProfilesDirectory);

        var first = store.Save(Sample("Jeux: soir/week-end"));
        var second = store.Save(Sample("Jeux: soir/week-end"));

        Assert.NotEqual(first.FilePath, second.FilePath);
        Assert.Equal(2, store.List().Count);
        Assert.All(store.List(), p => Assert.Equal(ProfilesDirectory, Path.GetDirectoryName(p.FilePath)));
    }

    [Fact]
    public void Saving_to_an_existing_file_replaces_it()
    {
        var store = new JsonProfileStore(ProfilesDirectory);
        var saved = store.Save(Sample());

        store.Save(saved.Profile with { Widgets = [] }, saved.FilePath);

        Assert.Empty(Assert.Single(store.List()).Profile.Widgets);
    }

    [Fact]
    public void Exported_profile_can_be_imported_under_a_free_name()
    {
        var store = new JsonProfileStore(ProfilesDirectory);
        store.Save(Sample());
        var exported = Path.Combine(_root, "partage.json");

        JsonProfileStore.Export(Sample(), exported);
        var imported = store.Import(exported);

        Assert.Equal("Jeux (2)", imported.Profile.Name);
        Assert.Equal(2, store.List().Count);
    }

    [Theory]
    [InlineData("{ pas du json", "illisible")]
    [InlineData("{ \"schemaVersion\": 1, \"widgets\": [] }", "n'est pas un profil")]
    [InlineData("{ \"format\": \"pc-sensor-studio-profile\", \"schemaVersion\": 99, \"profile\": { \"name\": \"Futur\" } }", "plus récente")]
    public void Invalid_files_are_refused_with_an_explanation(string content, string expected)
    {
        Directory.CreateDirectory(_root);
        var path = Path.Combine(_root, "import.json");
        File.WriteAllText(path, content);

        var error = Assert.Throws<ProfileImportException>(() => new JsonProfileStore(ProfilesDirectory).Import(path));

        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
        Assert.False(Directory.Exists(ProfilesDirectory) && Directory.EnumerateFiles(ProfilesDirectory).Any());
    }

    [Fact]
    public void Oversized_file_is_refused_without_being_read()
    {
        Directory.CreateDirectory(_root);
        var path = Path.Combine(_root, "enorme.json");
        using (var stream = File.Create(path))
        {
            stream.SetLength(JsonProfileStore.MaxFileSize + 1);
        }

        var error = Assert.Throws<ProfileImportException>(() => JsonProfileStore.Read(path));

        Assert.Contains("volumineux", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Unreadable_profile_is_skipped_and_reported()
    {
        var store = new JsonProfileStore(ProfilesDirectory);
        store.Save(Sample());
        File.WriteAllText(Path.Combine(ProfilesDirectory, "abime.json"), "{");

        var profiles = store.List();

        Assert.Single(profiles);
        Assert.Single(store.LastListProblems);
    }

    [Fact]
    public void Delete_removes_only_files_of_the_profiles_folder()
    {
        var store = new JsonProfileStore(ProfilesDirectory);
        var saved = store.Save(Sample());
        var outside = Path.Combine(_root, "ailleurs.json");
        JsonProfileStore.Export(Sample(), outside);

        store.Delete(new StoredProfile(outside, Sample()));
        store.Delete(saved);

        Assert.True(File.Exists(outside));
        Assert.Empty(store.List());
    }
}
