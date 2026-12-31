using System.Text.Json;

namespace GameMaster.Server.Updates;

/// <summary>A version published on GitHub, with what is needed to download and check it.</summary>
public sealed record Release(Version Version, Uri Archive, string Sha256, long Size)
{
    public const string ArchiveName = "game-master-tools-pi64.tar.gz";
    private const string DigestPrefix = "sha256:";

    /// <summary>Reads the answer of GitHub, or returns null when the release has no usable archive.</summary>
    public static Release? Parse(JsonElement release)
    {
        if (!TryParseVersion(release.GetProperty("tag_name").GetString(), out Version? version))
            return null;

        foreach (JsonElement asset in release.GetProperty("assets").EnumerateArray())
        {
            if (asset.GetProperty("name").GetString() != ArchiveName)
                continue;
            string? digest = asset.TryGetProperty("digest", out JsonElement value) ? value.GetString() : null;
            if (digest?.StartsWith(DigestPrefix, StringComparison.Ordinal) != true)
                return null;
            return new Release(
                version,
                new Uri(asset.GetProperty("browser_download_url").GetString()!),
                digest[DigestPrefix.Length..],
                asset.GetProperty("size").GetInt64());
        }
        return null;
    }

    /// <summary>Three numbers, with or without the "v" of the tags. It also becomes a folder name.</summary>
    public static bool TryParseVersion(string? text, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Version? version) =>
        Version.TryParse(text?.TrimStart('v'), out version) && version is { Build: >= 0, Revision: < 0 };
}
