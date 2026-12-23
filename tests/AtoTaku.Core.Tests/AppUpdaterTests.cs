using System.Text;
using AtoTaku.Core.Updates;

namespace AtoTaku.Core.Tests;

public sealed class AppUpdaterTests : IDisposable
{
    private const string ZipName = "AtoTaku-v0.4.0-win-x64.zip";
    private const string ZipUrl = "https://github.com/sakots/majsoul-delay-share/releases/download/v0.4.0/" + ZipName;
    private const string ChecksumsUrl = "https://github.com/sakots/majsoul-delay-share/releases/download/v0.4.0/checksums.sha256";

    private static readonly string ReleaseJson = $$"""
        {
          "tag_name": "v0.4.0",
          "body": "- 新しい機能を追加",
          "assets": [
            { "name": "checksums.sha256", "browser_download_url": "{{ChecksumsUrl}}" },
            { "name": "{{ZipName}}", "browser_download_url": "{{ZipUrl}}" }
          ]
        }
        """;

    private readonly string _appDir = Directory.CreateTempSubdirectory("atotaku-app-").FullName;

    private string StagingDir => Path.Combine(_appDir, "update");

    public void Dispose() => Directory.Delete(_appDir, recursive: true);

    [Fact]
    public void ParseRelease_FindsZipChecksumsAndNotes()
    {
        var release = AppUpdater.ParseRelease(ReleaseJson);

        Assert.Equal(new Version(0, 4, 0), release.Version);
        Assert.Equal("v0.4.0", release.Tag);
        Assert.Equal(ZipName, release.ZipName);
        Assert.Equal(new Uri(ZipUrl), release.ZipUrl);
        Assert.Equal(new Uri(ChecksumsUrl), release.ChecksumsUrl);
        Assert.Equal("- 新しい機能を追加", release.Notes);
    }

    [Fact]
    public void ParseRelease_FailsWithoutZip()
    {
        var json = ReleaseJson.Replace(ZipName, "source.tar.gz");

        Assert.Throws<ShareException>(() => AppUpdater.ParseRelease(json));
    }

    [Fact]
    public void ParseRelease_FailsWithUnreadableTag()
    {
        var json = ReleaseJson.Replace("\"tag_name\": \"v0.4.0\"", "\"tag_name\": \"latest\"");

        Assert.Throws<ShareException>(() => AppUpdater.ParseRelease(json));
    }

    [Theory]
    [InlineData(0, 3, 0, true)]
    [InlineData(0, 4, 0, false)]
    [InlineData(1, 0, 0, false)]
    public async Task Check_ReturnsReleaseOnlyWhenNewer(int major, int minor, int build, bool expectNewer)
    {
        // アセンブリの版は Revision まで持つ（0.3.0.0）。Revision の違いで新しいと判断しないこと。
        var current = new Version(major, minor, build, 0);

        var release = await CreateUpdater([]).CheckAsync(current, CancellationToken.None);

        Assert.Equal(expectNewer, release is not null);
    }

    [Fact]
    public async Task Check_ReportsNetworkFailure()
    {
        var updater = new AppUpdater(new HttpClient(new TestDownloads.StubHandler(_ => throw new HttpRequestException("offline"))));

        var ex = await Assert.ThrowsAsync<ShareException>(() => updater.CheckAsync(new Version(0, 3, 0), CancellationToken.None));

        Assert.Contains("接続", ex.Message);
    }

