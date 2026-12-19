using PcSensorStudio.Core.Configuration;
using PcSensorStudio.Core.Sensors;

namespace PcSensorStudio.Core.Tests;

public class ReadingKeyTests
{
    [Fact]
    public void Text_form_round_trips()
    {
        var key = new ReadingKey(0xF0000300, 2, 0x07000000);

        Assert.Equal("F0000300:2:07000000", key.ToString());
        Assert.True(ReadingKey.TryParse(key.ToString(), out var parsed));
        Assert.Equal(key, parsed);
        Assert.Equal(new DeviceKey(0xF0000300, 2), parsed.Device);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("F0000300:2")]
    [InlineData("ZZ:2:07000000")]
    [InlineData("F0000300:-1:07000000")]
    public void Invalid_text_is_rejected(string? text)
    {
        Assert.False(ReadingKey.TryParse(text, out _));
    }

    [Theory]
    [InlineData(10, AppSettings.MinRefreshIntervalMs)]
    [InlineData(1000, 1000)]
    [InlineData(999_999, AppSettings.MaxRefreshIntervalMs)]
    public void Settings_refresh_interval_is_normalized(int requested, int expected)
    {
        var settings = new AppSettings { RefreshIntervalMs = requested }.Normalize();

        Assert.Equal(expected, settings.RefreshIntervalMs);
    }

    [Fact]
    public void Unknown_theme_falls_back_to_dark()
    {
        var settings = new AppSettings { Theme = (AppTheme)42 }.Normalize();

        Assert.Equal(AppTheme.Dark, settings.Theme);
    }
}
