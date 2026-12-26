using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace CornerTodo
{
    /// <summary>Projects stored rules and forwards explicit commands; owns no task data.</summary>
    internal sealed class RecurringTasksWindow : Window
    {
        private readonly Func<TodoState> snapshot;
        private readonly Action<string> edit;
        private readonly Func<string, bool, bool> pause;
        private readonly Func<string, bool> stop;
        private readonly Action resolveMissed;
        private readonly Func<DateTime> clock;
        private readonly Func<RecurrenceSummary> getSummary;
        private readonly StackPanel rules;
        private readonly TextBlock status;
        private readonly TextBlock count, pending;
        private readonly Border pendingBar;
        private readonly Button resolve;

        internal RecurringTasksWindow(Func<TodoState> snapshot, Action<string> edit,
            Func<string, bool, bool> pause, Func<string, bool> stop, Action resolveMissed, Func<DateTime> clock = null,
            Func<RecurrenceSummary> getSummary = null)
        {
            this.snapshot = snapshot; this.edit = edit; this.pause = pause; this.stop = stop;
            this.resolveMissed = resolveMissed; this.clock = clock ?? delegate { return DateTime.Now; };
            this.getSummary = getSummary;
            Title = "重复任务管理"; Width = 560; Height = 530; MinWidth = 320; MinHeight = 280;
            Background = Theme.Brush("#F4F9FB"); Foreground = Theme.Ink; FontSize = 14;
            FontFamily = new FontFamily("Microsoft YaHei UI"); ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterScreen; UseLayoutRounding = true;
            var root = new Grid { Margin = new Thickness(22, 18, 22, 18) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Content = root;
            var heading = new WrapPanel();
            var title = Theme.Text("重复任务", 22, Theme.Ink); title.FontWeight = FontWeights.SemiBold;
            heading.Children.Add(title);
            count = Theme.Text("", 13, Theme.Muted); count.VerticalAlignment = VerticalAlignment.Center;
            count.Margin = new Thickness(12, 0, 0, 0);
            heading.Children.Add(count); root.Children.Add(heading);
            var pendingRow = new Grid();
            pendingRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            pendingRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            pending = Theme.Text("", 13, Theme.Urgent); pending.VerticalAlignment = VerticalAlignment.Center;
            pending.FontWeight = FontWeights.SemiBold; pendingRow.Children.Add(pending);
            resolve = new Button { Content = "处理遗漏", Style = Theme.FlatButton(), Padding = new Thickness(8, 6, 8, 6) };
            AutomationProperties.SetName(resolve, "处理遗漏周期");
            resolve.Click += delegate { if (this.resolveMissed != null) this.resolveMissed(); Refresh(); };
            Grid.SetColumn(resolve, 1); pendingRow.Children.Add(resolve);
            pendingBar = new Border { Child = pendingRow, Background = Theme.Brush("#FFF5E4"), Padding = new Thickness(12, 1, 4, 1),
                CornerRadius = new CornerRadius(6), Margin = new Thickness(0, 10, 0, 4) };
            Grid.SetRow(pendingBar, 1); root.Children.Add(pendingBar);
            rules = new StackPanel();
            var scroll = new ScrollViewer { Content = rules, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Style = Theme.PanelScrollViewer(), Foreground = Theme.Muted };
            AutomationProperties.SetName(scroll, "重复规则列表"); Grid.SetRow(scroll, 2); root.Children.Add(scroll);
            status = Theme.Text("", 12, Theme.Warning); status.Margin = new Thickness(0, 6, 0, 0);
            status.Visibility = Visibility.Collapsed;
            AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
            AutomationProperties.SetName(status, "重复规则操作提示"); Grid.SetRow(status, 3); root.Children.Add(status);
            var footer = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var hint = Theme.Text("暂停或停止只影响后续生成，已有事项会保留。", 12, Theme.Muted);
            hint.Margin = new Thickness(0, 0, 10, 0); hint.VerticalAlignment = VerticalAlignment.Center; footer.Children.Add(hint);
            var close = new Button { Content = "关闭", IsCancel = true, Style = Theme.FlatButton(), MinWidth = 65 };
            AutomationProperties.SetName(close, "关闭重复任务管理"); close.Click += delegate { Close(); };
            Grid.SetColumn(close, 1); footer.Children.Add(close); Grid.SetRow(footer, 4); root.Children.Add(footer);
            Refresh();
        }

        internal void Refresh()
        {
            TodoState current = snapshot(); DateTime now = clock(); rules.Children.Clear();
            var active = current.RecurringRules.Where(rule => !rule.IsStopped).OrderBy(rule => rule.Text, StringComparer.CurrentCulture).ThenBy(rule => rule.Id, StringComparer.Ordinal).ToList();
            RecurrenceSummary summary = getSummary == null ? null : getSummary();
            long missed = summary == null ? 0 : summary.MissedCount;
            count.Text = active.Count == 0 ? "暂无重复规则" : "共 " + active.Count + " 条规则";
            pending.Text = summary == null ? "检查遗漏周期" : (missed > 0 ? missed + " 期遗漏" : "") +
                (summary.DueTodayCount == 0 ? "" : (missed > 0 ? "  ·  " : "") + "今天待生成 " + summary.DueTodayCount + " 项");
            resolve.Content = missed == 0 && summary != null ? "生成今日事项" : "处理遗漏";
            resolve.IsEnabled = active.Count > 0 && (summary == null || summary.TotalCount > 0);
            pendingBar.Visibility = resolve.IsEnabled ? Visibility.Visible : Visibility.Collapsed;
            if (active.Count == 0) {
                var empty = Theme.Text("添加或编辑普通事项时，勾选“重复任务”即可创建规则。", 13, Theme.Muted);
                empty.Margin = new Thickness(0, 20, 0, 20); rules.Children.Add(empty);
            }
            foreach (var rule in active) rules.Children.Add(RuleRow(rule, now));
        }

        private FrameworkElement RuleRow(RecurringTaskRule rule, DateTime now)
        {
            var row = new Grid { Margin = new Thickness(0, 10, 0, 10) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var content = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
            var heading = new WrapPanel { Margin = new Thickness(0, 0, 0, 5) };
            var title = Theme.Text(rule.Text, 15, Theme.Ink); title.FontWeight = FontWeights.SemiBold;
            title.Margin = new Thickness(0, 0, 8, 0);
            heading.Children.Add(title);
            DateTime? next = RecurringTasks.NextOccurrence(rule, now);
            bool exhausted = !rule.IsPaused && !next.HasValue && rule.Recurrence.Frequency == RecurrenceFrequency.SelectedDates;
            var state = Theme.Text(rule.IsPaused ? "已暂停" : exhausted ? "无后续日期" : "已启用", 11, rule.IsPaused || exhausted ? Theme.Muted : Theme.Accent);
            state.FontWeight = FontWeights.SemiBold;
            heading.Children.Add(new Border { Child = state, CornerRadius = new CornerRadius(4), VerticalAlignment = VerticalAlignment.Center,
                Background = Theme.Brush(rule.IsPaused || exhausted ? "#E7EFF3" : "#E2F3F3"), Padding = new Thickness(6, 2, 6, 2) });
            content.Children.Add(heading);
            string deadline = !rule.HasDeadline ? "未设截止" : (rule.DeadlineOffsetDays == 0 ? "当天" : "顺延" + rule.DeadlineOffsetDays + "天") +
                (rule.HasTime ? " " + TimeSpan.FromTicks(rule.DeadlineTimeTicks).ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " " : "") + "截止";
            string reminder = rule.ReminderEnabled ? "  ·  " + ReminderRules.FormatLeadTime(rule.ReminderMinutesBefore) + "提醒" : "";
            content.Children.Add(Theme.Text(RecurringTasks.Label(rule.Recurrence) + "  ·  " + deadline + reminder, 12, Theme.Muted));
            if (!exhausted && !rule.IsPaused) {
                var upcoming = Theme.Text(next.HasValue ? "下次生成  " + next.Value.ToString(
                    next.Value.Year == now.Year ? "M月d日" : "yyyy年M月d日", CultureInfo.InvariantCulture) : "没有后续日期", 12, Theme.Muted);
                upcoming.Margin = new Thickness(0, 3, 0, 0);
                content.Children.Add(upcoming);
            }
            row.Children.Add(content);
            var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
            row.SizeChanged += delegate(object sender, SizeChangedEventArgs args) {
                if (!args.WidthChanged) return;
                bool narrow = row.ActualWidth < 390;
                Grid.SetRow(actions, narrow ? 1 : 0);
                Grid.SetColumn(actions, narrow ? 0 : 1);
            };
            AddAction(actions, "编辑", "编辑后续规则：" + rule.Text, delegate { if (edit != null) edit(rule.Id); Refresh(); });
            AddAction(actions, rule.IsPaused ? "恢复" : "暂停", "切换重复规则：" + rule.Text, delegate {
                bool success = pause != null && pause(rule.Id, !rule.IsPaused);
                Report(success, "操作未保存。若有遗漏周期，请先点击“处理遗漏”后重试。");
            });
            var more = new Button { Content = MenuDesign.Icon("more", Theme.Muted), Style = Theme.FlatButton(),
                Padding = new Thickness(6), MinWidth = 32, ToolTip = "更多操作" };
            AutomationProperties.SetName(more, "更多操作：" + rule.Text);
            var menu = new ContextMenu { PlacementTarget = more, Placement = PlacementMode.Bottom };
            var stopItem = new MenuItem { Header = "停止后续重复", Foreground = Theme.Warning, Icon = MenuDesign.Icon("stop", Theme.Warning) };
            AutomationProperties.SetName(stopItem, "停止后续重复：" + rule.Text);
            stopItem.Click += delegate {
                bool success = stop != null && stop(rule.Id);
                Report(success, "尚未停止后续重复，已有规则保持原样。");
            };
            menu.Items.Add(stopItem); MenuDesign.Apply(menu);
            more.ContextMenu = menu; more.Click += delegate { menu.IsOpen = true; };
            actions.Children.Add(more);
            Grid.SetColumn(actions, 1); row.Children.Add(actions);
            return new Border { Child = row, BorderBrush = Theme.Brush("#D3E1E7"), BorderThickness = new Thickness(0, 0, 0, 1) };
        }

        private void Report(bool success, string failure)
        {
            status.Text = success ? "" : failure;
            status.Visibility = success ? Visibility.Collapsed : Visibility.Visible;
            if (success) Refresh();
        }

        private static void AddAction(Panel panel, string label, string name, Action action)
        {
            var button = new Button { Content = label, Style = Theme.FlatButton(), Padding = new Thickness(7, 5, 7, 5), MinWidth = 44 };
            AutomationProperties.SetName(button, name); button.Click += delegate { action(); }; panel.Children.Add(button);
        }
    }

    internal sealed class RecurrenceCatchUpWindow : Window
    {
        internal RecurrenceCatchUpWindow(long missed, int dueToday, Func<bool, bool> resolve, bool singleRule = false)
        {
            Title = "处理遗漏周期"; Width = 480; Height = 290; MinWidth = 320; MinHeight = 255;
            Background = Theme.Brush("#F4F9FB"); Foreground = Theme.Ink; FontSize = 14;
            FontFamily = new FontFamily("Microsoft YaHei UI"); ShowInTaskbar = false; WindowStartupLocation = WindowStartupLocation.CenterScreen;
            var root = new Grid { Margin = new Thickness(20, 15, 20, 15) }; Content = root;
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var body = new StackPanel();
            root.Children.Add(new ScrollViewer { Content = body, Style = Theme.PanelScrollViewer(), Foreground = Theme.Muted,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            var heading = new WrapPanel();
            var title = Theme.Text("处理遗漏周期", 21, Theme.Ink); title.FontWeight = FontWeights.SemiBold;
            title.Margin = new Thickness(0, 0, 14, 0); heading.Children.Add(title);
            var scope = Theme.Text(singleRule ? "仅当前规则" : "全部已启用的规则", 12, Theme.Accent);
            scope.FontWeight = FontWeights.SemiBold;
            heading.Children.Add(new Border { Child = scope, Background = Theme.Brush("#E2F3F3"), CornerRadius = new CornerRadius(5),
                Padding = new Thickness(7, 3, 7, 3), VerticalAlignment = VerticalAlignment.Center });
            body.Children.Add(heading);
            var summary = new WrapPanel { Margin = new Thickness(0, 10, 0, 10) };
            var backlog = Theme.Text("有 " + missed + " 期遗漏", 15, Theme.Ink); backlog.FontWeight = FontWeights.SemiBold;
            backlog.Margin = new Thickness(0, 0, 12, 0); summary.Children.Add(backlog);
            var today = Theme.Text(dueToday > 0 ? "今天另有 " + dueToday + " 项待生成" : "今天没有待生成的事项", 13, Theme.Muted);
            today.VerticalAlignment = VerticalAlignment.Center; summary.Children.Add(today);
            body.Children.Add(summary);
            var choices = new StackPanel();
            body.Children.Add(new Border { Child = choices, Background = Brushes.White, Padding = new Thickness(12, 6, 12, 6),
                BorderThickness = new Thickness(1), BorderBrush = Theme.Brush("#D9E6EB"), CornerRadius = new CornerRadius(8) });
            string create = "补建过去 " + missed + " 期" + (dueToday > 0 ? "，同时生成今天的 " + dueToday + " 项。" : "。");
            if (missed + dueToday > RecurringTasks.MaximumBatchSize)
                create = "分批补建遗漏及当期事项，每批最多 " + RecurringTasks.MaximumBatchSize + " 项，余下可继续处理。";
            string skip = dueToday > RecurringTasks.MaximumBatchSize ? "只处理当期事项，超出单批上限需继续处理。" :
                dueToday > 0 ? "只生成今天的 " + dueToday + " 项。" : "不生成新事项。";
            AddChoice(choices, "补建遗漏", Theme.Accent, create);
            AddChoice(choices, "跳过遗漏", Theme.Urgent, skip + "跳过后无法再次补建。");
            var note = Theme.Text("两种方式都会保留已有事项和完成记录。", 12, Theme.Muted);
            note.Margin = new Thickness(0, 9, 0, 0); body.Children.Add(note);
            var error = Theme.Text("", 12, Theme.Warning); Grid.SetRow(error, 1); root.Children.Add(error);
            error.Visibility = Visibility.Collapsed; AutomationProperties.SetLiveSetting(error, AutomationLiveSetting.Polite);
            var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
            var later = new Button { Content = "稍后处理", IsCancel = true, Style = Theme.FlatButton(), Margin = new Thickness(0, 0, 6, 0) };
            later.Click += delegate { Close(); }; AutomationProperties.SetName(later, "稍后处理遗漏周期"); buttons.Children.Add(later);
            foreach (bool include in new[] { false, true }) {
                bool includeMissed = include;
                var button = new Button { Content = includeMissed ? "补建遗漏" : "跳过遗漏", Style = includeMissed ? Theme.PrimaryButton() : Theme.FlatButton(), Margin = new Thickness(5, 0, 0, 0), Padding = new Thickness(12, 7, 12, 7) };
                AutomationProperties.SetName(button, includeMissed ? "补建遗漏周期" : "跳过遗漏周期");
                button.Click += delegate {
                    if (resolve(includeMissed)) { DialogResult = true; }
                    else {
                        error.Text = "保存失败，遗漏周期仍保留，请重试。";
                        error.Visibility = Visibility.Visible;
                    }
                };
                buttons.Children.Add(button);
            }
            Grid.SetRow(buttons, 2); root.Children.Add(buttons);
        }

        private static void AddChoice(StackPanel host, string name, Brush color, string explanation)
        {
            var line = new DockPanel { Margin = new Thickness(0, 6, 0, 6) };
            var label = Theme.Text(name, 14, color); label.Width = 82; label.FontWeight = FontWeights.SemiBold;
            line.Children.Add(label);
            line.Children.Add(Theme.Text(explanation, 13, Theme.Ink));
            host.Children.Add(line);
        }
    }
}
