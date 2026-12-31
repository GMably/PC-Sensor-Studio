using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using PcSensorStudio.App.Infrastructure;
using PcSensorStudio.App.Services;
using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.App.Widgets;

/// <summary>
/// Partie de l'éditeur propre aux panneaux : choix d'un élément (dans la liste ou sur le dessin), déplacement et réglages.
/// </summary>
public sealed class PanelEditorViewModel : ObservableObject, IDisposable
{
    private readonly WidgetEditorViewModel _editor;
    private int _selectedIndex = -1;
    private PanelElementEditor? _selected;
    private bool _syncing;

    public PanelEditorViewModel(WidgetEditorViewModel editor, PanelWidgetViewModel widget)
    {
        _editor = editor;
        Widget = widget;
        AddTextCommand = new RelayCommand(() => Add(new WidgetItem { Kind = WidgetItemKind.Text, Label = L.T("Texte") }));
        AddClockCommand = new RelayCommand(() => Add(WidgetItem.Clock()));
        RemoveCommand = new RelayCommand(RemoveSelected);
        DuplicateCommand = new RelayCommand(DuplicateSelected);
        widget.BoundsChanged += OnBoundsChanged;
        Sync();
        SelectedIndex = Entries.Count > 0 ? 0 : -1;
    }

    /// <summary>Le dessin (sélection, positions) doit être actualisé.</summary>
    internal event EventHandler? Redraw;

    public PanelWidgetViewModel Widget { get; }

    public ObservableCollection<PanelEntry> Entries { get; } = [];

    public bool HasEntries => Entries.Count > 0;

    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            // Pendant une mise à jour de la liste, celle-ci annonce une sélection vide : on l'ignore.
            if (_syncing || value >= Entries.Count || !SetProperty(ref _selectedIndex, Math.Max(-1, value)))
            {
                return;
            }

            ReloadSelected();
            Redraw?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Réglages de l'élément choisi (null : aucun).</summary>
    public PanelElementEditor? Selected
    {
        get => _selected;
        private set
        {
            if (SetProperty(ref _selected, value))
            {
                OnPropertyChanged(nameof(HasSelection));
            }
        }
    }

    public bool HasSelection => _selected is not null;

    public ICommand AddTextCommand { get; }

    public ICommand AddClockCommand { get; }

    public ICommand RemoveCommand { get; }

    public ICommand DuplicateCommand { get; }

    public void Dispose() => Widget.BoundsChanged -= OnBoundsChanged;

    /// <summary>Ajoute un élément sous les autres et le choisit.</summary>
    internal void Add(WidgetItem item)
    {
        _editor.Change(d => d with { Items = [.. d.Items, item] });
        SelectedIndex = Entries.Count - 1;
    }

    internal void RemoveSelected()
    {
        if (_selectedIndex < 0)
        {
            return;
        }

        var index = _selectedIndex;
        SelectedIndex = -1;
        _editor.Change(d => d with { Items = d.Items.Where((_, i) => i != index).ToList() });
        SelectedIndex = Math.Min(index, Entries.Count - 1);
    }

    internal void ChangeElement(int index, Func<PanelElement, PanelElement> change) =>
        ChangeItem(index, i => i with { Panel = change(i.Panel ?? new PanelElement()) });

    internal void ChangeItem(int index, Func<WidgetItem, WidgetItem> change) =>
        _editor.Change(d => d with { Items = d.Items.Select((item, i) => i == index ? change(item) : item).ToList() });

    /// <summary>Change le capteur de l'élément choisi, en gardant sa place et son style.</summary>
    internal void ReplaceSensor(WidgetItem sensor)
    {
        if (Selected is { IsSensor: true })
        {
            ChangeItem(_selectedIndex, i => sensor with { Display = i.Display, Panel = i.Panel });
        }
    }

    /// <summary>Déplace un élément pour que son coin supérieur gauche soit au point donné, quel que soit son ancrage.</summary>
    internal void MoveTo(int index, double left, double top)
    {
        var width = Widget.Elements[index].Bounds.Width;
        ChangeElement(index, e => e with
        {
            X = Math.Round(left + AnchorOffset(e.Alignment, width)),
            Y = Math.Round(top),
        });
    }

    /// <summary>Change la taille d'une courbe ou d'une barre sans bouger son coin supérieur gauche.</summary>
    internal void Resize(int index, double width, double height)
    {
        var left = Widget.Elements[index].Bounds.Left;
        width = Math.Max(PanelElement.MinLength, Math.Round(width));
        ChangeElement(index, e => e with
        {
            Width = width,
            Height = Math.Max(PanelElement.MinLength, Math.Round(height)),
            X = Math.Round(left + AnchorOffset(e.Alignment, width)),
        });
    }

