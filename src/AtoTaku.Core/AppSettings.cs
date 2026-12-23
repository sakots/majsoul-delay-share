using System.Text.Json;
using System.Text.RegularExpressions;

namespace AtoTaku.Core;

/// <summary>settings.json の内容。全てのポートはこのPC内（127.0.0.1）だけで使う。</summary>
public sealed partial class AppSettings
{
    public const int MinimumDelaySeconds = 300;

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public string ObsWebSocketUrl { get; set; } = "ws://127.0.0.1:4455";

    public string ObsWebSocketPassword { get; set; } = "";

    public int DelaySeconds { get; set; } = MinimumDelaySeconds;

    public string MediaMtxPath { get; set; } = @"tools\mediamtx\mediamtx.exe";

    public string VlcPath { get; set; } = @"C:\Program Files\VideoLAN\VLC\vlc.exe";

    public string StreamKey { get; set; } = "atotaku";

    public int RtmpPort { get; set; } = 1935;

    public int RtspPort { get; set; } = 8554;

    public int MediaMtxApiPort { get; set; } = 9997;

    public int VlcHttpPort { get; set; } = 8090;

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
        File.WriteAllText(path, JsonSerializer.Serialize(settings, JsonOptions));
        return settings;
    }

    /// <summary>共有を開始できない設定ならその理由、問題なければ null を返す。</summary>
    public string? Validate()
    {
        if (DelaySeconds < MinimumDelaySeconds)
        {
            return $"遅延秒数が{MinimumDelaySeconds}秒未満です（設定値: {DelaySeconds}秒）。settings.jsonのDelaySecondsを{MinimumDelaySeconds}以上にしてください。";
        }

        if (!StreamKeyPattern().IsMatch(StreamKey))
        {
            return "settings.jsonのStreamKeyには半角英数字・ハイフン・アンダースコアだけを使ってください。";
        }

        return null;
    }

    [GeneratedRegex("^[A-Za-z0-9_-]+$")]
    private static partial Regex StreamKeyPattern();
}
