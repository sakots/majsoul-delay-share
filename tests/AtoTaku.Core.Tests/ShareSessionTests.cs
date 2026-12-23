namespace AtoTaku.Core.Tests;

public sealed class ShareSessionTests
{
    private readonly List<string> _calls = [];
    private readonly FakeTime _time = new();
    private readonly FakeObs _obs;
    private readonly FakeMedia _media;
    private readonly FakePlayer _player;

    public ShareSessionTests()
    {
        _obs = new FakeObs(_calls);
        _media = new FakeMedia(_calls);
        _player = new FakePlayer(_calls);
    }

    private ShareSession CreateSession(AppSettings? settings = null) =>
        new(settings ?? new AppSettings(), _obs, _media, _player, _time);

    private async Task<ShareSession> StartedSession()
    {
        var session = CreateSession();
        await session.StartAsync(CancellationToken.None);
        _obs.Status = new ObsStreamStatus(Active: true, Reconnecting: false);
        return session;
    }

    private async Task<ShareStatus> TickAfter(ShareSession session, int seconds)
    {
        _time.Advance(TimeSpan.FromSeconds(seconds));
        return await session.TickAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Start_RejectsDelayShorterThan300Seconds()
    {
        var session = CreateSession(new AppSettings { DelaySeconds = 299 });

        await session.StartAsync(CancellationToken.None);

        Assert.Equal(ShareStatusKind.Error, session.Status.Kind);
        Assert.Contains("300秒", session.Status.Message);
        Assert.DoesNotContain("StartStream", _calls);
    }

    [Fact]
    public async Task Start_ConfiguresDelayAndTargetBeforeStreaming()
    {
        var session = CreateSession();

        await session.StartAsync(CancellationToken.None);

        Assert.Equal(SharePhase.Running, session.Phase);
        Assert.Equal(ShareStatusKind.Preparing, session.Status.Kind);
        Assert.Equal(
            ["MediaStart", "Connect", "ConfigureDelay:300", "SetStreamTarget:rtmp://127.0.0.1:1935/live/atotaku", "PlayerStart", "StartStream"],
            _calls.Where(c => c != "GetStreamStatus" && c != "GetDelaySettings"));
    }

    [Fact]
    public async Task Start_FailsWhenObsDoesNotApplyDelay()
    {
        _obs.DelayReadback = new ObsDelaySettings(Enabled: false, Seconds: 300, PreserveCutoff: true);
        var session = CreateSession();

        await session.StartAsync(CancellationToken.None);

        Assert.Equal(ShareStatusKind.Error, session.Status.Kind);
        Assert.Contains("遅延", session.Status.Message);
        Assert.DoesNotContain("StartStream", _calls);
    }

    [Fact]
    public async Task Start_FailsWhenObsIsAlreadyStreaming()
    {
        _obs.Status = new ObsStreamStatus(Active: true, Reconnecting: false);
        var session = CreateSession();

        await session.StartAsync(CancellationToken.None);

        Assert.Equal(ShareStatusKind.Error, session.Status.Kind);
        Assert.Contains("既に配信中", session.Status.Message);
        Assert.DoesNotContain("StartStream", _calls);
    }

    [Fact]
    public async Task Start_ShowsErrorAndCleansUpWhenObsIsUnreachable()
    {
        _obs.ConnectError = new ShareException("OBSに接続できません。");
        var session = CreateSession();

        await session.StartAsync(CancellationToken.None);

        Assert.Equal(ShareStatusKind.Error, session.Status.Kind);
        Assert.Equal("OBSに接続できません。", session.Status.Message);
        Assert.Contains("MediaStop", _calls);
        Assert.False(session.IsPlaybackInProgress);
    }

    [Fact]
    public async Task Tick_DoesNotPlayOrShareOkUntilStreamArrives()
    {
        var session = await StartedSession();

        var status = await TickAfter(session, 400);

        Assert.Equal(ShareStatusKind.Preparing, status.Kind);
        Assert.Empty(_player.Played);
    }

    [Fact]
    public async Task Tick_PlaysDelayedStreamAndReportsShareOkOncePlaying()
    {
        var session = await StartedSession();
        _media.Ready = true;

        var first = await TickAfter(session, 300);
        _player.State = PlayerState.Playing;
        var second = await TickAfter(session, 1);

        Assert.Equal(ShareStatusKind.Preparing, first.Kind);
        Assert.Equal([new Uri("rtsp://127.0.0.1:8554/live/atotaku")], _player.Played);
        Assert.Equal(ShareStatusKind.ShareOk, second.Kind);
    }

    [Fact]
    public async Task Tick_ThrottlesPlayCommands()
    {
        var session = await StartedSession();
        _media.Ready = true;

        await TickAfter(session, 300);
        await TickAfter(session, 1);
        await TickAfter(session, 5);

        Assert.Equal(2, _player.Played.Count);
    }

    [Fact]
    public async Task Tick_ReportsInterruptionAndResumes()
    {
        var session = await StartedSession();
        _media.Ready = true;
        _player.State = PlayerState.Playing;
        await TickAfter(session, 300);

        _media.Ready = false;
        _player.State = PlayerState.Stopped;
        var interrupted = await TickAfter(session, 1);
        _media.Ready = true;
        await TickAfter(session, 5);
        _player.State = PlayerState.Playing;
        var resumed = await TickAfter(session, 1);

        Assert.Equal(ShareStatusKind.Interrupted, interrupted.Kind);
        Assert.Single(_player.Played);
        Assert.Equal(ShareStatusKind.ShareOk, resumed.Kind);
    }

    [Fact]
    public async Task Tick_RestartsClosedPlayerAndMediaServer()
    {
        var session = await StartedSession();
        _player.IsRunning = false;
        _media.IsRunning = false;

        await TickAfter(session, 1);

        Assert.Equal(2, _calls.Count(c => c == "PlayerStart"));
        Assert.Equal(2, _calls.Count(c => c == "MediaStart"));
    }

    [Fact]
    public async Task Stop_DrainsDelayedStreamUntilPlaybackEnds()
    {
        var session = await StartedSession();
        _media.Ready = true;
        _player.State = PlayerState.Playing;
        await TickAfter(session, 300);

        await session.StopAsync(CancellationToken.None);
        var draining = await TickAfter(session, 200);
        _obs.Status = new ObsStreamStatus(Active: false, Reconnecting: false);
        var stillPlaying = await TickAfter(session, 100);
        _media.Ready = false;
        _player.State = PlayerState.Stopped;
        var finished = await TickAfter(session, 1);

        Assert.Contains("StopStream", _calls);
        Assert.DoesNotContain("PlayerClose", _calls);
        Assert.Equal(ShareStatusKind.Draining, draining.Kind);
        Assert.Equal(ShareStatusKind.Draining, stillPlaying.Kind);
        Assert.Equal(ShareStatusKind.Finished, finished.Kind);
        Assert.False(session.IsPlaybackInProgress);
    }

    [Fact]
    public async Task Abort_DiscardsRemainingBufferWhileDraining()
    {
        var session = await StartedSession();
        await session.StopAsync(CancellationToken.None);

        await session.AbortAsync(CancellationToken.None);

        Assert.Equal(["StopStream", "ForceStopStream", "PlayerClose", "MediaStop"], _calls.SkipWhile(c => c != "StopStream"));
        Assert.Equal(SharePhase.Aborted, session.Phase);
        Assert.Equal(ShareStatusKind.Finished, session.Status.Kind);
        Assert.Contains("残りを再生せずに", session.Status.Message);
        Assert.False(session.IsPlaybackInProgress);
    }

    [Fact]
    public async Task Abort_WorksWhileSharing()
    {
        var session = await StartedSession();

        await session.AbortAsync(CancellationToken.None);

        Assert.Contains("ForceStopStream", _calls);
        Assert.Equal(SharePhase.Aborted, session.Phase);
    }

    [Fact]
    public async Task Abort_KeepsSharingWhenObsCannotBeStopped()
    {
        var session = await StartedSession();
        _obs.ForceStopError = new ShareException("OBSの操作に失敗しました。");

        await Assert.ThrowsAsync<ShareException>(() => session.AbortAsync(CancellationToken.None));

        Assert.Equal(SharePhase.Running, session.Phase);
        Assert.DoesNotContain("PlayerClose", _calls);
        Assert.DoesNotContain("MediaStop", _calls);
    }

    [Fact]
    public async Task Abort_IgnoredWhenNotSharing()
    {
        var session = CreateSession();

        await session.AbortAsync(CancellationToken.None);

        Assert.Empty(_calls);
        Assert.Equal(SharePhase.Idle, session.Phase);
    }

    private sealed class FakeTime : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }

