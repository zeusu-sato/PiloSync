[English](README.md)

# PiloSync

Windows 11 向けの常駐アプリです。純正 HotSync Manager の代わりに、複数台の Palm OS 端末へのアプリインストールと端末バックアップを行います。

シリアル変換アダプタ、Palm USB、Handspring USB のクレードルを同時接続したまま利用できます。予定表やアドレス帳の同期、写真のインポートは対象外です。純正 HotSync Manager がなくても動作します。純正が入っている PC では、アンインストールせず自動起動だけを止めるため、いつでも元に戻せます。画面の表示言語は Windows の設定に合わせて日本語か英語になります。

## 導入手順

1. [GitHub Releases](https://github.com/zeusu-sato/PiloSync/releases/latest) から最新の `PiloSync-Setup-*.exe` をダウンロードして実行します。管理者権限や追加ランタイムの導入は不要です。
2. 純正 HotSync Manager が起動中なら、通知領域のアイコンから終了します。
3. 導入後は通知領域に PiloSync のアイコンが表示され、次回からはサインイン時に自動起動します。以後は GitHub Releases から自動アップデートされます。
4. USB クレードルを使う場合、Palm USB ドライバーがなければ Setup の最後の画面と通知で導入を案内します。詳しくは [USB ドライバー](#usb-ドライバー) を参照してください。

端末へアプリを入れるときは、通知領域のアイコンを右クリックして「端末にインストール…」を選ぶか、これまで通り各アカウントの `Install` フォルダに `.prc`・`.pdb`・`.pqa` を置いて HotSync ボタンを押します。

## 対応機種

動作環境は 64 ビット版 Windows 11 です。USB クレードルには Palm USB ドライバーが必要です。

### 動作確認済み

- Palm: Z22, Vx, IIIc, m130, m515, Tungsten C
- Handspring: Visor Deluxe, Visor Platinum, Visor Prism

### 未確認

- Palm: m100

## macOS 版

Apple シリコン向けの macOS 版は開発中です。コマンド版のみで、実機での動作は未確認です。

## USB ドライバー

Palm・Handspring の USB クレードルには、ACEECA 製の 64 ビット版 Palm USB ドライバーが必要です。ふつうは Palm Desktop と一緒に入ります。シリアル接続には不要です。

Windows のメモリ整合性がオンの場合、このドライバーは読み込めません。PiloSync が設定画面を案内します。

ドライバーがない PC で HotSync ボタンを押すと、PiloSync が通知を表示します。通知をクリックするか、通知領域メニューの「USB ドライバーの導入」を選び、Windows の確認画面で「はい」を押すと、PiloSync が PalmDB からドライバーを取得し、内容を照合してから導入します。導入後にもう一度 HotSync ボタンを押してください。

自動で導入できない場合は、[PalmDB](https://palmdb.net/aceeca-usb-drivers) から `DVR_WINX64_USB_GN4-GN5_20110322.zip` をダウンロードして展開し、`AceecaUSBDx64.inf` を右クリックして「その他のオプションを確認」→「インストール」を選びます。

ドライバーは ACEECA のソフトウェアのため、PiloSync には同梱していません。

## 純正 HotSync Manager に戻す方法

純正 HotSync Manager が入っている PC では、PiloSync はそれを削除しません。バックアップやアカウント情報も残ります。

- **完全に純正へ戻す**: Windows の「設定」→「アプリ」→「インストールされているアプリ」から PiloSync をアンインストールします。PiloSync が止めていた純正 HotSync Manager の自動起動も復元されます。タスクマネージャーのスタートアップ アプリで手動無効化した項目がある場合は、そこで有効に戻します。
- **一時的に純正を使う**: 通知領域の PiloSync アイコンを右クリックして「一時停止」または「終了」を選び、純正 HotSync Manager を起動します。

## バックアップとアカウントの保存先

通知領域の PiloSync アイコンを右クリックして「保存先のフォルダを開く」を選ぶと、現在の保存先が開きます。

- **純正 Palm Desktop を利用済みの場合**: 既存の保存先をそのまま使います。アカウント一覧の `users.dat` や各端末の `Install`・`Backup` フォルダはそのまま引き継がれます。
- **Palm Desktop 未導入の場合**: 初回起動時に `%LOCALAPPDATA%\PiloSync\Palm OS Desktop` が作成され、`users.dat` と各端末の `Backup`・`Backup Archive`・`Install` フォルダがここに保存されます。
- **ログと設定**: `%LOCALAPPDATA%\PiloSync` に保存されます。ログは `%LOCALAPPDATA%\PiloSync\Logs` にあり、通知領域メニューの「ログを開く」からも確認できます。

PiloSync をアンインストールしても、バックアップとアカウント情報は削除されません。

## ライセンス

[MIT License](LICENSE)
