namespace PcSensorStudio.Core.Widgets;

/// <summary>Rectangle en pixels de l'écran (bords gauche et haut inclus, droit et bas exclus).</summary>
public readonly record struct PixelRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;

    public int Height => Bottom - Top;
}

/// <summary>
/// Choix d'un emplacement pour un nouveau widget, sans recouvrir ceux déjà affichés.
/// </summary>
public static class WidgetPlacement
{
    /// <summary>Espace laissé entre deux widgets.</summary>
    public const int Gap = 16;

    /// <summary>Marge sous le haut de l'écran.</summary>
    public const int TopMargin = 48;

    /// <summary>
    /// Premier emplacement libre dans la zone de travail : colonne centrale de haut en bas, puis colonnes voisines
    /// (gauche, droite, de plus en plus loin). Si tout est occupé, en haut au centre.
    /// </summary>
    public static (int Left, int Top) FindFreeSpot(PixelRect work, int width, int height, IReadOnlyCollection<PixelRect> occupied)
    {
        ArgumentNullException.ThrowIfNull(occupied);

        var center = work.Left + ((work.Width - width) / 2);
        var columns = new List<int> { center };
        for (var step = 1; step <= 4; step++)
        {
            columns.Add(center - (step * (width + Gap)));
            columns.Add(center + (step * (width + Gap)));
        }

        foreach (var left in columns.Where(x => x >= work.Left && x + width <= work.Right))
        {
            for (var top = work.Top + TopMargin; top + height <= work.Bottom; top += 8)
            {
                if (occupied.All(o => !Overlaps(left, top, width, height, o)))
                {
                    return (left, top);
                }
            }
        }

        return (Math.Max(work.Left, center), work.Top + TopMargin);
    }

    private static bool Overlaps(int left, int top, int width, int height, PixelRect other) =>
        left < other.Right + Gap && other.Left < left + width + Gap && top < other.Bottom + Gap && other.Top < top + height + Gap;
}
