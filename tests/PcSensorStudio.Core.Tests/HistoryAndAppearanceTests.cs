using PcSensorStudio.Core.Configuration;
using PcSensorStudio.Core.History;
using PcSensorStudio.Core.Profiles;
using PcSensorStudio.Core.Sensors;
using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.Core.Tests;

public class HistoryAndAppearanceTests
{
    private static readonly DateTime T0 = new(2026, 12, 19, 20, 0, 0, DateTimeKind.Utc);

    private static readonly ReadingKey Key = new(1, 0, 7);

    private static SensorSnapshot Snapshot(double value) => new(
        [],
        [new SensorReading(Key, 0, SensorReadingType.Usage, "CPU", "Total CPU Usage", "%", SensorCategory.Cpu, value, 0, 100, 50)],
        1,
        new SourceInfo("HWiNFO", "2.1", null, DateTimeOffset.UnixEpoch, TimeSpan.Zero));

    [Fact]
    public void Ring_buffer_keeps_only_the_most_recent_items()
    {
        var buffer = new RingBuffer<int>(3);
        for (var i = 1; i <= 5; i++)
        {
            buffer.Add(i);
        }

        Assert.Equal(3, buffer.Count);
        Assert.Equal([3, 4, 5], [buffer[0], buffer[1], buffer[2]]);
        Assert.Throws<ArgumentOutOfRangeException>(() => buffer[3]);
    }

    [Fact]
    public void Series_ignores_undefined_values()
    {
        var series = new HistorySeries(10);
        series.Add(T0, double.NaN);
        series.Add(T0, double.PositiveInfinity);
        series.Add(T0, 42);

        Assert.Equal(1, series.Count);
        Assert.Equal(42f, series[0].Value);
    }

    [Fact]
    public void Resample_averages_each_interval_and_leaves_gaps_empty()
    {
        var series = new HistorySeries(100);
        // Mesures pendant les 10 premières secondes, puis rien (HWiNFO arrêté), puis à nouveau à la fin.
        for (var s = 0; s < 10; s++)
        {
            series.Add(T0.AddSeconds(s), s < 5 ? 10 : 30);
        }

        series.Add(T0.AddSeconds(38), 50);

        var points = series.Resample(T0, T0.AddSeconds(40), 4);

        Assert.Equal(20, points[0], 6);
        Assert.True(double.IsNaN(points[1]));
        Assert.True(double.IsNaN(points[2]));
        Assert.Equal(50, points[3], 6);
    }

    [Fact]
    public void Resample_can_keep_a_short_peak_instead_of_averaging_it_away()
    {
        var series = new HistorySeries(3600);
        for (var s = 0; s < 120; s++)
        {
            series.Add(T0.AddSeconds(s), s switch { 30 => 80, 95 => 2, _ => 20 });
        }

        var averages = series.Resample(T0, T0.AddSeconds(180), 3);
        var peaks = series.Resample(T0, T0.AddSeconds(180), 3, keepPeaks: true);

        Assert.Equal(21, averages[0], 6);
        Assert.Equal((80, 2), (peaks[0], peaks[1]));
        Assert.True(double.IsNaN(peaks[2]));

        // Une mesure par intervalle : la courbe passe exactement par les mesures.
        Assert.Equal([20, 80, 20], series.Resample(T0.AddSeconds(29), T0.AddSeconds(32), 3, keepPeaks: true));
    }

    [Fact]
    public void Range_covers_only_the_requested_period()
    {
        var series = new HistorySeries(100);
        series.Add(T0, 99);
        series.Add(T0.AddSeconds(30), 40);
        series.Add(T0.AddSeconds(60), 60);

        Assert.Equal((40, 60), series.Range(T0.AddSeconds(10)));
        Assert.Null(series.Range(T0.AddSeconds(61)));
    }

    [Fact]
    public void History_records_only_requested_readings_once_per_snapshot()
    {
        var history = new SensorHistory(capacity: 10);
        var snapshot = Snapshot(25);

        history.Record(snapshot, T0);
        Assert.Equal(0, history.SeriesCount);

        // Relevé demandé pour la première fois : il reçoit la mesure en cours, une seule fois.
        history.Request(Key);
        history.Record(snapshot, T0);
        history.Request(Key);
        history.Record(snapshot, T0.AddSeconds(1));

        Assert.Equal(1, history.Get(Key)!.Count);

        history.Request(Key);
        history.Record(Snapshot(35), T0.AddSeconds(2));
        Assert.Equal(2, history.Get(Key)!.Count);
    }

    [Fact]
    public void History_of_a_reading_no_longer_displayed_is_dropped()
    {
        var history = new SensorHistory(capacity: 10);
        history.Request(Key);
        history.Record(Snapshot(25), T0);

        history.Record(Snapshot(26), T0 + SensorHistory.Retention + TimeSpan.FromSeconds(1));

        Assert.Null(history.Get(Key));
    }

    [Theory]
    [InlineData("%", 3, 40, 0, 100)]
    [InlineData("°C", 40, 60, 30, 70)]
    [InlineData("°C", 45, 45, 42.5, 47.5)]
    [InlineData("W", 30, 87, 0, 100)]
    [InlineData("KB/s", 0, 1150, 0, 2000)]
    [InlineData("Yes/No", 0, 1, 0, 1)]
    public void Graph_scale_depends_on_unit_and_visible_values(string unit, double low, double high, double expectedMin, double expectedMax)
    {
        var (min, max) = GraphScale.For(unit, low, high);

        Assert.Equal(expectedMin, min, 6);
        Assert.Equal(expectedMax, max, 6);
    }

