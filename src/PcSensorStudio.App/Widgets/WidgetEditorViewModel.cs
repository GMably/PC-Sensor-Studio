using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using System.Windows.Media;
using PcSensorStudio.App.Infrastructure;
using PcSensorStudio.App.Presentation;
using PcSensorStudio.App.Services;
using PcSensorStudio.Core.Formatting;
using PcSensorStudio.Core.Sensors;
using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.App.Widgets;

/// <summary>
/// Éditeur d'un widget : chaque réglage s'applique immédiatement au widget du bureau et à l'aperçu,
/// et il est enregistré automatiquement.
/// </summary>
public sealed class WidgetEditorViewModel : ObservableObject, IDisposable
{
    private const int MaxSearchResults = 40;

    private readonly WidgetManager _manager;
    private readonly SensorHub _hub;
    private readonly Action _close;
    private string _name;
    private string _searchText = string.Empty;
    private string _gaugeMinimumText;
    private string _gaugeMaximumText;
    private string? _gaugeError;
    private string? _positionError;
    private IReadOnlyList<WidgetItem>? _itemsSource;
    private long _searchLayout = -1;
    private bool _isCustomColorOpen;
    private string _lastCustomColor = WidgetAppearance.AccentColors[0];
    private IReadOnlyList<AccentOption> _otherColors = [];
    private PanelEditorViewModel? _panel;
    private string _lastBackgroundColor = "#181818";

    public WidgetEditorViewModel(WidgetManager manager, SensorHub hub, Guid id, Action close)
    {
        _manager = manager;
        _hub = hub;
        _close = close;
        Id = id;

        var definition = Definition;
        _name = definition.Name;
        _gaugeMinimumText = FormatNumber(definition.GaugeMinimum);
        _gaugeMaximumText = FormatNumber(definition.GaugeMaximum);

        Kinds = WidgetKinds.Choices;
        Durations = WidgetDefinition.HistoryDurations.Select(s => new DurationOption(s, WidgetViewModel.DurationText(s))).ToList();
        Accents =
        [
            new AccentOption(null, L.T("Couleur automatique"), null, this),
            .. WidgetAppearance.AccentColors.Select(c => new AccentOption(c, c, WidgetViewModel.BrushFor(c), this)),
        ];

        FontOptions = CreateFontOptions();
        FontLibrary.Changed += OnFontsChanged;

        CloseCommand = new RelayCommand(_close);
        AddClockCommand = new RelayCommand(() => Change(d => d with { Items = [WidgetItem.Clock(), .. d.Items] }));
        ToggleCustomColorCommand = new RelayCommand(() =>
        {
            IsCustomColorOpen = !IsCustomColorOpen;

            // À l'ouverture, la couleur du sélecteur est appliquée tout de suite : le widget montre ce qu'on règle.
            if (IsCustomColorOpen && !IsCustomAccent)
            {
                SelectAccent(_lastCustomColor);
            }
        });
        if (IsCustomAccent)
        {
            _lastCustomColor = Accent!;
        }

        RefreshOtherColors();
        DeleteCommand = new RelayCommand(Delete);

        _manager.WidgetsChanged += OnWidgetsChanged;
        _manager.PropertyChanged += OnManagerPropertyChanged;
        _hub.SnapshotUpdated += OnSnapshotUpdated;
        _lastBackgroundColor = definition.Appearance.BackgroundColor ?? _lastBackgroundColor;
        RebuildItems();
        SyncPanel();
        RefreshSearch();
    }

    public Guid Id { get; }

    /// <summary>Le widget lui-même, affiché en aperçu (même contenu que sur le bureau).</summary>
    public WidgetViewModel? Preview => _manager.Find(Id);

    public ICommand CloseCommand { get; }

    public ICommand AddClockCommand { get; }

    public ICommand DeleteCommand { get; }

    // ---- Général ----

    public string Name
    {
        get => _name;
        set
        {
            // Le texte saisi est gardé tel quel (espaces compris) ; le widget reçoit la version nettoyée.
            if (SetProperty(ref _name, value))
            {
                Change(d => d with { Name = value });
            }
        }
    }

    public IReadOnlyList<WidgetKindInfo> Kinds { get; }

