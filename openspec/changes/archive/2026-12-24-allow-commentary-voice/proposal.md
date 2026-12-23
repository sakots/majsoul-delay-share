## Why

配信者が、遅延した対局に合わせて実況の声を乗せたい場合がある。OBSにマイクを取り込めばアプリを変えずに実現できるが、AGENTS.mdと資料が「マイクを除外する」と決めているため、できるのかどうかが読み取れない。既定の使い方（雑談はDiscordで生、OBSにはゲームの映像と音だけ）は変えずに、実況の声を乗せることもできると明記する。

## What Changes

- AGENTS.md: OBSに取り込むのは既定では雀魂の映像と音だけとし、配信者が望めばマイクを実況の声として取り込むこともできる、と改める。Discordの通話音とデスクトップ全体の音声は常に除外する。
- 仕様: あと卓はOBSの音声ソースを変更・制限しないことを要件として加える。
- 資料: `docs/setup.md`に任意の手順「実況の声を乗せる」を加え、声が2回聞こえることとOBS側のプッシュ・トゥ・トークを説明する。`docs/usage.md`の動作確認と`docs/troubleshooting.md`を合わせて直す。
- コードは変えない。

## Capabilities

### New Capabilities

なし

### Modified Capabilities

- `share-session`: OBSの音声ソースを変更しない要件を追加する。

## Impact

- `AGENTS.md`、`docs/setup.md`、`docs/usage.md`、`docs/troubleshooting.md`
- `openspec/specs/share-session/spec.md`