    [Fact]
    public async Task Download_ExtractsVerifiedZipToStaging()
    {
        var zip = TestDownloads.CreateZip(("AtoTaku.App.exe", "new exe"), ("AtoTaku.Core.dll", "new core"));
        Directory.CreateDirectory(StagingDir);
        File.WriteAllText(Path.Combine(StagingDir, "leftover.dll"), "previous attempt");

        await CreateUpdater(zip).DownloadAsync(AppUpdater.ParseRelease(ReleaseJson), StagingDir, CancellationToken.None);

        Assert.Equal(
            ["AtoTaku.App.exe", "AtoTaku.Core.dll"],
            Directory.GetFiles(StagingDir).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Download_ExtractsNothingWhenChecksumMismatches()
    {
        var zip = TestDownloads.CreateZip(("AtoTaku.App.exe", "tampered"));

        var ex = await Assert.ThrowsAsync<ShareException>(() =>
            CreateUpdater(zip, new string('0', 64)).DownloadAsync(AppUpdater.ParseRelease(ReleaseJson), StagingDir, CancellationToken.None));

        Assert.Contains("チェックサム", ex.Message);
        Assert.False(Directory.Exists(StagingDir));
    }

    [Fact]
    public void Apply_ReplacesAppFilesAndKeepsSettingsAndTools()
    {
        WriteApp("AtoTaku.App.exe", "old exe");
        WriteApp("AtoTaku.Core.dll", "old core");
        WriteApp("settings.json", "{\"DelaySeconds\": 400}");
        WriteApp(Path.Combine("tools", "mediamtx", "mediamtx.exe"), "mediamtx");
        WriteStaged("AtoTaku.App.exe", "new exe");
        WriteStaged("AtoTaku.Core.dll", "new core");
        WriteStaged(Path.Combine("runtimes", "added.dll"), "added");

        AppUpdater.Apply(StagingDir, _appDir);

        Assert.Equal("new exe", ReadApp("AtoTaku.App.exe"));
        Assert.Equal("new core", ReadApp("AtoTaku.Core.dll"));
        Assert.Equal("added", ReadApp(Path.Combine("runtimes", "added.dll")));
        Assert.Equal("{\"DelaySeconds\": 400}", ReadApp("settings.json"));
        Assert.Equal("mediamtx", ReadApp(Path.Combine("tools", "mediamtx", "mediamtx.exe")));
        Assert.Equal("old exe", ReadApp("AtoTaku.App.exe.old"));
        Assert.False(Directory.Exists(StagingDir));
    }

    [Fact]
    public void Apply_RestoresReplacedFilesWhenAFileCannotBeReplaced()
    {
        WriteApp("a.dll", "old a");
        WriteApp("c.dll", "old c");
        WriteStaged("a.dll", "new a");
        WriteStaged("b.dll", "new b");
        WriteStaged("c.dll", "new c");
        Directory.CreateDirectory(Path.Combine(_appDir, "b.dll")); // ファイルを置けない

        var ex = Assert.Throws<ShareException>(() => AppUpdater.Apply(StagingDir, _appDir));

        Assert.Contains("更新を適用できませんでした", ex.Message);
        Assert.Equal("old a", ReadApp("a.dll"));
        Assert.Equal("old c", ReadApp("c.dll"));
        Assert.False(File.Exists(Path.Combine(_appDir, "a.dll.old")));
    }

    [Fact]
    public void DeleteOldFiles_RemovesOnlyOldFiles()
    {
        WriteApp("AtoTaku.App.exe", "exe");
        WriteApp("AtoTaku.App.exe.old", "old exe");
        WriteApp(Path.Combine("runtimes", "x.dll.old"), "old x");

        AppUpdater.DeleteOldFiles(_appDir);

        Assert.True(File.Exists(Path.Combine(_appDir, "AtoTaku.App.exe")));
        Assert.Empty(Directory.GetFiles(_appDir, "*.old", SearchOption.AllDirectories));
    }

    private void WriteApp(string relative, string content) => Write(Path.Combine(_appDir, relative), content);

    private void WriteStaged(string relative, string content) => Write(Path.Combine(StagingDir, relative), content);

    private string ReadApp(string relative) => File.ReadAllText(Path.Combine(_appDir, relative));

    private static void Write(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    private static AppUpdater CreateUpdater(byte[] zip, string? checksum = null) =>
        new(new HttpClient(new TestDownloads.StubHandler(request => request.RequestUri!.ToString() switch
        {
            AppUpdater.LatestReleaseUrl => Encoding.UTF8.GetBytes(ReleaseJson),
            ZipUrl => zip,
            ChecksumsUrl => Encoding.UTF8.GetBytes($"{checksum ?? TestDownloads.Sha256(zip)}  {ZipName}\n"),
            var url => throw new InvalidOperationException(url),
        })));
}