    private sealed class FakeObs(List<string> calls) : IObsClient
    {
        private int _configuredDelay;

        public ObsStreamStatus Status { get; set; } = new(Active: false, Reconnecting: false);

        public ObsDelaySettings? DelayReadback { get; set; }

        public Exception? ConnectError { get; set; }

        public Exception? ForceStopError { get; set; }

        public Task ConnectAsync(CancellationToken ct)
        {
            calls.Add("Connect");
            return ConnectError is null ? Task.CompletedTask : Task.FromException(ConnectError);
        }

        public Task<ObsStreamStatus> GetStreamStatusAsync(CancellationToken ct)
        {
            calls.Add("GetStreamStatus");
            return Task.FromResult(Status);
        }

        public Task ConfigureDelayAsync(int delaySeconds, CancellationToken ct)
        {
            calls.Add($"ConfigureDelay:{delaySeconds}");
            _configuredDelay = delaySeconds;
            return Task.CompletedTask;
        }

        public Task<ObsDelaySettings> GetDelaySettingsAsync(CancellationToken ct)
        {
            calls.Add("GetDelaySettings");
            return Task.FromResult(DelayReadback ?? new ObsDelaySettings(Enabled: true, _configuredDelay, PreserveCutoff: true));
        }

        public Task SetStreamTargetAsync(string server, string key, CancellationToken ct)
        {
            calls.Add($"SetStreamTarget:{server}/{key}");
            return Task.CompletedTask;
        }

