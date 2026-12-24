using System.Security.Cryptography;

namespace PcSensorStudio.Core.Updates;

/// <summary>Télécharge un fichier dont la taille et l'empreinte sont connues d'avance. Un fichier incomplet ou modifié est supprimé.</summary>
public static class VerifiedDownload
{
    /// <summary>Au-delà de ce silence, la connexion est considérée comme perdue.</summary>
    internal static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    /// <param name="http">Client à utiliser.</param>
    /// <param name="url">Adresse du fichier.</param>
    /// <param name="size">Taille attendue, en octets.</param>
    /// <param name="sha256">Empreinte SHA-256 attendue, en hexadécimal.</param>
    /// <param name="path">Fichier à écrire. Son dossier est créé au besoin.</param>
    /// <param name="progress">Avancement, de 0 à 100.</param>
    /// <exception cref="InvalidDataException">Le fichier reçu n'est pas celui publié.</exception>
    public static async Task SaveAsync(HttpClient http, Uri url, long size, string sha256, string path, IProgress<int>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(http);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        try
        {
            await ReceiveAsync(http, url, size, sha256, path, progress).ConfigureAwait(false);
        }
        catch
        {
            File.Delete(path);
            throw;
        }
    }

    private static async Task ReceiveAsync(HttpClient http, Uri url, long size, string sha256, string path, IProgress<int>? progress)
    {
        using var silence = new CancellationTokenSource(Patience);
        using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, silence.Token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using var source = await response.Content.ReadAsStreamAsync(silence.Token).ConfigureAwait(false);
        using var file = File.Create(path);
        var buffer = new byte[128 * 1024];
        long received = 0;
        var percent = -1;
        int count;
        while ((count = await source.ReadAsync(buffer, silence.Token).ConfigureAwait(false)) > 0)
        {
            silence.CancelAfter(Patience);
            received += count;
            if (received > size)
            {
                break;
            }

            hash.AppendData(buffer, 0, count);
            await file.WriteAsync(buffer.AsMemory(0, count), silence.Token).ConfigureAwait(false);
            if ((int)(received * 100 / size) is var now && now != percent)
            {
                percent = now;
                progress?.Report(now);
            }
        }

        if (received != size || !string.Equals(Convert.ToHexString(hash.GetHashAndReset()), sha256, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("Le fichier reçu n'est pas identique à celui publié sur GitHub.");
        }
    }
}
