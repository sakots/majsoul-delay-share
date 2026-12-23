using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AtoTaku.Core.Vlc;

/// <summary>遅延済みストリームを再生するVLC。HTTPインターフェース（127.0.0.1のみ）で操作・監視する。</summary>
public sealed class VlcPlayer(AppSettings settings, HttpClient http) : IPlayer
{
    private readonly ManagedProcess _process = new();
    private string _password = "";

    public bool IsRunning => _process.IsRunning;

    public static IReadOnlyList<string> BuildArguments(AppSettings settings, string httpPassword) =>
    [
        "--no-one-instance",
        "--extraintf=http",
        "--http-host=127.0.0.1",
        $"--http-port={settings.VlcHttpPort}",
        $"--http-password={httpPassword}",
        "--qt-minimal-view",
        "--no-qt-privacy-ask",
        "--no-qt-error-dialogs",
        "--no-video-title-show",
        "--rtsp-tcp",
        "--network-caching=1000",

        // 再生中のウィンドウの名前は「<この書式> - VLC media player」になる。$ を含まない書式はそのままの文字になるので、
        // ストリームのメタデータに左右されず、Discordの共有するウィンドウの一覧で雀魂と見分けられる。
        $"--input-title-format=あと卓 遅延済み（{settings.DelaySeconds}秒）← これを共有",

        // 視聴者が生の映像と見分けられるよう、VLCが再生する映像の右上にだけ印を重ねる（OBSの元の映像には付かない）。
        "--sub-source=marq",
        $"--marq-marquee=遅延済み {settings.DelaySeconds}秒",
        "--marq-position=6",
        "--marq-size=24",
        "--marq-opacity=200",
        "--marq-x=16",
        "--marq-y=12",
        "--freetype-font=Meiryo",

        // 明るい場面でも読めるよう、印の下に半透明の白を敷き、文字は黒にする。
        "--marq-color=0x000000",
        "--freetype-background-color=0xFFFFFF",
        "--freetype-background-opacity=160",
    ];

    /// <summary>status.json の state を解釈する。開いている途中などは再生中として扱わない。</summary>
    public static PlayerState ParseState(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.GetProperty("state").GetString() switch
        {
            "playing" => PlayerState.Playing,
            "paused" => PlayerState.Paused,
            _ => PlayerState.Stopped,
        };
    }

    public async Task StartAsync(CancellationToken ct)
    {
        if (IsRunning)
        {
            return;
        }

        _password = RandomNumberGenerator.GetHexString(32);
        _process.Start("VLC", settings.VlcPath, BuildArguments(settings, _password));
        await _process.WaitUntilAsync("VLC", async token =>
        {
            using var response = await SendAsync("", token);
            return response.IsSuccessStatusCode;
        }, ct);
    }

    /// <summary>再生リストを空にしてから、指定したストリームだけを再生する。</summary>
    public async Task PlayAsync(Uri uri, CancellationToken ct)
    {
        using (var empty = await SendAsync("?command=pl_empty", ct))
        {
            empty.EnsureSuccessStatusCode();
        }

        using var play = await SendAsync($"?command=in_play&input={Uri.EscapeDataString(uri.ToString())}", ct);
        play.EnsureSuccessStatusCode();
    }

    public async Task<PlayerState> GetStateAsync(CancellationToken ct)
    {
        using var response = await SendAsync("", ct);
        response.EnsureSuccessStatusCode();
        return ParseState(await response.Content.ReadAsStringAsync(ct));
    }

    public void Close() => _process.Stop();

    private Task<HttpResponseMessage> SendAsync(string query, CancellationToken ct)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, $"http://127.0.0.1:{settings.VlcHttpPort}/requests/status.json{query}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($":{_password}")));
        return http.SendAsync(request, ct);
    }
}
