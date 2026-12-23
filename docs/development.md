# 開発

## 必要なもの

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [OpenSpec](https://github.com/Fission-AI/OpenSpec) CLI（仕様と変更の管理に使います）

## ビルドとテスト

```sh
dotnet test tests/AtoTaku.Core.Tests
dotnet build AtoTaku.slnx
dotnet publish src/AtoTaku.App -c Release -r win-x64 --self-contained false
```

- LinuxでもWPFの画面をビルドできます（`EnableWindowsTargeting`）。実行はWindowsだけです。
- 画面（`AtoTaku.App`）には自動テストがありません。画面の変更はWindowsで動かして確かめます。
- publishする前に、publish先から起動したあと卓を閉じてください。動いたままだとDLLがロックされてpublishに失敗します。

## フォルダ

```text
src/AtoTaku.Core/         判定と制御（Windowsに依存しない）
  Obs/                    obs-websocketのクライアント
  MediaMtx/               MediaMTXの起動と導入
  Vlc/                    VLCの操作
src/AtoTaku.App/          WPFの画面と設定画面
tests/AtoTaku.Core.Tests/ Coreの単体テスト
openspec/specs/           仕様の正本
openspec/changes/         進行中の変更（archive/ に完了した変更）
docs/                     人が読むための資料
```

構成の詳細は[しくみ](architecture.md)を見てください。

## 開発の進め方

1. **資料を先に直す。** OpenSpecの変更（proposal・specs・design・tasks）を作り、README・`docs/`の食い違いや古い記述を直します。
2. **テストを書く。** TDDで進めます。
3. **最小限で実装する。**
4. **見直す。** 不要なコードや資料の食い違いが残っていないか確かめます。

- 後方互換やデータ移行のコードは、むやみに書きません。
- 不要になったコードや資料を消すときは、コミットに残します。
- 必要以上にテストやコードを足しません。

### OpenSpec

```sh
openspec new change "<変更名>"   # 変更を作る
openspec validate --strict        # 検証する
openspec archive "<変更名>" -y    # Windowsで確かめた後、仕様に反映してアーカイブする
```

アーカイブは、Windowsでの動作確認が済んでから行います。

## 動作確認

コードの変更をマージする前に、Windowsで確かめます。共有の流れに関わる変更では、[使い方](usage.md#動作確認)の4項目も確かめます。

## ブランチとコミット

- mainでは作業しません。変更ごとにブランチを切り、PRを作ってマージします。
- 変更や修正1つにつき、コミットを1つにします。
- コミットの形式は`<Type>: <Emoji> #<Issue Number> <Title>`です。`#<Issue Number>`は関係するissueがあるときだけ付けます。

| Type | 内容 |
| --- | --- |
| `feat` | 新しい機能 |
| `fix` | バグの修正 |
| `docs` | 資料だけの変更 |
| `style` | 空白、フォーマットなど |
| `refactor` | 仕様に影響しないコードの改善 |
| `perf` | パフォーマンスの改善 |
| `test` | テスト |
| `chore` | ビルド、補助ツール、ライブラリ |

Emojiは[gitmoji](https://gitmoji.dev/)などから選びます。

## リリース

版の番号はリポジトリ直下の`Directory.Build.props`の`Version`で管理します。

1. ブランチで`Version`を上げ、changelogに`### [YYYY/MM/DD] vX.Y.Z`の節を書いて、PRをマージします。
2. mainで`vX.Y.Z`のタグを付けてpushします。

   ```sh
   git tag vX.Y.Z
   git push origin vX.Y.Z
   ```

3. GitHub Actionsの`release`ワークフローが、テスト、タグと`Version`の一致の確認、Windows向けのpublishを行い、次のファイルを付けたリリースを作ります。リリースノートはchangelogのその版の節です。
   - `AtoTaku-vX.Y.Z-win-x64.zip`
   - `checksums.sha256`

あと卓の「更新を確認」は、このリリースのzipとチェックサムを使います。ファイル名を変えると更新できなくなるので注意してください。

## 更新履歴

利用者に見える変更をしたら、[changelog.md](../changelog.md)に追記します。

- 見出しは`### [YYYY/MM/DD] vx.x.x`で、その下に箇条書きにします。
- 「～を修正」「～の機能を追加」「～を～するようにした」の形で書きます。

## 素材

アイコン（`src/AtoTaku.App/Assets/atotaku.ico`）はオリジナルの図柄です。雀魂の公式素材やキャラクターは、利用規約と二次創作ガイドラインに触れるおそれがあるため使いません。
