using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace AtoTaku.Core.Obs;

/// <summary>
/// obs-websocket v5 の最小限のクライアント。リクエストは1つずつ順番に送り、切断されていたら次のリクエストで接続し直す。
/// </summary>
public sealed class ObsWebSocketClient(Uri url, string password) : IObsClient
{
    private const int AuthenticationFailed = 4009;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private readonly SemaphoreSlim _lock = new(1, 1);
    private ClientWebSocket? _socket;
    private int _nextRequestId;

    public async Task ConnectAsync(CancellationToken ct)
    {
        await _lock.WaitAsync(ct);
        try
        {
            await ConnectCoreAsync(ct);
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<ObsStreamStatus> GetStreamStatusAsync(CancellationToken ct)
    {
        var data = await RequestAsync("GetStreamStatus", null, ct);
        return new ObsStreamStatus(data.GetProperty("outputActive").GetBoolean(), data.GetProperty("outputReconnecting").GetBoolean());
    }

    public async Task ConfigureDelayAsync(int delaySeconds, CancellationToken ct)
    {
        await SetOutputParameterAsync("DelayEnable", "true", ct);
        await SetOutputParameterAsync("DelaySec", delaySeconds.ToString(), ct);
        await SetOutputParameterAsync("DelayPreserve", "true", ct);
    }

    public async Task<ObsDelaySettings> GetDelaySettingsAsync(CancellationToken ct)
    {
        var enabled = await GetOutputParameterAsync("DelayEnable", ct);
        var seconds = await GetOutputParameterAsync("DelaySec", ct);
        var preserve = await GetOutputParameterAsync("DelayPreserve", ct);
        return new ObsDelaySettings(
            string.Equals(enabled, "true", StringComparison.OrdinalIgnoreCase),
            int.TryParse(seconds, out var s) ? s : 0,
            string.Equals(preserve, "true", StringComparison.OrdinalIgnoreCase));
    }

    public Task SetStreamTargetAsync(string server, string key, CancellationToken ct) =>
        RequestAsync("SetStreamServiceSettings", new
        {
            streamServiceType = "rtmp_custom",
            streamServiceSettings = new { server, key, use_auth = false },
        }, ct);

    public Task StartStreamAsync(CancellationToken ct) => RequestAsync("StartStream", null, ct);

    public async Task StopStreamAsync(CancellationToken ct)
    {
        try
        {
            await RequestAsync("StopStream", null, ct);
        }
        catch (ObsRequestException ex) when (ex.Code == ObsRequestException.OutputNotRunning)
        {
            // 遅延バッファをためている間は、OBSの画面側がまだ配信中と見なさず StopStream が失敗する。
            // OBSの「配信終了」ボタンと同じく配信用の出力を直接止める（遅延バッファは捨てずに流し切る）。
            // 出力が無いか止まっていれば、止めるものは無い。
            if (ObsProtocol.FindStreamOutputName(await RequestAsync("GetOutputList", null, ct)) is not { } outputName)
            {
                return;
            }

            try
            {
                await RequestAsync("StopOutput", new { outputName }, ct);
            }
            catch (ObsRequestException stop) when (stop.Code == ObsRequestException.OutputNotRunning)
            {
            }
        }
    }

    /// <summary>
    /// obs-websocket に強制停止のリクエストは無いため、OBSの画面が登録する「配信終了（遅延を破棄）」のホットキーを発火する。
    /// キーを割り当てていなくても発火できる。
    /// </summary>
    public Task ForceStopStreamAsync(CancellationToken ct) =>
        RequestAsync("TriggerHotkeyByName", new { hotkeyName = "OBSBasic.ForceStopStreaming" }, ct);

    public async ValueTask DisposeAsync()
    {
        if (_socket is { State: WebSocketState.Open })
        {
            using var cts = new CancellationTokenSource(Timeout);
            try
            {
                await _socket.CloseAsync(WebSocketCloseStatus.NormalClosure, null, cts.Token);
            }
            catch (Exception ex) when (ex is WebSocketException or OperationCanceledException)
            {
            }
        }

        _socket?.Dispose();
        _lock.Dispose();
    }

    private Task SetOutputParameterAsync(string name, string value, CancellationToken ct) =>
        RequestAsync("SetProfileParameter", new { parameterCategory = "Output", parameterName = name, parameterValue = value }, ct);

    private async Task<string?> GetOutputParameterAsync(string name, CancellationToken ct) =>
        ObsProtocol.ParameterValue(await RequestAsync("GetProfileParameter", new { parameterCategory = "Output", parameterName = name }, ct));

    private async Task<JsonElement> RequestAsync(string requestType, object? requestData, CancellationToken ct)
    {
        await _lock.WaitAsync(ct);
        try
        {
            if (_socket is not { State: WebSocketState.Open })
            {
                await ConnectCoreAsync(ct);
            }

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(Timeout);
            var requestId = (++_nextRequestId).ToString();
            await SendAsync(ObsProtocol.BuildRequest(requestType, requestId, requestData), cts.Token);
            while (true)
            {
                using var message = await ReceiveAsync(cts.Token);
                if (ObsProtocol.TryGetResponse(message.RootElement, requestId, out var data))
                {
                    return data;
                }
            }
        }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException && !ct.IsCancellationRequested)
        {
            _socket?.Dispose();
            _socket = null;
            throw new ShareException($"OBSとの通信が切れました（{requestType}）。OBSが起動しているか確認してください。", ex);
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task ConnectCoreAsync(CancellationToken ct)
    {
        _socket?.Dispose();
        _socket = new ClientWebSocket();
        _socket.Options.AddSubProtocol("obswebsocket.json");
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(Timeout);
        try
        {
            await _socket.ConnectAsync(url, cts.Token);
            using var hello = await ReceiveAsync(cts.Token);
            await SendAsync(ObsProtocol.BuildIdentify(hello.RootElement, password), cts.Token);
            using var identified = await ReceiveAsync(cts.Token);
            if (identified.RootElement.GetProperty("op").GetInt32() != ObsProtocol.OpIdentified)
            {
                throw new WebSocketException("Identified以外の応答を受け取りました。");
            }
        }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException && !ct.IsCancellationRequested)
        {
            var authFailed = _socket.CloseStatus == (WebSocketCloseStatus)AuthenticationFailed;
            _socket.Dispose();
            _socket = null;
            throw new ShareException(authFailed
                ? "OBSのWebSocketのパスワードが違います。「設定」でOBSのWebSocketのパスワードを確認してください。"
                : $"OBSに接続できません（{url}）。OBSを起動し、「ツール」→「WebSocketサーバー設定」でサーバーを有効にして、あと卓の「設定」でOBSのWebSocketのホスト・ポート・パスワードを確認してください。", ex);
        }
    }

    private Task SendAsync(string json, CancellationToken ct) =>
        _socket!.SendAsync(Encoding.UTF8.GetBytes(json), WebSocketMessageType.Text, endOfMessage: true, ct);

    private async Task<JsonDocument> ReceiveAsync(CancellationToken ct)
    {
        using var stream = new MemoryStream();
        var buffer = new byte[8192];
        while (true)
        {
            var result = await _socket!.ReceiveAsync(buffer, ct);
            if (result.MessageType == WebSocketMessageType.Close)
            {
                throw new WebSocketException($"OBSが接続を閉じました（{result.CloseStatus} {result.CloseStatusDescription}）。");
            }

            stream.Write(buffer, 0, result.Count);
            if (result.EndOfMessage)
            {
                stream.Position = 0;
                return await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            }
        }
    }
}
