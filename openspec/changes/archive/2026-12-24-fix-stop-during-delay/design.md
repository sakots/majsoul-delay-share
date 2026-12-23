# Design

## Context

OBSの配信遅延が有効なとき、配信開始直後は出力（`simple_stream`または`adv_stream`）がデータの取り込みを始めて`obs_output_active`が真になるが、RTMPへの実際の送信は遅延秒数の後に始まる。OBSの画面側の`streaming_active`は実際の送信開始の合図で立つため、それまでobs-websocketの`StopStream`は501を返す。OBS自身の「配信終了」ボタンは`obs_output_active`で判定するので、この間も停止できる。

## Goals / Non-Goals

**Goals:**

- 遅延バッファをためている途中でも、遅延バッファを捨てない通常の停止をする。
- OBSの配信が止まっているときの配信終了で行き詰まらない。

**Non-Goals:**

- ためた分を捨てて即座に止める操作（共有の仕様どおり流し切る）。

## Decisions

- `StopStream`が501を返したら、`GetOutputList`でOBSの画面側が作る配信用の出力（名前が`simple_stream`か`adv_stream`）を探し、`StopOutput`で止める。`StopOutput`は`obs_output_stop`を呼び、遅延中は遅延バッファを捨てずに停止を予約する（OBSの「配信終了」ボタンと同じ動作）。
- 配信用の出力が見つからない、または`StopOutput`も501を返すときは、止めるものが無いとして正常に終える。あと卓は終局後の再生中に移り、OBSの出力が止まりストリームもVLCの再生も無ければ共有終了になる。
- 501を他のエラーと区別するため、obs-websocketの失敗をリクエストの種類とコードを持つ例外（`ObsRequestException`、`ShareException`の派生）にする。
- 代替案: `ToggleStream`は同じ`streaming_active`で判定するため、遅延中は配信を「開始」してしまい使えない。ホットキーの発火も出力の判定は同じだが、OBSの設定に依存するため採らない。

## Risks / Trade-offs

- [OBSが出力の名前を変える] → 見つからないときは止めるものが無いとして扱い、OBSの画面から止められる。名前はOBSのソース（`SimpleOutput.cpp`・`AdvancedOutput.cpp`）で確認した。
- [遅延の途中で終了しても、遅延秒数が過ぎるまで共有終了にならない] → 仕様（流し切る）どおり。準備中に止めた場合も、ためた分を視聴者が見られる。
