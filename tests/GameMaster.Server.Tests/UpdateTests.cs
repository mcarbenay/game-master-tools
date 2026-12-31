using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using GameMaster.Server.Updates;
using Xunit;

namespace GameMaster.Server.Tests;

public sealed class UpdateTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Theory]
    [InlineData("v1.2.3", true)]
    [InlineData("1.2.3", true)]
    [InlineData("v1.2", false)]
    [InlineData("v1.2.3.4", false)]
    [InlineData("../1.2.3", false)]
    [InlineData(null, false)]
    public void Only_three_numbers_make_a_version(string? text, bool expected) =>
        Assert.Equal(expected, Release.TryParseVersion(text, out _));

    [Fact]
    public void Reads_the_answer_of_github()
    {
        Release? release = Parse("""{"name":"game-master-tools-pi64.tar.gz","size":42,"digest":"sha256:abcd","browser_download_url":"https://example.org/a"}""");
        Assert.Equal(new Release(new Version(1, 2, 3), new Uri("https://example.org/a"), "abcd", 42), release);
    }

    [Fact]
    public void Ignores_an_archive_that_cannot_be_checked() =>
        Assert.Null(Parse("""{"name":"game-master-tools-pi64.tar.gz","size":42,"digest":null,"browser_download_url":"https://example.org/a"}"""));

    [Fact]
    public async Task Prepares_a_version_for_the_launcher()
    {
        string archive = CreateArchive();
        string sha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(archive)));
        await new Installation(_folder.Path).PrepareAsync(Describe(sha256), archive, CancellationToken.None);

        Assert.Equal("1.2.3", File.ReadAllText(Path.Combine(_folder.Path, "a-essayer")));
        Assert.True(File.Exists(Path.Combine(_folder.Path, "versions", "1.2.3", "game-master-tools")));
    }

    [Fact]
    public async Task Refuses_a_damaged_archive()
    {
        string archive = CreateArchive();
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            new Installation(_folder.Path).PrepareAsync(Describe("00"), archive, CancellationToken.None));

        Assert.False(File.Exists(Path.Combine(_folder.Path, "a-essayer")));
        Assert.False(Directory.Exists(Path.Combine(_folder.Path, "versions")));
    }

    private static Release Describe(string sha256) => new(new Version(1, 2, 3), new Uri("https://example.org/a"), sha256, 1);

    private static Release? Parse(string asset)
    {
        using JsonDocument answer = JsonDocument.Parse($$"""{"tag_name":"v1.2.3","assets":[{{asset}}]}""");
        return Release.Parse(answer.RootElement);
    }

    private string CreateArchive()
    {
        string application = Path.Combine(_folder.Path, "source", "game-master-tools", "application");
        Directory.CreateDirectory(application);
        File.WriteAllText(Path.Combine(application, "game-master-tools"), "programme");
        string archive = Path.Combine(_folder.Path, "archive.tar.gz");
        using GZipStream content = new(File.Create(archive), CompressionLevel.Fastest);
        TarFile.CreateFromDirectory(Path.Combine(_folder.Path, "source"), content, includeBaseDirectory: false);
        return archive;
    }
}
