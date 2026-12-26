using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CornerTodo;

internal static class TaskCsvExportTests
{
    internal static void Run()
    {
        DateTime february = new DateTime(2027, 2, 3, 9, 0, 0, DateTimeKind.Local);
        DateTime first, last;
        TaskCsvExport.Quarter(february, false, out first, out last);
        Check(first == new DateTime(2027, 1, 1) && last == new DateTime(2027, 3, 31), "current quarter");
        TaskCsvExport.Quarter(february.ToUniversalTime(), true, out first, out last);
        Check(first == new DateTime(2026, 10, 1) && last == new DateTime(2026, 12, 31), "previous quarter across years");

        var before = Finished("prior", first.AddTicks(-1));
        var during = Finished("=项目进度", first);
        during.Notes = "\t@SUM(1,2)\r\n说明含\"引号\"";
        during.DueDate = first.AddDays(-2);
        var atEnd = Finished("=项目进度", last.AddDays(1).AddTicks(-1));
        // Each generated occurrence is independently exportable, including records with a shared title.
        during.RecurringRuleId = atEnd.RecurringRuleId = "rule-A";
        during.OccurrenceDate = first; atEnd.OccurrenceDate = last;
        atEnd.HasDeadline = false;
        var after = Finished("next", last.AddDays(1));
        var pending = new TodoItem { Text = "未完成工作", CreatedAt = february, DueDate = first, HasTime = true };
        pending.PlannedStart = first.AddHours(-12); pending.HasStartTime = true; pending.Progress = 35;
        during.Progress = 80;
        var unknown = Finished("无完成时间的旧记录", first);
        unknown.CompletedAt = null;
        var input = new[] { after, atEnd, pending, unknown, before, during };

        var selected = TaskCsvExport.SelectRows(input, first, last);
        Check(selected.Count == 2 && selected[0].Completed == "2026-10-01 00:00:00" &&
              selected[1].Completed == "2026-12-31 23:59:59", "completion boundaries / repeated occurrences / chronological order");
        Check(selected[0].Due == "2026-09-29" && selected[1].Due == "", "date-only and missing deadlines");
        Check(selected[0].Text == "=项目进度" && selected[0].Notes == during.Notes, "unmodified preview strings");
        Check(TaskCsvExport.SelectRows(input, last, last).Count == 1, "single-day range includes the evening");
        Check(TaskCsvExport.SelectRows(input, february, february).Count == 0, "empty period");
        var all = TaskCsvExport.SelectRows(input);
        Check(all.Single(r => r.Text == pending.Text).PlannedStart == "2026-09-30 12:00" && all.Single(r => r.Text == pending.Text).Progress == "35%"
            && selected[0].Progress == "100%" && selected[1].Progress == "", "planned time, tracked and untracked completion");
        Check(all.Count == input.Length && all.Count(r => r.Completed == "") == 2, "all current records, including missing dates");
        Check(all.Any(r => r.Status == "未完成" && r.Due == "2026-10-01 00:00"), "explicit midnight deadline");
        Check(all.Any(r => r.Created == "2027-02-03 09:00:00"), "creation timestamp");
        Throws<ArgumentException>(delegate { TaskCsvExport.SelectRows(input, null, last); });
        Throws<ArgumentException>(delegate { TaskCsvExport.SelectRows(input, last, first); });
        var utc = Finished("本地日期", february);
        utc.CompletedAt = february.Date.AddMinutes(1).ToUniversalTime();
        Check(TaskCsvExport.SelectRows(new[] { utc }, february, february).Single().Completed ==
              "2027-02-03 00:01:00", "local date filtering and formatting for UTC timestamps");
        during.Text = "changed after preview";
        Check(selected[0].Text == "=项目进度", "snapshot consistency");

        string folder = Path.Combine(Path.GetTempPath(), "CornerTodo-csv-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, "季度.CSV");
        try
        {
            TaskCsvExport.Write(file, selected);
            byte[] bytes = File.ReadAllBytes(file);
            Check(bytes.Take(3).SequenceEqual(new byte[] { 239, 187, 191 }), "UTF-8 BOM");
            string csv = new UTF8Encoding(false, true).GetString(bytes, 3, bytes.Length - 3);
            Check(csv.StartsWith("事项,状态,创建时间,截止日期,实际完成时间,备注,计划开始时间,完成进度\r\n", StringComparison.Ordinal), "column headings");
            Check(csv.Contains("\"'=项目进度\",已完成,") && csv.Contains("\"'\t@SUM(1,2)\r\n说明含\"\"引号\"\"\""), "formula-neutral text and correct CSV escaping");
            Check(csv.EndsWith(",,2026-12-31 23:59:59,\"\",,\r\n", StringComparison.Ordinal), "missing date, empty notes and record terminator");
            Throws<InvalidOperationException>(delegate { TaskCsvExport.Write(file, Interrupted(selected[0])); });
            Check(File.ReadAllBytes(file).SequenceEqual(bytes), "partial write preserves prior destination");
            Check(Directory.GetFiles(folder).Length == 1, "failed write cleans scratch file");
            TaskCsvExport.Write(file, new TaskExportRow[0]);
            Check(File.ReadAllLines(file).Length == 1, "existing export replaced with header-only export");
            Throws<ArgumentException>(delegate { TaskCsvExport.Write(Path.Combine(folder, "todos.json"), selected); });
            Check(!File.Exists(Path.Combine(folder, "todos.json")), "non-CSV destination rejected");
        }
        finally
        {
            File.Delete(file);
            Directory.Delete(folder);
        }
        Console.WriteLine("PASS: task export reporting periods, snapshot rows and atomic CSV writes.");
    }

    private static TodoItem Finished(string text, DateTime completedAt)
    {
        return new TodoItem { Text = text, IsCompleted = true, CreatedAt = completedAt.AddDays(-1),
            CompletedAt = completedAt, DueDate = completedAt.Date };
    }

    private static IEnumerable<TaskExportRow> Interrupted(TaskExportRow first)
    {
        yield return first;
        throw new InvalidOperationException("Test interruption");
    }

    private static void Check(bool ok, string label)
    {
        if (!ok) throw new Exception("Task CSV export failed: " + label);
    }

    private static void Throws<T>(Action action) where T : Exception
    {
        try { action(); } catch (T) { return; }
        throw new Exception("Task CSV export expected " + typeof(T).Name);
    }
}
