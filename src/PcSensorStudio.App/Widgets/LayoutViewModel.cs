using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using System.Windows.Threading;
using PcSensorStudio.App.Infrastructure;
using PcSensorStudio.App.Windowing;
using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.App.Widgets;

/// <summary>
/// Section « Disposition » : plan d'un écran où l'on déplace les widgets, seuls ou par blocs (un fond et ce qui est posé
/// dessus). Le bureau suit en direct.
/// </summary>
public sealed class LayoutViewModel : ObservableObject, IDisposable
{
    /// <summary>Taille maximale du plan.</summary>
    public const double MaxMapWidth = 880;
    public const double MaxMapHeight = 400;

    /// <summary>Distance d'aimantation sur le plan.</summary>
    private const double SnapDistance = 5;
    private const int UndoLimit = 50;

    private readonly WidgetManager _manager;
    private readonly DispatcherTimer _refreshTimer;
    private readonly List<IReadOnlyList<(Guid Id, int X, int Y)>> _undo = [];
    private int _screenIndex = -1;
    private Guid? _selected;
    private bool _movesBlock = true;
    private DateTime _lastNudge;
    private IReadOnlyList<(LayoutItem Item, PixelRect Start)>? _dragged;
    private (double X, double Y) _grab;
    private bool _hasMoved;
    private string _statusText = string.Empty;
    private double? _guideX;
    private double? _guideY;

    public LayoutViewModel(WidgetManager manager)
    {
        _manager = manager;
        BringAllToPrimaryCommand = new RelayCommand(BringAllToPrimary);
        UndoCommand = new RelayCommand(Undo, () => _undo.Count > 0);
        OtherScreenCommand = new RelayCommand(SendToOtherScreen, () => HasSelection && HasSeveralScreens);
        Spots =
        [
            Spot(L.T("Haut gauche"), 0, 0),
            Spot(L.T("Haut droite"), 1, 0),
            Spot(L.T("Centre"), 0.5, 0.5),
            Spot(L.T("Bas gauche"), 0, 1),
            Spot(L.T("Bas droite"), 1, 1),
        ];

        // Regroupe les rafraîchissements quand plusieurs widgets changent à la suite.
        _refreshTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(250) };
        _refreshTimer.Tick += (_, _) =>
        {
            _refreshTimer.Stop();
            Refresh();
        };

        _manager.WidgetsChanged += OnWidgetsChanged;
        _manager.PropertyChanged += OnManagerPropertyChanged;
        Refresh();

