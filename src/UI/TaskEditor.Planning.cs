using System;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace CornerTodo
{
    internal sealed partial class TaskEditor
    {
        private CheckBox useStart, useStartTime, trackProgress, useWorkdays;
        private StackPanel startFields, progressFields, workFields, ordinalRow;
        private TextBlock periodStart, progressHint, calendarHint;
        private DraftDatePicker plannedDate;
        private ComboBox startHour, startMinute, workDirection, workNumber, workCalendar;
        private ProgressPicker percentPicker;

        private static CheckBox PlanOption(Panel parent, string name, bool enabled)
        {
            var check = new CheckBox { Content = name, Foreground = Theme.Ink, IsChecked = enabled,
                Margin = new Thickness(0, 12, 0, 5), VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(check, name);
            parent.Children.Add(check);
            return check;
        }

        private void SetupStart(Panel parent, TodoItem item)
        {
            DateTime? start = item == null ? null : item.PlannedStart;
            DateTime displayed = start ?? DateTime.Today.AddHours(9);
            if (displayed.Kind == DateTimeKind.Utc) displayed = displayed.ToLocalTime();
            useStart = PlanOption(parent, "设置计划开始日期", start.HasValue);
            startFields = new StackPanel();
            parent.Children.Add(startFields);
            plannedDate = new DraftDatePicker { SelectedDate = displayed.Date, SelectedDateFormat = DatePickerFormat.Long,
                Language = System.Windows.Markup.XmlLanguage.GetLanguage("zh-CN"), Padding = new Thickness(5), FontSize = 14 };
            AutomationProperties.SetName(plannedDate, "计划开始日期");
            startFields.Children.Add(plannedDate);
            periodStart = Theme.Text("按每期生成日期开始，可在重复设置中调整。", 12, Theme.Muted);
            startFields.Children.Add(periodStart);
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
            startFields.Children.Add(row);
            useStartTime = PlanOption(row, "设置开始时刻", item != null && item.HasStartTime);
            useStartTime.Margin = new Thickness(0, 0, 14, 0);
            startHour = TimePart(24, useStartTime.IsChecked == true ? displayed.Hour : 9, "开始小时，24小时制");
            startMinute = TimePart(60, displayed.Minute, "开始分钟");
            var separator = Theme.Text(":", 15, Theme.Ink);
            separator.Width = 14; separator.TextAlignment = TextAlignment.Center; separator.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(startHour); row.Children.Add(separator); row.Children.Add(startMinute);
            useStart.Checked += PlanChanged; useStart.Unchecked += PlanChanged;
            useStartTime.Checked += PlanChanged; useStartTime.Unchecked += PlanChanged;
        }

        private void PlanChanged(object sender, RoutedEventArgs e)
        {
            UpdatePlanFields(); UpdateEditorHeight();
        }

        private void SetupProgress(Panel parent, TodoItem item)
        {
            int percent = item == null ? 0 : item.CompletionPercent.GetValueOrDefault();
            trackProgress = PlanOption(parent, "跟踪完成进度", item != null && item.Progress.HasValue);
            progressFields = new StackPanel(); parent.Children.Add(progressFields);
            percentPicker = new ProgressPicker(percent);
            progressFields.Children.Add(percentPicker);
            progressHint = Theme.Text("", 11, Theme.Muted); progressHint.TextWrapping = TextWrapping.Wrap;
            progressFields.Children.Add(progressHint);
            trackProgress.Checked += PlanChanged; trackProgress.Unchecked += PlanChanged;
        }

        private static ComboBox PlanChoice(Panel parent, string name, string[] choices, int index)
        {
            var box = new ComboBox { Padding = new Thickness(7, 5, 7, 5), MaxDropDownHeight = 220, Margin = new Thickness(0, 1, 6, 5) };
            foreach (var choice in choices) box.Items.Add(choice);
            box.SelectedIndex = index;
            AutomationProperties.SetName(box, name); parent.Children.Add(box);
            return box;
        }

        private void SetupWorkdays(RecurrenceOptions initial)
        {
            var mode = initial == null ? WorkdayMode.None : initial.Workdays;
            useWorkdays = PlanOption(recurrenceFields, "按工作日重复", mode != WorkdayMode.None);
            workFields = new StackPanel(); recurrenceFields.Children.Add(workFields);
            ordinalRow = new StackPanel { Orientation = Orientation.Horizontal };
            workFields.Children.Add(ordinalRow);
            workDirection = PlanChoice(ordinalRow, "工作日顺序", new[] { "每月第", "每月倒数第" }, mode == WorkdayMode.FromEnd ? 1 : 0);
            string[] numbers = new string[23];
            for (int i = 0; i < numbers.Length; ++i) numbers[i] = (i + 1).ToString(CultureInfo.InvariantCulture);
            workNumber = PlanChoice(ordinalRow, "第几个工作日", numbers,
                mode == WorkdayMode.FromEnd || mode == WorkdayMode.FromStart ? initial.DayOfMonth - 1 : 0);
            workNumber.MinWidth = 54;
            var days = Theme.Text("个工作日", 13, Theme.Ink); days.VerticalAlignment = VerticalAlignment.Center; ordinalRow.Children.Add(days);
            workCalendar = PlanChoice(workFields, "工作日历", new[] { "中国大陆节假日及调休", "固定周一至周五" },
                initial != null && initial.WeekdaysOnly ? 1 : 0);
            calendarHint = Theme.Text("", 11, Theme.Muted); calendarHint.TextWrapping = TextWrapping.Wrap; workFields.Children.Add(calendarHint);
            foreach (var choice in new[] {workNumber, workDirection, workCalendar}) choice.SelectionChanged += delegate { UpdateRecurrenceFields(); };
            useWorkdays.Checked += delegate { UpdateRecurrenceFields(); };
            useWorkdays.Unchecked += delegate { UpdateRecurrenceFields(); };
        }

        private WorkdayMode CurrentWorkdays()
        {
            if (useWorkdays == null || useWorkdays.IsChecked != true) return WorkdayMode.None;
            if (recurrenceFrequency == RecurrenceFrequency.Daily) return WorkdayMode.Every;
            if (recurrenceFrequency != RecurrenceFrequency.Monthly) return WorkdayMode.None;
            return workDirection.SelectedIndex == 1 ? WorkdayMode.FromEnd : WorkdayMode.FromStart;
        }

        private bool IsWorkdayRule { get { return CurrentWorkdays() != WorkdayMode.None; } }
        private bool NewPeriodsOnly { get { return useRecurrence.IsChecked == true && (editingRule || original == null); } }

        private void UpdatePlanFields()
        {
            bool repeats = useRecurrence.IsChecked == true;
            startFields.Visibility = useStart.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            plannedDate.Visibility = repeats ? Visibility.Collapsed : Visibility.Visible;
            periodStart.Visibility = repeats ? Visibility.Visible : Visibility.Collapsed;
            startHour.IsEnabled = startMinute.IsEnabled = useStartTime.IsChecked == true;
            progressFields.Visibility = trackProgress.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            bool done = original != null && original.IsCompleted;
            percentPicker.Visibility = NewPeriodsOnly ? Visibility.Collapsed : Visibility.Visible;
            percentPicker.IsEnabled = !done;
            progressHint.Text = NewPeriodsOnly ? "每期独立跟踪，新生成的任务从 0% 开始。" :
                done ? "任务已完成，恢复后可以继续调整进度。" : "可直接在清单修改，填写 100% 会完成任务。";
            bool monthly = recurrenceFrequency == RecurrenceFrequency.Monthly;
            useWorkdays.Visibility = monthly || recurrenceFrequency == RecurrenceFrequency.Daily ? Visibility.Visible : Visibility.Collapsed;
            useWorkdays.Content = monthly ? "按工作日重复" : "每个工作日";
            workFields.Visibility = IsWorkdayRule ? Visibility.Visible : Visibility.Collapsed;
            ordinalRow.Visibility = monthly ? Visibility.Visible : Visibility.Collapsed;
            calendarHint.Text = (workCalendar.SelectedIndex == 0 ? "仅内置 2027 年调休，其他年份按周一至周五。" : "忽略节假日和周末补班。") +
                (monthly ? "工作日不足的月份跳过。" : "");
        }

        private bool TryPlan(RecurrenceOptions repeat, bool scheduled, DateTime due, bool timed, out DateTime? start, out int? progress)
        {
            start = null; progress = null;
            if (useStart.IsChecked == true) {
                DateTime day;
                if (repeat != null) day = repeat.StartDate;
                else if (!plannedDate.TryGetDate(out day)) { error.Text = "请选择有效的计划开始日期。"; plannedDate.Focus(); return false; }
                start = day.Date;
                if (useStartTime.IsChecked == true) {
                    int h, m;
                    if (!TryTimePart(startHour, 23, out h) || !TryTimePart(startMinute, 59, out m)) {
                        error.Text = "开始时刻须在 00:00 到 23:59 之间。"; startHour.Focus(); return false;
                    }
                    start = day.Date.AddHours(h).AddMinutes(m);
                }
                try { TodoRules.ValidateStart(start, useStartTime.IsChecked == true, scheduled, due, timed); }
                catch (ArgumentException ex) { error.Text = ex.Message; return false; }
            }
            if (trackProgress.IsChecked == true) {
                int value;
                if (NewPeriodsOnly) value = 0;
                else if (original != null && original.IsCompleted) value = 100;
                else if (!percentPicker.TryValue(out value)) {
                    error.Text = "完成进度须为 0 到 100 的整数。"; percentPicker.Input.Focus(); return false;
                }
                progress = value;
            }
            return true;
        }
    }
}
