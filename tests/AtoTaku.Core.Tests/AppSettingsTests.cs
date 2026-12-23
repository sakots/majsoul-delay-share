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
}
