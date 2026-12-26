using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace CornerTodo
{
    internal sealed partial class MainWindow
    {
        private static MenuItem Command(string label, string symbol, string tag, Action run = null)
        {
            var item = new MenuItem { Header = label, Tag = tag };
            if (symbol != null) item.Icon = MenuDesign.Icon(symbol, Theme.Muted, 18);
            if (run != null) item.Click += delegate { run(); };
            return item;
        }

        private MenuItem ProgressMenu()
        {
            var menu = new MenuItem { Header = "进度显示" };
            string[] labels = { "自动", "仅时间进度", "仅完成进度", "同时显示", "隐藏进度条" };
            foreach (ProgressDisplay mode in Enum.GetValues(typeof(ProgressDisplay))) {
                var option = new MenuItem { Header = labels[(int)mode], IsCheckable = true, Tag = mode };
                if ((int)mode == 0) option.InputGestureText = "完成优先";
                option.Click += delegate {
                    Execute(delegate { session.SetProgressDisplay(mode, state.Settings.QuadrantOverview); }, "进度显示方式未保存。", true);
                };
                menu.Items.Add(option);
            }
            menu.Items.Add(new Separator());
            var summary = new MenuItem { Header = "收起时显示四象限进度", IsCheckable = true,
                ToolTip = "面板收起和贴边时，按象限显示已跟踪的未完成任务平均进度。" };
            summary.Click += delegate {
                if (Execute(delegate { session.SetProgressDisplay(state.Settings.ProgressMode, !state.Settings.QuadrantOverview); },
                    "四象限进度设置未保存。", true)) UpdateExpansion(true, true);
            };
            menu.Items.Add(summary);
            menu.SubmenuOpened += delegate {
                foreach (var child in menu.Items.OfType<MenuItem>())
                    child.IsChecked = child == summary ? state.Settings.QuadrantOverview : Object.Equals(child.Tag, state.Settings.ProgressMode);
            };
            return menu;
        }

        private ContextMenu BuildMenu()
        {
            var menu = new ContextMenu { MinWidth = 260 };
            var create = Command("添加待办", "plus", "add", delegate { Edit(null); });
            create.InputGestureText = "Ctrl + N"; create.FontWeight = FontWeights.SemiBold;
            create.Foreground = Theme.Accent;
            menu.Items.Add(create);
            menu.Items.Add(Command("截止日历", "calendar", "deadline-calendar", OpenDeadlineCalendar));
            menu.Items.Add(Command("四象限", "grid", "quadrant-view", OpenQuadrants));
            var completed = Command("收起已完成", "done", "completed-toggle", delegate {
                Execute(delegate { session.SetCompletedCollapsed(!state.Settings.CompletedCollapsed); }, "保存失败，修改尚未保存。", true);
            });
            menu.Items.Add(completed);
            menu.Items.Add(new Separator());

            var repeat = Command("重复任务", "repeat", "recurring");
            repeat.Items.Add(Command("管理重复任务", "repeat", "recurring-management", ManageRecurringTasks));
            repeat.Items.Add(Command("处理遗漏周期", "calendar", "recurring-catch-up", delegate { ResolveMissedRecurrences(false); }));
            menu.Items.Add(repeat);
            var data = Command("数据与备份", "files", "data");
            data.Items.Add(Command("导出待办记录", "files", "export-records", OpenRecordExport));
            data.Items.Add(new Separator());
            var import = Command("导入旧数据", "files", "import-existing-data", delegate { OpenDataImport(false); });
            var restore = Command("恢复历史备份", "calendar", "restore-daily-backup", delegate { OpenDataImport(false, true); });
            import.IsEnabled = restore.IsEnabled = !preview;
            data.Items.Add(import); data.Items.Add(restore);
            menu.Items.Add(data);
            menu.Items.Add(new Separator());

            menu.Items.Add(Command("外观设置", "look", "appearance", EditAppearance));
            var progress = ProgressMenu();
            progress.Icon = MenuDesign.Icon("progress", Theme.Muted, 18);
            menu.Items.Add(progress);
            var display = Command("显示方式", "display", "display-mode");
            var desktop = Command("仅在桌面", null, "display-desktop");
            var floating = Command("悬浮置顶", null, "display-floating");
            desktop.IsCheckable = floating.IsCheckable = true;
            desktop.ToolTip = "仅在桌面显示（默认）";
            floating.ToolTip = "悬浮在其他窗口上方";
            display.Items.Add(desktop); display.Items.Add(floating); display.Items.Add(new Separator());
            display.Items.Add(Command("恢复清晰浅色", "look", "restore-light", delegate {
                AppearanceSettings current = AppearanceSettings.Normalize(state.Settings.Appearance);
                TrySaveAppearance(current.WithColorsFrom(AppearanceSettings.CreateLight()));
            }));
            menu.Items.Add(display);
            var behavior = Command("面板行为", "sliders", "panel-behavior");
            var automatic = new MenuItem { Header = "随截止时间扩大", IsCheckable = true, IsChecked = state.Settings.EffectiveAutoExpand, Tag = "auto-expand",
                ToolTip = "桌面与悬浮模式分别保存。悬浮模式默认关闭，使用常态尺寸。" };
            automatic.Click += delegate {
                if (Execute(delegate { session.SetAutoExpand(automatic.IsChecked); }, "保存失败，修改尚未保存。", true))
                    UpdateExpansion(true, true);
                automatic.IsChecked = state.Settings.EffectiveAutoExpand;
            };
            behavior.Items.Add(automatic);
            var edgeAutoHide = new MenuItem { Header = "贴边自动收起", IsCheckable = true,
                IsChecked = state.Settings.EdgeAutoHide, Tag = "edge-auto-hide",
                ToolTip = "默认关闭。开启后拖至主屏右侧贴边；鼠标离开后收起，点击胶囊展开。" };
            edgeAutoHide.Click += delegate {
                if (!TrySetEdgeAutoHide(edgeAutoHide.IsChecked)) edgeAutoHide.IsChecked = state.Settings.EdgeAutoHide;
            };
            behavior.Items.Add(edgeAutoHide);
            behavior.Items.Add(new Separator());
            behavior.Items.Add(Command("恢复右上角位置", "display", "reset-position", ResetPosition));
            menu.Items.Add(behavior);
            menu.Items.Add(new Separator());

            var startup = new StartupMenu(startupManager, preview, delegate(bool enabled) { TrySetStartup(enabled); });
            startup.Icon = MenuDesign.Icon("power", Theme.Muted, 18);
            menu.Items.Add(startup);
            menu.Items.Add(Command("使用说明", "help", "help", OpenHelp));
            menu.Items.Add(Command("退出待办", "exit", "exit", applicationInteraction.RequestExit));

            Action sync = delegate {
                completed.Header = state.Settings.CompletedCollapsed ? "展开已完成" : "收起已完成";
                desktop.IsChecked = !state.Settings.AlwaysOnTop;
                floating.IsChecked = state.Settings.AlwaysOnTop;
                display.InputGestureText = state.Settings.AlwaysOnTop ? "悬浮置顶" : "仅桌面";
                automatic.IsChecked = state.Settings.EffectiveAutoExpand;
                edgeAutoHide.IsChecked = state.Settings.EdgeAutoHide;
            };
            desktop.Click += delegate { TrySetAlwaysOnTop(false); sync(); };
            floating.Click += delegate { TrySetAlwaysOnTop(true); sync(); };
            display.SubmenuOpened += delegate { sync(); };
            behavior.SubmenuOpened += delegate { sync(); };
            menu.Opened += delegate { sync(); startup.Refresh(false); };
            sync();
            TrackMenu(menu);
            return menu;
        }

        private void OpenHelp()
        {
            if (dialogOpen || disposed) return;
            RunPanelDialog(new PanelHelp(store.DataFilePath), true);
        }

        private bool RunPanelDialog(Window dialog, bool alignWithPanel)
        {
            bool previous = dialogOpen;
            dialogOpen = true;
            interaction.StopAnimation();
            try {
                using (applicationInteraction.EnterModal()) {
                    if (alignWithPanel) FitPanelDialog(dialog);
                    return ShowChildDialog(dialog) == true;
                }
            }
            finally {
                dialogOpen = previous;
                if (!previous) ResumeAttention();
            }
        }
    }
}
