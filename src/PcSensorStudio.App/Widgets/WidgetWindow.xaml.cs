using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using PcSensorStudio.App.Infrastructure;
using PcSensorStudio.App.Windowing;
using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.App.Widgets;

/// <summary>Ce que la fenêtre d'un widget demande au gestionnaire des widgets.</summary>
internal interface IWidgetHost
{
    /// <summary>Le widget a été déplacé (position en pixels de l'écran).</summary>
    void ReportPosition(Guid id, int left, int top);

    /// <summary>L'échelle du widget a été changée à la souris.</summary>
    void ReportScale(Guid id, double scale);

    /// <summary>Menu contextuel du widget (clic droit).</summary>
    ContextMenu CreateMenu(Guid id);

    /// <summary>Emplacements occupés par les autres widgets affichés (pixels de l'écran).</summary>
    IReadOnlyList<NativeMethods.Rect> OccupiedBounds(Guid except);
}

/// <summary>
/// Fenêtre indépendante d'un widget, posée sur le bureau.
/// </summary>
/// <remarks>
/// <para>Les positions sont gérées en pixels de l'écran (et non en unités WPF) : elles restent exactes avec
/// plusieurs écrans, y compris placés à gauche de l'écran principal (coordonnées négatives) ou avec des
/// échelles d'affichage différentes.</para>
/// <para>Couche « Bureau » : chaque fois que Windows veut changer l'ordre des fenêtres, le widget est renvoyé
/// sous toutes les autres. En mode édition, tous les widgets passent temporairement au premier plan.</para>
/// </remarks>
public partial class WidgetWindow : Window
{
    private readonly IWidgetHost _host;
    private HwndSource? _source;
    private IntPtr _hwnd;
    private WidgetLayer _layer;
    private NativeMethods.Point _resizeStartCursor;
    private double _resizeStartScale;
    private int _resizeStartWidth;

    internal WidgetWindow(WidgetViewModel viewModel, IWidgetHost host)
    {
        ViewModel = viewModel;
        _host = host;
        DataContext = viewModel;
        InitializeComponent();

        SourceInitialized += OnSourceInitialized;
        Closed += OnClosed;
        MouseLeftButtonDown += OnMouseLeftButtonDown;
        MouseRightButtonUp += OnMouseRightButtonUp;
        PreviewMouseWheel += OnPreviewMouseWheel;
        ResizeGrip.DragStarted += OnResizeStarted;
        ResizeGrip.DragDelta += OnResizeDelta;
    }

    public WidgetViewModel ViewModel { get; }

    /// <summary>Applique la couche, le passage des clics et l'activation selon la définition et le mode édition.</summary>
    public void ApplyBehavior()
    {
        var definition = ViewModel.Definition;
        var edit = ViewModel.IsEditMode;
        _layer = edit ? WidgetLayer.Topmost : definition.Layer;

        Cursor = edit && !definition.IsLocked ? Cursors.SizeAll : null;
        Topmost = _layer == WidgetLayer.Topmost;

        if (_hwnd == IntPtr.Zero)
        {
            return;
        }

        var style = NativeMethods.GetExStyle(_hwnd);
        style = SetFlag(style, NativeMethods.WsExNoActivate, _layer != WidgetLayer.Normal);
        style = SetFlag(style, NativeMethods.WsExTransparent, definition.ClickThrough && !edit);
        NativeMethods.SetExStyle(_hwnd, style);

        if (_layer == WidgetLayer.Desktop)
        {
            SendToBottom();
        }
    }

    /// <summary>Ramène le widget sur un écran visible s'il se trouve sur un écran débranché.</summary>
    public void EnsureOnScreen()
    {
        if (_hwnd == IntPtr.Zero || !NativeMethods.GetWindowRect(_hwnd, out var rect))
        {
            return;
        }

        if (NativeMethods.MonitorFromRect(ref rect, NativeMethods.MonitorDefaultToNull) == IntPtr.Zero)
        {
            PlaceOnPrimary();
        }
    }

    /// <summary>
    /// Place le widget sur l'écran principal, au premier emplacement libre en partant du haut et du centre,
    /// sans recouvrir les autres widgets affichés.
    /// </summary>
    public void PlaceOnPrimary()
    {
        if (_hwnd == IntPtr.Zero || !NativeMethods.GetWindowRect(_hwnd, out var rect))
        {
            return;
        }

        var work = NativeMethods.PrimaryWorkArea();
        var occupied = _host.OccupiedBounds(ViewModel.Id).Select(o => new PixelRect(o.Left, o.Top, o.Right, o.Bottom)).ToList();
        var (left, top) = WidgetPlacement.FindFreeSpot(new PixelRect(work.Left, work.Top, work.Right, work.Bottom), rect.Width, rect.Height, occupied);
        MoveTo(left, top);
        _host.ReportPosition(ViewModel.Id, left, top);
        AppLog.Info($"Widget « {ViewModel.Name} » placé sur l'écran principal ({left}, {top}).");
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        _source = HwndSource.FromHwnd(_hwnd);
        _source?.AddHook(WndProc);

        // Absent de Alt+Tab et de la barre des tâches.
        var style = NativeMethods.GetExStyle(_hwnd);
        style = SetFlag(style, NativeMethods.WsExToolWindow, true);
        style = SetFlag(style, NativeMethods.WsExAppWindow, false);
        NativeMethods.SetExStyle(_hwnd, style);

        var definition = ViewModel.Definition;
        if (definition.Left is { } left && definition.Top is { } top && IsOnAnyMonitor(left, top))
        {
            MoveTo(left, top);
        }
        else
        {
            // Premier affichage : placé juste après, quand la taille réelle du widget est connue.
            // (Pour une fenêtre transparente, l'événement Loaded survient avant la création de la fenêtre Windows :
            // on ne peut donc pas s'y fier ici.)
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, PlaceOnPrimary);
        }

