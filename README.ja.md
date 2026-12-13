[English](README.md)

# PiloSync

Windows 11 向けの常駐アプリです。純正 HotSync Manager の代わりに、複数台の Palm OS 端末へのアプリインストールと端末バックアップを行います。

シリアル変換アダプタ、Palm USB、Handspring USB のクレードルを同時接続したまま利用できます。予定表やアドレス帳の同期、写真のインポートは対象外です。純正 HotSync Manager はアンインストールせず自動起動だけを止めるため、いつでも元に戻せます。画面の表示言語は Windows の設定に合わせて日本語か英語になります。

## 導入手順

1. [GitHub Releases](https://github.com/zeusu-sato/PiloSync/releases/latest) から最新の `PiloSync-Setup-*.exe` をダウンロードして実行します。管理者権限や追加ランタイムの導入は不要です。
2. 純正 HotSync Manager が起動中なら、通知領域のアイコンから終了します。
3. 導入後は通知領域に PiloSync のアイコンが表示され、次回からはサインイン時に自動起動します。以後は GitHub Releases から自動アップデートされます。

端末へアプリを入れるときは、通知領域のアイコンを右クリックして「端末にインストール…」を選ぶか、これまで通り各アカウントの `Install` フォルダに `.prc`・`.pdb`・`.pqa` を置いて HotSync ボタンを押します。

## 対応機種

動作環境は 64 ビット版 Windows 11 です。USB クレードルは導入済みの Palm・Handspring 用 USB ドライバーを使います。

### 動作確認済み

- Palm: Z22, Vx, IIIc, m130, m515, Tungsten C
- Handspring: Visor Deluxe, Visor Platinum, Visor Prism

### 未確認

- Palm: m100

## 純正 HotSync Manager に戻す方法

PiloSync は純正 HotSync Manager を削除しません。バックアップやアカウント情報も残ります。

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
