namespace PcSensorStudio.Core.Widgets;

/// <summary>
/// Aimantation pendant un déplacement : un bord s'aligne sur les bords proches, un centre sur les centres proches.
/// Sert aux éléments d'un panneau comme aux panneaux entre eux.
/// </summary>
public static class Snapping
{
    /// <summary>Ajuste la position d'un objet sur un axe.</summary>
    /// <param name="start">Position voulue du premier bord (gauche ou haut).</param>
    /// <param name="size">Taille de l'objet sur cet axe.</param>
    /// <param name="edges">Bords des autres objets.</param>
    /// <param name="centers">Centres des autres objets.</param>
    /// <param name="threshold">Distance maximale d'aimantation.</param>
    /// <returns>Position ajustée, et la ligne d'alignement trouvée (null : position inchangée).</returns>
    public static (double Start, double? Line) Snap(
        double start, double size, IEnumerable<double> edges, IEnumerable<double> centers, double threshold)
    {
        ArgumentNullException.ThrowIfNull(edges);
        ArgumentNullException.ThrowIfNull(centers);

        var best = threshold;
        var result = (Start: start, Line: (double?)null);
        foreach (var edge in edges)
        {
            Try(edge, edge);
            Try(edge - size, edge);
        }

        foreach (var center in centers)
        {
            Try(center - (size / 2), center);
        }

        return result;

        void Try(double candidate, double line)
        {
            var distance = Math.Abs(candidate - start);
            if (distance < best || (distance == best && result.Line is null))
            {
                best = distance;
                result = (candidate, line);
            }
        }
    }

    /// <summary>
    /// Aligne un widget en déplacement sur les bords et les centres des autres widgets, et sur les bords des écrans.
    /// </summary>
    /// <param name="frame">Place voulue, en pixels de l'écran. Sa taille ne change pas.</param>
    /// <param name="others">Autres widgets affichés.</param>
    /// <param name="screens">Écrans.</param>
    /// <param name="threshold">Distance maximale d'aimantation.</param>
    public static PixelRect SnapFrame(PixelRect frame, IReadOnlyList<PixelRect> others, IReadOnlyList<PixelRect> screens, double threshold)
    {
        ArgumentNullException.ThrowIfNull(others);
        ArgumentNullException.ThrowIfNull(screens);

        var targets = others.Concat(screens).ToList();
        var left = Align(frame.Left, frame.Width, targets.SelectMany(t => new double[] { t.Left, t.Right }), others.Select(t => (t.Left + t.Right) / 2.0));
        var top = Align(frame.Top, frame.Height, targets.SelectMany(t => new double[] { t.Top, t.Bottom }), others.Select(t => (t.Top + t.Bottom) / 2.0));
        return new PixelRect(left, top, left + frame.Width, top + frame.Height);

        int Align(int start, int size, IEnumerable<double> edges, IEnumerable<double> centers) =>
            (int)Math.Round(Snap(start, size, edges, centers, threshold).Start);
    }

    /// <summary>Ajuste un seul bord (agrandissement à la souris).</summary>
    public static (double Edge, double? Line) SnapEdge(double edge, IEnumerable<double> edges, double threshold) =>
        Snap(edge, 0, edges, [], threshold);
}