        LayoutSpot Spot(string label, double x, double y) => new(label, new RelayCommand(() => PlaceAt(x, y), () => HasSelection));
    }

    public ObservableCollection<LayoutScreen> Screens { get; } = [];

    /// <summary>Widgets affichés, les fonds d'abord : les autres sont dessinés par-dessus.</summary>
    public ObservableCollection<LayoutItem> Items { get; } = [];

    /// <summary>Emplacements proposés en un clic.</summary>
    public IReadOnlyList<LayoutSpot> Spots { get; }

    public bool HasSeveralScreens => Screens.Count > 1;

    public double MapWidth => Screen is { } screen ? screen.Bounds.Width * MapScale : 0;

    public double MapHeight => Screen is { } screen ? screen.Bounds.Height * MapScale : 0;

    /// <summary>Un fond se déplace avec tout ce qui est posé dessus ; sinon, chaque widget se déplace seul.</summary>
    public bool MovesBlock
    {
        get => _movesBlock;
        set
        {
            if (SetProperty(ref _movesBlock, value))
            {
                UpdateSelection();
            }
        }
    }

    /// <summary>Ce qui est choisi et sa place, ou la raison pour laquelle rien ne bouge.</summary>
    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    /// <summary>Lignes d'alignement affichées pendant un déplacement, sur le plan.</summary>
    public double? GuideX
    {
        get => _guideX;
        private set => SetProperty(ref _guideX, value);
    }

    public double? GuideY
    {
        get => _guideY;
        private set => SetProperty(ref _guideY, value);
    }

    public bool IsEditMode
    {
        get => _manager.IsEditMode;
        set => _manager.IsEditMode = value;
    }

    public string HiddenNotice => _manager.AreHidden
        ? L.T("Les widgets sont actuellement masqués : ils n'apparaissent pas sur le plan.")
        : string.Empty;

    /// <summary>Widgets dont l'écran est débranché, affichés en attendant sur l'écran principal.</summary>
    public string ProvisionalNotice => _manager.ProvisionalCount switch
    {
        0 => string.Empty,
        1 => L.T("1 widget attend son écran (débranché) : il est affiché provisoirement sur l'écran principal et retournera à sa place dès que l'écran sera rebranché. Déplacez-le pour lui donner une nouvelle place."),
        var n => L.T(
            "{0} widgets attendent leur écran (débranché) : ils sont affichés provisoirement sur l'écran principal et retourneront à leur place dès que l'écran sera rebranché. Déplacez-les pour leur donner une nouvelle place.",
            n),
    };

    public ICommand BringAllToPrimaryCommand { get; }

    public ICommand OtherScreenCommand { get; }

    public ICommand UndoCommand { get; }

    private LayoutScreen? Screen => Screens.Count == 0 ? null : Screens[Math.Clamp(_screenIndex, 0, Screens.Count - 1)];

    private double MapScale => Screen is { Bounds: { Width: > 0, Height: > 0 } bounds }
        ? Math.Min(MaxMapWidth / bounds.Width, MaxMapHeight / bounds.Height)
        : 1;

    private bool HasSelection => Target().Count > 0;

    public void Dispose()
    {
        _refreshTimer.Stop();
        _manager.WidgetsChanged -= OnWidgetsChanged;
        _manager.PropertyChanged -= OnManagerPropertyChanged;
    }

    /// <summary>Relit les écrans et la place des widgets. Sans effet pendant un déplacement sur le plan.</summary>
    internal void Refresh()
    {
        if (_dragged is not null)
        {
            return;
        }

        RefreshScreens();
        if (Screens.Count == 0)
        {
            Items.Clear();
            return;
        }

        var widgets = _manager.VisibleFrames()
            .OrderByDescending(w => w.Widget.IsBackdrop)
            .ThenByDescending(w => w.Widget.IsBackdrop ? (long)w.Frame.Width * w.Frame.Height : 0)
            .Select(w => w.Widget)
            .ToList();
        if (!widgets.Select(w => w.Id).SequenceEqual(Items.Select(i => i.Id)))
        {
            Items.Clear();
            foreach (var widget in widgets)
            {
                Items.Add(new LayoutItem(widget.Id));
            }
        }

        for (var i = 0; i < widgets.Count; i++)
        {
            Items[i].Describe(widgets[i]);
        }

        ReadFrames();
        if (_screenIndex < 0 && Items.Count > 0)
        {
            // Première ouverture : l'écran qui porte le plus de widgets.
            _screenIndex = Items.GroupBy(ScreenOf).OrderByDescending(g => g.Count()).First().Key;
        }

        ShowScreen();
    }

    /// <summary>Choisit le widget sous le curseur. Vrai si un déplacement peut commencer.</summary>
    internal bool Press(double x, double y)
    {
        Refresh();
        if (Items.LastOrDefault(i => i.IsShown && i.IsMovable && x >= i.X && x < i.X + i.Width && y >= i.Y && y < i.Y + i.Height) is not { } item)
        {
            return false;
        }

        Select(item.Id);
        var target = Target();
        if (IsStuck(target))
        {
            return false;
        }

        _dragged = target.Select(t => (t, t.Frame)).ToList();
        _grab = (x, y);
        _hasMoved = false;
        return true;
    }

    /// <summary>Déplace ce qui est tenu jusqu'à ce point du plan ; les widgets du bureau suivent.</summary>
    internal void DragTo(double x, double y, bool snaps)
    {
        if (_dragged is not { } dragged || Screen is not { } screen)
        {
            return;
        }

        var (dx, dy) = (x - _grab.X, y - _grab.Y);
        if (!_hasMoved && Math.Max(Math.Abs(dx), Math.Abs(dy)) < 3)
        {
            // Un simple clic ne déplace rien, même si la main tremble un peu.
            return;
        }

        if (!_hasMoved)
        {
            _hasMoved = true;
            Remember(dragged.Select(d => d.Item));
        }

        var scale = MapScale;
        var start = WidgetBlocks.Bounds([.. dragged.Select(d => d.Start)]);
        var others = Items.Where(i => i.IsShown && !dragged.Any(d => d.Item == i)).Select(i => i.Frame).ToList();
        var threshold = snaps ? SnapDistance / scale : -1;
        PixelRect[] edges = [.. others, screen.Bounds, screen.Work];
        PixelRect[] centers = [.. others, screen.Bounds];
        var (left, lineX) = Snapping.Snap(
            start.Left + (dx / scale), start.Width, edges.SelectMany(f => new double[] { f.Left, f.Right }), centers.Select(f => (f.Left + f.Right) / 2.0), threshold);
        var (top, lineY) = Snapping.Snap(
            start.Top + (dy / scale), start.Height, edges.SelectMany(f => new double[] { f.Top, f.Bottom }), centers.Select(f => (f.Top + f.Bottom) / 2.0), threshold);
        GuideX = lineX is { } gx ? Math.Clamp((gx - screen.Bounds.Left) * scale, 0, MapWidth - 1) : null;
        GuideY = lineY is { } gy ? Math.Clamp((gy - screen.Bounds.Top) * scale, 0, MapHeight - 1) : null;
        MoveTo(dragged, start, WidgetBlocks.KeepInside((int)Math.Round(left), (int)Math.Round(top), start.Width, start.Height, screen.Bounds));
    }

    internal void EndDrag()
    {
        if (_dragged is null)
        {
            return;
        }

        _dragged = null;
        (GuideX, GuideY) = (null, null);
        Refresh();
    }

    /// <summary>Déplace ce qui est choisi de quelques pixels (flèches du clavier).</summary>
    internal void Nudge(int dx, int dy)
    {
        var target = Target();
        if (_dragged is not null || target.Count == 0 || Screen is not { } screen || IsStuck(target))
        {
            return;
        }

        // Une suite d'appuis s'annule en une fois.
        var now = DateTime.UtcNow;
        if (now - _lastNudge > TimeSpan.FromSeconds(1))
        {
            Remember(target);
        }

        _lastNudge = now;
        var bounds = WidgetBlocks.Bounds([.. target.Select(t => t.Frame)]);
        MoveTo(
            target.Select(t => (t, t.Frame)).ToList(),
            bounds,
            WidgetBlocks.KeepInside(bounds.Left + dx, bounds.Top + dy, bounds.Width, bounds.Height, screen.Bounds));
    }

    internal void Select(Guid id)
    {
        if (_selected != id)
        {
            _lastNudge = default;
        }

        _selected = id;
        UpdateSelection();
    }

    private void PlaceAt(double x, double y)
    {
        var target = Target();
        if (target.Count == 0 || Screen is not { } screen || IsStuck(target))
        {
            return;
        }

        Remember(target);
        var bounds = WidgetBlocks.Bounds([.. target.Select(t => t.Frame)]);
        MoveTo(target.Select(t => (t, t.Frame)).ToList(), bounds, WidgetBlocks.Place(bounds, screen.Work, x, y));
    }

    private void SendToOtherScreen()
    {
        var target = Target();
        if (target.Count == 0 || Screen is not { } from || IsStuck(target))
        {
            return;
        }

        var next = (Screens.IndexOf(from) + 1) % Screens.Count;
        var to = Screens[next];
        Remember(target);
        var ratio = to.Dpi / from.Dpi;
        var bounds = WidgetBlocks.Bounds([.. target.Select(t => t.Frame)]);
        MoveTo(target.Select(t => (t, t.Frame)).ToList(), bounds, WidgetBlocks.Carry(bounds, from.Bounds, to.Bounds, ratio), ratio);
        _screenIndex = next;
        Refresh();
    }

    private void BringAllToPrimary()
    {
        Remember(Items.Where(i => i.IsMovable));
        _manager.BringAllToPrimary();
        _screenIndex = 0;
        Refresh();
    }

    private void Undo()
    {
        if (_dragged is not null || _undo.Count == 0)
        {
            return;
        }

        var places = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        _lastNudge = default;
        _manager.MoveFrames(places);
        ReadFrames();

        // Montre l'écran où les widgets sont revenus.
        if (Items.FirstOrDefault(i => places.Any(p => p.Id == i.Id)) is { } item)
        {
            _screenIndex = ScreenOf(item);
            _selected = item.Id;
        }

        Refresh();
    }

    /// <summary>Retient la place de ces widgets avant de les déplacer.</summary>
    private void Remember(IEnumerable<LayoutItem> items)
    {
        _undo.Add(items.Select(i => (i.Id, i.Frame.Left, i.Frame.Top)).ToList());
        if (_undo.Count > UndoLimit)
        {
            _undo.RemoveAt(0);
        }

        CommandManager.InvalidateRequerySuggested();
    }

    /// <summary>Déplace un ensemble de widgets sans changer leur arrangement.</summary>
    private void MoveTo(IReadOnlyList<(LayoutItem Item, PixelRect Start)> widgets, PixelRect bounds, (int Left, int Top) corner, double ratio = 1)
    {
        _manager.MoveFrames(widgets
            .Select(w => (
                w.Item.Id,
                corner.Left + (int)Math.Round((w.Start.Left - bounds.Left) * ratio),
                corner.Top + (int)Math.Round((w.Start.Top - bounds.Top) * ratio)))
            .ToList());
        ReadFrames();
        UpdateStatus();
    }

    private bool IsStuck(IReadOnlyList<LayoutItem> target)
    {
        if (target.FirstOrDefault(t => t.IsLocked) is not { } locked)
        {
            return false;
        }

        StatusText = L.T("« {0} » est verrouillé : déverrouillez-le pour le déplacer.", locked.Name);
        return true;
    }

    /// <summary>Widgets que l'on déplace : le bloc du widget choisi, ou lui seul.</summary>
    private IReadOnlyList<LayoutItem> Target()
    {
        var movable = Items.Where(i => i.IsMovable).ToList();
        var index = movable.FindIndex(i => i.Id == _selected);
        if (index < 0)
        {
            return [];
        }

        return MovesBlock
            ? WidgetBlocks.Around(index, movable.Select(i => (i.Frame, i.IsBackdrop)).ToList()).Select(i => movable[i]).ToList()
            : [movable[index]];
    }

    private void UpdateSelection()
    {
        var target = Target();
        foreach (var item in Items)
        {
            item.IsSelected = target.Contains(item);
        }

        UpdateStatus();
        CommandManager.InvalidateRequerySuggested();
    }

    private void UpdateStatus()
    {
        var target = Target();
        if (target.Count == 0 || Screen is not { } screen)
        {
            StatusText = L.T("Aucun widget à déplacer sur cet écran.");
            return;
        }

        var bounds = WidgetBlocks.Bounds([.. target.Select(t => t.Frame)]);
        var name = target.Count == 1 ? target[0].Name : L.T("Bloc de {0} widgets", target.Count);
        StatusText = L.T("{0} : {1} px du bord gauche, {2} px du haut", name, bounds.Left - screen.Bounds.Left, bounds.Top - screen.Bounds.Top);
    }

    private void RefreshScreens()
    {
        // Ordre : écran principal d'abord, puis de gauche à droite.
        var screens = NativeMethods.AllMonitors()
            .OrderByDescending(m => (m.Flags & NativeMethods.MonitorInfoPrimary) != 0)
            .ThenBy(m => m.Monitor.Left)
            .Select((m, i) => new LayoutScreen(
                (m.Flags & NativeMethods.MonitorInfoPrimary) != 0 ? L.T("Écran {0} · principal", i + 1) : L.T("Écran {0}", i + 1),
                string.Create(CultureInfo.CurrentCulture, $"{m.Monitor.Width} × {m.Monitor.Height}"),
                ToPixels(m.Monitor),
                ToPixels(m.Work),
                NativeMethods.DpiAt(m.Monitor),
                ChooseScreen))
            .ToList();
        if (screens.Select(s => (s.Label, s.Bounds, s.Work, s.Dpi)).SequenceEqual(Screens.Select(s => (s.Label, s.Bounds, s.Work, s.Dpi))))
        {
            return;
        }

        // Écran branché, débranché ou réorganisé : l'écran montré est choisi à nouveau.
        _screenIndex = -1;
        Screens.Clear();
        foreach (var screen in screens)
        {
            Screens.Add(screen);
        }

        OnPropertyChanged(nameof(HasSeveralScreens));

        static PixelRect ToPixels(NativeMethods.Rect r) => new(r.Left, r.Top, r.Right, r.Bottom);
    }

    private void ChooseScreen(LayoutScreen screen)
    {
        if (Screens.IndexOf(screen) is >= 0 and var index && index != _screenIndex)
        {
            _screenIndex = index;
            Refresh();
        }
    }

    /// <summary>Montre l'écran choisi, et choisit un widget dessus s'il n'y en a pas déjà un.</summary>
    private void ShowScreen()
    {
        foreach (var screen in Screens)
        {
            screen.Show(screen == Screen);
        }

        OnPropertyChanged(nameof(MapWidth));
        OnPropertyChanged(nameof(MapHeight));
        ReadFrames();
        if (!Items.Any(i => i.Id == _selected && i.IsShown && i.IsMovable))
        {
            _selected = Items.FirstOrDefault(i => i.IsShown && i.IsMovable)?.Id;
        }

        UpdateSelection();
    }

    private int ScreenOf(LayoutItem item) => WidgetBlocks.ScreenOf(item.Frame, [.. Screens.Select(s => s.Bounds)]);

    /// <summary>Relit la place réelle des widgets et la reporte sur le plan.</summary>
    private void ReadFrames()
    {
        if (Screen is not { } screen)
        {
            return;
        }

        var frames = _manager.VisibleFrames().ToDictionary(w => w.Widget.Id, w => w.Frame);
        var shown = Screens.IndexOf(screen);
        foreach (var item in Items)
        {
            if (frames.TryGetValue(item.Id, out var frame))
            {
                item.Frame = frame;
                item.Draw(screen.Bounds, MapScale, ScreenOf(item) == shown);
            }
        }
    }

    private void OnWidgetsChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(ProvisionalNotice));
        _refreshTimer.Stop();
        _refreshTimer.Start();
    }

    private void OnManagerPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WidgetManager.IsEditMode))
        {
            OnPropertyChanged(nameof(IsEditMode));
        }
        else if (e.PropertyName == nameof(WidgetManager.ProvisionalCount))
        {
            OnPropertyChanged(nameof(ProvisionalNotice));
        }
        else if (e.PropertyName == nameof(WidgetManager.AreHidden))
        {
            OnPropertyChanged(nameof(HiddenNotice));
            _refreshTimer.Stop();
            _refreshTimer.Start();
        }
    }
}

