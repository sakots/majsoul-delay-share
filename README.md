# majsoul-delay-share あと卓

![Last commit](https://img.shields.io/github/last-commit/sakots/majsoul-delay-share)
![version](https://img.shields.io/github/v/release/sakots/majsoul-delay-share)
![Downloads](https://img.shields.io/github/downloads/sakots/majsoul-delay-share/total)
![License](https://img.shields.io/github/license/sakots/majsoul-delay-share)

![アプリ起動イメージ](images/appImage.png)

あと卓は、Discordでボイチャに入りながら王座の間などを共有（300秒のディレイが必要）するためのツールです。

## しくみ

```text
OBS（雀魂のウィンドウ＋雀魂アプリの音声。配信遅延300秒以上）
  └─ RTMP → MediaMTX（このPC内）→ VLC（再生ウィンドウ）→ Discordで画面共有
```

- 映像とゲーム音はOBSの配信遅延で同じように遅れるため、同期したまま届きます。
- あと卓は、MediaMTXとVLCの起動、OBSの遅延と配信先の設定、配信の開始と終了、状態の表示を行います。
- VLCが遅延済みの映像を再生していることを確認できたときだけ「共有OK」と表示します。
- 雑談はDiscordのプッシュ・トゥ・トークでそのまま話します。声はOBSに取り込まないので、5分後に共有音声から繰り返し聞こえることはありません。

## 必要なもの

- Windows 10 / 11 と [.NET 10 デスクトップランタイム](https://dotnet.microsoft.com/download/dotnet/10.0)
- [OBS Studio](https://obsproject.com/) 28以降
- [MediaMTX](https://github.com/bluenviron/mediamtx)（あと卓の設定画面から導入できます）
- [VLC media player](https://www.videolan.org/vlc/) 3.x

## 資料

| 資料 | 内容 |
| --- | --- |
| [準備](docs/setup.md) | 必要なソフト、OBSの設定、あと卓の設定 |
| [使い方](docs/usage.md) | 共有の始め方と終え方、画面の表示の意味、動作確認 |
| [困ったときは](docs/troubleshooting.md) | よく出るエラーと直し方 |
| [しくみ](docs/architecture.md) | 構成、状態の移り変わり、設計で決めたこと（開発する人向け） |
| [開発](docs/development.md) | ビルドとテスト、開発の進め方、コミットの書き方（開発する人向け） |

## 更新履歴

[changelog.md](changelog.md)を参照してください。
