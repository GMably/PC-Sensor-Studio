namespace PcSensorStudio.Core.Sensors;

/// <summary>
/// Source de capteurs lue périodiquement en arrière-plan.
/// </summary>
/// <remarks>
/// Les événements sont déclenchés sur le fil de lecture, jamais sur celui de l'interface :
/// l'abonné doit lui-même revenir sur le fil de l'interface s'il en a besoin.
/// Une source ne lève jamais d'exception depuis sa boucle de lecture : toute erreur devient un <see cref="SourceStatus"/>.
/// </remarks>
public interface ISensorSource : IDisposable
{
    /// <summary>État actuel de la connexion.</summary>
    SourceStatus Status { get; }

    /// <summary>État de la source facultative qui complète celle-ci. Vide : il n'y en a pas, ou elle est désactivée.</summary>
    SourceStatus? ExtraStatus => null;

    /// <summary>Dernier instantané lu, ou <c>null</c> si aucune lecture n'a encore réussi.</summary>
    SensorSnapshot? LatestSnapshot { get; }

    /// <summary>Intervalle entre deux lectures. Modifiable pendant l'exécution.</summary>
    TimeSpan Interval { get; set; }

    /// <summary>Un nouvel instantané est disponible.</summary>
    event EventHandler<SensorSnapshot>? SnapshotAvailable;

    /// <summary>L'état de la connexion, ou celui de la source facultative, a changé.</summary>
    event EventHandler<SourceStatus>? StatusChanged;

    /// <summary>Démarre la lecture périodique. Sans effet si elle est déjà démarrée.</summary>
    void Start();
}
