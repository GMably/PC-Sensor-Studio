using System.Collections.ObjectModel;

namespace PcSensorStudio.App.Services;

/// <summary>
/// Polices affichées dans une liste de choix. Seules les lignes qui changent sont touchées : recréer toute la liste pendant
/// un clic, ou en retirant la police choisie, ferait perdre la sélection.
/// </summary>
/// <param name="read">Donne les polices à proposer, le choix par défaut en premier.</param>
public sealed class FontList(Func<IReadOnlyList<FontOption>> read)
{
    private IReadOnlyList<FontOption> _wanted = read();
    private ObservableCollection<FontOption>? _shown;

    /// <summary>Lignes de la liste.</summary>
    public ObservableCollection<FontOption> Shown => _shown ??= [.. _wanted];

    /// <summary>Ligne d'une police enregistrée ; le choix par défaut si elle n'est pas dans la liste.</summary>
    public FontOption Find(string? name) =>
        _wanted.FirstOrDefault(f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)) ?? _wanted[0];

    /// <summary>Met la liste à jour.</summary>
    /// <param name="select">Signale la police choisie : appelé quand elle est dans la liste, avant le retrait des anciennes lignes.</param>
    public void Refresh(Action select)
    {
        _wanted = read();
        for (var i = 0; i < _wanted.Count; i++)
        {
            if (!Shown.Contains(_wanted[i]))
            {
                Shown.Insert(Math.Min(i, Shown.Count), _wanted[i]);
            }
        }

        select();

        for (var i = Shown.Count - 1; i >= 0; i--)
        {
            if (!_wanted.Contains(Shown[i]))
            {
                Shown.RemoveAt(i);
            }
        }

        for (var i = 0; i < _wanted.Count; i++)
        {
            if (Shown.IndexOf(_wanted[i]) is var index && index != i)
            {
                Shown.Move(index, i);
            }
        }
    }
}
