using System.Windows;
using PcSensorStudio.Core.Configuration;

namespace PcSensorStudio.App.Services;

/// <summary>
/// Bascule entre les thèmes sombre et clair en remplaçant le dictionnaire de couleurs de l'application.
/// </summary>
/// <remarks>
/// Toutes les couleurs de l'interface sont référencées en <c>DynamicResource</c> : le changement s'applique
/// immédiatement à toutes les fenêtres ouvertes. Le premier dictionnaire fusionné de <c>App.xaml</c> est réservé au thème.
/// </remarks>
public sealed class ThemeManager
{
    public AppTheme Current { get; private set; } = AppTheme.Dark;

    public event EventHandler? ThemeChanged;

    public void Apply(AppTheme theme)
    {
        var dictionaries = Application.Current.Resources.MergedDictionaries;
        var palette = new ResourceDictionary
        {
            Source = new Uri(theme == AppTheme.Light ? "Themes/Light.xaml" : "Themes/Dark.xaml", UriKind.Relative),
        };

        if (dictionaries.Count == 0)
        {
            dictionaries.Add(palette);
        }
        else
        {
            dictionaries[0] = palette;
        }

        Current = theme;
        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }
}
