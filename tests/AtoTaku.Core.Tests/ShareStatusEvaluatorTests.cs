namespace AtoTaku.Core.Tests;

public sealed class ShareStatusEvaluatorTests
{
    private static ShareSnapshot Running(
        bool streamReady = false,
        PlayerState player = PlayerState.Stopped,
        bool hasPlayed = false,
        int elapsedSeconds = 0,
        ObsStreamStatus? obs = null) =>
        new(SharePhase.Running, obs ?? new ObsStreamStatus(Active: true, Reconnecting: false),
            streamReady, player, hasPlayed, TimeSpan.FromSeconds(elapsedSeconds), DelaySeconds: 300, ErrorMessage: null);

    [Fact]
    public void NotShareOk_WhenDelayElapsedButPlayerIsNotPlaying()
    {
        var status = ShareStatusEvaluator.Evaluate(Running(streamReady: true, elapsedSeconds: 400));

        Assert.Equal(ShareStatusKind.Preparing, status.Kind);
    }

    [Fact]
    public void ShareOk_WhenStreamReadyAndPlayerPlaying()
    {
        var status = ShareStatusEvaluator.Evaluate(Running(streamReady: true, player: PlayerState.Playing, hasPlayed: true));

        Assert.Equal(ShareStatusKind.ShareOk, status.Kind);
        Assert.Equal("共有OK", status.Title);
    }

    [Fact]
    public void Preparing_ShowsRemainingSeconds()
    {
        var status = ShareStatusEvaluator.Evaluate(Running(elapsedSeconds: 120));

        Assert.Equal(ShareStatusKind.Preparing, status.Kind);
        Assert.Contains("180秒", status.Message);
    }

    [Fact]
    public void Preparing_ShowsWaitingAfterDelayElapsed()
    {
        var status = ShareStatusEvaluator.Evaluate(Running(elapsedSeconds: 300));

        Assert.Equal(ShareStatusKind.Preparing, status.Kind);
        Assert.Contains("到着を待っています", status.Message);
    }

    [Fact]
    public void Interrupted_ShowsObsReconnecting()
    {
        var status = ShareStatusEvaluator.Evaluate(
            Running(hasPlayed: true, obs: new ObsStreamStatus(Active: true, Reconnecting: true)));

        Assert.Equal(ShareStatusKind.Interrupted, status.Kind);
        Assert.Contains("OBSが再接続中", status.Message);
    }

    [Fact]
    public void Interrupted_ShowsObsStopped()
    {
        var status = ShareStatusEvaluator.Evaluate(
            Running(hasPlayed: true, obs: new ObsStreamStatus(Active: false, Reconnecting: false)));

        Assert.Contains("OBSの配信が止まっています", status.Message);
    }

    [Fact]
    public void Interrupted_ShowsStreamMissing()
    {
        var status = ShareStatusEvaluator.Evaluate(Running(hasPlayed: true, player: PlayerState.Playing));

        Assert.Contains("届いていません", status.Message);
    }

    [Fact]
    public void Interrupted_ShowsPlayerNotPlaying()
    {
        var status = ShareStatusEvaluator.Evaluate(Running(streamReady: true, hasPlayed: true));

        Assert.Equal(ShareStatusKind.Interrupted, status.Kind);
        Assert.Contains("VLCが再生していません", status.Message);
    }

    [Fact]
    public void Draining_WhileStoppingAndPlaying()
    {
        var snapshot = Running(streamReady: true, player: PlayerState.Playing, hasPlayed: true) with { Phase = SharePhase.Stopping };

        var status = ShareStatusEvaluator.Evaluate(snapshot);

        Assert.Equal(ShareStatusKind.Draining, status.Kind);
        Assert.Equal("終局後の再生中", status.Title);
        Assert.Contains("共有を続けて", status.Message);
    }

    [Theory]
    [InlineData(SharePhase.Idle, ShareStatusKind.Stopped, "停止中")]
    [InlineData(SharePhase.Starting, ShareStatusKind.Preparing, "準備中")]
    [InlineData(SharePhase.Finished, ShareStatusKind.Finished, "共有終了")]
    public void PhaseWithoutPlayback(SharePhase phase, ShareStatusKind kind, string title)
    {
        var status = ShareStatusEvaluator.Evaluate(Running() with { Phase = phase });

        Assert.Equal(kind, status.Kind);
        Assert.Equal(title, status.Title);
    }

    [Fact]
    public void Aborted_ShowsFinishedWithoutRemainingPlayback()
    {
        var status = ShareStatusEvaluator.Evaluate(Running() with { Phase = SharePhase.Aborted });

        Assert.Equal(ShareStatusKind.Finished, status.Kind);
        Assert.Equal("共有終了", status.Title);
        Assert.Contains("残りを再生せずに", status.Message);
    }

    [Fact]
    public void Error_ShowsMessage()
    {
        var status = ShareStatusEvaluator.Evaluate(Running() with { Phase = SharePhase.Error, ErrorMessage = "OBSに接続できません。" });

        Assert.Equal(ShareStatusKind.Error, status.Kind);
        Assert.Equal("エラー", status.Title);
        Assert.Equal("OBSに接続できません。", status.Message);
    }
}
