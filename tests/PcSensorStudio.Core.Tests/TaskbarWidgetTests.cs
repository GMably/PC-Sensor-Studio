using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.Core.Tests;

public class TaskbarWidgetTests
{
    // Deux écrans côte à côte, comme sur un PC réel : la barre principale, puis celle du second écran.
    private static readonly PixelRect[] Bars = [new(0, 1392, 2560, 1440), new(2560, 1392, 5120, 1440)];

    [Fact]
    public void Sans_place_choisie_le_widget_se_met_a_cote_de_l_horloge() =>
        Assert.Equal((0, 2270 - 4 - 300, 1396), Find(null));

    [Fact]
    public void Plusieurs_widgets_se_rangent_les_uns_a_cote_des_autres()
    {
        var first = new PixelRect(1966, 1396, 2266, 1436);
        var second = new PixelRect(1700, 1396, 1962, 1436);

        // Un widget du bureau, au-dessus de la barre, ne prend pas de place dans la barre.
        var desktop = new PixelRect(1300, 900, 1690, 1300);

        Assert.Equal((0, 1700 - 4 - 300, 1396), Find(null, second, desktop, first));
    }

    [Theory]
    [InlineData(500, 1390, 0, 500)]
    [InlineData(3000, 1390, 1, 3000)]
    [InlineData(-100, 1390, 0, 0)]
    [InlineData(4950, 1390, 1, 4820)]
    [InlineData(9000, 1390, 0, 1966)]
    public void La_place_choisie_reste_dans_la_barre_de_son_ecran(int left, int top, int bar, int expected) =>
        Assert.Equal((bar, expected, 1396), Find((left, top)));

    [Fact]
    public void Avec_deux_ecrans_superposes_la_barre_la_plus_proche_est_choisie()
    {
        PixelRect[] stacked = [new(0, 1392, 2560, 1440), new(0, -48, 2560, 0)];

        Assert.Equal((1, 500, -44), TaskbarPlacement.Find(stacked, 2270, (500, -40), 300, 40, []));
    }

    [Fact]
    public void Le_widget_reste_toujours_devant_la_barre()
    {
        var widget = (WidgetFactory.Create(WidgetKind.Taskbar, null) with { Layer = WidgetLayer.Desktop }).Normalize();

        Assert.Equal((WidgetKind.Taskbar, WidgetLayer.Topmost), (widget.Kind, widget.Layer));
    }

    private static (int Bar, int Left, int Top) Find((int Left, int Top)? wanted, params PixelRect[] others) =>
        TaskbarPlacement.Find(Bars, 2270, wanted, 300, 40, others);
}