    public WidgetKindInfo SelectedKind
    {
        get => WidgetKinds.For(Definition.Kind);
        set
        {
            if (value is not null && value.Kind != Definition.Kind)
            {
                Change(d => d with
                {
                    Kind = value.Kind,
                    Items = value.Kind == WidgetKind.Panel ? d.Items
                        : value.Kind is WidgetKind.Panoramic or WidgetKind.Custom ? d.Items.Where(i => i.Kind != WidgetItemKind.Text).ToList()
                        : d.Items.Where(i => i.Kind == WidgetItemKind.Sensor).ToList(),
                });
            }
        }
    }

    // ---- Panneau et fond ----

    /// <summary>Éléments du panneau (null pour les autres types de widgets).</summary>
    public PanelEditorViewModel? Panel
    {
        get => _panel;
        private set => SetProperty(ref _panel, value);
    }

    public bool IsPanel => Definition.Kind == WidgetKind.Panel;

    public bool IsBackdrop => Definition.Kind == WidgetKind.Backdrop;

    public bool IsVolume => Definition.Kind == WidgetKind.Volume;

    /// <summary>Le widget se pose librement à l'écran (tout sauf celui de la barre des tâches).</summary>
    public bool HasFreePlace => Definition.Kind != WidgetKind.Taskbar;

    public bool CanChangeKind => HasSensors && HasFreePlace;

    /// <summary>Écrans proposés pour le widget de la barre des tâches.</summary>
    public IReadOnlyList<TaskbarScreen> Screens => TaskbarScreen.Choices(Definition.TaskbarScreen);

    public TaskbarScreen? SelectedScreen
    {
        get => Screens.FirstOrDefault(s => s.Number == Definition.TaskbarScreen);
        set
        {
            if (value is not null && value.Number != Definition.TaskbarScreen)
            {
                Change(d => d with { TaskbarScreen = value.Number });
            }
        }
    }

    /// <summary>Tout sauf un fond, qui ne contient rien.</summary>
    public bool HasContent => !IsBackdrop;

    /// <summary>Le widget peut afficher des capteurs (tout sauf un fond ou le volume).</summary>
    public bool HasSensors => HasContent && !IsVolume;

    /// <summary>Les dimensions se règlent (panneau, fond, volume) au lieu de suivre le contenu.</summary>
    public bool HasSize => IsPanel || IsBackdrop || IsVolume;

    /// <summary>Liste ordonnée des capteurs ; un panneau a la sienne.</summary>
    public bool HasSensorList => !HasSize;

    public bool ShowsNoSensorHint => HasSensorList && !HasItems;

    public string SensorsTitle => IsPanel ? L.T("Ajouter un capteur au panneau") : L.T("Capteurs affichés");

    public string PreviewTitle => IsPanel ? L.T("Disposition") : L.T("Aperçu");

    public string PreviewHint => IsPanel
        ? L.T("Cliquez sur un élément pour le choisir, faites-le glisser pour le placer. Il s'aligne sur les autres ; maintenez Maj pour l'éviter. Flèches du clavier : un pixel. Suppr : retirer. Le panneau du bureau change en même temps.")
        : IsVolume
        ? L.T("Vous pouvez l'essayer ici (hors mode édition) : c'est le vrai volume de Windows. Molette : un point par cran. Clic sur la barre : aller directement à ce niveau. L'icône du son apparaît quand la souris est sur le widget.")
        : L.T("Le widget du bureau change en même temps. Tout est enregistré automatiquement.");

    public string AccentHint => IsPanel
        ? L.T("La pastille multicolore suit la couleur d'accent du thème. Elle sert aux éléments réglés sur « Accent », comme les courbes.")
        : IsVolume
        ? L.T("Couleur de la barre. La pastille multicolore lui donne celle du texte.")
        : L.T("La pastille multicolore garde la couleur de chaque catégorie (processeur en bleu, carte graphique en violet…).");

    public double MaxSliderWidth => IsBackdrop ? 2600 : 800;

    public double MaxSliderHeight => IsBackdrop ? 1500 : IsVolume ? 120 : 600;

