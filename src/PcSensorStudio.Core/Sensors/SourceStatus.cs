namespace PcSensorStudio.Core.Sensors;

/// <summary>
/// État de la connexion à la source de capteurs.
/// </summary>
public enum SourceState
{
    /// <summary>Première tentative de connexion pas encore effectuée.</summary>
    Starting,

    /// <summary>Les données sont lues et actualisées normalement.</summary>
    Connected,

    /// <summary>La source répond mais ses données ne sont plus actualisées.</summary>
    Stale,

    /// <summary>Le logiciel source (HWiNFO) n'est pas lancé.</summary>
    SourceNotRunning,

    /// <summary>Le logiciel source est lancé mais ne partage pas ses données.</summary>
    SharingDisabled,

    /// <summary>Les données partagées ont un format non pris en charge.</summary>
    Incompatible,

    /// <summary>Erreur inattendue (accès refusé, lecture impossible…). Une nouvelle tentative suit.</summary>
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
    public static SourceStatus Initial { get; } = new(SourceState.Starting, "Connexion à HWiNFO…");

    /// <summary>Vrai si les données de la source sont actuellement fiables.</summary>
    public bool IsLive => State == SourceState.Connected;
}
