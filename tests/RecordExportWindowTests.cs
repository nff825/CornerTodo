using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CornerTodo;

internal static class RecordExportWindowTests
{
    private static readonly DateTime Now = new DateTime(2027, 2, 3, 9, 0, 0, DateTimeKind.Local);

    internal static void Run(string outputDirectory = null)
    {
        DateTime q4 = new DateTime(2026, 12, 28);
        var state = new TodoState { Items = new List<TodoItem> {
            Item("提交季度小结", q4, q4.AddHours(15)),
            Item("整理项目资料", null, q4.AddDays(2)),
            Item("准备汇报", q4, new DateTime(2027, 1, 1)),
            Item("汇总交接事项", Now.AddDays(11), null)
        } };
        int writes = 0;
        string path = null;
        var window = new RecordExportWindow(state, Now, name => {
            Check(name.EndsWith(".csv"), "The default filename must be CSV."); return path;
        }, delegate(string file, IEnumerable<TaskExportRow> data) {
            writes++; if (writes == 1) throw new IOException("文件正在使用。");
            Check(file == path && data.Select(r => r.Text).SequenceEqual(new[] { "整理项目资料" }), "Wrong path or filtered records written.");
        });
        try {
            Button save = Get<Button>(window, "ExportSave");
            Check(Count(window) == 4 && save.IsEnabled, "All records must include unfinished and unscheduled tasks.");
            Get<RadioButton>(window, "ExportByDate").IsChecked = true;
            Check(Count(window) == 1, "Current-quarter records must use actual completion dates.");
            Check(Get<RadioButton>(window, "ExportCurrent").IsChecked == true &&
                Get<RadioButton>(window, "ExportByDate").IsChecked == true, "Scope and date options should retain independent selections.");
            Check(Get<DataGrid>(window, "ExportPreview").MinRowHeight >= 30 && Get<TextBlock>(window, "ExportCount").Parent is WrapPanel,
                "The preview should keep its row spacing and count next to the table heading.");
            Get<RadioButton>(window, "ExportPrevious").IsChecked = true;
            Check(Count(window) == 2 && Get<TextBlock>(window, "ExportRange").Text == "2026年10月1日 — 2026年12月31日",
                "Previous-quarter dates crossed a year incorrectly.");
            Render(window, 650, 435, outputDirectory);
            Get<RadioButton>(window, "ExportCustom").IsChecked = true;
            DatePicker from = Get<DatePicker>(window, "ExportFrom"), until = Get<DatePicker>(window, "ExportUntil");
            from.SelectedDate = q4.AddDays(2); until.SelectedDate = q4;
            Check(!save.IsEnabled && Get<TextBlock>(window, "ExportMessage").Text.Contains("结束日期"), "A reversed range must block saving.");
            until.SelectedDate = null;
            Check(!save.IsEnabled, "An incomplete range must block saving.");
            until.SelectedDate = from.SelectedDate;
            Check(Count(window) == 1 && save.IsEnabled, "An inclusive one-day range must work.");
            Render(window, 360, 262, null);
            Click(save);
            Check(writes == 0 && Count(window) == 1, "Cancelling the file picker must preserve the selection.");
            path = "测试导出.csv"; Click(save);
            Check(writes == 1 && Get<TextBlock>(window, "ExportMessage").Text.Contains("文件正在使用") && save.IsEnabled,
                "A failed write must keep the filter and offer retry.");
            Click(save);
            Check(writes == 2 && Get<TextBlock>(window, "ExportMessage").Text.Contains("已导出 1 条"), "Retry did not confirm success.");
            from.SelectedDate = q4.AddDays(7); until.SelectedDate = from.SelectedDate;
            Check(!save.IsEnabled && Count(window) == 0, "A range without completed items must show an empty preview.");
            Get<RadioButton>(window, "ExportAll").IsChecked = true;
            Check(Count(window) == 4 && save.IsEnabled, "Returning to all records lost rows.");
        }
        finally { window.Close(); }

        var large = new TodoState();
        for (int index = 0; index < 60; index++) large.Items.Add(Item("任务 " + index, null, null));
        int exportCount = 0;
        var many = new RecordExportWindow(large, Now, name => "全部.csv", (file, rows) => exportCount = rows.Count());
        try {
            Check(Count(many) == 50 && Get<TextBlock>(many, "ExportCount").Text.Contains("60"), "A long preview must report the full count.");
            Click(Get<Button>(many, "ExportSave")); Check(exportCount == 60, "The visual preview limit must not truncate the CSV.");
        }
        finally { many.Close(); }
        Console.WriteLine("PASS: record export window filters, inclusive ranges, rendering, cancel/retry and full export.");
    }

    private static TodoItem Item(string text, DateTime? due, DateTime? finished)
    {
        return new TodoItem { Id = text, Text = text, CreatedAt = Now.AddMonths(-5), HasDeadline = due.HasValue,
            DueDate = due.GetValueOrDefault(), IsCompleted = finished.HasValue, CompletedAt = finished };
    }
    private static int Count(Window window) { return Get<DataGrid>(window, "ExportPreview").Items.Count; }
    private static void Click(Button button) { button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, button)); }

    private static T Get<T>(DependencyObject root, string id) where T : DependencyObject
    {
        T result = Find<T>(root, id);
        if (result == null) throw new InvalidOperationException("Missing control: " + id);
        return result;
    }
    private static T Find<T>(DependencyObject root, string id) where T : DependencyObject
    {
        if (AutomationProperties.GetAutomationId(root) == id) return (T)root;
        foreach (object child in LogicalTreeHelper.GetChildren(root)) {
            var element = child as DependencyObject;
            if (element == null) continue;
            T result = Find<T>(element, id);
            if (result != null) return result;
        }
        return null;
    }

    private static void Render(Window window, int width, int height, string directory)
    {
        var content = (FrameworkElement)window.Content; window.Content = null;
        var host = new Border { Child = content, Width = width, Height = height, Background = window.Background,
            Language = window.Language, UseLayoutRounding = true, SnapsToDevicePixels = true };
        try {
            TextElement.SetFontFamily(host, window.FontFamily); TextElement.SetFontSize(host, window.FontSize);
            var size = new Size(width, height); host.Measure(size); host.Arrange(new Rect(size)); host.UpdateLayout();
            Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.ContextIdle, new Action(delegate { })); host.UpdateLayout();
            var save = Get<Button>(host, "ExportSave"); var pos = save.TranslatePoint(new Point(), host);
            Check(pos.Y >= 0 && pos.Y + save.ActualHeight <= height && save.ActualHeight > 0 &&
                pos.X >= 0 && pos.X + save.ActualWidth <= width, "Save button is clipped.");
            if (directory != null) {
                Directory.CreateDirectory(directory);
                var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32); bitmap.Render(host);
                var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(bitmap));
                using (var stream = File.Create(Path.Combine(directory, "record-export.png"))) png.Save(stream);
            }
        }
        finally { host.Child = null; window.Content = content; }
    }
    private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
