using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace PcSensorStudio.App.Sensors;

/// <summary>Section « Capteurs ».</summary>
public partial class SensorsView : UserControl
{
    public SensorsView()
    {
        InitializeComponent();
    }

    private void OnAddToWidgetClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: ReadingItem item } element)
        {
            ShowWidgetMenu(item, element, PlacementMode.Bottom);
        }
    }

    private void OnRowRightClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: ReadingItem item } element)
        {
            ShowWidgetMenu(item, element, PlacementMode.MousePoint);
            e.Handled = true;
        }
    }

    /// <summary>Menu « ajouter à un widget » d'un relevé : nouvelle jauge, nouveau widget texte ou widget existant.</summary>
    private void ShowWidgetMenu(ReadingItem item, FrameworkElement target, PlacementMode placement)
    {
        if (DataContext is not SensorsViewModel viewModel)
        {
            return;
        }

        var actions = viewModel.WidgetActionsFor(item);
        if (actions.Count == 0)
        {
            return;
        }

        var menu = new ContextMenu { PlacementTarget = target, Placement = placement };
        menu.Items.Add(new MenuItem { Header = item.Label, Style = (Style)FindResource("MenuHeaderItem") });
        foreach (var action in actions)
        {
            var entry = new MenuItem { Header = action.Title, Icon = action.Glyph };
            entry.Click += (_, _) => action.Execute();
            menu.Items.Add(entry);
        }

        menu.IsOpen = true;
    }
}
