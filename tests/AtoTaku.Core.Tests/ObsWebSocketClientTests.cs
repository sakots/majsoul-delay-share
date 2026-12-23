using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using AtoTaku.Core.Obs;

namespace AtoTaku.Core.Tests;

public sealed class ObsWebSocketClientTests
{
    private const string Salt = "lM1GncleQOaCu9lT1yeUZhFYnqhsLLP1G5lAGo3ixaI=";
    private const string Challenge = "+IxH4CnCiqpX1rM9scsNynZzbOe4KhDeYcTNS3PDaeY=";

    [Theory]
    [InlineData("supersecretpassword", true)]
    [InlineData("wrong", false)]
    public async Task Connect_AuthenticatesLikeObs(string password, bool accepted)
    {
        var port = Random.Shared.Next(20000, 40000);
        using var listener = new HttpListener();
        listener.Prefixes.Add($"http://127.0.0.1:{port}/");
        listener.Start();
        var server = ServeAsync(listener, "supersecretpassword");

        await using var client = new ObsWebSocketClient(new Uri($"ws://127.0.0.1:{port}"), password);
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

        await server;
    }

    /// <summary>obs-websocket と同じ手順で Hello を送り、Identify の authentication を検証する。</summary>
    private static async Task ServeAsync(HttpListener listener, string password)
    {
        var context = await listener.GetContextAsync();
        var ws = (await context.AcceptWebSocketAsync("obswebsocket.json")).WebSocket;
        await SendAsync(ws, JsonSerializer.Serialize(new
        {
            op = 0,
            d = new { obsWebSocketVersion = "5.5.0", rpcVersion = 1, authentication = new { challenge = Challenge, salt = Salt } },
        }));

        var buffer = new byte[4096];
        var result = await ws.ReceiveAsync(buffer, CancellationToken.None);
        using var identify = JsonDocument.Parse(buffer.AsMemory(0, result.Count));
        var auth = identify.RootElement.GetProperty("d").GetProperty("authentication").GetString();
        if (auth == ObsProtocol.ComputeAuthentication(password, Salt, Challenge))
        {
            await SendAsync(ws, """{"op":2,"d":{"negotiatedRpcVersion":1}}""");
        }
        else
        {
            await ws.CloseOutputAsync((WebSocketCloseStatus)4009, "Authentication failed.", CancellationToken.None);
        }
    }

    private static Task SendAsync(WebSocket ws, string json) =>
        ws.SendAsync(Encoding.UTF8.GetBytes(json), WebSocketMessageType.Text, true, CancellationToken.None);
}
