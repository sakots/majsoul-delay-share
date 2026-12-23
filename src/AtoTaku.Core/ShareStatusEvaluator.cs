namespace AtoTaku.Core;

public static class ShareStatusEvaluator
{
    /// <summary>共有OKは経過時間ではなく、ストリームの到着とVLCの再生だけで判定する。</summary>
    public static ShareStatus Evaluate(ShareSnapshot s)
    {
        var playing = s.StreamReady && s.Player == PlayerState.Playing;

        return s.Phase switch
        {
            SharePhase.Idle => new(ShareStatusKind.Stopped, "停止中", "「開始」を押すと共有の準備を始めます。"),
            SharePhase.Starting => new(ShareStatusKind.Preparing, "準備中", "OBS・MediaMTX・VLCを準備しています。まだ共有しないでください。"),
            SharePhase.Error => new(ShareStatusKind.Error, "エラー", s.ErrorMessage ?? "不明なエラーが発生しました。"),
            SharePhase.Finished => new(ShareStatusKind.Finished, "共有終了", "最後まで再生しました。Discordの画面共有を止めてください。"),
            SharePhase.Aborted => new(ShareStatusKind.Finished, "共有終了", "残りを再生せずに終了しました。Discordの画面共有を止めてください。"),
            SharePhase.Stopping => new(ShareStatusKind.Draining, "終局後の再生中", playing
                ? "遅延バッファの残りを再生しています。最後まで共有を続けてください。"
                : "遅延バッファの残りを待っています。最後まで共有を続けてください。"),
            _ when playing => new(ShareStatusKind.ShareOk, "共有OK", "VLCが遅延済みの映像を再生しています。VLCのウィンドウを共有してください。"),
            _ when !s.HasPlayed => new(ShareStatusKind.Preparing, "準備中", PreparingMessage(s)),
            _ => new(ShareStatusKind.Interrupted, "中断", $"{InterruptionCause(s)}生の映像は流れていません。戻りしだい自動で再開します。"),
        };
    }

    private static string PreparingMessage(ShareSnapshot s)
    {
        var remaining = (int)Math.Ceiling(s.DelaySeconds - s.SinceStreamStart.TotalSeconds);
        var progress = remaining > 0
            ? $"遅延バッファをためています（残り約{remaining}秒）。"
            : "遅延済みの映像の到着を待っています。";
        var obs = s.Obs switch
        {
            { Active: false } => "OBSの配信が止まっています。",
            { Reconnecting: true } => "OBSが再接続中です。",
            _ => "",
        };
        return $"{progress}{obs}まだ共有しないでください。";
    }

    private static string InterruptionCause(ShareSnapshot s) => s switch
    {
        { Obs.Active: false } => "OBSの配信が止まっています。",
        { Obs.Reconnecting: true } => "OBSが再接続中です。",
        { StreamReady: false } => "遅延済みの映像がMediaMTXに届いていません。",
        _ => "VLCが再生していません。",
    };
}
