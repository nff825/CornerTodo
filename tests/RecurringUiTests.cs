using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CornerTodo;

internal static class RecurringUiTests
{
    private static int checks;
    internal static void Run(string outputDirectory)
    {
        checks = 0;
        EditorDefaultsAndDrafts();
        WorkdaysAndPlan();
        FrequencyChoicesAndInstanceScope();
        CustomIntervalsAndSelectedDates(outputDirectory);
        SwitchingRulesKeepsDeadlineOffsets();
        EditedRulePreviewUsesFutureUnpreparedPeriods();
        EarlierSelectedDatePreview();
        RowActionsAndHistory();
        ManagementCommandsAndFailure();
        CatchUpChoices();
        MainWindowSchedulingGuards();
        RuleDraftRecoveryAndIoFailure();
        DynamicEditorWorkAreaBounds();
        Console.WriteLine("PASS: " + checks + " recurring editor/list/management/catch-up UI assertions; unshown controls only.");
    }

    private static void EditorDefaultsAndDrafts()
    {
        TaskDraft captured = null;
        var editor = new TaskEditor(null, false, delegate(TaskDraft draft) { captured = draft; return false; });
        try {
            using (var host = new Host(editor)) {
                CheckBox enabled = host.Find<CheckBox>("重复任务");
                Assert(enabled.IsChecked == false && enabled.Visibility == Visibility.Visible, "New tasks must show only an unchecked repeat entry.");
                Assert(host.Find<StackPanel>("重复任务设置").Visibility == Visibility.Collapsed, "Default repeat configuration must be collapsed, not disabled.");
                Assert(host.Find<CheckBox>("设置截止日期").IsChecked == true, "Repeat default changed the independent deadline default.");
                double compactHeight = editor.Height;
                host.Find<TextBox>("待办事项").Text = "整理研究记录";
                host.Find<CheckBox>("设置截止日期").IsChecked = false;
                enabled.IsChecked = true;
                Assert(host.Find<StackPanel>("重复任务设置").Visibility == Visibility.Visible, "Checking repeat did not reveal configuration.");
                RadioButton frequency = host.Find<RadioButton>("重复方式：按周"); frequency.IsChecked = true;
                foreach (CheckBox day in host.All<CheckBox>().Where(box => AutomationProperties.GetName(box).StartsWith("重复星期"))) day.IsChecked = false;
                host.Find<DatePicker>("重复开始日期").SelectedDate = new DateTime(2026, 11, 2);
                Click(host.Find<Button>("保存待办"));
                Assert(captured == null && host.Find<TextBlock>("待办编辑错误提示").Text.Contains("至少选择"), "Weekly mode accepted no selected days.");
                host.Find<CheckBox>("重复星期一").IsChecked = true;
                host.Find<CheckBox>("重复星期五").IsChecked = true;
                Click(host.Find<Button>("保存待办"));
                Assert(captured != null && captured.Recurrence != null && captured.Recurrence.Frequency == RecurrenceFrequency.Weekly, "Weekly draft was not forwarded.");
                Assert(captured.Recurrence.WeekDays == ((1 << 1) | (1 << 5)), "Weekly selection did not preserve Monday and Friday.");
                Assert(captured.Recurrence.StartDate == new DateTime(2026, 11, 2) && !captured.HasDeadline && captured.DueDate == DateTime.MinValue, "Repeat plan and optional deadline are not independent.");
                Assert(editor.Result == null && enabled.IsChecked == true && host.Find<TextBox>("待办事项").Text == "整理研究记录", "A failed save lost the repeat draft.");
                enabled.IsChecked = false; host.Layout();
                Assert(host.Find<StackPanel>("重复任务设置").Visibility == Visibility.Collapsed, "Clearing repeat did not collapse its region.");
                Assert(editor.Height < compactHeight + 172, "Collapsed settings left an expanded-height hole.");
                Click(host.Find<Button>("保存待办"));
                Assert(captured != null && captured.Recurrence == null, "A disabled repeat option leaked its hidden configuration into the draft.");
                enabled.IsChecked = true;
                Assert(frequency.IsChecked == true && host.Find<CheckBox>("重复星期五").IsChecked == true, "Toggling repeat discarded unsaved configuration.");
            }
        }
        finally { editor.Close(); }
    }

