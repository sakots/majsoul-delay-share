# Proposal

## Why

設定を変えるには`settings.json`を手で編集する必要があり、JSONの書式やパスのエスケープ（`\\`）を間違えやすい。MediaMTXも、GitHubからzipを探して展開し、決まったフォルダに置く手間がある。

## What Changes

- あと卓に設定画面を追加し、`settings.json`の全項目を画面から変更・保存できるようにする。
- OBSのWebSocketの接続先を、URL（`ObsWebSocketUrl`）からホスト（`ObsWebSocketHost`）とポート（`ObsWebSocketPort`）の2項目に分ける。**BREAKING**: 既存の`settings.json`の`ObsWebSocketUrl`は読まれなくなり、既定値（`127.0.0.1`・`4455`）になる。移行処理は書かない。
- 保存前に設定を検証し、ポート番号の範囲外や重複などを保存させない。
- 設定画面に「MediaMTXを導入」ボタンを追加し、GitHubの最新リリースからWindows版をダウンロード・検証・展開して`tools\mediamtx\mediamtx.exe`に置けるようにする。

## Capabilities

### New Capabilities

- `app-settings`: 設定画面での設定の表示・検証・保存。
- `mediamtx-setup`: MediaMTXをボタン1つで導入する。

### Modified Capabilities

なし

## Impact

- `AppSettings`（項目の変更、検証の追加、保存）、新規`MediaMtxInstaller`、WPFの`SettingsWindow`と`MainWindow`。
- 導入時にGitHub（`api.github.com`と`github.com`）へ接続する。
- README（設定・準備の手順）と更新履歴。
