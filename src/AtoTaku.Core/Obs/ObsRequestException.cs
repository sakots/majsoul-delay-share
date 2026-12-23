namespace AtoTaku.Core.Obs;

/// <summary>obs-websocket がリクエストの失敗を返した。</summary>
public sealed class ObsRequestException(string requestType, int code, string? comment)
    : ShareException($"OBSの操作（{requestType}）に失敗しました: {comment ?? $"code {code}"}")
{
    /// <summary>出力が動いていない（obs-websocket の RequestStatus::OutputNotRunning）。</summary>
    public const int OutputNotRunning = 501;

    public string RequestType { get; } = requestType;

    public int Code { get; } = code;
}
