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

/// <summary>Place d'un widget dans une barre des tâches de Windows.</summary>
public static class TaskbarPlacement
{
    /// <summary>Espace laissé entre deux widgets, et avec la zone de l'horloge.</summary>
    public const int Gap = 4;

    /// <summary>
    /// Centré en hauteur dans la barre. Sans place choisie : à gauche de la zone de l'horloge, puis des autres widgets.
    /// </summary>
    /// <param name="bars">Barres des tâches (une par écran), la principale en premier.</param>
    /// <param name="index">Numéro de la barre où placer le widget.</param>
    /// <param name="clockLeft">
    /// Bord gauche de la zone de l'horloge, sur la barre principale. Windows ne donne pas celui des autres barres : la même
    /// largeur y est réservée.
    /// </param>
    /// <param name="wanted">
    /// Coin choisi par l'utilisateur, sur n'importe quelle barre : la distance au bord droit est gardée d'une barre à l'autre.
    /// Ignoré si l'écran correspondant est débranché.
    /// </param>
    /// <param name="width">Largeur du widget.</param>
    /// <param name="height">Hauteur du widget.</param>
    /// <param name="others">Autres widgets affichés.</param>
    /// <returns>Coin supérieur gauche du widget.</returns>
    public static (int Left, int Top) Find(
        IReadOnlyList<PixelRect> bars, int index, int clockLeft, (int Left, int Top)? wanted, int width, int height, IReadOnlyCollection<PixelRect> others)
    {
        ArgumentNullException.ThrowIfNull(bars);
        ArgumentNullException.ThrowIfNull(others);

        var bar = bars[index];
        var left = bar.Right - (bars[0].Right - clockLeft) - Gap - width;
        if (wanted is { } corner && BarAt(bars, corner, width) is { } chosen)
        {
            left = bar.Right - (bars[chosen].Right - corner.Left);
        }
        else
        {
            // De droite à gauche : chaque widget rencontré pousse la place un peu plus loin.
            foreach (var other in others.Where(o => o.Top < bar.Bottom && o.Bottom > bar.Top).OrderByDescending(o => o.Right))
            {
                if (other.Left < left + width && other.Right > left)
                {
                    left = other.Left - Gap - width;
                }
            }
        }

        return (Math.Max(bar.Left, Math.Min(left, bar.Right - width)), bar.Top + ((bar.Height - height) / 2));
    }

    /// <summary>Numéro de la barre où se trouve un widget (son milieu). Vide : aucune, son écran est débranché.</summary>
    public static int? BarAt(IReadOnlyList<PixelRect> bars, (int Left, int Top) corner, int width)
    {
        ArgumentNullException.ThrowIfNull(bars);
        var center = corner.Left + (width / 2);
        return Enumerable.Range(0, bars.Count)
            .Where(i => center >= bars[i].Left && center < bars[i].Right)
            .OrderBy(i => Math.Abs(bars[i].Top - corner.Top))
            .Select(i => (int?)i)
            .FirstOrDefault();
    }
}

/// <summary>Ce qu'il faut faire d'un widget après un changement d'écrans (branchement, résolution, disposition).</summary>
public enum ScreenAction
{
    /// <summary>Rien : le widget est déjà au bon endroit.</summary>
    Keep,

    /// <summary>L'écran de sa position enregistrée est de nouveau disponible : le widget y retourne.</summary>
    ReturnToSaved,

    /// <summary>
    /// Sa position enregistrée n'est sur aucun écran : il est affiché provisoirement sur l'écran principal,
    /// sans perdre sa position enregistrée.
    /// </summary>
    ShowOnPrimary,
}

/// <summary>Suivi des widgets quand des écrans sont débranchés, rebranchés ou réorganisés.</summary>
public static class ScreenTracking
{
    /// <summary>Partie du widget (en pixels, depuis son coin supérieur gauche) qui doit être sur un écran.</summary>
    public const int VisibleCorner = 40;

    /// <summary>Indique si le coin supérieur gauche d'un widget posé en (left, top) est sur l'un des écrans.</summary>
    public static bool IsOnScreen(int left, int top, IReadOnlyCollection<PixelRect> monitors)
    {
        ArgumentNullException.ThrowIfNull(monitors);
        return monitors.Any(m =>
            left < m.Right && left + VisibleCorner > m.Left && top < m.Bottom && top + VisibleCorner > m.Top);
    }

    /// <summary>
    /// Décide du sort d'un widget après un changement d'écrans.
    /// </summary>
    /// <param name="savedLeft">Position enregistrée (null : widget encore jamais placé).</param>
    /// <param name="savedTop">Position enregistrée.</param>
    /// <param name="current">Position actuelle de la fenêtre (Windows a pu la déplacer).</param>
    /// <param name="isProvisional">Le widget est déjà affiché provisoirement sur l'écran principal.</param>
    /// <param name="monitors">Écrans branchés (rectangles complets, en pixels).</param>
    public static ScreenAction Decide(int? savedLeft, int? savedTop, PixelRect current, bool isProvisional, IReadOnlyCollection<PixelRect> monitors)
    {
        ArgumentNullException.ThrowIfNull(monitors);
        if (monitors.Count == 0)
        {
            // Aucun écran connu (veille, changement en cours) : on ne touche à rien.
            return ScreenAction.Keep;
        }

        if (savedLeft is { } left && savedTop is { } top)
        {
            if (IsOnScreen(left, top, monitors))
            {
                return current.Left == left && current.Top == top ? ScreenAction.Keep : ScreenAction.ReturnToSaved;
            }

            return isProvisional && IsOnScreen(current.Left, current.Top, monitors) ? ScreenAction.Keep : ScreenAction.ShowOnPrimary;
        }

        return IsOnScreen(current.Left, current.Top, monitors) ? ScreenAction.Keep : ScreenAction.ShowOnPrimary;
    }
}