        public Task StartStreamAsync(CancellationToken ct)
        {
            calls.Add("StartStream");
            return Task.CompletedTask;
        }

        public Task StopStreamAsync(CancellationToken ct)
        {
            calls.Add("StopStream");
            return Task.CompletedTask;
        }

        public Task ForceStopStreamAsync(CancellationToken ct)
        {
            calls.Add("ForceStopStream");
            return ForceStopError is null ? Task.CompletedTask : Task.FromException(ForceStopError);
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class FakeMedia(List<string> calls) : IMediaServer
    {
        public bool IsRunning { get; set; }

        public bool Ready { get; set; }

        public Task StartAsync(CancellationToken ct)
        {
            calls.Add("MediaStart");
            IsRunning = true;
            return Task.CompletedTask;
        }

        public Task<bool> IsStreamReadyAsync(CancellationToken ct) => Task.FromResult(Ready);

        public void Stop()
        {
            calls.Add("MediaStop");
            IsRunning = false;
        }
    }

    private sealed class FakePlayer(List<string> calls) : IPlayer
    {
        public bool IsRunning { get; set; }

        public PlayerState State { get; set; } = PlayerState.Stopped;

        public List<Uri> Played { get; } = [];

        public Task StartAsync(CancellationToken ct)
        {
            calls.Add("PlayerStart");
            IsRunning = true;
            return Task.CompletedTask;
        }

        public Task PlayAsync(Uri uri, CancellationToken ct)
        {
            Played.Add(uri);
            return Task.CompletedTask;
        }

        public Task<PlayerState> GetStateAsync(CancellationToken ct) => Task.FromResult(State);

        public void Close()
        {
            calls.Add("PlayerClose");
            IsRunning = false;
        }
    }
}
