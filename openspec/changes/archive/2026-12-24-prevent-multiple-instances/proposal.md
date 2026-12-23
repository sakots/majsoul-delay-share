## Why

あと卓を2つ起動できてしまう。2つ目で「開始」すると、同じOBSの配信設定を書き換え、MediaMTXとVLCのポートが重なり、共有中の1つ目を壊すおそれがある。設定ファイルや更新の置き換えも同じフォルダで重なる。

## What Changes

- あと卓が既に起動しているときに起動すると、「あと卓はすでに起動しています」と表示して、2つ目はすぐに終了する。1つ目には何もしない。
- 同じWindowsのユーザーの中で、置いたフォルダに関係なく1つだけにする。
- 「更新を確認」で再起動するときは、新しい版が起動できるよう、先に1つ目の起動の印を手放す。

## Capabilities

### New Capabilities

- `single-instance`: 複数起動の禁止。

### Modified Capabilities

なし

## Impact

- `src/AtoTaku.Core`（起動の印）、`src/AtoTaku.App`（起動時の確認、更新後の再起動）
- `docs/usage.md`、`docs/troubleshooting.md`、`docs/architecture.md`、changelog
