using System.Globalization;
using PcSensorStudio.Core.Formatting;
using PcSensorStudio.Core.Sensors;
using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.Core.Tests;

public class GraphsAndSimulationTests
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    private static readonly SourceInfo Source = new("Test", "1", null, DateTimeOffset.UnixEpoch, TimeSpan.Zero);

    private static SensorReading Reading(uint id, string label, string unit, double value, SensorCategory category, int device = 0, double maximum = 0) =>
        new(new ReadingKey(1, (uint)device, id), device, SensorReadingType.Other, label, label, unit, category, value, 0, maximum, value);

    private static SensorSnapshot Snapshot(params SensorReading[] readings) => new(
        [
            new SensorDevice(0, new DeviceKey(1, 0), "Mémoire", "Memory", SensorCategory.Memory),
            new SensorDevice(1, new DeviceKey(1, 1), "Carte", "dGPU [#0]: AMD Radeon RX 7900 XT", SensorCategory.Gpu),
        ],
        readings,
        7,
        Source);

    private static double? VideoMemory(string device) => device.Contains("RX 7900 XT", StringComparison.Ordinal) ? 20464 : null;

    [Fact]
    public void Video_memory_is_compared_to_the_memory_of_the_card()
    {
        var used = Reading(1, "GPU D3D Memory Dedicated", "MB", 3400, SensorCategory.Gpu, device: 1);
        var snapshot = Snapshot(used);

        var capacity = MemoryCapacity.For(snapshot, used, VideoMemory);

        Assert.Equal(20464, capacity);
        Assert.Equal((0, 20464), GraphScale.For("MB", 3300, 3400, capacity));

        // Sans la capacité, l'échelle s'arrêtait à 5 000 : 3 400 Mo paraissaient presque aussi hauts que 68 %.
        Assert.Equal((0, 5000), GraphScale.For("MB", 3300, 3400));
    }

    [Fact]
    public void System_memory_is_used_plus_available()
    {
        var used = Reading(1, "Physical Memory Used", "MB", 22000, SensorCategory.Memory);
        var snapshot = Snapshot(used, Reading(2, "Physical Memory Available", "MB", 10000, SensorCategory.Memory));

        Assert.Equal(32000, MemoryCapacity.For(snapshot, used));
        Assert.Null(MemoryCapacity.For(Snapshot(used), used));
    }

    [Fact]
    public void Other_quantities_have_no_capacity()
    {
        var load = Reading(1, "Physical Memory Load", "%", 68, SensorCategory.Memory);
        var shared = Reading(2, "GPU D3D Memory Dynamic", "MB", 300, SensorCategory.Gpu, device: 1);
        var unknownCard = Reading(3, "GPU D3D Memory Dedicated", "MB", 300, SensorCategory.Gpu, device: 0);

        var snapshot = Snapshot(load, shared, unknownCard);
        Assert.All(snapshot.Readings, r => Assert.Null(MemoryCapacity.For(snapshot, r, VideoMemory)));
    }

    [Fact]
    public void Absurd_memory_values_do_not_leave_the_graph()
    {
        // Certaines cartes AMD annoncent plus de 170 000 Mo utilisés : l'échelle suit alors la valeur.
        var (minimum, maximum) = GraphScale.For("MB", 0, 170000, 20464);
        Assert.True(minimum == 0 && maximum >= 170000);
    }

    [Theory]
    [InlineData(null, null, 0, 100)]
    [InlineData(null, 50.0, 0, 50)]
    [InlineData(20.0, null, 20, 100)]
    [InlineData(20.0, 40.0, 20, 40)]
    [InlineData(40.0, 20.0, 0, 100)]
    [InlineData(200.0, null, 0, 100)]
    public void Chosen_bounds_replace_the_automatic_ones_when_they_make_sense(double? low, double? high, double expectedLow, double expectedHigh) =>
        Assert.Equal((expectedLow, expectedHigh), GraphScale.Override((0, 100), low, high));

    [Fact]
    public void A_chosen_bound_gives_way_only_when_values_stay_beyond_it()
    {
        double[] Fps(int high) => [.. Enumerable.Repeat(200.0, 100 - high), .. Enumerable.Repeat(413.0, high)];

        // Jeu à 413 images par seconde avec une échelle de 0 à 240 : la courbe resterait collée en haut.
        Assert.Equal((0, 500), GraphScale.Override((0, 500), 0, 240, Fps(90)));

        // Quelques pics isolés, ou un dépassement infime : l'échelle choisie est gardée.
        Assert.Equal((0, 240), GraphScale.Override((0, 500), 0, 240, Fps(5)));
        Assert.Equal((0, 240), GraphScale.Override((0, 250), 0, 240, [241, 241, 241]));
        Assert.Equal((0, 240), GraphScale.Override((0, 250), 0, 240, []));
    }

    [Fact]
    public void Graph_style_is_normalized()
    {
        var element = new PanelElement { FillOpacity = 7, ScaleMinimum = double.NaN, ScaleMaximum = 240 }.Normalize();

        Assert.Equal(1, element.FillOpacity);
        Assert.Null(element.ScaleMinimum);
        Assert.Equal(240, element.ScaleMaximum);
        Assert.Equal(PanelElement.DefaultFillOpacity, new PanelElement { FillOpacity = double.NaN }.Normalize().FillOpacity);
    }

    [Theory]
    [InlineData("%", 0, 100)]
    [InlineData("°C", 30, 95)]
    [InlineData("FPS", 30, 165)]
    [InlineData("ms", 6, 33)]
    [InlineData("W", 0, 250)]
    public void Simulated_values_cover_a_plausible_range(string unit, double minimum, double maximum)
    {
        var reading = Reading(5, "Capteur", unit, 0, SensorCategory.Gpu, maximum: 250);
        var values = SensorSimulator.Series(reading, null, 2000, 2000);

        Assert.All(values, v => Assert.InRange(v, minimum, maximum));
        Assert.True(values.Max() - values.Min() > (maximum - minimum) * 0.8);

        // Comme un vrai capteur : un relief continu la plupart du temps, avec des pics isolés de temps en temps.
        var jumps = values.Zip(values.Skip(1), (a, b) => Math.Abs(a - b) / (maximum - minimum)).Order().ToArray();
        Assert.InRange(jumps[jumps.Length / 2], 0.01, 0.08);
        Assert.InRange(jumps.Count(j => j > 0.15), jumps.Length / 50, jumps.Length / 5);
        Assert.True(jumps[^1] < 0.5);
    }

    [Fact]
    public void Simulated_graph_ends_on_the_simulated_value_and_moves_one_point_at_a_time()
    {
        var reading = Reading(5, "Total CPU Usage", "%", 12, SensorCategory.Cpu);
        var before = SensorSimulator.Series(reading, null, 40, 20);
        var after = SensorSimulator.Series(reading, null, 41, 20);

        Assert.Equal(before[1..], after[..^1]);
        var snapshot = SensorSimulator.Next(Snapshot(reading), 41, (_, _) => null);
        Assert.Equal(after[^1], snapshot.Readings[0].Value);
    }

    [Fact]
    public void Simulation_keeps_the_sensors_and_never_changes_the_real_ones()
    {
        var real = Snapshot(Reading(1, "A", "%", 12, SensorCategory.Cpu), Reading(2, "B", "Yes/No", 0, SensorCategory.Cpu), Reading(3, "C", "RPM", double.NaN, SensorCategory.Cpu, maximum: double.NaN));
        var simulated = SensorSimulator.Next(real, 3, (_, _) => null);

        Assert.Equal(12, real.Readings[0].Value);
        Assert.Equal(real.LayoutVersion, simulated.LayoutVersion);
        Assert.Equal(real.Readings.Select(r => r.Key), simulated.Readings.Select(r => r.Key));
        Assert.All(simulated.Readings, r => Assert.True(double.IsFinite(r.Value)));
        Assert.True(simulated.Readings[1].Value is 0 or 1);
    }

    [Theory]
    [InlineData("14", 14)]
    [InlineData("14,5 px", 14.5)]
    [InlineData(" 14.5px ", 14.5)]
    [InlineData("85 %", 85)]
    [InlineData("-2 560", -2560)]
    [InlineData("1\u202F200", 1200)]
    [InlineData(",5", 0.5)]
    public void Numbers_are_read_with_or_without_their_unit(string text, double expected)
    {
        Assert.True(NumberInput.TryParse(text, out var value));
        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("grand")]
    [InlineData("12 34,5,6")]
    [InlineData("12 px 3")]
    public void Unreadable_numbers_are_refused(string? text) => Assert.False(NumberInput.TryParse(text, out _));

    [Fact]
    public void Arrows_change_the_number_and_keep_the_unit()
    {
        Assert.Equal("15,5 px", NumberInput.Nudge("14,5 px", 1, French));
        Assert.Equal("-11", NumberInput.Nudge("-1", -10, French));
        Assert.Equal("grand", NumberInput.Nudge("grand", 1, French));
    }
}
