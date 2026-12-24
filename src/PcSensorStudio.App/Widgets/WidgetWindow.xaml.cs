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
    /// <summary>Le widget a été déplacé (position en pixels de l'écran, et écran choisi dans la barre des tâches s'il change).</summary>
    void ReportPosition(Guid id, int left, int top, int? taskbarScreen = null);

    /// <summary>L'échelle du widget a été changée à la souris.</summary>
    void ReportScale(Guid id, double scale);

    /// <summary>Un fond a été étiré à la souris (dimensions à 100 %).</summary>
    void ReportSize(Guid id, double width, double height);

    /// <summary>Fenêtres affichées des fonds, ou de tous les autres widgets, dans une couche donnée.</summary>
    IReadOnlyCollection<IntPtr> Handles(bool backdrops, WidgetLayer layer);

    /// <summary>Cadres visibles des autres widgets affichés (sans la marge de leur fenêtre), pour l'aimantation.</summary>
    IReadOnlyList<PixelRect> Frames(Guid except);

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
/// <para>Un fond reste toujours derrière les autres widgets de sa couche, même quand on clique dessus.</para>
/// <para>Barre des tâches : le widget se replace au-dessus de la barre chaque seconde et à chaque changement de fenêtre active,
/// et se cache quand elle passe derrière un plein écran. Il ne quitte jamais le premier plan : essayé, posé juste au-dessus de la
/// barre parmi les fenêtres normales, il empêchait Windows de la remettre au premier plan ensuite. Affiché sur tous les écrans,
/// il a une fenêtre par barre, avec le même contenu.</para>
/// </remarks>
public partial class WidgetWindow : Window
{
    /// <summary>Marge de la fenêtre autour du widget (voir WidgetWindow.xaml).</summary>
    internal const double FrameMargin = 6;

    /// <summary>Distance d'aimantation, à 100 % d'échelle d'affichage.</summary>
    private const double SnapDistance = 8;

    private readonly IWidgetHost _host;
    private HwndSource? _source;
    private IntPtr _hwnd;
    private WidgetLayer _layer;
    private NativeMethods.Point _resizeStartCursor;
    private double _resizeStartScale;
    private int _resizeStartWidth;
    private Size _resizeStartSize;
    private NativeMethods.Point _moveOffset;
    private bool _changingTopmost;
    private bool _isDragged;
    private NativeMethods.WinEventProc? _onForegroundChanged;
    private IntPtr _foregroundHook;

