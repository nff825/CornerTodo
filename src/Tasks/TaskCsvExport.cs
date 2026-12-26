using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace CornerTodo
{
    internal sealed class TaskExportRow
    {
        public string Text { get; private set; }
        public string Status { get; private set; }
        public string Created { get; private set; }
        public string Due { get; private set; }
        public string Completed { get; private set; }
        public string Notes { get; private set; }
        public string PlannedStart { get; private set; }
        public string Progress { get; private set; }

        internal TaskExportRow(TodoItem item)
        {
            Text = item.Text ?? "";
            Status = item.IsCompleted ? "已完成" : "未完成";
            Created = FormatLocal(item.CreatedAt, "yyyy-MM-dd HH:mm:ss");
            Due = item.HasDeadline ? FormatLocal(item.DueDate, item.HasTime ? "yyyy-MM-dd HH:mm" : "yyyy-MM-dd") : "";
            Completed = item.IsCompleted && item.CompletedAt.HasValue ? FormatLocal(item.CompletedAt.Value, "yyyy-MM-dd HH:mm:ss") : "";
            Notes = item.Notes ?? "";
            PlannedStart = item.PlannedStart.HasValue ? FormatLocal(item.PlannedStart.Value, item.HasStartTime ? "yyyy-MM-dd HH:mm" : "yyyy-MM-dd") : "";
            Progress = item.CompletionPercent.HasValue ? item.CompletionPercent.Value.ToString(CultureInfo.InvariantCulture) + "%" : "";
        }

        private static string FormatLocal(DateTime value, string format)
        {
            if (value.Kind == DateTimeKind.Utc) value = value.ToLocalTime();
            return value.ToString(format, CultureInfo.InvariantCulture);
        }
    }

    internal static class TaskCsvExport
    {
        internal static void Quarter(DateTime now, bool previous, out DateTime start, out DateTime end)
        {
            DateTime today = RecurringTasks.LocalDate(now);
            int firstMonth = ((today.Month - 1) / 3) * 3 + 1;
            start = new DateTime(today.Year, firstMonth, 1);
            if (previous) start = start.AddMonths(-3);
            int lastMonth = start.Month + 2;
            end = new DateTime(start.Year, lastMonth, DateTime.DaysInMonth(start.Year, lastMonth));
        }

        internal static List<TaskExportRow> SelectRows(IEnumerable<TodoItem> items, DateTime? start = null, DateTime? end = null)
        {
            if (items == null) throw new ArgumentNullException("items");
            if (start.HasValue != end.HasValue) throw new ArgumentException("请选择完整的起止日期。");

            if (start.HasValue)
            {
                DateTime first = RecurringTasks.LocalDate(start.Value);
                DateTime last = RecurringTasks.LocalDate(end.Value);
                if (first > last) throw new ArgumentException("开始日期不能晚于结束日期。");
                items = items.Where(item => {
                    if (!item.IsCompleted || !item.CompletedAt.HasValue) return false;
                    DateTime day = RecurringTasks.LocalDate(item.CompletedAt.Value);
                    return first <= day && day <= last;
                });
            }

            var rows = items.Select(item => new TaskExportRow(item));
            // The fixed-width local timestamps sort chronologically, including legacy Unspecified timestamps.
            return rows.OrderBy(row => start.HasValue ? row.Completed : row.Created, StringComparer.Ordinal)
                       .ToList();
        }

        internal static void Write(string path, IEnumerable<TaskExportRow> rows)
        {
            if (rows == null) throw new ArgumentNullException("rows");
            string destination = Path.GetFullPath(path);
            if (!String.Equals(Path.GetExtension(destination), ".csv", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("请选择扩展名为 .csv 的文件。", "path");
            string temporary = Path.Combine(Path.GetDirectoryName(destination), ".cornertodo-export-" + Guid.NewGuid().ToString("N") + ".tmp");

            var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            try
            {
                // The destination is only replaced once all rows have been encoded and flushed.
                using (stream)
                {
                    using (var writer = new StreamWriter(stream, new UTF8Encoding(true, true), 4096, true))
                    {
                        writer.NewLine = "\r\n";
                        writer.WriteLine("事项,状态,创建时间,截止日期,实际完成时间,备注,计划开始时间,完成进度");
                        foreach (TaskExportRow row in rows)
                        {
                            writer.WriteLine(String.Join(",", CsvCell(row.Text), row.Status, row.Created,
                                                         row.Due, row.Completed, CsvCell(row.Notes), row.PlannedStart, row.Progress));
                        }
                    }
                    stream.Flush(true);
                }
                if (File.Exists(destination)) File.Replace(temporary, destination, null);
                else File.Move(temporary, destination);
            }
            finally
            {
                try { File.Delete(temporary); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        private static string CsvCell(string text)
        {
            // Excel/WPS may interpret user-authored text as a formula even inside CSV quotes.
            // Check past leading whitespace while preserving every character of the original text.
            string trimmed = text.TrimStart();
            if (trimmed.Length != 0 && "=+-@＝＋－＠".IndexOf(trimmed[0]) >= 0) text = "'" + text;
            return "\"" + text.Replace("\"", "\"\"") + "\"";
        }

    }
}
