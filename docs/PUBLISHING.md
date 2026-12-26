# 在 GitHub 网页更新并发布 CornerTodo v1.19.0

本版为 Windows「界面与交互优化」。存档沿用 Version 8。建议按**核对发行包 → 在分支上传并修复目录 → 合并并复查 → 发布**的顺序操作。保留 [v1.18.3 旧界面版本](https://github.com/nff825/CornerTodo/releases/tag/v1.18.3) 的标签、正文和附件。

## 1. 准备同一批发行文件

打开本地 `release/v1.19.0/`。已准备好本版发行包时，直接核对下表。需要重新打包时，确认根目录 `VERSION` 为 `1.19.0`，在工程根目录运行以下命令。

```powershell
powershell -NoProfile -File .\Package.ps1 -Version 1.19.0
```

| 文件或目录 | 用法 |
| --- | --- |
| `CornerTodo-v1.19.0-source/` | 展开的干净源码。进入目录后可直接看到 `README.md`、`src/`、`docs/`。从这里选取上传到 Code 页的文件 |
| `CornerTodo-v1.19.0-windows-portable.zip` | Windows 用户下载的便携版 |
| `CornerTodo-v1.19.0-source.zip` | 与本次打包对应的源码压缩包 |
| `SHA256SUMS.txt` | 两个 ZIP 的 SHA-256 摘要，与两个 ZIP 一起上传至 Release |
| `PACKAGE-REPORT.txt` | 本地检查构建、测试、归档文件与文件版本的报告，留在本地 |

确认报告中版本为 `v1.19.0`、EXE 文件版本为 `1.19.0.0`，干净构建、测试和两个归档检查均显示 `PASS`。从项目根目录运行以下只读检查，逐个核对 ZIP。重新打包后用同一批新文件重新核对。

```powershell
$dir = '.\release\v1.19.0'
$checks = Get-Content -LiteralPath (Join-Path $dir 'SHA256SUMS.txt')
foreach ($suffix in 'source', 'windows-portable') {
    $file = "CornerTodo-v1.19.0-$suffix.zip"
    $hash = (Get-FileHash -LiteralPath (Join-Path $dir $file) -Algorithm SHA256 -ErrorAction Stop).Hash
    if ($checks -notcontains "$hash  $file") { throw "摘要不匹配 $file" }
    Write-Output "通过 $file"
}
```

## 2. 按 GitHub 当前文件树准备增量

1. 打开 [CornerTodo 仓库](https://github.com/nff825/CornerTodo)，从 **Code** 页确认当前分支为 `main`，记下最新提交。用 **Code → Download ZIP** 下载当前分支，解压到独立目录。该副本只用于比较。
2. 将解压后含 `README.md` 的仓库根目录与本次 `CornerTodo-v1.19.0-source/` 按**相对路径和内容**比较，可使用文件夹比较工具。仅比较本地两个历史版本会漏掉线上错位或缺失的文件。文本差异先排除换行符变化。
3. 分别列出「新增或更新」和「待核对的旧路径」。第一份用于上传。第二份逐个确认旧路径、改名和远端独立改动，保留仍有用途的文件。若比较后 `main` 有新提交，合并前再核对这些改动。
4. 建议从该 `main` 创建 `update-v1.19.0` 分支，将各批上传和目录整理放在同一分支，检查后通过 Pull Request 合入 `main`。

**本次需要特别检查** `src/UI/MainWindow.Menu.cs`、`src/UI/MenuDesign.cs`、`src/UI/PanelDialogs.cs`、`src/UI/EditorStyles.cs` 和根目录的 `CornerTodo.Build.props`。同时检查 `VERSION`、`src/App/AssemblyInfo.cs`、测试、首页引用的图片和历史说明。以实际差异为准。不要上传本地工程根目录、外层 `CornerTodo-v1.19.0-source` 文件夹、`Data`、个人文件、`dist`、`output`、`release` 或 `archive`。

## 3. 分批上传并修复目录层级

在目标分支进入表中指定目录，点击 **Add file → Upload files**。只拖入该目录下有变化的文件，或保留了完整相对层级的增量文件夹。每次核对待提交路径和分支，再填写提交标题并点击 **Commit changes**。网页单次最多 100 个文件，单个文件上限 25 MiB。文件夹内的文件也计数，批次过大时进入下一级目录再分批上传。[GitHub 文件上传说明](https://docs.github.com/en/repositories/working-with-files/managing-files/adding-a-file-to-a-repository)

| 网页当前目录 | 本地应拖入的内容 | 提交标题示例 |
| --- | --- | --- |
| 仓库根目录 | 保留层级的 `src/`、`tests/` 变更，按需拆批 | `Update Windows UI and tests for v1.19.0` |
| 仓库根目录 | **带外层目录的 `docs/`**，或改用下三行分批 | `Restore docs layout and update release notes` |
| `docs/images/` | 该目录内的图片文件 | `Update Windows screenshots` |
| `docs/releases/` | `v1.19.0.md` 及缺失或需修正的历史版本说明 | `Add Windows release notes` |
| `docs/` | 其中变更的文档，如 `DEVELOPMENT.md`、`PUBLISHING.md`、`RELEASE_NOTES.md` | `Update developer and publishing guides` |
| 仓库根目录 | `README.md`、`VERSION`、`CornerTodo.Build.props` 等变更的根文件及其他有改动的目录 | `Prepare CornerTodo v1.19.0` |

**根目录必须保留 `docs/` 这一层。** 在仓库根目录直接拖入 `docs/` 里面的内容，会把图片放到 `images/`，版本说明放到 `releases/`，导致首页的相对链接失效。已经进入网页的 `docs/` 时，只拖入里面的内容，避免生成 `docs/docs/`。目标子目录尚不存在时，从已存在的上级目录拖入对应文件夹。

上传后先检查正确路径，再处理旧副本。

- 根目录的 `README.md` 应能访问 `docs/images/…` 和 `docs/releases/…`。核对大小写和所有图片，分别打开一条历史说明与[本版说明](releases/v1.19.0.md)。
- 如果根目录还有 `images/`、`releases/` 或重复的 `DEVELOPMENT.md`、`PORTABLE-README.txt`、`PUBLISHING.md`、`RELEASE_NOTES.md`、`STARTUP.md`，先逐项核对 `docs/` 下的对应内容及引用。只移除已确认错放且已迁移的副本。网页上传不会自动删除旧路径。打开待移除的文件，在右上角菜单选 **Delete file** 并检查提交内容。保留仓库侧栏的 **Releases**、历史标签和附件。[GitHub 删除文件说明](https://docs.github.com/en/repositories/working-with-files/managing-files/deleting-files-in-a-repository)
- 检查根目录的 `.gitattributes` 与 `.gitignore`。未变更且线上已有的文件可以跳过。缺失或内容不同的文件按原路径补齐。检查 `macOS/` 仍在原位。

## 4. 合并前后验证

1. 在 Pull Request 的 **Files changed** 中检查新增、修改与移除的路径。在分支首页检查 README 图片、下载入口和[发布说明索引](RELEASE_NOTES.md)，确认没有把整个源码目录再嵌套一层。
2. 合并后从 `main` 再次下载源码并解压到全新目录。与本版干净源码目录逐文件核对。进入含 `Build.ps1` 的目录运行 `powershell -NoProfile -File .\Build.ps1 -Test`，确认线上源码可独立构建和测试。记录核验通过的提交。工程变更的深度回归见[开发说明](DEVELOPMENT.md)。
3. 把便携版解压到独立测试目录，运行文件类型为「应用程序」的 `CornerTodo.exe`。`CornerTodo.exe.config` 是配置文件。使用测试数据核对以下行为。

| 场景 | 验收要点 |
| --- | --- |
| 主面板和菜单 | 13 项一级菜单均有入口。「面板行为」中的贴边收起、重新展开、拖动和左右下角缩放可用 |
| 编辑和进度 | 添加普通待办和每周重复待办，确认「按重复日期」的开始日期。修改完成百分比，检查时间进度和完成进度 |
| 数据与备份 | 测试导出、导入和恢复，核对来源、目标与数量。先取消，再用测试副本确认恢复。过期会话不能覆盖新修改 |
| 重复和提醒 | 修改规则后核对下一次日期，处理单条规则的遗漏周期，确认其他规则不受影响。核对提醒卡片和关闭操作 |

## 5. 发布 Windows Release

1. 从仓库首页进入 **Releases → Draft a new release**。在 **Choose a tag** 创建 `v1.19.0`，**Target** 选择上一步已核验的提交。若选择 `main`，确认它仍指向该提交。**Previous tag** 可选 Windows `v1.18.3`。
2. **Release title** 填 `CornerTodo v1.19.0｜界面与交互优化`，**Describe this release** 粘贴 [docs/releases/v1.19.0.md](releases/v1.19.0.md) 的正文。
3. 拖入第 1 节的两个 ZIP 和 `SHA256SUMS.txt`。可先点 **Save draft**，核对版本、标签、正文和附件后再点 **Publish release**。[GitHub Release 管理说明](https://docs.github.com/en/repositories/releasing-projects-on-github/managing-releases-in-a-repository)
4. 从发布页下载附件至空目录，将第 1 节的 `$dir` 改为该目录重新核对，并与保留的本地摘要比较。普通用户选文件名含 `windows-portable` 的 ZIP，GitHub 自动生成的 Source code 对应标签源码。[GitHub Release 说明](https://docs.github.com/en/repositories/releasing-projects-on-github/about-releases)
5. 通知用户先退出旧版，单独备份整个 `Data`，再更新程序文件。v1.17.0 及更早版本无法读取 Version 8。移动程序后在「开机自启」核对启动目标。

## 发布说明的保存规则

每个 Windows 版本单独保留 `docs/releases/v版本号.md`。新增版本时，同步更新[发布说明索引](RELEASE_NOTES.md)和 `CornerTodo.Build.props` 的公开文件清单。集中补发时逐个核对版本、标签、正文和附件。例如补发 `v1.11.0` 时，使用 `docs/releases/v1.11.0.md` 及对应发行文件。
