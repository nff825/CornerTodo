# 开发工程说明

当前 Windows 版为 [v1.19.0｜界面与交互优化](releases/v1.19.0.md)。构建版本以根目录 `VERSION` 为准，存档格式沿用 `TodoState.CurrentVersion = 8`。生产源码按职责归入 `src`，工程、配置与构建入口保留在根目录。

## 工程与共享清单

```text
CornerTodo.sln           Visual Studio 解决方案
CornerTodo.csproj        单个传统 WPF 应用项目
CornerTodo.Build.props   显式源码、框架引用、测试元数据和公开文件白名单
Build.ps1               无 .NET SDK 依赖的脚本构建入口
Package.ps1             干净源码与便携版打包入口
VERSION                 应用版本
app.manifest            Windows 应用清单
CornerTodo.exe.config   运行时配置
src/App/                入口、依赖组合、应用生命周期、日志与单实例通信
src/Tasks/              任务状态、操作服务、复制与存储
src/UI/                 编辑器、面板视图、外观与交互布局
src/Windows/            桌面挂接和 Windows 登录自启动集成
build/Common.ps1        构建、测试与打包共用的清单读取和基础操作
build/Generate-Icon.ps1  脚本与工程共用的图标生成入口
tests/                  原有功能测试及其脚本入口
docs/                   使用、开发与发布说明
```

本地运行与开发产物使用固定分区：`dist` 保留日常程序和 `Data`，脚本默认构建到 `output/build`；各版本发布文件放在 `release/v版本号`。历史构建归入 `archive/builds`，重复打包产生的备份归入 `archive/packages/v版本号/previous-bundles-*`。`output` 保留测试和离屏渲染结果；这些本机产物与归档都不进入公开源码包。

数据位置取决于启动的 exe 或显式 `--data-dir` 参数。升级日常程序时应先退出、备份整个 `dist/Data`，然后只更新程序文件，继续使用同一数据目录。切换到其他输出目录运行会得到一份独立数据，不能据此判断旧数据不兼容。移动运行位置后，请在「开机自启」核对程序与数据目录，按需选择「改用当前程序自启」。

应用继续使用 .NET Framework 4.7.2、C# 5 和 AnyCPU。四个源码目录仍属于同一个应用项目、同一个程序集，命名空间保持 `CornerTodo`；本次不引入新的运行时依赖。

下表列出常用入口。完整文件列表与编译路径见 [CornerTodo.Build.props](../CornerTodo.Build.props)。

| 目录 | 代表文件 |
| --- | --- |
| `src/App` | `ApplicationComposition.cs`、`ApplicationController.cs`、`ApplicationInteraction.cs`、`AssemblyInfo.cs`、`Diagnostics.cs`、`LaunchOptions.cs`、`Program.cs`、`ReminderController.cs`、`SingleInstanceSession.cs` |
| `src/Tasks` | `ITodoStore.cs`、`Models.cs`、`RecurringTasks.cs`、`ReminderRules.cs`、`QuadrantRules.cs`、`TaskDraft.cs`、`TodoSession.cs`、`TodoStateCopy.cs`、`TodoStore.cs` |
| `src/UI` | `MainWindow.cs`、`MainWindow.Menu.cs`、`MainWindow.DataImport.cs`、`MenuDesign.cs`、`PanelDialogs.cs`、`EditorStyles.cs`、`TaskEditor.cs`、`TaskEditor.Planning.cs`、`TodoPanelView.cs`、`TaskListView.cs`、`PanelController.cs`、`Theme.cs` |
| `src/Windows` | `DesktopAttachmentController.cs`、`DesktopHost.cs`、`StartupManager.cs`、`DataMigrationService.cs`、`DataMigrationService.DailyBackups.cs`、`FileLinkService.cs` |

`CornerTodo.csproj` 与 PowerShell 脚本读取同一份 `CornerTodo.Build.props`。修改源码列表、框架引用、测试登记或公开文件白名单时，应在这份共享清单中维护，避免 IDE、脚本测试与发布包采用不同输入。

## v1.19.0 界面与交互优化（Windows）

主面板右上角的「⋯」提供 13 个一级入口，分隔线不计入。菜单项在打开时按当前状态更新，例如「收起已完成」会切换为「展开已完成」。

| 分组 | 一级入口 | 二级操作 |
| --- | --- | --- |
| 清单与视图 | 添加待办、截止日历、四象限、收起／展开已完成 | 在主面板按 `Ctrl + N` 也可添加待办 |
| 任务与数据 | 重复任务、数据与备份 | 前者管理规则、处理遗漏周期。后者导出待办记录、导入旧数据、恢复历史备份 |
| 外观与交互 | 外观设置、进度显示、显示方式、面板行为 | 桌面／悬浮切换与恢复清晰浅色在「显示方式」。随截止时间扩大、贴边自动收起、恢复右上角位置在「面板行为」 |
| 应用 | 开机自启、使用说明、退出待办 | 「开机自启」显示当前程序与登记目标，预览模式禁用登记 |

本次新增的界面文件均在 `src/UI`，需随 `CornerTodo.Build.props` 一起提交。

| 文件 | 修改入口与验证要点 |
| --- | --- |
| [MainWindow.Menu.cs](../src/UI/MainWindow.Menu.cs) | `MainWindow` 的分部类负责组装主菜单、同步勾选状态与打开对话框。保留各命令的 `Tag`，调整分组时同步核对菜单路由测试 |
| [MenuDesign.cs](../src/UI/MenuDesign.cs) | `Icon` 绘制矢量图标，`Apply` 为菜单及其子项应用样式。图标按钮保留辅助功能名称，检查子菜单、键盘焦点和选中标记 |
| [PanelDialogs.cs](../src/UI/PanelDialogs.cs) | `PanelHelp` 呈现分组说明，`DecisionDialog` 呈现需要确认的操作及后果。取消或关闭后不应提交删除或新建空清单 |
| [EditorStyles.cs](../src/UI/EditorStyles.cs) | `EditorStyles.Apply(this)` 在使用它的对话框中统一复选框、下拉框、折叠区样式。显式样式优先，系统高对比度下跳过这组样式 |

**重复任务的日期语义**由 `TaskEditor.cs`、`TaskEditor.Planning.cs` 和 `RecurringTasks.cs` 共同体现。「规则生效日」决定从哪一天开始匹配规则。开启「设置开始日期」后，重复任务的「按重复日期」表示使用本期应发生的日期。例如每周一重复，周二才补建周一那期，计划开始日期仍为周一。测试时分别核对计划开始日期、实际创建时间和截止日期。