    [Fact]
    public void Graph_scale_always_contains_the_visible_values()
    {
        foreach (var unit in new[] { "°C", "MHz", "V", "RPM", "W", "MB" })
        {
            foreach (var (low, high) in new[] { (0.9, 1.4), (1200.0, 5400.0), (0.0, 0.0), (35.5, 35.6), (800.0, 3000.0) })
            {
                var (min, max) = GraphScale.For(unit, low, high);
                Assert.True(min <= low && max >= high && max > min, $"{unit} [{low}; {high}] → [{min}; {max}]");
            }
        }
    }

    [Theory]
    [InlineData("#4fd1e8", true)]
    [InlineData("#4FD1E8", true)]
    [InlineData("4FD1E8", false)]
    [InlineData("#4FD1E", false)]
    [InlineData("#GGGGGG", false)]
    [InlineData(null, false)]
    public void Accent_must_be_a_hexadecimal_color(string? color, bool expected)
    {
        Assert.Equal(expected, WidgetAppearance.IsColor(color));
    }

    [Fact]
    public void Appearance_is_normalized()
    {
        var appearance = new WidgetAppearance
        {
            Theme = (WidgetTheme)9,
            Accent = "#a78bfa",
            FontFamily = "  Bahnschrift\t ",
            BackgroundOpacity = 4,
            CornerRadius = -3,
        }.Normalize();

        Assert.Equal(WidgetTheme.Auto, appearance.Theme);
        Assert.Equal("#A78BFA", appearance.Accent);
        Assert.Equal("Bahnschrift", appearance.FontFamily);
        Assert.Equal(1, appearance.BackgroundOpacity);
        Assert.Equal(0, appearance.CornerRadius);
        Assert.Null((new WidgetAppearance { Accent = "rouge" }).Normalize().Accent);
    }

    [Theory]
    [InlineData(60)]
    [InlineData(300)]
    [InlineData(600)]
    [InlineData(900)]
    [InlineData(1800)]
    [InlineData(3600)]
    public void Offered_history_durations_are_kept_and_fit_in_memory(int seconds)
    {
        Assert.Contains(seconds, WidgetDefinition.HistoryDurations);
        Assert.Equal(seconds, new WidgetDefinition { HistorySeconds = seconds }.Normalize().HistorySeconds);
        Assert.True(seconds <= SensorHistory.DefaultCapacity);
    }

    [Fact]
    public void Widget_settings_from_a_file_are_cleaned()
    {
        var definition = new WidgetDefinition
        {
            Name = new string('x', 200) + "\u0007",
            HistorySeconds = 123,
            GaugeMinimum = 50,
            GaugeMaximum = 10,
            Appearance = null!,
            Items = Enumerable.Range(0, 100)
                .Select(i => new WidgetItem { Sensor = $"F0000300:0:{i:X8}", Label = "  ", Display = (WidgetItemDisplay)7 })
                .ToList(),
        }.Normalize();

        Assert.Equal(WidgetDefinition.MaxTextLength, definition.Name.Length);
        Assert.Equal(300, definition.HistorySeconds);
        Assert.Equal(50, definition.GaugeMinimum);
        Assert.Null(definition.GaugeMaximum);
        Assert.Equal(new WidgetAppearance(), definition.Appearance);
        Assert.Equal(WidgetDefinition.MaxItems, definition.Items.Count);
        Assert.All(definition.Items, i => Assert.Null(i.Label));
        Assert.All(definition.Items, i => Assert.Equal(WidgetItemDisplay.Value, i.Display));
    }

    [Fact]
    public void Every_widget_kind_can_be_created_without_data()
    {
        foreach (var kind in Enum.GetValues<WidgetKind>())
        {
            var widget = WidgetFactory.Create(kind, null);

            Assert.Equal(kind, widget.Kind);
            Assert.False(string.IsNullOrWhiteSpace(widget.Name));
            Assert.Equal(widget.Name, widget.Normalize().Name);
        }
    }

    [Fact]
    public void Profile_is_normalized_and_widgets_get_new_identifiers()
    {
        var widget = new WidgetDefinition { Kind = WidgetKind.Text, Name = "A" };
        var profile = new WidgetProfile
        {
            Name = " ",
            Theme = (AppTheme)5,
            Widgets = [.. Enumerable.Repeat(widget, WidgetProfile.MaxWidgets + 10), null!],
        }.Normalize();

        Assert.Equal("Profil", profile.Name);
        Assert.Null(profile.Theme);
        Assert.Equal(WidgetProfile.MaxWidgets, profile.Widgets.Count);

        var instances = profile.InstantiateWidgets();
        Assert.Equal(instances.Count, instances.Select(w => w.Id).Distinct().Count());
        Assert.DoesNotContain(instances, w => w.Id == widget.Id);
    }

    [Fact]
    public void Ready_made_profiles_exist_even_without_data()
    {
        var templates = ProfileTemplates.Create(null);

        Assert.Equal(["Minimaliste", "Monitoring complet", "Gaming", "Bureau", "Températures"], templates.Select(t => t.Name));
        Assert.All(templates, t => Assert.NotEmpty(t.Widgets));
        Assert.All(templates, t => Assert.Equal(t.Description, t.Normalize().Description));
        Assert.All(templates.SelectMany(t => t.Widgets).SelectMany(w => w.Items), i => Assert.Equal(WidgetItemKind.Clock, i.Kind));
    }
}