    internal WidgetWindow(WidgetViewModel viewModel, IWidgetHost host, int bar = 0)
    {
        ViewModel = viewModel;
        Bar = bar;
        _host = host;
        DataContext = viewModel;
        Language = System.Windows.Markup.XmlLanguage.GetLanguage(L.Culture.IetfLanguageTag);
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

    /// <summary>Numéro de la barre des tâches de cette fenêtre, quand le widget est affiché sur tous les écrans (0 : la principale).</summary>
    internal int Bar { get; }

    /// <summary>Couche actuelle (au premier plan pour tous en mode édition).</summary>
    internal WidgetLayer Layer => _layer;

    internal IntPtr Handle => _hwnd;

    private double DpiScale => _source?.CompositionTarget?.TransformToDevice.M11 ?? 1;

    /// <summary>Cadre du widget à l'écran, sans la marge de sa fenêtre.</summary>
    internal PixelRect? Frame()
    {
        if (_hwnd == IntPtr.Zero || !NativeMethods.GetWindowRect(_hwnd, out var rect))
        {
            return null;
        }

        var margin = (int)Math.Round(FrameMargin * DpiScale);
        return new PixelRect(rect.Left + margin, rect.Top + margin, rect.Right - margin, rect.Bottom - margin);
    }

    /// <summary>Applique la couche, le passage des clics et l'activation selon la définition et le mode édition.</summary>
    public void ApplyBehavior()
    {
        var definition = ViewModel.Definition;
        var edit = ViewModel.IsEditMode;
        _layer = edit ? WidgetLayer.Topmost : definition.Layer;

        Cursor = edit && !definition.IsLocked ? Cursors.SizeAll : null;

        // Le passage au premier plan (ou son retrait) doit d'abord se faire tel quel ; l'ordre entre widgets vient après.
        _changingTopmost = true;
        Topmost = _layer == WidgetLayer.Topmost;
        _changingTopmost = false;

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
        else if (_layer == WidgetLayer.Topmost && ViewModel.IsBackdrop)
        {
            Reorder(NativeMethods.HwndTopmost);
        }

        if (ViewModel.IsInTaskbar)
        {
            FollowTaskbar();
        }
    }

    /// <summary>
    /// Garde le widget à sa place dans la barre des tâches : elle se déplace, change d'écran, et la zone de l'horloge s'élargit
    /// à chaque nouvelle icône. Sans effet pendant un déplacement à la souris ou un redémarrage de l'Explorateur.
    /// </summary>
    internal void FollowTaskbar()
    {
        var definition = ViewModel.Definition;
        if (_isDragged || TaskbarSpot(definition is { Left: { } left, Top: { } top } ? (left, top) : null) is not { } spot)
        {
            return;
        }

        if (NativeMethods.GetWindowRect(_hwnd, out var rect) && (rect.Left != spot.Left || rect.Top != spot.Top))
        {
            MoveTo(spot.Left, spot.Top);
        }

        if (!IsVisible)
        {
            // Widgets masqués par l'utilisateur.
            return;
        }

        var isBarTopmost = NativeMethods.IsTopmost(spot.Bar);
        if (isBarTopmost && NativeMethods.WindowsFromTop().First(h => h == _hwnd || h == spot.Bar) != _hwnd)
        {
            Reorder(NativeMethods.HwndTop);
        }

        if (NativeMethods.IsWindowVisible(_hwnd) != isBarTopmost)
        {
            NativeMethods.ShowWindow(_hwnd, isBarTopmost ? NativeMethods.SwShowNoActivate : NativeMethods.SwHide);
        }
    }

    /// <summary>Barre des tâches du widget, et place de sa fenêtre dedans. Vide si l'Explorateur redémarre.</summary>
    /// <param name="wanted">Place choisie à la souris (vide : à côté de l'horloge).</param>
    /// <param name="isDragged">Le widget suit la souris, y compris vers la barre d'un autre écran s'il n'est pas déjà sur tous.</param>
    private (IntPtr Bar, int Index, int Left, int Top)? TaskbarSpot((int Left, int Top)? wanted, bool isDragged = false)
    {
        var bars = NativeMethods.Taskbars();
        if (Bar >= bars.Count || Frame() is not { } frame)
        {
            return null;
        }

        var margin = (int)Math.Round(FrameMargin * DpiScale);
        PixelRect[] bounds = [.. bars.Select(b => b.Bounds)];
        (int Left, int Top)? corner = wanted is { } place ? (place.Left + margin, place.Top + margin) : null;
        var screen = ViewModel.Definition.TaskbarScreen;
        var index = screen == 0 ? Bar : screen - 1;
        if (isDragged && screen != 0 && corner is { } dragged)
        {
            index = TaskbarPlacement.BarAt(bounds, dragged, frame.Width) ?? index;
        }

        // Écran choisi débranché, ou sans barre des tâches : sur l'écran principal en attendant.
        index = index < bounds.Length ? index : 0;
        var (left, top) = TaskbarPlacement.Find(
            bounds,
            index,
            NativeMethods.ClockAreaLeft(bars[0].Handle) ?? bounds[0].Right,
            corner,
            frame.Width,
            frame.Height,
            _host.Frames(ViewModel.Id));
        return (bars[index].Handle, index, left - margin, top - margin);
    }

    /// <summary>
    /// Le widget est affiché provisoirement sur l'écran principal parce que l'écran de sa position enregistrée
    /// est débranché. Il y retournera quand cet écran sera rebranché (sauf si l'utilisateur le déplace entre-temps).
    /// </summary>
    public bool IsProvisional { get; private set; }

    /// <summary>
    /// Après un changement d'écrans : ramène le widget à sa position enregistrée si son écran est disponible,
    /// sinon l'affiche provisoirement sur l'écran principal. La position enregistrée n'est jamais perdue.
    /// </summary>
    public void CheckScreens(IReadOnlyCollection<PixelRect> monitors)
    {
        if (_hwnd == IntPtr.Zero || !NativeMethods.GetWindowRect(_hwnd, out var rect))
        {
            return;
        }

        if (ViewModel.IsInTaskbar)
        {
            FollowTaskbar();
            return;
        }

        var definition = ViewModel.Definition;
        var current = new PixelRect(rect.Left, rect.Top, rect.Right, rect.Bottom);
        switch (ScreenTracking.Decide(definition.Left, definition.Top, current, IsProvisional, monitors))
        {
            case ScreenAction.ReturnToSaved:
                MoveTo(definition.Left!.Value, definition.Top!.Value);
                IsProvisional = false;
                AppLog.Info($"Widget « {ViewModel.Name} » revenu à sa place ({definition.Left}, {definition.Top}).");
                break;

            case ScreenAction.ShowOnPrimary:
                PlaceOnPrimary(remember: definition.Left is null);
                break;
        }
    }

    /// <summary>
    /// Place le widget sur l'écran principal, au premier emplacement libre en partant du haut et du centre,
    /// sans recouvrir les autres widgets affichés.
    /// </summary>
    /// <param name="remember">
    /// Enregistrer ce nouvel emplacement. Sinon, l'emplacement est provisoire : la position enregistrée
    /// (sur un écran débranché) est conservée.
    /// </param>
    public void PlaceOnPrimary(bool remember = true)
    {
        if (_hwnd == IntPtr.Zero || !NativeMethods.GetWindowRect(_hwnd, out var rect))
        {
            return;
        }

        if (ViewModel.IsInTaskbar)
        {
            FollowTaskbar();
            return;
        }

        var work = NativeMethods.PrimaryWorkArea();
        var occupied = _host.OccupiedBounds(ViewModel.Id).Select(o => new PixelRect(o.Left, o.Top, o.Right, o.Bottom)).ToList();
        var (left, top) = WidgetPlacement.FindFreeSpot(new PixelRect(work.Left, work.Top, work.Right, work.Bottom), rect.Width, rect.Height, occupied);
        MoveTo(left, top);
        IsProvisional = !remember;
        if (remember)
        {
            _host.ReportPosition(ViewModel.Id, left, top);
            AppLog.Info($"Widget « {ViewModel.Name} » placé sur l'écran principal ({left}, {top}).");
        }
        else
        {
            AppLog.Info($"Widget « {ViewModel.Name} » affiché provisoirement sur l'écran principal : "
                + $"sa place ({ViewModel.Definition.Left}, {ViewModel.Definition.Top}) est sur un écran débranché.");
        }
    }

    /// <summary>Pose le widget à une position précise : <paramref name="x"/> et <paramref name="y"/> sont le coin de ce qu'on voit.</summary>
    internal void MoveFrameTo(int x, int y)
    {
        // Deux passages : en arrivant sur un écran dont l'échelle d'affichage est différente, la marge change de taille.
        for (var pass = 0; pass < 2 && Frame() is { } frame && (frame.Left != x || frame.Top != y); pass++)
        {
            NativeMethods.GetWindowRect(_hwnd, out var rect);
            MoveTo(x - (frame.Left - rect.Left), y - (frame.Top - rect.Top));
        }

        if (NativeMethods.GetWindowRect(_hwnd, out var moved))
        {
            IsProvisional = false;
            _host.ReportPosition(ViewModel.Id, moved.Left, moved.Top);
        }
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        _source = HwndSource.FromHwnd(_hwnd);
        _source?.AddHook(WndProc);

        // Dessin par le processeur : une fenêtre transparente dessinée par la carte graphique doit être recopiée
        // vers la mémoire principale à chaque image, ce qui coûte plus cher qu'un dessin direct pour un petit widget
        // (mesuré : environ 15 % de processeur en moins, et la carte graphique n'est plus sollicitée, ce qui compte
        // pendant les jeux). Le rendu est identique.
        if (_source?.CompositionTarget is { } target)
        {
            target.RenderMode = RenderMode.SoftwareOnly;
        }

        // Absent de Alt+Tab et de la barre des tâches.
        var style = NativeMethods.GetExStyle(_hwnd);
        style = SetFlag(style, NativeMethods.WsExToolWindow, true);
        style = SetFlag(style, NativeMethods.WsExAppWindow, false);
        NativeMethods.SetExStyle(_hwnd, style);

        var definition = ViewModel.Definition;
        if (!ViewModel.IsInTaskbar && definition.Left is { } left && definition.Top is { } top
            && ScreenTracking.IsOnScreen(left, top, NativeMethods.MonitorRects()))
        {
            MoveTo(left, top);
        }
        else
        {
            // Placé juste après, quand la taille réelle du widget est connue. (Pour une fenêtre transparente,
            // l'événement Loaded survient avant la création de la fenêtre Windows : on ne peut pas s'y fier ici.)
            // Un widget dont l'écran est débranché y est affiché provisoirement, sans perdre sa place.
            var remember = definition.Left is null;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => PlaceOnPrimary(remember));
        }

        ApplyBehavior();
        if (ViewModel.IsInTaskbar)
        {
            _onForegroundChanged = (_, _, _, _, _, _, _) => FollowTaskbar();
            _foregroundHook = NativeMethods.WatchForeground(_onForegroundChanged);
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        if (_foregroundHook != IntPtr.Zero)
        {
            NativeMethods.UnhookWinEvent(_foregroundHook);
        }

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

        NativeMethods.GetWindowRect(_hwnd, out var before);
        try
        {
            _isDragged = true;
            DragMove();
        }
        catch (InvalidOperationException)
        {
            // Bouton déjà relâché : rien à déplacer.
            return;
        }
        finally
        {
            _isDragged = false;
        }

        if (NativeMethods.GetWindowRect(_hwnd, out var rect))
        {
            if (ViewModel.IsInTaskbar && rect.Left == before.Left)
            {
                // Simple clic : il reste à côté de l'horloge au lieu d'être fixé où il est.
                return;
            }

            // Déplacé à la main : ce nouvel emplacement devient sa place, même s'il était provisoire.
            IsProvisional = false;
            var spot = ViewModel.IsInTaskbar && ViewModel.Definition.TaskbarScreen != 0 ? TaskbarSpot((rect.Left, rect.Top), isDragged: true) : null;
            _host.ReportPosition(ViewModel.Id, rect.Left, rect.Top, spot?.Index + 1);
            if (ViewModel.IsInTaskbar)
            {
                FollowTaskbar();
            }
        }
    }

    private void OnMouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        MenuHost.Show(_host.CreateMenu(ViewModel.Id));
        e.Handled = true;
    }

