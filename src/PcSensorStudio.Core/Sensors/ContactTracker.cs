namespace PcSensorStudio.Core.Sensors;

/// <summary>
/// Suit le contact avec HWiNFO, pour signaler une coupure sur les widgets qui affichent un de ses capteurs (avec la version
/// gratuite, l'option « Shared Memory Support » se décoche toute seule au bout de 12 heures).
/// </summary>
public sealed class ContactTracker
{
    private bool _hadContact;

    /// <summary>HWiNFO ne fournit pas de données (hors première tentative de connexion).</summary>
    public bool IsLost { get; private set; }

    /// <summary>Début de la coupure. Vide : pas de coupure, ou aucun contact depuis le lancement de l'application.</summary>
    public DateTime? LostSince { get; private set; }

    /// <summary>Prend en compte l'état de HWiNFO. L'heure de la coupure reste la même si l'état change pendant la coupure.</summary>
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
