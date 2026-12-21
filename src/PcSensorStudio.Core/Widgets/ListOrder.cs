namespace PcSensorStudio.Core.Widgets;

/// <summary>Réorganisation d'une liste à la souris.</summary>
public static class ListOrder
{
    /// <summary>
    /// Nouvelle place de la ligne déplacée : elle passe une voisine quand le curseur en dépasse le milieu. Les lignes peuvent
    /// avoir des hauteurs différentes sans que deux voisines s'échangent en boucle.
    /// </summary>
    /// <param name="rows">Position et hauteur de chaque ligne, dans l'ordre affiché.</param>
    /// <param name="current">Place actuelle de la ligne déplacée.</param>
    /// <param name="y">Hauteur du curseur, dans le même repère que les lignes.</param>
    public static int Target(IReadOnlyList<(double Top, double Height)> rows, int current, double y)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var target = current;
        while (target + 1 < rows.Count && y > Middle(rows[target + 1]))
        {
            target++;
        }

        while (target > 0 && y < Middle(rows[target - 1]))
        {
            target--;
        }

        return target;

        static double Middle((double Top, double Height) row) => row.Top + (row.Height / 2);
    }
}
