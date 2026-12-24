using System.Globalization;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using PcSensorStudio.App.Infrastructure;
using PcSensorStudio.App.Windowing;

namespace PcSensorStudio.App.Widgets;

/// <summary>
/// Section « Disposition » : plan des écrans avec l'emplacement des widgets affichés.
/// </summary>
public sealed class LayoutViewModel : ObservableObject, IDisposable
{
    /// <summary>Taille de la zone de dessin du plan.</summary>
    public const double MapWidth = 760;
    public const double MapHeight = 300;

    private readonly WidgetManager _manager;
    private readonly DispatcherTimer _refreshTimer;
    private IReadOnlyList<MapBox> _monitors = [];
    private IReadOnlyList<MapBox> _widgets = [];

    public LayoutViewModel(WidgetManager manager)
    {
        _manager = manager;
        BringAllToPrimaryCommand = new RelayCommand(() =>
        {
            _manager.BringAllToPrimary();
            ScheduleRefresh();
        });
        RefreshCommand = new RelayCommand(Refresh);

        // Regroupe les rafraîchissements pendant un déplacement de widget.
        _refreshTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(250) };
        _refreshTimer.Tick += (_, _) =>
        {
            _refreshTimer.Stop();
            Refresh();
        };

        _manager.WidgetsChanged += OnWidgetsChanged;
        _manager.PropertyChanged += OnManagerPropertyChanged;
        Refresh();
    }

    public IReadOnlyList<MapBox> Monitors
    {
        get => _monitors;
        private set => SetProperty(ref _monitors, value);
    }

    public IReadOnlyList<MapBox> WidgetBoxes
    {
        get => _widgets;
        private set => SetProperty(ref _widgets, value);
    }

    public double Width => MapWidth;

    public double Height => MapHeight;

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

    public ICommand RefreshCommand { get; }

    public void Dispose()
    {
        _refreshTimer.Stop();
        _manager.WidgetsChanged -= OnWidgetsChanged;
        _manager.PropertyChanged -= OnManagerPropertyChanged;
    }

    private void Refresh()
    {
        var monitors = NativeMethods.AllMonitors();
        if (monitors.Count == 0)
        {
            Monitors = [];
            WidgetBoxes = [];
            return;
        }

        // Rectangle englobant tous les écrans (bureau virtuel), mis à l'échelle de la zone de dessin.
        var left = monitors.Min(m => m.Monitor.Left);
        var top = monitors.Min(m => m.Monitor.Top);
        var right = monitors.Max(m => m.Monitor.Right);
        var bottom = monitors.Max(m => m.Monitor.Bottom);
        var scale = Math.Min(MapWidth / Math.Max(1, right - left), MapHeight / Math.Max(1, bottom - top));
        var offsetX = (MapWidth - ((right - left) * scale)) / 2;
        var offsetY = (MapHeight - ((bottom - top) * scale)) / 2;

        MapBox ToBox(NativeMethods.Rect rect, string label, string detail, Brush? accent = null) => new(
            offsetX + ((rect.Left - left) * scale),
            offsetY + ((rect.Top - top) * scale),
            Math.Max(4, rect.Width * scale),
            Math.Max(4, rect.Height * scale),
            label,
            detail,
            accent);

        // Ordre : écran principal d'abord, puis de gauche à droite.
        var ordered = monitors
            .OrderByDescending(m => (m.Flags & NativeMethods.MonitorInfoPrimary) != 0)
            .ThenBy(m => m.Monitor.Left)
            .ToList();
        Monitors = ordered
            .Select((m, i) => ToBox(
                m.Monitor,
                (m.Flags & NativeMethods.MonitorInfoPrimary) != 0 ? L.T("Écran {0} · principal", i + 1) : L.T("Écran {0}", i + 1),
                string.Create(CultureInfo.CurrentCulture, $"{m.Monitor.Width} × {m.Monitor.Height}")))
            .ToList();

        WidgetBoxes = _manager.VisibleBounds()
            .Select(w => ToBox(w.Bounds, w.Widget.Name, string.Empty, Brushes.Transparent))
            .ToList();
    }

    private void ScheduleRefresh()
    {
        _refreshTimer.Stop();
        _refreshTimer.Start();
    }

    private void OnWidgetsChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(ProvisionalNotice));
        ScheduleRefresh();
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
            ScheduleRefresh();
        }
    }
}

/// <summary>Rectangle du plan (écran ou widget), déjà mis à l'échelle.</summary>
public sealed record MapBox(double X, double Y, double Width, double Height, string Label, string Detail, Brush? Accent);
