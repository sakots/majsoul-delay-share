using System.IO.Compression;
using System.Text.Json;

namespace AtoTaku.Core.Updates;

public sealed record AppRelease(Version Version, string Tag, string ZipName, Uri ZipUrl, Uri ChecksumsUrl, string Notes);

/// <summary>GitHubの最新リリースから、あと卓自身を更新する。</summary>
public sealed class AppUpdater(HttpClient http)
{
    public const string LatestReleaseUrl = "https://api.github.com/repos/sakots/majsoul-delay-share/releases/latest";

    private const string OldSuffix = ".old";

    private readonly GitHubDownloader _github = new(http);

    public static AppRelease ParseRelease(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var tag = root.GetProperty("tag_name").GetString()!;
        if (!tag.StartsWith('v') || !Version.TryParse(tag[1..], out var version))
        {
            throw new ShareException($"最新リリースの版（{tag}）を読み取れませんでした。");
        }

        var zipName = $"AtoTaku-{tag}-win-x64.zip";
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
            throw new ShareException($"あと卓 {tag}のWindows版（{zipName}）かチェックサムが見つかりませんでした。");
        }

        var notes = root.TryGetProperty("body", out var body) ? body.GetString() ?? "" : "";
        return new AppRelease(Normalize(version), tag, zipName, zipUrl, checksumsUrl, notes.Trim());
    }

    /// <summary>最新リリースが今の版より新しければ返す。</summary>
    public async Task<AppRelease?> CheckAsync(Version current, CancellationToken ct)
    {
        var release = ParseRelease(await _github.GetStringAsync(new Uri(LatestReleaseUrl), ct));
        return release.Version > Normalize(current) ? release : null;
    }

    /// <summary>検証できたzipだけを、空にした展開先に展開する。</summary>
    public async Task DownloadAsync(AppRelease release, string stagingDirectory, CancellationToken ct)
    {
        var zip = await _github.GetVerifiedZipAsync(release.ZipUrl, release.ZipName, release.ChecksumsUrl, ct);
        try
        {
            if (Directory.Exists(stagingDirectory))
            {
                Directory.Delete(stagingDirectory, recursive: true);
            }

            ZipFile.ExtractToDirectory(new MemoryStream(zip), stagingDirectory);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            throw new ShareException($"ダウンロードした更新を展開できませんでした（{stagingDirectory}）。あと卓のフォルダに書き込めるか確認してください。（{ex.Message}）", ex);
        }
    }

    /// <summary>
    /// 展開した新しいファイルでアプリのファイルを置き換える。動いているexe・DLLは上書きできないが名前は変えられるため、
    /// 今のファイルを「.old」に変えてから移す。途中で失敗したらそれまでの分を元に戻す。
    /// </summary>
    public static void Apply(string stagingDirectory, string appDirectory)
    {
        var files = Directory.GetFiles(stagingDirectory, "*", SearchOption.AllDirectories);
        Array.Sort(files, StringComparer.Ordinal);
        var replaced = new List<(string Destination, bool HadOld)>();
        try
        {
            foreach (var file in files)
            {
                var destination = Path.Combine(appDirectory, Path.GetRelativePath(stagingDirectory, file));
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                var hadOld = File.Exists(destination);
                if (hadOld)
                {
                    File.Move(destination, destination + OldSuffix, overwrite: true);
                }

                replaced.Add((destination, hadOld));
                File.Move(file, destination);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Restore(replaced);
            throw new ShareException($"更新を適用できませんでした。今の版のまま使えます。あと卓のフォルダに書き込めるか確認してください。（{ex.Message}）", ex);
        }

        Directory.Delete(stagingDirectory, recursive: true);
    }

    /// <summary>前回の更新で残った古いファイルを消す。まだ使われていて消せないものは次の起動で消す。</summary>
    public static void DeleteOldFiles(string appDirectory)
    {
        foreach (var file in Directory.EnumerateFiles(appDirectory, "*" + OldSuffix, SearchOption.AllDirectories))
        {
            try
            {
                File.Delete(file);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    private static void Restore(List<(string Destination, bool HadOld)> replaced)
    {
        for (var i = replaced.Count - 1; i >= 0; i--)
        {
            var (destination, hadOld) = replaced[i];
            if (File.Exists(destination))
            {
                File.Delete(destination);
            }

            if (hadOld)
            {
                File.Move(destination + OldSuffix, destination);
            }
        }
    }

    /// <summary>アセンブリの版は Revision まで持つため、Major.Minor.Build で比べる。</summary>
    private static Version Normalize(Version version) => new(version.Major, version.Minor, Math.Max(version.Build, 0));
}
