using System.IO.Compression;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AtoTaku.Core.MediaMtx;

public sealed record MediaMtxRelease(string Tag, string ZipName, Uri ZipUrl, Uri ChecksumsUrl);

/// <summary>GitHubの最新リリースからWindows版のMediaMTXを導入する。</summary>
public sealed class MediaMtxInstaller(HttpClient http)
{
    public const string LatestReleaseUrl = "https://api.github.com/repos/bluenviron/mediamtx/releases/latest";

    private const string ExecutableName = "mediamtx.exe";
    private const string LicenseName = "LICENSE";

    public static MediaMtxRelease ParseRelease(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var tag = root.GetProperty("tag_name").GetString()!;
        var zipName = $"mediamtx_{tag}_windows_amd64.zip";
        Uri? zipUrl = null;
        Uri? checksumsUrl = null;
        foreach (var asset in root.GetProperty("assets").EnumerateArray())
        {
            var name = asset.GetProperty("name").GetString();
            var url = new Uri(asset.GetProperty("browser_download_url").GetString()!);
            if (name == zipName)
            {
                zipUrl = url;
            }
            else if (name == "checksums.sha256")
            {
                checksumsUrl = url;
            }
        }

        if (zipUrl is null || checksumsUrl is null)
        {
            throw new ShareException($"MediaMTX {tag}のWindows版（{zipName}）かチェックサムが見つかりませんでした。");
        }

        return new MediaMtxRelease(tag, zipName, zipUrl, checksumsUrl);
    }

    /// <summary>「ハッシュ *ファイル名」形式のチェックサム一覧から、指定したファイルのSHA-256を小文字で返す。</summary>
    public static string FindChecksum(string checksums, string fileName)
    {
        foreach (var line in checksums.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = line.Split(' ', 2, StringSplitOptions.TrimEntries);
            if (parts.Length == 2 && parts[1].TrimStart('*') == fileName)
            {
                return parts[0].ToLowerInvariant();
            }
        }

        throw new ShareException($"チェックサムの一覧に{fileName}がありません。");
    }

    /// <summary>導入したバージョン（タグ）を返す。失敗しても既存のファイルは置き換えない。</summary>
    public async Task<string> InstallAsync(string destinationDirectory, CancellationToken ct)
    {
        MediaMtxRelease release;
        byte[] zip;
        string checksums;
        try
        {
            release = ParseRelease(await GetStringAsync(new Uri(LatestReleaseUrl), ct));
            zip = await GetBytesAsync(release.ZipUrl, ct);
            checksums = await GetStringAsync(release.ChecksumsUrl, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new ShareException($"GitHubに接続できませんでした。インターネットに接続しているか確認してください。（{ex.Message}）", ex);
        }

        if (Convert.ToHexStringLower(SHA256.HashData(zip)) != FindChecksum(checksums, release.ZipName))
        {
            throw new ShareException($"ダウンロードした{release.ZipName}のチェックサムが一致しません。導入を中止しました。");
        }

        Extract(zip, destinationDirectory);
        return release.Tag;
    }

    private static void Extract(byte[] zip, string destinationDirectory)
    {
        using var archive = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read);
        var executable = archive.GetEntry(ExecutableName) ?? throw new ShareException($"ダウンロードしたzipに{ExecutableName}がありません。");
        Directory.CreateDirectory(destinationDirectory);
        Replace(executable, Path.Combine(destinationDirectory, ExecutableName));
        if (archive.GetEntry(LicenseName) is { } license)
        {
            Replace(license, Path.Combine(destinationDirectory, LicenseName));
        }
    }

    /// <summary>一時ファイルに書き出してから置き換え、途中で失敗しても既存のファイルを壊さない。</summary>
    private static void Replace(ZipArchiveEntry entry, string destination)
    {
        var temporary = destination + ".download";
        try
        {
            entry.ExtractToFile(temporary, overwrite: true);
            File.Move(temporary, destination, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            File.Delete(temporary);
            throw new ShareException($"{destination}に書き込めませんでした。MediaMTXが動いていないか、フォルダに書き込めるか確認してください。（{ex.Message}）", ex);
        }
    }

    private async Task<string> GetStringAsync(Uri url, CancellationToken ct) =>
        Encoding.UTF8.GetString(await GetBytesAsync(url, ct));

    /// <summary>GitHub APIは User-Agent の無いリクエストを拒否する。</summary>
    private async Task<byte[]> GetBytesAsync(Uri url, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue("AtoTaku", "1.0"));
        using var response = await http.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsByteArrayAsync(ct);
    }
}
