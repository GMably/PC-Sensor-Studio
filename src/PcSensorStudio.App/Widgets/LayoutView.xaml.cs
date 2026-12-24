using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace PcSensorStudio.App.Widgets;

/// <summary>Section « Disposition » : gestes de la souris et du clavier sur le plan.</summary>
public partial class LayoutView : UserControl
{
    public LayoutView()
    {
        InitializeComponent();
        Loaded += (_, _) => Model?.Refresh();
        Unloaded += (_, _) => Model?.EndDrag();
    }

    private LayoutViewModel? Model => DataContext as LayoutViewModel;

    private void OnMapPressed(object sender, MouseButtonEventArgs e)
    {
        var point = e.GetPosition(Map);
        var canDrag = Model?.Press(point.X, point.Y) == true;

        // Le widget choisi prend le clavier : les flèches le déplacent.
        if ((e.OriginalSource as FrameworkElement)?.DataContext is LayoutItem item && MapItems.ItemContainerGenerator.ContainerFromItem(item) is ContentPresenter container)
        {
            container.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        }

        if (canDrag)
        {
            Map.CaptureMouse();
        }

        e.Handled = true;
    }

    private void OnMapMouseMove(object sender, MouseEventArgs e)
    {
        if (Map.IsMouseCaptured)
        {
            var point = e.GetPosition(Map);
            Model?.DragTo(point.X, point.Y, snaps: (Keyboard.Modifiers & ModifierKeys.Shift) == 0);
        }
    }

    private void OnMapReleased(object sender, MouseButtonEventArgs e) => Map.ReleaseMouseCapture();

    private void OnMapLostCapture(object sender, MouseEventArgs e) => Model?.EndDrag();

    private void OnMapKeyDown(object sender, KeyEventArgs e)
    {
        var step = (Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? 10 : 1;
        var (dx, dy) = e.Key switch
        {
            Key.Left => (-step, 0),
            Key.Right => (step, 0),
            Key.Up => (0, -step),
            Key.Down => (0, step),
            _ => (0, 0),
        };
        if (dx != 0 || dy != 0)
        {
            Model?.Nudge(dx, dy);
            e.Handled = true;
        }
    }

    private void OnItemFocused(object sender, KeyboardFocusChangedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is LayoutItem { IsMovable: true } item)
        {
            Model?.Select(item.Id);
        }
    }

    private void OnViewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control && Model?.UndoCommand is { } undo && undo.CanExecute(null))
        {
            undo.Execute(null);
            e.Handled = true;
        }
    }
}
