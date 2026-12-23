using System.Diagnostics;

namespace AtoTaku.Core;

/// <summary>アプリが起動した外部プロセス（MediaMTX・VLC）を1つ管理する。</summary>
internal sealed class ManagedProcess
{
    private Process? _process;

    public bool IsRunning => _process is { HasExited: false };

    public void Start(string toolName, string path, IEnumerable<string> arguments)
    {
        if (!File.Exists(path))
        {
            throw new ShareException($"{toolName}が見つかりません（{path}）。READMEの手順で配置し、settings.jsonのパスを確認してください。");
        }

        var info = new ProcessStartInfo(path)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(path)!,
        };
        foreach (var argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        Stop();
        _process = Process.Start(info) ?? throw new ShareException($"{toolName}を起動できませんでした（{path}）。");
    }

    /// <summary>応答を返すまで待つ。プロセスが終了したか時間切れなら例外にする。</summary>
    public async Task WaitUntilAsync(string toolName, Func<CancellationToken, Task<bool>> isUp, CancellationToken ct)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            if (!IsRunning)
            {
                throw new ShareException($"{toolName}がすぐに終了しました。使うポートが他のアプリに使われていないか確認してください。");
            }

            try
            {
                if (await isUp(ct))
                {
                    return;
                }
            }
            catch (HttpRequestException)
            {
            }

            await Task.Delay(TimeSpan.FromMilliseconds(300), ct);
        }

        Stop();
        throw new ShareException($"{toolName}が応答しません。");
    }

    public void Stop()
    {
        if (_process is null)
        {
            return;
        }

        if (!_process.HasExited)
        {
            _process.Kill(entireProcessTree: true);
        }

        _process.Dispose();
        _process = null;
    }
}
