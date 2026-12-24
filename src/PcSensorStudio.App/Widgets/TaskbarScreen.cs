using PcSensorStudio.App.Windowing;

namespace PcSensorStudio.App.Widgets;

/// <summary>Écran proposé pour un widget de la barre des tâches (numéros de <see cref="Core.Widgets.WidgetDefinition.TaskbarScreen"/>).</summary>
public sealed record TaskbarScreen(int Number, string Title)
{
    /// <summary>
    /// L'écran principal, les autres, puis tous. Le deuxième est toujours proposé, et l'écran déjà choisi aussi : ils peuvent
    /// être débranchés en ce moment.
    /// </summary>
    public static IReadOnlyList<TaskbarScreen> Choices(int current) =>
    [
        new(1, L.T("Écran {0} · principal", 1)),
        .. Enumerable.Range(2, Math.Max(2, Math.Max(current, NativeMethods.Taskbars().Count)) - 1).Select(n => new TaskbarScreen(n, L.T("Écran {0}", n))),
        new(0, L.T("Tous les écrans")),
    ];

    /// <summary>Nom lu par les lecteurs d'écran.</summary>
    public override string ToString() => Title;
}
