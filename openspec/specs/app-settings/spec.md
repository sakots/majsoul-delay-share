# app-settings Specification

## Purpose
配信者が`settings.json`を手で編集せずに、あと卓の設定を画面から確認・変更・保存できるようにする。

## Requirements

### Requirement: 設定画面で全項目を変更できる
システムは設定画面で、OBSのWebSocketのホスト・ポート・パスワード、遅延秒数、MediaMTXとVLCの場所、ストリームキー、RTMP・RTSP・MediaMTX API・VLC HTTPの各ポートを表示し、変更できなければならない（SHALL）。MediaMTXとVLCの場所はファイル選択でも指定できる。

#### Scenario: 設定画面を開く
- **WHEN** 停止中に「設定」を押す
- **THEN** `settings.json`の現在の値が入った設定画面が開く

### Requirement: 保存した設定は次の開始から使う
設定画面で保存した内容は`settings.json`に書き込み、次の「開始」から使わなければならない（SHALL）。キャンセルしたときは何も書き込まない。

#### Scenario: 保存する
- **WHEN** 遅延秒数を360に変えて保存し、「開始」を押す
- **THEN** `settings.json`の遅延秒数が360になり、OBSの配信遅延が360秒に設定される

#### Scenario: キャンセルする
- **WHEN** 値を変えてからキャンセルする
- **THEN** `settings.json`は変わらない

### Requirement: 不正な設定は保存しない
システムは、次のいずれかに当たる設定を保存してはならない（MUST NOT）。保存せずに理由を表示する。遅延秒数が300未満、ポートが数値でないか1〜65535の範囲外、RTMP・RTSP・MediaMTX API・VLC HTTPのポートが互いに重複するかMediaMTXが内部で使う8000・8001と重複する、OBSのホストが空か不正、ストリームキーに使えない文字がある。

#### Scenario: ポートが重複している
- **WHEN** RTSPのポートとVLC HTTPのポートを同じ番号にして保存する
- **THEN** 保存せず、ポートが重複していることを表示する

#### Scenario: ポートが数値でない
- **WHEN** RTMPのポートに「abc」と入力して保存する
- **THEN** 保存せず、RTMPのポートを数値にするよう表示する

### Requirement: 共有中は設定を変更できない
共有中（準備中・共有OK・中断・終局後の再生中）は、システムは設定画面を開けないようにしなければならない（SHALL）。

#### Scenario: 共有中
- **WHEN** 共有OKの状態である
- **THEN** 「設定」ボタンは押せない
