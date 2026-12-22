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

    private static readonly TimeSpan Second = TimeSpan.FromSeconds(1);

    private static HistorySeries Series(int seconds, Func<int, double> value)
    {
        var series = new HistorySeries(3600);
        for (var s = 0; s < seconds; s++)
        {
            series.Add(T0.AddSeconds(s), value(s));
        }

        return series;
    }

    [Fact]
    public void Trace_moves_with_every_measure_even_when_points_summarize_many()
    {
        // 30 minutes en 100 intervalles de 18 s : la courbe doit avancer chaque seconde, sans changer de relief.
        var series = Series(2000, s => 50 + (30 * Math.Sin(s / 60.0)));
        var duration = TimeSpan.FromMinutes(30);

        var before = series.Trace(T0.AddSeconds(1990), duration, 100, Second);
        var after = series.Trace(T0.AddSeconds(1991), duration, 100, Second);

        Assert.Equal(1, before[^1].X, 9);
        Assert.Equal(1, after[^1].X, 9);
        Assert.Equal(series[1991].Value, after[^1].Y, 6);
        var middle = before.Single(p => p.X is >= 0.5 and < 0.51);
        Assert.Contains(after, p => Math.Abs(p.X - (middle.X - (1 / 1800.0))) < 1e-9 && Math.Abs(p.Y - middle.Y) < 1e-9);
    }

    [Fact]
    public void Trace_keeps_real_peaks_but_not_ordinary_noise()
    {
        // Valeur qui alterne entre 400 et 420, avec une seule chute à 100.
        var series = Series(1800, s => s == 905 ? 100 : s % 2 == 0 ? 400 : 420);

        var trace = series.Trace(T0.AddSeconds(1799), TimeSpan.FromMinutes(30), 100, Second);

        Assert.Single(trace, p => p.Y == 100);
        Assert.All(trace[..^2].Where(p => p.Y != 100), p => Assert.InRange(p.Y, 405, 415));
    }

    [Theory]
    [InlineData(60, 60)]
    [InlineData(1800, 100)]
    public void Trace_can_ignore_brief_zeros_but_keeps_lasting_ones(int seconds, int points)
    {
        // Vu avec HWiNFO : 0 image par seconde pendant une mesure, alors que le jeu tourne à 230.
        var series = Series(1800, s => s % 50 is 20 or 21 ? 0 : 230);
        var end = T0.AddSeconds(1799);
        var duration = TimeSpan.FromSeconds(seconds);

        Assert.Contains(series.Trace(end, duration, points, Second), p => p.Y < 230);
        Assert.All(series.Trace(end, duration, points, Second, ignoreBriefZeros: true), p => Assert.Equal(230, p.Y));

        // Dernière mesure à 0 : ignorée tant qu'elle ne dure pas.
        series.Add(end.AddSeconds(1), 0);
        Assert.Equal(230, series.Trace(end.AddSeconds(1), duration, points, Second, ignoreBriefZeros: true)[^1].Y);

        // Jeu fermé : la courbe descend bien à 0.
        for (var s = 2; s <= 30; s++)
        {
            series.Add(end.AddSeconds(s), 0);
        }

        Assert.Equal(0, series.Trace(end.AddSeconds(30), duration, points, Second, ignoreBriefZeros: true)[^1].Y);
    }

    [Fact]
    public void Trace_shows_every_measure_on_a_short_period()
    {
        // Mesures un peu irrégulières, comme en vrai : aucune n'est fusionnée ni inventée.
        var series = new HistorySeries(100);
        for (var s = 0; s < 60; s++)
        {
            series.Add(T0.AddSeconds(s * 1.013), s);
        }

        var trace = series.Trace(T0.AddSeconds(59 * 1.013), TimeSpan.FromSeconds(60), 60, Second);

        Assert.Equal(Enumerable.Range(0, 60).Select(i => (double)i), trace.Select(p => p.Y));
        Assert.Equal(trace.OrderBy(p => p.X), trace);
    }

    [Fact]
    public void Trace_is_interrupted_while_nothing_is_measured()
    {
        var series = Series(10, _ => 20);
        series.Add(T0.AddSeconds(38), 50);
        series.Add(T0.AddSeconds(41), 50);

        var trace = series.Trace(T0.AddSeconds(41), TimeSpan.FromSeconds(60), 60, Second);

        Assert.Single(trace, p => double.IsNaN(p.Y));
        Assert.Empty(new HistorySeries(5).Trace(T0, TimeSpan.FromSeconds(60), 60, Second));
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
