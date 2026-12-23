# しくみ

## 全体の構成

```text
OBS（雀魂のウィンドウ＋雀魂アプリの音声。配信遅延300秒以上）
  └─ RTMP(127.0.0.1:1935) → MediaMTX ─ RTSP(127.0.0.1:8554) → VLC（再生ウィンドウ）→ Discordで画面共有

あと卓 ─ obs-websocket(4455)    : OBSの遅延・配信先の設定、配信の開始と終了、配信状態の取得
       ─ MediaMTX API(9997)     : 遅延済みストリームが届いているか
       ─ VLC HTTP(8090)         : 再生の指示と、再生中かどうか
```

- 映像とゲーム音は、どちらもOBSの配信遅延で遅れるので、同期したまま届きます。
- 雑談の声はOBSに取り込まず、Discordのプッシュ・トゥ・トークでそのまま届きます。OBSにマイクを入れれば、実況の声をゲームの音と同じ遅延で乗せることもできます（[準備](setup.md#実況の声を乗せる任意)）。あと卓はOBSのシーンと音声ソースを変更しません。
- MediaMTXとVLCのポートは、すべて`127.0.0.1`だけで待ち受けます。

## プロジェクト

| プロジェクト | 対象 | 役割 |
| --- | --- | --- |
| `src/AtoTaku.Core` | net10.0 | 状態の判定、共有の制御、設定、OBS・MediaMTX・VLCとの連携 |
| `src/AtoTaku.App` | net10.0-windows（WPF） | 画面、設定画面、1秒ごとの監視タイマー |
| `tests/AtoTaku.Core.Tests` | net10.0（xUnit） | Coreの単体テスト |

判定と制御はWindowsに依存しない`AtoTaku.Core`に寄せ、Linuxでもテストできるようにしています。

### 主なクラス

| クラス | 役割 |
| --- | --- |
| `ShareSession` | 開始・配信終了・今すぐ終了と、1秒ごとの`TickAsync`での監視 |
| `ShareStatusEvaluator` | 集めた状態から、画面に出す表示とメッセージを決める純粋関数 |
| `AppSettings` | `settings.json`の読み書きと検証 |
| `ObsWebSocketClient` | obs-websocket v5のクライアント（`ClientWebSocket`で最小限を実装） |
| `MediaMtxServer` | MediaMTXの設定ファイルの書き出し、起動、APIでの到着確認 |
| `MediaMtxInstaller` | GitHubからのダウンロード、チェックサムの照合、配置 |
| `VlcPlayer` | VLCの起動と、HTTPインターフェースでの操作 |
| `AppUpdater` | あと卓の更新の確認、ダウンロード、置き換え、古いファイルの削除 |
| `GitHubDownloader` | GitHubからの取得と、チェックサムの照合（MediaMTXの導入と更新で共通） |
| `SingleInstanceLock` | 複数起動を防ぐための名前付きミューテックス |

外部との連携は`IObsClient`・`IMediaServer`・`IPlayer`の裏にあり、テストでは偽物に置き換えます。OBSの通信は、偽のobs-websocketサーバーを立ててテストしています。

## 状態の移り変わり

`ShareSession`は制御の段階（フェーズ）を持ちます。画面の表示は、フェーズと外部の状態から`ShareStatusEvaluator`が決めます。

```mermaid
stateDiagram-v2
    [*] --> Idle
    Idle --> Starting: 開始
    Idle --> Error: 設定の誤り
    Starting --> Running: OBSの配信開始
    Starting --> Error: 失敗
    Running --> Stopping: 配信終了
    Running --> Aborted: 今すぐ終了
    Stopping --> Finished: 最後まで再生
    Stopping --> Aborted: 今すぐ終了
    Finished --> Starting: 開始
    Aborted --> Starting: 開始
    Error --> Starting: 開始
```

| フェーズ | 外部の状態 | 表示 |
| --- | --- | --- |
| `Idle` | ― | 停止中 |
| `Starting` | ― | 準備中 |
| `Running` | VLCが再生中 | 共有OK |
| `Running` | 一度も再生していない | 準備中 |
| `Running` | 一度再生した後に止まった | 中断 |
| `Stopping` | ― | 終局後の再生中 |
| `Finished` / `Aborted` | ― | 共有終了 |
| `Error` | ― | エラー |

`Stopping`では、OBSの出力が止まり、ストリームが届かなくなり、VLCも止まったら`Finished`に移ります。

## 設計で決めたこと

### 「共有OK」は再生の確認だけで決める

「共有OK」は、MediaMTXに遅延済みのストリームが届いていて（`ready: true`）、VLCが再生中（`state: playing`）のときだけ出します。経過時間は「準備中」の残り秒数の目安にしか使いません。

obs-websocketとの通信が失敗しても、再生が続いていれば「共有OK」のままです。流れているのは遅延済みの映像だけなので、安全側の判断は変わりません。

### 生の映像を出さない

- OBSは遅延後のデータしかMediaMTXへ送りません。
- VLCには遅延済みストリームのURLだけを、MediaMTXに届いているときにだけ再生させます。
- 途切れている間、VLCは止まったままで何も流しません。再生の指示は5秒以上空けて出し直します。

### VLCはエラーでも閉じない

VLCが閉じるとDiscordの画面共有も切れ、配信者が共有し直す必要があります。そのためVLCは`--no-qt-error-dialogs`で起動し、映像を開けなかったときもダイアログを出さずに開いたままにします。再生の指示を出し直せば自動で戻ります。

### 配信終了ではためた分を捨てない

「配信終了（残りを再生）」では、OBSに遅延バッファを捨てない停止を指示します。OBSは遅延中の通常の停止で、ためた分を流し切ってから出力を止めるので、視聴者は最後の局まで見られます。

準備中（遅延時間が過ぎる前）は、obs-websocketの`StopStream`がcode 501（配信していない）を返します。そのときは、OBS画面の「配信終了」ボタンと同じく、配信用の出力を`StopOutput`で直接止めます。

### 今すぐ終了はOBSのホットキーを使う

obs-websocketには、遅延バッファを捨てて止める命令がありません。代わりに、OBSが「配信終了（遅延を破棄）」用に登録しているホットキー`OBSBasic.ForceStopStreaming`を`TriggerHotkeyByName`で発火します。キーを割り当てていなくても発火できます。

### OBSの設定はあと卓が書き込む

遅延の設定し忘れを防ぐため、開始のたびにあと卓が配信遅延と配信先を書き込み、読み戻して確かめます。そのため、共有専用のOBSプロファイルを使う前提です。

### 設定は開始のたびに読み込む

`settings.json`は「開始」のたびに読み込み、前回の`ShareSession`を捨てて作り直します。MediaMTXの設定ファイルは`%LOCALAPPDATA%\AtoTaku\mediamtx.yml`に書き出します。VLCのHTTPインターフェースのパスワードは、起動のたびに乱数で作ります。

### 更新は名前を変えてから置き換える

Windowsでは、動いているexeや読み込み済みのDLLは上書きできませんが、名前は変えられます。「更新を確認」で承諾されると、次の順に置き換えます。

1. リリースのzipをダウンロードし、`checksums.sha256`と照合してから、アプリのフォルダの`update\`に展開します。
2. ファイルごとに、今のファイルを`<名前>.old`に変えてから、新しいファイルを元の名前に移します。
3. 途中で失敗したら、それまでの分を逆順に元に戻してエラーにします。
4. 成功したら、新しいプロセスを起動して今のプロセスを閉じます。次の起動時に`*.old`を消します。

`settings.json`と`tools\`はzipに含まれないので、更新しても残ります。

### 起動は1つだけにする

2つ起動すると、OBSの配信設定、MediaMTXとVLCのポート、設定ファイルを取り合い、共有中の対局を壊すおそれがあります。そこで起動時に`Local\AtoTaku.App`という名前付きミューテックスを取り、取れなければ「すでに起動しています」と表示して終わります（`SingleInstanceLock`）。

- `Local\`はログオンしているユーザーごとの名前なので、置いたフォルダに関係なく1つになります。
- 前のあと卓が異常終了してミューテックスが放棄されていた場合は、そのまま起動します。
- 更新の後は、今のプロセスが終わりきる前に新しい版を起動するため、起動する直前にミューテックスを手放します。

### 画面はWindowsのモードに合わせる

`App.xaml`で`ThemeMode="System"`にし、WPFのFluentテーマでWindowsのライト・ダークに追従させています。自前の色は、意味を持つ状態の表示の背景色だけです。設定画面のスタイルは`BasedOn`でFluentのスタイルを引き継いでいます。`MessageBox`はWindowsの標準のダイアログなので、ダークモードにはなりません。

## 気をつけていること

| リスク | 対処 |
| --- | --- |
| OBSの配信先と遅延の設定を書き換える | 共有専用のプロファイルを使うよう案内する |
| MediaMTXの設定キーが版によって変わる | 長く使われているキーだけを書く |
| VLCの再生バッファで遅延が数秒延びる | 要件は「300秒以上」なので許容する |
| OBSが落ちると遅延バッファが失われる | 最後までは見せられないが、生の映像は出ない。「中断」と表示する |
| 画面はLinuxで動作確認できない | ロジックをCoreに寄せてテストし、画面はビルドの成功とWindowsでの確認で確かめる |
| 更新でファイルを置き換えられない | 置き換えを元に戻してエラーを表示し、今の版のまま動かす。zipを手で上書きする手順を案内する |

設計の経緯は`openspec/changes/archive/`に、変更ごとの`design.md`として残っています。
