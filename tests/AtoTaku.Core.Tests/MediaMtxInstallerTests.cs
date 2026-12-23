using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using AtoTaku.Core.MediaMtx;

namespace AtoTaku.Core.Tests;

public sealed class MediaMtxInstallerTests : IDisposable
{
    private const string ZipName = "mediamtx_v1.23.0_windows_amd64.zip";
    private const string ZipUrl = "https://github.com/bluenviron/mediamtx/releases/download/v1.23.0/" + ZipName;
    private const string ChecksumsUrl = "https://github.com/bluenviron/mediamtx/releases/download/v1.23.0/checksums.sha256";

    private static readonly string ReleaseJson = $$"""
        {
          "tag_name": "v1.23.0",
          "assets": [
            { "name": "checksums.sha256", "browser_download_url": "{{ChecksumsUrl}}" },
            { "name": "mediamtx_v1.23.0_linux_amd64.tar.gz", "browser_download_url": "https://example.invalid/linux.tar.gz" },
            { "name": "{{ZipName}}", "browser_download_url": "{{ZipUrl}}" }
          ]
        }
        """;

    private readonly string _dir = Directory.CreateTempSubdirectory("atotaku-mtx-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void ParseRelease_FindsWindowsZipAndChecksums()
    {
        var release = MediaMtxInstaller.ParseRelease(ReleaseJson);

        Assert.Equal("v1.23.0", release.Tag);
        Assert.Equal(ZipName, release.ZipName);
        Assert.Equal(new Uri(ZipUrl), release.ZipUrl);
        Assert.Equal(new Uri(ChecksumsUrl), release.ChecksumsUrl);
    }

    [Fact]
    public void ParseRelease_FailsWithoutWindowsZip()
    {
        var json = ReleaseJson.Replace(ZipName, "mediamtx_v1.23.0_darwin_arm64.tar.gz");

        Assert.Throws<ShareException>(() => MediaMtxInstaller.ParseRelease(json));
    }

    [Fact]
    public void FindChecksum_ReadsLineForFile()
    {
        var checksums = $"aaaa *mediamtx_v1.23.0_linux_amd64.tar.gz\nBBBB *{ZipName}\n";

        Assert.Equal("bbbb", MediaMtxInstaller.FindChecksum(checksums, ZipName));
        Assert.Throws<ShareException>(() => MediaMtxInstaller.FindChecksum(checksums, "other.zip"));
    }

    [Fact]
    public async Task Install_PlacesExecutableAndLicense()
    {
        var zip = CreateZip(("mediamtx.exe", "new exe"), ("mediamtx.yml", "yml"), ("LICENSE", "MIT"));
        File.WriteAllText(Path.Combine(_dir, "mediamtx.exe"), "old exe");

        var tag = await CreateInstaller(zip, Sha256(zip)).InstallAsync(_dir, CancellationToken.None);

        Assert.Equal("v1.23.0", tag);
        Assert.Equal("new exe", File.ReadAllText(Path.Combine(_dir, "mediamtx.exe")));
        Assert.Equal("MIT", File.ReadAllText(Path.Combine(_dir, "LICENSE")));
        Assert.False(File.Exists(Path.Combine(_dir, "mediamtx.yml")));
    }

    [Fact]
    public async Task Install_KeepsExistingExecutableWhenChecksumMismatches()
    {
        var zip = CreateZip(("mediamtx.exe", "tampered"));
        File.WriteAllText(Path.Combine(_dir, "mediamtx.exe"), "old exe");

        var ex = await Assert.ThrowsAsync<ShareException>(
            () => CreateInstaller(zip, new string('0', 64)).InstallAsync(_dir, CancellationToken.None));

        Assert.Contains("チェックサム", ex.Message);
        Assert.Equal("old exe", File.ReadAllText(Path.Combine(_dir, "mediamtx.exe")));
    }

    [Fact]
    public async Task Install_KeepsExistingExecutableWhenZipHasNoExecutable()
    {
        var zip = CreateZip(("LICENSE", "MIT"));
        File.WriteAllText(Path.Combine(_dir, "mediamtx.exe"), "old exe");

        await Assert.ThrowsAsync<ShareException>(() => CreateInstaller(zip, Sha256(zip)).InstallAsync(_dir, CancellationToken.None));

        Assert.Equal("old exe", File.ReadAllText(Path.Combine(_dir, "mediamtx.exe")));
        Assert.False(File.Exists(Path.Combine(_dir, "LICENSE")));
    }

    [Fact]
    public async Task Install_ReportsNetworkFailure()
    {
        var installer = new MediaMtxInstaller(new HttpClient(new StubHandler(_ => throw new HttpRequestException("offline"))));

        var ex = await Assert.ThrowsAsync<ShareException>(() => installer.InstallAsync(_dir, CancellationToken.None));

        Assert.Contains("接続", ex.Message);
    }

    private static MediaMtxInstaller CreateInstaller(byte[] zip, string checksum) =>
        new(new HttpClient(new StubHandler(request => request.RequestUri!.ToString() switch
        {
            MediaMtxInstaller.LatestReleaseUrl => Encoding.UTF8.GetBytes(ReleaseJson),
            ZipUrl => zip,
            ChecksumsUrl => Encoding.UTF8.GetBytes($"{checksum} *{ZipName}\n"),
            var url => throw new InvalidOperationException(url),
        })));

    private static string Sha256(byte[] data) => Convert.ToHexStringLower(SHA256.HashData(data));

    private static byte[] CreateZip(params (string Name, string Content)[] entries)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
        {
            foreach (var (name, content) in entries)
            {
                using var writer = new StreamWriter(archive.CreateEntry(name).Open());
                writer.Write(content);
            }
        }

        return stream.ToArray();
    }

    private sealed class StubHandler(Func<HttpRequestMessage, byte[]> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(respond(request)) });
    }
}
