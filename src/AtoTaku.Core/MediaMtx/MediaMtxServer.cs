using System.Net;
using System.Text.Json;

namespace AtoTaku.Core.MediaMtx;

/// <summary>OBSからRTMPで受け、VLCへRTSPで渡すMediaMTX。全てのポートは127.0.0.1だけで待ち受ける。</summary>
public sealed class MediaMtxServer(AppSettings settings, string appDirectory, string configPath, HttpClient http) : IMediaServer
{
    private readonly ManagedProcess _process = new();

    public bool IsRunning => _process.IsRunning;

    public static string BuildConfig(AppSettings settings) => $"""
        logLevel: warn
        api: yes
        apiAddress: 127.0.0.1:{settings.MediaMtxApiPort}
        rtmp: yes
        rtmpAddress: 127.0.0.1:{settings.RtmpPort}
        rtsp: yes
        rtspAddress: 127.0.0.1:{settings.RtspPort}
        rtpAddress: 127.0.0.1:{AppSettings.MediaMtxRtpPort}
        rtcpAddress: 127.0.0.1:{AppSettings.MediaMtxRtcpPort}
        hls: no
        webrtc: no
        srt: no
        paths:
          {settings.StreamPath}:

        """;

    public static bool ParseReady(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.GetProperty("ready").GetBoolean();
    }

    public async Task StartAsync(CancellationToken ct)
    {
        if (IsRunning)
        {
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(configPath)!);
        await File.WriteAllTextAsync(configPath, BuildConfig(settings), ct);
        _process.Start("MediaMTX", Path.GetFullPath(settings.MediaMtxPath, appDirectory), [configPath]);
        await _process.WaitUntilAsync("MediaMTX", async token =>
        {
            using var response = await http.GetAsync(ApiUri("paths/list"), token);
            return response.IsSuccessStatusCode;
        }, ct);
    }

    public async Task<bool> IsStreamReadyAsync(CancellationToken ct)
    {
        using var response = await http.GetAsync(ApiUri($"paths/get/{settings.StreamPath}"), ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }

        response.EnsureSuccessStatusCode();
        return ParseReady(await response.Content.ReadAsStringAsync(ct));
    }

    public void Stop() => _process.Stop();

    private Uri ApiUri(string path) => new($"http://127.0.0.1:{settings.MediaMtxApiPort}/v3/{path}");
}
