using System.Windows;
using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.App.Widgets;

/// <summary>
/// Donne à un élément (fenêtre de widget, aperçu de l'éditeur) son propre thème : les couleurs du thème choisi sont
/// placées dans ses ressources (un exemplaire par élément) et prennent le pas sur celles de l'application.
/// « Auto » retire ce thème propre.
/// </summary>
public static class WidgetThemeScope
{
    public static readonly DependencyProperty ThemeProperty = DependencyProperty.RegisterAttached(
        "Theme", typeof(WidgetTheme), typeof(WidgetThemeScope), new PropertyMetadata(WidgetTheme.Auto, OnThemeChanged));

    public static WidgetTheme GetTheme(DependencyObject element) => (WidgetTheme)element.GetValue(ThemeProperty);

    public static void SetTheme(DependencyObject element, WidgetTheme value) => element.SetValue(ThemeProperty, value);

    private static void OnThemeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement element)
        {
            return;
        }

        // Les ressources sont remplacées en entier : les références dynamiques du contenu sont alors réévaluées.
        var resources = new ResourceDictionary();
        var theme = (WidgetTheme)e.NewValue;
        if (theme != WidgetTheme.Auto)
        {
            resources.MergedDictionaries.Add(Load(theme == WidgetTheme.Light ? "Light" : "Dark"));
        }

        element.Resources = resources;
    }

    private static ResourceDictionary Load(string name) =>
        new() { Source = new Uri($"pack://application:,,,/Themes/{name}.xaml", UriKind.Absolute) };
}
