# 準備

初めて使う前に一度だけ行います。

## 必要なもの

- Windows 10 / 11
- [.NET 10 デスクトップランタイム](https://dotnet.microsoft.com/download/dotnet/10.0)
- [OBS Studio](https://obsproject.com/) 28以降（obs-websocketが内蔵されています）
- [MediaMTX](https://github.com/bluenviron/mediamtx)（あと卓の設定画面から導入できます）
- [VLC media player](https://www.videolan.org/vlc/) 3.x

## 1. MediaMTXとVLC

### MediaMTX

あと卓の「設定」→「MediaMTXを導入」を押します。GitHubから最新版をダウンロードし、チェックサムを確かめてから、`AtoTaku.App.exe`と同じフォルダの`tools\mediamtx\`に置きます。設定画面の「MediaMTXの場所」もそこに合わせます。

失敗したときは理由が表示され、すでに置いてある`mediamtx.exe`はそのまま残ります。

手で置く場合は、[リリース](https://github.com/bluenviron/mediamtx/releases)から`mediamtx_vX.X.X_windows_amd64.zip`を取り、展開した`mediamtx.exe`を同じ場所に置きます。

### VLC

通常どおりインストールします。既定の場所は`C:\Program Files\VideoLAN\VLC\vlc.exe`です。別の場所に入れた場合は、設定画面の「VLCの場所」を変えます。

## 2. OBS

1. 「プロファイル」→「新規」で、共有専用のプロファイルを作ります。
   - あと卓は開始のたびに、今選んでいるプロファイルの配信先と配信遅延を書き換えます。ふだんの配信に使うプロファイルとは分けてください。
2. 共有用のシーンを作り、次の2つだけを追加します。
   - 「ウィンドウキャプチャ」で雀魂のウィンドウ
   - 「アプリケーション音声キャプチャ」で雀魂のアプリ（雀魂以外のゲームでも使えます）
3. 「設定」→「音声」で、「デスクトップ音声」と「マイク音声」をすべて「無効」にします。ミキサーにマイク、Discordの通話音、デスクトップ音声が出ていないことを確かめます。
   - デスクトップ音声を取り込むと、VLCが流す遅延済みの音や、Discordの声をもう一度取り込んでしまいます。約5分後に声が繰り返し聞こえる原因になります。
4. 「ツール」→「WebSocketサーバー設定」で「WebSocketサーバーを有効にする」をオンにし、ポート（既定4455）とパスワードを控えます。

配信遅延（300秒、再接続時に切れ目を保持）と配信先（`rtmp://127.0.0.1:1935/live`）は、開始時にあと卓が設定します。OBSで手で設定する必要はありません。

## 3. あと卓の設定

あと卓の「設定」を押すと設定画面が開きます。少なくとも、OBSのWebSocketのパスワードを入れて「保存」を押してください。

- 保存した設定は次の「開始」から使います。
- 共有中（準備中・共有OK・中断・終局後の再生中）は設定画面を開けません。
- 保存する前に、遅延秒数、ポート番号の範囲と重なり、ホスト、ストリームキーを確かめます。問題があれば理由を表示して保存しません。
- 「キャンセル」を押すと何も書き込みません。

設定は`AtoTaku.App.exe`と同じフォルダの`settings.json`に保存されます。場所はあと卓の画面の一番下に表示され、選択してコピーできます。

| 項目 | 既定値 | 内容 |
| --- | --- | --- |
| `ObsWebSocketHost` / `ObsWebSocketPort` | `127.0.0.1` / `4455` | obs-websocketのホストとポート |
| `ObsWebSocketPassword` | 空 | obs-websocketのパスワード |
| `DelaySeconds` | `300` | 遅延秒数。300未満にはできません |
| `MediaMtxPath` | `tools\mediamtx\mediamtx.exe` | MediaMTXの場所（相対パスはアプリのフォルダから） |
| `VlcPath` | `C:\Program Files\VideoLAN\VLC\vlc.exe` | VLCの場所 |
| `StreamKey` | `atotaku` | このPC内の配信で使うストリームキー |
| `RtmpPort` / `RtspPort` / `MediaMtxApiPort` / `VlcHttpPort` | `1935` / `8554` / `9997` / `8090` | このPC内だけで使うポート |

ポートは互いに重ならないようにし、MediaMTXが内部で使う8000・8001とも重ならないようにします。

> [!NOTE]
> - OBSのWebSocketのパスワードは`settings.json`に平文で保存されます。
> - v0.1.xの`settings.json`にある`ObsWebSocketUrl`は使われなくなりました。既定以外のURLを使っていた場合は、設定画面でホストとポートを入れ直してください。

準備ができたら[使い方](usage.md)に進みます。
