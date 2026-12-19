using PcSensorStudio.Core.Formatting;
using PcSensorStudio.Core.Sensors;
using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.Core.Tests;

public class WidgetModelTests
{
    private static SensorReading Reading(string unit, double value, double maximum) => new(
        new ReadingKey(1, 0, 1),
        0,
        SensorReadingType.Other,
        "Test",
        "Test",
        unit,
        SensorCategory.Other,
        value,
        0,
        maximum,
        value);

    [Theory]
    [InlineData("%", 37, 80, 0, 100)]
    [InlineData("°C", 67, 72, 0, 100)]
    [InlineData("°C", 95, 104, 0, 200)]
    [InlineData("W", 52.95, 52.95, 0, 100)]
    [InlineData("MHz", 1316, 2001, 0, 2500)]
    public void Gauge_scale_depends_on_unit_and_observed_maximum(string unit, double value, double maximum, double expectedMin, double expectedMax)
    {
        var (min, max) = GaugeRange.For(Reading(unit, value, maximum));

        Assert.Equal(expectedMin, min);
        Assert.Equal(expectedMax, max);
    }

    [Fact]
    public void Gauge_scale_set_by_user_wins()
    {
        Assert.Equal((20.0, 90.0), GaugeRange.For(Reading("°C", 50, 60), 20, 90));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-5, 1)]
    [InlineData(0.7, 1)]
    [InlineData(1.5, 2)]
    [InlineData(250, 250)]
    [InlineData(251, 500)]
    [InlineData(1150, 2000)]
    [InlineData(double.NaN, 1)]
    public void Nice_ceiling_rounds_up_to_a_readable_value(double value, double expected)
    {
        Assert.Equal(expected, GaugeRange.NiceCeiling(value), 6);
    }

    [Theory]
    [InlineData(50, 0, 100, 0.5)]
    [InlineData(-10, 0, 100, 0)]
    [InlineData(150, 0, 100, 1)]
    [InlineData(double.NaN, 0, 100, 0)]
    [InlineData(5, 10, 10, 0)]
    public void Gauge_fraction_is_clamped(double value, double min, double max, double expected)
    {
        Assert.Equal(expected, GaugeRange.Fraction(value, min, max), 6);
    }

    [Theory]
    [InlineData(1150.95, "KB/s", 1.124, "MB/s")]
    [InlineData(999, "KB/s", 999, "KB/s")]
    [InlineData(2_000_000, "KB/s", 1.907, "GB/s")]
    [InlineData(2430.79, "MB", 2.374, "GB")]
    [InlineData(18468, "MB", 18.035, "GB")]
    [InlineData(4_194_304, "MB", 4, "TB")]
    [InlineData(61.6, "°C", 61.6, "°C")]
    public void Humanize_converts_to_a_readable_unit(double value, string unit, double expectedValue, string expectedUnit)
    {
        var (converted, convertedUnit) = ValueFormatter.Humanize(value, unit);

        Assert.Equal(expectedUnit, convertedUnit);
        Assert.Equal(expectedValue, converted, 3);
    }

    [Fact]
    public void Humanize_leaves_missing_values_alone()
    {
        var (value, unit) = ValueFormatter.Humanize(double.NaN, "KB/s");

        Assert.True(double.IsNaN(value));
        Assert.Equal("KB/s", unit);
    }

    [Fact]
    public void Widget_definition_is_normalized()
    {
        var definition = new WidgetDefinition
        {
            Kind = (WidgetKind)42,
            Layer = (WidgetLayer)42,
            Name = "   ",
            Scale = 12,
            Opacity = 0,
            Items = null!,
        }.Normalize();

        Assert.Equal(WidgetKind.Text, definition.Kind);
        Assert.Equal(WidgetLayer.Desktop, definition.Layer);
        Assert.Equal("Widget", definition.Name);
        Assert.Equal(WidgetDefinition.MaxScale, definition.Scale);
        Assert.Equal(0.2, definition.Opacity);
        Assert.Empty(definition.Items);
    }

    [Fact]
    public void Invalid_scale_falls_back_to_normal_size()
    {
        Assert.Equal(1.0, new WidgetDefinition { Scale = double.NaN }.Normalize().Scale);
        Assert.Equal(WidgetDefinition.MinScale, new WidgetDefinition { Scale = 0.1 }.Normalize().Scale);
    }

    [Fact]
    public void New_widget_goes_to_the_top_center_of_an_empty_screen()
    {
        var work = new PixelRect(0, 0, 2560, 1392);

        var (left, top) = WidgetPlacement.FindFreeSpot(work, 1000, 95, []);

        Assert.Equal(780, left);
        Assert.Equal(48, top);
    }

    [Fact]
    public void New_widget_never_overlaps_existing_ones()
    {
        var work = new PixelRect(0, 0, 2560, 1392);
        var occupied = new List<PixelRect> { new(780, 48, 1780, 143) };

        var (left, top) = WidgetPlacement.FindFreeSpot(work, 190, 200, occupied);
        var placed = new PixelRect(left, top, left + 190, top + 200);

        Assert.Equal(1185, left);
        Assert.True(placed.Top >= 143 + WidgetPlacement.Gap);
    }

    [Fact]
    public void Secondary_screen_with_negative_coordinates_is_supported()
    {
        var work = new PixelRect(-2560, 0, 0, 1392);

        var (left, top) = WidgetPlacement.FindFreeSpot(work, 200, 100, []);

        Assert.InRange(left, -2560, -200);
        Assert.Equal(48, top);
    }

    [Fact]
    public void Full_screen_falls_back_to_top_center()
    {
        var work = new PixelRect(0, 0, 1000, 600);
        var occupied = new List<PixelRect> { new(0, 0, 1000, 600) };

        Assert.Equal((400, 48), WidgetPlacement.FindFreeSpot(work, 200, 100, occupied));
    }
}
