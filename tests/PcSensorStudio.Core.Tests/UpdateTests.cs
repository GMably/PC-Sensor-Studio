using System.Net;
using System.Security.Cryptography;
using PcSensorStudio.Core.Updates;

namespace PcSensorStudio.Core.Tests;

public sealed class UpdateTests : IDisposable
{
    private static readonly byte[] Setup = [.. Enumerable.Range(0, 300_000).Select(i => (byte)(i % 251))];
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "pcss-maj-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Theory]
    [InlineData("v1.2.0", "1.1.0.0", true)]
    [InlineData("v1.10.0", "1.9.0.0", true)]
    [InlineData("v1.1.0", "1.1.0.0", false)]
    [InlineData("v1.1.0", "1.2.0.0", false)]
    public void Seule_une_version_plus_recente_est_proposee(string tag, string current, bool expected) =>
        Assert.Equal(expected, ReleaseInfo.Parse(Json(tag)).IsNewerThan(Version.Parse(current)));

    [Fact]
    public void Une_reponse_douteuse_est_refusee()
    {
        Assert.Throws<InvalidDataException>(() => ReleaseInfo.Parse("<html>"));
        Assert.Throws<InvalidDataException>(() => ReleaseInfo.Parse("{}"));
        Assert.Throws<InvalidDataException>(() => ReleaseInfo.Parse(Json("essai")));
        Assert.Throws<InvalidDataException>(() => ReleaseInfo.Parse(Json(digest: "null")));
        Assert.Throws<InvalidDataException>(() => ReleaseInfo.Parse(Json(name: "autre.zip")));
        Assert.Throws<InvalidDataException>(() => ReleaseInfo.Parse(Json(host: "https://example.com/")));
        Assert.Throws<InvalidDataException>(() => ReleaseInfo.Parse(Json(host: ReleaseInfo.ProjectUrl + "../../autre/")));
    }

    [Fact]
    public async Task L_installateur_publie_est_telecharge_et_verifie()
    {
        var client = Client(Setup);
        var release = await client.GetLatestAsync();

        var path = await client.DownloadAsync(release, _folder);

        Assert.Equal(Setup, await File.ReadAllBytesAsync(path));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(-10, false)]
    [InlineData(10, false)]
    public async Task Un_installateur_modifie_ou_incomplet_est_supprime(int extra, bool altered)
    {
        var received = new byte[Setup.Length + extra];
        Setup.AsSpan(0, Math.Min(Setup.Length, received.Length)).CopyTo(received);
        if (altered)
        {
            received[1000] ^= 1;
        }

        await Assert.ThrowsAsync<InvalidDataException>(() => Client(received).DownloadAsync(ReleaseInfo.Parse(Json()), _folder));

        Assert.Empty(Directory.GetFiles(_folder));
    }

    private static UpdateClient Client(byte[] setup) => new(new HttpClient(new FakeGitHub(setup)));

    private static string Json(string tag = "v1.2.0", string name = "PC-Sensor-Studio-Setup-1.2.0.exe", string? digest = null, string host = ReleaseInfo.ProjectUrl) => $$"""
        {
          "tag_name": "{{tag}}",
          "html_url": "{{ReleaseInfo.ProjectUrl}}releases/tag/{{tag}}",
          "assets": [{
            "name": "{{name}}",
            "size": {{Setup.Length}},
            "digest": {{digest ?? $"\"sha256:{Convert.ToHexStringLower(SHA256.HashData(Setup))}\""}},
            "browser_download_url": "{{host}}releases/download/{{tag}}/{{name}}"
          }]
        }
        """;

    private sealed class FakeGitHub(byte[] setup) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = request.RequestUri!.Host == "api.github.com" ? new StringContent(Json()) : new ByteArrayContent(setup),
            });
    }
}
