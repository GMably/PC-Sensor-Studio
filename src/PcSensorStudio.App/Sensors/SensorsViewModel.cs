using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Windows.Data;
using PcSensorStudio.App.Infrastructure;
using PcSensorStudio.App.Services;
using PcSensorStudio.App.Widgets;
using PcSensorStudio.Core.Sensors;
using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.App.Sensors;

/// <summary>
/// Section « Capteurs » : tous les relevés de HWiNFO, en temps réel, avec recherche et filtres.
/// </summary>
/// <remarks>
/// Quand seules les valeurs changent (cas normal, chaque seconde), les lignes existantes sont mises à jour
/// en place. Les listes ne sont reconstruites que si la structure change (composant ajouté, renommé…).
/// </remarks>
public sealed class SensorsViewModel : ObservableObject, IDisposable
{
    private readonly SensorHub _hub;
    private readonly WidgetManager _widgets;
    private List<ReadingItem> _items = [];
    private ListCollectionView _view = new(new List<ReadingItem>());
    private long _layoutVersion = -1;
    private string _searchText = string.Empty;
    private DeviceItem? _selectedDevice;
    private CategoryFilter? _selectedCategory;
    private bool _hasData;
    private bool _isStale;
    private string _statusMessage = string.Empty;
    private string? _statusDetail;
    private string _summary = string.Empty;
    private string _visibleSummary = string.Empty;

    public SensorsViewModel(SensorHub hub, WidgetManager widgets)
    {
        _hub = hub;
        _widgets = widgets;
        _hub.SnapshotUpdated += OnSnapshotUpdated;
        _hub.PropertyChanged += OnHubPropertyChanged;

        OnSnapshot();
        UpdateStatus();
    }

    public void Dispose()
    {
        _hub.SnapshotUpdated -= OnSnapshotUpdated;
        _hub.PropertyChanged -= OnHubPropertyChanged;
    }

    /// <summary>Actions « ajouter à un widget » proposées pour un relevé (menu de la ligne).</summary>
    public IReadOnlyList<WidgetAction> WidgetActionsFor(ReadingItem item)
    {
        if (_hub.Snapshot is not { } snapshot || !snapshot.TryGetReading(item.Key, out var reading))
        {
            return [];
        }

        var actions = new List<WidgetAction>
        {
            new("Nouvelle jauge", "\uEC48", () => _widgets.Add(WidgetFactory.CreateForReading(snapshot, reading, WidgetKind.Gauge))),
            new("Nouveau widget texte", "\uE8D2", () => _widgets.Add(WidgetFactory.CreateForReading(snapshot, reading, WidgetKind.Text))),
            new("Nouvelle courbe", "\uE9D2", () => _widgets.Add(WidgetFactory.CreateForReading(snapshot, reading, WidgetKind.Graph))),
        };

        foreach (var widget in _widgets.Widgets.Where(w => w.Definition.Kind is not (WidgetKind.Gauge or WidgetKind.Backdrop or WidgetKind.Volume)))
        {
            var id = widget.Id;
            var widgetItem = WidgetItemFactory.FromReading(snapshot, reading);
            if (widget.Definition.Kind == WidgetKind.Custom)
            {
                widgetItem = widgetItem with { Display = reading.Unit is "%" or "°C" ? WidgetItemDisplay.Bar : WidgetItemDisplay.Value };
            }

            actions.Add(new($"Ajouter à « {widget.Name} »", "\uE710", () => _widgets.AddItem(id, widgetItem)));
        }

        return actions;
    }

    private void OnSnapshotUpdated(object? sender, EventArgs e) => OnSnapshot();

