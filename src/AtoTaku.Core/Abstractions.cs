namespace AtoTaku.Core;

/// <summary>obs-websocket を通じたOBSの操作。</summary>
public interface IObsClient : IAsyncDisposable
{
    Task ConnectAsync(CancellationToken ct);

    Task<ObsStreamStatus> GetStreamStatusAsync(CancellationToken ct);

    /// <summary>配信遅延を有効にし、秒数を設定し、再接続時に切れ目を保持する。</summary>
    Task ConfigureDelayAsync(int delaySeconds, CancellationToken ct);

    Task<ObsDelaySettings> GetDelaySettingsAsync(CancellationToken ct);

    Task SetStreamTargetAsync(string server, string key, CancellationToken ct);

    Task StartStreamAsync(CancellationToken ct);

    /// <summary>遅延バッファを捨てない通常の停止。</summary>
    Task StopStreamAsync(CancellationToken ct);

    /// <summary>遅延バッファを捨てて止める（OBSの「配信終了（遅延を破棄）」）。</summary>
    Task ForceStopStreamAsync(CancellationToken ct);
}

/// <summary>OBSから遅延済みストリームを受け取るローカルのサーバー（MediaMTX）。</summary>
public interface IMediaServer
{
    bool IsRunning { get; }

    /// <summary>起動済みなら何もしない。</summary>
    Task StartAsync(CancellationToken ct);

    Task<bool> IsStreamReadyAsync(CancellationToken ct);

    void Stop();
}

/// <summary>遅延済みストリームを再生するウィンドウ（VLC）。</summary>
public interface IPlayer
{
    bool IsRunning { get; }

    /// <summary>起動済みなら何もしない。何も再生しない状態で起動する。</summary>
    Task StartAsync(CancellationToken ct);

    Task PlayAsync(Uri uri, CancellationToken ct);

    Task<PlayerState> GetStateAsync(CancellationToken ct);

    void Close();
}
