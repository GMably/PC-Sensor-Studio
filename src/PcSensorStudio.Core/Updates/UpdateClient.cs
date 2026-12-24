namespace PcSensorStudio.Core.Updates;

/// <summary>Consulte la dernière version publiée sur GitHub et télécharge son installateur.</summary>
public sealed class UpdateClient(HttpClient http)
{
    private const string LatestUrl = "https://api.github.com/repos/GMably/PC-Sensor-Studio/releases/latest";

    /// <summary>Dernière version publiée.</summary>
    public async Task<ReleaseInfo> GetLatestAsync()
    {
        using var silence = new CancellationTokenSource(VerifiedDownload.Patience);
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
        var path = Path.Combine(folder, $"PC-Sensor-Studio-Setup-{release.Version}.exe");
        await VerifiedDownload.SaveAsync(http, release.SetupUrl, release.SetupSize, release.SetupSha256, path, progress).ConfigureAwait(false);
        return path;
    }
}