    public int PanelWidth
    {
        get => (int)PanelLayout.CleanWidth(Definition.Width);
        set => Change(d => d with { Width = value });
    }

    public int PanelHeight
    {
        get => (int)PanelLayout.CleanHeight(Definition.Height);
        set => Change(d => d with { Height = value });
    }

    public bool ThemeBackground
    {
        get => Definition.Appearance.BackgroundColor is null;
        set
        {
            if (value)
            {
                ChangeAppearance(a => a with { BackgroundColor = null });
            }
        }
    }

    public bool CustomBackground
    {
        get => !ThemeBackground;
        set
        {
            if (value && ThemeBackground)
            {
                // Un panneau n'a pas de fond au départ : choisir une couleur doit la montrer.
                ChangeAppearance(a => a with { BackgroundColor = _lastBackgroundColor, BackgroundOpacity = a.BackgroundOpacity == 0 ? 1 : a.BackgroundOpacity });
            }
        }
    }

    public string BackgroundColor
    {
        get => Definition.Appearance.BackgroundColor ?? _lastBackgroundColor;
        set
        {
            if (CustomBackground && ColorMath.TryParseHex(value, out var color) && color != Definition.Appearance.BackgroundColor)
            {
                _lastBackgroundColor = color;
                ChangeAppearance(a => a with { BackgroundColor = color });
            }
        }
    }

    // ---- Capteurs ----

    public ObservableCollection<EditorItem> Items { get; } = [];

    public bool HasItems => Items.Count > 0;

    public bool CanAddClock => Definition.Kind is WidgetKind.Panoramic or WidgetKind.Custom
        && Definition.Items.All(i => i.Kind != WidgetItemKind.Clock);

    public bool IsCustom => Definition.Kind == WidgetKind.Custom;

