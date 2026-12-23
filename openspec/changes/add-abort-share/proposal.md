# Proposal

## Why

「配信終了（残りを再生）」の後は、遅延バッファの残り（最大で遅延秒数ぶん、既定300秒）を再生し終えるまで共有を終えられない。視聴者がいなくなった、途中でやめたいなど、最後まで共有しなくてよい場面でもすぐに終われない。

## What Changes

- 「今すぐ終了（残りを捨てる）」ボタンを追加し、共有中・終局後の再生中に、確認のうえ遅延バッファの残りを捨てて共有を終えられるようにする。
- 終えたときは「共有終了」と、残りを再生せずに終えたことを表示する。

## Capabilities

### New Capabilities

なし

### Modified Capabilities

- `share-session`: 残りを捨てて今すぐ終了する要件を追加する。

## Impact

- `IObsClient`（遅延バッファを捨てる停止）、`ShareSession`（今すぐ終了）、`ShareStatusEvaluator`（表示）、`MainWindow`（ボタンと確認）。
- README（使い方・表示）と更新履歴。
