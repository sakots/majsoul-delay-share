# Design

## Context

OBSは配信遅延中の停止に、遅延バッファを流し切る通常の停止と、捨てる強制停止（OBSの画面の「配信終了（遅延を破棄）」）を持つ。obs-websocketには強制停止のリクエストが無い。

## Goals / Non-Goals

**Goals:**

- 共有中・終局後の再生中のどちらからでも、残りを捨ててすぐに共有を終える。

**Non-Goals:**

- 準備中の「配信終了（残りを再生）」の動作の変更（流し切る仕様のまま）。

## Decisions

- OBSの強制停止は、obs-websocketの`TriggerHotkeyByName`で`OBSBasic.ForceStopStreaming`を発火する。OBSの画面が登録するホットキーで、キーを割り当てていなくても発火でき、OBSの「配信終了（遅延を破棄）」と同じ`ForceStopStreaming`を呼ぶ。`StopStream`の再送や`StopOutput`は遅延停止を予約し直すだけで、バッファを捨てない。
- あと卓はOBSを強制停止した後、VLCとMediaMTXを閉じて、残りが一切流れないようにする。フェーズは新しい`Aborted`とし、表示は「共有終了」に「残りを再生せずに終了しました」を添える。
- 視聴者が残りを見られなくなるため、ボタンを押したら確認を出す。
- 代替案: VLCとMediaMTXを閉じるだけにすると、OBSは配信を続けたまま再接続を繰り返し、次の「開始」が「OBSが既に配信中」で失敗するため採らない。

## Risks / Trade-offs

- [OBSがホットキー名を変える] → `ResourceNotFound`になったらエラーを表示し、VLCとMediaMTXは閉じない（OBSの画面から「配信終了（遅延を破棄）」で止められる）。名前はOBSのソース（`OBSBasic_Hotkeys.cpp`）で確認した。
