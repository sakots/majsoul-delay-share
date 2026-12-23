namespace AtoTaku.Core;

/// <summary>遅延共有の開始・監視・復帰・終了を制御する。</summary>
public sealed class ShareSession(AppSettings settings, IObsClient obs, IMediaServer media, IPlayer player, TimeProvider time)
    : IAsyncDisposable
{
    private static readonly TimeSpan PlayRetryInterval = TimeSpan.FromSeconds(5);

    private DateTimeOffset _streamStartedAt;
    private DateTimeOffset _lastPlayAt = DateTimeOffset.MinValue;
    private bool _hasPlayed;
    private string? _error;

    public SharePhase Phase { get; private set; } = SharePhase.Idle;

    public ShareStatus Status { get; private set; } = ShareStatusEvaluator.Evaluate(
        new ShareSnapshot(SharePhase.Idle, null, false, PlayerState.Unknown, false, default, settings.DelaySeconds, null));

    /// <summary>今アプリを閉じると視聴者が最後まで見られなくなるか。</summary>
    public bool IsPlaybackInProgress => Phase is SharePhase.Running or SharePhase.Stopping;

    public async Task StartAsync(CancellationToken ct)
    {
        if (Phase is SharePhase.Starting or SharePhase.Running or SharePhase.Stopping)
        {
            return;
        }

        if (settings.Validate() is { } invalid)
        {
            Fail(invalid);
            return;
        }

        SetPhase(SharePhase.Starting);
        _hasPlayed = false;
        _lastPlayAt = DateTimeOffset.MinValue;
        try
        {
            await media.StartAsync(ct);
            await obs.ConnectAsync(ct);
            if ((await obs.GetStreamStatusAsync(ct)).Active)
            {
                throw new ShareException("OBSが既に配信中です。遅延が掛かっているか確認できないため、OBSの配信を止めてから「開始」を押してください。");
            }

            await obs.ConfigureDelayAsync(settings.DelaySeconds, ct);
            var delay = await obs.GetDelaySettingsAsync(ct);
            if (!delay.Enabled || delay.Seconds < settings.DelaySeconds)
            {
                throw new ShareException($"OBSの配信遅延を{settings.DelaySeconds}秒に設定できませんでした。OBSの「設定」→「詳細設定」→「配信遅延」を確認してください。");
            }

            await obs.SetStreamTargetAsync(settings.RtmpServerUrl, settings.StreamKey, ct);
            await player.StartAsync(ct);
            await obs.StartStreamAsync(ct);
            _streamStartedAt = time.GetUtcNow();
            SetPhase(SharePhase.Running);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            player.Close();
            media.Stop();
            Fail(ex is ShareException ? ex.Message : $"開始できませんでした: {ex.Message}");
        }
    }

    /// <summary>OBSに遅延バッファを流し切らせ、再生は最後まで続ける。</summary>
    public async Task StopAsync(CancellationToken ct)
    {
        if (Phase != SharePhase.Running)
        {
            return;
        }

        await obs.StopStreamAsync(ct);
        SetPhase(SharePhase.Stopping);
    }

    /// <summary>
    /// 遅延バッファの残りを捨てて今すぐ終える。OBSを止められなければ例外にし、VLC・MediaMTXは閉じずに共有を続ける。
    /// </summary>
    public async Task AbortAsync(CancellationToken ct)
    {
        if (!IsPlaybackInProgress)
        {
            return;
        }

        await obs.ForceStopStreamAsync(ct);
        player.Close();
        media.Stop();
        SetPhase(SharePhase.Aborted);
    }

    public async Task<ShareStatus> TickAsync(CancellationToken ct)
    {
        if (!IsPlaybackInProgress)
        {
            return Status;
        }

        await TryAsync(() => media.IsRunning ? Task.CompletedTask : media.StartAsync(ct));
        await TryAsync(() => player.IsRunning ? Task.CompletedTask : player.StartAsync(ct));
        var obsStatus = await TryAsync(() => obs.GetStreamStatusAsync(ct));
        var ready = await TryAsync(() => media.IsStreamReadyAsync(ct));
        var state = await TryAsync(() => player.GetStateAsync(ct));

        var now = time.GetUtcNow();
        if (ready && state == PlayerState.Playing)
        {
            _hasPlayed = true;
        }
        else if (ready && now - _lastPlayAt >= PlayRetryInterval)
        {
            _lastPlayAt = now;
            await TryAsync(() => player.PlayAsync(settings.PlaybackUri, ct));
        }

        if (Phase == SharePhase.Stopping && obsStatus is not { Active: true } && !ready && state != PlayerState.Playing)
        {
            Phase = SharePhase.Finished;
        }

        Status = ShareStatusEvaluator.Evaluate(Snapshot(Phase, obsStatus, ready, state, now - _streamStartedAt));
        return Status;
    }

    public async ValueTask DisposeAsync()
    {
        if (Phase == SharePhase.Running)
        {
            await TryAsync(() => obs.StopStreamAsync(CancellationToken.None));
        }

        player.Close();
        media.Stop();
        await obs.DisposeAsync();
    }

    private ShareSnapshot Snapshot(
        SharePhase phase,
        ObsStreamStatus? obsStatus = null,
        bool ready = false,
        PlayerState state = PlayerState.Unknown,
        TimeSpan sinceStart = default) =>
        new(phase, obsStatus, ready, state, _hasPlayed, sinceStart, settings.DelaySeconds, _error);

    private void SetPhase(SharePhase phase)
    {
        Phase = phase;
        Status = ShareStatusEvaluator.Evaluate(Snapshot(phase));
    }

    private void Fail(string message)
    {
        _error = message;
        SetPhase(SharePhase.Error);
    }

    /// <summary>監視中の一時的な失敗は「届いていない・再生していない」として扱い、次の監視で復帰する。</summary>
    private static async Task<T?> TryAsync<T>(Func<Task<T>> action)
    {
        try
        {
            return await action();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return default;
        }
    }

    private static async Task TryAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
        }
    }
}
