using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.Core.Tests;

public sealed class WidgetBlocksTests
{
    private static readonly PixelRect Second = new(-2560, 0, 0, 1440);
    private static readonly PixelRect Main = new(0, 0, 2560, 1440);

    private static readonly (PixelRect Frame, bool IsBackdrop)[] Desk =
    [
        (new PixelRect(-2559, 202, -1559, 414), true), // fond
        (new PixelRect(-2553, 219, -2229, 397), false), // date, posée sur le fond
        (new PixelRect(-1778, 348, -1566, 388), false), // volume, posé sur le fond
        (new PixelRect(300, 300, 500, 400), false), // seul sur l'autre écran
        (new PixelRect(-2500, 230, -2300, 300), true), // petit fond, posé sur le grand
    ];

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(4)]
    public void Un_fond_emmene_tout_ce_qui_est_pose_dessus(int grabbed) =>
        Assert.Equal([0, 1, 2, 4], WidgetBlocks.Around(grabbed, Desk));

    [Fact]
    public void Un_widget_sans_fond_est_seul() => Assert.Equal([3], WidgetBlocks.Around(3, Desk));

    [Fact]
    public void Le_cadre_d_un_bloc_contient_tous_ses_widgets() =>
        Assert.Equal(new PixelRect(-2559, 202, 500, 414), WidgetBlocks.Bounds([.. Desk.Select(d => d.Frame)]));

    [Fact]
    public void Un_widget_appartient_a_l_ecran_qui_en_montre_le_plus()
    {
        Assert.Equal(1, WidgetBlocks.ScreenOf(Desk[0].Frame, [Main, Second]));
        Assert.Equal(0, WidgetBlocks.ScreenOf(new PixelRect(-50, 0, 150, 100), [Main, Second]));
        Assert.Equal(1, WidgetBlocks.ScreenOf(new PixelRect(-2900, 0, -2700, 100), [Main, Second]));
    }

    [Theory]
    [InlineData(0, 0, -2560, 0)]
    [InlineData(1, 0, -1000, 0)]
    [InlineData(0.5, 0.5, -1780, 594)]
    [InlineData(1, 1, -1000, 1188)]
    public void Un_bloc_se_place_dans_les_coins_et_au_centre(double x, double y, int left, int top) =>
        Assert.Equal((left, top), WidgetBlocks.Place(Desk[0].Frame, new PixelRect(-2560, 0, 0, 1400), x, y));

    [Fact]
    public void Un_bloc_ne_sort_pas_de_l_ecran()
    {
        Assert.Equal((2360, 0), WidgetBlocks.KeepInside(2500, -40, 200, 100, Main));
        Assert.Equal((0, 0), WidgetBlocks.KeepInside(300, 50, 3000, 2000, Main));
    }

    [Fact]
    public void Un_bloc_garde_sa_place_en_changeant_d_ecran()
    {
        Assert.Equal((1, 202), WidgetBlocks.Carry(Desk[0].Frame, Second, Main, 1));
        Assert.Equal((2, 303), WidgetBlocks.Carry(Desk[0].Frame, Second, Main, 1.5));
        Assert.Equal((280, 202), WidgetBlocks.Carry(Desk[0].Frame with { Left = -1100, Right = -100 }, Second, new PixelRect(0, 0, 1280, 720), 1));
    }
}
