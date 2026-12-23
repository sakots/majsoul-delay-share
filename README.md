# majsoul-delay-share あと卓

あと卓は、Discordでボイチャに入りながら王座の間などを共有（300秒のディレイが必要）するためのツールです。

## しくみ

```text
OBS（雀魂のウィンドウ＋雀魂アプリの音声。配信遅延300秒以上）
  └─ RTMP → MediaMTX（このPC内）→ VLC（再生ウィンドウ）→ Discordで画面共有
```

- 映像とゲーム音はOBSの配信遅延で同じように遅れるため、同期したまま届きます。
- あと卓は、MediaMTXとVLCの起動、OBSの遅延と配信先の設定、配信の開始と終了、状態の表示を行います。
- VLCが遅延済みの映像を再生していることを確認できたときだけ「共有OK」と表示します。
- 雑談はDiscordのプッシュ・トゥ・トークでそのまま話します。声はOBSに取り込まないので、5分後に共有音声から繰り返し聞こえることはありません。

## 必要なもの

- Windows 10 / 11
- [.NET 10 デスクトップランタイム](https://dotnet.microsoft.com/download/dotnet/10.0)
- [OBS Studio](https://obsproject.com/) 28以降（obs-websocketが内蔵されています）
- [MediaMTX](https://github.com/bluenviron/mediamtx/releases)（`mediamtx_vX.X.X_windows_amd64.zip`）
- [VLC media player](https://www.videolan.org/vlc/) 3.x

## 準備

### 1. MediaMTXとVLC

- MediaMTXのzipを展開し、`mediamtx.exe`を`AtoTaku.App.exe`と同じフォルダの`tools\mediamtx\`に置きます。
- VLCは通常どおりインストールします（既定の場所は`C:\Program Files\VideoLAN\VLC\vlc.exe`）。

### 2. OBS

1. 「プロファイル」→「新規」で共有専用のプロファイルを作ります。あと卓はこのプロファイルの配信先と配信遅延を書き換えます。
2. 共有用のシーンを作り、次の2つだけを追加します。
   - 「ウィンドウキャプチャ」で雀魂のウィンドウ
   - 「アプリケーション音声キャプチャ」で雀魂のアプリ（雀魂以外のゲームでも使えます）
3. 「設定」→「音声」で「デスクトップ音声」「マイク音声」をすべて「無効」にします。ミキサーにマイク、Discord通話音、デスクトップ音声が無いことを確認します。
   - デスクトップ音声を取り込むと、VLCが再生する遅延済みの音声やDiscordの声を再び取り込んでしまいます。
4. 「ツール」→「WebSocketサーバー設定」で「WebSocketサーバーを有効にする」をオンにし、ポート（既定4455）とパスワードを控えます。

配信遅延（300秒・再接続時に切れ目を保持）と配信先（`rtmp://127.0.0.1:1935/live`）は、開始時にあと卓が設定します。

### 3. あと卓の設定

初回起動時に、`AtoTaku.App.exe`と同じフォルダへ`settings.json`が作られます。場所はあと卓の画面の一番下に表示され、選択してコピーできます。OBSのWebSocketのパスワードを書き込んで保存してください。`settings.json`は「開始」を押すたびに読み込むため、あと卓を起動し直す必要はありません。

| 項目 | 既定値 | 内容 |
| --- | --- | --- |
| `ObsWebSocketUrl` | `ws://127.0.0.1:4455` | obs-websocketのURL |
| `ObsWebSocketPassword` | 空 | obs-websocketのパスワード |
| `DelaySeconds` | `300` | 遅延秒数。300未満にすると開始できません |
| `MediaMtxPath` | `tools\mediamtx\mediamtx.exe` | MediaMTXの場所（相対パスはアプリのフォルダから） |
| `VlcPath` | `C:\Program Files\VideoLAN\VLC\vlc.exe` | VLCの場所 |
| `StreamKey` | `atotaku` | ローカル配信のストリームキー |
| `RtmpPort` / `RtspPort` / `MediaMtxApiPort` / `VlcHttpPort` | `1935` / `8554` / `9997` / `8090` | このPC内だけで使うポート |

## 使い方

1. OBSを起動し、共有専用のプロファイルと共有用のシーンを選びます。配信は始めないでください（配信中だとあと卓は開始しません）。
2. あと卓で「開始」を押します。VLCの再生ウィンドウが開き、表示が「準備中」になります。
3. 遅延時間が過ぎてVLCが遅延済みの映像を再生すると、表示が「共有OK」になります。
4. DiscordのボイスチャンネルでVLCのウィンドウを画面共有します。音声付きで共有してください。マイクとプッシュ・トゥ・トークはDiscord側で設定します。
5. 対局が終わったら「配信終了」を押します。表示が「終局後の再生中」になり、遅延バッファの残りを最後まで再生します。この間は共有を続けてください。
6. 表示が「共有終了」になったら、Discordの画面共有を止めて、あと卓を閉じます。

### 表示

| 表示 | 意味 |
| --- | --- |
| 停止中 | まだ開始していません |
| 準備中 | 遅延バッファをためています。残り秒数の目安を表示します |
| 共有OK | VLCが遅延済みの映像を再生しています。共有してかまいません |
| 中断 | 配信や再生が途切れています。原因を表示し、戻りしだい自動で再開します。生の映像は流れません |
| 終局後の再生中 | 配信終了後、遅延バッファの残りを再生しています。共有を続けてください |
| 共有終了 | 最後まで再生しました |
| エラー | 開始できませんでした。メッセージに従って設定を直してから、もう一度「開始」を押します |

再生中にあと卓を閉じようとすると確認が出ます。閉じるとVLCも閉じるため、視聴者は最後まで見られません。

## 動作確認

- 元の画面とDiscordの視聴画面で同じ出来事（打牌など）が見える時刻を比べ、視聴側が300秒以上遅れていることを確認します。
- 打牌の映像と音が合っていることを確認します。
- プッシュ・トゥ・トークで話した声がその場で聞こえ、約5分後に共有音声から繰り返し聞こえないことを確認します。
- 対局終了後に「配信終了」を押し、視聴側で最後の局まで再生されることを確認します。

## 開発

```sh
dotnet test tests/AtoTaku.Core.Tests
dotnet build AtoTaku.slnx
dotnet publish src/AtoTaku.App -c Release -r win-x64 --self-contained false
```

Linuxでも`EnableWindowsTargeting`によりWPFの画面をビルドできます（実行はWindowsのみ）。

## 更新履歴

[changelog.md](changelog.md)を参照してください。
