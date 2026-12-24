using System.Text.Json;

namespace PcSensorStudio.Core.Updates;

/// <summary>Version publiée sur GitHub, avec son installateur.</summary>
/// <param name="Version">Numéro de version (étiquette « v1.2.0 »).</param>
/// <param name="PageUrl">Page des nouveautés.</param>
/// <param name="SetupUrl">Adresse de l'installateur.</param>
/// <param name="SetupSize">Taille de l'installateur, en octets.</param>
/// <param name="SetupSha256">Empreinte de l'installateur calculée par GitHub.</param>
public sealed record ReleaseInfo(Version Version, Uri PageUrl, Uri SetupUrl, long SetupSize, string SetupSha256)
{
    /// <summary>Page du projet : rien n'est accepté d'une autre adresse.</summary>
    public const string ProjectUrl = "https://github.com/GMably/PC-Sensor-Studio/";

    private const string DigestPrefix = "sha256:";
    private const long MaxSetupSize = 500L * 1024 * 1024;

    /// <summary>Lit la réponse de GitHub.</summary>
    /// <exception cref="InvalidDataException">Réponse incomplète ou inattendue.</exception>
    public static ReleaseInfo Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            var tag = root.GetProperty("tag_name").GetString() ?? string.Empty;
            if (!Version.TryParse(tag.TrimStart('v'), out var version))
            {
                throw new InvalidDataException($"Étiquette de version illisible : {tag}");
            }

            var setup = root.GetProperty("assets").EnumerateArray().FirstOrDefault(a =>
                a.GetProperty("name").GetString() is { } name
                && name.StartsWith("PC-Sensor-Studio-Setup-", StringComparison.Ordinal)
                && name.EndsWith(".exe", StringComparison.Ordinal));
            if (setup.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException($"La version {version} n'a pas d'installateur.");
            }

            var digest = setup.GetProperty("digest").GetString() ?? string.Empty;
            var size = setup.GetProperty("size").GetInt64();
            if (!digest.StartsWith(DigestPrefix, StringComparison.Ordinal) || digest.Length != DigestPrefix.Length + 64 || size is <= 0 or > MaxSetupSize)
            {
                throw new InvalidDataException($"Installateur {version} sans empreinte ou de taille inattendue.");
            }

            return new ReleaseInfo(
                Normalize(version),
                ProjectAddress(root.GetProperty("html_url").GetString()),
                ProjectAddress(setup.GetProperty("browser_download_url").GetString()),
                size,
                digest[DigestPrefix.Length..]);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw new InvalidDataException("Réponse de GitHub inattendue.", ex);
        }
    }

    /// <summary>Cette version est plus récente que celle donnée.</summary>
    public bool IsNewerThan(Version current) => Version > Normalize(current);

    /// <summary>Trois nombres, comme dans Directory.Build.props : « 1.2 » et « 1.2.0.0 » désignent la version 1.2.0.</summary>
    public static Version Normalize(Version version)
    {
        ArgumentNullException.ThrowIfNull(version);
        return new Version(version.Major, version.Minor, Math.Max(version.Build, 0));
    }

    private static Uri ProjectAddress(string? address) =>
        Uri.TryCreate(address, UriKind.Absolute, out var uri) && uri.AbsoluteUri.StartsWith(ProjectUrl, StringComparison.OrdinalIgnoreCase)
            ? uri
            : throw new InvalidDataException($"Adresse inattendue : {address}");
}