    internal static double AnchorOffset(PanelAlignment alignment, double width) => alignment switch
    {
        PanelAlignment.Center => width / 2,
        PanelAlignment.Right => width,
        _ => 0,
    };

    /// <summary>Reprend les éléments du widget après une modification, sans toucher aux champs en cours de saisie.</summary>
    internal void Sync()
    {
        var items = Widget.Definition.Items;
        if (Entries.Count != items.Count)
        {
            _syncing = true;
            Entries.Clear();
            foreach (var _ in items)
            {
                Entries.Add(new PanelEntry());
            }

            _syncing = false;
            _selectedIndex = Math.Min(_selectedIndex, Entries.Count - 1);
            ReloadSelected();

            OnPropertyChanged(nameof(SelectedIndex));
            OnPropertyChanged(nameof(HasEntries));
        }

        for (var i = 0; i < items.Count; i++)
        {
            Entries[i].Update(items[i]);
        }

        Selected?.Sync();
        Redraw?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Relit les réglages de l'élément choisi, par exemple quand la liste des polices a changé.</summary>
    internal void ReloadSelected() => Selected = _selectedIndex >= 0 ? new PanelElementEditor(this, _selectedIndex) : null;

    private void DuplicateSelected()
    {
        if (_selectedIndex >= 0 && _selectedIndex < Widget.Definition.Items.Count)
        {
            var item = Widget.Definition.Items[_selectedIndex];
            Add(item with { Panel = (item.Panel ?? new PanelElement()) with { X = item.Panel!.X + 10, Y = item.Panel.Y + 10 } });
        }
    }

    private void OnBoundsChanged(object? sender, EventArgs e) => Redraw?.Invoke(this, EventArgs.Empty);
}

/// <summary>Élément dans la liste des éléments d'un panneau.</summary>
public sealed class PanelEntry : ObservableObject
{
    private string _title = string.Empty;
    private string _glyph = string.Empty;

    public string Title
    {
        get => _title;
        private set => SetProperty(ref _title, value);
    }

    public string Glyph
    {
        get => _glyph;
        private set => SetProperty(ref _glyph, value);
    }

    internal void Update(WidgetItem item)
    {
        Title = item.Kind switch
        {
            WidgetItemKind.Text => L.T("« {0} »", item.Label ?? L.T("Texte")),
            WidgetItemKind.Clock => PanelText.ForClock(item.Panel ?? new PanelElement(), DateTime.Now, CultureInfo.CurrentCulture),
            _ => WidgetKinds.LabelFor(item),
        };
        Glyph = item switch
        {
            { Kind: WidgetItemKind.Text } => "\uE8D2",
            { Kind: WidgetItemKind.Clock } => "\uE823",
            { Display: WidgetItemDisplay.Graph } => "\uE9D2",
            { Display: WidgetItemDisplay.Bar } => "\uE9D9",
            _ => "\uE9CA",
        };
    }
}

/// <summary>Choix proposé dans une liste de pastilles.</summary>
public sealed record PanelChoice<T>(T Value, string Title);

/// <summary>Réglages d'un élément de panneau. Chaque changement s'applique tout de suite.</summary>
public sealed class PanelElementEditor : ObservableObject
{
    private const string CustomColorStart = "#FFFFFF";

    private readonly PanelEditorViewModel _panel;
    private readonly int _index;
    private string _text;
    private string _prefix;
    private string _suffix;
    private string _format;
    private string _lastColor;

    public PanelElementEditor(PanelEditorViewModel panel, int index)
    {
        _panel = panel;
        _index = index;
        _text = Item.Label ?? string.Empty;
        _prefix = Element.Prefix ?? string.Empty;
        _suffix = Element.Suffix ?? string.Empty;
        _format = Element.Format ?? PanelText.DefaultClockFormat;
        _lastColor = Element.Color ?? CustomColorStart;

        FontOptions = FontLibrary.Options(L.T("Celle du widget"), Element.FontFamily, panel.Widget.WidgetFont);
        PlaceLeftCommand = new RelayCommand(() => PlaceHorizontally(PanelAlignment.Left));
        PlaceCenterCommand = new RelayCommand(() => PlaceHorizontally(PanelAlignment.Center));
        PlaceRightCommand = new RelayCommand(() => PlaceHorizontally(PanelAlignment.Right));
        PlaceTopCommand = new RelayCommand(() => PlaceVertically(0));
        PlaceMiddleCommand = new RelayCommand(() => PlaceVertically(0.5));
        PlaceBottomCommand = new RelayCommand(() => PlaceVertically(1));
    }

