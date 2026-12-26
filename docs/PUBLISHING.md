# 在 GitHub 网页更新并发布 CornerTodo v1.13.0

本版为 Windows「截止日期与记录导出」。更新内容包括清单显示星期、2027 年中国大陆节假日与调休上班标注，以及按实际完成日期导出 CSV。待办数据继续使用与 Windows v1.12.0 相同的 Version 6 格式。

## 1. 找到本版文件

若本地已准备好发行包，打开 `release/v1.13.0/`，查看同一目录的 `PACKAGE-REPORT.txt` 和 `SHA256SUMS.txt`。需要从源码重新打包时，在 `VERSION` 为 `1.13.0` 的工程根目录执行：

```powershell
powershell -NoProfile -File .\Package.ps1 -Version 1.13.0
```

`CornerTodo-v1.13.0-source/` 是上传到仓库首页的源码目录。两个 ZIP 和摘要文件用于 Release 附件。使用打包生成的文件可避免公开个人待办、导出表格、关联原文件和本机路径。

## 2. 分三批更新可浏览的源码

1. 打开 [CornerTodo 仓库](https://github.com/nff825/CornerTodo)，在 **Code** 页选择 `main`，回到仓库根目录。
2. 在本地打开 `release/v1.13.0/CornerTodo-v1.13.0-source/`，这样能直接看到 `src`、`docs` 等目录和 `README.md`。
3. 在仓库文件列表上方点击 **Add file → Upload files**。按下表拖入选中的文件夹或文件，每批提交后回到 **Code** 根目录，再打开新的上传页。

| 批次 | 从本地源码目录中拖入 | 提交标题示例 |
| --- | --- | --- |
| 1 | `src`、`docs` 两个文件夹 | `Update v1.13.0 source and docs` |
| 2 | `tests`、`build` 两个文件夹 | `Update v1.13.0 tests and build files` |
| 3 | `macOS` 文件夹，以及根目录的全部文件（含 `.gitattributes`、`.gitignore`） | `Update v1.13.0 project files` |

在有改动的批次填写对应标题，选择直接提交到 `main` 并点击 **Commit changes**。若一批文件均与远端相同，核对后可跳过该次提交。浏览器每次最多上传 100 个文件，文件夹内的文件也计数；分批时从同一份展开的源码目录选取，始终保留原有层级。总文件数以打包报告为准。[GitHub 文件上传说明](https://docs.github.com/en/repositories/working-with-files/managing-files/adding-a-file-to-a-repository)

提交后检查根目录的 `VERSION` 是否显示 `1.13.0`，打开 `docs/releases/v1.13.0.md` 核对标题。若点号开头的根文件遗漏，可在原路径上传，或打开远端同名文件并编辑有变化的内容。

## 3. 创建 Windows Release

1. 从仓库首页右侧进入 **Releases → Draft a new release**。
2. 在 **Choose a tag** 填入 `v1.13.0` 并选择创建该标签，**Target** 选择刚完成源码更新的 `main`。若填写 **Previous tag**，选择 Windows 版 `v1.12.0`。
3. **Release title** 填 `CornerTodo v1.13.0｜截止日期与记录导出`。在 **Describe this release** 粘贴[本版发布说明](releases/v1.13.0.md)的正文。
4. 从本地 `release/v1.13.0/` 拖入三个附件：`CornerTodo-v1.13.0-windows-portable.zip`、`CornerTodo-v1.13.0-source.zip`、`SHA256SUMS.txt`。普通 Windows 用户下载文件名含 `windows-portable` 的包。
5. 等待附件上传完毕，核对标签、版本标题及附件名称。可以选择 **Save draft** 稍后继续；确认正式分发时点击 **Publish release**。保留先前 Windows、Mac Release 的标签和附件。[GitHub Release 管理说明](https://docs.github.com/en/repositories/releasing-projects-on-github/managing-releases-in-a-repository)

## 4. 分发前试用

用独立示例数据打开 Windows 程序，查看 2027 年 2 月 5 日（周五、除夕）和 14 日（周日、补班）的标记。用一条跨季度完成的事项验证导出按实际完成日期归入对应季度。打开「导出待办记录…」，通过系统保存窗口导出，再用 Excel 或 WPS 核对中文、多行备注和日期。给旧用户的升级说明提醒先备份整个 `Data`；CSV 用于报表，恢复待办和设置仍使用 `Data` 备份。

## 发布说明的保存规则

每个 Windows 版本都有独立文件 `docs/releases/v版本号.md`。新版本增加对应文件，并更新 [发布说明索引](RELEASE_NOTES.md) 和 `CornerTodo.Build.props` 的公开文件清单。归档保留各版本原有内容，修正历史文案时只修改该版本的说明。

集中发布多个版本时，按版本逐一核对标签、标题、正文和附件。例如补发 `v1.11.0` 时，取 `docs/releases/v1.11.0.md` 及该版本的附件；本次 `v1.13.0` 使用 `docs/releases/v1.13.0.md`。
