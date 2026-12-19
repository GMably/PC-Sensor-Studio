using System.Windows;
using System.Windows.Controls;

namespace PcSensorStudio.App.Widgets;

/// <summary>Choisit l'affichage d'un capteur dans un widget personnalisé (valeur, barre ou courbe).</summary>
public sealed class CustomItemTemplateSelector : DataTemplateSelector
{
    public DataTemplate? ValueTemplate { get; set; }

    public DataTemplate? BarTemplate { get; set; }

    public DataTemplate? GraphTemplate { get; set; }

    public override DataTemplate? SelectTemplate(object item, DependencyObject container) => item switch
    {
        WidgetValue { IsGraphDisplay: true } => GraphTemplate,
        WidgetValue { IsBarDisplay: true } => BarTemplate,
        _ => ValueTemplate,
    };
}
