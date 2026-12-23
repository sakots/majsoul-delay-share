# Proposal

## Why

Discordのボイスチャンネルで雑談しながら王座の間の対局を身内に共有するには、視聴側へ届く映像とゲーム音を実際の対局から300秒以上遅らせる必要がある。手作業でOBS・MediaMTX・VLCを組み合わせると、遅延設定の漏れや、生の映像・音声を誤って共有する事故が起きやすい。

## What Changes

- Windows向けデスクトップアプリ「あと卓」（C# / WPF）を新規に作る。
- アプリはMediaMTXとVLCを起動し、obs-websocket経由でOBSの配信遅延（300秒以上）と配信先（ローカルのMediaMTX）を設定してから配信を開始する。
- VLCが遅延済みストリームを再生していることを確認できたときだけ「共有OK」と表示する。経過時間だけでは「共有OK」にしない。
- 再生や配信が途切れたら「中断」を表示し、遅延済みストリーム以外をVLCで再生しない。
- 「配信終了」操作ではOBSの遅延バッファを捨てずに流し切り、最後まで再生できたら「共有終了」と表示する。
- READMEにOBSのシーン・音声の準備、Discordでの共有手順、動作確認の手順を書く。

## Capabilities

### New Capabilities

- `share-session`: 遅延共有の開始・終了・途切れたときの復帰を制御する。OBSの遅延設定の強制、生の映像・音声を出さない保証、終局後に遅延バッファを流し切る動作を含む。
- `share-status`: 準備中・共有OK・中断・終局後の再生中・共有終了・エラーの状態を判定して画面に表示する。

### Modified Capabilities

なし

## Impact

- 新規コード: `src/AtoTaku.Core`（判定・制御・外部連携）、`src/AtoTaku.App`（WPF画面）、`tests/AtoTaku.Core.Tests`。
- 外部依存: OBS Studio 28以降（obs-websocket v5内蔵）、MediaMTX、VLC 3.x。アプリには同梱しない。
- OBSの現在のプロファイルの配信先と配信遅延の設定をアプリが書き換える。共有専用のOBSプロファイルを使う前提とする。