    private WidgetItem Item => _index < _panel.Widget.Definition.Items.Count ? _panel.Widget.Definition.Items[_index] : new WidgetItem();

    private PanelElement Element => Item.Panel ?? new PanelElement();

    // ---- Nature ----

    public bool IsSensor => Item.Kind == WidgetItemKind.Sensor;

    public bool IsClock => Item.Kind == WidgetItemKind.Clock;

    public bool IsFixedText => Item.Kind == WidgetItemKind.Text;

    /// <summary>Valeur en chiffres d'un capteur (ni courbe ni barre).</summary>
    public bool IsValue => IsSensor && Item.Display == WidgetItemDisplay.Value;

    public bool IsGraph => IsSensor && Item.Display == WidgetItemDisplay.Graph;

    /// <summary>Tout ce qui s'écrit : valeur, date ou texte.</summary>
    public bool HasText => !PanelLayout.HasFixedSize(Item);

    /// <summary>Courbe ou barre, dont on règle les dimensions.</summary>
    public bool HasSize => !HasText;

    public string Title => Item.Kind switch
    {
        WidgetItemKind.Text => L.T("Texte"),
        WidgetItemKind.Clock => L.T("Heure ou date"),
        _ => Item.Label ?? Item.LabelHint ?? L.T("Capteur"),
    };

    /// <summary>Nom du capteur et son composant.</summary>
    public string? Source => IsSensor ? string.Join(" · ", new[] { Item.LabelHint, Item.DeviceHint }.OfType<string>()) : null;

    // ---- Contenu ----

    public IReadOnlyList<DisplayOption> Displays { get; } =
    [
        new(WidgetItemDisplay.Value, L.T("Valeur")),
        new(WidgetItemDisplay.Graph, L.T("Courbe")),
        new(WidgetItemDisplay.Bar, L.T("Barre")),
    ];

    public DisplayOption? SelectedDisplay
    {
        get => Displays.FirstOrDefault(d => d.Display == Item.Display);
        set
        {
            if (value is not null && value.Display != Item.Display)
            {
                _panel.ChangeItem(_index, i => i with
                {
                    Display = value.Display,
                    Panel = (i.Panel ?? new PanelElement()) with
                    {
                        // Une barre est fine, une courbe est haute : la taille de l'autre affichage n'aurait pas de sens.
                        Height = value.Display == WidgetItemDisplay.Bar ? 5 : 36,
                        Tone = value.Display == WidgetItemDisplay.Value ? PanelTone.Primary : PanelTone.Accent,
                    },
                });
            }
        }
    }

    public string Text
    {
        get => _text;
        set
        {
            if (SetProperty(ref _text, value ?? string.Empty))
            {
                _panel.ChangeItem(_index, i => i with { Label = value });
            }
        }
    }

    public string Prefix
    {
        get => _prefix;
        set
        {
            if (SetProperty(ref _prefix, value ?? string.Empty))
            {
                Change(e => e with { Prefix = value });
            }
        }
    }

    public string Suffix
    {
        get => _suffix;
        set
        {
            if (SetProperty(ref _suffix, value ?? string.Empty))
            {
                Change(e => e with { Suffix = value });
            }
        }
    }

    public bool ShowUnit
    {
        get => Element.ShowUnit;
        set => Change(e => e with { ShowUnit = value });
    }

    public bool KeepUnit
    {
        get => Element.KeepUnit;
        set => Change(e => e with { KeepUnit = value });
    }

    public IReadOnlyList<PanelChoice<int?>> DecimalOptions { get; } =
        [new(null, L.T("Auto")), new(0, "0"), new(1, "1"), new(2, "2"), new(3, "3")];

    public PanelChoice<int?>? SelectedDecimals
    {
        get => DecimalOptions.FirstOrDefault(o => o.Value == Element.Decimals);
        set
        {
            if (value is not null)
            {
                Change(e => e with { Decimals = value.Value });
            }
        }
    }

    // ---- Heure et date ----

    /// <summary>Formats courants, chacun montré avec la date du jour.</summary>
    public IReadOnlyList<PanelChoice<string>> Formats { get; } =
        new[] { "HH:mm", "HH:mm:ss", "dddd", L.T("d MMMM yyyy"), "d MMMM yyyy", "d MMMM, yyyy", "dddd d MMMM", "dd/MM/yyyy" }
            .Distinct()
            .Select(f => new PanelChoice<string>(f, PanelText.ForClock(new PanelElement { Format = f }, DateTime.Now, CultureInfo.CurrentCulture)))
            .ToList();