## 当前界面与任务操作架构

应用仍是单进程、单个应用程序集。任务与本地面板设置由 `TodoSession` 管理，`MainWindow` 通过命令修改状态，再把快照交给视图呈现；面板几何与交互由 `PanelController` 管理。当前服务在 UI 线程调用，没有引入后台状态线程或新的框架依赖。

| 组件 | 职责与边界 |
| --- | --- |
| `Program` / `ApplicationComposition` | 入口解析启动参数与设置文化；组合入口创建存储、任务服务、Windows 适配器和 WPF 应用，连接并释放一个进程的依赖 |
| `SingleInstanceSession` | 保留按数据目录与预览模式区分的实例身份，管理命名互斥体及 Wake/Ack 通信，把恢复请求交给 UI 调度；不创建窗口，不管理待办 |
| `ApplicationController` / `IApplicationWindow` | 管理当前主窗口、正常退出、句柄丢失后的延迟重建及排队恢复请求；通过窗口窄接口和可替换调度器测试，不直接实现原生桌面挂载 |
| `ApplicationInteraction` | 跨替换窗口共享编辑状态、支持嵌套的模态作用域及退出请求；避免重建或退出打断仍在提交的编辑操作 |
| `TaskEditor` / `TaskDraft` | 编辑器负责输入控件、小时／分钟点选、格式校验与日期映射，返回正文、备注、优先级、可选截止日期／时刻及重复草稿；不生成任务 ID 或生命周期时间戳 |
| `MainWindow` | 连接视图、面板控制器、任务服务和挂载控制器，协调菜单、对话框及刷新；持有显示快照，通过 `Execute` 调用服务命令并展示错误，不自行修改或保存任务对象，也不重建主窗口 |
| `TodoPanelView` / `TaskListView` | 构建面板、胶囊和事项控件树，应用配色、文案、字号与折叠呈现，并向窗口转发新增、编辑、完成及胶囊展开等操作意图；不保存数据，不决定窗口位置 |
| `PanelPalette` | 根据外观设置提供面板、文字、按钮和勾选框的颜色及样式，不改变设置或任务状态 |
| `PanelController` | 管理拖动、调整大小、增长动画、贴边检测与延迟收起、交互暂停和常态尺寸／右上锚点；接收增长进度，通过事件通知胶囊呈现，不决定任务紧迫程度，不写入待办或设置 |
| `IPanelHost` / `DesktopPanelHost` | 提供面板边界、位置更新和工作区的窄接口；生产适配器沿用 `DesktopHost`，测试可替换为假宿主 |
| `DesktopAttachmentController` / `IDesktopAttachmentAdapter` | 组织渲染后的首次挂载、定时重试、挂载状态提示和句柄丢失转发，释放时取消排队工作；适配器保留现有 `DesktopHost` 的 Win32 实现 |
| `TodoSession` | 独占已提交状态，集中处理新增、编辑、完成、恢复、删除及本地面板设置命令，决定身份和时间戳规则 |
| `TodoStateCopy` | 生产状态图的统一深复制入口，复制任务、设置与外观对象；不通过 JSON 往返复制状态，以免引入加载兼容逻辑 |
| `ITodoStore` | 仅声明 `Save(TodoState)`，是服务所需的写入边界；不包含加载或界面能力 |
| `TodoStore` | 实现写入接口，保留现有 JSON 加载、兼容读取、损坏恢复、原子保存与备份机制；加载仍由应用启动流程负责 |
| `TodoRules` / `GrowthLayout` | 前者计算有效截止、线性时间进度、优先级标签、两种排序与紧迫程度；后者计算增长几何，两种进度不混用 |
| `StartupManager` / `DesktopHost` | 继续负责 Windows 登录登记与原生桌面集成，不把这些系统状态移入待办 JSON |

一次修改按以下顺序执行：

1. 编辑器产生 `TaskDraft`，或窗口发出完成、删除、设置等命令。
2. `TodoSession` 从当前状态创建独立候选副本，在副本中完成验证和修改。
3. 正常模式先把候选状态的另一份深拷贝交给 `ITodoStore.Save`。只有保存成功，服务才切换已提交状态；保存抛错时不发布候选状态。写入方持有或修改入参也不能改变服务拥有的对象图。
4. 窗口通过 `Snapshot()` 取得新的深拷贝并交给视图更新显示。`Execute` 只捕获服务操作的错误；保存已经成功后的渲染错误不应被误报成保存失败。

视图的回调只表达操作请求，具体服务命令及成功后的刷新仍由窗口协调。自动增长沿用 `TodoRules` 和 `GrowthLayout`；窗口把现有规则计算出的进度传给控制器。保存位置时，窗口读取控制器的 `BaselineBounds`，再调用任务服务保存，避免把自动扩大或胶囊收起的临时尺寸覆盖到常态配置。原生桌面挂载、恢复和层级仍由现有 Windows 集成负责。

`Snapshot()` 返回可独立使用的副本，修改该副本不会提交更改。构造参数、快照、保存入参以及 `Add` 返回的任务都不应泄露服务拥有的可变对象；需要持久修改时使用服务命令。新增状态字段时，应同时更新 `TodoStateCopy` 和对应复制隔离测试。

### 身份与时间规则

- 新增任务由服务生成 ID，同一次新增使用同一个保存时刻设置 `CreatedAt` 和 `DeadlineSetAt`。
- 编辑保留 ID、`CreatedAt`、完成状态及 `CompletedAt`。只有 `TodoRules.Deadline` 计算出的有效截止时间变化，才重设 `DeadlineSetAt`；文字、备注、优先级变化或截止表达方式变化但有效时间相同，不会重置它。旧数据中的空 `DeadlineSetAt` 也按这个规则保留。
- 标记完成设置 `CompletedAt`，恢复未完成清空它；这些操作不修改创建时间、截止时间或调度起点。重复设置相同完成状态不再次保存。
- 只填日期仍以次日零点为有效截止；UTC 截止先按本地时间显示。编辑器的日期／分钟控件未改时，会映射回原始 `DueDate` 的 ticks 和 `Kind`，避免控件精度丢失被误判成重新安排截止时间。有效截止是否变化最终仍由服务判断。

`preview=true` 仍执行验证、命令和内存状态提交，但不调用写入接口；服务构造与快照读取也不写盘。`Session` 测试组使用假写入方、可控时钟及临时目录验证这些规则，不创建 WPF `Application`／`Window`，也不挂载真实桌面。

