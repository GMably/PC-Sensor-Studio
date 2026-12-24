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
    private WidgetEditorViewModel? _editor;

    public WidgetsViewModel(WidgetManager manager, SensorHub hub)
    {
        _manager = manager;
        _hub = hub;

        Catalog = WidgetKinds.Classic
            .Select(k => new CatalogEntry(k.Title, k.Description, k.Glyph, new RelayCommand(() => _manager.Add(WidgetFactory.Create(k.Kind, _hub.Snapshot)))))
            .ToList();

        PanelCatalog =
        [
            Panel(PanelTemplate.Cpu, L.T("Processeur"), L.T("Courbe d'utilisation, tension, puissance, températures CCD1 et Tctl/Tdie, fréquence."), "\uE950"),
            Panel(PanelTemplate.Gpu, L.T("Carte graphique"), L.T("Courbe d'utilisation, tension, puissance, température et point chaud, fréquence."), "\uF211"),
            Panel(PanelTemplate.Ram, L.T("Mémoire vive"), L.T("Courbe d'occupation, mémoire utilisée et totale, température des barrettes."), "\uE964"),
            Panel(PanelTemplate.Vram, L.T("Mémoire vidéo"), L.T("Courbe de la mémoire utilisée, activité, température et fréquence."), "\uE964"),
            Panel(PanelTemplate.DateTime, L.T("Date et heure"), L.T("Le jour, la date et l'heure ; format, taille et police au choix pour chacun."), "\uE823"),
            Panel(PanelTemplate.Backdrop, L.T("Fond"), L.T("Un simple fond à étirer derrière vos panneaux, à la couleur du thème ou à la vôtre."), "\uE7FB"),
            Panel(PanelTemplate.Empty, L.T("Panneau vide"), L.T("Partez de zéro : ajoutez ce que vous voulez et placez-le à la souris."), "\uF246"),
        ];

        CatalogEntry Panel(PanelTemplate template, string title, string description, string glyph) =>
            new(title, description, glyph, new RelayCommand(() => AddPanel(template)));

        _manager.PropertyChanged += OnManagerPropertyChanged;
        _manager.Widgets.CollectionChanged += OnWidgetsCollectionChanged;
        Rebuild();
    }

    public IReadOnlyList<CatalogEntry> Catalog { get; }

    /// <summary>Panneaux prêts à l'emploi, panneau vide et fond.</summary>
    public IReadOnlyList<CatalogEntry> PanelCatalog { get; }

    /// <summary>Éditeur ouvert (null : la liste des widgets est affichée).</summary>
    public WidgetEditorViewModel? Editor
    {
        get => _editor;
        private set
        {
            var previous = _editor;
            if (SetProperty(ref _editor, value))
            {
                previous?.Dispose();
                OnPropertyChanged(nameof(IsEditing));
            }
        }
    }

    public bool IsEditing => _editor is not null;

    /// <summary>Ouvre l'éditeur d'un widget.</summary>
    public void Edit(Guid id)
    {
        if (_manager.Find(id) is not null)
        {
            Editor = new WidgetEditorViewModel(_manager, _hub, id, CloseEditor);
        }
    }

    public void CloseEditor() => Editor = null;

    public ObservableCollection<WidgetEntry> Entries { get; } = [];

    public bool HasWidgets => Entries.Count > 0;

    public string CountText => Entries.Count switch
    {
        0 => L.T("Aucun widget"),
        1 => L.T("1 widget"),
        var n => L.T("{0} widgets", n),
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

    public bool CanSimulate => _manager.CanSimulate;

    public bool IsSimulating
    {
        get => _manager.IsSimulating;
        set => _manager.IsSimulating = value;
    }

    public void Dispose()
    {
        Editor = null;
        _manager.PropertyChanged -= OnManagerPropertyChanged;
        _manager.Widgets.CollectionChanged -= OnWidgetsCollectionChanged;
        foreach (var entry in Entries)
        {
            entry.Dispose();
        }
    }

    private void AddPanel(PanelTemplate template)
    {
        var definition = PanelFactory.Create(template, _hub.Snapshot);
        _manager.Add(definition);
        if (template == PanelTemplate.Empty)
        {
            // Un panneau vide n'a d'intérêt que rempli : son éditeur s'ouvre tout de suite.
            Edit(definition.Id);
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
            Entries.Add(new WidgetEntry(widget, _manager, Edit));
        }

        OnPropertyChanged(nameof(HasWidgets));
        OnPropertyChanged(nameof(CountText));
    }

    /// <summary>Change la place d'un widget dans la liste.</summary>
    public void Move(WidgetEntry entry, int index) => _manager.Move(entry.Widget.Id, index);

    private void OnWidgetsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Move)
        {
            // Les autres lignes restent en place : la ligne déplacée suit la souris sans clignoter.
            Entries.Move(e.OldStartingIndex, e.NewStartingIndex);
            return;
        }

        Rebuild();
    }

    private void OnManagerPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(WidgetManager.IsEditMode) or nameof(WidgetManager.AreHidden)
            or nameof(WidgetManager.IsSimulating) or nameof(WidgetManager.CanSimulate))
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
    private bool _isDragged;

    public WidgetEntry(WidgetViewModel widget, WidgetManager manager, Action<Guid> edit)
    {
        Widget = widget;
        _manager = manager;
        EditCommand = new RelayCommand(() => edit(widget.Id));
        Widget.PropertyChanged += OnWidgetPropertyChanged;
        RefreshItems();
    }

    public WidgetViewModel Widget { get; }

    public string Name => Widget.Name;

    public ICommand EditCommand { get; }

    public string Glyph => WidgetKinds.For(Widget.Definition.Kind).Glyph;

    public string Summary
    {
        get
        {
            var definition = Widget.Definition;
            var kind = WidgetKinds.For(definition.Kind).Title;
            var layer = definition.Layer switch
            {
                WidgetLayer.Topmost => L.T("toujours au premier plan"),
                WidgetLayer.Normal => L.T("position normale"),
                _ => L.T("sur le bureau"),
            };
            var size = definition.Kind == WidgetKind.Backdrop
                ? string.Create(CultureInfo.CurrentCulture, $"{definition.Width:0} × {definition.Height:0} px")
                : string.Create(CultureInfo.CurrentCulture, $"{definition.Scale * 100:0} %");
            List<string> parts = definition.Kind == WidgetKind.Taskbar ? [kind, size] : [kind, layer, size];
            if (definition.IsLocked)
            {
                parts.Add(L.T("verrouillé"));
            }

            if (definition.ClickThrough)
            {
                parts.Add(L.T("clics traversants"));
            }

            return string.Join(" · ", parts);
        }
    }

    public bool IsVisible
    {
        get => Widget.Definition.IsVisible;
        set => _manager.Update(Widget.Id, d => d with { IsVisible = value });
    }

    /// <summary>La ligne est en train d'être déplacée à la souris.</summary>
    public bool IsDragged
    {
        get => _isDragged;
        set => SetProperty(ref _isDragged, value);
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
            var label = item.Kind switch
            {
                WidgetItemKind.Clock => L.T("Heure et date"),
                WidgetItemKind.Text => L.T("« {0} »", item.Label ?? L.T("Texte")),
                _ => WidgetKinds.LabelFor(item),
            };
            var captured = item;
            Items.Add(new ItemChip(label, new RelayCommand(() => _manager.RemoveItem(Widget.Id, captured))));
        }
    }
}

/// <summary>Capteur (ou horloge) d'un widget, avec un bouton pour le retirer.</summary>
public sealed record ItemChip(string Label, ICommand RemoveCommand);
