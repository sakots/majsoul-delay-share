using System.IO.Compression;
using System.Text.Json;

namespace AtoTaku.Core.MediaMtx;

public sealed record MediaMtxRelease(string Tag, string ZipName, Uri ZipUrl, Uri ChecksumsUrl);

/// <summary>GitHubの最新リリースからWindows版のMediaMTXを導入する。</summary>
public sealed class MediaMtxInstaller(HttpClient http)
{
    public const string LatestReleaseUrl = "https://api.github.com/repos/bluenviron/mediamtx/releases/latest";

    private const string ExecutableName = "mediamtx.exe";
    private const string LicenseName = "LICENSE";

    private readonly GitHubDownloader _github = new(http);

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

    /// <summary>導入したバージョン（タグ）を返す。失敗しても既存のファイルは置き換えない。</summary>
    public async Task<string> InstallAsync(string destinationDirectory, CancellationToken ct)
    {
        var release = ParseRelease(await _github.GetStringAsync(new Uri(LatestReleaseUrl), ct));
        var zip = await _github.GetVerifiedZipAsync(release.ZipUrl, release.ZipName, release.ChecksumsUrl, ct);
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
}
