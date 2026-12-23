# Proposal

## Why

遅延バッファをためている途中（配信開始から遅延秒数が過ぎるまで）に「配信終了」を押すと、「OBSの操作（StopStream）に失敗しました: code 501」と表示され、配信を終了できない。obs-websocketの`StopStream`は、OBSの画面側の「配信中」フラグ（遅延が明けて実際に送信が始まるまで立たない）で判定するため、この間は`OutputNotRunning`（501）を返す。OBSの配信が既に止まっているときも同じエラーになり、あと卓が共有中のまま抜けられない。

## What Changes

- 遅延バッファをためている途中でも配信終了できるようにする。ためた分は捨てずに、遅延が明けてから流し切る（共有中の配信終了と同じ）。
- OBSの配信が既に止まっているときに配信終了を押したら、エラーにせず終局後の再生中に移り、流れるものが無くなれば共有終了にする。

## Capabilities

### New Capabilities

なし

### Modified Capabilities

- `share-session`: 「終局後に遅延バッファを流し切る」に、遅延バッファをためている途中とOBSの配信が既に止まっているときの配信終了を加える。

## Impact

- `ObsWebSocketClient.StopStreamAsync`、`ObsProtocol`（エラーコードを持つ例外）。
- 更新履歴。
