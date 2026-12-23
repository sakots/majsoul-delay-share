# Tasks

## 1. 資料

- [x] 1.1 READMEの使い方・表示に「今すぐ終了（残りを捨てる）」を書き、specs・designと矛盾しないことを確認する

## 2. 今すぐ終了

- [x] 2.1 `IObsClient`に遅延バッファを捨てる停止を加え、偽のOBSサーバーで`TriggerHotkeyByName`（`OBSBasic.ForceStopStreaming`）を送ることをテストしてから実装し、テストが通ることを確認する
- [x] 2.2 `ShareSession`の今すぐ終了（共有中・終局後の再生中で受け付ける、OBSの停止失敗時は何も閉じない、終了後の表示）をテストしてから実装し、テストが通ることを確認する
- [x] 2.3 `MainWindow`にボタンと確認を追加し、`dotnet build`が通ることを確認する

## 3. 最終確認

- [x] 3.1 `changelog.md`に更新履歴を追記し、全テストとビルドが通ることを確認する

## Workflow follow-up

- Windows実機で、終局後の再生中・共有OK・準備中から今すぐ終了でき、続けて「開始」できることを確認する。
- 確認後にこの変更をアーカイブする。
