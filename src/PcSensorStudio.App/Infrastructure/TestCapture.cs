#if DEBUG
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using PcSensorStudio.App.Services;
using PcSensorStudio.App.Widgets;
using PcSensorStudio.App.Windowing;
using PcSensorStudio.Core.Sensors;
using PcSensorStudio.Storage;

namespace PcSensorStudio.App.Infrastructure;

/// <summary>
/// Captures d'écran des tests d'interface (tools/Invoke-HiddenTest.ps1), absentes de la version installée.
/// Windows n'affiche rien sur le bureau invisible des tests : l'application dessine donc elle-même sa fenêtre.
/// </summary>
/// <remarks>
/// Le test crée un fichier dans le dossier de réglages ; il est supprimé une fois la demande traitée :
/// <c>capture.request</c> (fenêtre principale, dans <c>capture.png</c>), <c>widgets.request</c> (widgets du bureau, dans
/// leur ordre d'affichage, dans <c>widgets.png</c>), <c>drag.request</c> (« x1 y1 x2 y2 » : glisser dans la disposition d'un
/// panneau, la souris n'existant pas sur le bureau invisible), <c>plan.request</c> (pareil, sur le plan des écrans), <c>stretch.request</c> (« dx dy » : étirer le premier fond),
/// <c>frames.request</c> (cherche le contour du mode édition sur chaque widget, à toutes les tailles, dans <c>frames.txt</c>),
/// <c>reorder.request</c> (« de vers » : tirer une ligne de « Mes widgets » à la place d'une autre), <c>volume.request</c>
/// (« hover », « leave », « wheel 120 », « click 0.5 », « mute » : gestes sur le premier widget de volume, dont le son est
/// simulé), <c>status.request</c> (nom d'un <see cref="SourceState"/> à simuler, ou vide pour revenir au vrai ; « hwinfo » suivi du nom :
/// état de HWiNFO, sans toucher au reste).
/// </remarks>
internal static class TestCapture
{
    private static DispatcherTimer? _timer;
    private static PretendingSource? _source;

    private static bool IsTesting => Environment.GetEnvironmentVariable("PCSENSORSTUDIO_TEST") == "1";

    /// <summary>Pendant un test, la source peut faire croire à une coupure.</summary>
    public static ISensorSource Wrap(ISensorSource source) => IsTesting ? _source = new PretendingSource(source) : source;

    public static void StartIfTesting()
    {
        if (!IsTesting)
        {
            return;
        }

        // Le vrai volume du PC ne doit pas bouger pendant un test.
        SystemVolume.OutputFactory = () => new PretendedOutput();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        _timer.Tick += (_, _) =>
        {
            CaptureIfRequested();
            CaptureWidgetsIfRequested();
            DragIfRequested();
            DragOnPlanIfRequested();
            StretchIfRequested();
            CheckFramesIfRequested();
            ReorderIfRequested();
            UseVolumeIfRequested();
            PretendStatusIfRequested();
        };
        _timer.Start();
    }

    private static void CaptureIfRequested()
    {
        var request = Path.Combine(AppPaths.ConfigurationDirectory, "capture.request");
        if (!File.Exists(request) || Application.Current.MainWindow is not { Content: FrameworkElement content } window)
        {
            return;
        }

        var size = new Size(window.ActualWidth, window.ActualHeight);
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            // Couleur unie à la place du fond Mica, fourni par Windows.
            context.DrawRectangle(content.TryFindResource("WindowSolidBrush") as Brush ?? Brushes.Black, null, new Rect(size));
            context.DrawRectangle(new VisualBrush(content) { Stretch = Stretch.None }, null, new Rect(size));
        }

