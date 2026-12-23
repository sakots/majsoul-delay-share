namespace AtoTaku.Core.Tests;

public sealed class AppSettingsTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("atotaku-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void LoadOrCreate_WritesDefaultsWhenFileIsMissing()
    {
        var path = Path.Combine(_dir, "settings.json");

        var settings = AppSettings.LoadOrCreate(path);

        Assert.True(File.Exists(path));
        Assert.Equal(300, settings.DelaySeconds);
        Assert.Equal(300, AppSettings.LoadOrCreate(path).DelaySeconds);
    }

    [Fact]
    public void LoadOrCreate_ReadsExistingValues()
    {
        var path = Path.Combine(_dir, "settings.json");
        File.WriteAllText(path, """{ "DelaySeconds": 360, "ObsWebSocketPassword": "secret" }""");

        var settings = AppSettings.LoadOrCreate(path);

        Assert.Equal(360, settings.DelaySeconds);
        Assert.Equal("secret", settings.ObsWebSocketPassword);
        Assert.Equal("atotaku", settings.StreamKey);
    }

    [Theory]
    [InlineData(299, false)]
    [InlineData(300, true)]
    public void Validate_RejectsDelayShorterThan300Seconds(int delaySeconds, bool valid)
    {
        var settings = new AppSettings { DelaySeconds = delaySeconds };

        Assert.Equal(valid, settings.Validate() is null);
    }

    [Theory]
    [InlineData("")]
    [InlineData("a/b")]
    public void Validate_RejectsStreamKeyUnusableInUrl(string key)
    {
        Assert.NotNull(new AppSettings { StreamKey = key }.Validate());
    }

    [Fact]
    public void ObsWebSocketUri_CombinesHostAndPort()
    {
        var settings = new AppSettings { ObsWebSocketHost = "192.168.1.10", ObsWebSocketPort = 4460 };

        Assert.Equal(new Uri("ws://192.168.1.10:4460"), settings.ObsWebSocketUri);
    }

    [Theory]
    [InlineData("")]
    [InlineData("bad host")]
    public void Validate_RejectsInvalidObsHost(string host)
    {
        Assert.Contains("ホスト", new AppSettings { ObsWebSocketHost = host }.Validate());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(65536)]
    public void Validate_RejectsPortOutOfRange(int port)
    {
        Assert.Contains("RTMPのポート", new AppSettings { RtmpPort = port }.Validate());
        Assert.Contains("OBSのWebSocketのポート", new AppSettings { ObsWebSocketPort = port }.Validate());
    }

    [Theory]
    [InlineData(8090)]
    [InlineData(8000)]
    [InlineData(8001)]
    public void Validate_RejectsDuplicatedLocalPorts(int rtspPort)
    {
        Assert.Contains("重複", new AppSettings { RtspPort = rtspPort }.Validate());
    }

    [Fact]
    public void Save_WritesValuesReadBackByLoadOrCreate()
    {
        var path = Path.Combine(_dir, "settings.json");

        new AppSettings { DelaySeconds = 360, ObsWebSocketHost = "localhost", VlcPath = @"D:\VLC\vlc.exe" }.Save(path);
        var loaded = AppSettings.LoadOrCreate(path);

        Assert.Equal(360, loaded.DelaySeconds);
        Assert.Equal("localhost", loaded.ObsWebSocketHost);
        Assert.Equal(@"D:\VLC\vlc.exe", loaded.VlcPath);
    }
}
