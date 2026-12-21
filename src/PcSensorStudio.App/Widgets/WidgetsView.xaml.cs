using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.App.Widgets;

/// <summary>Section « Widgets ».</summary>
public partial class WidgetsView : UserControl
{
    /// <summary>Distance du bord à partir de laquelle la page défile pendant un déplacement.</summary>
    private const double ScrollEdge = 40;

    private readonly DispatcherTimer _scrollTimer;
    private WidgetEntry? _dragged;

    public WidgetsView()
    {
        InitializeComponent();

        // La souris est capturée par la liste et non par la poignée, qui quitte l'écran un instant quand sa ligne change de place.
        EntryList.MouseMove += (_, e) => DragTo(e.GetPosition(EntryList).Y);
        EntryList.MouseLeftButtonUp += (_, _) => EntryList.ReleaseMouseCapture();
        EntryList.LostMouseCapture += (_, _) => EndDrag();
        Unloaded += (_, _) => EndDrag();

        _scrollTimer = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(20) };
        _scrollTimer.Tick += (_, _) => ScrollNearEdges();
    }

    /// <summary>Commence à déplacer une ligne de « Mes widgets ».</summary>
    internal void BeginDrag(WidgetEntry entry)
    {
        EndDrag();
        _dragged = entry;
        entry.IsDragged = true;
        EntryList.Cursor = Cursors.SizeNS;
        _scrollTimer.Start();
    }

    /// <summary>Amène la ligne déplacée à la hauteur du curseur (dans le repère de la liste).</summary>
    internal void DragTo(double y)
    {
        if (_dragged is null || DataContext is not WidgetsViewModel model)
        {
            return;
        }

        var current = model.Entries.IndexOf(_dragged);
        var rows = Rows();
        if (current < 0 || rows.Count != model.Entries.Count)
        {
            EndDrag();
            return;
        }

        if (ListOrder.Target(rows, current, y) is var target && target != current)
        {
            model.Move(_dragged, target);
            EntryList.UpdateLayout();
        }
    }

    internal void EndDrag()
    {
        if (_dragged is null)
        {
            return;
        }

        _scrollTimer.Stop();
        _dragged.IsDragged = false;
        _dragged = null;
        EntryList.ClearValue(CursorProperty);
        EntryList.ReleaseMouseCapture();
    }

    /// <summary>Position et hauteur de chaque ligne, dans le repère de la liste.</summary>
    internal IReadOnlyList<(double Top, double Height)> Rows() =>
        Enumerable.Range(0, EntryList.Items.Count)
            .Select(EntryList.ItemContainerGenerator.ContainerFromIndex)
            .OfType<FrameworkElement>()
            .Select(row => (row.TranslatePoint(default, EntryList).Y, row.ActualHeight))
            .ToList();

    private void OnHandlePressed(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: WidgetEntry entry } handle)
        {
            handle.Focus();
            BeginDrag(entry);
            if (!EntryList.CaptureMouse())
            {
                EndDrag();
            }

            e.Handled = true;
        }
    }

    private void OnHandleKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Up or Key.Down)
            || sender is not FrameworkElement { DataContext: WidgetEntry entry }
            || DataContext is not WidgetsViewModel model)
        {
            return;
        }

        e.Handled = true;
        var index = model.Entries.IndexOf(entry) + (e.Key == Key.Up ? -1 : 1);
        if (index < 0 || index >= model.Entries.Count)
        {
            return;
        }

        model.Move(entry, index);

        // La ligne a changé de place : sa poignée retrouve le clavier, pour pouvoir continuer.
        EntryList.UpdateLayout();
        if (EntryList.ItemContainerGenerator.ContainerFromItem(entry) is FrameworkElement row)
        {
            row.BringIntoView();
            row.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        }
    }

    /// <summary>Fait défiler la page quand la ligne est tirée près du haut ou du bas.</summary>
    private void ScrollNearEdges()
    {
        if (!EntryList.IsMouseCaptured)
        {
            return;
        }

        var y = Mouse.GetPosition(Scroller).Y;
        var offset = y < ScrollEdge ? y - ScrollEdge : y > Scroller.ActualHeight - ScrollEdge ? y - Scroller.ActualHeight + ScrollEdge : 0;
        if (offset != 0)
        {
            Scroller.ScrollToVerticalOffset(Scroller.VerticalOffset + (Math.Clamp(offset, -ScrollEdge, ScrollEdge) / 3));
            Scroller.UpdateLayout();
            DragTo(Mouse.GetPosition(EntryList).Y);
        }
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