        Save(visual, size, "capture.png");
        File.Delete(request);
    }

    private static void CaptureWidgetsIfRequested()
    {
        var request = Path.Combine(AppPaths.ConfigurationDirectory, "widgets.request");
        if (!File.Exists(request))
        {
            return;
        }

        // Du plus bas au plus haut, comme Windows les dessine.
        var order = NativeMethods.WindowsFromTop().Reverse().ToList();
        var windows = Application.Current.Windows.OfType<WidgetWindow>()
            .Where(w => w.IsVisible && w.Frame() is not null)
            .OrderBy(w => order.IndexOf(w.Handle))
            .ToList();
        if (windows.Count > 0)
        {
            var left = windows.Min(w => w.Left);
            var top = windows.Min(w => w.Top);
            var size = new Size(windows.Max(w => w.Left + w.ActualWidth) - left, windows.Max(w => w.Top + w.ActualHeight) - top);
            var visual = new DrawingVisual();
            using (var context = visual.RenderOpen())
            {
                context.DrawRectangle(Brushes.SteelBlue, null, new Rect(size));
                foreach (var window in windows)
                {
                    var bounds = new Rect(window.Left - left, window.Top - top, window.ActualWidth, window.ActualHeight);
                    context.DrawRectangle(new VisualBrush((Visual)window.Content) { Stretch = Stretch.None }, null, bounds);
                }
            }

            Save(visual, size, "widgets.png");
        }

        File.WriteAllLines(Path.Combine(AppPaths.ConfigurationDirectory, "widgets.txt"), windows.Select(w => $"{w.ViewModel.Name}|{w.Handle}|{w.Frame()}"));
        File.Delete(request);
    }

    private static void DragIfRequested()
    {
        var request = Path.Combine(AppPaths.ConfigurationDirectory, "drag.request");
        if (!File.Exists(request) || Application.Current.MainWindow is not { } window || Find<PanelDesigner>(window) is not { } designer)
        {
            return;
        }

        var values = File.ReadAllText(request).Split(' ').Select(v => double.Parse(v, CultureInfo.InvariantCulture)).ToArray();
        var (from, to) = (new Point(values[0], values[1]), new Point(values[2], values[3]));
        if (designer.Press(from))
        {
            // En plusieurs étapes, comme une vraie souris.
            for (var i = 1; i <= 10; i++)
            {
                designer.DragTo(from + ((to - from) * i / 10), snaps: true);
                designer.UpdateLayout();
            }

            designer.EndDrag();
        }

        File.Delete(request);
    }

    private static void DragOnPlanIfRequested()
    {
        var request = Path.Combine(AppPaths.ConfigurationDirectory, "plan.request");
        if (!File.Exists(request) || Application.Current.MainWindow is not { } window || Find<LayoutView>(window) is not { DataContext: LayoutViewModel model })
        {
            return;
        }

        var values = File.ReadAllText(request).Split(' ').Select(v => double.Parse(v, CultureInfo.InvariantCulture)).ToArray();
        if (model.Press(values[0], values[1]))
        {
            for (var i = 1; i <= 20; i++)
            {
                model.DragTo(values[0] + ((values[2] - values[0]) * i / 20), values[1] + ((values[3] - values[1]) * i / 20), snaps: true);
            }

            model.EndDrag();
        }

        File.Delete(request);
    }

    private static void StretchIfRequested()
    {
        var request = Path.Combine(AppPaths.ConfigurationDirectory, "stretch.request");
        if (File.Exists(request) && Application.Current.Windows.OfType<WidgetWindow>().FirstOrDefault(w => w.ViewModel.IsBackdrop) is { } window)
        {
            var values = File.ReadAllText(request).Split(' ').Select(v => int.Parse(v, CultureInfo.InvariantCulture)).ToArray();
            window.BeginStretch();
            window.Stretch(values[0], values[1]);
            File.Delete(request);
        }
    }

    /// <summary>Une ligne par taille où il manque un côté du contour, puis le nombre de tailles vérifiées.</summary>
    private static void CheckFramesIfRequested()
    {
        var request = Path.Combine(AppPaths.ConfigurationDirectory, "frames.request");
        if (!File.Exists(request))
        {
            return;
        }

        var lines = new List<string>();
        var count = 0;
        foreach (var window in Application.Current.Windows.OfType<WidgetWindow>().Where(w => w.IsVisible && !w.ViewModel.IsBackdrop))
        {
            var definition = window.ViewModel.Definition;
            for (var percent = 50; percent <= 300; percent += 5)
            {
                window.ViewModel.ApplyDefinition(definition with { Scale = percent / 100.0 });
                window.UpdateLayout();
                count++;
                if (MissingFrameSides(window) is { Length: > 0 } missing)
                {
                    lines.Add($"{window.ViewModel.Name} {percent} % ({window.ActualWidth}x{window.ActualHeight}) : {missing}");
                }
            }

            window.ViewModel.ApplyDefinition(definition);
        }

        lines.Add($"{count} tailles vérifiées");
        File.WriteAllLines(Path.Combine(AppPaths.ConfigurationDirectory, "frames.txt"), lines);
        File.Delete(request);
    }

    private static string MissingFrameSides(WidgetWindow window)
    {
        var (width, height) = ((int)window.ActualWidth, (int)window.ActualHeight);
        var image = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        image.Render(window);
        var pixels = new int[width * height];
        image.CopyPixels(pixels, width * 4, 0);

        // Le contour passe dans la marge de la fenêtre, où rien d'autre n'est dessiné : ses tirets doivent en couvrir une bonne part.
        bool Drawn(int x, int y) => (pixels[(y * width) + x] >>> 24) > 60;
        bool Side(int length, Func<int, int, bool> drawn) => Enumerable.Range(12, Math.Max(1, length - 24)).Count(i => Enumerable.Range(1, 4).Any(d => drawn(i, d))) > (length - 24) * 0.35;
        var sides = new List<string>();
        if (!Side(width, (i, d) => Drawn(i, d)))
        {
            sides.Add("haut");
        }

        if (!Side(width, (i, d) => Drawn(i, height - 1 - d)))
        {
            sides.Add("bas");
        }

        if (!Side(height, (i, d) => Drawn(d, i)))
        {
            sides.Add("gauche");
        }

        if (!Side(height, (i, d) => Drawn(width - 1 - d, i)))
        {
            sides.Add("droite");
        }

        return string.Join(", ", sides);
    }

    private static void ReorderIfRequested()
    {
        var request = Path.Combine(AppPaths.ConfigurationDirectory, "reorder.request");
        if (!File.Exists(request) || Application.Current.MainWindow is not { } window || Find<WidgetsView>(window) is not { DataContext: WidgetsViewModel model } view)
        {
            return;
        }

        var values = File.ReadAllText(request).Split(' ').Select(v => int.Parse(v, CultureInfo.InvariantCulture)).ToArray();
        var rows = view.Rows();
        var (from, to) = (rows[values[0]], rows[values[1]]);
        var (start, end) = (from.Top + 15, to.Top + (values[1] > values[0] ? to.Height - 5 : 5));
        view.BeginDrag(model.Entries[values[0]]);
        for (var i = 1; i <= 40; i++)
        {
            view.DragTo(start + ((end - start) * i / 40));
        }

        view.EndDrag();
        File.Delete(request);
    }

    private static void UseVolumeIfRequested()
    {
        var request = Path.Combine(AppPaths.ConfigurationDirectory, "volume.request");
        if (!File.Exists(request) || Application.Current.Windows.OfType<WidgetWindow>().FirstOrDefault(w => w.ViewModel is VolumeWidgetViewModel) is not { } window
            || Find<VolumeView>(window) is not { } view)
        {
            return;
        }

        var words = File.ReadAllText(request).Split(' ');
        var value = words.Length > 1 ? double.Parse(words[1], CultureInfo.InvariantCulture) : 0;
        switch (words[0])
        {
            case "hover":
                view.ShowMuteButton(true);
                break;
            case "leave":
                view.ShowMuteButton(false);
                break;
            case "wheel":
                view.RaiseEvent(new System.Windows.Input.MouseWheelEventArgs(System.Windows.Input.Mouse.PrimaryDevice, Environment.TickCount, (int)value)
                {
                    RoutedEvent = UIElement.MouseWheelEvent,
                });
                break;
            case "click":
                view.SetFrom(value * view.Bar.ActualWidth);
                break;
            case "mute":
                view.MuteButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                break;
        }

        File.WriteAllText(Path.Combine(AppPaths.ConfigurationDirectory, "volume.txt"), $"{SystemVolume.Shared.Text}|{SystemVolume.Shared.Level}|{SystemVolume.Shared.IsMuted}|icône {view.MuteButton.Opacity:0.0}");
        File.Delete(request);
    }

    private static void PretendStatusIfRequested()
    {
        var request = Path.Combine(AppPaths.ConfigurationDirectory, "status.request");
        if (File.Exists(request))
        {
            var words = File.ReadAllText(request).Split(' ', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            var status = Enum.TryParse<SourceState>(words.LastOrDefault(), out var state)
                ? new SourceStatus(state, "Message de l'état simulé.", "Marche à suivre simulée.")
                : null;
            if (words.FirstOrDefault() == "hwinfo")
            {
                _source?.PretendExtra(status);
            }
            else
            {
                _source?.Pretend(status);
            }

            File.Delete(request);
        }
    }

    private static T? Find<T>(DependencyObject parent)
        where T : FrameworkElement
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if ((child is T { IsVisible: true } match ? match : Find<T>(child)) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    private static void Save(DrawingVisual visual, Size size, string name)
    {
        var image = new RenderTargetBitmap((int)Math.Ceiling(size.Width), (int)Math.Ceiling(size.Height), 96, 96, PixelFormats.Pbgra32);
        image.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var file = File.Create(Path.Combine(AppPaths.ConfigurationDirectory, name));
        encoder.Save(file);
    }

    private sealed class PretendingSource : ISensorSource
    {
        private readonly ISensorSource _real;
        private SourceStatus? _pretended;
        private SourceStatus? _pretendedExtra;

        public PretendingSource(ISensorSource real)
        {
            _real = real;
            real.SnapshotAvailable += (_, snapshot) =>
            {
                if (_pretended is null)
                {
                    SnapshotAvailable?.Invoke(this, snapshot);
                }
            };
            real.StatusChanged += (_, status) =>
            {
                if (_pretended is null)
                {
                    StatusChanged?.Invoke(this, status);
                }
            };
        }

        public event EventHandler<SensorSnapshot>? SnapshotAvailable;

        public event EventHandler<SourceStatus>? StatusChanged;

        public SourceStatus Status => _pretended ?? _real.Status;

        public SourceStatus? ExtraStatus => _pretendedExtra ?? _real.ExtraStatus;

        public SensorSnapshot? LatestSnapshot => _real.LatestSnapshot;

        public TimeSpan Interval
        {
            get => _real.Interval;
            set => _real.Interval = value;
        }

        public void Start() => _real.Start();

        public void Dispose() => _real.Dispose();

        public void PretendExtra(SourceStatus? status)
        {
            _pretendedExtra = status;
            StatusChanged?.Invoke(this, Status);
        }

        public void Pretend(SourceStatus? status)
        {
            _pretended = status;
            StatusChanged?.Invoke(this, Status);
        }
    }

    private sealed class PretendedOutput : IAudioOutput
    {
        private double _level = 0.04;
        private bool _isMuted;

        public event EventHandler? Changed;

        public bool TryRead(out double level, out bool isMuted)
        {
            (level, isMuted) = (_level, _isMuted);
            return true;
        }

        public void SetLevel(double level)
        {
            _level = level;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public void SetMuted(bool isMuted)
        {
            _isMuted = isMuted;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public void Dispose()
        {
        }
    }
}
#endif