    public PanelChoice<string>? SelectedFormat
    {
        get => Formats.FirstOrDefault(f => f.Value == (Element.Format ?? PanelText.DefaultClockFormat));
        set
        {
            if (value is not null)
            {
                Format = value.Value;
            }
        }
    }

    public string Format
    {
        get => _format;
        set
        {
            if (SetProperty(ref _format, value ?? string.Empty))
            {
                Change(e => e with { Format = value });
            }
        }
    }

    public IReadOnlyList<PanelChoice<PanelTextCase>> Cases { get; } =
    [
        new(PanelTextCase.Capitalized, L.T("Majuscule À Chaque Mot")),
        new(PanelTextCase.Normal, L.T("sans majuscule")),
        new(PanelTextCase.Upper, L.T("TOUT EN MAJUSCULES")),
    ];

    public PanelChoice<PanelTextCase>? SelectedCase
    {
        get => Cases.FirstOrDefault(c => c.Value == Element.TextCase);
        set
        {
            if (value is not null)
            {
                Change(e => e with { TextCase = value.Value });
            }
        }
    }

    // ---- Style ----

    public double FontSize
    {
        get => Element.FontSize;
        set => Change(e => e with { FontSize = value });
    }

    public bool Bold
    {
        get => Element.Bold;
        set => Change(e => e with { Bold = value });
    }

    public IReadOnlyList<FontOption> FontOptions { get; }

    public FontOption? SelectedFont
    {
        get => FontOptions.FirstOrDefault(f => string.Equals(f.Name, Element.FontFamily, StringComparison.OrdinalIgnoreCase)) ?? FontOptions[0];
        set
        {
            if (value is not null)
            {
                Change(e => e with { FontFamily = value.Name });
            }
        }
    }

    /// <summary>Couleurs du thème, puis couleur libre (null).</summary>
    public IReadOnlyList<PanelChoice<PanelTone?>> Colors { get; } =
    [
        new(PanelTone.Primary, L.T("Principale")),
        new(PanelTone.Secondary, L.T("Secondaire")),
        new(PanelTone.Tertiary, L.T("Discrète")),
        new(PanelTone.Accent, L.T("Accent")),
        new(null, L.T("Personnalisée")),
    ];

    public PanelChoice<PanelTone?>? SelectedColor
    {
        get => Colors.FirstOrDefault(c => c.Value == (IsCustomColor ? null : Element.Tone));
        set
        {
            if (value is not null)
            {
                Change(e => value.Value is { } tone ? e with { Tone = tone, Color = null } : e with { Color = _lastColor });
            }
        }
    }

    public bool IsCustomColor => Element.Color is not null;

    public string CustomColor
    {
        get => Element.Color ?? _lastColor;
        set
        {
            if (IsCustomColor && ColorMath.TryParseHex(value, out var color) && color != Element.Color)
            {
                _lastColor = color;
                Change(e => e with { Color = color });
            }
        }
    }

    // ---- Courbe ----

    public bool Smooth
    {
        get => Element.Smooth;
        set => Change(e => e with { Smooth = value });
    }

    public bool Fill
    {
        get => Element.Fill;
        set => Change(e => e with { Fill = value });
    }

    public double Thickness
    {
        get => Element.Thickness;
        set => Change(e => e with { Thickness = value });
    }

    public double FillOpacity
    {
        get => Element.FillOpacity;
        set => Change(e => e with { FillOpacity = value });
    }

    /// <summary>Capteur affiché, pour montrer l'échelle actuelle de sa courbe.</summary>
    public WidgetValue? Value => _index < _panel.Widget.Elements.Count ? _panel.Widget.Elements[_index].Value : null;

    public bool AutoScale
    {
        get => Element is { ScaleMinimum: null, ScaleMaximum: null };
        set
        {
            if (value)
            {
                Change(e => e with { ScaleMinimum = null, ScaleMaximum = null });
            }
        }
    }

    public bool CustomScale
    {
        get => !AutoScale;
        set
        {
            if (value && AutoScale)
            {
                // Part de l'échelle affichée : rien ne bouge tant qu'on n'a pas écrit de nouvelle valeur.
                var (minimum, maximum) = Value?.GraphRange ?? (0, 100);
                Change(e => e with { ScaleMinimum = minimum, ScaleMaximum = maximum });
            }
        }
    }

