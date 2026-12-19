using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.Storage.Tests;

public sealed class JsonWidgetStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "PcSensorStudio.Tests", Guid.NewGuid().ToString("N"));

    private string WidgetsPath => Path.Combine(_directory, "widgets.json");

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void Missing_file_gives_no_widget()
    {
        var store = new JsonWidgetStore(WidgetsPath);

        Assert.Empty(store.Load());
        Assert.True(store.WasMissing);
        Assert.Null(store.LastLoadProblem);
    }

    [Fact]
    public void Widgets_are_loaded_back_with_all_their_settings()
    {
        var saved = new WidgetDefinition
        {
            Kind = WidgetKind.Panoramic,
            Name = "Barre",
            Left = -2400,
            Top = 120,
            Scale = 1.25,
            IsLocked = true,
            Layer = WidgetLayer.Topmost,
            ClickThrough = true,
            Opacity = 0.8,
            Items =
            [
                WidgetItem.Clock(),
                new WidgetItem { Sensor = "F0000300:0:07000000", Label = "CPU", DeviceHint = "CPU [#0]", LabelHint = "Total CPU Usage" },
            ],
        };

        new JsonWidgetStore(WidgetsPath).Save([saved]);
        var store = new JsonWidgetStore(WidgetsPath);
        var loaded = Assert.Single(store.Load());

        Assert.False(store.WasMissing);
        Assert.Equal(saved with { Items = loaded.Items }, loaded);
        Assert.Equal(saved.Items, loaded.Items);
        Assert.False(File.Exists(WidgetsPath + ".tmp"));
    }

    [Fact]
    public void File_is_readable_json()
    {
        new JsonWidgetStore(WidgetsPath).Save([new WidgetDefinition { Kind = WidgetKind.Gauge, Name = "Jauge", Layer = WidgetLayer.Desktop }]);

        var json = File.ReadAllText(WidgetsPath);

        Assert.Contains("\"schemaVersion\": 1", json, StringComparison.Ordinal);
        Assert.Contains("\"kind\": \"gauge\"", json, StringComparison.Ordinal);
        Assert.Contains("\"layer\": \"desktop\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public void Corrupt_file_is_set_aside_and_no_widget_is_loaded()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(WidgetsPath, "{ pas du json");
        var store = new JsonWidgetStore(WidgetsPath);

        Assert.Empty(store.Load());
        Assert.NotNull(store.LastLoadProblem);
        Assert.Single(Directory.GetFiles(_directory, "widgets.json.corrompu-*"));
    }

    [Fact]
    public void Duplicate_identifiers_and_invalid_values_are_cleaned()
    {
        Directory.CreateDirectory(_directory);
        var id = Guid.NewGuid();
        File.WriteAllText(WidgetsPath, $$"""
            {
              "schemaVersion": 1,
              "widgets": [
                { "id": "{{id}}", "kind": "text", "name": "A", "scale": 50, "items": null },
                { "id": "{{id}}", "kind": "gauge", "name": "B" },
                null
              ]
            }
            """);

        var loaded = Assert.Single(new JsonWidgetStore(WidgetsPath).Load());

        Assert.Equal("A", loaded.Name);
        Assert.Equal(WidgetDefinition.MaxScale, loaded.Scale);
        Assert.Empty(loaded.Items);
    }
}
