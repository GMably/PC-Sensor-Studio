using System.Windows;
using System.Windows.Markup;
using PcSensorStudio.App.Presentation;
using PcSensorStudio.App.Services;
using PcSensorStudio.App.Windowing;
using PcSensorStudio.Core.Configuration;

namespace PcSensorStudio.App.Shell;

/// <summary>
/// Fenêtre principale de configuration, avec fond Mica de Windows 11 et barre de titre intégrée.
/// </summary>
public partial class MainWindow : Window
{
    private readonly ThemeManager _themes;
    private bool _micaEnabled;

    public MainWindow(ThemeManager themes)
    {
        _themes = themes;
        ApplyLanguage();
        InitializeComponent();
        SourceInitialized += (_, _) => ApplyBackdrop();
        StateChanged += (_, _) => OnWindowStateChanged();
        _themes.ThemeChanged += OnThemeChanged;
        Closed += (_, _) =>
        {
            _themes.ThemeChanged -= OnThemeChanged;
            DialogLayer.Close(false);
        };
    }

    /// <summary>Messages affichés par-dessus la fenêtre (voir <see cref="AppDialog"/>).</summary>
    internal DialogOverlay Dialogs => DialogLayer;

    /// <summary>Choisit les caractères propres à la langue (chinois et japonais partagent les leurs, dessinés différemment).</summary>
    public void ApplyLanguage() => Language = XmlLanguage.GetLanguage(L.Culture.IetfLanguageTag);

    private void ApplyBackdrop()
    {
        _micaEnabled = WindowEffects.TryEnableMica(this, _themes.Current == AppTheme.Dark);
        if (_micaEnabled)
        {
            // Le fond devient transparent pour laisser voir Mica ; la teinte garantit la lisibilité.
            Background = System.Windows.Media.Brushes.Transparent;
            TintLayer.Visibility = Visibility.Visible;
        }
    }

    private void OnThemeChanged(object? sender, EventArgs e)
    {
        if (_micaEnabled)
        {
            WindowEffects.SetDarkMode(this, _themes.Current == AppTheme.Dark);
        }
    }

    private void OnWindowStateChanged()
    {
        // Fenêtre agrandie : Windows déborde de l'écran de l'épaisseur du cadre, on compense.
        var frame = SystemParameters.WindowResizeBorderThickness;
        RootGrid.Margin = WindowState == WindowState.Maximized
            ? new Thickness(frame.Left + 4, frame.Top + 4, frame.Right + 4, frame.Bottom + 4)
            : new Thickness(0);
    }
}
