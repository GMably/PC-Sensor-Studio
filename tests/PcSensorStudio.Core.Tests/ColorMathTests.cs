using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.Core.Tests;

public class ColorMathTests
{
    [Theory]
    [InlineData("#4FD1E8", "#4FD1E8")]
    [InlineData("4fd1e8", "#4FD1E8")]
    [InlineData("  #a78bfa ", "#A78BFA")]
    [InlineData("#4DE", "#44DDEE")]
    [InlineData("f00", "#FF0000")]
    public void Typed_codes_are_normalized(string text, string expected)
    {
        Assert.True(ColorMath.TryParseHex(text, out var color));
        Assert.Equal(expected, color);
        Assert.True(WidgetAppearance.IsColor(color));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("#12345")]
    [InlineData("#1234567")]
    [InlineData("#GG0000")]
    [InlineData("rouge")]
    [InlineData("#-12345")]
    public void Invalid_codes_are_refused(string? text)
    {
        Assert.False(ColorMath.TryParseHex(text, out _));
    }

    [Theory]
    [InlineData("#FF0000", 0, 1, 1)]
    [InlineData("#00FF00", 120, 1, 1)]
    [InlineData("#0000FF", 240, 1, 1)]
    [InlineData("#FFFFFF", 0, 0, 1)]
    [InlineData("#000000", 0, 0, 0)]
    [InlineData("#808080", 0, 0, 0.50196)]
    public void Known_colors_convert_to_hue_saturation_value(string color, double hue, double saturation, double value)
    {
        var hsv = ColorMath.ToHsv(color);

        Assert.Equal(hue, hsv.Hue, 3);
        Assert.Equal(saturation, hsv.Saturation, 3);
        Assert.Equal(value, hsv.Value, 3);
    }

    [Fact]
    public void Every_color_survives_a_round_trip()
    {
        // Couleurs proposées, puis un échantillon régulier de tout l'espace des couleurs.
        var colors = WidgetAppearance.AccentColors.ToList();
        for (var r = 0; r <= 255; r += 17)
        {
            for (var g = 0; g <= 255; g += 51)
            {
                for (var b = 0; b <= 255; b += 85)
                {
                    colors.Add(ColorMath.ToHex((byte)r, (byte)g, (byte)b));
                }
            }
        }

        Assert.All(colors, color => Assert.Equal(color, ColorMath.ToHex(ColorMath.ToHsv(color))));
    }

    [Fact]
    public void Out_of_range_values_are_clamped()
    {
        Assert.Equal("#FF0000", ColorMath.ToHex(new Hsv(360, 1, 1)));
        Assert.Equal("#FF0000", ColorMath.ToHex(new Hsv(-360, 2, 5)));
        Assert.Equal("#000000", ColorMath.ToHex(new Hsv(double.NaN, double.NaN, double.NaN)));
    }
}
