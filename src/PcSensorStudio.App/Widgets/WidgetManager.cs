using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using PcSensorStudio.App.Infrastructure;
using PcSensorStudio.App.Services;
using PcSensorStudio.Core.History;
using PcSensorStudio.Core.Sensors;
using PcSensorStudio.Core.Widgets;
using PcSensorStudio.Storage;

namespace PcSensorStudio.App.Widgets;

/// <summary>
/// Gère tous les widgets : création, fenêtres, mise à jour des valeurs, mode édition, masquage et enregistrement.
/// </summary>
/// <remarks>
/// <para>Les valeurs ne sont mises à jour que pour les widgets affichés : masquer les widgets supprime leur coût.</para>
/// <para>L'enregistrement est regroupé (une demi-seconde après la dernière modification) pour ne pas écrire
/// le fichier à chaque pixel pendant un déplacement.</para>
/// </remarks>
public sealed class WidgetManager : ObservableObject, IWidgetHost, IDisposable
{
    private readonly JsonWidgetStore _store;
    private readonly SensorHub _hub;
    private readonly SettingsService _settings;
    private readonly Dictionary<Guid, WidgetWindow> _windows = [];
    private readonly List<WidgetWindow> _copies = [];
    private readonly SensorHistory _history = new();
    private readonly DispatcherTimer _saveTimer;
    private readonly DispatcherTimer _clockTimer;
    private readonly DispatcherTimer _screenTimer;
    private readonly DispatcherTimer _simulationTimer;
    private SensorSnapshot? _simulated;
    private long _simulationStep;
    private bool _isEditMode;
    private bool _areHidden;
    private bool _sensorsSeen;
    private bool _disposed;
    private bool _isMovingSeveral;
    private HashSet<Guid>? _replaced;

    public WidgetManager(JsonWidgetStore store, SensorHub hub, SettingsService settings)
    {
        _store = store;
        _hub = hub;
        _settings = settings;
        _areHidden = settings.Current.WidgetsHidden;

        _saveTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(500) };
        _saveTimer.Tick += (_, _) => SaveNow();

