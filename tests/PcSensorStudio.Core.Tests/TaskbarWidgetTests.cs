using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.Core.Tests;

public class TaskbarWidgetTests
{
    // Deux écrans côte à côte, comme sur un PC réel : la barre principale, puis celle du second écran.
    private static readonly PixelRect[] Bars = [new(0, 1392, 2560, 1440), new(2560, 1392, 5120, 1440)];

    [Fact]
    public void Sans_place_choisie_le_widget_se_met_a_cote_de_l_horloge() =>
        Assert.Equal((2270 - 4 - 300, 1396), Find(0, null));

    [Fact]
    public void Sur_le_second_ecran_la_place_de_l_horloge_est_reservee_aussi() =>
        Assert.Equal((2560 + 2270 - 4 - 300, 1396), Find(1, null));

    [Fact]
    public void Plusieurs_widgets_se_rangent_les_uns_a_cote_des_autres()
    {
        var first = new PixelRect(1966, 1396, 2266, 1436);
        var second = new PixelRect(1700, 1396, 1962, 1436);

        // Un widget du bureau, au-dessus de la barre, ne prend pas de place dans la barre.
        var desktop = new PixelRect(1300, 900, 1690, 1300);

        Assert.Equal((1700 - 4 - 300, 1396), Find(0, null, second, desktop, first));

        // Ceux du premier écran ne prennent pas de place sur le second.
        Assert.Equal((2560 + 2270 - 4 - 300, 1396), Find(1, null, second, desktop, first));
    }

    [Theory]
    [InlineData(500, 0, 500)]
    [InlineData(500, 1, 3060)]
    [InlineData(3060, 0, 500)]
    [InlineData(3000, 1, 3000)]
    [InlineData(-100, 0, 0)]
    [InlineData(4950, 1, 4820)]
    [InlineData(9000, 0, 1966)]
    public void La_place_choisie_est_la_meme_dans_la_barre_de_chaque_ecran(int left, int bar, int expected) =>
        Assert.Equal((expected, 1396), Find(bar, (left, 1390)));

    [Theory]
    [InlineData(500, 0)]
    [InlineData(2500, 1)]
    [InlineData(9000, null)]
    public void La_barre_sous_la_souris_est_retrouvee(int left, int? bar) =>
        Assert.Equal(bar, TaskbarPlacement.BarAt(Bars, (left, 1390), 300));

    [Fact]
    public void Avec_deux_ecrans_superposes_la_barre_la_plus_proche_est_choisie()
    {
        PixelRect[] stacked = [new(0, 1392, 2560, 1440), new(0, -48, 2560, 0)];

        Assert.Equal(1, TaskbarPlacement.BarAt(stacked, (500, -40), 300));
        Assert.Equal((500, -44), TaskbarPlacement.Find(stacked, 1, 2270, (500, -40), 300, 40, []));
    }

    [Fact]
    public void Le_widget_reste_toujours_devant_la_barre()
    {
        var widget = (WidgetFactory.Create(WidgetKind.Taskbar, null) with { Layer = WidgetLayer.Desktop }).Normalize();

        Assert.Equal((WidgetKind.Taskbar, WidgetLayer.Topmost), (widget.Kind, widget.Layer));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(2, 2)]
    [InlineData(-3, 1)]
    public void L_ecran_choisi_est_garde(int saved, int expected) =>
        Assert.Equal(expected, (WidgetFactory.Create(WidgetKind.Taskbar, null) with { TaskbarScreen = saved }).Normalize().TaskbarScreen);

    [Fact]
    public void Un_nouveau_widget_va_sur_l_ecran_principal() =>
        Assert.Equal(1, WidgetFactory.Create(WidgetKind.Taskbar, null).TaskbarScreen);

    private static (int Left, int Top) Find(int bar, (int Left, int Top)? wanted, params PixelRect[] others) =>
        TaskbarPlacement.Find(Bars, bar, 2270, wanted, 300, 40, others);
}
