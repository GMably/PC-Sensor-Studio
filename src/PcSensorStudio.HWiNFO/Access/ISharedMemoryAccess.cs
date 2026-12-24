namespace PcSensorStudio.HWiNFO.Access;

/// <summary>Résultat d'une tentative d'ouverture de la mémoire partagée.</summary>
internal enum OpenResult
{
    Opened,
    NotFound,
    AccessDenied,
    Failed,
}

/// <summary>
/// Accès bas niveau à la mémoire partagée de HWiNFO. Séparé de la logique de connexion pour pouvoir
/// tester celle-ci sans HWiNFO.
/// </summary>
internal interface ISharedMemoryAccess : IDisposable
{
    bool IsOpen { get; }

    /// <summary>Taille de la zone accessible en lecture, en octets.</summary>
    long Capacity { get; }

    /// <summary>Message technique de la dernière erreur d'ouverture, s'il y en a une.</summary>
    string? LastError { get; }

    OpenResult TryOpen();

    /// <summary>
    /// Prend le verrou d'écriture de HWiNFO, au plus pendant <paramref name="timeout"/>.
    /// Retourne un objet à libérer ; si le verrou n'a pas pu être pris, la lecture se fait quand même.
    /// </summary>
    IDisposable AcquireLock(TimeSpan timeout);

    /// <summary>Copie <paramref name="count"/> octets à partir de <paramref name="offset"/> dans <paramref name="destination"/>.</summary>
    void Read(long offset, byte[] destination, int count);

    void Close();
}
