using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace PcSensorStudio.App.Widgets;

/// <summary>Section « Widgets ».</summary>
public partial class WidgetsView : UserControl
{
    public WidgetsView()
    {
        InitializeComponent();
    }

    private void OnOptionsClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: WidgetEntry entry } button)
        {
            var menu = entry.CreateMenu();
            menu.PlacementTarget = button;
            menu.Placement = PlacementMode.Bottom;
            menu.IsOpen = true;
        }
    }
}
