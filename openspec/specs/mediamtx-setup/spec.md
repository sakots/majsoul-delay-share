# mediamtx-setup Specification

## Purpose
遅延済みストリームの中継に使うMediaMTXを、手作業でダウンロード・展開・配置しなくても、あと卓の設定画面のボタン1つで安全に使える状態にする。

## Requirements

### Requirement: ボタン1つでMediaMTXを導入する
設定画面の「MediaMTXを導入」を押すと、システムはMediaMTXの最新リリースからWindows版（amd64）のzipをダウンロードし、`mediamtx.exe`をアプリのフォルダの`tools\mediamtx\`に置き、設定画面のMediaMTXの場所をそのパスにしなければならない（SHALL）。既に置かれている場合は上書きする。

#### Scenario: 導入に成功する
- **WHEN** 「MediaMTXを導入」を押し、ダウンロードと展開が成功する
- **THEN** `tools\mediamtx\mediamtx.exe`が置かれ、導入したバージョンが表示され、MediaMTXの場所が`tools\mediamtx\mediamtx.exe`になる

### Requirement: ダウンロードしたzipを検証する
システムは、リリースに含まれるSHA-256のチェックサムとダウンロードしたzipが一致しない場合、展開してはならない（MUST NOT）。

#### Scenario: チェックサムが一致しない
- **WHEN** ダウンロードしたzipのSHA-256がリリースのチェックサムと一致しない
- **THEN** 何も置かずに、検証に失敗したことを表示する

### Requirement: 導入の失敗を表示する
ネットワークに接続できない、該当するWindows版が見つからない、zipに`mediamtx.exe`が無い、ファイルを書き込めないなどで導入できなかった場合、システムは理由を表示し、既に置かれている`mediamtx.exe`を壊してはならない（MUST NOT）。

#### Scenario: ネットワークに接続できない
- **WHEN** GitHubに接続できない状態で「MediaMTXを導入」を押す
- **THEN** 接続できなかったことを表示し、既存の`mediamtx.exe`はそのまま残る
