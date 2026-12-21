namespace PcSensorStudio.Core.Configuration;

/// <summary>Police ajoutée par l'utilisateur.</summary>
/// <param name="Name">Nom de la police.</param>
/// <param name="Folder">
/// Sous-dossier des fichiers copiés (identifiant sans tirets). Vide : police installée dans Windows.
/// </param>
public sealed record AddedFont(string Name, string? Folder)
{
    /// <summary>Vrai si le nom est utilisable et si le dossier est bien un identifiant (jamais un chemin libre).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsValid => !string.IsNullOrWhiteSpace(Name) && (Folder is null || Guid.TryParseExact(Folder, "N", out _));
}
