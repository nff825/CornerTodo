# CornerTodo · 角落待办

把待办放在 Windows 桌面一角。想记的事可以先不设期限，临近截止的事会更醒目。需要做几天的任务，随手填上完成百分比，第二天接着做。

**[下载 Windows 便携版](https://github.com/nff825/CornerTodo/releases/latest)**　·　[本版更新](docs/releases/v1.19.0.md)　·　[使用指南](docs/USAGE.md)　·　[macOS 内测](macOS/README.md)　·　[反馈问题](https://github.com/nff825/CornerTodo/issues)

## 第一次使用

1. 打开下载页，在 **Assets** 里选择文件名含 `windows-portable` 的 ZIP。当前 Windows 源码版本为 **v1.19.0**，对应 `CornerTodo-v1.19.0-windows-portable.zip`。
2. 完整解压到一个长期使用、可写入的文件夹。双击类型为「应用程序」的 **`CornerTodo.exe`**。如果打开了 XML，说明点到了 `CornerTodo.exe.config`。如果只看到源码和工程文件，请重新选择便携包。
3. 点击「添加待办」，输入事项，按 **Ctrl + Enter** 保存。只想记一笔，可以取消「设置截止日期」。完成时点左边的圆圈，双击正文可修改。

适用于 Windows 10 / 11，需 .NET Framework 4.7.2 或更新版本。便携包未签名，发布页提供 `SHA256SUMS.txt` 供核对下载文件。

## v1.19.0 界面一览

打开「⋯」即可进入日历、四象限和设置。以下图片由 Windows 版真实控件和示例数据渲染，点击可查看大图。

| 清单 · 分清已用时间和完成进度 | 菜单 · 13 个常用入口 |
| :---: | :---: |
| [<img src="docs/images/v119-panel.png" width="408" alt="桌面清单展示完成 21% 和时间 53%">](docs/images/v119-panel.png) | [<img src="docs/images/v119-menu.png" width="276" alt="图标菜单中的重复任务、数据与备份和面板行为">](docs/images/v119-menu.png) |
| **编辑 · 开始、截止与提醒** | **重复 · 每月最后一个工作日** |
| [<img src="docs/images/v119-editor.png" width="375" alt="设置提醒、跟踪进度和标为重要">](docs/images/v119-editor.png) | [<img src="docs/images/v119-repeat.png" width="330" alt="按月生成任务及预览下一次截止和提醒">](docs/images/v119-repeat.png) |
| **截止日历 · 哪天要交** | **四象限 · 先做哪件事** |
| [<img src="docs/images/v119-calendar.png" width="416" alt="按截止日期查看月历和当天的任务">](docs/images/v119-calendar.png) | [<img src="docs/images/v119-quadrants.png" width="416" alt="按重要和紧急程度分组查看任务">](docs/images/v119-quadrants.png) |

## 按自己的习惯使用

| 想做什么 | 从哪里开始 |
| --- | --- |
| 工作窗口多，想随时看到待办 | 在「显示方式」选「悬浮置顶」。想留出空间，可在「面板行为」开启「贴边自动收起」，拖到主屏右边缘。 |
| 壁纸太花，文字看不清 | 在[外观设置](docs/images/v119-appearance.png)调背景透明度、文字颜色和字号。标题、日期和紧急统计也能单独调整。 |
| 想比较几项工作的进度 | 勾选「跟踪完成进度」，点清单里的「完成」条或百分比修改。保存 100% 即完成。「时间」条只表示期限已经用掉多少。 |
| 每周交一次报告 | 勾选「重复任务」，选「按周」并指定星期。到期前需要提醒时，设置截止时刻并勾选「提醒我」。 |
| 查找资料或填季度报表 | 把文件或文件夹拖到对应任务行，程序只记录路径。在「数据与备份 → 导出待办记录」按完成日期筛选并导出 CSV。 |
| 登录后自动打开 | 在「开机自启」核对路径，选择「开启当前程序自启」。该功能默认关闭。[查看自启说明](docs/STARTUP.md) |

**重复日期怎么算？** 假设从本周三开始启用一条每周一的规则。「规则生效日」填本周三，第一期对应下周一。勾选「设置开始日期」后，显示的「按重复日期」意味着这一期从下周一开始。即使周二才补建，开始日期也仍是周一。

[查看全部用法](docs/USAGE.md)　·　[查看历史版本](docs/RELEASE_NOTES.md)　·　[下载旧界面 v1.18.3](https://github.com/nff825/CornerTodo/releases/tag/v1.18.3)

## 升级和找回待办

- **原地升级**　先选「⋯ → 退出待办」，另存整个 `Data` 文件夹。把解压后的新版程序文件复制到原目录，保留原来的 `Data`。关联的原文件需要单独保管。
- **换了文件夹，清单变空**　先在「使用说明 → 自启、备份与数据位置」核对当前存档路径。默认是程序旁的 `Data\todos.json`。从「数据与备份 → 导入旧数据」选择旧目录，核对条数后再确认。导入会替换整份清单和设置，两份记录不会合并。
- **误删或数据异常**　在「数据与备份 → 恢复历史备份」查看可恢复的日期。程序保留最近 7 个备份日期。操作前先复制现有数据目录。
- **版本兼容**　v1.19.0 沿用 v1.18.x 的 Version 8。v1.17.0 及更早的 Windows 程序、已分发的 Mac 内测程序无法读取该格式。需要回退时，请用对应版本的备份。

待办和设置保存在本地。数据文件包含任务内容和关联路径，分享源码或程序时请勿附带个人 `Data`。

## 源码与贡献

Windows 版使用 C# 与 WPF。在源码根目录打开 Windows PowerShell，运行以下命令构建并测试。

```powershell
.\Build.ps1 -Test
.\output\build\CornerTodo.exe --preview --windowed
```

[开发与测试](docs/DEVELOPMENT.md)　·　[打包与发布](docs/PUBLISHING.md)　·　[更新记录](CHANGELOG.md)　·　[MIT 许可证](LICENSE)

macOS 版独立内测，具体功能、芯片型号与下载说明见 [macOS 文档](macOS/README.md)。本次更新仅针对 Windows。
