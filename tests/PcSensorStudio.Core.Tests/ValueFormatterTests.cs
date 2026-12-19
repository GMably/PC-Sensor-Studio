using System.Globalization;
using PcSensorStudio.Core.Formatting;

namespace PcSensorStudio.Core.Tests;

public class ValueFormatterTests
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    [Theory]
    [InlineData(45.318, "°C", "45,3")]
    [InlineData(56.24, "%", "56,2")]
    [InlineData(0.8964, "V", "0,896")]
    [InlineData(4274.535, "MHz", "4\u202F275")]
    [InlineData(1450, "RPM", "1\u202F450")]
    [InlineData(5.662, "W", "5,7")]
    [InlineData(18206, "MB", "18\u202F206")]
    [InlineData(259.697, "KB/s", "259,7")]
    [InlineData(1.234, "inconnue", "1,23")]
    [InlineData(12.34, "inconnue", "12,3")]
    [InlineData(1234.5, "inconnue", "1\u202F235")]
    public void Formats_by_unit(double value, string unit, string expected)
    {
        Assert.Equal(expected, ValueFormatter.FormatValue(value, unit, French));
    }

    [Fact]
    public void Yes_no_readings_are_translated_and_have_no_unit()
    {
        Assert.Equal("Oui", ValueFormatter.FormatValue(1, "Yes/No", French));
        Assert.Equal("Non", ValueFormatter.FormatValue(0, "Yes/No", French));
        Assert.Equal(string.Empty, ValueFormatter.FormatUnit("Yes/No"));
        Assert.Equal("°C", ValueFormatter.FormatUnit("°C"));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Invalid_values_are_shown_as_unavailable(double value)
    {
        Assert.Equal(ValueFormatter.Unavailable, ValueFormatter.FormatValue(value, "°C", French));
    }

    [Fact]
    public void Negative_zero_is_not_displayed()
    {
        Assert.Equal("0,0", ValueFormatter.FormatValue(-0.01, "°C", French));
    }
}
