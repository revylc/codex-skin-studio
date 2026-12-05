# Codex Skin Studio

**[下载 Windows 安装包 v2.8.5 · Download for Windows · Windows 版をダウンロード][launcher]**

[简体中文](#简体中文) · [English](#english) · [日本語](#日本語)

![炸弹头悬停动效 · Bomb-head hover animation](media/bomb-head-hover.gif)

![雨中雏菊 · Daisies in the Rain · 雨の中のデイジー](media/theme-preview.gif)

[雨中雏菊 · 60 fps MP4][loop] · [吹花近景 · Close-up][closeup]

## 简体中文

Codex Skin Studio 为 Windows 上的 Microsoft Store 版 Codex 提供动态皮肤。目前收录「窗边咖啡」和「雨中雏菊」，也可以随时切回「Codex 原生」。

1. 下载并双击 EXE。若 Codex 已打开，程序会通过 Codex 自己的退出命令正常退出，随后自动重开并加载皮肤。若 Codex 询问是否退出，请在 Codex 中选择。
2. 从 2.8.5 起，登录 Windows 时会在后台恢复皮肤。恢复失败时，原因会写入 `%LOCALAPPDATA%\CodexSkinStudio\startup.log`。
3. 点击 Codex 左下角头像上方的**炸弹头图标**，即可选择皮肤、动态或静态画面，以及面板语言。更改会立即生效并自动保存。炸弹头会在鼠标悬停时开合双颚，设置面板采用 Sakuga VFX 的选择控件、手绘开关与按钮动效。

## English

Codex Skin Studio adds animated themes to the Microsoft Store version of Codex on Windows. Choose **Coffee by the Window**, **Daisies in the Rain**, or **Codex default**.

1. Download and double-click the EXE. If Codex is open, it requests a normal quit through the app menu, then reopens Codex with the theme. Respond to any quit confirmation in Codex.
2. From 2.8.5, the launcher restores the saved theme in the background at sign-in. If this fails, it records the reason in `%LOCALAPPDATA%\CodexSkinStudio\startup.log`.
3. Click the **bomb-head icon** above your avatar in the lower-left corner of Codex to choose a theme, switch between animation and a still image, or change the panel language. Settings take effect immediately and are saved automatically. The bomb head opens and closes its jaws on hover. The settings panel uses Sakuga VFX selection controls, a hand-drawn toggle, and animated buttons.

## 日本語

Codex Skin Studio は、Windows の Microsoft Store 版 Codex で使えるアニメーションスキン集です。「窓辺のコーヒー」「雨の中のデイジー」のほか、「Codex 標準」も選べます。

1. EXE をダウンロードしてダブルクリックします。Codex が起動中の場合、アプリの終了コマンドを使って終了し、テーマを適用して再起動します。終了確認が表示されたら Codex 内で選択してください。
2. 2.8.5 以降は Windows へのサインイン時にテーマをバックグラウンドで復元します。復元に失敗した場合、理由を `%LOCALAPPDATA%\CodexSkinStudio\startup.log` に記録します。
3. Codex 左下のアバターの上にある**ボムヘッド**から、スキン、アニメーションと静止画の切り替え、パネルの言語を選べます。設定はすぐに反映され、自動で保存されます。ボムヘッドはホバーすると口が開閉します。設定画面には Sakuga VFX の選択項目、手描きのスイッチ、ボタンの動きを使用しています。

---

主题会话使用仅绑定本机的调试端口，退出 Codex 后关闭。The themed session uses a loopback-only debugging port that closes when you quit Codex. テーマ使用中のデバッグポートはローカル接続専用で、Codex を終了すると閉じます。

Controls use [Sakuga VFX](https://github.com/finktheartist/sakuga-vfx), © 2026 Justin Finkelman, under the [MIT license](third-party/sakuga-vfx/LICENSE). See [third-party notices](THIRD_PARTY_NOTICES.txt).

非官方主题 · Unofficial themes · 非公式スキン

[Codex Skin Studio v2.7.0][v270] · [Reze Codex v2.6.3][v263] · [v1.1.0 Windows EXE][previous] · [v1.0.0 ZIP][legacy]

[launcher]: https://github.com/revylc/codex-skin-studio/releases/download/v2.8.5/Codex-Skin-Studio-2.8.5.exe
[loop]: https://github.com/revylc/codex-skin-studio/releases/download/v2.6.3/Reze-Daisy-v2.6.3-preview.mp4
[closeup]: https://github.com/revylc/codex-skin-studio/releases/download/v2.6.3/blowing-closeup.mp4
[v263]: https://github.com/revylc/codex-skin-studio/releases/tag/v2.6.3
[previous]: https://github.com/revylc/codex-skin-studio/releases/download/v1.1.0/Reze-Codex-Setup-v1.1.0.exe
[legacy]: https://github.com/revylc/codex-skin-studio/releases/tag/v1.0.0

[v270]: https://github.com/revylc/codex-skin-studio/releases/tag/v2.7.0
