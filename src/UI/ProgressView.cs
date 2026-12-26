using System;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace CornerTodo
{
    internal static class ProgressView
    {
        private static FrameworkElement Track(int? percent, Brush fill, PanelPalette palette)
        {
            var grid = new Grid { Height = 4, VerticalAlignment = VerticalAlignment.Center };
            int value = percent.GetValueOrDefault();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(value, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100 - value, GridUnitType.Star) });
            var track = new Border { Background = percent.HasValue ? fill : palette.Muted,
                Opacity = percent.HasValue ? 0.21 : 0.12, CornerRadius = new CornerRadius(2) };
            Grid.SetColumnSpan(track, 2); grid.Children.Add(track);
            if (value > 0) grid.Children.Add(new Border { Background = fill, CornerRadius = new CornerRadius(2) });
            return grid;
        }

        internal static FrameworkElement TaskProgress(TodoItem item, PanelPalette palette, TodoViewActions actions, bool both)
        {
            var box = new StackPanel { Tag = "completion-progress" };
            var line = new DockPanel();
            var number = Theme.Text(item.Progress + "%", 13 * palette.TextScale, palette.Accent);
            number.MinWidth = 56 * palette.TextScale; number.TextAlignment = TextAlignment.Center;
            number.Margin = new Thickness(7, 0, 0, 0);
            number.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(number, Dock.Right); line.Children.Add(number);
            if (both) {
                var label = Theme.Text("完成", 11 * palette.TextScale, palette.Muted);
                label.VerticalAlignment = VerticalAlignment.Center; label.Margin = new Thickness(0, 0, 7, 0);
                line.Children.Add(label);
            }
            line.Children.Add(Track(item.Progress, palette.Accent, palette));
            var change = new Button { Content = line, Style = palette.ButtonStyle, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Padding = new Thickness(0, 2, 0, 2), Cursor = Cursors.Hand,
                ToolTip = "点击修改完成进度，可输入数字或拖动滑块。填写 100% 会完成任务。" };
            AutomationProperties.SetName(change, "修改完成进度：" + item.Text + "，" + item.Progress + "%");
            change.Click += delegate(object sender, RoutedEventArgs args) {
                args.Handled = true;
                if (actions.EditProgress != null) actions.EditProgress(item, change);
            };
            box.Children.Add(change);
            return box;
        }

        internal static string StartLabel(TodoItem item, DateTime now)
        {
            if (!item.PlannedStart.HasValue) return "";
            DateTime start = item.PlannedStart.Value;
            if (start.Kind == DateTimeKind.Utc) start = start.ToLocalTime();
            string format = (start.Year != now.Year ? "yyyy年" : "") + "M月d日" + (item.HasStartTime ? " HH:mm" : "");
            return start.ToString(format, CultureInfo.InvariantCulture) + " 开始" + (TodoRules.BeforeStart(item, now) ? "（未开始）" : "");
        }

        // Average only the pending tasks for which the user chose to enter progress.
        internal sealed class Summary
        {
            internal readonly int[] Counts = new int[4];
            internal readonly int?[] Percents = new int?[4];
            internal Summary(TodoState state, DateTime now)
            {
                long[] totals = new long[4];
                foreach (var item in TodoRules.Pending(state)) {
                    if (!item.Progress.HasValue) continue;
                    int group = (int)QuadrantRules.Classify(item, now, state.Settings.QuadrantUrgentHours);
                    Counts[group]++; totals[group] += item.Progress.Value;
                }
                for (int i = 0; i < 4; i++)
                    if (Counts[i] > 0) Percents[i] = (int)Math.Round(totals[i] / (double)Counts[i], MidpointRounding.AwayFromZero);
            }
        }

        internal static string Overview(Panel expanded, Panel miniature, TodoState state, DateTime now, PanelPalette palette, Action open)
        {
            var summary = new Summary(state, now);
            var colors = new[] { "#DB5555", "#4088D7", "#DB951D", "#239D75" };
            var labels = new string[4];
            for (int i = 0; i < 4; i++)
                labels[i] = QuadrantRules.Label((TaskQuadrant)i) + " · " + summary.Counts[i] + " 项    "
                    + (summary.Percents[i].HasValue ? summary.Percents[i] + "%" : "—");
            string tip = "已跟踪的未完成任务平均进度\n" + String.Join("\n", labels);
            if (Object.Equals(expanded.Tag, tip)) return tip;
            expanded.Tag = tip;
            expanded.Children.Clear(); miniature.Children.Clear();
            for (int i = 0; i < 4; i++) {
                Brush color = Theme.Brush(colors[i]);
                var group = new StackPanel { Margin = new Thickness(0, 0, 0, 12), ToolTip = tip };
                var line = new DockPanel { Margin = new Thickness(0, 0, 0, 5) };
                var number = Theme.Text(summary.Percents[i].HasValue ? summary.Percents[i] + "%" : "—", 14, palette.Ink);
                number.FontWeight = FontWeights.SemiBold; DockPanel.SetDock(number, Dock.Right); line.Children.Add(number);
                line.Children.Add(new Border { Background = color, Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Margin = new Thickness(0, 0, 7, 0) });
                line.Children.Add(Theme.Text(QuadrantRules.Label((TaskQuadrant)i) + "  ·  " + summary.Counts[i] + " 项", 13, palette.Ink));
                group.Children.Add(line); group.Children.Add(Track(summary.Percents[i], color, palette));
                AutomationProperties.SetName(group, labels[i]); expanded.Children.Add(group);
                var mini = Track(summary.Percents[i], color, palette);
                mini.Width = 36; mini.Margin = new Thickness(0, 6, 0, 0); miniature.Children.Add(mini);
            }
            var expand = new Button { Content = "展开清单", Foreground = palette.Accent, Style = palette.ActionButtonStyle,
                Padding = new Thickness(10, 5, 10, 5), Cursor = Cursors.Hand };
            expand.Click += delegate { if (open != null) open(); };
            expanded.Children.Add(expand);
            return tip;
        }
    }
}
