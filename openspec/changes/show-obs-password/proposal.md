## Why

設定画面のOBSのWebSocketのパスワードは伏せ字でしか表示されず、入力が正しいか確かめられない。パスワードが違うと開始できないため、打ち間違いに気付けるようにする。

## What Changes

- 設定画面のパスワード欄の横に「表示」ボタンを置き、押すと伏せ字を外して文字で見せる。もう一度押す（「隠す」）と伏せ字に戻す。
- 開いた直後は伏せ字にする。表示中に書き換えても、そのまま保存できる。

## Capabilities

### New Capabilities

なし

### Modified Capabilities

- `app-settings`: パスワードを表示して確かめられる要件を追加する。

## Impact

- `src/AtoTaku.App/SettingsWindow.xaml`・`SettingsWindow.xaml.cs`
- `docs/setup.md`、changelog