    private static void WorkdaysAndPlan()
    {
        TaskDraft result = null;
        var editor = new TaskEditor(null, false, delegate(TaskDraft draft) { result = draft; return false; });
        try { using (var host = new Host(editor)) {
            host.Find<TextBox>("待办事项").Text = "月报";
            var start = host.Find<CheckBox>("设置计划开始日期");
            var progress = host.Find<CheckBox>("跟踪完成进度");
            Assert((string)start.Content == "设置开始日期" && (string)host.Find<CheckBox>("设置截止日期").Content == "设置截止日期",
                "Start and due date captions should match.");
            Assert(start.IsChecked == false && progress.IsChecked == false, "Tracking and planning must be opt in.");
            start.IsChecked = true; progress.IsChecked = true;
            host.Find<DatePicker>("计划开始日期").SelectedDate = DateTime.Today.AddDays(1);
            Click(host.Find<Button>("保存待办"));
            Assert(result == null && host.Find<TextBlock>("待办编辑错误提示").Text.Contains("不能晚于"), "Start after end accepted.");
            host.Find<CheckBox>("设置截止日期").IsChecked = false;
            host.Find<CheckBox>("设置开始时刻").IsChecked = true;
            var input = host.Find<TextBox>("完成进度百分比");
            input.Text = "101"; Click(host.Find<Button>("保存待办"));
            Assert(result == null, "Completion above 100 accepted.");
            input.Text = "35"; var slider = host.Find<Slider>("调整完成进度");
            Assert(slider.Value == 35, "Typing did not update slider.");
            slider.Value = 62; Click(host.Find<Button>("保存待办"));
            Assert(result != null && result.Progress == 62 && result.PlannedStart == DateTime.Today.AddDays(1).AddHours(9) &&
                result.HasStartTime && !result.HasDeadline, "Plan round trip failed.");
            result = null;
            host.Find<CheckBox>("重复任务").IsChecked = true;
            Assert(host.Find<DatePicker>("计划开始日期").Visibility == Visibility.Collapsed &&
                host.Find<TextBlock>("每次任务按重复日期开始").Visibility == Visibility.Visible,
                "Repeating plans must explain the start date and hide the manual picker.");
            host.Find<RadioButton>("重复方式：按月").IsChecked = true;
            host.Find<CheckBox>("按工作日重复").IsChecked = true;
            host.Find<ComboBox>("工作日顺序").SelectedIndex = 1;
            host.Find<ComboBox>("第几个工作日").SelectedIndex = 1;
            host.Find<ComboBox>("工作日历").SelectedIndex = 1;
            Click(host.Find<Button>("保存待办"));
            Assert(result != null && result.Recurrence.Workdays == WorkdayMode.FromEnd && result.Recurrence.DayOfMonth == 2 &&
                result.Recurrence.WeekdaysOnly && result.Progress == 0 &&
                result.PlannedStart == result.Recurrence.StartDate.AddHours(9), "Monthly draft, period reset or anchor incorrect.");
            host.Find<RadioButton>("重复方式：按天").IsChecked = true;
            Click(host.Find<Button>("保存待办"));
            Assert(result.Recurrence.Workdays == WorkdayMode.Every && result.Recurrence.IntervalDays == 1, "Daily workday draft incorrect.");
            host.Find<CheckBox>("重复任务").IsChecked = false;
            Click(host.Find<Button>("保存待办"));
            Assert(result.Recurrence == null && result.Progress == 62, "Switching modes lost typed progress.");
        } } finally { editor.Close(); }
    }

    private static void FrequencyChoicesAndInstanceScope()
    {
        foreach (int index in new[] { 0, 2 }) {
            TaskDraft draft = null;
            var editor = new TaskEditor(null, false, delegate(TaskDraft value) { draft = value; return false; });
            try { using (var host = new Host(editor)) {
                host.Find<TextBox>("待办事项").Text = "周期草稿";
                host.Find<CheckBox>("设置截止日期").IsChecked = false;
                host.Find<CheckBox>("重复任务").IsChecked = true;
                host.Find<RadioButton>("重复方式：" + (index == 0 ? "按天" : "按月")).IsChecked = true;
                host.Find<ComboBox>("每月生成日期").SelectedIndex = 31;
                Click(host.Find<Button>("保存待办"));
                Assert(draft != null && draft.Recurrence.Frequency == (RecurrenceFrequency)(index + 1), "Mode selection was not saved.");
                if (index == 2) Assert(draft.Recurrence.UseLastDay && draft.Recurrence.DayOfMonth == 31, "Monthly last-day option was lost.");
                host.Find<DatePicker>("重复开始日期").Text = "";
                draft = null; Click(host.Find<Button>("保存待办"));
                Assert(draft == null, "A missing start date was accepted.");
            } } finally { editor.Close(); }
        }
        var occurrence = new TodoItem { Id = "occurrence", Text = "本次事项", HasDeadline = false,
            RecurringRuleId = "rule-one", OccurrenceDate = new DateTime(2026, 11, 2), RepeatLabel = "每日" };
        TaskDraft instanceDraft = null;
        var instanceEditor = new TaskEditor(occurrence, false, delegate(TaskDraft value) { instanceDraft = value; return false; });
        try { using (var host = new Host(instanceEditor)) {
            Assert(host.Find<CheckBox>("重复任务").Visibility == Visibility.Collapsed, "Instance editor must not edit future rules.");
            host.Find<TextBox>("待办事项").Text = "只修改本次"; Click(host.Find<Button>("保存待办"));
            Assert(instanceDraft != null && instanceDraft.Recurrence == null && occurrence.Text == "本次事项", "Instance edit changed its future template or source.");
        } } finally { instanceEditor.Close(); }
        var options = new RecurrenceOptions { Frequency = RecurrenceFrequency.Weekly, WeekDays = 34, StartDate = new DateTime(2026, 11, 2) };
        var templateEditor = new TaskEditor(new TodoItem { Text = "后续规则", HasDeadline = false }, false,
            delegate(TaskDraft value) { return false; }, options, true);
        try { using (var host = new Host(templateEditor)) {
            Assert(host.Find<CheckBox>("重复任务").IsChecked == true && host.Find<RadioButton>("重复方式：按周").IsChecked == true, "Rule edit did not restore its existing settings.");
            host.Find<CheckBox>("重复任务").IsChecked = false; Click(host.Find<Button>("保存待办"));
            Assert(templateEditor.Result == null && options.WeekDays == 34, "Cancelled stop must retain the source rule.");
        } } finally { templateEditor.Close(); }
    }

    private static TodoState Fixture()
    {
        var state = new TodoState(); state.Settings.AutoExpand = false;
        state.RecurringRules.Add(new RecurringTaskRule { Id = "rule-one", Text = "整理研究记录", HasDeadline = false,
            Recurrence = new RecurrenceOptions { Frequency = RecurrenceFrequency.Daily, StartDate = new DateTime(2026, 11, 2) }, ProcessedThrough = new DateTime(2026, 11, 2) });
        state.Items.Add(new TodoItem { Id = "occurrence", Text = "整理研究记录", HasDeadline = false, CreatedAt = new DateTime(2026, 11, 2),
            RecurringRuleId = "rule-one", OccurrenceDate = new DateTime(2026, 11, 2), RepeatLabel = "每日" });
        return state;
    }