## 历史版本的实现记录

以下各节记录对应版本引入的行为。数据版本、界面提示和菜单入口可能在后续版本中调整，当前数据版本和界面入口见本文开头。

### v1.3.0 任务字段、排序与时间条

- `TodoItem.Notes` 与 `TaskDraft.Notes` 保存多行纯文字，默认空；备注不参与排序和截止判断。编辑输入上限由 `TodoRules.MaxNotesLength` 统一定义，已存内容不得在加载时静默截断。
- `TaskPriority` 使用 `High=1`、`Normal=2`、`Low=3`，界面显示高／中／低，默认 `Normal`。`TodoStateCopy` 复制新字段，`TodoSession.Add/Edit` 校验后先保存再提交。
- `WidgetSettings.SortMode` 使用 `TaskSortMode.Deadline` 或 `Priority`，默认 `Deadline`。`TodoSession.SetSortMode` 持久保存偏好；失败时保留原排序。截止模式按有效截止、创建时间、ID 排列；优先级模式在该稳定排序前增加优先级键，不额外按逾期或紧急状态分组。已完成排序维持完成时间倒序。
- `TodoRules.TimeProgress(item, now)` 返回 0～1 的线性时间比例，以 `DeadlineSetAt ?? CreatedAt` 为起点，`TodoRules.Deadline(item)` 为终点。到期或逾期封顶为 1；未来起点、非正区间等边界需安全处理。界面隐藏已完成事项的时间条。
- 时间条约 3 像素，百分比仅在悬停提示中显示。刷新从当前时间计算，不将每个百分比写回 JSON。面板自动扩大仍由原 `Urgency`／`Expansion` 规则驱动，不能把完整周期的线性进度直接作为面板扩大比例。
- JSON 保留 `Version=1`，显式读写新字段；旧文件缺少新字段时读取为空备注、中优先级、截止时间优先。该兼容方向是新版读取旧数据；旧版写回会丢弃其不认识的新字段，回退时应恢复升级前 `Data` 备份。

编辑器对新建事项默认收起备注，已有备注时展开；列表图标进入对应事项的备注区域。保存／取消仍遵循一次编辑事务，不在折叠、选择优先级或输入文字时单独保存。时间条、备注和优先级不引入联网、提醒、附件或子任务。

### v1.4.0 时刻点选与贴边状态

- `TaskEditor` 使用 `hour` 和 `minute` 两个可编辑 `ComboBox`，分别提供 00–23 和 00–59 的完整选项，允许点选和键盘输入。未勾选具体时刻时两者禁用；勾选后校验各自有效范围，合法值规范为两位。不会限制为整点或五分钟间隔。
- 编辑器仍从本地显示时刻映射回 `DueDate`。日期与小时／分钟相同且 `HasTime` 未变时，保留原始 `DueDate` 的秒、ticks 和 `Kind`；重新点选同一值不构成截止时间变化。验证失败和持久化失败都保留草稿，只有保存成功才提交编辑结果。
- `WidgetSettings.EdgeAutoHide` 是本地布尔偏好，默认 `false`。`TodoSession.SetEdgeAutoHide` 沿用先保存后提交；`TodoStateCopy` 显式复制它，`TodoStore` 显式写入。旧 JSON 缺少该值或该值并非布尔类型时按关闭读取，其他事项和设置保持原有兼容规则，数据版本仍为 1。
- `PanelController` 负责工作区右侧吸附、边缘收起计时和胶囊几何。首版范围是主屏右侧；不能仅因为程序启动时鼠标不在面板内就立刻收起，必须经实际进入／离开交互。鼠标离开约 800 毫秒后才收起；悬停胶囊不展开，点击才发出恢复意图。
- 菜单、编辑和拖动阻止自动收起。胶囊状态与已有的手动 `Collapsed` 分开，时间增长刷新不会解除胶囊状态。展开时优先恢复本轮手动调整的临时尺寸，否则按当前紧迫度计算。`EdgeHiddenChanged` 由窗口接线到 `TodoPanelView`，切换胶囊与原有面板内容，保持数据与几何职责分离。
- 胶囊数量由当前任务快照计算：未完成总数包含逾期项，逾期数是其中的子集。计数和提示更新不写回任务、不改变优先级或排序，胶囊仍受现有桌面层级管理。
- 手动找回和“恢复右上角位置”会展开，待鼠标实际进入或在面板内移动、随后离开时，才重新触发自动收起，避免刚找回又立即消失。常态基准尺寸与锚点不从胶囊的临时宽高反推，关闭贴边偏好后可恢复原面板；退出与丢失宿主时应停止计时器，避免旧窗口回调继续生效。

README 新增的三张展示图为实际 WPF 控件渲染，分别是 `docs/images/time-picker.png`、`edge-expanded.png`、`edge-capsule.png`，并更新原编辑器图。展示资源通过公开文件白名单随源码提供，不将设计阶段的 AI 效果图当作实机结果。

### 启动、退出与恢复

正常数据的实例键继续兼容现有版本；独立数据目录和预览模式互不冲突。自动重复启动静默结束，不唤醒、展开或重置已有面板；手动重复启动才发送恢复请求。首次显示保留保存的位置与折叠设置，登录启动不激活窗口。自启动登记仍由 `StartupManager` 的明确操作处理，生命周期服务不会替用户登记或修复它。

`ApplicationController` 只接受当前窗口的关闭与丢失事件。句柄丢失后等待两秒；编辑器或模态操作仍在运行时继续等待，真正重建前才读取最新已提交快照。恢复期间到达的手动恢复请求合并到新窗口执行，旧窗口的过期事件与已取消回调不能影响替换窗口。正常退出保存基准位置并释放窗口；释放控制器会取消恢复工作、解除订阅和清理窗口，不主动调用应用退出。原生挂载调度的清理也独立于任务 JSON 和登录登记。

## v1.5.0 可选截止日期与数据迁移

