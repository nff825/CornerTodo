using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CornerTodo;

internal static class DeadlineCalendarUiTests
{
    private static readonly DateTime Now = new DateTime(2026, 11, 12, 10, 0, 0, DateTimeKind.Local);

    internal static void Run(string outputDirectory)
    {
        var state = new TodoState();
        var report = Item("report", "向李老师汇报研究进展", Now.Date.AddHours(15));
        var data = Item("data", "整理实验数据", Now.Date.AddHours(17).AddMinutes(30));
        var summary = Item("summary", "提交本周小结", Now.Date);
        summary.HasTime = false;
        var undated = Item("undated", "整理参考文献", DateTime.MinValue);
        undated.HasDeadline = false; undated.HasTime = false;
        state.Items.AddRange(new[] { report, data, summary, undated,
            Item("late", "提交报销", Now.AddDays(-1)),
            Item("outline", "提交论文提纲", Now.AddDays(1)),
            Item("notes", "归档会议纪要", Now.AddDays(4)),
            Item("proposal", "提交开题报告", Now.AddDays(8)) });

        DeadlineCalendarWindow window = null;
        bool acceptCompletion = false;
        string edited = null;
        window = new DeadlineCalendarWindow(state, Now,
            delegate(TodoItem item) { edited = item.Id; },
            delegate(TodoItem item, bool completed) {
                if (!acceptCompletion) return false;
                state.Items.Single(candidate => candidate.Id == item.Id).IsCompleted = completed;
                window.Refresh(state, Now);
                return true;
            });
        try {
            object root = window.Content;
            Check(!window.Topmost, "Desktop mode opened an always-on-top calendar.");
            state.Settings.AlwaysOnTop = true;
            window.Refresh(state, Now);
            Check(window.Topmost, "A floating panel can obscure a calendar in the normal z-order group.");
            state.Settings.AlwaysOnTop = false;
            window.Refresh(state, Now);
            Check(!window.Topmost, "Returning to desktop mode left the calendar always on top.");
            var day = Find<Button>(root, "CalendarDay_20261112");
            Check(Elements<TextBlock>(day).Any(text => text.Text == "+1 项"), "A date with three tasks did not show the overflow count.");
            Check(Find<TextBlock>(root, "CalendarDetailTitle").Text.Contains("11月12日"), "The window did not open on today's date.");
            Check(Find<CheckBox>(root, "CalendarComplete_summary") != null, "The third task was missing from the selected day's detail.");

            Click(Find<Button>(root, "CalendarNextMonth"));
            Check(Find<TextBlock>(root, "CalendarMonthTitle").Text == "2026年12月", "Next month did not change the calendar.");
            Click(Find<Button>(root, "CalendarToday"));
            Check(Find<TextBlock>(root, "CalendarMonthTitle").Text == "2026年11月", "Today did not return to the current month.");
            Click(Find<Button>(root, "CalendarDay_20261113"));
            Check(Find<CheckBox>(root, "CalendarComplete_outline") != null, "Selecting a date did not update the details.");
            Check(Find<TextBlock>(root, "CalendarTodayBadge").Visibility == Visibility.Collapsed,
                "The today badge should only describe the current date.");

            Click(Find<Button>(root, "CalendarOverdue"));
            Check(Find<CheckBox>(root, "CalendarComplete_late") != null, "The overdue entry did not open its task list.");
            Click(Find<Button>(root, "CalendarUnscheduled"));
            Check(Find<CheckBox>(root, "CalendarComplete_undated") != null, "The undated entry did not open its task list.");
            Check(Find<TextBlock>(root, "CalendarTime_undated").Visibility == Visibility.Collapsed,
                "An undated item must not be presented as an all-day deadline.");
            window.Refresh(state, Now.AddSeconds(10));
            Check(Find<TextBlock>(root, "CalendarDetailTitle").Text == "未设截止", "A timed refresh discarded the current view.");
            var large = state.Settings.Appearance.Clone(); large.TextScale = 1.5;
            var undatedEdit = Find<Button>(root, "CalendarEdit_undated");
            window.Refresh(state, Now, large);
            TextBlock undatedTitle = Elements<TextBlock>(root).Single(text => text.Text == undated.Text);
            Check(Math.Abs(undatedTitle.FontSize - 21) < 0.001, "A calendar preview did not scale task text.");
            Check(Object.ReferenceEquals(undatedEdit, Find<Button>(root, "CalendarEdit_undated")), "A size preview recreated an unchanged task row.");
            Check(Find<TextBlock>(root, "CalendarDetailTitle").Text == "未设截止" && state.Settings.Appearance.TextScale == 1,
                "A size preview changed the selected view or committed the draft.");
            window.Refresh(state, Now);
            Check(Math.Abs(undatedTitle.FontSize - 14) < 0.001, "Cancelling a calendar size preview did not restore its text.");

            Click(Find<Button>(root, "CalendarToday"));
            Click(Find<Button>(root, "CalendarEdit_report"));
            Check(edited == "report", "Edit was routed to the wrong task.");
            var complete = Find<CheckBox>(root, "CalendarComplete_report");
            Toggle(complete, true);
            Check(complete.IsChecked == false && Find<TextBlock>(root, "CalendarStatus").Visibility == Visibility.Visible,
                "A failed save left an optimistic completion state or hid its error.");
            acceptCompletion = true;
            Toggle(complete, true);
            Check(Find<CheckBox>(root, "CalendarComplete_report") == null, "A completed task remained in the default filter.");
            Find<CheckBox>(root, "CalendarIncludeCompleted").IsChecked = true;
            complete = Find<CheckBox>(root, "CalendarComplete_report");
            Check(complete != null && complete.IsChecked == true, "The completed filter did not restore the completed task.");
            Toggle(complete, false);
            Check(!report.IsCompleted, "The completed task could not be restored.");
            Find<CheckBox>(root, "CalendarIncludeCompleted").IsChecked = false;

            data.DueDate = Now.AddDays(1);
            window.Refresh(state, Now);
            Check(Find<CheckBox>(root, "CalendarComplete_data") == null, "An edited deadline did not leave its previous date.");
            Click(Find<Button>(root, "CalendarDay_20261113"));
            Check(Find<CheckBox>(root, "CalendarComplete_data") != null, "An edited deadline did not reach its new date.");
            data.DueDate = Now.Date.AddHours(17).AddMinutes(30);
            window.Refresh(state, Now);
            Click(Find<Button>(root, "CalendarToday"));
            var selectedCell = Find<Button>(root, "CalendarDay_20261112");
            state.Settings.Appearance.TextScale = 1.5;
            window.Refresh(state, Now);
            Check(Object.ReferenceEquals(selectedCell, Find<Button>(root, "CalendarDay_20261112")), "Changing saved text size replaced the date controls.");
            Check(Elements<TextBlock>(selectedCell).Any(text => text.Text == "+1 项" && Math.Abs(text.FontSize - 15) < 0.001),
                "Calendar overflow labels did not follow text size.");
            var time = Find<TextBlock>(root, "CalendarTime_report");
            Check(time.Text == "15:00" && AutomationProperties.GetName(time) == "15:00 截止" && Math.Abs(time.FontSize - 21) < 0.001,
                "Calendar deadline time lost its caption or did not follow text size.");
            Check(Find<TextBlock>(root, "CalendarTime_summary").Text == "全天" &&
                Find<TextBlock>(root, "CalendarTodayBadge").Visibility == Visibility.Visible,
                "The day detail needs an all-day label and today's date badge.");
            state.Settings.Appearance.TextScale = 1;
            window.Refresh(state, Now);
            Check(Object.ReferenceEquals(Find<Button>(root, "CalendarOverdue").Parent, Find<Button>(root, "CalendarUnscheduled").Parent),
                "Calendar filters are no longer grouped together.");
            if (!String.IsNullOrWhiteSpace(outputDirectory)) Render(window, outputDirectory);
        }
        finally { window.Close(); }
        CheckHolidaySchedule(outputDirectory);
        Console.WriteLine("PASS: deadline calendar navigation, saved updates, rollback, filters and offscreen layout.");
    }