    /// <summary>Seul le premier capteur est affiché par une jauge.</summary>
    public bool IsGauge => Definition.Kind == WidgetKind.Gauge;

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value ?? string.Empty))
            {
                RefreshSearch();
            }
        }
    }

    public ObservableCollection<SensorChoice> SearchResults { get; } = [];

    public string SearchSummary { get; private set; } = string.Empty;

    // ---- Jauge ----

    public string GaugeMinimumText
    {
        get => _gaugeMinimumText;
        set
        {
            if (SetProperty(ref _gaugeMinimumText, value))
            {
                ApplyGaugeRange();
            }
        }
    }

    public string GaugeMaximumText
    {
        get => _gaugeMaximumText;
        set
        {
            if (SetProperty(ref _gaugeMaximumText, value))
            {
                ApplyGaugeRange();
            }
        }
    }

    public string? GaugeError
    {
        get => _gaugeError;
        private set => SetProperty(ref _gaugeError, value);
    }

    // ---- Courbes ----

    public bool UsesHistory => Definition.Kind is WidgetKind.Graph or WidgetKind.Detailed or WidgetKind.Custom or WidgetKind.Panel;

    public IReadOnlyList<DurationOption> Durations { get; }

    public DurationOption? SelectedDuration
    {
        get => Durations.FirstOrDefault(d => d.Seconds == Definition.HistorySeconds);
        set
        {
            if (value is not null)
            {
                Change(d => d with { HistorySeconds = value.Seconds });
            }
        }
    }

    // ---- Apparence ----

    public bool ThemeAuto
    {
        get => Definition.Appearance.Theme == WidgetTheme.Auto;
        set => SetTheme(value, WidgetTheme.Auto);
    }

    public bool ThemeDark
    {
        get => Definition.Appearance.Theme == WidgetTheme.Dark;
        set => SetTheme(value, WidgetTheme.Dark);
    }

    public bool ThemeLight
    {
        get => Definition.Appearance.Theme == WidgetTheme.Light;
        set => SetTheme(value, WidgetTheme.Light);
    }

    public IReadOnlyList<AccentOption> Accents { get; }

    public string? Accent => Definition.Appearance.Accent;

    /// <summary>L'accent est une couleur libre (ni la couleur des catégories, ni une couleur proposée).</summary>
    public bool IsCustomAccent => Accent is { } accent
        && !WidgetAppearance.AccentColors.Contains(accent, StringComparer.OrdinalIgnoreCase);

    /// <summary>Pastille de la couleur libre actuelle (null si l'accent n'est pas une couleur libre).</summary>
    public Brush? CustomAccentBrush => IsCustomAccent ? WidgetViewModel.BrushFor(Accent!) : null;

    /// <summary>Couleurs libres utilisées par les autres widgets, pour les réutiliser d'un clic.</summary>
    public IReadOnlyList<AccentOption> OtherColors
    {
        get => _otherColors;
        private set => SetProperty(ref _otherColors, value);
    }

    /// <summary>Sélecteur de couleur libre ouvert.</summary>
    public bool IsCustomColorOpen
    {
        get => _isCustomColorOpen;
        set => SetProperty(ref _isCustomColorOpen, value);
    }

    public ICommand ToggleCustomColorCommand { get; }

    /// <summary>Couleur du sélecteur : l'accent actuel, ou la dernière couleur libre choisie.</summary>
    public string CustomColor
    {
        get => Accent ?? _lastCustomColor;
        set
        {
            if (ColorMath.TryParseHex(value, out var color) && !string.Equals(color, Accent, StringComparison.OrdinalIgnoreCase))
            {
                _lastCustomColor = color;
                SelectAccent(color);
            }
        }
    }

    public IReadOnlyList<FontOption> FontOptions { get; private set; }

    public FontOption? SelectedFont
    {
        get => FontOptions.FirstOrDefault(f => string.Equals(f.Name, Definition.Appearance.FontFamily, StringComparison.OrdinalIgnoreCase))
            ?? FontOptions[0];
        set
        {
            if (value is not null)
            {
                ChangeAppearance(a => a with { FontFamily = value.Name });
            }
        }
    }

    public double BackgroundOpacity
    {
        get => Definition.Appearance.BackgroundOpacity;
        set => ChangeAppearance(a => a with { BackgroundOpacity = value });
    }

    public double CornerRadius
    {
        get => Definition.Appearance.CornerRadius;
        set => ChangeAppearance(a => a with { CornerRadius = value });
    }

    public bool ShowBorder
    {
        get => Definition.Appearance.ShowBorder;
        set => ChangeAppearance(a => a with { ShowBorder = value });
    }

    public double WidgetOpacity
    {
        get => Definition.Opacity;
        set => Change(d => d with { Opacity = value });
    }

    public double Scale
    {
        get => Definition.Scale;
        set => Change(d => d with { Scale = value });
    }

    // ---- Position ----

    public bool CanMove => !IsLocked;

    /// <summary>Position horizontale de ce qu'on voit du widget, en pixels de l'écran.</summary>
    public int PositionX
    {
        get => _manager.PositionOf(Id).X;
        set => MoveTo(value, PositionY);
    }

    public int PositionY
    {
        get => _manager.PositionOf(Id).Y;
        set => MoveTo(PositionX, value);
    }

    public string? PositionError
    {
        get => _positionError;
        private set => SetProperty(ref _positionError, value);
    }

    // ---- Simulation ----

    public bool CanSimulate => _manager.CanSimulate;

    public bool IsSimulating
    {
        get => _manager.IsSimulating;
        set => _manager.IsSimulating = value;
    }

    // ---- Comportement ----

    public bool LayerDesktop
    {
        get => Definition.Layer == WidgetLayer.Desktop;
        set => SetLayer(value, WidgetLayer.Desktop);
    }

    public bool LayerNormal
    {
        get => Definition.Layer == WidgetLayer.Normal;
        set => SetLayer(value, WidgetLayer.Normal);
    }

    public bool LayerTopmost
    {
        get => Definition.Layer == WidgetLayer.Topmost;
        set => SetLayer(value, WidgetLayer.Topmost);
    }

    public bool IsLocked
    {
        get => Definition.IsLocked;
        set => Change(d => d with { IsLocked = value });
    }

    public bool ClickThrough
    {
        get => Definition.ClickThrough;
        set => Change(d => d with { ClickThrough = value });
    }

    public bool IsVisible
    {
        get => Definition.IsVisible;
        set => Change(d => d with { IsVisible = value });
    }

    private WidgetDefinition Definition => Preview?.Definition ?? new WidgetDefinition();

    public void Dispose()
    {
        FontLibrary.Changed -= OnFontsChanged;
        _manager.WidgetsChanged -= OnWidgetsChanged;
        _manager.PropertyChanged -= OnManagerPropertyChanged;
        _hub.SnapshotUpdated -= OnSnapshotUpdated;
        _panel?.Dispose();
    }

    internal void SelectAccent(string? color) => ChangeAppearance(a => a with { Accent = color });

    /// <summary>Met à jour les couleurs libres des autres widgets (seulement si la liste a changé).</summary>
    private void RefreshOtherColors()
    {
        var colors = _manager.Widgets
            .Where(w => w.Id != Id)
            .Select(w => w.Definition.Appearance.Accent)
            .OfType<string>()
            .Where(c => !WidgetAppearance.AccentColors.Contains(c, StringComparer.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(12)
            .ToList();

        if (!colors.SequenceEqual(OtherColors.Select(o => o.Color!), StringComparer.OrdinalIgnoreCase))
        {
            OtherColors = colors.Select(c => new AccentOption(c, L.T("{0} (utilisée par un autre widget)", c), WidgetViewModel.BrushFor(c), this)).ToList();
        }
        else
        {
            foreach (var option in OtherColors)
            {
                option.Refresh();
            }
        }
    }

    internal void Change(Func<WidgetDefinition, WidgetDefinition> change) => _manager.Update(Id, change);

    private void MoveTo(int x, int y)
    {
        var moved = (x, y) == _manager.PositionOf(Id) || _manager.TryMoveTo(Id, x, y);
        PositionError = moved ? null : L.T("La position X {0}, Y {1} est en dehors de vos écrans : le widget n'a pas bougé.", x, y);
    }

    private void OnManagerPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(WidgetManager.IsSimulating) or nameof(WidgetManager.CanSimulate))
        {
            OnPropertyChanged(e.PropertyName);
        }
    }

    private static string FormatNumber(double? value) =>
        value is { } number ? number.ToString("0.###", CultureInfo.CurrentCulture) : string.Empty;

    private static bool TryParse(string text, out double? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        var normalized = text.Trim().Replace('.', ',');
        var culture = CultureInfo.CurrentCulture;
        if (culture.NumberFormat.NumberDecimalSeparator == ".")
        {
            normalized = text.Trim().Replace(',', '.');
        }

        if (double.TryParse(normalized, NumberStyles.Float, culture, out var number) && double.IsFinite(number))
        {
            value = number;
            return true;
        }

        return false;
    }

    private void ChangeAppearance(Func<WidgetAppearance, WidgetAppearance> change) =>
        Change(d => d with { Appearance = change(d.Appearance) });

    private void SetTheme(bool selected, WidgetTheme theme)
    {
        if (selected)
        {
            ChangeAppearance(a => a with { Theme = theme });
        }
    }

    private void SetLayer(bool selected, WidgetLayer layer)
    {
        if (selected)
        {
            Change(d => d with { Layer = layer });
        }
    }

    private void ApplyGaugeRange()
    {
        if (!TryParse(_gaugeMinimumText, out var minimum) || !TryParse(_gaugeMaximumText, out var maximum))
        {
            GaugeError = L.T("Saisissez un nombre (par exemple 30 ou 92,5), ou laissez vide pour une échelle automatique.");
            return;
        }

        if (minimum is { } low && maximum is { } high && high <= low)
        {
            GaugeError = L.T("Le maximum doit être plus grand que le minimum.");
            return;
        }

        GaugeError = null;
        Change(d => d with { GaugeMinimum = minimum, GaugeMaximum = maximum });
    }

    private static IReadOnlyList<FontOption> CreateFontOptions() =>
        FontLibrary.Options(L.T("Police de l'application"), FontLibrary.Resolve(null));

    private void OnFontsChanged(object? sender, EventArgs e)
    {
        if (Preview is not null)
        {
            FontOptions = CreateFontOptions();
            OnPropertyChanged(nameof(FontOptions));
            OnPropertyChanged(nameof(SelectedFont));
        }
    }

    private async void Delete()
    {
        if (await Presentation.AppDialog.ConfirmAsync(
            L.T("Supprimer le widget « {0} » ?", Definition.Name),
            L.T("Cette action est définitive."),
            L.T("Supprimer"),
            isDanger: true))
        {
            _manager.Remove(Id);
        }
    }

    private void OnWidgetsChanged(object? sender, EventArgs e)
    {
        if (Preview is null)
        {
            // Widget supprimé (depuis son menu, par exemple) : l'éditeur se ferme.
            _close();
            return;
        }

        RebuildItems();
        SyncPanel();

        // Tout sauf les champs de saisie, pour ne pas déplacer le curseur pendant la frappe.
        foreach (var property in new[]
        {
            nameof(Preview), nameof(SelectedKind), nameof(CanAddClock), nameof(IsCustom), nameof(IsGauge), nameof(UsesHistory),
            nameof(SelectedDuration), nameof(ThemeAuto), nameof(ThemeDark), nameof(ThemeLight), nameof(Accent), nameof(SelectedFont),
            nameof(BackgroundOpacity), nameof(CornerRadius), nameof(ShowBorder), nameof(WidgetOpacity), nameof(Scale),
            nameof(PositionX), nameof(PositionY), nameof(CanMove), nameof(LayerDesktop), nameof(LayerNormal), nameof(LayerTopmost),
            nameof(SelectedScreen),
            nameof(IsLocked), nameof(ClickThrough), nameof(IsVisible),
            nameof(IsPanel), nameof(IsBackdrop), nameof(HasFreePlace), nameof(CanChangeKind), nameof(HasContent), nameof(HasSize), nameof(HasSensorList), nameof(ShowsNoSensorHint), nameof(SensorsTitle),
            nameof(PreviewTitle), nameof(PreviewHint), nameof(AccentHint), nameof(MaxSliderWidth), nameof(MaxSliderHeight), nameof(PanelWidth), nameof(PanelHeight),
            nameof(ThemeBackground), nameof(CustomBackground), nameof(BackgroundColor),
        })
        {
            OnPropertyChanged(property);
        }

        foreach (var accent in Accents)
        {
            accent.Refresh();
        }

        OnPropertyChanged(nameof(IsCustomAccent));
        OnPropertyChanged(nameof(CustomAccentBrush));
        OnPropertyChanged(nameof(CustomColor));
        RefreshOtherColors();
    }

    private void OnSnapshotUpdated(object? sender, EventArgs e)
    {
        foreach (var item in Items)
        {
            item.RefreshSource(_hub.Snapshot);
        }

        if (_hub.Snapshot is { } snapshot && snapshot.LayoutVersion != _searchLayout)
        {
            RefreshSearch();
        }
    }

    private void SyncPanel()
    {
        if (ReferenceEquals(Preview, _panel?.Widget))
        {
            _panel?.Sync();
            return;
        }

        _panel?.Dispose();
        Panel = Preview is PanelWidgetViewModel widget ? new PanelEditorViewModel(this, widget) : null;
    }

    private void RebuildItems()
    {
        var items = Definition.Items;
        if (ReferenceEquals(items, _itemsSource))
        {
            return;
        }

        _itemsSource = items;

        // Même liste de capteurs (seul un libellé ou un affichage a changé) : mise à jour sur place, pour ne pas
        // recréer le champ en cours de saisie.
        if (Items.Count == items.Count && Items.Select(e => (e.Item.Kind, e.Item.Sensor)).SequenceEqual(items.Select(i => (i.Kind, i.Sensor))))
        {
            for (var i = 0; i < items.Count; i++)
            {
                Items[i].Sync(items[i]);
            }

            return;
        }

        Items.Clear();
        for (var i = 0; i < items.Count; i++)
        {
            Items.Add(new EditorItem(this, items[i], i, items.Count, _hub.Snapshot));
        }

        OnPropertyChanged(nameof(HasItems));
    }

    private void RefreshSearch()
    {
        SearchResults.Clear();
        var snapshot = _hub.Snapshot;
        _searchLayout = snapshot?.LayoutVersion ?? -1;
        if (snapshot is null)
        {
            SearchSummary = L.T("Les capteurs apparaîtront ici dès leur première lecture.");
            OnPropertyChanged(nameof(SearchSummary));
            return;
        }

        var terms = _searchText.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var matches = snapshot.Readings
            .Where(r => r.Type != SensorReadingType.None)
            .Select(r => (Reading: r, Device: r.DeviceIndex >= 0 && r.DeviceIndex < snapshot.Devices.Count ? snapshot.Devices[r.DeviceIndex].Name : string.Empty))
            .Where(m => terms.All(t =>
                m.Reading.Label.Contains(t, StringComparison.CurrentCultureIgnoreCase)
                || m.Reading.OriginalLabel.Contains(t, StringComparison.CurrentCultureIgnoreCase)
                || m.Device.Contains(t, StringComparison.CurrentCultureIgnoreCase)
                || Palette.NameOf(m.Reading.Category).Contains(t, StringComparison.CurrentCultureIgnoreCase)))
            .ToList();

        foreach (var (reading, device) in matches.Take(MaxSearchResults))
        {
            var captured = reading;
            SearchResults.Add(new SensorChoice(
                reading.Label,
                $"{device} · {ValueFormatter.FormatValue(reading.Value, reading.Unit, CultureInfo.CurrentCulture)} {ValueFormatter.FormatUnit(reading.Unit)}".TrimEnd(),
                Palette.ForCategory(reading.Category),
                new RelayCommand(() => AddReading(captured)),
                new RelayCommand(() => ReplaceReading(captured))));
        }

        SearchSummary = matches.Count switch
        {
            0 => L.T("Aucun capteur ne correspond à cette recherche."),
            > MaxSearchResults => L.T("{0} capteurs : les {1} premiers sont affichés, précisez la recherche.", matches.Count, MaxSearchResults),
            1 => L.T("1 capteur."),
            var n => L.T("{0} capteurs.", n),
        };
        OnPropertyChanged(nameof(SearchSummary));
    }

    private void AddReading(SensorReading reading)
    {
        if (_hub.Snapshot is not { } snapshot)
        {
            return;
        }

        var item = WidgetItemFactory.FromReading(snapshot, reading);
        if (Panel is { } panel)
        {
            panel.Add(item);
            return;
        }

        if (Definition.Kind == WidgetKind.Custom)
        {
            item = item with { Display = reading.Unit is "%" or "°C" ? WidgetItemDisplay.Bar : WidgetItemDisplay.Value };
        }

        Change(d => d with { Items = [.. d.Items, item] });
    }

    private void ReplaceReading(SensorReading reading)
    {
        if (_hub.Snapshot is { } snapshot)
        {
            Panel?.ReplaceSensor(WidgetItemFactory.FromReading(snapshot, reading));
        }
    }
}

