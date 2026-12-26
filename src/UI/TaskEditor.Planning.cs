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
        private Grid workLine;
        private DraftDatePicker plannedDate;
        private ComboBox startHour, startMinute, workDirection, workNumber, workCalendar;
        private ProgressPicker percentPicker;

        private static CheckBox PlanOption(string label, bool enabled, string automationName = null)
        {
            var check = new CheckBox { Content = label, Foreground = Theme.Ink, IsChecked = enabled, FontSize = 13,
                VerticalAlignment = VerticalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(check, automationName ?? label);
            return check;
        }

        private static DraftDatePicker DateEntry(DateTime day, string name)
        {
            var picker = new DraftDatePicker { SelectedDate = day, SelectedDateFormat = DatePickerFormat.Short,
                Language = System.Windows.Markup.XmlLanguage.GetLanguage("zh-CN"), Padding = new Thickness(2, 4, 2, 4), FontSize = 13,
                Foreground = Theme.Ink, BorderBrush = Theme.Brush("#BDD0D8"), Background = Brushes.White };
            AutomationProperties.SetName(picker, name); return picker;
        }

        private void SetupStart(TodoItem item)
        {
            DateTime? start = item == null ? null : item.PlannedStart;
            DateTime displayed = start ?? DateTime.Today.AddHours(9);
            if (displayed.Kind == DateTimeKind.Utc) displayed = displayed.ToLocalTime();
            useStart = PlanOption("设置开始日期", start.HasValue, "设置计划开始日期");
            startFields = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            plannedDate = DateEntry(displayed.Date, "计划开始日期");
            periodStart = Theme.Text("按重复日期", 12, Theme.Muted);
            periodStart.ToolTip = "每次任务从规则指定的日期开始。例如每周一重复，周二补建的那一次仍从周一开始。";
            AutomationProperties.SetName(periodStart, "每次任务按重复日期开始");
            AutomationProperties.SetHelpText(periodStart, (string)periodStart.ToolTip);
            useStartTime = PlanOption("时刻", item != null && item.HasStartTime, "设置开始时刻");
            startHour = TimePart(24, useStartTime.IsChecked == true ? displayed.Hour : 9, "开始小时，24小时制");
            startMinute = TimePart(60, displayed.Minute, "开始分钟");
            AddDateRow(useStart, plannedDate, startFields, useStartTime, startHour, startMinute);
            useStart.Checked += PlanChanged; useStart.Unchecked += PlanChanged;
            useStartTime.Checked += PlanChanged; useStartTime.Unchecked += PlanChanged;
        }

        private void AddDateRow(CheckBox option, DatePicker picker, StackPanel body, CheckBox timed, ComboBox hours, ComboBox minutes)
        {
            var day = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            day.Children.Add(picker);
            if (option == useStart) day.Children.Add(periodStart);
            var time = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var separator = Theme.Text(":", 14, Theme.Ink);
            separator.Width = 11; separator.VerticalAlignment = VerticalAlignment.Center; separator.TextAlignment = TextAlignment.Center;
            timed.Margin = new Thickness(0, 0, 6, 0);
            time.Children.Add(timed); time.Children.Add(hours); time.Children.Add(separator); time.Children.Add(minutes);

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetColumn(time, 1); time.Margin = new Thickness(10, 0, 0, 0);
            grid.Children.Add(day); grid.Children.Add(time); body.Children.Add(grid);
            var row = EditorLine(option, body);
            row.SizeChanged += delegate {
                bool narrow = row.ActualWidth < 380;
                Grid.SetColumn(time, narrow ? 0 : 1); Grid.SetRow(time, narrow ? 1 : 0);
                time.Margin = narrow ? new Thickness(0, 6, 0, 2) : new Thickness(10, 0, 0, 0);
                // At minimum width put both controls below their caption as a single accessible group.
                bool stacked = row.ActualWidth < 288;
                Grid.SetRow(body, stacked ? 1 : 0); Grid.SetColumn(body, stacked ? 0 : 1);
                Grid.SetColumnSpan(body, stacked ? 2 : 1);
                body.Margin = stacked ? new Thickness(0, 5, 0, 4) : new Thickness(0);
            };
            dateRows.Children.Add(row);
        }

        private void UpdateDateRows()
        {
            bool together = useStart.IsChecked != true && useDeadline.IsChecked != true;
            Grid.SetColumnSpan(dateRows.Children[0], together ? 1 : 2);
            Grid.SetColumnSpan(dateRows.Children[1], together ? 1 : 2);
            Grid.SetColumn(dateRows.Children[1], together ? 1 : 0);
            Grid.SetRow(dateRows.Children[1], together ? 0 : 1);
        }

        private void PlanChanged(object sender, RoutedEventArgs e)
        {
            UpdatePlanFields(); UpdateEditorHeight();
        }

        private void SetupProgress(Panel parent, TodoItem item)
        {
            int percent = item == null ? 0 : item.CompletionPercent.GetValueOrDefault();
            trackProgress = PlanOption("跟踪完成进度", item != null && item.Progress.HasValue);
            progressFields = new StackPanel(); parent.Children.Add(EditorLine(trackProgress, progressFields, 290));
            percentPicker = new ProgressPicker(percent);
            progressFields.Children.Add(percentPicker);
            progressHint = Theme.Text("", 11, Theme.Muted); progressHint.TextWrapping = TextWrapping.Wrap;
            progressHint.Margin = new Thickness(0, 3, 0, 0); progressFields.Children.Add(progressHint);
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
            useWorkdays = PlanOption("按工作日重复", mode != WorkdayMode.None);
            ordinalRow = new StackPanel { Orientation = Orientation.Horizontal };
            workLine = EditorLine(useWorkdays, ordinalRow, 342);
            recurrenceFields.Children.Add(workLine);
            workDirection = PlanChoice(ordinalRow, "工作日顺序", new[] { "每月第", "每月倒数第" }, mode == WorkdayMode.FromEnd ? 1 : 0);
            string[] numbers = new string[23];
            for (int i = 0; i < numbers.Length; ++i) numbers[i] = (i + 1).ToString(CultureInfo.InvariantCulture);
            workNumber = PlanChoice(ordinalRow, "第几个工作日", numbers,
                mode == WorkdayMode.FromEnd || mode == WorkdayMode.FromStart ? initial.DayOfMonth - 1 : 0);
            workNumber.MinWidth = 48;
            var days = Theme.Text("个工作日", 13, Theme.Ink); days.VerticalAlignment = VerticalAlignment.Center; ordinalRow.Children.Add(days);
            workFields = new StackPanel(); recurrenceFields.Children.Add(workFields);
            var calendarOptions = new StackPanel();
            workFields.Children.Add(EditorLine(Theme.Text("工作日历", 13, Theme.Muted), calendarOptions, 310));
            workCalendar = PlanChoice(calendarOptions, "工作日历", new[] { "中国大陆节假日及调休", "固定周一至周五" },
                initial != null && initial.WeekdaysOnly ? 1 : 0);
            calendarHint = Theme.Text("", 11, Theme.Muted); calendarHint.TextWrapping = TextWrapping.Wrap; calendarOptions.Children.Add(calendarHint);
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
            UpdateDateRows();
            startFields.Visibility = useStart.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            plannedDate.Visibility = repeats ? Visibility.Collapsed : Visibility.Visible;
            periodStart.Visibility = repeats ? Visibility.Visible : Visibility.Collapsed;
            startHour.IsEnabled = startMinute.IsEnabled = useStartTime.IsChecked == true;
            progressFields.Visibility = trackProgress.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            bool done = original != null && original.IsCompleted;
            percentPicker.Visibility = NewPeriodsOnly ? Visibility.Collapsed : Visibility.Visible;
            percentPicker.IsEnabled = !done;
            progressHint.Text = NewPeriodsOnly ? "每期从 0% 开始" :
                done ? "恢复为未完成后可调整进度" : "设为 100% 会完成任务";
            bool monthly = recurrenceFrequency == RecurrenceFrequency.Monthly;
            useWorkdays.Visibility = monthly || recurrenceFrequency == RecurrenceFrequency.Daily ? Visibility.Visible : Visibility.Collapsed;
            workLine.Visibility = useWorkdays.Visibility;
            useWorkdays.Content = monthly ? "按工作日重复" : "每个工作日";
            workFields.Visibility = IsWorkdayRule ? Visibility.Visible : Visibility.Collapsed;
            ordinalRow.Visibility = monthly && IsWorkdayRule ? Visibility.Visible : Visibility.Collapsed;
            calendarHint.Text = (workCalendar.SelectedIndex == 0 ? "仅 2027 年含调休，其他年份按周一至周五。" : "忽略节假日和周末补班。") +
                (monthly && workNumber.SelectedIndex > 0 ? "当月工作日不足时跳过。" : "");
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