- `TodoItem` 与 `TaskDraft` 的 `HasDeadline` 默认 true，保持旧调用习惯；未设截止时规范为 `DueDate=DateTime.MinValue`、`HasTime=false`、`DeadlineSetAt=null`，不持久化虚构日期。
- 新数据为 Version 2。旧 v1 文件缺少 HasDeadline 时按有日期校验，载入后在内存迁移2，不立即写盘；保存成功才输出新版。未知版本抛出 NotSupportedException，保留主文件和备份，不走损坏恢复。
- 无日期进度、紧迫度为0，不计临期/逾期；内部 Deadline 的 MaxValue 只用于兼容排序，界面与存储必须先判断 HasDeadline。日期优先有日期在前；优先级优先先分级，同级再按有无日期与截止排列，最后用创建时间/ID保持稳定。
- 补设日期从本次保存设置 DeadlineSetAt，取消日期清除时间与起点；正文/备注/优先级不改变调度。沿用先保存后提交，失败不提交状态，编辑草稿保留。
- TaskEditor 保留日期开关，未勾选时收起日期/时刻并显示未设截止提示；列表没有空进度条或伪日期提示。主面板使用局部 ScrollViewer 模板，保留 PART_Track 和固定14DIP操作宽度，5DIP圆角滑块随配色变化。
- Mac 工程直接链接这些共享规则，因此 Mac 开发界面和测试同时更新。Windows公开源码清单显式纳入 Mac 工程/文档/许可，避免网页更新后共享模型和两端编辑器不同步；Windows便携包仍无Mac二进制或额外运行依赖。
- 原 Mac 0.1.0-alpha.1 附件与旧Windows不能读v2。当前仅验证Mac开发分支构建和Windows辅助界面，不发布新Mac版本，不代表Mac真机通过。

## v1.6.0 重复规则、发生期与版本3

- `RecurringTasks.cs` 定义 RecurrenceOptions、RecurringTaskRule、RecurrenceSummary 与纯本地日历运算。每日按天、每周用星期位图、每月用固定日或月末，短月取最后一天，计数不逐天扫描长区间。
- `TaskDraft.Recurrence=null` 表示普通事项，默认不重复。只有启用才构造计划；TaskEditor把开关与具体配置分开，折叠不触发保存。编辑重复项本次不修改模板；修改后续由专用入口处理。
- TodoState保存RecurringRules；每条发生期保存RecurringRuleId、OccurrenceDate和RepeatLabel快照。规则游标与发生期同一候选状态原子保存，成功才提交；删除本次不倒退游标，重启/时钟回退不重复生成。
- 首期有截止日期时存相对开始日期的DeadlineOffsetDays和DeadlineTimeTicks，后续按期次日期复用；无截止规则不保存伪日期、间隔或时刻。
- `GetRecurrenceSummary`只读；`GenerateCurrentRecurrences`仅自动生成无历史遗漏规则的当期。`ResolveMissedRecurrences(bool)`是用户确认的补建或跳过，每批至多366项；剩余仍可查询。暂停/修改后续前拦截未处理历史，恢复跳过暂停期，停止保留已生成历史与模板引用。
- MainWindow复用刷新周期和编辑/菜单保护，忙时不生成或弹对话框，退出后停止；漏期只做一次汇总提示，并保留菜单重试入口。规则管理与漏期对话框位于RecurringTasksWindow.cs。
- CurrentVersion=3，读取旧1/2后内存迁移，不构造时写盘；未来版本保留原文件并报错。规则/游标/发生期均参与校验和深拷贝。
- 新增独立 `Recurrence` 测试入口，重复任务界面测试并入 `View` 组。该版 Mac 工程链接同一模型并验证 v3 保留，但没有接入周期生成和管理界面。旧 Mac alpha.1 包仍不可读取新格式。

## v1.7.0 显示模式与视觉统一

- `WidgetSettings.AlwaysOnTop` 默认 `false`，表示桌面模式；`FloatingAutoExpand` 默认 `false`，保存悬浮模式的自动扩大偏好。原 `AutoExpand` 继续表示桌面偏好，`EffectiveAutoExpand` 按当前模式选择实际值。
- `TodoSession.SetAlwaysOnTop` 与按模式工作的 `SetAutoExpand` 沿用先保存、后提交。`SetDesktopAutoExpand` 供当前只实现桌面模式的Mac前端显式修改桌面偏好，避免导入的Windows悬浮开关改变Mac菜单语义。`TodoStateCopy` 和 `TodoStore` 显式复制／读写两个新字段；切换失败不提交偏好，窗口显示应恢复原模式。
- `TodoRules.Expansion` 继续只计算任务紧迫程度，调用方依据当前平台／模式的扩大开关决定是否使用该进度；不把Windows显示模式判断混入共享日历规则。
- 数据继续 Version 3：任务和重复规则的格式没有变化，新显示字段可缺省读取。v1.6.0 能读取任务，但再次保存会丢掉两个新显示字段；更早的不支持v3的程序不能作为回退读取器。
- 进入悬浮时停用桌面挂载重试及事件，恢复原窗口样式／层级后置顶；返回桌面时撤销置顶并恢复挂载。现有 `DesktopHost` 管理的是顶层窗口，未使用 `SetParent/WS_CHILD`。模式切换、显式找回和销毁必须取消过期回调，避免后台重挂将悬浮拉回桌面。
- 几何仍由 `PanelController` 管理，保存常态 `BaselineBounds`，不从扩张面板或胶囊临时大小反推；切换后按当前模式扩大偏好重新计算。胶囊在悬浮时保持可找到，编辑、菜单和拖动保护继续有效。
- `PanelPalette` 提供操作区同系底色、描边与交互反馈，顶部与底部入口共用视觉规则。面板背景透明度不降低文字可读性；滚动条保留透明轨道、5DIP细滑块和14DIP操作宽度。
- 新图 `docs/images/unified-panel.png` 与 `unified-dark-panel.png` 仅为合成数据的真实WPF离屏控件渲染，展示样式；原生置顶、Win+D、Explorer重启及多屏/DPI需另做实机检查。AI设计图不进入实际截图说明。
- Mac 开发前端本次不新增悬浮UI；共享存储应保留Windows新字段。原Mac alpha.1附件仍保持旧版格式，不能读取v3，本次不重打包或覆盖它。

## v1.8.0 提醒计划与Version4

