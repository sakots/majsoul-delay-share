using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using AtoTaku.Core.Obs;

namespace AtoTaku.Core.Tests;

public sealed class ObsWebSocketClientTests
{
    private const string Password = "supersecretpassword";
    private const string Salt = "lM1GncleQOaCu9lT1yeUZhFYnqhsLLP1G5lAGo3ixaI=";
    private const string Challenge = "+IxH4CnCiqpX1rM9scsNynZzbOe4KhDeYcTNS3PDaeY=";
    private const int OutputNotRunning = 501;

    private static readonly object StreamOutputs = new
    {
        outputs = new object[]
        {
            new { outputName = "virtualcam_output", outputKind = "virtualcam_output", outputActive = false },
            new { outputName = "simple_stream", outputKind = "rtmp_output", outputActive = true },
        },
    };

    private readonly List<string> _requests = [];

    [Theory]
    [InlineData(Password, true)]
    [InlineData("wrong", false)]
    public async Task Connect_AuthenticatesLikeObs(string password, bool accepted)
    {
        await using var obs = new FakeObsServer(_requests, (_, _) => Ok());
        await using var client = new ObsWebSocketClient(obs.Url, password);

        var connect = client.ConnectAsync(CancellationToken.None);

        if (accepted)
        {
            await connect;
        }
        else
        {
            var ex = await Assert.ThrowsAsync<ShareException>(() => connect);
            Assert.Contains("パスワード", ex.Message);
        }
    }

    [Fact]
    public async Task StopStream_StopsStreamOutputWhileDelayIsBuffering()
    {
        await using var obs = new FakeObsServer(_requests, (type, _) => type switch
        {
            "StopStream" => Fail(OutputNotRunning),
            "GetOutputList" => Ok(StreamOutputs),
            _ => Ok(),
        });
        await using var client = new ObsWebSocketClient(obs.Url, Password);

        await client.StopStreamAsync(CancellationToken.None);

        Assert.Equal(["StopStream", "GetOutputList", "StopOutput:simple_stream"], _requests);
    }

    [Fact]
    public async Task StopStream_SucceedsWhenStreamOutputIsNotRunning()
    {
        await using var obs = new FakeObsServer(_requests, (type, _) => type switch
        {
            "GetOutputList" => Ok(StreamOutputs),
            _ => Fail(OutputNotRunning),
        });
        await using var client = new ObsWebSocketClient(obs.Url, Password);

        await client.StopStreamAsync(CancellationToken.None);

        Assert.Equal(["StopStream", "GetOutputList", "StopOutput:simple_stream"], _requests);
    }

    [Fact]
    public async Task StopStream_SucceedsWhenThereIsNoStreamOutput()
    {
        await using var obs = new FakeObsServer(_requests, (type, _) => type switch
        {
            "GetOutputList" => Ok(new { outputs = Array.Empty<object>() }),
            _ => Fail(OutputNotRunning),
        });
        await using var client = new ObsWebSocketClient(obs.Url, Password);

        await client.StopStreamAsync(CancellationToken.None);

        Assert.Equal(["StopStream", "GetOutputList"], _requests);
    }

    [Fact]
    public async Task StopStream_ReportsOtherFailures()
    {
        await using var obs = new FakeObsServer(_requests, (_, _) => Fail(500));
        await using var client = new ObsWebSocketClient(obs.Url, Password);

        var ex = await Assert.ThrowsAsync<ObsRequestException>(() => client.StopStreamAsync(CancellationToken.None));

        Assert.Equal(500, ex.Code);
        Assert.Equal(["StopStream"], _requests);
    }

    [Fact]
    public async Task ForceStopStream_TriggersObsDiscardDelayStop()
    {
        await using var obs = new FakeObsServer(_requests, (_, _) => Ok());
        await using var client = new ObsWebSocketClient(obs.Url, Password);

        await client.ForceStopStreamAsync(CancellationToken.None);

        Assert.Equal(["TriggerHotkeyByName:OBSBasic.ForceStopStreaming"], _requests);
    }

    private static (bool Ok, int Code, object? Data) Ok(object? data = null) => (true, 100, data);

    private static (bool Ok, int Code, object? Data) Fail(int code) => (false, code, null);

    /// <summary>obs-websocket v5 と同じ手順で認証し、リクエストに応答する偽のOBS。</summary>
    private sealed class FakeObsServer : IAsyncDisposable
    {
        private readonly HttpListener _listener = new();
        private readonly Task _serving;

        public FakeObsServer(List<string> requests, Func<string, JsonElement, (bool Ok, int Code, object? Data)> respond)
        {
            var port = Random.Shared.Next(20000, 40000);
            Url = new Uri($"ws://127.0.0.1:{port}");
            _listener.Prefixes.Add($"http://127.0.0.1:{port}/");
            _listener.Start();
            _serving = ServeAsync(requests, respond);
        }

        public Uri Url { get; }

        public async ValueTask DisposeAsync()
        {
            await _serving;
            _listener.Close();
        }

        private async Task ServeAsync(List<string> requests, Func<string, JsonElement, (bool Ok, int Code, object? Data)> respond)
        {
            var ws = (await (await _listener.GetContextAsync()).AcceptWebSocketAsync("obswebsocket.json")).WebSocket;
            await SendAsync(ws, new
            {
                op = 0,
                d = new { obsWebSocketVersion = "5.5.0", rpcVersion = 1, authentication = new { challenge = Challenge, salt = Salt } },
            });

            using (var identify = await ReceiveAsync(ws))
            {
                if (identify!.RootElement.GetProperty("d").GetProperty("authentication").GetString()
                    != ObsProtocol.ComputeAuthentication(Password, Salt, Challenge))
                {
                    await ws.CloseOutputAsync((WebSocketCloseStatus)4009, "Authentication failed.", CancellationToken.None);
                    return;
                }
            }

            await SendAsync(ws, new { op = 2, d = new { negotiatedRpcVersion = 1 } });
            while (await ReceiveAsync(ws) is { } message)
            {
                using (message)
                {
                    var d = message.RootElement.GetProperty("d");
                    var type = d.GetProperty("requestType").GetString()!;
                    var data = d.GetProperty("requestData");
                    requests.Add(type switch
                    {
                        "StopOutput" => $"{type}:{data.GetProperty("outputName").GetString()}",
                        "TriggerHotkeyByName" => $"{type}:{data.GetProperty("hotkeyName").GetString()}",
                        _ => type,
                    });
                    var (ok, code, responseData) = respond(type, data);
                    await SendAsync(ws, new
                    {
                        op = 7,
                        d = new
                        {
                            requestType = type,
                            requestId = d.GetProperty("requestId").GetString(),
                            requestStatus = new { result = ok, code },
                            responseData,
                        },
                    });
                }
            }

            await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
        }

        private static async Task<JsonDocument?> ReceiveAsync(WebSocket ws)
        {
            var buffer = new byte[8192];
            var result = await ws.ReceiveAsync(buffer, CancellationToken.None);
            return result.MessageType == WebSocketMessageType.Close ? null : JsonDocument.Parse(buffer.AsMemory(0, result.Count));
        }

        private static Task SendAsync(WebSocket ws, object message) =>
            ws.SendAsync(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message)), WebSocketMessageType.Text, true, CancellationToken.None);
    }
}