/// <summary>Élément du widget dans l'éditeur : libellé, affichage, ordre.</summary>
public sealed class EditorItem : ObservableObject
{
    private readonly WidgetEditorViewModel _editor;
    private readonly int _index;
    private string _label;
    private string _source = string.Empty;

    public EditorItem(WidgetEditorViewModel editor, WidgetItem item, int index, int count, SensorSnapshot? snapshot)
    {
        _editor = editor;
        _index = index;
        Item = item;
        _label = item.Label ?? string.Empty;
        CanMoveUp = index > 0;
        CanMoveDown = index < count - 1;
        MoveUpCommand = new RelayCommand(() => Move(-1));
        MoveDownCommand = new RelayCommand(() => Move(1));
        RemoveCommand = new RelayCommand(() => _editor.Change(d => d with { Items = d.Items.Where((_, i) => i != _index).ToList() }));
        RefreshSource(snapshot);
    }

    public WidgetItem Item { get; private set; }

    public bool IsClock => Item.Kind == WidgetItemKind.Clock;

    public bool IsSensor => Item.Kind == WidgetItemKind.Sensor;

    public string Title => IsClock ? L.T("Heure et date") : Item.LabelHint ?? L.T("Capteur");

    /// <summary>Composant et valeur actuelle, ou explication si le capteur est introuvable.</summary>
    public string Source
    {
        get => _source;
        private set => SetProperty(ref _source, value);
    }