    private static void CheckHolidaySchedule(string outputDirectory)
    {
        var first = new DateTime(2027, 1, 1);
        var marked = Enumerable.Range(0, 365).Select(offset => first.AddDays(offset))
            .Where(date => ChineseHolidayCalendar.On(date) != null).ToList();
        Check(marked.Count == 34 && marked.Count(date => !ChineseHolidayCalendar.On(date).IsWorkday) == 29,
            "The annual 2027 schedule must contain 29 days off and 5 makeup days.");
        Check(String.Join(",", marked.Where(date => ChineseHolidayCalendar.On(date).IsWorkday)
            .Select(date => date.ToString("MMdd", CultureInfo.InvariantCulture))) == "0131,0214,0508,0926,1009", "Incorrect makeup workday.");
        const string restDays = "0101,0102,0103,0205,0206,0207,0208,0209,0210,0211,0212,0213,0403,0404,0405," +
            "0501,0502,0503,0504,0505,0609,0915,1001,1002,1003,1004,1005,1006,1007";
        Check(String.Join(",", marked.Where(date => !ChineseHolidayCalendar.On(date).IsWorkday)
            .Select(date => date.ToString("MMdd", CultureInfo.InvariantCulture))) == restDays, "Incorrect day off.");
        Check(ChineseHolidayCalendar.On(first.AddYears(1)) == null, "The 2027 schedule repeated into another year.");
        DateTime localFeb5 = new DateTime(2027, 2, 5, 0, 5, 0, DateTimeKind.Local);
        Check(ChineseHolidayCalendar.On(localFeb5.ToUniversalTime()).Description == "除夕 · 春节假期",
            "A UTC deadline did not use the user's local calendar date.");
        var feb3 = new DateTime(2027, 2, 3, 12, 0, 0, DateTimeKind.Local);
        var state = new TodoState();
        state.Items.Add(Item("next", "整理项目资料", feb3.Date.AddDays(1).AddHours(11)));
        state.Items.Add(Item("eve", "提交值班安排", feb3.Date.AddDays(2).AddHours(9)));
        state.Items.Add(Item("work", "汇总交接事项", feb3.Date.AddDays(11).AddHours(9)));
        foreach (TodoItem item in state.Items) item.CreatedAt = feb3.AddDays(-3);
        var window = new DeadlineCalendarWindow(state, feb3, null, null);
        try {
            object root = window.Content;
            Check(AutomationProperties.GetName(Find<Button>(root, "CalendarDay_20270131")).Contains("春节调休上班"),
                "The adjacent month's compensation day was not labelled.");
            for (int day = 5; day <= 13; day++) {
                var button = Find<Button>(root, "CalendarDay_202702" + day.ToString("00"));
                Check(Elements<TextBlock>(button).Any(label => label.Text == "休"), "Missing Spring Festival badge on " + day);
            }
            Click(Find<Button>(root, "CalendarDay_20270205"));
            var detail = Find<TextBlock>(root, "CalendarDetailHoliday");
            Check(detail.Text == "除夕 · 春节假期" && Find<TextBlock>(root, "CalendarDetailTitle").Text.Contains("星期五"),
                "New Year's Eve should fall on Friday.");
            Click(Find<Button>(root, "CalendarDay_20270221"));
            Check(detail.Visibility == Visibility.Collapsed, "An ordinary Sunday displayed a holiday.");
            Click(Find<Button>(root, "CalendarDay_20270214"));
            Check(detail.Text == "春节调休上班" && detail.Visibility == Visibility.Visible &&
                Elements<TextBlock>(Find<Button>(root, "CalendarDay_20270214")).Any(label => label.Text == "班") &&
                Find<CheckBox>(root, "CalendarComplete_work") != null, "Makeup day and task were not shown together.");
            Click(Find<Button>(root, "CalendarOverdue"));
            Check(detail.Visibility == Visibility.Collapsed, "The holiday badge remained visible in the overdue filter.");
            Click(Find<Button>(root, "CalendarDay_20270214"));
            if (!String.IsNullOrEmpty(outputDirectory)) Render(window, outputDirectory, "CalendarDay_20270214", "holiday-calendar.png");
        } finally { window.Close(); }

        var panel = new TodoPanelView(new TodoViewActions());
        var large = AppearanceSettings.CreateDark(); large.TextScale = 1.5;
        panel.Render(state, feb3, false, large);
        var surface = new Border { Child = panel.Surface, Width = 320, Height = 550, Background = Theme.Brush("#AFCFD9") };
        TextElement.SetFontFamily(surface, new FontFamily("Microsoft YaHei UI"));
        Layout(surface);
        var labels = Elements<TextBlock>(panel.List).Where(text => Object.Equals(text.Tag, "deadline")).ToList();
        Check(labels[0].Text == "明天（周四）11:00" && labels[1].Text == "2月5日（周五）09:00" &&
            labels[2].Text == "2月14日（周日）09:00", "List lost a weekday or time.");
        Check(Elements<TextBlock>(labels[1].Parent).Any(label => label.Text == "休") &&
            Elements<TextBlock>(labels[2].Parent).Any(label => label.Text == "班"), "List lost the work/rest mark alongside the due date.");
        Check(labels.All(text => text.FontSize == 18 && text.ActualHeight >= text.DesiredSize.Height &&
            text.ActualWidth <= 320 && text.TextWrapping == TextWrapping.Wrap), "Large text cannot wrap inside the narrow panel.");
        panel.UpdateTimes(feb3.AddDays(1));
        Check(labels[1].Text == "明天（周五）09:00", "The holiday date failed to roll over at midnight.");
        if (!String.IsNullOrEmpty(outputDirectory)) {
            panel.Render(state, feb3, true, null); surface.Width = 430; surface.Height = 475;
            Layout(surface);
            WritePng(surface, outputDirectory, "holiday-panel.png");
        }
    }

