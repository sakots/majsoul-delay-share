namespace AtoTaku.Core;

/// <summary>共有の制御の段階。</summary>
public enum SharePhase
{
    Idle,
    Starting,
    Running,
    Stopping,
    Finished,

    /// <summary>「今すぐ終了」で遅延バッファの残りを捨てて終えた。</summary>
    Aborted,
    Error,
}

/// <summary>画面に表示する状態。</summary>
public enum ShareStatusKind
{
    Stopped,
    Preparing,
    ShareOk,
    Interrupted,
    Draining,
    Finished,
    Error,
}

public enum PlayerState
{
    /// <summary>VLCと通信できない。</summary>
    Unknown,
    Stopped,
    Paused,
    Playing,
}

public sealed record ShareStatus(ShareStatusKind Kind, string Title, string Message);

public sealed record ObsStreamStatus(bool Active, bool Reconnecting);

public sealed record ObsDelaySettings(bool Enabled, int Seconds, bool PreserveCutoff);

/// <param name="Obs">OBSと通信できないときは null。</param>
public sealed record ShareSnapshot(
    SharePhase Phase,
    ObsStreamStatus? Obs,
    bool StreamReady,
    PlayerState Player,
    bool HasPlayed,
    TimeSpan SinceStreamStart,
    int DelaySeconds,
    string? ErrorMessage);

/// <summary>利用者に見せるメッセージを持つ例外。</summary>
public class ShareException(string message, Exception? inner = null) : Exception(message, inner);
