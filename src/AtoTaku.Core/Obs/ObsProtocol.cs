using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AtoTaku.Core.Obs;

/// <summary>obs-websocket v5 のメッセージの組み立てと解釈。</summary>
public static class ObsProtocol
{
    public const int OpHello = 0;
    public const int OpIdentify = 1;
    public const int OpIdentified = 2;
    public const int OpRequest = 6;
    public const int OpRequestResponse = 7;

    public static string ComputeAuthentication(string password, string salt, string challenge)
    {
        var secret = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(password + salt)));
        return Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(secret + challenge)));
    }

    /// <summary>イベントは購読しない（eventSubscriptions = 0）。</summary>
    public static string BuildIdentify(JsonElement hello, string password)
    {
        var d = hello.GetProperty("d");
        string? authentication = null;
        if (d.TryGetProperty("authentication", out var auth))
        {
            authentication = ComputeAuthentication(password, auth.GetProperty("salt").GetString()!, auth.GetProperty("challenge").GetString()!);
        }

        var identify = new Dictionary<string, object> { ["rpcVersion"] = 1, ["eventSubscriptions"] = 0 };
        if (authentication is not null)
        {
            identify["authentication"] = authentication;
        }

        return JsonSerializer.Serialize(new { op = OpIdentify, d = identify });
    }

    public static string BuildRequest(string requestType, string requestId, object? requestData) =>
        JsonSerializer.Serialize(new { op = OpRequest, d = new { requestType, requestId, requestData = requestData ?? new { } } });

    /// <summary>指定したリクエストへの応答なら true を返す。OBSが失敗を返したときは例外にする。</summary>
    public static bool TryGetResponse(JsonElement message, string requestId, out JsonElement responseData)
    {
        responseData = default;
        if (message.GetProperty("op").GetInt32() != OpRequestResponse)
        {
            return false;
        }

        var d = message.GetProperty("d");
        if (d.GetProperty("requestId").GetString() != requestId)
        {
            return false;
        }

        var status = d.GetProperty("requestStatus");
        if (!status.GetProperty("result").GetBoolean())
        {
            throw new ObsRequestException(
                d.GetProperty("requestType").GetString()!,
                status.GetProperty("code").GetInt32(),
                status.TryGetProperty("comment", out var c) ? c.GetString() : null);
        }

        responseData = d.TryGetProperty("responseData", out var data) ? data.Clone() : default;
        return true;
    }

    /// <summary>GetOutputList の応答から、OBSの画面側が作る配信用の出力の名前を探す。</summary>
    public static string? FindStreamOutputName(JsonElement responseData) =>
        responseData.GetProperty("outputs").EnumerateArray()
            .Select(output => output.GetProperty("outputName").GetString())
            .FirstOrDefault(name => name is "simple_stream" or "adv_stream");

    /// <summary>GetProfileParameter の応答から値を取り出す。未設定なら既定値を使う。</summary>
    public static string? ParameterValue(JsonElement responseData) =>
        responseData.GetProperty("parameterValue") is { ValueKind: JsonValueKind.String } value
            ? value.GetString()
            : responseData.GetProperty("defaultParameterValue").GetString();
}