- `ReminderRules`负责提前时长（最多3650天23小时59分钟）、UTC差值运算和日期界限校验，向界面返回安全的本地预览或null。UI把天时分合成一个分钟数，勾选后才展开；无具体截止时刻不启用。
- `TodoItem`保存ReminderEnabled、ReminderMinutesBefore、ReminderPlanId、ReminderSetAt及ReminderHandledAt。`TaskDraft`只携带用户设置，不允许界面写处理记录。有效截止、提前值或重新启用变化时创建新计划；只改正文等保留原计划和处理状态。
- `TodoSession.ClaimDueReminders`在候选快照中认领到点项，先一次保存处理状态，再返回独立快照；写盘失败不展示新项。最近24小时有效遗漏可合并提示，较早记录和新建／修改后已经过去的提醒不补弹。每批最多366项。
- 重复规则保存提醒设置和启用时间，`PreparedOccurrences`保存尚未被日历游标覆盖的已提前生成日期。检查只扫描提醒窗口附近的日历候选；到提醒时可提前物化未来或当期事项，同时保持未处理历史游标。删除后保留期次标记，日历生成跳过它们；推进游标后清理覆盖范围的标记。修改后续周期会重置提醒生效时间，已生成事项保持原快照。
- `ReminderController`与普通面板刷新分开，每5秒检查；只由本应用编辑／菜单／模态阻塞，不由普通hover阻塞。持有已认领但尚未成功展示的active批次；新的认领保存失败不妨碍已认领卡片重试。Dispose停止计时、解除事件并清理卡片。
- `ReminderWindowPresenter`管理一个独立非激活置顶窗口，多个事项合并；相同列表只更新时间文字，避免移动点击目标。查看／完成按ID及PlanId验证当前计划，关闭只清理当前提示。MainWindow同步最新session状态并在任务变化后撤销陈旧卡片。
- Version4显式保存所有计划与期次标记。旧1..3载入只在内存迁移，提醒默认关闭；未知未来格式不回退覆盖。Mac共享源码读写同一格式并保留提醒字段，但没有接入Mac提醒调度／卡片。原Macalpha1和旧Windows不能读v4。
- `Reminder` 核心与 `ReminderUi` 调度／卡片是独立测试组，提醒编辑器并入 `View`。真实原生焦点、投递和休眠恢复仍应独立试用，离屏图片只证明布局和控件状态。

## v1.18.3 重复任务与数据保护（Windows）

- `GrowthLayout.Target` 优先给常态尺寸留出位置，再限制额外的放大量。折叠高度只约束折叠位置。面板移动、按钮按下以及菜单、编辑器和文件拖入期间保护交互，鼠标静止时允许生成当期事项。
- 单条和全局入口分别传规则 ID 和空值，统计、补建和跳过共用同一范围。转为重复任务时，未来首期记入 `PreparedOccurrences`，允许在今天与首期之间增加执行日。旧格式在会话快照内识别和修正，保持 Version 8。
- 只有主文件与滚动备份同时缺失且存在有效的每日备份才触发缺档恢复提示。空清单和取消恢复不触发自动还原。新目录优先展示最近使用的有效目录，显示上次修改时间和任务数量。
- 普通保存及迁移提交在同一目录独占写入。保存时核对载入或上次提交的文件摘要，导入或恢复成功后会话接收该次提交的摘要。冲突保留磁盘文件与未提交的编辑内容，用户重开后核对，不做自动合并。避免混用不支持此保护的旧版程序。
- 回归时使用独立测试目录，覆盖屏幕底边、跨日悬停、跨规则遗漏、未来日期前插、备份恢复、并发写入和提醒操作失败后重试。

## v1.18.2 面板拖动与缩放修复（Windows）

- 拖动范围包括顶部、列表与底部的空白处。检查移动时同时核对按钮、完成进度编辑、滚动条和任务双击，避免拦截控件的输入。
- 两个下角在自动扩大期间均可调整大小。临时尺寸仅在本轮扩大期间生效，松手后刷新、折叠及贴边再展开应继续沿用。常态位置和尺寸仍经 `BaselineBounds` 保存，临时宽高不写入配置，数据格式保持 Version 8。
- 紧迫度归零、切换显示模式、关闭自动扩大或重启程序后清除临时尺寸。回归时用逾期任务触发最大面板，从左下往右上拖并检查右边缘坐标，再从右下往左上拖。关闭自动扩大后调整大小并重启，确认常态尺寸已保存。

## v1.18.1 清单进度输入（Windows）

- 桌面宿主使用 `WS_EX_NOACTIVATE` 并返回 `MA_NOACTIVATE`。保留该行为，清单的完成条及百分比通过 `EditProgress` 打开有独立键盘焦点的 `ProgressEditor`。窗口沿用「相关文件」的定位逻辑，继承面板置顶设置。
- 快速编辑与完整任务编辑共用 `ProgressPicker`。确认后调用 `TodoSession.SetProgress`，成功才关窗并刷新清单。切换焦点不提交、不清空输入。时间条只读，数据格式仍为 Version 8。
- 回归检查覆盖点击入口、打开时选中数字、拖动与输入同步、校验、写入失败重试和放弃修改。桌面与悬浮模式分别核对键盘输入、Enter、Esc、窗口定位及恢复到清单。

## v1.18.0 工作日重复与任务进度（Windows）

- `RecurrenceOptions.Workdays` 扩展按天和按月规则，按月复用 `DayOfMonth` 表示从月初或月末数的第 1 至 23 个工作日。`ChineseHolidayCalendar` 提供节假日覆盖和日期区间计数。日历无标注时使用周一至周五。每月不够 N 天就跳过。预览、补建、提前提醒和生成共享同一套规则。
- `PlannedStart` 以本地日期和可选时刻保存。校验时无时刻的截止日期包含全天。设定后，时间进度与自动扩大使用该起点，提醒继续以截止时间倒推。重复规则只保存是否设置和日内时刻，每期以生成日为准。
- `Progress` 为空表示未跟踪，0 到 99 是上次未完成值。`CompletionPercent` 为已跟踪的完成事项返回 100。填写 100 时通过完成逻辑写入完成时间和提醒处理状态，恢复时沿用之前的进度。CSV 使用展示值。
- `ProgressView.Summary` 按现有四象限设置分类，只计算已跟踪的未完成事项，等权平均后取整。收起与贴边尺寸只影响当前显示，保留普通面板尺寸。
- 数据格式 Version 8。旧版只读加载不重写，成功保存后升级。Windows 和 Mac 共用存储代码，升级前单独备份。新增行为覆盖在 Recurrence、View、Panel 的测试中。

## v1.17.0 界面与交互体验优化（Windows）

