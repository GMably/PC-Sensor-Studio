namespace PcSensorStudio.Core.Sensors;

/// <summary>
/// Suit la lecture des capteurs, pour signaler une coupure sur les widgets qui en affichent un.
/// </summary>
public sealed class ContactTracker
{
    private bool _hadContact;

    /// <summary>Les capteurs ne sont plus lus (hors première lecture).</summary>
    public bool IsLost { get; private set; }

    /// <summary>Début de la coupure. Vide : pas de coupure, ou aucune lecture réussie depuis le lancement de l'application.</summary>
    public DateTime? LostSince { get; private set; }

    /// <summary>Prend en compte l'état de la lecture. L'heure de la coupure reste la même si l'état change pendant la coupure.</summary>
    public void Update(SourceState state, DateTime now)
    {
        IsLost = state is not (SourceState.Connected or SourceState.Starting);
        if (state == SourceState.Connected)
        {
            _hadContact = true;
            LostSince = null;
        }
        else if (IsLost && _hadContact)
        {
            LostSince ??= now;
        }
    }
}
