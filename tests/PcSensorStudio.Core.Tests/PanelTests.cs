using System.Globalization;
using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.Core.Tests;

public class PanelTests
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    /// <summary>Texte avec des espaces ordinaires (le français sépare les milliers par une espace insécable fine).</summary>
    private static string Plain(string text) => text.Replace('\u202F', ' ').Replace('\u00A0', ' ');

    [Fact]
    public void Sensor_text_surrounds_the_value_with_its_affixes()
    {
        var element = new PanelElement { Prefix = "CPU: ", Suffix = " /", Decimals = 0 };

        Assert.Equal("CPU: 13 % /", PanelText.ForSensor(element, 13.4, "%", French));
        Assert.Equal("CPU: 13 /", PanelText.ForSensor(element with { ShowUnit = false }, 13.4, "%", French));
    }

    [Fact]
    public void Missing_value_is_never_invented()
    {
        var element = new PanelElement { Prefix = "CPU: ", Decimals = 0 };

        Assert.Equal("CPU: —", PanelText.ForSensor(element, null, "%", French));
        Assert.Equal("CPU: —", PanelText.ForSensor(element, double.NaN, "%", French));
    }

    [Fact]
    public void Unit_of_the_sensor_can_be_kept()
    {
        Assert.Equal("17,6 GB", PanelText.ForSensor(new PanelElement(), 18007, "MB", French));
        Assert.Equal("18 007 MB", Plain(PanelText.ForSensor(new PanelElement { KeepUnit = true }, 18007, "MB", French)));
    }

    [Fact]
    public void Decimals_do_not_apply_to_yes_or_no()
    {
        Assert.Equal("Oui", PanelText.ForSensor(new PanelElement { Decimals = 2 }, 1, "Yes/No", French));
    }

    [Theory]
    [InlineData("dddd", PanelTextCase.Capitalized, "Lundi")]
    [InlineData("dddd", PanelTextCase.Normal, "lundi")]
    [InlineData("dddd", PanelTextCase.Upper, "LUNDI")]
    [InlineData("d MMMM, yyyy", PanelTextCase.Capitalized, "21 Décembre, 2026")]
    [InlineData("HH:mm", PanelTextCase.Capitalized, "20:48")]
    [InlineData("d", PanelTextCase.Capitalized, "21")]
    [InlineData(null, PanelTextCase.Capitalized, "20:48")]
    [InlineData("%", PanelTextCase.Capitalized, "%")]
    public void Clock_follows_the_chosen_format(string? format, PanelTextCase textCase, string expected)
    {
        var element = new PanelElement { Format = format, TextCase = textCase };

        Assert.Equal(expected, PanelText.ForClock(element, new DateTime(2026, 12, 21, 20, 48, 5), French));
    }

    [Theory]
    [InlineData("pt-BR", "dddd", "Segunda-feira")]
    [InlineData("pt-BR", "d 'de' MMMM 'de' yyyy", "21 de Dezembro de 2026")]
    [InlineData("es-ES", "d 'de' MMMM 'de' yyyy", "21 de Diciembre de 2026")]
    [InlineData("de-DE", "d. MMMM yyyy", "21. Dezember 2026")]
    [InlineData("ru-RU", "d MMMM yyyy", "21 Декабря 2026")]
    public void Clock_capitals_suit_the_language(string culture, string format, string expected)
    {
        var element = new PanelElement { Format = format, TextCase = PanelTextCase.Capitalized };

        Assert.Equal(expected, PanelText.ForClock(element, new DateTime(2026, 12, 21, 20, 48, 5), CultureInfo.GetCultureInfo(culture)));
    }

    [Fact]
    public void Element_is_normalized_but_keeps_the_spaces_of_its_affixes()
    {
        var element = new PanelElement
        {
            X = double.NaN,
            FontSize = 900,
            Width = -4,
            Decimals = 12,
            Color = "rouge",
            Prefix = "CPU: \n",
            Suffix = string.Empty,
            Tone = (PanelTone)42,
        }.Normalize();

        Assert.Equal(0, element.X);
        Assert.Equal(PanelElement.MaxFontSize, element.FontSize);
        Assert.Equal(PanelElement.MinLength, element.Width);
        Assert.Equal(PanelElement.MaxDecimals, element.Decimals);
        Assert.Null(element.Color);
        Assert.Equal("CPU: ", element.Prefix);
        Assert.Null(element.Suffix);
        Assert.Equal(PanelTone.Primary, element.Tone);
    }

    [Fact]
    public void Elements_without_a_place_go_below_the_others_and_the_panel_grows()
    {
        var panel = new WidgetDefinition
        {
            Kind = WidgetKind.Panel,
            Width = 200,
            Height = 60,
            Items =
            [
                new WidgetItem { Label = "Placé", Panel = new PanelElement { X = 50, Y = 20, FontSize = 20 } },
                new WidgetItem { Label = "Temp." },
                new WidgetItem { Label = "Courbe", Display = WidgetItemDisplay.Graph },
            ],
        }.Normalize();

        Assert.Equal(50, panel.Items[0].Panel!.X);
        Assert.Equal("Temp.: ", panel.Items[1].Panel!.Prefix);
        Assert.True(panel.Items[1].Panel!.Y >= 47);
        Assert.True(panel.Items[2].Panel!.Y > panel.Items[1].Panel!.Y);
        Assert.True(panel.Height >= panel.Items[2].Panel!.Y + panel.Items[2].Panel!.Height);

        // Une seconde normalisation (à chaque enregistrement) ne déplace plus rien.
        var again = panel.Normalize();
        Assert.Equal(panel.Height, again.Height);
        Assert.Equal(panel.Items, again.Items);
    }

    [Fact]
    public void Shrinking_a_panel_does_not_move_its_elements()
    {
        var panel = new WidgetDefinition
        {
            Kind = WidgetKind.Panel,
            Width = 50,
            Items = [new WidgetItem { Panel = new PanelElement { X = 212, Y = 40 } }],
        }.Normalize();

        Assert.Equal(212, panel.Items[0].Panel!.X);
    }

    [Fact]
    public void Backdrop_is_an_empty_rectangle_that_never_behaves_like_a_window()
    {
        var backdrop = new WidgetDefinition
        {
            Kind = WidgetKind.Backdrop,
            Width = 1002,
            Height = 3,
            Scale = 2,
            Layer = WidgetLayer.Normal,
            Items = [WidgetItem.Clock()],
        }.Normalize();

        Assert.Equal(1002, backdrop.Width);
        Assert.Equal(PanelLayout.MinHeight, backdrop.Height);
        Assert.Equal(1, backdrop.Scale);
        Assert.Equal(WidgetLayer.Desktop, backdrop.Layer);
        Assert.Empty(backdrop.Items);
    }

    [Fact]
    public void New_panels_have_the_same_background_as_other_widgets()
    {
        var empty = PanelFactory.Create(PanelTemplate.Empty);
        var date = PanelFactory.Create(PanelTemplate.DateTime);

        Assert.Empty(empty.Items);
        Assert.Equal(3, date.Items.Count);
        Assert.Equal(new WidgetAppearance(), empty.Appearance);
        Assert.Equal(new WidgetAppearance(), date.Appearance);
    }

    [Theory]
    [InlineData(103, 50, 100, 100.0)] // bord gauche sur un bord
    [InlineData(147, 50, 150, 200.0)] // bord droit sur un bord
    [InlineData(120, 50, 120, null)] // trop loin
    public void Moving_edges_snap_to_other_edges(double start, double size, double expected, double? line)
    {
        Assert.Equal((expected, line), Snapping.Snap(start, size, [100, 200], [], 5));
    }

    [Fact]
    public void Centers_snap_only_to_centers()
    {
        Assert.Equal((85.0, 110.0), Snapping.Snap(83, 50, [300], [110], 5));
        Assert.Equal((83.0, null), Snapping.Snap(83, 50, [110], [], 5));
    }

    [Fact]
    public void Moved_widget_aligns_on_its_neighbours_and_on_the_screen_without_changing_size()
    {
        var screen = new PixelRect(0, 0, 2560, 1440);
        var neighbour = new PixelRect(500, 100, 720, 210);

        // Posé juste à droite de son voisin, presque à la même hauteur.
        Assert.Equal(new PixelRect(720, 100, 940, 210), Snapping.SnapFrame(new PixelRect(725, 96, 945, 206), [neighbour], [screen], 8));

        // Contre le bord de l'écran.
        Assert.Equal(new PixelRect(0, 1330, 220, 1440), Snapping.SnapFrame(new PixelRect(6, 1325, 226, 1435), [neighbour], [screen], 8));

        // Loin de tout : rien ne bouge.
        var free = new PixelRect(1000, 600, 1220, 712);
        Assert.Equal(free, Snapping.SnapFrame(free, [neighbour], [screen], 8));
    }

    [Theory]
    [InlineData("Conso. GPU", "Conso. GPU: ")]
    [InlineData("GPU Core Power (VDDCR_GFX)", null)]
    public void Added_sensor_shows_its_name_only_when_it_fits(string label, string? expected)
    {
        var (items, _) = PanelLayout.Place([new WidgetItem { Sensor = "F0000300:0:07000000", Label = label }], 220, 110);

        Assert.Equal(expected, Assert.Single(items).Panel!.Prefix);
    }

    [Fact]
    public void App_font_replaces_the_fonts_of_the_widget_and_of_its_elements()
    {
        var own = new WidgetItem { Kind = WidgetItemKind.Text, Label = "CPU", Panel = new PanelElement { X = 10, FontSize = 20, FontFamily = "Impact", Color = "#FF8800" } };
        var sensor = new WidgetItem { Sensor = "F0000300:0:07000000" };
        var widget = new WidgetDefinition { Kind = WidgetKind.Panel, Items = [own, sensor], Appearance = new WidgetAppearance { FontFamily = "Arial", Accent = "#A78BFA" } };

        var changed = widget.WithAppFont();

        // Seule la police change : place, taille et couleurs restent.
        Assert.Equal(widget.Appearance with { FontFamily = null }, changed.Appearance);
        Assert.Equal([own with { Panel = own.Panel with { FontFamily = null } }, sensor], changed.Items);
    }

    [Fact]
    public void Nearest_line_wins()
    {
        Assert.Equal((104.0, 104.0), Snapping.Snap(103, 50, [100, 104], [], 5));
        Assert.Equal((200.0, 200.0), Snapping.SnapEdge(197, [100, 200], 5));
    }
}
