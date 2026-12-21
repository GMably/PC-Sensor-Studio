using PcSensorStudio.Core.Configuration;
using PcSensorStudio.Core.Profiles;
using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.Core.Tests;

public class CustomThemeTests
{
    [Fact]
    public void Contrast_follows_wcag()
    {
        Assert.Equal(21, ColorMath.Contrast("#000000", "#FFFFFF"), 2);
        Assert.Equal(1, ColorMath.Contrast("#4FD1E8", "#4FD1E8"), 6);
        Assert.Equal("#808080", ColorMath.Mix("#000000", "#FFFFFF", 0.5));
    }

    [Theory]
    [InlineData("#0B1120", AppTheme.Dark)]
    [InlineData("#FFF0F5", AppTheme.Light)]
    public void Base_theme_follows_the_background(string background, AppTheme expected) =>
        Assert.Equal(expected, new CustomTheme { Background = background }.Base);

    [Theory]
    [InlineData(AppTheme.Dark)]
    [InlineData(AppTheme.Light)]
    public void Starting_colors_are_readable(AppTheme theme)
    {
        var custom = CustomTheme.From(theme);

        Assert.Equal(theme, custom.Base);
        Assert.True(custom.TextContrast >= CustomTheme.MinContrast);
    }

    [Fact]
    public void Unreadable_text_can_be_fixed()
    {
        var theme = new CustomTheme { Text = "#0B1120" };

        Assert.True(theme.TextContrast < CustomTheme.MinContrast);
        Assert.True(theme.WithReadableText().TextContrast >= CustomTheme.MinContrast);
    }

    [Fact]
    public void Invalid_values_are_repaired()
    {
        var theme = new CustomTheme { Id = Guid.Empty, Name = " ", Background = "rouge", Text = null! }.Normalize();

        Assert.NotEqual(Guid.Empty, theme.Id);
        Assert.Equal(CustomTheme.DefaultName, theme.Name);
        Assert.Equal("#0B1120", theme.Background);
        Assert.Equal("#EEF2FA", theme.Text);
    }

    [Fact]
    public void Settings_add_replace_and_remove_themes()
    {
        var theme = new CustomTheme { Name = "Rose", Background = "#FFF0F5" };
        var settings = new AppSettings().WithTheme(theme).WithTheme(theme with { Name = "Rose 2" }).Normalize();

        Assert.Equal("Rose 2", Assert.Single(settings.CustomThemes).Name);
        Assert.Equal(theme.Id, settings.FindActiveCustomTheme()?.Id);
        Assert.Equal(AppTheme.Light, settings.Theme);

        var builtIn = settings.WithTheme(AppTheme.Dark).Normalize();
        Assert.Null(builtIn.FindActiveCustomTheme());
        Assert.Single(builtIn.CustomThemes);

        var removed = (settings with { CustomThemes = [] }).Normalize();
        Assert.Null(removed.ActiveCustomTheme);
        Assert.Equal(AppTheme.Light, removed.Theme);
    }

    [Fact]
    public void Profile_keeps_its_custom_theme()
    {
        var theme = new CustomTheme { Name = "Forêt", Button = "3fcf7a" };

        var profile = new WidgetProfile { Name = "Jeux", CustomTheme = theme }.Normalize();

        Assert.Equal(theme with { Button = "#3FCF7A" }, profile.CustomTheme);
    }
}
