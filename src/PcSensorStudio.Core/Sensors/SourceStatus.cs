namespace PcSensorStudio.Core.Sensors;

/// <summary>
/// État de la lecture des capteurs.
/// </summary>
public enum SourceState
{
    /// <summary>Première lecture pas encore terminée.</summary>
    Starting,

    /// <summary>Les données sont lues et actualisées normalement.</summary>
    Connected,

    /// <summary>HWiNFO répond, mais ses données ne sont plus actualisées.</summary>
    Stale,

    /// <summary>HWiNFO n'est pas lancé.</summary>
    SourceNotRunning,

    /// <summary>HWiNFO est lancé, mais ne partage pas ses données.</summary>
    SharingDisabled,

    /// <summary>Les données partagées par HWiNFO ont un format non pris en charge.</summary>
    Incompatible,

    /// <summary>Lecture impossible. Une nouvelle tentative suit.</summary>
    Error,
}

/// <summary>
/// État de la source accompagné d'un message lisible par l'utilisateur.
/// </summary>
/// <param name="State">État.</param>
/// <param name="Message">Message court, en français.</param>
/// <param name="Detail">Précision facultative (conseil, détail technique).</param>
public sealed record SourceStatus(SourceState State, string Message, string? Detail = null)
{
    public static SourceStatus Initial => new(SourceState.Starting, L.T("Lecture des capteurs…"));

    /// <summary>Vrai si les données de la source sont actuellement fiables.</summary>
    public bool IsLive => State == SourceState.Connected;
}
