using System.Windows;
using System.Windows.Media;
using PcSensorStudio.Core.Configuration;
using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.App.Services;

/// <summary>
/// Bascule entre les thèmes (sombre, clair ou personnalisé) en remplaçant le dictionnaire de couleurs de l'application.
/// </summary>
/// <remarks>
/// Toutes les couleurs de l'interface sont référencées en <c>DynamicResource</c> : le changement s'applique
/// immédiatement à toutes les fenêtres ouvertes. Le premier dictionnaire fusionné de <c>App.xaml</c> est réservé au thème.
/// </remarks>
public sealed class ThemeManager
{
    /// <summary>Thème intégré actif, ou celui qui sert de base au thème personnalisé (<see cref="Custom"/>).</summary>
    public AppTheme Current { get; private set; } = AppTheme.Dark;

    /// <summary>Thème personnalisé actif, ou <c>null</c>.</summary>
    public CustomTheme? Custom { get; private set; }

    public event EventHandler? ThemeChanged;

    /// <summary>Applique le thème enregistré dans les paramètres.</summary>
    public void Apply(AppSettings settings)
    {
        if (settings.FindActiveCustomTheme() is { } custom)
        {
            Apply(custom);
        }
        else
        {
            Apply(settings.Theme);
        }
    }

    public void Apply(AppTheme theme) => Apply(theme, null);

    public void Apply(CustomTheme theme) => Apply(theme.Base, theme);

    private void Apply(AppTheme theme, CustomTheme? custom)
    {
        var dictionaries = Application.Current.Resources.MergedDictionaries;
        var palette = new ResourceDictionary
        {
            Source = new Uri(theme == AppTheme.Light ? "Themes/Light.xaml" : "Themes/Dark.xaml", UriKind.Relative),
        };

        if (custom is not null)
        {
            // Le thème intégré reste la base : une couleur qui n'est pas redéfinie garde une valeur correcte.
            var colors = CreateColors(custom);
            colors.MergedDictionaries.Add(palette);
            palette = colors;
        }

        if (dictionaries.Count == 0)
        {
            dictionaries.Add(palette);
        }
        else
        {
            dictionaries[0] = palette;
        }

        Current = theme;
        Custom = custom;
        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Déduit toutes les couleurs de l'interface des quelques couleurs choisies.</summary>
    private static ResourceDictionary CreateColors(CustomTheme theme)
    {
        // Voiles et traits fins : la couleur du texte, très transparente, contraste toujours avec le fond choisi.
        SolidColorBrush Veil(byte alpha) => Solid(theme.Text, alpha);

        return new ResourceDictionary
        {
            ["WindowSolidBrush"] = Solid(theme.Background),
            ["WindowTintBrush"] = Solid(theme.Background, 0xE6),
            ["SidebarBrush"] = Veil(0x0A),
            ["PanelBrush"] = Solid(theme.Panel, 0xE0),
            ["PanelHeaderBrush"] = Veil(0x08),
            ["MenuBrush"] = Solid(theme.Panel, 0xFA),
            ["HoverBrush"] = Veil(0x14),
            ["SelectionBrush"] = Solid(theme.Button, 0x38),
            ["DividerBrush"] = Veil(0x18),
            ["InputBrush"] = Veil(0x0D),
            ["InputBorderBrush"] = Veil(0x26),
            ["ScrollThumbBrush"] = Veil(0x40),
            ["CaptionHoverBrush"] = Veil(0x18),
            ["SwitchOffBrush"] = Veil(0x38),
            ["GlassBorderBrush"] = Gradient(new Point(0, 1), (Of(theme.Text, 0x33), 0), (Of(theme.Text, 0x12), 0.45), (Of(theme.Text, 0x18), 1)),
            ["TextPrimaryBrush"] = Solid(theme.Text),
            ["TextSecondaryBrush"] = Solid(ColorMath.Mix(theme.Text, theme.Panel, 0.25)),
            ["TextTertiaryBrush"] = Solid(ColorMath.Mix(theme.Text, theme.Panel, 0.42)),
            ["TextOnAccentBrush"] = Solid(ColorMath.Contrast("#FFFFFF", theme.Button) >= 2.5 ? "#FFFFFF" : "#101010"),
            ["AccentBrush"] = Solid(theme.Accent),
            ["AccentBlueBrush"] = Solid(theme.Button),
            ["LogoBrush"] = Gradient(new Point(1, 1), (Of(theme.Accent), 0), (Of(theme.Button), 1)),
            ["WidgetBackgroundBrush"] = Gradient(
                new Point(0, 1),
                (Of(theme.WidgetBackground, 0xDC), 0),
                (Of(ColorMath.Mix(theme.WidgetBackground, "#000000", 0.12), 0xD4), 1)),
            ["WidgetTrackBrush"] = Veil(0x20),
            ["WidgetEditBrush"] = Solid(theme.Accent),
        };
    }

    private static Color Of(string color, byte alpha = 0xFF)
    {
        var (r, g, b) = ColorMath.ToRgb(color);
        return Color.FromArgb(alpha, r, g, b);
    }

    private static SolidColorBrush Solid(string color, byte alpha = 0xFF)
    {
        var brush = new SolidColorBrush(Of(color, alpha));
        brush.Freeze();
        return brush;
    }

    private static LinearGradientBrush Gradient(Point end, params (Color Color, double Offset)[] stops)
    {
        var brush = new LinearGradientBrush(
            new GradientStopCollection(stops.Select(s => new GradientStop(s.Color, s.Offset))), new Point(0, 0), end);
        brush.Freeze();
        return brush;
    }
}
