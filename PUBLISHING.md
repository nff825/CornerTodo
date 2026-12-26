# 在 GitHub 网页更新并发布 CornerTodo v1.18.3

本版为 Windows「重复任务与数据保护」。修复靠边展开、重复周期、提醒及备份恢复问题，并增加并发写入保护。沿用 v1.18.2 的 Version 8 数据格式。

## 1. 找到本版文件

若本地已准备好发行包，打开 `release/v1.18.3/`，查看同一目录的 `PACKAGE-REPORT.txt` 和 `SHA256SUMS.txt`。需要从源码重新打包时，在 `VERSION` 为 `1.18.3` 的工程根目录运行以下命令。

```powershell
powershell -NoProfile -File .\Package.ps1 -Version 1.18.3
```

`CornerTodo-v1.18.3-source/` 是上传到仓库首页的源码目录。两个 ZIP 和摘要文件用于 Release 附件。使用打包生成的文件可避免公开个人待办、导出表格、关联原文件和本机路径。

## 2. 分批更新可浏览的源码

1. 打开 [CornerTodo 仓库](https://github.com/nff825/CornerTodo)，在 **Code** 页选择 `main`，回到仓库根目录。
2. 在本地打开 `release/v1.18.3/CornerTodo-v1.18.3-source/`，这样能直接看到 `src`、`docs` 等目录和 `README.md`。
3. 在仓库文件列表上方点击 **Add file → Upload files**。按下表拖入选中的文件夹或文件，每批提交后回到 **Code** 根目录，再打开新的上传页。

| 批次 | 从本地源码目录中拖入 | 提交标题示例 |
| --- | --- | --- |
| 1 | `src` 文件夹 | `Update v1.18.3 Windows source` |
| 2 | `docs` 文件夹 | `Add v1.18.3 release notes` |
| 3 | `tests`、`build` 两个文件夹 | `Update v1.18.3 tests and build files` |
| 4 | `macOS` 文件夹，以及根目录的全部文件（含 `.gitattributes`、`.gitignore`） | `Update v1.18.3 project files` |

在有改动的批次填写对应标题，选择直接提交到 `main` 并点击 **Commit changes**。若一批文件均与远端相同，核对后可跳过该次提交。浏览器每次最多上传 100 个文件，文件夹内的文件也计数。分批时从同一份展开的源码目录选取，始终保留原有层级。总文件数以打包报告为准。[GitHub 文件上传说明](https://docs.github.com/en/repositories/working-with-files/managing-files/adding-a-file-to-a-repository)

提交后检查根目录的 `VERSION` 是否显示 `1.18.3`，打开 `docs/releases/v1.18.3.md` 核对标题。若点号开头的根文件遗漏，可在原路径上传，或打开远端同名文件并编辑有变化的内容。

## 3. 创建 Windows Release

1. 从仓库首页右侧进入 **Releases → Draft a new release**。
2. 在 **Choose a tag** 填入 `v1.18.3` 并选择创建该标签，**Target** 选择刚完成源码更新的 `main`。若填写 **Previous tag**，选择 Windows 版 `v1.18.2`。
3. **Release title** 填 `CornerTodo v1.18.3｜重复任务与数据保护`。在 **Describe this release** 粘贴[本版发布说明](releases/v1.18.3.md)的正文。
4. 从本地 `release/v1.18.3/` 拖入 `CornerTodo-v1.18.3-windows-portable.zip`、`CornerTodo-v1.18.3-source.zip`、`SHA256SUMS.txt`。普通 Windows 用户下载文件名含 `windows-portable` 的包。
5. 等待附件上传完毕，核对标签、版本标题及附件名称。可以选择 **Save draft** 稍后继续。确认正式分发时点击 **Publish release**。保留先前 Windows、Mac Release 的标签和附件。[GitHub Release 管理说明](https://docs.github.com/en/repositories/releasing-projects-on-github/managing-releases-in-a-repository)

## 4. 分发前试用

1. 用临时目录测试，收起清单并拖到屏幕底端，再展开，确认能查看和操作任务。
2. 将普通待办改为指定日期重复，首期设在十天后，修改规则补选明天，核对下次日期。测试单条规则的遗漏处理不会影响其他规则。
3. 核对每日备份选择、取消和恢复。用两份独立会话测试过期存档不能覆盖新的修改。只使用测试数据。
4. 提醒用户退出旧版并单独备份整个 `Data`，v1.17.0 及更早版本无法读取 Version 8。

## 发布说明的保存规则

每个 Windows 版本都有独立文件 `docs/releases/v版本号.md`。新版本增加对应文件，并更新 [发布说明索引](RELEASE_NOTES.md) 和 `CornerTodo.Build.props` 的公开文件清单。归档保留各版本原有内容，修正历史文案时只修改该版本的说明。

集中发布多个版本时，按版本逐一核对标签、标题、正文和附件。例如补发 `v1.11.0` 时，取 `docs/releases/v1.11.0.md` 及该版本的附件。本次 `v1.18.3` 使用 `docs/releases/v1.18.3.md`。