    private static void CustomIntervalsAndSelectedDates(string outputDirectory)
    {
        TaskDraft captured = null;
        DateTime start = new DateTime(DateTime.Today.Year + 1, 1, 1);
        var editor = new TaskEditor(null, false, delegate(TaskDraft value) { captured = value; return false; });
        try { using (var host = new Host(editor)) {
            host.Find<TextBox>("待办事项").Text = "设备巡检"; editor.Width = 500; editor.MaxHeight = 775;
            host.Find<CheckBox>("设置截止日期").IsChecked = false;
            host.Find<CheckBox>("重复任务").IsChecked = true;
            host.Find<DatePicker>("重复开始日期").SelectedDate = start;
            var interval = host.Find<TextBox>("重复间隔天数");
            var preview = host.Find<TextBlock>("接下来三次预览");
            Assert(interval.Text == "1", "New daily rules must repeat every day by default.");
            Click(host.Find<Button>("减少重复间隔")); Assert(interval.Text == "1", "Stepper allowed zero.");
            interval.Text = "2"; Click(host.Find<Button>("增加重复间隔"));
            Assert(interval.Text == "3" && host.Find<TextBlock>("下次生成日期").Text.Contains("1月1日") &&
                !preview.Text.Contains("1月1日") && preview.Text.Contains("1月4日") && preview.Text.Contains("1月7日"),
                "Interval preview does not show the first three scheduled dates.");
            host.Layout(); host.WritePng(outputDirectory, "recurrence-interval.png");
            Click(host.Find<Button>("保存待办")); Assert(captured != null && captured.Recurrence.IntervalDays == 3, "Typed/stepped interval did not reach the draft.");
            foreach (string invalid in new[] { "", "0", "-3", "1.5", "2147483648" }) {
                captured = null; interval.Text = invalid; Click(host.Find<Button>("保存待办"));
                Assert(captured == null && preview.Text.Contains("正整数"), "Invalid daily interval was accepted: " + invalid);
            }
            host.Find<RadioButton>("重复方式：指定日期").IsChecked = true;
            Click(host.Find<Button>("保存待办"));
            Assert(captured == null && host.Find<TextBlock>("待办编辑错误提示").Text.Contains("至少选择一个重复日期"), "An empty finite rule was accepted.");
            Func<DateTime, CheckBox> cell = day => host.Find<CheckBox>("选择日期 " + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            cell(start.AddDays(6)).IsChecked = true; cell(start).IsChecked = true; cell(start.AddDays(1)).IsChecked = true;
            cell(start.AddDays(2)).IsChecked = true; cell(start.AddDays(2)).IsChecked = false;
            Click(host.Find<Button>("指定日期下个月"));
            DateTime feb = start.AddMonths(1).AddDays(1);
            cell(feb).IsChecked = true;
            host.Layout();
            Assert(host.Find<TextBlock>("已选日期数量").Text == "已选 4 天", "Cross-month toggle or total is incorrect.");
            // A rejected save leaves an error; capture a clean editor reopened from the saved values below.
            Click(host.Find<Button>("保存待办"));
            Assert(captured != null && captured.Recurrence.SelectedDates.SequenceEqual(new[] { start, start.AddDays(1), start.AddDays(6), feb }) &&
                captured.Recurrence.StartDate == start && captured.Recurrence.IntervalDays == 1, "Selected dates must save chronologically with their own anchor and without stale interval text.");
            var snapshot = new TaskEditor(new TodoItem { Text = captured.Text, HasDeadline = false }, false, delegate { return false; }, captured.Recurrence, true);
            try { snapshot.Width = 500; snapshot.MaxHeight = snapshot.Height = 810;
                using (var view = new Host(snapshot)) {
                    Click(view.Find<Button>("指定日期下个月")); view.Layout();
                    view.WritePng(outputDirectory, "recurrence-selected-dates.png");
                }
            } finally { snapshot.Close(); }
            Click(host.Find<Button>("移除日期 " + feb.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
            Assert(cell(feb).IsChecked == false && host.Find<TextBlock>("已选日期数量").Text == "已选 3 天", "Removing a chip left a stale selection in the visible month.");
            var toggle = host.Find<CheckBox>("重复任务"); toggle.IsChecked = false; toggle.IsChecked = true;
            Click(host.Find<Button>("指定日期上个月"));
            Assert(cell(start).IsChecked == true && cell(start.AddDays(6)).IsChecked == true, "Month navigation or collapsing the recurrence editor discarded a selection.");
            host.Find<CheckBox>("设置截止日期").IsChecked = true;
            host.Find<DatePicker>("截止日期").SelectedDate = start.AddDays(2);
            cell(start).IsChecked = false;
            Assert(host.Find<DatePicker>("截止日期").SelectedDate == start.AddDays(3), "Changing the first selected date lost the per-occurrence deadline offset.");
            host.Find<RadioButton>("重复方式：按天").IsChecked = true; interval.Text = "3"; Click(host.Find<Button>("保存待办"));
            Assert(captured.Recurrence.Frequency == RecurrenceFrequency.Daily && captured.Recurrence.SelectedDates.Count == 0,
                "Leaving selected-date mode leaked inactive dates into the draft.");
            host.Find<DatePicker>("重复开始日期").SelectedDate = DateTime.MaxValue.Date;
            Assert(host.Find<TextBlock>("下次生成日期").Text.Contains("12月31日") && preview.Visibility == Visibility.Collapsed, "Preview overflowed representable dates.");
        } } finally { editor.Close(); }
    }

    private static void SwitchingRulesKeepsDeadlineOffsets()
    {
        TaskDraft captured = null;
        var editor = new TaskEditor(null, false, delegate(TaskDraft draft) { captured = draft; return false; });
        DateTime jan = new DateTime(DateTime.Today.Year + 1, 1, 1), feb = jan.AddMonths(1).AddDays(1);
        try { using (var host = new Host(editor)) {
            host.Find<TextBox>("待办事项").Text = "检查截止间隔";
            var repeat = host.Find<CheckBox>("重复任务"); repeat.IsChecked = true;
            var due = host.Find<DatePicker>("截止日期");
            // A default start still anchors an explicitly edited deadline.
            DateTime today = DateTime.Today;
            due.SelectedDate = today.AddDays(2);
            host.Find<RadioButton>("重复方式：指定日期").IsChecked = true;
            DateTime choice = new DateTime(today.Year, today.Month, 1);
            choice = choice == today ? choice.AddDays(1) : choice;
            var defaultCell = host.Find<CheckBox>("选择日期 " + choice.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            defaultCell.IsChecked = true;
            Assert(due.SelectedDate == choice.AddDays(2), "Keeping the default daily start lost a manually entered deadline offset.");
            defaultCell.IsChecked = false;
            host.Find<RadioButton>("重复方式：按天").IsChecked = true;
            Assert(due.SelectedDate == today.AddDays(2), "An unchanged default start failed to restore the ordinary offset.");
            host.Find<DatePicker>("重复开始日期").SelectedDate = jan; due.SelectedDate = jan.AddDays(2);
            var finite = host.Find<RadioButton>("重复方式：指定日期"); finite.IsChecked = true;
            for (DateTime navigation = new DateTime(today.Year, today.Month, 1); navigation < jan; navigation = navigation.AddMonths(1))
                Click(host.Find<Button>("指定日期下个月"));
            Click(host.Find<Button>("指定日期下个月"));
            var febCell = host.Find<CheckBox>("选择日期 " + feb.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            febCell.IsChecked = true;
            Assert(due.SelectedDate == feb.AddDays(2), "Switching to selected dates lost the +2 day offset.");
            host.Find<RadioButton>("重复方式：按天").IsChecked = true;
            Assert(due.SelectedDate == jan.AddDays(2), "Switching back silently extended the daily deadline.");
            finite.IsChecked = true;
            repeat.IsChecked = false; Click(host.Find<Button>("保存待办"));
            Assert(captured.Recurrence == null && captured.DueDate == jan.AddDays(2), "A finite-rule date adjustment leaked into an ordinary task.");
            repeat.IsChecked = true; Assert(due.SelectedDate == feb.AddDays(2), "Reopening a draft lost its finite deadline.");
            febCell.IsChecked = false;
            Click(host.Find<Button>("指定日期上个月"));
            var janCell = host.Find<CheckBox>("选择日期 " + jan.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            janCell.IsChecked = true;
            Assert(due.SelectedDate == jan.AddDays(2), "An empty then reselected schedule reset its +2 day offset.");
            due.SelectedDate = jan.AddDays(4);
            janCell.IsChecked = false; Click(host.Find<Button>("指定日期下个月"));
            host.Find<CheckBox>("选择日期 " + feb.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).IsChecked = true;
            Assert(due.SelectedDate == feb.AddDays(4), "A manually edited offset was overwritten by the old automatic offset.");
            repeat.IsChecked = false; Click(host.Find<Button>("保存待办"));
            Assert(captured.DueDate == jan.AddDays(4), "Leaving recurrence discarded the last directly entered deadline.");
        } } finally { editor.Close(); }
    }

    private static void EditedRulePreviewUsesFutureUnpreparedPeriods()
    {
        DateTime today = DateTime.Today;
        var rule = new RecurringTaskRule { Recurrence = new RecurrenceOptions { StartDate = today, Frequency = RecurrenceFrequency.Daily },
            PreparedOccurrences = new List<DateTime> { today.AddDays(1) } };
        var editor = new TaskEditor(new TodoItem { Text = "已有提前生成的期次", HasDeadline = false }, false, delegate { return false; },
            rule.Recurrence, true, 24, null, rule);
        try { using (var host = new Host(editor)) {
            string text = host.Find<TextBlock>("下次生成日期").Text + " " + host.Find<TextBlock>("接下来三次预览").Text;
            for (int i = 2; i <= 4; i++) Assert(text.Contains(today.AddDays(i).ToString("M月d日", CultureInfo.InvariantCulture)),
                "Editing preview included today's committed period or a prepared occurrence.");
            host.Find<CheckBox>("设置截止日期").IsChecked = true;
            host.Find<DatePicker>("截止日期").SelectedDate = today.AddDays(1);
            host.Find<CheckBox>("设置具体时刻").IsChecked = true;
            host.Find<CheckBox>("提醒我").IsChecked = true;
            var reminder = host.Find<TextBlock>("提醒时间预览");
            Assert(reminder.Visibility == Visibility.Collapsed &&
                host.Find<TextBlock>("下次生成日期").Text.Contains(today.AddDays(2).ToString("M月d日", CultureInfo.InvariantCulture)) &&
                host.Find<TextBlock>("下次截止时间").Text.Contains(today.AddDays(3).ToString("M月d日", CultureInfo.InvariantCulture) + " 18:00") &&
                host.Find<TextBlock>("下次提醒时间").Text.Contains("17:45"), "Integrated plan is inconsistent or shown twice.");
            Assert(reminder.Text.Contains(today.AddDays(3).ToString("M月d日", CultureInfo.InvariantCulture) + " 17:45"),
                "Next reminder did not skip the already prepared occurrence.");
            host.Find<TextBox>("重复间隔天数").Text = "4";
            Assert(reminder.Text.Contains(today.AddDays(5).ToString("M月d日", CultureInfo.InvariantCulture) + " 17:45"),
                "Reminder preview did not refresh when the daily interval changed.");
            host.Find<CheckBox>("提醒我").IsChecked = false;
            Assert(host.Find<TextBlock>("下次提醒时间").Visibility == Visibility.Collapsed, "Disabled reminder left a stale time.");
            host.Find<CheckBox>("设置截止日期").IsChecked = false;
            Assert(host.Find<TextBlock>("下次截止时间").Visibility == Visibility.Collapsed, "Removed deadline left a stale time.");
        } } finally { editor.Close(); }
    }

    private static void EarlierSelectedDatePreview()
    {
        DateTime today = DateTime.Today, extra = today.AddDays(1), first = today.AddDays(10), last = today.AddDays(13);
        var rule = new RecurringTaskRule { ProcessedThrough = today, PreparedOccurrences = new List<DateTime> { first },
            Recurrence = new RecurrenceOptions { Frequency = RecurrenceFrequency.SelectedDates, StartDate = first,
                SelectedDates = new List<DateTime> { first, last } } };
        var editor = new TaskEditor(new TodoItem { Text = "指定日期重复", HasDeadline = false }, false, delegate { return false; },
            rule.Recurrence, true, 24, null, rule);
        try { using (var host = new Host(editor)) {
            var next = host.Find<TextBlock>("下次生成日期");
            Assert(next.Text.Contains(last.ToString("M月d日", CultureInfo.InvariantCulture)), "Converted date appeared in the preview twice.");
            if (extra.Month != first.Month) Click(host.Find<Button>("指定日期上个月"));
            host.Find<CheckBox>("选择日期 " + extra.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).IsChecked = true;
            string upcoming = host.Find<TextBlock>("接下来三次预览").Text;
            Assert(next.Text.Contains(extra.ToString("M月d日", CultureInfo.InvariantCulture)) &&
                upcoming.Contains(last.ToString("M月d日", CultureInfo.InvariantCulture)) &&
                !upcoming.Contains(first.ToString("M月d日", CultureInfo.InvariantCulture)), "Inserted earlier date and prepared period disagree with the scheduler.");
        } } finally { editor.Close(); }
    }

    private static void RowActionsAndHistory()
    {
        TodoState state = Fixture(); int edited = 0, paused = 0, stopped = 0, deleted = 0;
        var view = new TodoPanelView(new TodoViewActions { EditRecurringRule = delegate { edited++; },
            SetRecurringPaused = delegate(TodoItem item, bool target) { if (target) paused++; },
            StopRecurringRule = delegate { stopped++; }, Delete = delegate { deleted++; } });
        view.Render(state, new DateTime(2026, 11, 2), false, null);
        Grid row = view.List.Children.OfType<Grid>().Single(grid => Object.Equals(grid.Tag, "occurrence"));
        Assert(All(row).OfType<TextBlock>().Any(text => text.Text == "未设截止 · ↻ 每日"), "Repeat row lost its compact label.");
        Assert(!All(row).OfType<Grid>().Any(grid => Object.Equals(grid.Tag, "time-progress")), "Undated repeated row displayed a time bar.");
        foreach (string caption in new[] { "修改后续重复规则", "暂停后续生成", "停止后续重复", "删除本次事项" })
            row.ContextMenu.Items.OfType<MenuItem>().Single(item => Convert.ToString(item.Header) == caption).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Assert(edited == 1 && paused == 1 && stopped == 1 && deleted == 1, "Repeat-specific commands were not routed independently.");
        state.RecurringRules[0].IsPaused = true; view.Render(state, DateTime.Now, false, null);
        row = view.List.Children.OfType<Grid>().Single(grid => Object.Equals(grid.Tag, "occurrence"));
        Assert(row.ContextMenu.Items.OfType<MenuItem>().Any(item => Convert.ToString(item.Header) == "恢复后续生成"), "Paused rule has no resume entry.");
        state.RecurringRules[0].IsStopped = true; state.Items[0].IsCompleted = true; view.Render(state, DateTime.Now, false, null);
        row = view.List.Children.OfType<Grid>().Single(grid => Object.Equals(grid.Tag, "occurrence"));
        Assert(!row.ContextMenu.Items.OfType<MenuItem>().Any(item => Convert.ToString(item.Header) == "修改后续重复规则"), "Stopped history should not offer future-rule editing.");
        Assert(All(row).OfType<TextBlock>().Any(text => text.Text == "整理研究记录" && text.TextDecorations == TextDecorations.Strikethrough), "Completed repeat history lost its strike-through.");
    }

    private static void ManagementCommandsAndFailure()
    {
        TodoState state = Fixture(); int edits = 0, catchUps = 0; bool accept = false;
        var manager = new RecurringTasksWindow(delegate { return TodoStateCopy.Copy(state); }, delegate { edits++; },
            delegate(string id, bool target) { if (!accept) return false; state.RecurringRules[0].IsPaused = target; return true; },
            delegate { if (!accept) return false; state.RecurringRules[0].IsStopped = true; return true; },
            delegate { catchUps++; }, delegate { return new DateTime(2026, 11, 2); }, delegate { return new RecurrenceSummary { MissedCount = 3 }; });
        try { using (var host = new Host(manager)) {
            Assert(host.All<TextBlock>().Any(text => text.Text.Contains("3 期遗漏")), "Management did not show the missed count.");
            Click(host.Find<Button>("编辑后续规则：整理研究记录")); Assert(edits == 1, "Management edit did not target its rule.");
            Click(host.Find<Button>("切换重复规则：整理研究记录"));
            Assert(!state.RecurringRules[0].IsPaused && host.Find<TextBlock>("重复规则操作提示").Text.Contains("遗漏"), "Failed management save looked committed or lost recovery guidance.");
            accept = true; Click(host.Find<Button>("切换重复规则：整理研究记录"));
            Assert(state.RecurringRules[0].IsPaused && host.All<TextBlock>().Any(text => text.Text == "已暂停"), "Management pause did not refresh its projection.");
            Click(host.Find<Button>("切换重复规则：整理研究记录")); Assert(!state.RecurringRules[0].IsPaused, "Paused rule could not resume.");
            Click(host.Find<Button>("处理遗漏周期")); Assert(catchUps == 1, "Management catch-up entry was not routed.");
            var more = host.Find<Button>("更多操作：整理研究记录");
            var stop = more.ContextMenu.Items.OfType<MenuItem>().Single();
            Assert(AutomationProperties.GetName(stop) == "停止后续重复：整理研究记录", "The stop action lost its rule label.");
            stop.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent, stop));
            Assert(state.Items.Count == 1 && state.RecurringRules[0].IsStopped && host.All<TextBlock>().Any(text => text.Text.Contains("勾选“重复任务”")), "Stopping removed existing items or left a live rule row.");
        } } finally { manager.Close(); }
    }

    private static void CatchUpChoices()
    {
        int calls = 0; bool? chosen = null;
        var dialog = new RecurrenceCatchUpWindow(8, 2, delegate(bool include) { calls++; chosen = include; return false; });
        try { using (var host = new Host(dialog)) {
            Assert(host.All<TextBlock>().Any(text => text.Text == "全部已启用的规则"), "Global catch-up did not explain its scope.");
            Click(host.Find<Button>("补建遗漏周期")); Assert(calls == 1 && chosen == true, "Catch-up did not send explicit include intent.");
            Assert(host.All<TextBlock>().Any(text => text.Text.Contains("保存失败")), "Failed catch-up discarded the decision window.");
            Click(host.Find<Button>("跳过遗漏周期")); Assert(calls == 2 && chosen == false, "Skip did not remain a separate explicit choice.");
            Assert(host.All<TextBlock>().Any(text => text.Text.Contains("跳过后无法再次补建")) &&
                !host.All<TextBlock>().Any(text => text.Text.Contains("每批")), "A short catch-up needs a skip warning without batching details.");
        } } finally { dialog.Close(); }
        dialog = new RecurrenceCatchUpWindow(2, 1, delegate { return false; }, true);
        try { using (var host = new Host(dialog)) {
            Assert(host.All<TextBlock>().Any(text => text.Text == "仅当前规则"), "Rule catch-up did not explain its scope.");
        } } finally { dialog.Close(); }
        dialog = new RecurrenceCatchUpWindow(RecurringTasks.MaximumBatchSize, 1, delegate { return false; });
        try { using (var host = new Host(dialog)) {
            Assert(host.All<TextBlock>().Any(text => text.Text.Contains("每批最多 " + RecurringTasks.MaximumBatchSize)), "Large catch-up batches were not explained.");
        } } finally { dialog.Close(); }
    }

    private static void MainWindowSchedulingGuards()
    {
        DateTime now = new DateTime(2026, 11, 2, 10, 0, 0);
        TodoState state = Fixture(); state.Items.Clear(); state.RecurringRules[0].ProcessedThrough = now.Date.AddDays(-1);
        string path = Path.Combine(Path.GetTempPath(), "CornerTodo-recurring-ui-" + Guid.NewGuid().ToString("N"));
        var store = new TodoStore(path);
        var session = new TodoSession(store, state, true, delegate { return now; });
        var interaction = new ApplicationInteraction();
        var window = new MainWindow(store, session, true, true, new UnavailableStartupManager(null), new FakePanelHost(), interaction);
        try {
            window.Interaction.Initialize(state.Settings);
            interaction.EditorOpen = true;
            Assert(window.ProcessRecurrences(false) == 0 && session.Snapshot().Items.Count == 0, "An open editor did not defer occurrence generation.");
            interaction.EditorOpen = false;
            using (interaction.EnterModal()) Assert(window.ProcessRecurrences(false) == 0, "A modal operation did not defer occurrence generation.");
            FieldInfo menu = typeof(MainWindow).GetField("menuOpen", BindingFlags.Instance | BindingFlags.NonPublic);
            menu.SetValue(window, true); Assert(window.ProcessRecurrences(false) == 0, "An open menu did not defer occurrence generation."); menu.SetValue(window, false);
            FieldInfo hover = typeof(PanelController).GetField("pointerInside", BindingFlags.Instance | BindingFlags.NonPublic);
            hover.SetValue(window.Interaction, true);
            Assert(window.Interaction.IsInteractionBlocked, "Hover should continue to protect panel geometry.");
            window.Interaction.BeginMove(new Point());
            window.RefreshClock(now, false);
            Assert(session.Snapshot().Items.Count == 0, "Dragging must not rebuild the row under the pointer.");
            window.Interaction.EndMove();
            window.RefreshClock(now, false);
            Assert(window.CurrentState.Items.Count == 1, "A parked pointer stopped the daily recurrence.");
            hover.SetValue(window.Interaction, false);
            Assert(window.ProcessRecurrences(false) == 0 && window.CurrentState.Items.Count == 1, "Repeated UI ticks duplicated an occurrence.");
            typeof(MainWindow).GetMethod("QueueRecurrenceCheck", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(window, null);
            var operation = (DispatcherOperation)typeof(MainWindow).GetField("recurrenceOperation", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(window);
            Assert(operation != null && operation.Status == DispatcherOperationStatus.Pending, "Startup recurrence work was not queued for an idle boundary.");
            window.Dispose(); now = now.AddDays(1);
            Assert(operation.Status == DispatcherOperationStatus.Aborted && window.ProcessRecurrences(false) == 0, "Disposed windows retained scheduling callbacks.");
            Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.ContextIdle, new Action(delegate { }));
            Assert(new WindowInteropHelper(window).Handle == IntPtr.Zero && !Directory.Exists(path), "Scheduling wiring created native windows or production data.");
        }
        finally { window.Dispose(); window.Close(); }
    }

    private static void RuleDraftRecoveryAndIoFailure()
    {
        DateTime now = new DateTime(2026, 11, 2, 10, 0, 0);
        TodoState state = Fixture(); state.Items.Clear(); state.RecurringRules[0].ProcessedThrough = now.Date.AddDays(-1);
        string path = Path.Combine(Path.GetTempPath(), "CornerTodo-rule-recovery-" + Guid.NewGuid().ToString("N"));
        var store = new TodoStore(path); store.Save(state);
        var session = new TodoSession(store, state, false, delegate { return now; });
        var window = new MainWindow(store, session, true, false, new UnavailableStartupManager(null), new FakePanelHost(), new ApplicationInteraction());
        TaskEditor editor = null; string failure = null; bool recoverAccepted = false;
        editor = new TaskEditor(new TodoItem { Text = "整理研究记录", HasDeadline = false }, false, delegate(TaskDraft draft) {
            editor.RecoverRecurrenceHistory = null;
            bool saved = window.TrySaveRecurringRule("rule-one", draft, out failure);
            if (!saved && session.GetRecurrenceSummary("rule-one").MissedCount > 0) editor.RecoverRecurrenceHistory = delegate {
                if (!recoverAccepted) return false;
                session.ResolveMissedRecurrences(false);
                return session.GetRecurrenceSummary("rule-one").MissedCount == 0;
            };
            return saved;
        }, RecurringTasks.Copy(state.RecurringRules[0].Recurrence), true);
        editor.SaveErrorProvider = delegate { return failure; };
        try { using (var host = new Host(editor)) {
            Assert(session.GetRecurrenceSummary("rule-one").MissedCount == 0, "An editable current rule was misclassified as missed.");
            string longText = "仅修改未来：" + new string('研', 200); string longNotes = new string('注', 1800);
            host.Find<TextBox>("待办事项").Text = longText; host.Find<TextBox>("备注，选填").Text = longNotes;
            // A long edit crossing midnight must keep its input and expose recovery in-place.
            now = now.AddDays(2); Click(host.Find<Button>("保存待办"));
            Assert(editor.Result == null && failure != null && host.Find<TextBlock>("待办编辑错误提示").Text == failure && failure.Contains("遗漏"), "Core save failure was hidden behind the active editor.");
            Button recover = host.Find<Button>("保留草稿处理遗漏周期");
            Assert(recover.Visibility == Visibility.Visible, "Cross-midnight missed periods offered no in-place recovery.");
            Click(recover);
            Assert(editor.Result == null && host.Find<TextBox>("待办事项").Text == longText && host.Find<TextBox>("备注，选填").Text == longNotes,
                "Cancelling missed-period handling lost the existing draft.");
            recoverAccepted = true; Click(recover);
            Assert(recover.Visibility == Visibility.Collapsed && host.Find<TextBox>("备注，选填").Text == longNotes, "Resolving history did not retain the edit draft.");
            // Exercise a real locked atomic-store replacement, not a fake exception string.
            string before = File.ReadAllText(store.DataFilePath);
            using (var locked = new FileStream(store.DataFilePath, FileMode.Open, FileAccess.Read, FileShare.None)) {
                Click(host.Find<Button>("保存待办"));
                Assert(editor.Result == null && failure != null && host.Find<TextBlock>("待办编辑错误提示").Text == failure,
                    "Real IO failure detail was not displayed inside the editor.");
                Assert(recover.Visibility == Visibility.Collapsed && session.GetRecurringRule("rule-one").Text == "整理研究记录", "IO failure changed the rule or incorrectly offered history recovery.");
            }
            Assert(File.ReadAllText(store.DataFilePath) == before, "A locked failed save replaced the committed data.");
            SaveUnshown(host.Find<Button>("保存待办"), editor);
            Assert(editor.Result != null && session.GetRecurringRule("rule-one").Text == longText && session.GetRecurringRule("rule-one").Notes == longNotes,
                "Retry did not commit the retained long draft after history and IO recovery.");
        } }
        finally { editor.Close(); window.Dispose(); window.Close(); }
    }

    private static void DynamicEditorWorkAreaBounds()
    {
        foreach (int screenHeight in new[] { 720, 500 }) foreach (bool existingRule in new[] { false, true }) {
            var editor = new TaskEditor(new TodoItem { Text = "动态展开布局", HasDeadline = false }, false, delegate { return false; },
                existingRule ? new RecurrenceOptions { Frequency = RecurrenceFrequency.Daily, StartDate = new DateTime(2026, 11, 2) } : null, true);
            try {
                Rect area = new Rect(0, 0, 1280, screenHeight);
                editor.Top = screenHeight == 720 ? 81 : 60; editor.MaxHeight = screenHeight - 24;
                if (screenHeight == 500) editor.Width = 320;
                MainWindow.LimitChildHeightAtPosition(editor, area);
                using (var host = new Host(editor)) {
                    foreach (bool repeating in new[] { false, true }) foreach (int frequency in new[] { 0, 1, 2, 3 })
                    foreach (bool deadline in new[] { false, true }) foreach (bool notes in new[] { false, true }) {
                        host.Find<CheckBox>("重复任务").IsChecked = repeating;
                        host.Find<RadioButton>("重复方式：" + new[] { "按天", "按周", "按月", "指定日期" }[frequency]).IsChecked = true;
                        host.Find<CheckBox>("设置截止日期").IsChecked = deadline;
                        host.Find<Expander>("展开或收起备注").IsExpanded = notes; host.Layout();
                        Assert(editor.Top + editor.Height <= area.Bottom - 11, "Expanding editor settings placed the window below its work area.");
                        Assert(host.Fits(host.Find<Button>("保存待办")), "Dynamic settings moved Save outside the window.");
                    }
                    host.Find<CheckBox>("重复任务").IsChecked = false;
                    host.Find<CheckBox>("设置截止日期").IsChecked = false;
                    editor.SaveErrorProvider = delegate { return "保存失败：" + new string('错', 2000); };
                    Click(host.Find<Button>("保存待办")); host.Layout();
                    var errorScroll = host.Find<ScrollViewer>("待办保存错误详情");
                    Assert(errorScroll.ActualHeight <= 120 && errorScroll.ScrollableHeight > 0, "Long error detail did not remain bounded and scrollable.");
                    Assert(host.Fits(host.Find<Button>("保存待办")), "Long error detail pushed Save offscreen.");
                }
            }
            finally { editor.Close(); }
        }
    }

    private static void SaveUnshown(Button button, TaskEditor editor)
    {
        try { Click(button); }
        catch (InvalidOperationException error) {
            if (editor.Result == null || error.StackTrace == null || error.StackTrace.IndexOf("System.Windows.Window.set_DialogResult", StringComparison.Ordinal) < 0) throw;
        }
    }

    private sealed class FakePanelHost : IPanelHost
    {
        private Rect bounds = new Rect(1000, 20, 430, 475);
        public Rect GetBounds() { return bounds; }
        public void SetBounds(Rect value) { bounds = value; }
        public Rect WorkArea() { return new Rect(0, 0, 1600, 1000); }
    }

    private sealed class Host : IDisposable
    {
        private readonly Window window;
        private readonly FrameworkElement content;
        private readonly Grid canvas;
        internal Host(Window window)
        {
            this.window = window; content = (FrameworkElement)window.Content; window.Content = null;
            TextElement.SetFontFamily(content, window.FontFamily); TextElement.SetFontSize(content, window.FontSize);
            canvas = new Grid { Width = window.Width, Height = window.Height, Background = window.Background };
            canvas.Children.Add(content); Layout();
        }
        internal void Layout()
        {
            canvas.Width = window.Width; canvas.Height = window.Height;
            canvas.Measure(new Size(canvas.Width, canvas.Height)); canvas.Arrange(new Rect(0, 0, canvas.Width, canvas.Height)); canvas.UpdateLayout();
            Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.ContextIdle, new Action(delegate { })); canvas.UpdateLayout();
        }
        internal IEnumerable<T> All<T>() where T : DependencyObject { return RecurringUiTests.All(content).OfType<T>(); }
        internal bool Fits(FrameworkElement element)
        {
            Rect bounds = element.TransformToAncestor(canvas).TransformBounds(new Rect(element.RenderSize));
            return bounds.Height > 0 && bounds.Width > 0 && bounds.Top >= 0 && bounds.Left >= 0 && bounds.Bottom <= canvas.ActualHeight + 1 && bounds.Right <= canvas.ActualWidth + 1;
        }
        internal T Find<T>(string name) where T : DependencyObject
        {
            T result = All<T>().SingleOrDefault(value => AutomationProperties.GetName(value) == name);
            Assert(result != null, "Missing recurrence control: " + name); return result;
        }
        internal void WritePng(string outputDirectory, string name)
        {
            if (String.IsNullOrEmpty(outputDirectory)) return;
            Directory.CreateDirectory(outputDirectory);
            var image = new RenderTargetBitmap((int)Math.Ceiling(canvas.ActualWidth * 1.5), (int)Math.Ceiling(canvas.ActualHeight * 1.5),
                144, 144, PixelFormats.Pbgra32);
            image.Render(canvas);
            var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(image));
            using (var stream = File.Create(Path.Combine(outputDirectory, name))) png.Save(stream);
        }
        public void Dispose() { canvas.Children.Clear(); window.Content = content; }
    }
    private static IEnumerable<DependencyObject> All(DependencyObject root)
    {
        return Walk(root, new HashSet<DependencyObject>());
    }
    private static IEnumerable<DependencyObject> Walk(DependencyObject root, HashSet<DependencyObject> seen)
    {
        if (!seen.Add(root)) yield break;
        yield return root;
        foreach (object child in LogicalTreeHelper.GetChildren(root)) {
            var value = child as DependencyObject; if (value != null) foreach (var nested in Walk(value, seen)) yield return nested;
        }
        if (root is Visual) for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            foreach (var nested in Walk(VisualTreeHelper.GetChild(root, i), seen)) yield return nested;
    }
    private static void Click(Button button) { button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, button)); }
    private static void Assert(bool value, string message) { checks++; if (!value) throw new InvalidOperationException(message); }
}
