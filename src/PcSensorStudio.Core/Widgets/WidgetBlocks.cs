namespace PcSensorStudio.Core.Widgets;

/// <summary>
/// Déplacement des widgets sur le plan des écrans : un fond et tout ce qui est posé dessus forment un bloc.
/// </summary>
public static class WidgetBlocks
{
    /// <summary>
    /// Bloc auquel appartient un widget : le plus grand fond sous son centre, et tous les widgets dont le centre est sur ce fond.
    /// Sans fond, le widget est seul.
    /// </summary>
    /// <param name="index">Widget choisi.</param>
    /// <param name="widgets">Tous les widgets affichés.</param>
    /// <returns>Places des widgets du bloc dans la liste.</returns>
    public static IReadOnlyList<int> Around(int index, IReadOnlyList<(PixelRect Frame, bool IsBackdrop)> widgets)
    {
        ArgumentNullException.ThrowIfNull(widgets);

        var root = -1;
        for (var i = 0; i < widgets.Count; i++)
        {
            if (IsOn(index, i) && (root < 0 || Area(i) > Area(root)))
            {
                root = i;
            }
        }

        return root < 0 ? [index] : Enumerable.Range(0, widgets.Count).Where(i => IsOn(i, root)).ToList();

        long Area(int i) => (long)widgets[i].Frame.Width * widgets[i].Frame.Height;

        bool IsOn(int widget, int backdrop)
        {
            if (widget == backdrop)
            {
                return widgets[backdrop].IsBackdrop;
            }

            var (frame, area) = (widgets[widget].Frame, widgets[backdrop].Frame);
            var (x, y) = ((frame.Left + frame.Right) / 2, (frame.Top + frame.Bottom) / 2);
            return widgets[backdrop].IsBackdrop
                && (!widgets[widget].IsBackdrop || Area(widget) < Area(backdrop))
                && x >= area.Left && x < area.Right && y >= area.Top && y < area.Bottom;
        }
    }

    /// <summary>Plus petit cadre contenant tous ces cadres.</summary>
    public static PixelRect Bounds(IReadOnlyCollection<PixelRect> frames) =>
        new(frames.Min(f => f.Left), frames.Min(f => f.Top), frames.Max(f => f.Right), frames.Max(f => f.Bottom));

    /// <summary>Écran qui montre la plus grande partie d'un cadre ; le plus proche s'il est hors de tous les écrans.</summary>
    public static int ScreenOf(PixelRect frame, IReadOnlyList<PixelRect> screens)
    {
        ArgumentNullException.ThrowIfNull(screens);
        return Enumerable.Range(0, screens.Count)
            .OrderByDescending(i => Overlap(frame.Left, frame.Right, screens[i].Left, screens[i].Right) * Overlap(frame.Top, frame.Bottom, screens[i].Top, screens[i].Bottom))
            .ThenBy(i => Gap(frame.Left, frame.Right, screens[i].Left, screens[i].Right) + Gap(frame.Top, frame.Bottom, screens[i].Top, screens[i].Bottom))
            .First();

        static long Overlap(int start, int end, int from, int to) => Math.Max(0, Math.Min(end, to) - Math.Max(start, from));

        static long Gap(int start, int end, int from, int to) => Math.Max(0, Math.Max(from - end, start - to));
    }

    /// <summary>Coin d'un cadre ramené dans une zone. Trop grand pour elle, il est aligné en haut à gauche.</summary>
    public static (int Left, int Top) KeepInside(int left, int top, int width, int height, PixelRect area) => (
        Math.Max(area.Left, Math.Min(left, area.Right - width)),
        Math.Max(area.Top, Math.Min(top, area.Bottom - height)));

    /// <summary>Coin d'un cadre posé dans une zone : 0 à gauche ou en haut, 0,5 au milieu, 1 à droite ou en bas.</summary>
    public static (int Left, int Top) Place(PixelRect frame, PixelRect area, double horizontal, double vertical) => KeepInside(
        area.Left + (int)Math.Round((area.Width - frame.Width) * horizontal),
        area.Top + (int)Math.Round((area.Height - frame.Height) * vertical),
        frame.Width,
        frame.Height,
        area);

    /// <summary>Coin d'un cadre passé sur un autre écran, à la même distance des bords gauche et haut.</summary>
    /// <param name="frame">Cadre à déplacer.</param>
    /// <param name="from">Écran de départ.</param>
    /// <param name="to">Écran d'arrivée.</param>
    /// <param name="ratio">Échelle d'affichage du nouvel écran, par rapport à celle de l'ancien.</param>
    public static (int Left, int Top) Carry(PixelRect frame, PixelRect from, PixelRect to, double ratio) => KeepInside(
        to.Left + (int)Math.Round((frame.Left - from.Left) * ratio),
        to.Top + (int)Math.Round((frame.Top - from.Top) * ratio),
        (int)Math.Round(frame.Width * ratio),
        (int)Math.Round(frame.Height * ratio),
        to);
}
