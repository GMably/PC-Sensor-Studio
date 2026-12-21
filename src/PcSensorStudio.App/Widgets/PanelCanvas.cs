using System.Windows;
using System.Windows.Controls;

namespace PcSensorStudio.App.Widgets;

/// <summary>
/// Place chaque élément d'un panneau à partir de son point d'ancrage : un texte aligné à droite garde son bord droit
/// en place quand sa valeur s'allonge (« 9 % » puis « 100 % »).
/// </summary>
public sealed class PanelCanvas : Panel
{
    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (UIElement child in InternalChildren)
        {
            child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        }

        return new Size(0, 0);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach (UIElement child in InternalChildren)
        {
            if ((child as ContentPresenter)?.Content is not PanelElementViewModel element)
            {
                continue;
            }

            var layout = element.Layout;
            var size = child.DesiredSize;
            var left = layout.Alignment switch
            {
                Core.Widgets.PanelAlignment.Center => layout.X - (size.Width / 2),
                Core.Widgets.PanelAlignment.Right => layout.X - size.Width,
                _ => layout.X,
            };
            var bounds = new Rect(new Point(left, layout.Y), size);
            child.Arrange(bounds);
            element.ReportBounds(bounds);
        }

        return finalSize;
    }
}

/// <summary>Demande un nouveau placement quand la position d'un élément change (elle n'est pas liée à sa taille).</summary>
public static class PanelPlacement
{
    public static readonly DependencyProperty LayoutProperty = DependencyProperty.RegisterAttached(
        "Layout",
        typeof(Core.Widgets.PanelElement),
        typeof(PanelPlacement),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsParentArrange));

    public static Core.Widgets.PanelElement? GetLayout(DependencyObject element) =>
        (Core.Widgets.PanelElement?)element.GetValue(LayoutProperty);

    public static void SetLayout(DependencyObject element, Core.Widgets.PanelElement? value) => element.SetValue(LayoutProperty, value);
}