    public double ScaleMinimum
    {
        get => Element.ScaleMinimum ?? Value?.GraphRange?.Minimum ?? 0;
        set => Change(e => e with { ScaleMinimum = value });
    }

    public double ScaleMaximum
    {
        get => Element.ScaleMaximum ?? Value?.GraphRange?.Maximum ?? 100;
        set => Change(e => e with { ScaleMaximum = value });
    }

    /// <summary>Unité des deux bornes : celle du capteur, même si le widget en affiche une plus lisible.</summary>
    public string ScaleUnit => Value?.Reading?.Unit ?? string.Empty;

    public string? ScaleError => Element is { ScaleMinimum: { } low, ScaleMaximum: { } high } && high <= low
        ? L.T("La valeur du haut doit être plus grande que celle du bas. En attendant, l'échelle reste automatique.")
        : null;

    // ---- Place ----

    public int X
    {
        get => (int)Math.Round(Element.X);
        set => Change(e => e with { X = value });
    }

    public int Y
    {
        get => (int)Math.Round(Element.Y);
        set => Change(e => e with { Y = value });
    }

    public int Width
    {
        get => (int)Math.Round(Element.Width);
        set => Change(e => e with { Width = value });
    }

    public int Height
    {
        get => (int)Math.Round(Element.Height);
        set => Change(e => e with { Height = value });
    }

    public IReadOnlyList<PanelChoice<PanelAlignment>> Alignments { get; } =
        [new(PanelAlignment.Left, L.T("À gauche")), new(PanelAlignment.Center, L.T("Au centre")), new(PanelAlignment.Right, L.T("À droite"))];

    /// <summary>Côté qui reste en place quand le texte s'allonge. Changer de côté ne déplace pas l'élément.</summary>
    public PanelChoice<PanelAlignment>? SelectedAlignment
    {
        get => Alignments.FirstOrDefault(a => a.Value == Element.Alignment);
        set
        {
            if (value is not null && value.Value != Element.Alignment)
            {
                var bounds = Bounds;
                Change(e => e with
                {
                    Alignment = value.Value,
                    X = Math.Round(bounds.Left + PanelEditorViewModel.AnchorOffset(value.Value, bounds.Width)),
                });
            }
        }
    }

    public ICommand PlaceLeftCommand { get; }

    public ICommand PlaceCenterCommand { get; }

    public ICommand PlaceRightCommand { get; }

    public ICommand PlaceTopCommand { get; }

    public ICommand PlaceMiddleCommand { get; }

    public ICommand PlaceBottomCommand { get; }

    private Rect Bounds => _index < _panel.Widget.Elements.Count ? _panel.Widget.Elements[_index].Bounds : default;

    /// <summary>Relit tous les réglages, sauf les champs de texte en cours de saisie.</summary>
    internal void Sync()
    {
        foreach (var property in new[]
        {
            nameof(IsValue), nameof(IsGraph), nameof(HasText), nameof(HasSize), nameof(Title), nameof(Source), nameof(SelectedDisplay), nameof(ShowUnit),
            nameof(KeepUnit), nameof(SelectedDecimals), nameof(SelectedFormat), nameof(SelectedCase), nameof(FontSize),
            nameof(Bold), nameof(SelectedFont), nameof(SelectedColor), nameof(IsCustomColor), nameof(CustomColor), nameof(Smooth), nameof(Fill),
            nameof(Thickness), nameof(FillOpacity), nameof(Value), nameof(AutoScale), nameof(CustomScale), nameof(ScaleMinimum), nameof(ScaleMaximum),
            nameof(ScaleUnit), nameof(ScaleError), nameof(X), nameof(Y), nameof(Width), nameof(Height), nameof(SelectedAlignment),
        })
        {
            OnPropertyChanged(property);
        }
    }

    private void Change(Func<PanelElement, PanelElement> change) => _panel.ChangeElement(_index, change);

    /// <summary>Colle l'élément à gauche, au centre ou à droite du panneau ; il y reste même si sa valeur s'allonge.</summary>
    private void PlaceHorizontally(PanelAlignment alignment) => Change(e => e with
    {
        Alignment = alignment,
        X = alignment switch
        {
            PanelAlignment.Center => Math.Round(_panel.Widget.PanelWidth / 2),
            PanelAlignment.Right => _panel.Widget.PanelWidth - PanelLayout.Margin,
            _ => PanelLayout.Margin,
        },
    });

    private void PlaceVertically(double position)
    {
        var free = _panel.Widget.PanelHeight - Bounds.Height;
        Change(e => e with { Y = Math.Round(position switch { 0 => 4, 1 => free - 4, _ => free * position }) });
    }
}
