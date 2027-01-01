# <img src="TinyNote/TinyNote.svg" width="48" height="48" align="center" alt=""> TinyNote

[![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4)](#运行环境)
[![.NET](https://img.shields.io/badge/.NET-10-512BD4)](https://dotnet.microsoft.com/download/dotnet/10.0)
[![License: MIT](https://img.shields.io/badge/License-MIT-238636)](LICENSE)

TinyNote 是一款常驻 Windows 系统托盘的桌面贴纸应用。把临时笔记、待办清单和草图贴在手边，双击即可编辑。贴纸没有工具栏，右键即可打开操作菜单。

**Languages** · [English](Languages/en-US.json) · [简体中文](Languages/zh-CN.json) · [Help translate TinyNote on GitHub](Languages/README.md)

## 三种贴纸

| 类型 | 用法 |
| --- | --- |
| **记事本** | 默认显示行横线，可输入文字、插入或粘贴图片。文字随窗口宽度换行，也可以锁定排版宽度或行高。 |
| **Todo** | 新建时直接输入第一项，按回车在当前项下方新增待办，空白项按退格键即可删除。点击方框即可完成或取消完成。默认满 24 小时后自动归档，可在设置中心调整时长、搜索和恢复。 |
| **绘图板** | 自由放置文字和图片，用画笔或直线绘制，用选择工具移动对象，用橡皮擦除笔迹。 |

每张贴纸可独立设置置顶、背景色和不透明度。默认使用系统毛玻璃，系统不支持时回退为半透明背景。

## 运行环境

前往 [Releases](https://github.com/LunarConcerto/TinyNote/releases) 下载 Windows AMD64 版本。两个版本都包含 .NET 运行时，切换版本前请先退出正在运行的 TinyNote。

| 下载文件 | 使用方式 | 数据目录 |
| --- | --- | --- |
| `*-setup.msi` | 使用管理员权限安装，从开始菜单打开 | `%LOCALAPPDATA%\TinyNote` |
| `*-portable.zip` | 解压到可写文件夹，保留 `portable.flag`，运行 `TinyNote.exe` | 程序旁的 `Data` 文件夹 |

升级便携版时先退出应用并备份 `Data`，再将新版本解压到原目录。安装版和便携版的数据相互独立。

目标平台为 Windows 10 和 Windows 11。当前试用版已在 Windows 11 x64 上进行自动化冒烟测试，Windows 10 实机及多显示器混合缩放仍待验证。

从源码运行需要 [Git](https://git-scm.com/downloads/win) 和 [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)。在 PowerShell 中执行以下命令。

```powershell
git clone https://github.com/LunarConcerto/TinyNote.git
cd TinyNote
dotnet run --project TinyNote -c Release
```

## 第一次使用

首次启动会打开一张空白记事本。右键任务栏通知区域的 TinyNote 图标，选择 **新建**，或双击托盘图标直接创建记事本。

| 操作 | 效果 |
| --- | --- |
| 按住内容拖动 | 浏览时移动贴纸 |
| 拖动边缘或角落 | 调整贴纸大小 |
| 单击贴纸 | 蓝光描边表示选中，点击其他位置取消选中 |
| 在选中的贴纸上滚动滚轮 | 以鼠标为中心等比缩放贴纸和内容，范围 50% 至 300% |
| 双击内容或选中后按 `Enter` | 进入编辑模式 |
| 右键贴纸 | 插入图片、锁定排版、添加待办或切换绘图工具 |
| 右键 → 贴纸外观 | 只调整这张贴纸的置顶、毛玻璃、背景色和不透明度 |
| 按 `Esc`、右键选择「完成编辑」或切换到其他窗口 | 保存并退出编辑 |
| 浏览时按 `Esc` 或右键 → 收起贴纸 | 隐藏贴纸，可在「设置中心 → 贴纸管理」重新打开 |
| 浏览时按 `Delete` 或右键 → 删除贴纸 | 移入回收站。未编辑的空贴纸直接移入，其他贴纸先询问确认 |
| 右键 → 清空 | 清空当前内容，保留已归档待办。退出应用或继续修改内容前可按 `Ctrl+Z` 撤销清空 |

删除空待办后，光标会回到上一项末尾。若删除的是首项，光标移至下一项。删除最后一项后，双击空白贴纸可重新输入。

### 编辑图片

绘图板进入编辑后，右键选择「图片」。单击空白处插入图片，悬停在已有图片上会显示虚线轮廓，单击即可选中。记事本进入编辑后可以直接选中图片。

- 拖动图片内部可移动图片。绘图板可自由定位，记事本显示插入线，松开后图片会在新位置随正文排版。
- 拖动选中框的边缘或角点可以调整大小，按住 `Ctrl` 可保持拖动前的宽高比。
- 编辑时按 `Delete` 只移除选中的图片。点击其他位置或退出编辑可取消选择。

### 贴纸组

桌面一次只显示一个贴纸组。第一次启动时选中「默认」，旧版贴纸也会自动归入这个组。之后重启会回到上次选中的组。

- **新建组**　右键贴纸，选择「移动到贴纸组 → 新建贴纸组…」，输入名称后点击「创建并移动」。当前组保持不变，移走的贴纸立即隐藏。
- **移动贴纸**　在同一菜单选择已有组。勾号标记贴纸当前所属的组。
- **切换组**　右键系统托盘中的 TinyNote 图标，展开「贴纸组」并选择目标组。新建的记事本、Todo 和绘图板都归入当前组，热键新建也一样。

- **收起全部 / 显示全部**　托盘操作仅作用于桌面当前组。有贴纸可见时可收起全部，全部收起后可一键显示本组所有贴纸，包括此前逐张收起的贴纸。
- **浏览其他组**　在「设置中心 → 贴纸管理」用「当前组」下拉框筛选列表。浏览时不切换桌面，也不改变新贴纸的归属。

切组会保存当前编辑和窗口布局。手动收起的贴纸在切回时仍保持收起。可以在「设置中心 → 贴纸管理」查看各贴纸所属的组，点击「切换并打开」前往其他组。

### 设置中心

右键托盘图标打开设置中心。左侧导航可以切换以下页面。

| 页面 | 常用操作 |
| --- | --- |
| 贴纸管理 | 新建、定位和重新打开收起的贴纸 |
| 贴纸外观 | 设置所有新贴纸的初始外观，不影响已有贴纸 |
| 贴纸字体 | 预览系统已安装的字体，设置全局字体或为记事本、Todo、绘图板分别指定字体 |
| 归档记录 | 修改归档时间，搜索、筛选和恢复待办 |
| 回收站 | 还原到原贴纸组或彻底删除。删除满 30 天后自动清理，应用关闭期间到期的项目在下次启动时清理 |
| 热键设置 | 按场景配置全局热键、贴纸操作和 Todo 快捷键，查看系统与编辑器的固定快捷键 |
| 系统设置 | 设置当前 Windows 用户登录时是否自动启动，选择恢复贴纸或仅启动到托盘 |
| 语言 | 跟随系统、切换简体中文或英语、试用本地语言包 |
| 关于 | 查看版本、作者、MIT 许可、项目主页和反馈入口 |

全局热键默认留空。点击「未设置」，按住 Ctrl 或 Alt，再按字母、数字或 F1–F11，可同时按住 Shift。按 Esc 取消录制，「清除」解除绑定。TinyNote 在托盘运行时热键全局生效，退出后释放。若新组合已被占用，原来的热键会保留。

贴纸浏览、编辑、撤销清空和 Todo 操作使用独立的局部快捷键。点击按键框可重新录制，点击「重置」恢复默认值。不同场景可复用同一按键，例如浏览时按 Enter 进入编辑，编辑 Todo 时按 Enter 新增一项。标有「固定」的列表仅供查阅。

### 开机自启

在「设置中心 → 系统设置」开启「开机自启」。默认关闭，开启后 TinyNote 会在当前用户的 Windows 启动文件夹中创建快捷方式。登录时默认恢复上次可见的贴纸，也可以选择「仅启动到托盘」，之后从托盘菜单选择「显示全部」。仅启动到托盘会保留原有布局和收起状态，手动启动仍会恢复上次可见的贴纸。

如果 Windows 禁用了启动项，可从本页打开 Windows 的「启动应用」检查。卸载或移动便携版前请关闭开机自启，移动后在新位置重新开启。

### 贴纸字体

更改字体后，已有和新建的贴纸都会立即应用新字体。各类型默认「跟随全局」，单独选择字体后可以随时切回。全局选择「系统默认」即可恢复系统字体。下拉列表显示字体名称和中英文样例，支持输入字体名称的开头快速定位。

### 待办归档

勾选时开始计时，取消勾选会清除计时。再次勾选后重新计算。运行时每 15 秒检查一次，启动和唤醒时补查已到期的条目。修改等待时长会影响所有尚未归档的条目。

在 **设置中心 → 归档记录** 中，可按来源贴纸筛选或搜索文字。恢复后，条目会以未完成状态回到原贴纸。

### 本地数据与备份

TinyNote 离线可用，无需账号。内容、窗口布局和设置保存在数据目录下的 `notes.db`，插入的图片会复制到同目录下的 `Assets` 文件夹。当前版本未启用云同步。

> [!TIP]
> 备份前请从托盘菜单退出 TinyNote，再复制整个数据目录。只复制数据库会遗漏图片。

## 开发与测试

项目使用 C#、WPF 和 SQLite。桌面端代码位于 [TinyNote](TinyNote/)，自动化冒烟测试位于 [TinyNote.Tests](TinyNote.Tests/)。

```powershell
dotnet build TinyNote.slnx -c Release
dotnet run --project TinyNote.Tests -c Release
```

测试会短暂打开托盘菜单和贴纸窗口，使用独立的临时数据库。请在有交互式桌面的 Windows 环境运行。

### 发布 Windows x64 单文件版本

```powershell
dotnet publish TinyNote -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None `
  -o dist/win-x64
```

生成的 `dist\win-x64\TinyNote.exe` 已包含运行时，可直接在目标电脑上运行。

### 手动发布 GitHub Release

1. 进入 [Actions → Release Windows AMD64](https://github.com/LunarConcerto/TinyNote/actions/workflows/release.yml)，点击 **Run workflow**。
2. 选择要发布的分支，填写未使用的三段版本号，例如 `1.0.0`。工作流自动添加 `v` 前缀。
3. 保持「仅验证」未勾选，点击 **Run workflow**。构建、测试和文件校验通过后，工作流为本次提交创建正式 Release，并上传 MSI、便携 ZIP 和 `SHA256SUMS.txt`。

勾选「仅验证」可试跑打包流程，从运行页面下载保留 7 天的构建产物，不创建标签或 Release。普通推送、合并及推送标签均不会触发此工作流。

在 Windows x64 上也可用 PowerShell 7.4 或更新版本运行 `./packaging/package.ps1 -Version 1.0.0`，在 `dist/release/1.0.0/` 查看产物。版本号各段的范围依次为 0–255、0–255、0–65534。

## 贡献翻译

在「设置中心 → 语言」切换界面语言，立即生效。默认跟随 Windows 显示语言，中文使用简体中文，其他没有匹配语言包的系统使用英语。切换时保留已有贴纸内容、名称及自定义组名。

可以直接在 GitHub 编辑 [简体中文](Languages/zh-CN.json) 和 [英文](Languages/en-US.json)，也可以[新增语言包](https://github.com/LunarConcerto/TinyNote/new/main/Languages)。每种语言只需一个 JSON 文件，合并后会随下次构建自动打包。[查看中英文贡献指南](Languages/README.md)。

## 反馈与许可

欢迎通过 [Issues](https://github.com/LunarConcerto/TinyNote/issues) 报告问题。涉及窗口或毛玻璃显示时，请附上 Windows 版本、显示缩放比例和复现步骤。

本项目采用 [MIT License](LICENSE)。
