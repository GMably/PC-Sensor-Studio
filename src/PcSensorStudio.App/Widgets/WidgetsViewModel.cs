using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Windows.Controls;
using System.Windows.Input;
using PcSensorStudio.App.Infrastructure;
using PcSensorStudio.App.Services;
using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.App.Widgets;

/// <summary>
/// Section « Widgets » : catalogue, liste des widgets créés, mode édition et masquage.
/// </summary>
public sealed class WidgetsViewModel : ObservableObject, IDisposable
{
    private readonly WidgetManager _manager;
    private readonly SensorHub _hub;

    public WidgetsViewModel(WidgetManager manager, SensorHub hub)
    {
        _manager = manager;
        _hub = hub;

        Catalog =
        [
            new CatalogEntry(
                "Barre panoramique",
                "L'heure et les mesures essentielles côte à côte : processeur, carte graphique, mémoire, réseau.",
                "\uE7F4",
                new RelayCommand(() => _manager.Add(WidgetFactory.CreatePanoramic(_hub.Snapshot)))),
            new CatalogEntry(
                "Jauge",
                "Un capteur en grand, sur un arc de 270° (utilisation du processeur au départ).",
                "\uEC48",
                new RelayCommand(() => _manager.Add(WidgetFactory.CreateGauge(_hub.Snapshot)))),
            new CatalogEntry(
                "Valeurs texte",
                "Quelques valeurs sobres, empilées (températures du processeur et de la carte graphique au départ).",
                "\uE8D2",
                new RelayCommand(() => _manager.Add(WidgetFactory.CreateText(_hub.Snapshot)))),
        ];

        _manager.PropertyChanged += OnManagerPropertyChanged;
        _manager.Widgets.CollectionChanged += OnWidgetsCollectionChanged;
        Rebuild();
    }

    public IReadOnlyList<CatalogEntry> Catalog { get; }

    public ObservableCollection<WidgetEntry> Entries { get; } = [];

    public bool HasWidgets => Entries.Count > 0;

    public string CountText => Entries.Count switch
    {
        0 => "Aucun widget",
        1 => "1 widget",
        var n => string.Create(CultureInfo.CurrentCulture, $"{n} widgets"),
    };

    public bool IsEditMode
    {
        get => _manager.IsEditMode;
        set => _manager.IsEditMode = value;
    }

    public bool AreHidden
    {
        get => _manager.AreHidden;
        set => _manager.AreHidden = value;
    }

    public void Dispose()
    {
        _manager.PropertyChanged -= OnManagerPropertyChanged;
        _manager.Widgets.CollectionChanged -= OnWidgetsCollectionChanged;
        foreach (var entry in Entries)
        {
            entry.Dispose();
        }
    }

    private void Rebuild()
    {
        foreach (var entry in Entries)
        {
            entry.Dispose();
        }

        Entries.Clear();
        foreach (var widget in _manager.Widgets)
        {
            Entries.Add(new WidgetEntry(widget, _manager));
        }

        OnPropertyChanged(nameof(HasWidgets));
        OnPropertyChanged(nameof(CountText));
    }

    private void OnWidgetsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => Rebuild();

    private void OnManagerPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(WidgetManager.IsEditMode) or nameof(WidgetManager.AreHidden))
        {
            OnPropertyChanged(e.PropertyName);
        }
    }
}

/// <summary>Type de widget proposé dans le catalogue.</summary>
public sealed record CatalogEntry(string Title, string Description, string Glyph, ICommand AddCommand);

/// <summary>Ligne de la liste « Mes widgets ».</summary>
public sealed class WidgetEntry : ObservableObject, IDisposable
{
    private readonly WidgetManager _manager;
    private IReadOnlyList<WidgetItem>? _itemsSource;

    public WidgetEntry(WidgetViewModel widget, WidgetManager manager)
    {
        Widget = widget;
        _manager = manager;
        Widget.PropertyChanged += OnWidgetPropertyChanged;
        RefreshItems();
    }

    public WidgetViewModel Widget { get; }

    public string Name => Widget.Name;

    public string Glyph => Widget.Definition.Kind switch
    {
        WidgetKind.Panoramic => "\uE7F4",
        WidgetKind.Gauge => "\uEC48",
        _ => "\uE8D2",
    };

    public string Summary
    {
        get
        {
            var definition = Widget.Definition;
            var kind = definition.Kind switch
            {
                WidgetKind.Panoramic => "Barre panoramique",
                WidgetKind.Gauge => "Jauge",
                _ => "Valeurs texte",
            };
            var layer = definition.Layer switch
            {
                WidgetLayer.Topmost => "toujours au premier plan",
                WidgetLayer.Normal => "position normale",
                _ => "sur le bureau",
            };
            var parts = new List<string> { kind, layer, string.Create(CultureInfo.CurrentCulture, $"{definition.Scale * 100:0} %") };
            if (definition.IsLocked)
            {
                parts.Add("verrouillé");
            }

            if (definition.ClickThrough)
            {
                parts.Add("clics traversants");
            }

            return string.Join(" · ", parts);
        }
    }

    public bool IsVisible
    {
        get => Widget.Definition.IsVisible;
        set => _manager.Update(Widget.Id, d => d with { IsVisible = value });
    }

    public ObservableCollection<ItemChip> Items { get; } = [];

    public ContextMenu CreateMenu() => WidgetMenu.Create(_manager, Widget.Id);

    public void Dispose() => Widget.PropertyChanged -= OnWidgetPropertyChanged;

    private void OnWidgetPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.IsNullOrEmpty(e.PropertyName))
        {
            RefreshItems();
            OnPropertyChanged(string.Empty);
        }
    }

    private void RefreshItems()
    {
        var items = Widget.Definition.Items;
        if (ReferenceEquals(items, _itemsSource))
        {
            return;
        }

        _itemsSource = items;
        Items.Clear();
        foreach (var item in items)
        {
            var label = item.Kind == WidgetItemKind.Clock ? "Heure et date" : item.Label ?? item.LabelHint ?? "Capteur";
            var captured = item;
            Items.Add(new ItemChip(label, new RelayCommand(() => _manager.RemoveItem(Widget.Id, captured))));
        }
    }
}

/// <summary>Capteur (ou horloge) d'un widget, avec un bouton pour le retirer.</summary>
public sealed record ItemChip(string Label, ICommand RemoveCommand);
