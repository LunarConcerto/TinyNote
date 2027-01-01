# Translate TinyNote · 贡献翻译

[English source](en-US.json) · [简体中文](zh-CN.json) · [Add a language](https://github.com/LunarConcerto/TinyNote/new/main/Languages)

## Contribute in your browser

1. To fix a translation, open the JSON file for your language and click the pencil icon. For a new language, copy [en-US.json](en-US.json) and [create a file](https://github.com/LunarConcerto/TinyNote/new/main/Languages) named after the language tag, such as `fr-FR.json` or `ja-JP.json`.
2. Set `_name` to the language's own name, such as `Français`. Translate the values and keep the keys unchanged. Preserve every placeholder, including `{0}` and `{1}`. You can change their order. Save as UTF-8 JSON without comments or trailing commas.
3. Choose **Commit changes**, propose your changes on a branch or fork, and open a pull request to **main**. Mention the language and any text that needs review. GitHub checks keys, duplicate entries and placeholders. The next build after merge includes the pack automatically.

### Preview without compiling

In TinyNote v0.1.9 or later, go to **Settings → Language → Open folder**. Copy your JSON file there, exit TinyNote from the tray, reopen it and choose your language. You can preview a partial translation. Missing or invalid entries fall back to English for a new language or the bundled version for an existing one. Submit a complete file for review. Remove the local file and restart to use the bundled version again.

Use short menu labels. A “sticker” is a small desktop window. Hiding keeps a sticker in its group, deleting moves it to the recycle bin, and clearing removes the contents. A group is a collection of stickers. The default group has a translated display name. User-created names are preserved.

Optional local validation from the repository root uses Python 3 with no third-party dependencies.

```sh
python Languages/check.py
```

## 直接在 GitHub 贡献翻译

1. 修改已有翻译时，打开对应的 JSON 文件，点击铅笔图标。新增语言时，复制 [en-US.json](en-US.json) 的完整内容，点击[创建文件](https://github.com/LunarConcerto/TinyNote/new/main/Languages)，按语言标签命名，例如 `ja-JP.json`。
2. 将 `_name` 改成该语言自己的名称，例如 `日本語`。只翻译右侧的值，保留左侧键名。保留 `{0}`、`{1}` 等占位符，允许调整顺序。使用 UTF-8 JSON，不要添加注释或尾随逗号。
3. 点击 **Commit changes**，提交到分支或个人 Fork，向 **main** 创建 Pull Request。GitHub 会检查缺失和重复的键、空值及占位符。合并后，下次构建会自动包含该语言包。

### 免编译试用

在 TinyNote v0.1.9 或更高版本中打开 **设置中心 → 语言 → 打开文件夹**，放入 JSON 文件，从托盘退出软件后重新运行，选择目标语言即可。新语言缺失或无效的条目会回退到英文，同名本地语言包缺失的条目沿用内置翻译。本地可以只试译一部分，提交 PR 时请补齐全部条目。移走本地文件并重启，即可恢复内置版本。

安装版使用 `%LOCALAPPDATA%\TinyNote\Languages`，便携版使用程序旁的 `Data\Languages`。在仓库根目录执行 `python Languages/check.py` 可提前检查待提交的翻译。
