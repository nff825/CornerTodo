using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace CornerTodo
{
    /// <summary>Projects rows and forwards requests without editing task or settings objects.</summary>
    internal sealed class TaskListView
    {
        private readonly TodoViewActions actions;
        private readonly List<Action<DateTime>> timeRefreshers = new List<Action<DateTime>>();
        private Dictionary<string, RecurringTaskRule> recurringRules = new Dictionary<string, RecurringTaskRule>(StringComparer.Ordinal);
        internal StackPanel List { get; private set; }

        internal TaskListView(TodoViewActions actions)
        {
            if (actions == null) throw new ArgumentNullException("actions");
            this.actions = actions;
            List = new StackPanel();
        }

        internal void Render(TodoState state, DateTime now, PanelPalette palette)
        {
            List.Children.Clear();
            timeRefreshers.Clear();
            recurringRules = state.RecurringRules.ToDictionary(rule => rule.Id, StringComparer.Ordinal);
            var pending = TodoRules.Pending(state).ToList();
            var completed = TodoRules.Completed(state).ToList();
            if (state.Items.Count == 0) {
                var welcome = new StackPanel { Margin = new Thickness(0, 34, 0, 18), HorizontalAlignment = HorizontalAlignment.Center };
                welcome.Children.Add(MenuDesign.Icon("done", palette.Accent, 30));
                var first = Theme.Text("添加第一条待办", 16 * palette.TextScale, palette.Ink);
                first.FontWeight = FontWeights.SemiBold; first.TextAlignment = TextAlignment.Center;
                first.Margin = new Thickness(0, 10, 0, 4); welcome.Children.Add(first);
                var tip = Theme.Text("点击下方「添加待办」或按 Ctrl + N", 12 * palette.TextScale, palette.Muted);
                tip.TextAlignment = TextAlignment.Center; welcome.Children.Add(tip);
                List.Children.Add(welcome);
                return;
            }
            var section = new Grid { Margin = new Thickness(0, 0, 0, 7) };
            section.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            section.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var heading = Theme.Text("未完成  " + pending.Count, 14, palette.Ink); heading.FontWeight = FontWeights.SemiBold;
            heading.VerticalAlignment = VerticalAlignment.Center; section.Children.Add(heading);
            var sorting = new Button { Content = Caption(SortLabel(state.Settings.SortMode), "down", palette.Muted, 11, false), FontSize = 11,
                Style = palette.ButtonStyle, Foreground = palette.Muted, Padding = new Thickness(6, 5, 2, 5) };
            AutomationProperties.SetName(sorting, "排序方式");
            sorting.ToolTip = "选择未完成事项的排序方式";
            sorting.ContextMenu = SortMenu(state.Settings.SortMode, sorting);
            sorting.Click += delegate { sorting.ContextMenu.IsOpen = true; };
            Grid.SetColumn(sorting, 1); section.Children.Add(sorting); List.Children.Add(section);
            if (pending.Count == 0)
            {
                var empty = Theme.Text("当前待办都已完成。", 14, palette.Muted);
                empty.Margin = new Thickness(0, 15, 0, 22); List.Children.Add(empty);
            }
            foreach (var item in pending) List.Children.Add(TaskRow(item, now, palette, state.Settings.ProgressMode));
            List.Children.Add(new Border { Height = 1, Background = palette.Separator, Margin = new Thickness(0, 14, 0, 11) });
            var completedToggle = new Button { Content = Caption("已完成  " + completed.Count, state.Settings.CompletedCollapsed ? "right" : "down", palette.Muted, 14, true),
                Style = palette.ButtonStyle, FontSize = 14, FontWeight = FontWeights.SemiBold,
                Foreground = palette.Muted, HorizontalContentAlignment = HorizontalAlignment.Left, HorizontalAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(0, 3, 10, 7) };
            AutomationProperties.SetName(completedToggle, state.Settings.CompletedCollapsed ? "展开已完成" : "收起已完成");
            completedToggle.Click += delegate { if (actions.ToggleCompletedSection != null) actions.ToggleCompletedSection(); };
            List.Children.Add(completedToggle);
            if (!state.Settings.CompletedCollapsed)
            {
                foreach (var item in completed) List.Children.Add(TaskRow(item, now, palette, state.Settings.ProgressMode));
                if (completed.Count == 0)
                {
                    var empty = Theme.Text("完成的事项会保留在这里", 12, palette.Muted); empty.Margin = new Thickness(0, 5, 0, 10); List.Children.Add(empty);
                }
            }
        }

        private static StackPanel Caption(string text, string icon, Brush color, double size, bool leading)
        {
            var line = new StackPanel { Orientation = Orientation.Horizontal };
            var arrow = MenuDesign.Icon(icon, color, leading ? 16 : 12);
            arrow.Margin = leading ? new Thickness(0, 0, 5, 0) : new Thickness(4, 0, 0, 0);
            var label = Theme.Text(text, size, color);
            label.VerticalAlignment = VerticalAlignment.Center;
            if (leading) line.Children.Add(arrow);
            line.Children.Add(label);
            if (!leading) line.Children.Add(arrow);
            return line;
        }

        // Measure the actual tools (including file count and font scale). Keep the same
        // controls during resizing so keyboard focus and drag/drop targets remain valid.
        private sealed class TaskContent : Panel
        {
            private readonly TextBlock title;
            private readonly TextBlock deadline;
            private string deadlineText;
            private readonly bool hasDeadline;
            private readonly UIElement date, tools;
            private bool stacked;
            private const double Gap = 7;

            internal TaskContent(TextBlock title, UIElement date, UIElement tools, TextBlock deadline, bool hasDeadline)
            {
                this.title = title; this.date = date; this.tools = tools;
                this.deadline = deadline; deadlineText = deadline.Text;
                this.hasDeadline = hasDeadline;
                Children.Add(title); Children.Add(date); Children.Add(tools);
            }

            internal void SetDeadline(string value)
            {
                if (deadlineText == value) return;
                deadlineText = value;
                ShowDeadline(ActualWidth);
            }

            private void ShowDeadline(double width)
            {
                // In a narrow row keep the time and the urgency phrase in separate
                // readable groups, rather than breaking in the middle of either.
                int split = deadlineText.IndexOf(" · ", StringComparison.Ordinal);
                string label = hasDeadline && split > 0 && width < 15 * deadline.FontSize
                    ? deadlineText.Substring(0, split) + "\n" + deadlineText.Substring(split + 3) : deadlineText;
                if (deadline.Text != label) deadline.Text = label;
            }

            protected override Size MeasureOverride(Size available)
            {
                ShowDeadline(available.Width);
                tools.Measure(new Size(Double.PositiveInfinity, Double.PositiveInfinity));
                double reserved = tools.DesiredSize.Width + Gap;
                stacked = available.Width - reserved < 10 * title.FontSize;
                title.Measure(new Size(stacked ? available.Width : available.Width - reserved, Double.PositiveInfinity));
                date.Measure(new Size(available.Width, Double.PositiveInfinity));
                double width = stacked ? Math.Max(title.DesiredSize.Width, tools.DesiredSize.Width) : title.DesiredSize.Width + reserved;
                double height = stacked ? title.DesiredSize.Height + 4 + tools.DesiredSize.Height : Math.Max(title.DesiredSize.Height, tools.DesiredSize.Height);
                return new Size(Math.Max(width, date.DesiredSize.Width), height + date.DesiredSize.Height);
            }

            protected override Size ArrangeOverride(Size size)
            {
                double right = size.Width - tools.DesiredSize.Width;
                double top = stacked ? title.DesiredSize.Height : Math.Max(title.DesiredSize.Height, tools.DesiredSize.Height);
                title.Arrange(new Rect(0, 0, stacked ? size.Width : Math.Max(0, right - Gap), title.DesiredSize.Height));
                date.Arrange(new Rect(0, top, size.Width, date.DesiredSize.Height));
                tools.Arrange(new Rect(new Point(stacked ? 0 : right, stacked ? top + date.DesiredSize.Height + 4 : 0), tools.DesiredSize));
                return size;
            }
        }

        private FrameworkElement TaskRow(TodoItem item, DateTime now, PanelPalette palette, ProgressDisplay mode)
        {
            var row = new Grid { Margin = new Thickness(0, 3, 0, 7), Background = Brushes.Transparent, Tag = item.Id };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var check = new CheckBox { Style = palette.CheckStyle, IsChecked = item.IsCompleted, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, 0, 0) };
            AutomationProperties.SetName(check, (item.IsCompleted ? "恢复未完成：" : "完成：") + item.Text);
            check.Click += delegate {
                bool saved = actions.SetCompleted != null && actions.SetCompleted(item, !item.IsCompleted);
                if (!saved) check.IsChecked = item.IsCompleted;
            };
            row.Children.Add(check);
            var textArea = new StackPanel { Margin = new Thickness(0, 2, 5, 0) };
            bool overdue = TodoRules.IsOverdue(item, now);
            bool urgent = TodoRules.IsUrgent(item, now);
            var text = Theme.Text(item.Text, (overdue ? 21 : urgent ? 19 : 15) * palette.TextScale, item.IsCompleted ? palette.Muted : palette.Ink);
            if (overdue || urgent) text.FontWeight = FontWeights.SemiBold;
            if (item.IsCompleted) text.TextDecorations = TextDecorations.Strikethrough;
            var details = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 1, 0, 0) };
            var files = new FileLinkEntry(actions.OpenFiles, "TaskFiles_");
            files.Update(item, palette); details.Children.Add(files.Button);
            var priorityText = Theme.Text(TodoRules.PriorityLabel(item.Priority), 10 * palette.TextScale,
                item.Priority == TaskPriority.High && !item.IsCompleted ? palette.Ink : palette.Muted);
            if (item.Priority == TaskPriority.High && !item.IsCompleted) priorityText.FontWeight = FontWeights.SemiBold;
            var priority = new Border { Child = priorityText, CornerRadius = new CornerRadius(3),
                Padding = new Thickness(5, 2, 5, 2), Margin = new Thickness(0, 2, 0, 0),
                Background = Tint(palette.Ink, 16), Tag = "priority", ToolTip = "优先级：" + priorityText.Text };
            AutomationProperties.SetName(priority, "优先级：" + priorityText.Text); details.Children.Add(priority);
            DateTime? reminderAt = ReminderRules.GetReminderTime(item);
            string reminderDescription = null;
            if (reminderAt.HasValue) {
                DateTime localReminder = reminderAt.Value.Kind == DateTimeKind.Utc ? reminderAt.Value.ToLocalTime() : reminderAt.Value;
                reminderDescription = ReminderRules.FormatLeadTime(item.ReminderMinutesBefore) + "提醒 · " + localReminder.ToString("yyyy年M月d日 HH:mm", CultureInfo.InvariantCulture)
                    + (item.ReminderHandledAt.HasValue ? "（已处理）" : "");
                if (!item.IsCompleted) {
                    var reminder = new Button { Content = new System.Windows.Shapes.Path {
                        Data = Geometry.Parse("M 3,13 L 4.5,11 L 4.5,6 A 4,4 0 0 1 12.5,6 L 12.5,11 L 14,13 Z M 7,15 A 1.5,1.5 0 0 0 10,15"),
                        Stroke = palette.Muted, StrokeThickness = 1.2, Width = 14, Height = 17, Stretch = Stretch.Uniform },
                        Style = palette.ButtonStyle, Width = 24, Height = 26, Padding = new Thickness(4, 3, 4, 3),
                        Margin = new Thickness(3, 0, 0, 0), ToolTip = reminderDescription, Tag = "reminder" };
                    AutomationProperties.SetName(reminder, "查看提醒设置：" + item.Text);
                    reminder.Click += delegate(object sender, RoutedEventArgs e) { e.Handled = true; if (actions.Edit != null) actions.Edit(item); };
                    details.Children.Add(reminder);
                }
            }
            if (!String.IsNullOrWhiteSpace(item.Notes)) {
                var note = new Button { Content = new System.Windows.Shapes.Path {
                    Data = Geometry.Parse("M 2,1 L 10,1 L 14,5 L 14,17 L 2,17 Z M 10,1 L 10,5 L 14,5 M 5,8 L 11,8 M 5,11 L 11,11 M 5,14 L 9,14"),
                    Stroke = palette.Muted, StrokeThickness = 1.2, Width = 14, Height = 18, Stretch = Stretch.Uniform },
                    Style = palette.ButtonStyle, Width = 26, Height = 26, Padding = new Thickness(5, 3, 5, 3),
                    Margin = new Thickness(3, 0, 0, 0), ToolTip = "查看备注" };
                AutomationProperties.SetName(note, "查看备注：" + item.Text);
                note.Click += delegate(object sender, RoutedEventArgs e) {
                    e.Handled = true;
                    if (actions.EditNotes != null) actions.EditNotes(item);
                    else if (actions.Edit != null) actions.Edit(item);
                };
                details.Children.Add(note);
            }
            var due = Theme.Text(AttentionLabel(item, now), (overdue || urgent ? 13 : 12) * palette.TextScale, overdue ? palette.Warning : urgent ? palette.Urgent : palette.Muted);
            due.Tag = "deadline";
            var dateLine = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            dateLine.Children.Add(due);
            HolidayAnnotation holiday = item.HasDeadline ? ChineseHolidayCalendar.On(item.DueDate) : null;
            if (holiday != null) {
                var badge = Theme.Text(holiday.Mark, 11 * palette.TextScale, holiday.IsWorkday ? palette.Urgent : palette.Accent);
                badge.FontWeight = FontWeights.SemiBold; badge.TextWrapping = TextWrapping.NoWrap;
                badge.VerticalAlignment = VerticalAlignment.Center; badge.Margin = new Thickness(4, 0, 0, 0);
                badge.Padding = new Thickness(3, 0, 3, 0); badge.ToolTip = holiday.Description;
                badge.Background = holiday.IsWorkday ? palette.WorkdayTint : palette.HolidayTint;
                AutomationProperties.SetName(badge, holiday.Description);
                dateLine.Children.Add(badge);
            }
            var content = new TaskContent(text, dateLine, details, due, item.HasDeadline);
            textArea.Children.Add(content);
            bool manual = !item.IsCompleted && item.Progress.HasValue && mode != ProgressDisplay.Hidden && mode != ProgressDisplay.Elapsed;
            bool elapsed = !item.IsCompleted && item.HasDeadline && mode != ProgressDisplay.Hidden && mode != ProgressDisplay.Completion &&
                (!manual || mode == ProgressDisplay.Both);
            if (elapsed) textArea.Children.Add(TimeBar(item, now, palette));
            if (manual) textArea.Children.Add(ProgressView.TaskProgress(item, palette, actions));
            Grid.SetColumn(textArea, 1); row.Children.Add(textArea);
            DateTime localDue = item.DueDate.Kind == DateTimeKind.Utc ? item.DueDate.ToLocalTime() : item.DueDate;
            string description = item.Text + (item.HasDeadline ? "\n截止：" + localDue.ToString(item.HasTime ? "yyyy年M月d日 HH:mm" : "yyyy年M月d日") : "\n未设截止");
            if (holiday != null) description += " · " + holiday.Description;
            string extra = "";
            if (item.Progress.HasValue) extra += "\n完成进度 " + item.CompletionPercent + "%";
            if (!String.IsNullOrEmpty(item.RepeatLabel)) extra += "\n重复：" + item.RepeatLabel;
            if (reminderDescription != null) extra += "\n提醒：" + reminderDescription;
            Func<DateTime, string> tooltipText = delegate(DateTime stamp) {
                string start = item.PlannedStart.HasValue ? "\n" + ProgressView.StartLabel(item, stamp) : "";
                string elapsedText = item.IsCompleted || !item.HasDeadline ? "" : "\n" + ProgressLabel(item, stamp);
                return description + start + extra + elapsedText;
            };
            var rowTip = new ToolTip { Content = tooltipText(now) };
            row.ToolTip = rowTip;
            DateTime shownDate = now.Date;
            if (item.HasDeadline || item.PlannedStart.HasValue) timeRefreshers.Add(delegate(DateTime current) {
                if (item.IsCompleted && current.Date == shownDate) return;
                shownDate = current.Date;
                bool past = TodoRules.IsOverdue(item, current), soon = TodoRules.IsUrgent(item, current);
                if (past != overdue || soon != urgent) {
                    overdue = past; urgent = soon;
                    text.FontSize = (past ? 21 : soon ? 19 : 15) * palette.TextScale;
                    text.FontWeight = past || soon ? FontWeights.SemiBold : FontWeights.Normal;
                    due.FontSize = (past || soon ? 13 : 12) * palette.TextScale;
                }
                content.SetDeadline(AttentionLabel(item, current));
                due.Foreground = past ? palette.Warning : soon ? palette.Urgent : palette.Muted;
                rowTip.Content = tooltipText(current);
            });
            var menu = new ContextMenu();
            bool repeated = !String.IsNullOrEmpty(item.RecurringRuleId);
            var edit = new MenuItem { Icon = MenuDesign.Icon("pen", Theme.Muted), Header = repeated ? "编辑本次事项" : "编辑" }; edit.Click += delegate { if (actions.Edit != null) actions.Edit(item); };
            var toggle = new MenuItem { Icon = MenuDesign.Icon("done", Theme.Muted), Header = item.IsCompleted ? "恢复为未完成" : "标记为已完成" };
            toggle.Click += delegate { if (actions.SetCompleted != null) actions.SetCompleted(item, !item.IsCompleted); };
            var delete = new MenuItem { Icon = MenuDesign.Icon("trash", Theme.Warning), Foreground = Theme.Warning, Header = repeated ? "删除本次事项" : "删除" }; delete.Click += delegate { if (actions.Delete != null) actions.Delete(item); };
            menu.Items.Add(edit); menu.Items.Add(toggle);
            var relatedFiles = new MenuItem { Header = "相关文件", Icon = MenuDesign.Icon("files", Theme.Muted) };
            relatedFiles.Click += delegate { if (actions.OpenFiles != null) actions.OpenFiles(item, row); };
            menu.Items.Add(relatedFiles);
            RecurringTaskRule rule;
            if (repeated && recurringRules.TryGetValue(item.RecurringRuleId, out rule) && !rule.IsStopped) {
                menu.Items.Add(new Separator());
                var editRule = new MenuItem { Header = "修改后续重复规则", Icon = MenuDesign.Icon("repeat", Theme.Muted) };
                editRule.Click += delegate { if (actions.EditRecurringRule != null) actions.EditRecurringRule(item); }; menu.Items.Add(editRule);
                bool pauseRequested = !rule.IsPaused;
                var pause = new MenuItem { Icon = MenuDesign.Icon(rule.IsPaused ? "repeat" : "pause", Theme.Muted), Header = rule.IsPaused ? "恢复后续生成" : "暂停后续生成" };
                pause.Click += delegate { if (actions.SetRecurringPaused != null) actions.SetRecurringPaused(item, pauseRequested); }; menu.Items.Add(pause);
                var stop = new MenuItem { Header = "停止后续重复", Foreground = Theme.Warning, Icon = MenuDesign.Icon("stop", Theme.Warning) };
                stop.Click += delegate { if (actions.StopRecurringRule != null) actions.StopRecurringRule(item); }; menu.Items.Add(stop);
            }
            menu.Items.Add(new Separator()); menu.Items.Add(delete);
            if (actions.TrackMenu != null) actions.TrackMenu(menu);
            row.ContextMenu = menu;
            textArea.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e) {
                DependencyObject target = e.OriginalSource as DependencyObject;
                while (target != null && target != textArea) {
                    if (target is ButtonBase || target is TextBoxBase) return;
                    target = target is Visual ? VisualTreeHelper.GetParent(target) : LogicalTreeHelper.GetParent(target);
                }
                if (e.ClickCount == 2) { if (actions.Edit != null) actions.Edit(item); e.Handled = true; }
            };
            return row;
        }

        private ContextMenu SortMenu(TaskSortMode mode, Button target)
        {
            var menu = new ContextMenu { PlacementTarget = target, Placement = PlacementMode.Bottom };
            foreach (TaskSortMode choice in new[] { TaskSortMode.Deadline, TaskSortMode.Priority }) {
                TaskSortMode value = choice;
                var option = new MenuItem { Header = SortLabel(value), IsCheckable = true, IsChecked = mode == value,
                    Tag = value, ToolTip = value == TaskSortMode.Priority ? "高 → 中 → 低，同级有截止的在前，无截止的在后" : "有截止的按日期排列，无截止的在后" };
                option.Click += delegate {
                    bool saved = actions.SetSortMode != null && actions.SetSortMode(value);
                    // State belongs to the coordinator. Keep the existing projection
                    // intact if persistence failed, including clicking the current mode.
                    foreach (MenuItem entry in menu.Items)
                        entry.IsChecked = (TaskSortMode)entry.Tag == (saved ? value : mode);
                };
                menu.Items.Add(option);
            }
            if (actions.TrackMenu != null) actions.TrackMenu(menu);
            return menu;
        }

        private static string SortLabel(TaskSortMode value)
        {
            return value == TaskSortMode.Priority ? "优先级优先" : "截止时间优先";
        }

        private static string AttentionLabel(TodoItem item, DateTime now)
        {
            return (item.PlannedStart.HasValue ? ProgressView.StartLabel(item, now) + " · " : "") + TodoRules.FormatDue(item, now, true) + TodoRules.AttentionSuffix(item, now)
                + (String.IsNullOrEmpty(item.RepeatLabel) ? "" : " · ↻ " + item.RepeatLabel);
        }

        private static string ElapsedPercent(TodoItem item, DateTime now)
        {
            // Round down until the actual deadline, so 99.9% never says it is due.
            double progress = TodoRules.TimeProgress(item, now);
            int percent = progress >= 1 ? 100 : (int)Math.Min(99, Math.Floor(progress * 100 + 0.00000001));
            return percent.ToString(CultureInfo.InvariantCulture) + "%";
        }

        private static string ProgressLabel(TodoItem item, DateTime now)
        {
            return "时间已用 " + ElapsedPercent(item, now) + "，按截止时间自动计算";
        }

        internal void UpdateTimes(DateTime now)
        {
            // Update the current controls while hovered; preserve ordering, focus,
            // menus and scroll position until the coordinator can safely repaint.
            foreach (Action<DateTime> refresh in timeRefreshers) refresh(now);
        }

        private FrameworkElement TimeBar(TodoItem item, DateTime now, PanelPalette palette)
        {
            double progress = TodoRules.TimeProgress(item, now);
            Brush color = TodoRules.IsOverdue(item, now) ? palette.Warning : TodoRules.IsUrgent(item, now) ? palette.Urgent : palette.Accent;
            var line = new DockPanel();
            var number = Theme.Text("时间 " + ElapsedPercent(item, now), 12 * palette.TextScale, palette.Muted);
            number.MinWidth = 70 * palette.TextScale; number.TextAlignment = TextAlignment.Right;
            number.Margin = new Thickness(7, 2, 0, 2); number.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(number, Dock.Right); line.Children.Add(number);
            var tooltip = new ToolTip { Content = ProgressLabel(item, now) };
            var hitArea = new Grid { Height = 11, Background = Brushes.Transparent, Tag = "time-progress", ToolTip = tooltip };
            AutomationProperties.SetName(hitArea, item.Text + "：" + ProgressLabel(item, now));
            var track = new Border { Height = 3, CornerRadius = new CornerRadius(1.5),
                VerticalAlignment = VerticalAlignment.Center, Background = Tint(palette.Muted, 35) };
            var fillLayout = new Grid { Height = 3, VerticalAlignment = VerticalAlignment.Center };
            fillLayout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(progress, GridUnitType.Star) });
            fillLayout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1 - progress, GridUnitType.Star) });
            var fill = new Border { Height = 3, CornerRadius = new CornerRadius(1.5), Background = color,
                Tag = "time-fill", Visibility = progress <= 0 ? Visibility.Hidden : Visibility.Visible };
            fillLayout.Children.Add(fill);
            hitArea.Children.Add(track); hitArea.Children.Add(fillLayout);
            line.Children.Add(hitArea);
            number.ToolTip = "时间进度随时间自动变化。要手动填写，请在编辑中开启「跟踪完成进度」。";
            timeRefreshers.Add(delegate(DateTime current) {
                double fraction = TodoRules.TimeProgress(item, current);
                fillLayout.ColumnDefinitions[0].Width = new GridLength(fraction, GridUnitType.Star);
                fillLayout.ColumnDefinitions[1].Width = new GridLength(1 - fraction, GridUnitType.Star);
                fill.Visibility = fraction <= 0 ? Visibility.Hidden : Visibility.Visible;
                fill.Background = TodoRules.IsOverdue(item, current) ? palette.Warning : TodoRules.IsUrgent(item, current) ? palette.Urgent : palette.Accent;
                number.Text = "时间 " + ElapsedPercent(item, current);
                tooltip.Content = ProgressLabel(item, current);
                AutomationProperties.SetName(hitArea, item.Text + "：" + ProgressLabel(item, current));
            });
            return line;
        }

        private static Brush Tint(SolidColorBrush brush, byte alpha)
        {
            Color color = brush.Color;
            var result = new SolidColorBrush(Color.FromArgb(alpha, color.R, color.G, color.B)); result.Freeze(); return result;
        }
    }
}