/// <summary>Emplacement proposé en un clic.</summary>
public sealed record LayoutSpot(string Label, ICommand Command);

/// <summary>Écran que le plan peut montrer.</summary>
public sealed class LayoutScreen(string label, string detail, PixelRect bounds, PixelRect work, double dpi, Action<LayoutScreen> choose) : ObservableObject
{
    private bool _isSelected;

    public string Label => label;

    public string Detail => detail;

    public PixelRect Bounds => bounds;

    /// <summary>Zone sans la barre des tâches.</summary>
    public PixelRect Work => work;

    public double Dpi => dpi;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (SetProperty(ref _isSelected, value) && value)
            {
                choose(this);
            }
        }
    }

    /// <summary>Coche l'écran montré, sans le choisir à nouveau.</summary>
    internal void Show(bool isShown) => SetProperty(ref _isSelected, isShown, nameof(IsSelected));
}

/// <summary>Widget dessiné sur le plan.</summary>
public sealed class LayoutItem(Guid id) : ObservableObject
{
    private string _name = string.Empty;
    private bool _isSelected;
    private bool _isShown;
    private double _x;
    private double _y;
    private double _width;
    private double _height;

    public Guid Id => id;

    /// <summary>Place réelle à l'écran.</summary>
    public PixelRect Frame { get; internal set; }

