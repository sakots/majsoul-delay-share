using System.Text.Json;
using System.Text.RegularExpressions;

namespace AtoTaku.Core;

/// <summary>settings.json の内容。OBS以外のポートはこのPC内（127.0.0.1）だけで使う。</summary>
public sealed partial class AppSettings
{
    public const int MinimumDelaySeconds = 300;

    public const string DefaultMediaMtxPath = @"tools\mediamtx\mediamtx.exe";

    /// <summary>MediaMTXが内部で使うRTP・RTCPのポート（MediaMtxServer.BuildConfig と同じ値）。</summary>
    public const int MediaMtxRtpPort = 8000;

    public const int MediaMtxRtcpPort = 8001;

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public string ObsWebSocketHost { get; set; } = "127.0.0.1";

    public int ObsWebSocketPort { get; set; } = 4455;

    public string ObsWebSocketPassword { get; set; } = "";

    public int DelaySeconds { get; set; } = MinimumDelaySeconds;

    public string MediaMtxPath { get; set; } = DefaultMediaMtxPath;

    public string VlcPath { get; set; } = @"C:\Program Files\VideoLAN\VLC\vlc.exe";

    public string StreamKey { get; set; } = "atotaku";

    public int RtmpPort { get; set; } = 1935;

    public int RtspPort { get; set; } = 8554;

    public int MediaMtxApiPort { get; set; } = 9997;

    public int VlcHttpPort { get; set; } = 8090;

    public Uri ObsWebSocketUri => new UriBuilder("ws", ObsWebSocketHost, ObsWebSocketPort).Uri;

    public string RtmpServerUrl => $"rtmp://127.0.0.1:{RtmpPort}/live";

    public string StreamPath => $"live/{StreamKey}";

    public Uri PlaybackUri => new($"rtsp://127.0.0.1:{RtspPort}/{StreamPath}");

    public static AppSettings LoadOrCreate(string path)
    {
        if (File.Exists(path))
        {
            return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path)) ?? new AppSettings();
        }

        var settings = new AppSettings();
        settings.Save(path);
        return settings;
    }

    public void Save(string path) => File.WriteAllText(path, JsonSerializer.Serialize(this, JsonOptions));

    /// <summary>共有を開始・保存できない設定ならその理由、問題なければ null を返す。</summary>
    public string? Validate()
    {
        if (DelaySeconds < MinimumDelaySeconds)
        {
            return $"遅延秒数が{MinimumDelaySeconds}秒未満です（設定値: {DelaySeconds}秒）。{MinimumDelaySeconds}以上にしてください。";
        }

        if (Uri.CheckHostName(ObsWebSocketHost) == UriHostNameType.Unknown)
        {
            return $"OBSのWebSocketのホスト「{ObsWebSocketHost}」が正しくありません。";
        }

        (string Name, int Port)[] ports =
        [
            ("OBSのWebSocketのポート", ObsWebSocketPort),
            ("RTMPのポート", RtmpPort),
            ("RTSPのポート", RtspPort),
            ("MediaMTX APIのポート", MediaMtxApiPort),
            ("VLC HTTPのポート", VlcHttpPort),
        ];
        foreach (var (name, port) in ports)
        {
            if (port is < 1 or > 65535)
            {
                return $"{name}は1〜65535にしてください（設定値: {port}）。";
            }
        }

        // OBSのWebSocketは別のPCのこともあるため、重複はこのPC内で使うポートだけを調べる。
        (string Name, int Port)[] localPorts = [.. ports[1..], ("MediaMTXの内部ポート", MediaMtxRtpPort), ("MediaMTXの内部ポート", MediaMtxRtcpPort)];
        for (var i = 0; i < localPorts.Length; i++)
        {
            for (var j = i + 1; j < localPorts.Length; j++)
            {
                if (localPorts[i].Port == localPorts[j].Port)
                {
                    return $"{localPorts[i].Name}と{localPorts[j].Name}が重複しています（{localPorts[i].Port}）。";
                }
            }
        }

        if (!StreamKeyPattern().IsMatch(StreamKey))
        {
            return "ストリームキーには半角英数字・ハイフン・アンダースコアだけを使ってください。";
        }

        return null;
    }

    [GeneratedRegex("^[A-Za-z0-9_-]+$")]
    private static partial Regex StreamKeyPattern();
}
