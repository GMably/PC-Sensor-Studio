using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PcSensorStudio.App.Widgets;

/// <summary>
/// Place chaque élément d'un panneau à partir de son point d'ancrage : un texte aligné à droite garde son bord droit
/// en place quand sa valeur s'allonge (« 9 % » puis « 100 % »). Une date trop longue pour le panneau est réduite :
/// le nom des jours et des mois change de longueur chaque jour, et d'une langue à l'autre.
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
            var scale = element.IsClock ? FitScale(layout, size.Width, finalSize.Width) : 1;
            child.RenderTransform = scale < 1 ? new ScaleTransform(scale, scale) : Transform.Identity;
            var top = layout.Y + (size.Height * (1 - scale) / 2);
            var width = size.Width * scale;
            var left = layout.Alignment switch
            {
                Core.Widgets.PanelAlignment.Center => layout.X - (width / 2),
                Core.Widgets.PanelAlignment.Right => layout.X - width,
                _ => layout.X,
            };
            child.Arrange(new Rect(new Point(left, top), size));
            element.ReportBounds(new Rect(left, top, width, size.Height * scale));
        }

        return finalSize;
    }

    /// <summary>Réduction qui garde le texte dans le panneau, à partir de son point d'ancrage (1 : il tient déjà).</summary>
    private static double FitScale(Core.Widgets.PanelElement layout, double width, double panelWidth)
    {
        var room = layout.Alignment switch
        {
            Core.Widgets.PanelAlignment.Center => 2 * Math.Min(layout.X, panelWidth - layout.X),
            Core.Widgets.PanelAlignment.Right => layout.X,
            _ => panelWidth - layout.X,
        };
        return room > 0 && width > room ? Math.Max(room / width, 0.3) : 1;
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