    public bool IsBackdrop { get; private set; }

    public bool IsLocked { get; private set; }

    /// <summary>Faux dans la barre des tâches : le widget y garde sa place lui-même.</summary>
    public bool IsMovable { get; private set; }

    public string Name
    {
        get => _name;
        private set => SetProperty(ref _name, value);
    }

    public bool IsSelected
    {
        get => _isSelected;
        internal set => SetProperty(ref _isSelected, value);
    }

    /// <summary>Le widget est sur l'écran montré.</summary>
    public bool IsShown
    {
        get => _isShown;
        private set => SetProperty(ref _isShown, value);
    }

    public double X
    {
        get => _x;
        private set => SetProperty(ref _x, value);
    }

    public double Y
    {
        get => _y;
        private set => SetProperty(ref _y, value);
    }

    public double Width
    {
        get => _width;
        private set => SetProperty(ref _width, value);
    }

    public double Height
    {
        get => _height;
        private set => SetProperty(ref _height, value);
    }

    internal void Describe(WidgetViewModel widget)
    {
        Name = widget.Name;
        IsBackdrop = widget.IsBackdrop;
        IsLocked = widget.IsLocked;
        IsMovable = !widget.IsInTaskbar;
    }

    internal void Draw(PixelRect screen, double scale, bool isShown)
    {
        X = (Frame.Left - screen.Left) * scale;
        Y = (Frame.Top - screen.Top) * scale;
        Width = Math.Max(4, Frame.Width * scale);
        Height = Math.Max(4, Frame.Height * scale);
        IsShown = isShown;
    }
}