    /// <summary>Libellé affiché dans le widget (vide : nom du capteur).</summary>
    public string Label
    {
        get => _label;
        set
        {
            if (SetProperty(ref _label, value ?? string.Empty))
            {
                var label = WidgetDefinition.CleanText(value);
                UpdateItem(i => i with { Label = label });
            }
        }
    }

    public IReadOnlyList<DisplayOption> Displays { get; } =
    [
        new(WidgetItemDisplay.Value, L.T("Valeur")),
        new(WidgetItemDisplay.Bar, L.T("Barre")),
        new(WidgetItemDisplay.Graph, L.T("Courbe")),
    ];

    public DisplayOption SelectedDisplay
    {
        get => Displays.First(d => d.Display == Item.Display);
        set
        {
            if (value is not null && value.Display != Item.Display)
            {
                UpdateItem(i => i with { Display = value.Display });
            }
        }
    }

    public bool CanMoveUp { get; }

    public bool CanMoveDown { get; }

    public ICommand MoveUpCommand { get; }

    public ICommand MoveDownCommand { get; }

    public ICommand RemoveCommand { get; }

    /// <summary>Reprend l'élément enregistré (libellé nettoyé, affichage), sans toucher au texte en cours de saisie.</summary>
    public void Sync(WidgetItem item)
    {
        Item = item;
        OnPropertyChanged(nameof(SelectedDisplay));
    }