    private void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (!ViewModel.IsEditMode || ViewModel.IsLocked || ViewModel.IsBackdrop || (Keyboard.Modifiers & ModifierKeys.Control) == 0)
        {
            return;
        }

        _host.ReportScale(ViewModel.Id, ViewModel.Scale + (e.Delta > 0 ? 0.05 : -0.05));
        e.Handled = true;
    }

    private void OnResizeStarted(object sender, DragStartedEventArgs e)
    {
        NativeMethods.GetCursorPos(out _resizeStartCursor);
        BeginStretch();
        _resizeStartScale = ViewModel.Scale;
        _resizeStartWidth = NativeMethods.GetWindowRect(_hwnd, out var rect) ? Math.Max(rect.Width, 1) : 1;
    }

    private void OnResizeDelta(object sender, DragDeltaEventArgs e)
    {
        // Mesure à partir du curseur à l'écran : la poignée se déplace avec la fenêtre pendant le redimensionnement.
        NativeMethods.GetCursorPos(out var cursor);
        var dx = cursor.X - _resizeStartCursor.X;
        if (ViewModel.IsBackdrop)
        {
            Stretch(dx, cursor.Y - _resizeStartCursor.Y);
            return;
        }

        var scale = _resizeStartScale * (_resizeStartWidth + dx) / _resizeStartWidth;
        _host.ReportScale(ViewModel.Id, Math.Clamp(scale, WidgetDefinition.MinScale, WidgetDefinition.MaxScale));
    }

    private IntPtr WndProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        switch (message)
        {
            case NativeMethods.WmWindowPosChanging when !_changingTopmost && _layer != WidgetLayer.Normal:
                var position = Marshal.PtrToStructure<NativeMethods.WindowPos>(lParam);
                if ((position.Flags & NativeMethods.SwpNoZOrder) == 0 && ForcedOrder() is { } insertAfter)
                {
                    position.HwndInsertAfter = insertAfter;
                    Marshal.StructureToPtr(position, lParam, fDeleteOld: false);
                }

                break;

            case NativeMethods.WmEnterSizeMove:
                if (NativeMethods.GetCursorPos(out var grabbed) && NativeMethods.GetWindowRect(hwnd, out var origin))
                {
                    _moveOffset = new NativeMethods.Point { X = grabbed.X - origin.Left, Y = grabbed.Y - origin.Top };
                }

                break;

            case NativeMethods.WmMoving when ViewModel.IsInTaskbar:
                if (NativeMethods.GetCursorPos(out var cursor) && TaskbarSpot((cursor.X - _moveOffset.X, cursor.Y), isDragged: true) is { } spot)
                {
                    var bounds = Marshal.PtrToStructure<NativeMethods.Rect>(lParam);
                    Marshal.StructureToPtr(
                        new NativeMethods.Rect { Left = spot.Left, Top = spot.Top, Right = spot.Left + bounds.Width, Bottom = spot.Top + bounds.Height },
                        lParam,
                        fDeleteOld: false);
                }

                handled = true;
                return new IntPtr(1);

            case NativeMethods.WmMoving when ViewModel.Definition.Kind is WidgetKind.Panel or WidgetKind.Backdrop or WidgetKind.Volume:
                var moving = Marshal.PtrToStructure<NativeMethods.Rect>(lParam);
                Marshal.StructureToPtr(SnapMove(moving), lParam, fDeleteOld: false);
                handled = true;
                return new IntPtr(1);

            case NativeMethods.WmMouseActivate when _layer != WidgetLayer.Normal:
                handled = true;
                return new IntPtr(NativeMethods.MaNoActivate);
        }

        return IntPtr.Zero;
    }

    /// <summary>
    /// Place imposée dans l'ordre des fenêtres. Bureau : tout en bas, les fonds sous les autres widgets.
    /// Premier plan : seuls les fonds sont contraints, sous les autres widgets.
    /// </summary>
    private IntPtr? ForcedOrder()
    {
        if (_layer == WidgetLayer.Desktop)
        {
            if (ViewModel.IsBackdrop)
            {
                return NativeMethods.HwndBottom;
            }

            var backdrops = _host.Handles(backdrops: true, WidgetLayer.Desktop);
            return backdrops.Count == 0 ? NativeMethods.HwndBottom : NativeMethods.PlaceAbove(backdrops, _hwnd);
        }

        if (!ViewModel.IsBackdrop)
        {
            return null;
        }

        var lowest = NativeMethods.Lowest(_host.Handles(backdrops: false, WidgetLayer.Topmost));
        return lowest != IntPtr.Zero && NativeMethods.IsTopmost(lowest) ? lowest : null;
    }

    /// <summary>Aligne le widget déplacé sur les widgets proches et les bords des écrans. Maj : déplacement libre.</summary>
    private NativeMethods.Rect SnapMove(NativeMethods.Rect rect)
    {
        // Position calculée depuis le curseur : sinon, chaque ajustement s'ajouterait au suivant et le widget resterait collé.
        if (!NativeMethods.GetCursorPos(out var cursor))
        {
            return rect;
        }

        var (width, height) = (rect.Width, rect.Height);
        var left = cursor.X - _moveOffset.X;
        var top = cursor.Y - _moveOffset.Y;
        if (NativeMethods.GetKeyState(NativeMethods.VkShift) >= 0)
        {
            var margin = (int)Math.Round(FrameMargin * DpiScale);
            var frame = Snapping.SnapFrame(
                new PixelRect(left + margin, top + margin, left + width - margin, top + height - margin),
                _host.Frames(ViewModel.Id),
                NativeMethods.MonitorRects(),
                SnapDistance * DpiScale);
            left = frame.Left - margin;
            top = frame.Top - margin;
        }

        return new NativeMethods.Rect { Left = left, Top = top, Right = left + width, Bottom = top + height };
    }

    internal void BeginStretch() =>
        _resizeStartSize = ViewModel is BackdropWidgetViewModel backdrop ? new Size(backdrop.PanelWidth, backdrop.PanelHeight) : default;

    /// <summary>Étire un fond : largeur et hauteur suivent le curseur, avec aimantation sur les bords des autres widgets.</summary>
    internal void Stretch(int dx, int dy)
    {
        if (Frame() is not { } frame)
        {
            return;
        }

        var scale = DpiScale;
        double right = frame.Left + (_resizeStartSize.Width * scale) + dx;
        double bottom = frame.Top + (_resizeStartSize.Height * scale) + dy;
        if (NativeMethods.GetKeyState(NativeMethods.VkShift) >= 0)
        {
            var frames = _host.Frames(ViewModel.Id);
            right = Snapping.SnapEdge(right, frames.SelectMany(f => new double[] { f.Left, f.Right }), SnapDistance * scale).Edge;
            bottom = Snapping.SnapEdge(bottom, frames.SelectMany(f => new double[] { f.Top, f.Bottom }), SnapDistance * scale).Edge;
        }

        _host.ReportSize(ViewModel.Id, (right - frame.Left) / scale, (bottom - frame.Top) / scale);
    }

    private void SendToBottom() => Reorder(NativeMethods.HwndBottom);

    private void Reorder(IntPtr insertAfter) =>
        NativeMethods.SetWindowPos(
            _hwnd,
            insertAfter,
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