- `TaskListView.TaskContent` 测量工具组占宽，正文剩余宽度不足约 10 个汉字时改为纵排。改变宽度时沿用同一组控件。左右两个 Thumb 共用 `PanelController`，左下角调整宽度时保留原右坐标。
- `MainWindow.RefreshClock` 更新现有标题、日期、状态、时间条和自动扩大。辅助窗口按分钟刷新，数据变化时仍及时刷新。`TodoSession.Revision` 只在提交或接纳已保存状态后推进，提醒控制器据此识别无弹窗的有效变更。空闲检查跳过任务快照和排序。
- 重复规则的下次计划、提醒与四象限预览共用首期和截止计算。普通待办保留原提醒文案，指定日期与按周期重复使用相同预览。
- 每日备份只在正式窗口启动后启用。按本地日期从磁盘校验已保存数据，首次有事项或规则时在 `DailyBackups/yyyy-MM-dd` 写入原始数据和校验标记，先写临时目录再改名。清理只处理带有效标记的旧快照，额外文件保留。备份异常不阻止任务保存。
- 历史恢复沿用导入的并发检查、独立归档和原子替换。恢复列表按日期倒序，跳过无效记录。测试覆盖跨年轮换、取消恢复、主文件与滚动备份同时损坏、缩放与时钟变化。

## v1.16.1 日期、提醒与数据恢复修复（Windows）

- `DraftDatePicker` 在 WPF 校验失败后保留用户输入。点击保存、快捷键保存和预览都检查当前输入。重复任务的截止日期计算统一使用 `RecurringTasks.OccurrenceDeadline`。
- `TodoStore.RecoveryRequired` 表示当前没有可读的主文件或备份，禁止写入空状态。只有恢复目标可以读取损坏快照，来源仍需完整校验。确认后先备份，再校验文件是否发生变化并原子替换。取消后继续保护。新版本存档、权限错误及读取失败继续单独报错。
- 回归验证包括窗口失焦、首期提醒与后续规则、完成时刻归类、重复保存、损坏文件和长路径。使用隔离目录运行 `Build.ps1 -Test`，避免接触日常数据。

## v1.16.0 自启动位置与旧数据导入（Windows）

- 自启菜单用现有受管快捷方式的目标、参数和数据目录判断登记位置。登记与系统启动应用权限可分别检查。
- 通过只读解析预览候选数据，沿用存储层的兼容规则。确认导入时重新检查预览快照，验证双方备份，再原子提交数据文件。导入成功后更新当前会话，避免后续编辑写回旧状态。
- `tests/Run-DataMigrationTests.ps1` 验证文件、备份与竞争场景；`tests/Run-StartupTests.ps1` 验证隔离的启动快捷方式、首次提示与 WPF 导入流程。预览、开发用独立数据目录与正式用户的位置历史分开。

## v1.15.0 拖入关联与顶部信息设置（Windows）

- `FileLinkDrop` 接收资源管理器的 FileDrop 数据。拖动经过时只协商操作，松开后才验证整批路径。编辑窗口把路径加入草稿；主页按命中行的任务 ID 保存，路径去重后更新回形针计数。文件夹作为单个关联保存在原有列表中。
- `ShowTodayDate` 和 `UrgencySummaryMode` 为 Version 7 的可选外观字段。设置按需显示统计时，顶部根据逾期数和 6 小时内到期数重新布局。切换配色时保留字号和顶部偏好。
- Windows 实机验收可从资源管理器同时拖入文件与文件夹，分别检查编辑器的保存、取消、主页行内移动和行外松开。外观应验证只隐藏日期、按需统计、实际截止时间临近和已完成状态变化。

## v1.14.0 自定义重复与可选隐藏标题（Windows）

- 按天规则以开始日期为锚点，每相隔 `IntervalDays` 个自然日产生一期。指定日期规则用按时间升序排列的唯一日期，首期取最早日期。生成、漏期统计、提醒的提前生成和管理窗口共享相同的日历计算。
- Version 7 在重复配置中保存间隔或指定日期，在外观配置中保存 `ShowPanelTitle`。读取旧每日规则时使用间隔 1，缺少标题偏好时显示标题。新规则的保存、重启与补建都应按规则和期次日期去重。
- 切换标题只作用于桌面面板的标题文字及布局。验收时检查实时预览、取消、保存后重启、菜单按钮、顶部拖动及手动折叠。外观配色快捷操作应保留已有的标题和字号选择。

## v1.13.0 日期显示与记录导出（Windows）

- **截止日期显示星期**。每条有截止日期的待办在日期行显示简写星期，例如 `明天（周二）11:00`。在窄面板和 150% 字号下检查星期与具体时刻是否读得全。
- **节假日标注**。首批内置中国大陆 2027 年放假调休安排，离线可用。截止日历月格在日期旁标「休」或「班」，选中后显示节日名称或调休上班说明。清单日期行沿用同一标记，例如 `2月14日（周日）09:00 · 班`。普通周末仅显示星期。节假日用于展示，截止时间、提醒和重复任务均按用户设置执行。
- **待办记录导出**。提供 Excel、WPS 可打开的 CSV，可导出当前保留的全部事项，或按实际完成日期选择本季度、上季度及自选区间。每行一条事项，列出事项、状态、创建时间、截止日期或时刻、实际完成时间、备注。缺失的日期留空，已生成的重复事项按期分别列出。

### 2027 年节假日数据与验收