        ApplyBehavior();
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _source?.RemoveHook(WndProc);
        _source = null;
        _hwnd = IntPtr.Zero;
    }

    private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (!ViewModel.IsEditMode || ViewModel.IsLocked || IsInside<Thumb>(e.OriginalSource))
        {
            return;
        }

        try
        {
            DragMove();
        }
        catch (InvalidOperationException)
        {
            // Bouton déjà relâché : rien à déplacer.
            return;
        }

        if (NativeMethods.GetWindowRect(_hwnd, out var rect))
        {
            _host.ReportPosition(ViewModel.Id, rect.Left, rect.Top);
        }
    }

    private void OnMouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        MenuHost.Show(_host.CreateMenu(ViewModel.Id));
        e.Handled = true;
    }

    private void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (!ViewModel.IsEditMode || ViewModel.IsLocked || (Keyboard.Modifiers & ModifierKeys.Control) == 0)
        {
            return;
        }

        _host.ReportScale(ViewModel.Id, ViewModel.Scale + (e.Delta > 0 ? 0.05 : -0.05));
        e.Handled = true;
    }

    private void OnResizeStarted(object sender, DragStartedEventArgs e)
    {
        NativeMethods.GetCursorPos(out _resizeStartCursor);
        _resizeStartScale = ViewModel.Scale;
        _resizeStartWidth = NativeMethods.GetWindowRect(_hwnd, out var rect) ? Math.Max(rect.Width, 1) : 1;
    }

    private void OnResizeDelta(object sender, DragDeltaEventArgs e)
    {
        // Mesure à partir du curseur à l'écran : la poignée se déplace avec la fenêtre pendant le redimensionnement.
        NativeMethods.GetCursorPos(out var cursor);
        var dx = cursor.X - _resizeStartCursor.X;
        var scale = _resizeStartScale * (_resizeStartWidth + dx) / _resizeStartWidth;
        _host.ReportScale(ViewModel.Id, Math.Clamp(scale, WidgetDefinition.MinScale, WidgetDefinition.MaxScale));
    }

    private IntPtr WndProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        switch (message)
        {
            case NativeMethods.WmWindowPosChanging when _layer == WidgetLayer.Desktop:
                var position = Marshal.PtrToStructure<NativeMethods.WindowPos>(lParam);
                if ((position.Flags & NativeMethods.SwpNoZOrder) == 0)
                {
                    position.HwndInsertAfter = NativeMethods.HwndBottom;
                    Marshal.StructureToPtr(position, lParam, fDeleteOld: false);
                }

                break;

            case NativeMethods.WmMouseActivate when _layer != WidgetLayer.Normal:
                handled = true;
                return new IntPtr(NativeMethods.MaNoActivate);
        }

        return IntPtr.Zero;
    }

    private void SendToBottom() =>
        NativeMethods.SetWindowPos(
            _hwnd,
            NativeMethods.HwndBottom,
            0,
            0,
            0,
            0,
            NativeMethods.SwpNoMove | NativeMethods.SwpNoSize | NativeMethods.SwpNoActivate | NativeMethods.SwpNoOwnerZOrder);

    private void MoveTo(int left, int top) =>
        NativeMethods.SetWindowPos(
            _hwnd,
            IntPtr.Zero,
            left,
            top,
            0,
            0,
            NativeMethods.SwpNoSize | NativeMethods.SwpNoZOrder | NativeMethods.SwpNoActivate);

    private static bool IsOnAnyMonitor(int left, int top)
    {
        // Au moins le coin supérieur gauche (et un peu autour) doit être sur un écran branché.
        var rect = new NativeMethods.Rect { Left = left, Top = top, Right = left + 40, Bottom = top + 40 };
        return NativeMethods.MonitorFromRect(ref rect, NativeMethods.MonitorDefaultToNull) != IntPtr.Zero;
    }

    private static long SetFlag(long style, long flag, bool enabled) => enabled ? style | flag : style & ~flag;

    private static bool IsInside<T>(object source)
        where T : DependencyObject
    {
        for (var current = source as DependencyObject;
             current is not null;
             current = current is System.Windows.Media.Visual
                 ? System.Windows.Media.VisualTreeHelper.GetParent(current)
                 : LogicalTreeHelper.GetParent(current))
        {
            if (current is T)
            {
                return true;
            }
        }

        return false;
    }
}
