# Design

## Context

リポジトリにはまだコードがない。AGENTS.mdで、C#とWPFのWindowsアプリ、OBSの配信遅延、MediaMTX経由のVLC再生という構成が決まっている。開発機はLinuxの場合もあるため、判定と制御のロジックはWindowsに依存しないライブラリに分け、Linuxでもテストできるようにする。

## Goals / Non-Goals

**Goals:**

- OBS・MediaMTX・VLCの起動、設定、停止をアプリから一通り行える。
- 「共有OK」を、VLCが遅延済みストリームを再生していることの確認だけで判定する。
- 判定と制御のロジックを外部プロセスなしで単体テストできる。

**Non-Goals:**

- OBS本体の起動と、シーン・音声ソースの作成（READMEで手順を案内する）。
- Discordの操作（画面共有・プッシュ・トゥ・トークの設定）。
- MediaMTXとVLCの同梱・自動ダウンロード。

## Decisions

### 構成

```text
OBS（雀魂ウィンドウ＋雀魂アプリ音声, 配信遅延300秒）
  └─ RTMP → MediaMTX(127.0.0.1:1935) ─ RTSP(127.0.0.1:8554) → VLC（再生ウィンドウ）→ Discordで共有
あと卓 ─ obs-websocket(4455) / MediaMTX API(9997) / VLC HTTP(8090) で制御・監視
```

- `AtoTaku.Core`（net10.0）: 状態判定（`ShareStatusEvaluator`）、共有の制御（`ShareSession`）、設定、OBS・MediaMTX・VLCとの連携。
- `AtoTaku.App`（net10.0-windows, WPF）: 画面と1秒ごとの監視タイマー。
- `AtoTaku.Core.Tests`（xUnit）: Coreの単体テスト。外部連携は`IObsClient`・`IMediaServer`・`IPlayer`の偽物で置き換える。

### OBSの制御はobs-websocket v5を直接話す

OBS 28以降に内蔵されているため追加インストールが要らない。必要なリクエストは`GetStreamStatus`・`GetProfileParameter`・`SetProfileParameter`・`SetStreamServiceSettings`・`StartStream`・`StopStream`だけなので、NuGetのクライアントライブラリは使わず`ClientWebSocket`で最小限を実装する。

- 遅延は`Output`カテゴリの`DelayEnable`・`DelaySec`・`DelayPreserve`を書き込み、読み戻して検証する。OBSは配信開始時にこの値を読むため、`StartStream`の前に設定すれば反映される。
- 配信先は`rtmp_custom`で`rtmp://127.0.0.1:1935/live`、ストリームキーは設定値（既定`atotaku`）にする。
- 停止は`StopStream`を使う。OBSは遅延中の通常停止で遅延バッファを流し切ってから出力を止めるため、終局後の再生に使える。
- 代替案: OBSの設定を利用者に手で行ってもらう案は、遅延の設定漏れを防げないため採らない。

### 「共有OK」の判定

`ShareOk = ストリーム到着（MediaMTX APIの`/v3/paths/get/live/<key>`で`ready: true`） かつ VLCの`/requests/status.json`の`state`が`playing``。経過時間は「準備中」の残り秒数の表示にだけ使う。OBSの状態は「中断」の原因表示と終了判定に使い、obs-websocketとの通信が失敗しても再生が続いていれば「共有OK」を維持する（遅延済みの映像しか流れないため安全側の判定は変わらない）。

### 生の映像を出さない仕組み

OBSは遅延後のデータしかMediaMTXへ送らない。VLCには遅延済みストリームのURLだけを、MediaMTXが`ready`のときにだけ再生指示する（`pl_empty`の後に`in_play`）。途切れた間VLCは停止状態になり、何も流さない。再指示は5秒以上の間隔を空ける。再生の開始に失敗しても次の再指示で復帰するため、VLCは`--no-qt-error-dialogs`で起動し、「入力を開くことができません」のダイアログを出さない。VLCを自動で終了させる案は、Discordの画面共有が切れて配信者が共有し直す必要があるため採らない。

### 状態とフェーズ

`ShareSession`はフェーズ（`Idle`・`Starting`・`Running`・`Stopping`・`Finished`・`Error`）を持ち、1秒ごとの`TickAsync`で外部の状態を集めて`ShareStatusEvaluator`に渡す。評価器は純粋関数で、表示する状態（`Stopped`・`Preparing`・`ShareOk`・`Interrupted`・`Draining`・`Finished`・`Error`）とメッセージを返す。

- `Running`で一度も再生を確認していなければ`Preparing`、確認済みなら`Interrupted`。
- `Stopping`でVLCが再生中なら`Draining`。OBSの出力が止まり、ストリームが届かず、VLCも止まったら`Finished`に移る。
- `Tick`ではVLC・MediaMTXのプロセスが終了していたら起動し直す。

### 設定

実行ファイルと同じフォルダの`settings.json`を「開始」のたびに読み込む（アプリ起動中に書き換えても次の開始から反映する）。無ければ既定値で作る。開始のたびに前回の`ShareSession`を破棄し、読み込んだ設定で作り直す。項目はobs-websocketのURL・パスワード、遅延秒数（既定300、300未満はエラー）、MediaMTX・VLCの実行ファイルのパス、各ポート、ストリームキー。MediaMTXの設定ファイルはアプリが`%LOCALAPPDATA%\AtoTaku\mediamtx.yml`に書き出し、全てのポートを127.0.0.1に限定する。VLCのHTTPインターフェースのパスワードは起動ごとに乱数で作る。

## Risks / Trade-offs

- [OBSの配信先設定を書き換える] → 共有専用のOBSプロファイルを使うようREADMEに書く。
- [MediaMTXの設定キーはバージョンで変わる] → 長く使われているキー（`api`・`rtmp`・`rtsp`・`hls`・`webrtc`・`srt`と各アドレス）だけを書く。
- [VLCの再生バッファで遅延が数秒延びる] → 遅延は300秒「以上」が要件なので許容する。
- [OBSがクラッシュすると遅延バッファは失われる] → 最後まで見せられないが、生の映像は出ない。中断として表示する。
- [Windows専用の画面はLinuxで動作確認できない] → ロジックをCoreに寄せてテストし、画面はビルドの成功と実機での確認で担保する。