    private void OnHubPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SensorHub.Status))
        {
            UpdateStatus();
        }
    }

    public ObservableCollection<DeviceItem> Devices { get; } = [];

    public ObservableCollection<CategoryFilter> Categories { get; } = [];

    public ICollectionView ReadingsView => _view;

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value ?? string.Empty))
            {
                RefreshFilter();
            }
        }
    }

    public DeviceItem? SelectedDevice
    {
        get => _selectedDevice;
        set
        {
            if (SetProperty(ref _selectedDevice, value))
            {
                ApplyGrouping();
                RefreshFilter();
            }
        }
    }

    /// <summary>Des données ont déjà été reçues.</summary>
    public bool HasData
    {
        get => _hasData;
        private set => SetProperty(ref _hasData, value);
    }

    /// <summary>Les valeurs affichées ne sont plus actualisées (connexion perdue).</summary>
    public bool IsStale
    {
        get => _isStale;
        private set => SetProperty(ref _isStale, value);
    }

    public SourceState State => _hub.Status.State;

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public string? StatusDetail
    {
        get => _statusDetail;
        private set => SetProperty(ref _statusDetail, value);
    }

    /// <summary>Exemple : « 402 relevés · 22 composants ».</summary>
    public string Summary
    {
        get => _summary;
        private set => SetProperty(ref _summary, value);
    }

    /// <summary>Exemple : « 37 affichés ».</summary>
    public string VisibleSummary
    {
        get => _visibleSummary;
        private set => SetProperty(ref _visibleSummary, value);
    }

    private void OnSnapshot()
    {
        if (_hub.Snapshot is not { } snapshot)
        {
            return;
        }

        if (snapshot.LayoutVersion != _layoutVersion || snapshot.Readings.Count != _items.Count)
        {
            Rebuild(snapshot);
        }
        else
        {
            for (var i = 0; i < _items.Count; i++)
            {
                _items[i].Update(snapshot.Readings[i]);
            }
        }

        HasData = true;
        UpdateStatus();
    }

    private void Rebuild(SensorSnapshot snapshot)
    {
        _layoutVersion = snapshot.LayoutVersion;
        var previousDevice = _selectedDevice?.Key;
        var previousCategory = _selectedCategory?.Category;

        _items = snapshot.Readings
            .Select(r => new ReadingItem(r, r.DeviceIndex >= 0 ? snapshot.Devices[r.DeviceIndex] : null))
            .ToList();

        var countsByDevice = snapshot.Readings
            .Where(r => r.DeviceIndex >= 0)
            .GroupBy(r => r.DeviceIndex)
            .ToDictionary(g => g.Key, g => g.Count());

        Devices.Clear();
        Devices.Add(DeviceItem.All(_items.Count));
        foreach (var device in snapshot.Devices)
        {
            Devices.Add(DeviceItem.For(device, countsByDevice.GetValueOrDefault(device.Index)));
        }

        Categories.Clear();
        Categories.Add(new CategoryFilter(null, _items.Count, OnCategorySelected));
        foreach (var group in _items.GroupBy(i => i.Category).OrderBy(g => g.Key))
        {
            Categories.Add(new CategoryFilter(group.Key, group.Count(), OnCategorySelected));
        }

        _view = new ListCollectionView(_items) { Filter = Matches };
        OnPropertyChanged(nameof(ReadingsView));

        // Restaure la sélection précédente si elle existe encore.
        _selectedDevice = Devices.FirstOrDefault(d => d.Key == previousDevice) ?? Devices[0];
        OnPropertyChanged(nameof(SelectedDevice));
        _selectedCategory = Categories.FirstOrDefault(c => c.Category == previousCategory) ?? Categories[0];
        _selectedCategory.IsSelected = true;

        ApplyGrouping();
        RefreshFilter();

        Summary = string.Create(
            CultureInfo.CurrentCulture,
            $"{_items.Count} relevés · {snapshot.Devices.Count} composants");
    }

    private void OnCategorySelected(CategoryFilter filter)
    {
        foreach (var other in Categories)
        {
            if (!ReferenceEquals(other, filter))
            {
                other.IsSelected = false;
            }
        }

        _selectedCategory = filter;
        RefreshFilter();
    }

    private void ApplyGrouping()
    {
        using (_view.DeferRefresh())
        {
            _view.GroupDescriptions.Clear();
            if (_selectedDevice is null or { IsAll: true })
            {
                _view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(ReadingItem.DeviceName)));
            }
        }
    }

    private void RefreshFilter()
    {
        _view.Refresh();
        VisibleSummary = string.Create(CultureInfo.CurrentCulture, $"{_view.Count} affichés");
    }

    private bool Matches(object item)
    {
        var reading = (ReadingItem)item;

        if (_selectedDevice is { IsAll: false } device && reading.DeviceKey != device.Key)
        {
            return false;
        }

        if (_selectedCategory is { Category: { } category } && reading.Category != category)
        {
            return false;
        }

        var search = _searchText.Trim();
        return search.Length == 0
            || reading.Label.Contains(search, StringComparison.CurrentCultureIgnoreCase)
            || reading.DeviceName.Contains(search, StringComparison.CurrentCultureIgnoreCase)
            || reading.CategoryName.Contains(search, StringComparison.CurrentCultureIgnoreCase)
            || reading.Unit.Contains(search, StringComparison.CurrentCultureIgnoreCase);
    }

    private void UpdateStatus()
    {
        var status = _hub.Status;
        StatusMessage = status.Message;
        StatusDetail = status.Detail;
        IsStale = HasData && !status.IsLive && status.State != SourceState.Starting;
        OnPropertyChanged(nameof(State));
    }
}

/// <summary>Action proposée dans le menu d'un relevé.</summary>
public sealed record WidgetAction(string Title, string Glyph, Action Execute);
