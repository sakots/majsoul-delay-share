# Design

## Context

設定は`AppSettings`（`settings.json`）で、「開始」のたびに読み込む。画面は`MainWindow`だけで、設定は手で編集している。MediaMTXは利用者が手で配置している。

## Goals / Non-Goals

**Goals:**

- 設定の全項目を画面で編集し、検証してから保存する。
- MediaMTXの導入を、チェックサムの検証付きでボタン1つにする。

**Non-Goals:**

- VLCの自動導入（インストーラーの実行が必要で、ボタン1つの範囲を超える）。
- 旧`ObsWebSocketUrl`からの移行処理（AGENTS.mdの方針どおり書かない）。
- MediaMTXの自動更新・バージョン固定。

## Decisions

### 設定項目と検証

- `ObsWebSocketUrl`を`ObsWebSocketHost`（既定`127.0.0.1`）と`ObsWebSocketPort`（既定`4455`）に分け、接続先は`ws://{host}:{port}`で組み立てる。
- 検証は`AppSettings.Validate()`に集める。開始時と保存時で同じ検証を使い、最初に見つかった問題を返す。ポートの重複にはMediaMTXが内部で使うRTP・RTCPの8000・8001を含める。
- 画面の入力（文字列）から数値への変換は画面側で行い、数値でない項目はその項目名を添えて知らせる。

### 設定画面

- `SettingsWindow`をモーダルで開く。`MainWindow`の「設定」は共有中（`IsPlaybackInProgress`か開始処理中）は押せない。
- 開く前に現在の`ShareSession`を破棄し（停止中・共有終了・エラー時に残っているMediaMTX・VLCを止め、`mediamtx.exe`のロックを外す）、閉じた後に`settings.json`を読み直して作り直す。
- パスワードは`PasswordBox`で入力する。ファイルの場所は`OpenFileDialog`でも選べる。

### MediaMTXの導入

- `MediaMtxInstaller`がGitHub APIの`repos/bluenviron/mediamtx/releases/latest`を読み、`mediamtx_{tag}_windows_amd64.zip`と`checksums.sha256`の資産を探す。MediaMTXはWindows版をamd64しか配布していない（arm64版Windowsではエミュレーションで動く）。
- zipをメモリに読み込み、`checksums.sha256`の該当行のSHA-256と照合してから展開する。展開は一時ファイルに書いてから置き換え、途中で失敗しても既存の`mediamtx.exe`を壊さない。MITライセンスの`LICENSE`も同じフォルダに置く。
- 置き場所は常にアプリのフォルダの`tools\mediamtx\mediamtx.exe`とし、設定画面のMediaMTXの場所を既定の相対パスにする（利用者が別の場所を指定していても、書き込み権限のある既定の場所に導入する）。
- 監視用の`HttpClient`はタイムアウト3秒なので、導入には別のタイムアウトの長い`HttpClient`を使う。GitHub APIのために`User-Agent`を付ける。
- 代替案: wingetなどのパッケージマネージャーは、MediaMTXが登録されておらず使えない。

## Risks / Trade-offs

- [GitHub APIの未認証の回数制限（1時間60回）] → 導入は手動のまれな操作なので許容する。失敗時は理由を表示する。
- [最新版の設定キーが変わる] → 生成する設定は長く使われているキーだけにしている（add-delay-shareの設計どおり）。
- [旧設定のURLが無視される] → 既定値と同じ使い方が大半なので移行は書かない。README・更新履歴に記載する。