        _screenTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1.5) };
        _screenTimer.Tick += (_, _) => CheckScreens();

        _simulationTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = hub.Interval };
        _simulationTimer.Tick += (_, _) => Simulate();

        _clockTimer = new DispatcherTimer(DispatcherPriority.Background);
        _clockTimer.Tick += OnClockTick;

        _hub.SnapshotUpdated += OnSensorsUpdated;
        _hub.PropertyChanged += OnHubPropertyChanged;
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
    }

    /// <summary>Tous les widgets, dans l'ordre choisi par l'utilisateur (celui de leur création au départ).</summary>
    public ObservableCollection<WidgetViewModel> Widgets { get; } = [];

    /// <summary>Un widget a changé (position, réglages, capteurs) ou la liste a changé.</summary>
    public event EventHandler? WidgetsChanged;

    /// <summary>Mode édition : déplacement et redimensionnement à la souris, widgets temporairement au premier plan.</summary>
    public bool IsEditMode
    {
        get => _isEditMode;
        set
        {
            if (!SetProperty(ref _isEditMode, value))
            {
                return;
            }

            if (value && _areHidden)
            {
                AreHidden = false;
            }

            foreach (var widget in Widgets)
            {
                widget.IsEditMode = value;
            }

            // Les fonds se placent par rapport aux autres widgets : ils passent au premier plan en dernier, et
            // retournent sur le bureau en premier.
            foreach (var window in AllWindows.OrderBy(w => w.ViewModel.IsBackdrop == value).ToList())
            {
                window.ApplyBehavior();
            }

            AppLog.Info(value ? "Mode édition activé." : "Mode édition désactivé.");
        }
    }

    /// <summary>
    /// Les widgets affichent des valeurs inventées, renouvelées au rythme d'actualisation choisi dans Paramètres. Jamais enregistré :
    /// l'application redémarre toujours avec les vraies valeurs, qui continuent d'être relevées pendant ce temps.
    /// </summary>
    public bool IsSimulating
    {
        get => _simulated is not null;
        set
        {
            if (value == IsSimulating || (value && !CanSimulate))
            {
                return;
            }

            if (value)
            {
                Simulate();
                _simulationTimer.Start();
            }
            else
            {
                _simulationTimer.Stop();
                _simulated = null;
                foreach (var widget in Widgets)
                {
                    RefreshWidget(widget);
                }
            }

            AppLog.Info(value ? "Simulation des capteurs activée." : "Simulation des capteurs désactivée.");
            OnPropertyChanged();
        }
    }

    /// <summary>La simulation reprend la liste des capteurs du PC : elle doit avoir été lue au moins une fois.</summary>
    public bool CanSimulate => _hub.Snapshot is not null;

    /// <summary>Tous les widgets sont masqués temporairement (ils réapparaissent au même endroit).</summary>
    public bool AreHidden
    {
        get => _areHidden;
        set
        {
            if (!SetProperty(ref _areHidden, value))
            {
                return;
            }

            if (value && _isEditMode)
            {
                IsEditMode = false;
            }

            _settings.Update(s => s with { WidgetsHidden = value });
            SyncWindows();
        }
    }

    /// <summary>Charge les widgets enregistrés et ouvre leurs fenêtres.</summary>
    public void Start()
    {
        FontLibrary.Changed += OnFontsChanged;
        foreach (var definition in _store.Load())
        {
            Widgets.Add(CreateViewModel(TranslateNames(definition)));
        }

        if (_store.LastLoadProblem is { } problem)
        {
            AppLog.Error(problem);
        }

        AppLog.Info($"{Widgets.Count} widget(s) chargé(s).");
        SyncWindows();
        KeepNamesLanguage();
        ScheduleClock();
    }

    /// <summary>La langue de l'application a changé : les widgets sont refaits au même endroit, leurs courbes sont gardées.</summary>
    public void ApplyLanguage()
    {
        foreach (var id in _windows.Keys.ToList())
        {
            CloseWindow(id);
        }

        for (var i = 0; i < Widgets.Count; i++)
        {
            Widgets[i] = CreateViewModel(TranslateNames(Widgets[i].Definition));
        }

        SyncWindows();
        KeepNamesLanguage();
        WidgetsChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Traduit les noms donnés par l'application ; ceux écrits par l'utilisateur ne changent pas.</summary>
    private WidgetDefinition TranslateNames(WidgetDefinition definition) =>
        DefaultTexts.Translate(definition, _settings.Current.WidgetsLanguage ?? L.SourceLanguage, L.Current);

    /// <summary>Enregistre les noms traduits, avec leur langue.</summary>
    private void KeepNamesLanguage()
    {
        if ((_settings.Current.WidgetsLanguage ?? L.SourceLanguage) != L.Current)
        {
            SaveNow();
            _settings.Update(s => s with { WidgetsLanguage = L.Current });
        }
    }

    public WidgetViewModel? Find(Guid id) => Widgets.FirstOrDefault(w => w.Id == id);

    /// <summary>Ajoute un widget et l'affiche.</summary>
    public void Add(WidgetDefinition definition)
    {
        var widget = CreateViewModel(definition.Normalize());
        Widgets.Add(widget);
        AppLog.Info($"Widget ajouté : {widget.Name} ({widget.Definition.Kind}).");
        if (_areHidden)
        {
            AreHidden = false;
        }

        SyncWindows();
        Changed();
    }

    /// <summary>Modifie un widget (réglages, capteurs) et applique le changement immédiatement.</summary>
    public void Update(Guid id, Func<WidgetDefinition, WidgetDefinition> change)
    {
        if (Find(id) is not { } widget)
        {
            return;
        }

        var updated = change(widget.Definition).Normalize();
        if (updated.Kind != widget.Definition.Kind)
        {
            // Nouveau type : nouveau modèle et nouvelle fenêtre, au même endroit de la liste.
            var index = Widgets.IndexOf(widget);
            CloseWindow(id);
            Widgets[index] = CreateViewModel(updated);
            SyncWindows();
            Changed();
            return;
        }

        widget.ApplyDefinition(updated);
        foreach (var window in AllWindows.Where(w => w.ViewModel == widget).ToList())
        {
            window.ApplyBehavior();
        }

        RefreshWidget(widget);
        SyncWindows();
        Changed();
    }

    /// <summary>
    /// Remplace tous les widgets (application d'un profil). Les widgets sans position sont placés automatiquement
    /// sur l'écran principal, sans se recouvrir.
    /// </summary>
    public void ReplaceAll(IEnumerable<WidgetDefinition> definitions)
    {
        foreach (var id in _windows.Keys.ToList())
        {
            CloseWindow(id);
        }

        Widgets.Clear();
        foreach (var definition in definitions)
        {
            Widgets.Add(CreateViewModel(definition.Normalize()));
        }

        AppLog.Info($"Disposition remplacée : {Widgets.Count} widget(s).");
        if (_areHidden)
        {
            AreHidden = false;
        }

        SyncWindows();
        Changed();
    }

    /// <summary>
    /// Position du widget à l'écran, telle qu'on la voit (sans la marge invisible de sa fenêtre), en pixels depuis le coin
    /// supérieur gauche de l'écran principal.
    /// </summary>
    public (int X, int Y) PositionOf(Guid id)
    {
        if (_windows.TryGetValue(id, out var window) && window.Frame() is { } frame)
        {
            return (frame.Left, frame.Top);
        }

        var margin = (int)WidgetWindow.FrameMargin;
        return Find(id)?.Definition is { Left: { } left, Top: { } top } ? (left + margin, top + margin) : (0, 0);
    }

    /// <summary>Place le widget à la position donnée (voir <see cref="PositionOf"/>). Faux : elle est hors des écrans.</summary>
    public bool TryMoveTo(Guid id, int x, int y)
    {
        if (!ScreenTracking.IsOnScreen(x, y, Windowing.NativeMethods.MonitorRects()))
        {
            return false;
        }

        if (_windows.TryGetValue(id, out var window))
        {
            window.MoveFrameTo(x, y);
        }
        else
        {
            var margin = (int)WidgetWindow.FrameMargin;
            ((IWidgetHost)this).ReportPosition(id, x - margin, y - margin);
        }

        return true;
    }

    /// <summary>Place réelle des widgets affichés, telle qu'on la voit (sans la marge invisible de leur fenêtre).</summary>
    internal IReadOnlyList<(WidgetViewModel Widget, PixelRect Frame)> VisibleFrames()
    {
        var result = new List<(WidgetViewModel, PixelRect)>();
        foreach (var widget in Widgets)
        {
            if (_windows.TryGetValue(widget.Id, out var window) && window.IsVisible && window.Frame() is { } frame)
            {
                result.Add((widget, frame));
            }
        }

        return result;
    }

    /// <summary>Déplace plusieurs widgets d'un coup, signalés comme un seul changement. Ceux qui sortiraient des écrans restent en place.</summary>
    internal void MoveFrames(IReadOnlyList<(Guid Id, int X, int Y)> places)
    {
        var monitors = Windowing.NativeMethods.MonitorRects();
        _isMovingSeveral = true;
        try
        {
            foreach (var (id, x, y) in places)
            {
                if (_windows.TryGetValue(id, out var window) && window.Frame() is { } frame
                    && monitors.Any(m => x < m.Right && x + frame.Width > m.Left && y < m.Bottom && y + frame.Height > m.Top))
                {
                    window.MoveFrameTo(x, y);
                }
            }
        }
        finally
        {
            _isMovingSeveral = false;
        }

        Changed();
    }

    /// <summary>Change la place d'un widget dans la liste. Sans effet sur le bureau.</summary>
    public void Move(Guid id, int index)
    {
        if (Find(id) is { } widget && Widgets.IndexOf(widget) is var current && index != current && index >= 0 && index < Widgets.Count)
        {
            Widgets.Move(current, index);
            Changed();
        }
    }

    /// <summary>Copie des définitions actuelles (enregistrement d'un profil).</summary>
    public IReadOnlyList<WidgetDefinition> Snapshot() => Widgets.Select(w => w.Definition).ToList();

    /// <summary>Ajoute une copie d'un widget, à un emplacement libre.</summary>
    public void Duplicate(Guid id)
    {
        if (Find(id) is { } widget)
        {
            Add(widget.Definition with { Id = Guid.NewGuid(), Name = L.T("{0} (copie)", widget.Name), Left = null, Top = null });
        }
    }

    public void Remove(Guid id)
    {
        if (Find(id) is not { } widget)
        {
            return;
        }

        Widgets.Remove(widget);
        CloseWindow(id);
        AppLog.Info($"Widget supprimé : {widget.Name}.");
        Changed();
    }

    /// <summary>Ajoute un capteur à la fin d'un widget.</summary>
    public void AddItem(Guid id, WidgetItem item) =>
        Update(id, d => d with { Items = [.. d.Items, item] });

    /// <summary>Retire un élément (capteur ou horloge) d'un widget.</summary>
    public void RemoveItem(Guid id, WidgetItem item) =>
        Update(id, d => d with { Items = d.Items.Where(i => !ReferenceEquals(i, item)).ToList() });

    /// <summary>Ramène tous les widgets affichés sur l'écran principal, en cascade.</summary>
    public void BringAllToPrimary()
    {
        // Replacés un par un : seuls les widgets déjà replacés comptent comme emplacements occupés.
        _replaced = [];
        try
        {
            foreach (var widget in Widgets)
            {
                if (_windows.TryGetValue(widget.Id, out var window) && window.IsVisible)
                {
                    window.PlaceOnPrimary();
                    _replaced.Add(widget.Id);
                }
            }
        }
        finally
        {
            _replaced = null;
        }
    }

    /// <summary>Position et taille actuelles des fenêtres affichées, en pixels de l'écran.</summary>
    internal IReadOnlyList<(WidgetViewModel Widget, Windowing.NativeMethods.Rect Bounds)> VisibleBounds()
    {
        var result = new List<(WidgetViewModel, Windowing.NativeMethods.Rect)>();
        foreach (var widget in Widgets)
        {
            if (_windows.TryGetValue(widget.Id, out var window)
                && window.IsVisible
                && new System.Windows.Interop.WindowInteropHelper(window).Handle is var handle
                && handle != IntPtr.Zero
                && Windowing.NativeMethods.GetWindowRect(handle, out var rect))
            {
                result.Add((widget, rect));
            }
        }

        return result;
    }

    /// <summary>Enregistre immédiatement (fermeture de l'application, fin de session Windows).</summary>
    public void SaveNow()
    {
        _saveTimer.Stop();
        try
        {
            _store.Save(Widgets.Select(w => w.Definition));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Error("Enregistrement des widgets impossible.", ex);
        }
    }

    public void Dispose()
    {
        FontLibrary.Changed -= OnFontsChanged;
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_saveTimer.IsEnabled)
        {
            SaveNow();
        }

        _clockTimer.Stop();
        _screenTimer.Stop();
        _simulationTimer.Stop();
        _hub.SnapshotUpdated -= OnSensorsUpdated;
        _hub.PropertyChanged -= OnHubPropertyChanged;
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        foreach (var id in _windows.Keys.ToList())
        {
            CloseWindow(id);
        }
    }

    void IWidgetHost.ReportPosition(Guid id, int left, int top, int? taskbarScreen)
    {
        if (Find(id) is { } widget && (widget.Definition.Left != left || widget.Definition.Top != top))
        {
            widget.ApplyDefinition(widget.Definition with { Left = left, Top = top, TaskbarScreen = taskbarScreen ?? widget.Definition.TaskbarScreen });
            Changed();
        }
    }

    void IWidgetHost.ReportScale(Guid id, double scale)
    {
        if (Find(id) is { } widget)
        {
            var updated = (widget.Definition with { Scale = scale }).Normalize();
            if (Math.Abs(updated.Scale - widget.Definition.Scale) > 0.001)
            {
                widget.ApplyDefinition(updated);
                Changed();
            }
        }
    }

    void IWidgetHost.ReportSize(Guid id, double width, double height)
    {
        if (Find(id) is { } widget)
        {
            var updated = (widget.Definition with { Width = width, Height = height }).Normalize();
            if (updated.Width != widget.Definition.Width || updated.Height != widget.Definition.Height)
            {
                widget.ApplyDefinition(updated);
                Changed();
            }
        }
    }

    IReadOnlyCollection<IntPtr> IWidgetHost.Handles(bool backdrops, WidgetLayer layer) =>
        AllWindows
            .Where(w => w.IsVisible && w.Handle != IntPtr.Zero && w.ViewModel.IsBackdrop == backdrops && w.Layer == layer)
            .Select(w => w.Handle)
            .ToHashSet();

    IReadOnlyList<PixelRect> IWidgetHost.Frames(Guid except) =>
        AllWindows
            .Where(w => w.IsVisible && w.ViewModel.Id != except)
            .Select(w => w.Frame())
            .OfType<PixelRect>()
            .ToList();

    ContextMenu IWidgetHost.CreateMenu(Guid id) => WidgetMenu.Create(this, id);

    IReadOnlyList<Windowing.NativeMethods.Rect> IWidgetHost.OccupiedBounds(Guid except) =>
        VisibleBounds()
            .Where(w => w.Widget.Id != except
                && (_replaced is null ? w.Widget.Definition.Left is not null : _replaced.Contains(w.Widget.Id)))
            .Select(w => w.Bounds)
            .ToList();

    private WidgetViewModel CreateViewModel(WidgetDefinition definition)
    {
        WidgetViewModel widget = definition.Kind switch
        {
            WidgetKind.Panoramic => new PanoramicWidgetViewModel(definition),
            WidgetKind.Gauge => new GaugeWidgetViewModel(definition),
            WidgetKind.Graph => new GraphWidgetViewModel(definition),
            WidgetKind.Detailed => new DetailedWidgetViewModel(definition),
            WidgetKind.Custom => new CustomWidgetViewModel(definition),
            WidgetKind.Panel => new PanelWidgetViewModel(definition),
            WidgetKind.Backdrop => new BackdropWidgetViewModel(definition),
            WidgetKind.Volume => new VolumeWidgetViewModel(definition),
            WidgetKind.Taskbar => new TaskbarWidgetViewModel(definition),
            _ => new TextWidgetViewModel(definition),
        };
        widget.IsEditMode = _isEditMode;
        RefreshWidget(widget);
        return widget;
    }

    /// <summary>Fenêtres des widgets, avec celles en plus des widgets affichés dans toutes les barres des tâches.</summary>
    private IEnumerable<WidgetWindow> AllWindows => _windows.Values.Concat(_copies);

    /// <summary>
    /// Widgets affichés sur tous les écrans : une fenêtre de plus par barre des tâches au-delà de la principale. Refait chaque
    /// seconde, car une barre apparaît ou disparaît avec son écran, ou avec un réglage de Windows.
    /// </summary>
    private void SyncCopies()
    {
        var shared = Widgets
            .Where(w => w.IsInTaskbar && w.Definition.TaskbarScreen == 0 && _windows.TryGetValue(w.Id, out var main) && main.IsVisible)
            .ToList();
        var bars = shared.Count == 0 ? 0 : Windowing.NativeMethods.Taskbars().Count;
        foreach (var copy in _copies.Where(c => c.Bar >= bars || !shared.Contains(c.ViewModel)).ToList())
        {
            _copies.Remove(copy);
            copy.Close();
        }

        foreach (var widget in shared)
        {
            for (var bar = 1; bar < bars; bar++)
            {
                if (!_copies.Exists(c => c.ViewModel == widget && c.Bar == bar))
                {
                    OpenWindow(widget, bar);
                }
            }
        }
    }

    /// <summary>Ouvre, montre ou masque les fenêtres selon l'état de chaque widget.</summary>
    private void SyncWindows()
    {
        foreach (var widget in Widgets)
        {
            var shouldShow = widget.Definition.IsVisible && !_areHidden;
            _windows.TryGetValue(widget.Id, out var window);

            if (!widget.Definition.IsVisible && window is not null)
            {
                // Widget désactivé : la fenêtre est fermée pour libérer la mémoire.
                CloseWindow(widget.Id);
            }
            else if (shouldShow && window is null)
            {
                OpenWindow(widget);
            }
            else if (shouldShow && window is { IsVisible: false })
            {
                RefreshWidget(widget);
                widget.Tick(DateTime.Now);
                window.Show();
                window.ApplyBehavior();
            }
            else if (!shouldShow && window is { IsVisible: true })
            {
                // Masquage temporaire : la fenêtre est gardée pour réapparaître instantanément.
                window.Hide();
            }
        }

        SyncCopies();
    }

    /// <summary>Ouvre la fenêtre d'un widget. Un widget qui ne peut pas s'afficher est signalé sans gêner les autres.</summary>
    private void OpenWindow(WidgetViewModel widget, int bar = 0)
    {
        var window = new WidgetWindow(widget, this, bar);
        try
        {
            RefreshWidget(widget);
            widget.Tick(DateTime.Now);
            window.Show();
            if (bar == 0)
            {
                _windows[widget.Id] = window;
            }
            else
            {
                _copies.Add(window);
            }
        }
        catch (Exception ex) when (ex is System.Windows.Markup.XamlParseException or InvalidOperationException)
        {
            AppLog.Error($"Affichage du widget « {widget.Name} » impossible.", ex);
            window.Close();
        }
    }

    private void CloseWindow(Guid id)
    {
        if (_windows.Remove(id, out var window))
        {
            window.Close();
        }

        foreach (var copy in _copies.Where(c => c.ViewModel.Id == id).ToList())
        {
            _copies.Remove(copy);
            copy.Close();
        }
    }

    private void OnFontsChanged(object? sender, EventArgs e)
    {
        foreach (var widget in Widgets)
        {
            widget.RefreshFont();
        }
    }

    private void OnSensorsUpdated(object? sender, EventArgs e)
    {
        RefreshVisible();
        if (!_sensorsSeen)
        {
            _sensorsSeen = true;
            OnPropertyChanged(nameof(CanSimulate));
        }
    }

    private void OnHubPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SensorHub.Status))
        {
            RefreshVisible();
        }
        else if (e.PropertyName == nameof(SensorHub.Interval))
        {
            _simulationTimer.Interval = _hub.Interval;
        }
    }

    private List<WidgetViewModel> VisibleWidgets() =>
        Widgets.Where(w => _windows.TryGetValue(w.Id, out var window) && window.IsVisible).ToList();

    /// <summary>Passe à l'étape suivante de la simulation.</summary>
    private void Simulate()
    {
        if (_hub.Snapshot is not { } snapshot)
        {
            return;
        }

        _simulationStep++;
        _simulated = SensorSimulator.Next(snapshot, _simulationStep, (s, r) => MemoryCapacity.For(s, r, VideoMemory.Megabytes));
        foreach (var widget in VisibleWidgets())
        {
            RefreshWidget(widget);
        }
    }

    private void RefreshVisible()
    {
        var visible = VisibleWidgets();
        if (!IsSimulating)
        {
            foreach (var widget in visible)
            {
                widget.Refresh(_hub.Snapshot, _hub.Status, _hub.Contact);
            }
        }

        // Historique : seulement les capteurs affichés en courbe, et seulement quand les capteurs sont lus
        // à jour (des valeurs figées ne sont pas enregistrées).
        var now = DateTime.UtcNow;
        if (_hub.Status.IsLive && _hub.Snapshot is { } snapshot)
        {
            foreach (var widget in visible)
            {
                widget.RequestHistory(_history);
            }

            _history.Record(snapshot, now);
        }

        if (!IsSimulating)
        {
            foreach (var widget in visible)
            {
                widget.UpdateGraphs(_history, now, _hub.Interval);
            }
        }
    }

    /// <summary>Met à jour les valeurs et les courbes d'un widget.</summary>
    private void RefreshWidget(WidgetViewModel widget)
    {
        if (_simulated is { } simulated)
        {
            widget.Refresh(simulated, _hub.Status, _hub.Contact, simulated: true);
            widget.SimulateGraphs(_simulationStep, _hub.Interval);
            return;
        }

        widget.Refresh(_hub.Snapshot, _hub.Status, _hub.Contact);
        widget.UpdateGraphs(_history, DateTime.UtcNow, _hub.Interval);
    }

    private void OnClockTick(object? sender, EventArgs e)
    {
        var now = DateTime.Now;
        foreach (var widget in Widgets)
        {
            if (_windows.TryGetValue(widget.Id, out var window) && window.IsVisible)
            {
                widget.Tick(now);
            }
        }

        SyncCopies();
        foreach (var window in AllWindows.Where(w => w.IsVisible && w.ViewModel.IsInTaskbar).ToList())
        {
            window.FollowTaskbar();
        }

        ScheduleClock();
    }

    /// <summary>Programme le prochain passage juste après le changement de seconde (l'heure change pile à la minute).</summary>
    private void ScheduleClock()
    {
        var now = DateTime.Now;
        _clockTimer.Interval = TimeSpan.FromMilliseconds(1000 - now.Millisecond + 15);
        _clockTimer.Start();
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e) =>
        // Windows envoie souvent plusieurs notifications pendant qu'un écran s'allume ou s'éteint :
        // on attend que la disposition des écrans soit stable avant de déplacer quoi que ce soit.
        Application.Current?.Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            _screenTimer.Stop();
            _screenTimer.Start();
        });

    /// <summary>Ramène chaque widget à sa place, ou l'affiche provisoirement sur l'écran principal.</summary>
    private void CheckScreens()
    {
        _screenTimer.Stop();
        var monitors = Windowing.NativeMethods.MonitorRects();
        AppLog.Info($"Écrans modifiés : {monitors.Count} écran(s) branché(s).");
        foreach (var window in AllWindows.Where(w => w.IsVisible))
        {
            window.CheckScreens(monitors);
        }

        OnPropertyChanged(nameof(ProvisionalCount));
        WidgetsChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Nombre de widgets affichés provisoirement sur l'écran principal (leur écran est débranché).</summary>
    public int ProvisionalCount => _windows.Values.Count(w => w.IsVisible && w.IsProvisional);

    private void Changed()
    {
        if (_isMovingSeveral)
        {
            return;
        }

        _saveTimer.Stop();
        _saveTimer.Start();
        WidgetsChanged?.Invoke(this, EventArgs.Empty);
    }
}
