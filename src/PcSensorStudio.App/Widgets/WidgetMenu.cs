using System.Windows;
using System.Windows.Controls;
using PcSensorStudio.App.Presentation;
using PcSensorStudio.Core.Widgets;

namespace PcSensorStudio.App.Widgets;

/// <summary>
/// Menu des options d'un widget : clic droit sur le widget, ou bouton « … » dans la section Widgets.
/// </summary>
public static class WidgetMenu
{
    /// <summary>Action d'ouverture de la fenêtre principale (fournie par l'application).</summary>
    public static Action? OpenMainWindow { get; set; }

    /// <summary>Ouvre l'éditeur d'un widget dans la fenêtre principale (défini par l'application).</summary>
    public static Action<Guid>? EditWidget { get; set; }

    public static ContextMenu Create(WidgetManager manager, Guid id)
    {
        var menu = new ContextMenu();
        if (manager.Find(id) is not { } widget)
        {
            return menu;
        }

        var definition = widget.Definition;
        void Update(Func<WidgetDefinition, WidgetDefinition> change) => manager.Update(id, change);

        menu.Items.Add(Header(definition.Name));
        if (EditWidget is { } edit)
        {
            menu.Items.Add(Item(L.T("Modifier ce widget…"), "\uE790", () => edit(id), toolTip: L.T("Capteurs, couleurs, police, fond, taille")));
        }

        menu.Items.Add(Item(L.T("Mode édition"), "\uE70F", () => manager.IsEditMode = !manager.IsEditMode, manager.IsEditMode));
        menu.Items.Add(Item(L.T("Verrouiller la position"), "\uE72E", () => Update(d => d with { IsLocked = !d.IsLocked }), definition.IsLocked));
        menu.Items.Add(new Separator());

        if (widget.IsInTaskbar)
        {
            menu.Items.Add(Item(L.T("Replacer à côté de l'horloge"), "\uE90E", () => Update(d => d with { Left = null, Top = null }), isEnabled: definition.Left is not null));
            menu.Items.Add(new Separator());
            menu.Items.Add(Header(L.T("Écran")));
            foreach (var screen in TaskbarScreen.Choices(definition.TaskbarScreen))
            {
                menu.Items.Add(Item(screen.Title, "\uE7F4", () => Update(d => d with { TaskbarScreen = screen.Number }), definition.TaskbarScreen == screen.Number));
            }
        }
        else
        {
            menu.Items.Add(Header(L.T("Position par rapport aux fenêtres")));
            menu.Items.Add(Item(L.T("Sur le bureau (sous les fenêtres)"), "\uE7F4", () => Update(d => d with { Layer = WidgetLayer.Desktop }), definition.Layer == WidgetLayer.Desktop));
            if (!widget.IsBackdrop)
            {
                menu.Items.Add(Item(L.T("Normale"), "\uE737", () => Update(d => d with { Layer = WidgetLayer.Normal }), definition.Layer == WidgetLayer.Normal));
            }

            menu.Items.Add(Item(L.T("Toujours au premier plan"), "\uE718", () => Update(d => d with { Layer = WidgetLayer.Topmost }), definition.Layer == WidgetLayer.Topmost));
        }

        menu.Items.Add(new Separator());

        if (definition.Kind != WidgetKind.Volume)
        {
            menu.Items.Add(Item(
                L.T("Laisser passer les clics"),
                "\uE8B0",
                () => Update(d => d with { ClickThrough = !d.ClickThrough }),
                definition.ClickThrough,
                L.T("Les clics traversent le widget. Pour le modifier ensuite : mode édition ou section Widgets.")));
        }

        menu.Items.Add(Item(L.T("Taille d'origine (100 %)"), "\uE9A6", () => Update(d => d with { Scale = 1.0 }), isEnabled: Math.Abs(definition.Scale - 1.0) > 0.001));
        menu.Items.Add(Item(L.T("Dupliquer ce widget"), "\uE8C8", () => manager.Duplicate(id)));
        menu.Items.Add(Item(L.T("Masquer ce widget"), "\uED1A", () => Update(d => d with { IsVisible = false })));
        var delete = Item(L.T("Supprimer ce widget"), "\uE74D", () => Confirm(manager, widget));
        delete.SetResourceReference(FrameworkElement.StyleProperty, "DangerMenuItem");
        menu.Items.Add(delete);

        if (OpenMainWindow is { } open)
        {
            menu.Items.Add(new Separator());
            menu.Items.Add(Item(L.T("Ouvrir PC Sensor Studio"), "\uE80F", open));
        }

        return menu;
    }

    private static async void Confirm(WidgetManager manager, WidgetViewModel widget)
    {
        if (await AppDialog.ConfirmAsync(
            L.T("Supprimer le widget « {0} » ?", widget.Name),
            L.T("Pour le cacher seulement, utilisez plutôt « Masquer ce widget »."),
            L.T("Supprimer"),
            isDanger: true))
        {
            manager.Remove(widget.Id);
        }
    }

    private static MenuItem Header(string text) =>
        new() { Header = text, Style = (Style)Application.Current.FindResource("MenuHeaderItem") };

    private static MenuItem Item(string header, string glyph, Action action, bool isChecked = false, string? toolTip = null, bool isEnabled = true)
    {
        var item = new MenuItem { Header = header, Icon = glyph, IsChecked = isChecked, IsEnabled = isEnabled, ToolTip = toolTip };
        item.Click += (_, _) => action();
        return item;
    }
}
