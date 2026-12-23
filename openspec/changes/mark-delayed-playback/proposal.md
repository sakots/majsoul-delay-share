## Why

Discordで共有するウィンドウを選ぶとき、VLCの再生ウィンドウと雀魂のウィンドウを取り違えると、ディレイが必要な卓を遅延なしで配信してしまう。Discordが共有しているウィンドウをアプリから知る公開の方法は無く、雀魂の共有を直接検知・阻止することはできない。そこで、選び間違いを減らし、間違えても視聴者がすぐ気付けるようにする。

## What Changes

- VLCの再生ウィンドウの名前を「あと卓 遅延済み（<遅延秒数>秒）← これを共有」にする。Discordの共有するウィンドウの一覧で、雀魂のウィンドウと見分けられるようにする。
- VLCが再生する映像の右上に、小さく「遅延済み <遅延秒数>秒」と表示する。視聴者は、この印が無い画面が流れたら生の映像だと分かる。
- OBSに取り込む元の映像には何も加えない。

## Capabilities

### New Capabilities

なし

### Modified Capabilities

- `share-session`: 再生ウィンドウの名前と、映像に重ねる遅延済みの印の要件を追加する。

## Impact

- `src/AtoTaku.Core/Vlc/VlcPlayer.cs`（VLCの起動オプション）
- `docs/usage.md`、`docs/troubleshooting.md`、`docs/architecture.md`、changelog、`Directory.Build.props`（0.3.4）
