using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.Core.Tests;

public class ScreenTrackingTests
{
    // Disposition réelle de la machine de développement : écran secondaire à gauche de l'écran principal.
    private static readonly PixelRect Primary = new(0, 0, 2560, 1440);
    private static readonly PixelRect Left = new(-2560, 0, 0, 1440);

    private static readonly PixelRect[] Both = [Primary, Left];
    private static readonly PixelRect[] PrimaryOnly = [Primary];

    private static PixelRect At(int left, int top) => new(left, top, left + 300, top + 120);

    [Theory]
    [InlineData(100, 100, true)]
    [InlineData(-2000, 300, true)]
    [InlineData(-30, 10, true)]      // à cheval sur les deux écrans
    [InlineData(2550, 1430, true)]   // coin visible sur l'écran principal
    [InlineData(2560, 100, false)]
    [InlineData(-2700, 100, false)]
    [InlineData(100, -45, false)]
    public void Corner_must_be_on_a_screen(int left, int top, bool expected)
    {
        Assert.Equal(expected, ScreenTracking.IsOnScreen(left, top, Both));
    }

    [Fact]
    public void Widget_in_place_is_left_alone()
    {
        Assert.Equal(ScreenAction.Keep, ScreenTracking.Decide(-2000, 300, At(-2000, 300), false, Both));
    }

    [Fact]
    public void Unplugged_screen_shows_widget_on_primary_without_forgetting_its_place()
    {
        // Windows a pu laisser la fenêtre hors écran ou la déplacer : dans les deux cas, affichage provisoire.
        Assert.Equal(ScreenAction.ShowOnPrimary, ScreenTracking.Decide(-2000, 300, At(-2000, 300), false, PrimaryOnly));
        Assert.Equal(ScreenAction.ShowOnPrimary, ScreenTracking.Decide(-2000, 300, At(500, 300), false, PrimaryOnly));
    }

    [Fact]
    public void Provisional_widget_stays_where_it_waits()
    {
        Assert.Equal(ScreenAction.Keep, ScreenTracking.Decide(-2000, 300, At(1130, 48), true, PrimaryOnly));
    }

    [Fact]
    public void Replugged_screen_brings_widget_back()
    {
        Assert.Equal(ScreenAction.ReturnToSaved, ScreenTracking.Decide(-2000, 300, At(1130, 48), true, Both));
    }

    [Fact]
    public void Widget_moved_by_windows_returns_to_its_place()
    {
        Assert.Equal(ScreenAction.ReturnToSaved, ScreenTracking.Decide(-2000, 300, At(0, 0), false, Both));
    }

    [Fact]
    public void Nothing_moves_while_no_screen_is_known()
    {
        Assert.Equal(ScreenAction.Keep, ScreenTracking.Decide(-2000, 300, At(-2000, 300), false, []));
    }

    [Fact]
    public void New_widget_off_screen_is_placed_on_primary()
    {
        Assert.Equal(ScreenAction.ShowOnPrimary, ScreenTracking.Decide(null, null, At(-5000, 0), false, Both));
        Assert.Equal(ScreenAction.Keep, ScreenTracking.Decide(null, null, At(10, 10), false, Both));
    }
}