    public void RefreshSource(SensorSnapshot? snapshot)
    {
        if (IsClock)
        {
            Source = L.T("Horloge de Windows");
            return;
        }

        if (snapshot is null)
        {
            Source = L.T("En attente de la première lecture des capteurs.");
            return;
        }

        if (WidgetItemFactory.Resolve(snapshot, Item) is not { } reading)
        {
            Source = L.T("Capteur introuvable sur ce PC ({0}) : la valeur s'affiche « — ».", Item.DeviceHint ?? L.T("composant inconnu"));
            return;
        }

        var device = reading.DeviceIndex >= 0 && reading.DeviceIndex < snapshot.Devices.Count ? snapshot.Devices[reading.DeviceIndex].Name : string.Empty;
        var culture = CultureInfo.CurrentCulture;
        Source = $"{device} · {ValueFormatter.FormatValue(reading.Value, reading.Unit, culture)} {ValueFormatter.FormatUnit(reading.Unit)}".TrimEnd();
    }

    private void Move(int offset) => _editor.Change(d =>
    {
        var items = d.Items.ToList();
        var target = _index + offset;
        if (target < 0 || target >= items.Count)
        {
            return d;
        }

        (items[_index], items[target]) = (items[target], items[_index]);
        return d with { Items = items };
    });