按国务院办公厅年度通知逐年录入公历日期，星期由日期计算。2027 年 2 月 5 日是**周五（除夕）**。以下放假区间均含首尾。[国务院办公厅关于2027年部分节假日安排的通知（国办发明电〔2026〕10号）](https://www.dxh.gov.cn/ZWGK/zc_zwgk/ZFWJ/TZGG/202611/t20261106_2875104.shtml)

| 节日 | 标「休」的日期 | 标「班」的日期 |
| --- | --- | --- |
| 元旦 | 1月1日至3日 | — |
| 春节 | 2月5日至13日 | 1月31日、2月14日 |
| 清明节 | 4月3日至5日 | — |
| 劳动节 | 5月1日至5日 | 5月8日 |
| 端午节 | 6月9日 | — |
| 中秋节 | 9月15日 | — |
| 国庆节 | 10月1日至7日 | 9月26日、10月9日 |

验收时核对全年 29 个「休」和 5 个「班」。重点检查春节跨月补班，以及 2 月 13 日（周六，休）到 2 月 14 日（周日，班）的切换。

## 路径一：Windows PowerShell 脚本

在项目根目录使用 **Windows PowerShell** 运行：

```powershell
powershell -NoProfile -File .\Build.ps1
```

脚本使用 Windows 自带的 .NET Framework C# 编译器；这条路径无需另装 .NET SDK、Visual Studio 或下载 NuGet 包。需要可用的 .NET Framework 编译器及 WPF 框架库。

默认输出为 `output\build\CornerTodo.exe`，同目录的 `CornerTodo.exe.config` 应一并保留。需要另设开发输出，可指定：

```powershell
powershell -NoProfile -File .\Build.ps1 -OutputDirectory output\dev
powershell -NoProfile -File .\Build.ps1 -Test -OutputDirectory output\dev
```

第一条只构建；第二条构建并执行测试。默认目录与指定的开发目录都用于开发验证，正式 `Data` 应留在固定的日常运行目录。

构建脚本不会启动应用、创建登录自启动项、修改真实待办或上传文件。运行生成的应用则会使用该应用所在目录旁的 `Data`，与其他便携副本保持独立。

## 路径二：Visual Studio 或 MSBuild

使用支持传统 WPF 项目的 Visual Studio／MSBuild，并安装 **.NET Framework 4.7.2 Targeting Pack**。运行时已安装不等于开发所需的引用程序集齐备；这项开发要求不影响普通用户直接使用便携版。

1. 打开 `CornerTodo.sln`，确认项目为 `CornerTodo`。
2. 选择 `Debug` 或 `Release`，平台为 `Any CPU`。
3. 构建输出分别位于 `bin\Debug`、`bin\Release`；中间文件位于 `obj`。
4. IDE 构建与脚本默认的 `output/build` 分开，也不会自动替换日常 `dist` 中的程序。

若开发环境已提供 `MSBuild.exe`，可从相应的开发者命令行运行：

```powershell
msbuild .\CornerTodo.sln /p:Configuration=Debug /p:Platform="Any CPU"
msbuild .\CornerTodo.sln /p:Configuration=Release /p:Platform="Any CPU"
```

脚本与 IDE 的源码及引用定义一致，但构建配置和编译器可能不同；不以 Debug、Release 和脚本产物的二进制哈希完全相同作为一致性要求。

脚本路径从本机安装的 .NET Framework 目录取得编译器和框架库；标准工程则声明目标为 4.7.2，由开发环境的 Targeting Pack 提供对应引用程序集。新增框架 API 时，应保持 4.7.2 兼容，并在具备该 Targeting Pack 的开发环境中验证；仅脚本编译成功不能代替这项目标框架检查。

只查看工程求值后的源码和引用声明，可以运行：

```powershell
msbuild .\CornerTodo.csproj /t:DescribeBuild
```

这个目标不执行编译，也不代表本机已具备完成 .NET Framework 4.7.2 构建的全部开发组件。

## 新增或调整源码

新增生产 `.cs` 文件时，按职责放入对应的 `src` 子目录，再在 `CornerTodo.Build.props` 的现有 `Compile` 清单中增加项目相对路径，例如：

```xml
<Compile Include="src/UI/NewFeature.cs" />
```

移动、移除或重命名文件时，在同一清单调整对应路径；若该文件还由 `AssemblyInfoFile` 等属性单独引用，也要同步更新该属性。仅把文件放进目录不代表参与构建；不要再在 `Build.ps1`、某个测试脚本或 `CornerTodo.csproj` 中单独增加另一套生产源码清单。测试源码继续放在 `tests` 并按测试元数据登记。

通过 IDE 新建文件后，检查它是否自动向 `.csproj` 添加了 `Compile` 项；生产源码的登记应集中到 `.props`，避免重复编译或仅 IDE 能构建。框架引用和测试元数据也应按清单中已有字段统一维护。

共享清单目前使用以下项目类型：

| 项目类型 | 用途 |
| --- | --- |
| `Compile` | 生产源码；可用 `TestGroups` 标记供部分纯逻辑测试使用的源码组 |
| `Reference` | 框架程序集名及对应的 `FrameworkFile` 路径 |
| `CornerTodoTestSuite` | 共享清单登记的功能测试名称、入口、源码组、执行脚本和可选输出目录 |
| `CornerTodoTestSource` | 测试源码及所属套件 |
| `CornerTodoPublicFile` | 除生产源码、测试源码和套件脚本以外，需要公开打包的文档、资源和工程辅助文件 |

公开源码清单会合并生产源码、测试源码、套件脚本与 `CornerTodoPublicFile`。新增生产源码只需调整 `Compile`，不要再把同一路径重复加入公开文件白名单；新增开发文档等非源码文件则登记到 `CornerTodoPublicFile`。重复路径会使打包检查失败，运行数据和构建产物也不能进入公开清单。

这份 `.props` 作为脚本和 MSBuild 共用的**纯数据清单**，限制如下：

- 每个源码项填写一个明确、项目内的相对文件路径。
- 不使用 `Condition`、`*`／`?`／`**` 通配符或由目录扫描推断源码。
- 不使用 `$(...)`、`@(...)`、`%(...)` 等 MSBuild 动态表达式。
- 不在清单中加入可执行的 Target、Task 或其他动态构建逻辑。

需要扩展清单能力时，应先同步调整共享读取与验证逻辑，并验证脚本和工程得到相同输入；不要只依赖 MSBuild 能解释某种写法。

## 测试与调试数据

完整功能测试可运行 `powershell -NoProfile -File .\Build.ps1 -Test`。单独排查时可按共享清单中的入口执行下列脚本。

```powershell
powershell -NoProfile -File .\tests\Run-StoreTests.ps1
powershell -NoProfile -File .\tests\Run-SessionTests.ps1
powershell -NoProfile -File .\tests\Run-RecurrenceTests.ps1
powershell -NoProfile -File .\tests\Run-ReminderTests.ps1
powershell -NoProfile -File .\tests\Run-ReminderUiTests.ps1
powershell -NoProfile -File .\tests\Run-GrowthLayoutTests.ps1
powershell -NoProfile -File .\tests\Run-PanelTests.ps1
powershell -NoProfile -File .\tests\Run-ViewTests.ps1
powershell -NoProfile -File .\tests\Run-OffscreenUiTests.ps1
powershell -NoProfile -File .\tests\Run-AppearanceUiTests.ps1
powershell -NoProfile -File .\tests\Run-StartupTests.ps1
powershell -NoProfile -File .\tests\Run-DataMigrationTests.ps1
powershell -NoProfile -File .\tests\Run-InstanceTests.ps1
powershell -NoProfile -File .\tests\Run-DesktopTests.ps1
powershell -NoProfile -File .\tests\Run-LifecycleTests.ps1
```

v1.19.0 的菜单和弹窗改动可按下表回归。发布前用独立的测试目录进行交互试用，避免在正式待办上验证删除、导入或恢复。

| 测试组 | 重点 |
| --- | --- |
| `OffscreenUi`、`Lifecycle` | 主菜单一级入口、子菜单命令、展开与收起、退出和模态保护 |
| `View`、`Recurrence` | 新增与编辑、重复日期和补建、完成进度校验、关联文件、日历与四象限 |
| `AppearanceUi`、`ReminderUi`、`Reminder` | 外观预览与取消、透明度与文字颜色、提醒卡片及到期状态 |
| `Startup`、`DataMigration` | 自启动目标、导入与恢复的选择、取消、备份和数据保护 |

`Build.ps1 -Test` 执行共享清单登记的功能测试组。`Store` 套件覆盖旧字段默认、贴边布尔值的 JSON 往返、两种排序和时间进度边界。`Session` 套件按 `TestGroups=Session` 选择服务及其依赖源码，验证备注／优先级／排序／贴边设置命令、先保存后提交、保存失败与重试、状态图隔离、时间戳、预览，以及临时目录中的真实存储往返，不依赖 WPF 控件。`Panel` 套件用假宿主和可控时钟验证几何、动画、延迟收起、交互保护和展开恢复；`View` 套件检查未显示的控件树、胶囊计数、小时／分钟选择及非法输入、编辑器草稿和操作意图。离屏界面测试另外覆盖控制器、窗口与预览服务之间的基准位置保存接线。

`Instance` 套件使用独立的命名空间验证单实例通信及释放，不启动正式应用。`Desktop` 套件使用未显示的窗口与假原生适配器，检查挂载调度、重试、丢失和取消回调。`Lifecycle` 套件先使用假窗口、手动调度器和内存状态，验证正常退出、模态保护、延迟恢复、最新快照及过期事件；另用未显示的真实主窗口检查菜单退出、共享交互保护、预览服务保存和回调取消的接线，不创建原生窗口句柄或挂载桌面。

测试沿用隔离数据、独立命名空间、假宿主和假管理器等方式，不应访问或修改用户的正式 `Data`，也不会替用户开启真实登录自启动、重启 Explorer 或注销、重启电脑。这些检查没有验证实际桌面的鼠标／键盘输入、原生桌面层组合、Explorer 重启、系统颜色对话框或真实登录；离屏图也不等于原生输入已完成实机验收。发布前还应实际点选任意分钟，检查主屏右侧吸附、鼠标离开后的延迟、菜单／编辑保护和胶囊点击找回。多屏、DPI、分辨率改变等组合仍需在目标 Windows 环境中回归，不能从假宿主结果推断已全部支持。

工程与构建流程变更还需单独执行深度构建回归：

```powershell
powershell -NoProfile -File .\tests\Run-BuildTests.ps1
```

该脚本按公开白名单创建测试自有的工程副本，检查未声明源码不会混入编译；再在副本中移动一份生产源码，只修改共享 `Compile` 项，验证构建、清单登记的功能测试与干净打包仍能完成，并检查源码包内容和合成数据保持情况。源码移动、包输出和样本数据都在隔离目录中完成，不执行正式应用。

`Run-BuildTests.ps1` 是独立集成检查，不能登记成会被 `Build.ps1 -Test` 调用的功能测试组：它自身会执行 `Package.ps1 → Build.ps1 -Test`，加入后会形成递归。这个脚本作为 `CornerTodoPublicFile` 随源码公开，供维护者按需执行。

调试程序时建议使用示例模式：

```powershell
.\output\build\CornerTodo.exe --preview --windowed
```

IDE 中也可为调试会话设置 `--preview --windowed` 参数。若需要创建可保存的测试事项，使用新的隔离目录传入 `--data-dir`，不要指向正式数据。所有运行方式的默认数据位置仍是正在运行的 `CornerTodo.exe` 旁的 `Data`，不因工程整理而改到项目根目录或用户配置目录。

## 本地打包与发布边界

Windows 发布正文按版本保存在 `docs/releases/v版本号.md`；`docs/RELEASE_NOTES.md` 仅为索引。新版本新增独立正文、更新索引及公开文件清单，不以新版内容替换历史文件。补发旧 Release 时必须使用同版本正文。已发布的程序包、源码 ZIP 和校验文件保留原样，文档修正不代表重新打包或重新完成程序测试。

`Package.ps1` 仍负责从公开文件清单建立干净副本，在副本中构建、测试并生成本地便携包和源码包。源码包保留 `src/App`、`src/Tasks`、`src/UI`、`src/Windows` 的目录结构，工程文件、共享清单、共享脚本与开发说明一并保留；个人待办、日志、调试输出和本机自启动登记继续排除。

```powershell
powershell -NoProfile -File .\Package.ps1 -Version 1.19.0
```

`Package.ps1` 核对 `VERSION`、`src/App/AssemblyInfo.cs` 中的文件版本与构建所得 EXE 的版本，默认输出到 `release/v1.19.0/`。可用 `-OutputDirectory` 指定其他项目内目录。同一位置再次打包时，上一批源码目录、ZIP、摘要和报告会保存在 `archive/packages/v版本号/previous-bundles-*`，供本地回退。待办数据请另行备份整个 `Data`。

日常开发只需构建。打包脚本会分别检查两个 ZIP 的文件清单及每个文件的 SHA-256，生成 `PACKAGE-REPORT.txt` 和 `SHA256SUMS.txt`，不会上传仓库或创建 Release。将本次干净源码目录与远端当前分支逐路径核对。尤其注意 `README.md` 引用的图片应位于 `docs/images/`，历史发布说明位于 `docs/releases/`。先补齐正确路径，再清理已确认的错位副本。

合并至 `main` 后，建议从该提交重新下载源码并解压至独立目录，运行 `Build.ps1 -Test` 核对线上工程。确认文档链接、测试和附件摘要后，再将 `v1.19.0` 标签指向已核验的提交。保留 Windows v1.18.3 及此前版本和 Mac 版本的原有标签与 Release。

发布前运行全部测试，并以本次 `PACKAGE-REPORT.txt`、测试日志和文件摘要为核对依据；没有完成的检查不得写成已通过。打包成功不等于已经完成原生桌面实机试用，也不代表已经发布到 GitHub。

公开发布的网页步骤见 [PUBLISHING.md](PUBLISHING.md)；登录自启动行为见 [STARTUP.md](STARTUP.md)。
