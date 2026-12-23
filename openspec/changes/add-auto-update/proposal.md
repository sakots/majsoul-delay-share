## Why

あと卓の新しい版を使うには、利用者が自分でビルドするか、ファイルを手で置き換える必要がある。配布用のリリースも無い。ボタン1つで新しい版を確かめ、ダウンロードして、再起動で適用できるようにし、あわせてGitHubのリリースで配布を始める。

## What Changes

- メイン画面に「更新を確認」ボタンを追加する。GitHubの最新リリースと今の版を比べ、新しい版があれば変更内容を見せて確認を取る。
- 承諾されたら、Windows版のzipをダウンロードしてSHA-256のチェックサムと照合し、アプリのファイルを置き換えて再起動する。`settings.json`と`tools\`は残す。
- 失敗したときは理由を表示し、今の版のまま動かし続ける。
- 共有中（準備中・共有OK・中断・終局後の再生中）は「更新を確認」を押せない。
- 画面のタイトルに今の版を表示する。
- タグ（`vX.Y.Z`）をpushすると、GitHub Actionsでテスト・ビルドし、zipとチェックサムを付けたリリースを作る。リリースノートはchangelogの該当する版から作る。
- 最初のリリースとしてv0.3.0を出す。

## Capabilities

### New Capabilities

- `app-update`: 更新の確認、ダウンロードと検証、適用と再起動、失敗時の扱い。

### Modified Capabilities

なし

## Impact

- `src/AtoTaku.Core`: 更新の確認・ダウンロード・適用。GitHubからのダウンロードとチェックサムの照合をMediaMTXの導入と共通にする。
- `src/AtoTaku.App`: 「更新を確認」ボタン、タイトルの版表示、起動時の古いファイルの削除、再起動。
- `Directory.Build.props`（版の番号）、`.github/workflows/release.yml`（リリース）
- `docs/`（入手・更新・リリースの手順）、README、changelog