    private void UpdateItem(Func<WidgetItem, WidgetItem> change) => _editor.Change(d => d with
    {
        Items = d.Items.Select((item, i) => i == _index ? change(item) : item).ToList(),
    });
}

/// <summary>Durée proposée pour les courbes.</summary>
public sealed record DurationOption(int Seconds, string Title);

/// <summary>Affichage proposé pour un capteur d'un widget personnalisé.</summary>
public sealed record DisplayOption(WidgetItemDisplay Display, string Title);

/// <summary>Capteur trouvé par la recherche de l'éditeur.</summary>
public sealed record SensorChoice(string Title, string Detail, Brush Accent, ICommand AddCommand, ICommand ReplaceCommand);

/// <summary>Pastille de couleur d'accent.</summary>
public sealed class AccentOption : ObservableObject
{
    private readonly WidgetEditorViewModel _editor;

    public AccentOption(string? color, string title, Brush? brush, WidgetEditorViewModel editor)
    {
        Color = color;
        Title = title;
        Brush = brush;
        _editor = editor;
        SelectCommand = new RelayCommand(() => _editor.SelectAccent(Color));
    }

    public string? Color { get; }

    public string Title { get; }

    /// <summary>Couleur de la pastille (null : pastille « automatique » multicolore).</summary>
    public Brush? Brush { get; }

    public bool IsAutomatic => Color is null;

    public bool IsSelected => string.Equals(_editor.Accent, Color, StringComparison.OrdinalIgnoreCase);

    public ICommand SelectCommand { get; }

    public void Refresh() => OnPropertyChanged(nameof(IsSelected));
}
