using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;

namespace AtoTaku.Core;

/// <summary>GitHubのリリースからの取得と、チェックサムの照合。</summary>
public sealed class GitHubDownloader(HttpClient http)
{
    public async Task<string> GetStringAsync(Uri url, CancellationToken ct) =>
        Encoding.UTF8.GetString(await GetBytesAsync(url, ct));

    /// <summary>GitHub APIは User-Agent の無いリクエストを拒否する。</summary>
    public async Task<byte[]> GetBytesAsync(Uri url, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.UserAgent.Add(new ProductInfoHeaderValue("AtoTaku", "1.0"));
            using var response = await http.SendAsync(request, ct);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsByteArrayAsync(ct);
        }
        catch (HttpRequestException ex)
        {
            throw new ShareException($"GitHubに接続できませんでした。インターネットに接続しているか確認してください。（{ex.Message}）", ex);
        }
    }

    /// <summary>zipをダウンロードし、チェックサムの一覧と一致したときだけ返す。</summary>
    public async Task<byte[]> GetVerifiedZipAsync(Uri zipUrl, string zipName, Uri checksumsUrl, CancellationToken ct)
    {
        var zip = await GetBytesAsync(zipUrl, ct);
        var checksums = await GetStringAsync(checksumsUrl, ct);
        if (Convert.ToHexStringLower(SHA256.HashData(zip)) != FindChecksum(checksums, zipName))
        {
            throw new ShareException($"ダウンロードした{zipName}のチェックサムが一致しません。何も置き換えずに中止しました。");
        }

        return zip;
    }

    /// <summary>sha256sum 形式（「ハッシュ *ファイル名」か「ハッシュ  ファイル名」）の一覧から、指定したファイルのSHA-256を小文字で返す。</summary>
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
}
