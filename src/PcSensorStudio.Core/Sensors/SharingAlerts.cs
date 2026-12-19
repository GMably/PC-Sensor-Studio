namespace PcSensorStudio.Core.Sensors;

/// <summary>Notification à montrer à l'utilisateur après un changement d'état de la source.</summary>
public enum SharingAlert
{
    /// <summary>Rien à signaler.</summary>
    None,

    /// <summary>
    /// HWiNFO est lancé mais ne partage plus ses données (avec la version gratuite, l'option « Shared Memory Support »
    /// se décoche toute seule au bout de 12 heures).
    /// </summary>
    Stopped,

    /// <summary>Les données sont de nouveau disponibles après une coupure signalée.</summary>
    Restored,
}

/// <summary>
/// Décide quand prévenir l'utilisateur d'une coupure du partage de HWiNFO : une seule notification par coupure
/// (même si l'état hésite entre plusieurs erreurs pendant la coupure), puis une notification au retour des données.
/// </summary>
/// <remarks>
/// Une coupure présente dès le lancement de l'application est aussi signalée : après un redémarrage du PC,
/// le délai de 12 heures de la version gratuite de HWiNFO a pu expirer.
/// </remarks>
public sealed class SharingAlertTracker
{
    private bool _alerted;

    /// <summary>Une coupure a été signalée et les données ne sont pas encore revenues.</summary>
    public bool IsAlerted => _alerted;

    /// <summary>Prend en compte le nouvel état et indique la notification à montrer.</summary>
    public SharingAlert Next(SourceState state)
    {
        if (state == SourceState.SharingDisabled && !_alerted)
        {
            _alerted = true;
            return SharingAlert.Stopped;
        }

        if (state == SourceState.Connected && _alerted)
        {
            _alerted = false;
            return SharingAlert.Restored;
        }

        return SharingAlert.None;
    }
}
