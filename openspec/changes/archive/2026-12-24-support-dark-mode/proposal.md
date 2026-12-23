## Why

Windows 11をダークモードにしていても、あと卓の画面は白いまま表示される。暗い部屋で対局しながら使うとまぶしく、他のアプリとも見た目がそろわない。

## What Changes

- メイン画面と設定画面を、Windowsのアプリモード（ライト・ダーク）に合わせて表示する。あと卓を起動したままWindowsの設定を切り替えても追従する。
- 入力欄やボタンなどをWindows 11の見た目（Fluent）にそろえる。
- 状態の表示（準備中・共有OKなど）の色分けは、どちらのモードでも同じ色のままにする。
- Windowsの標準のメッセージボックス（確認やエラー）はWindowsが描くため、ダークモードにはならない。

## Capabilities

### New Capabilities

- `appearance`: Windowsのライト・ダークモードへの追従。

### Modified Capabilities

なし

## Impact

- `src/AtoTaku.App`（`App.xaml`、`MainWindow.xaml`、`SettingsWindow.xaml`）
- `docs/usage.md`、`docs/architecture.md`、changelog、`Directory.Build.props`（0.3.3）