    private static TodoItem Item(string id, string title, DateTime due)
    {
        return new TodoItem { Id = id, Text = title, DueDate = due, HasTime = true, CreatedAt = Now.AddDays(-2) };
    }

    private static void Click(Button button) { button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, button)); }
    private static void Toggle(CheckBox box, bool value)
    {
        box.IsChecked = value;
        box.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent, box));
    }

    private static T Find<T>(object root, string id) where T : DependencyObject
    {
        return Elements<T>(root).SingleOrDefault(element => AutomationProperties.GetAutomationId(element) == id);
    }

    private static IEnumerable<T> Elements<T>(object root) where T : DependencyObject
    {
        T match = root as T;
        if (match != null) yield return match;
        DependencyObject dependency = root as DependencyObject;
        if (dependency == null) yield break;
        foreach (object child in LogicalTreeHelper.GetChildren(dependency))
            foreach (T element in Elements<T>(child)) yield return element;
    }

    private static void Layout(FrameworkElement host)
    {
        var size = new Size(host.Width, host.Height);
        host.Measure(size); host.Arrange(new Rect(size)); host.UpdateLayout();
    }

    private static void Render(DeadlineCalendarWindow window, string outputDirectory,
        string selectedId = "CalendarDay_20261112", string fileName = "deadline-calendar.png")
    {
        var content = (FrameworkElement)window.Content;
        window.Content = null;
        var host = new Border { Child = content, Width = window.Width, Height = window.Height - 40,
            Background = window.Background, UseLayoutRounding = true, SnapsToDevicePixels = true };
        TextElement.SetFontFamily(host, window.FontFamily);
        TextElement.SetFontSize(host, window.FontSize);
        Layout(host);
        Check(Find<Button>(host, selectedId).ActualHeight >= 55, "A normal-sized calendar compressed its task cells.");
        Check(Find<Button>(host, "CalendarUnscheduled").ActualHeight > 0, "The undated entry is missing from the layout.");
        WritePng(host, outputDirectory, fileName);
    }

    private static void WritePng(FrameworkElement host, string outputDirectory, string fileName)
    {
        var image = new RenderTargetBitmap((int)host.Width, (int)host.Height, 96, 96, PixelFormats.Pbgra32);
        image.Render(host);
        var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(image));
        Directory.CreateDirectory(outputDirectory);
        using (FileStream file = File.Create(Path.Combine(outputDirectory, fileName))) png.Save(file);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
