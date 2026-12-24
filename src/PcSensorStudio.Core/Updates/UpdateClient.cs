using System.Security.Cryptography;

namespace PcSensorStudio.Core.Updates;

/// <summary>Consulte la dernière version publiée sur GitHub et télécharge son installateur.</summary>
public sealed class UpdateClient(HttpClient http)
{
    private const string LatestUrl = "https://api.github.com/repos/GMably/PC-Sensor-Studio/releases/latest";

    /// <summary>Au-delà de ce silence, la connexion est considérée comme perdue.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    /// <summary>Dernière version publiée.</summary>
    public async Task<ReleaseInfo> GetLatestAsync()
    {
        using var silence = new CancellationTokenSource(Patience);
        using var request = new HttpRequestMessage(HttpMethod.Get, LatestUrl);

        // GitHub refuse les demandes sans nom de programme.
        request.Headers.UserAgent.ParseAdd("PC-Sensor-Studio");
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var response = await http.SendAsync(request, silence.Token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return ReleaseInfo.Parse(await response.Content.ReadAsStringAsync(silence.Token).ConfigureAwait(false));
    }

    /// <summary>
    /// Télécharge l'installateur dans un dossier et vérifie qu'il est identique à celui publié. Un fichier incomplet ou modifié
    /// est supprimé.
    /// </summary>
    /// <returns>Chemin de l'installateur vérifié.</returns>
    /// <exception cref="InvalidDataException">Le fichier reçu n'est pas celui publié.</exception>
    public async Task<string> DownloadAsync(ReleaseInfo release, string folder, IProgress<int>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(release);
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, $"PC-Sensor-Studio-Setup-{release.Version}.exe");
        try
        {
            await ReceiveAsync(release, path, progress).ConfigureAwait(false);
            return path;
        }
        catch
        {
            File.Delete(path);
            throw;
        }
    }

    private async Task ReceiveAsync(ReleaseInfo release, string path, IProgress<int>? progress)
    {
        using var silence = new CancellationTokenSource(Patience);
        using var response = await http.GetAsync(release.SetupUrl, HttpCompletionOption.ResponseHeadersRead, silence.Token).ConfigureAwait(false);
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
            if (received > release.SetupSize)
            {
                break;
            }

            hash.AppendData(buffer, 0, count);
            await file.WriteAsync(buffer.AsMemory(0, count), silence.Token).ConfigureAwait(false);
            if ((int)(received * 100 / release.SetupSize) is var now && now != percent)
            {
                percent = now;
                progress?.Report(now);
            }
        }

        if (received != release.SetupSize
            || !string.Equals(Convert.ToHexString(hash.GetHashAndReset()), release.SetupSha256, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("L'installateur reçu n'est pas identique à celui publié sur GitHub.");
        }
    }
}
