using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace CornerTodo
{
    public enum TaskPriority { High = 1, Normal = 2, Low = 3 }
    public enum TaskSortMode { Deadline = 0, Priority = 1 }
    public enum ProgressDisplay { Automatic, Elapsed, Completion, Both, Hidden }

    public sealed class TodoItem
    {
        public TodoItem() { Notes = ""; FileLinks = new List<string>(); Priority = TaskPriority.Normal; HasDeadline = true; }

        public string Id { get; set; }
        public string Text { get; set; }
        public string Notes { get; set; }
        public List<string> FileLinks { get; set; }
        public TaskPriority Priority { get; set; }
        public bool IsImportant { get; set; }
        public bool IsCompleted { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? CompletedAt { get; set; }
        public DateTime DueDate { get; set; }
        public bool HasDeadline { get; set; }
        public bool HasTime { get; set; }
        public DateTime? DeadlineSetAt { get; set; }
        public DateTime? PlannedStart { get; set; }
        public bool HasStartTime { get; set; }
        // Null means untracked. Keep the last unfinished value for undo.
        public int? Progress { get; set; }
        public int? CompletionPercent { get { return IsCompleted && Progress.HasValue ? 100 : Progress; } }
        public string RecurringRuleId { get; set; }
        public DateTime? OccurrenceDate { get; set; }
        public string RepeatLabel { get; set; }
        public bool ReminderEnabled { get; set; }
        public int ReminderMinutesBefore { get; set; }
        public string ReminderPlanId { get; set; }
        public DateTime? ReminderSetAt { get; set; }
        public DateTime? ReminderHandledAt { get; set; }
    }

    public sealed class WidgetSettings
    {
        public WidgetSettings()
        {
            Width = 430;
            Height = 475;
            AutoExpand = true;
            AlwaysOnTop = false;
            FloatingAutoExpand = false;
            EdgeAutoHide = false;
            Appearance = AppearanceSettings.CreateLight();
            SortMode = TaskSortMode.Deadline;
            QuadrantUrgentHours = QuadrantRules.DefaultUrgentHours;
        }

        public double? Left { get; set; }
        public double? Top { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }
        public bool Collapsed { get; set; }
        public bool CompletedCollapsed { get; set; }
        public bool AutoExpand { get; set; }
        public bool AlwaysOnTop { get; set; }
        public bool FloatingAutoExpand { get; set; }
        public bool EffectiveAutoExpand { get { return AlwaysOnTop ? FloatingAutoExpand : AutoExpand; } }
        public bool EdgeAutoHide { get; set; }
        public AppearanceSettings Appearance { get; set; }
        public TaskSortMode SortMode { get; set; }
        public int QuadrantUrgentHours { get; set; }
        public ProgressDisplay ProgressMode { get; set; }
        public bool QuadrantOverview { get; set; }
    }

    public sealed class TodoState
    {
        public const int CurrentVersion = 8;

        public TodoState()
        {
            Version = CurrentVersion;
            Items = new List<TodoItem>();
            RecurringRules = new List<RecurringTaskRule>();
            Settings = new WidgetSettings();
        }

        public int Version { get; set; }
        public List<TodoItem> Items { get; set; }
        public List<RecurringTaskRule> RecurringRules { get; set; }
        public WidgetSettings Settings { get; set; }
    }

    public static class TodoRules
    {
        public const int MaxNotesLength = 5000;

        public static string PriorityLabel(TaskPriority priority)
        {
            return priority == TaskPriority.High ? "高" : priority == TaskPriority.Low ? "低" : "中";
        }

        /// <summary>Elapsed scheduling time, independent of the final-24-hour attention curve.</summary>
        public static double TimeProgress(TodoItem item, DateTime now)
        {
            if (item == null || item.IsCompleted || !item.HasDeadline) return 0;
            DateTime deadline = Deadline(item);
            DateTime current = LocalTime(now);
            if (current >= deadline) return 1;
            DateTime started = LocalTime(item.PlannedStart ?? item.DeadlineSetAt ?? item.CreatedAt);
            if (current <= started || deadline <= started) return 0;
            return Math.Max(0, Math.Min(1, (current - started).TotalSeconds / (deadline - started).TotalSeconds));
        }

        public static DateTime Deadline(TodoItem item)
        {
            if (item == null) throw new ArgumentNullException("item");
            // An internal ordering value only; an unscheduled task never stores a fake date.
            if (!item.HasDeadline) return DateTime.MaxValue;
            DateTime due = LocalTime(item.DueDate);
            if (item.HasTime) return due;
            // A date without a time stays valid throughout that calendar day.
            return due.Date == DateTime.MaxValue.Date ? DateTime.MaxValue : due.Date.AddDays(1);
        }

        public static bool BeforeStart(TodoItem item, DateTime now)
        {
            return !item.IsCompleted && item.PlannedStart.HasValue && LocalTime(now) < LocalTime(item.PlannedStart.Value);
        }

        internal static void ValidateStart(DateTime? start, bool timed, bool hasDeadline, DateTime due, bool hasTime)
        {
            if (!start.HasValue) {
                if (timed) throw new ArgumentException("请先设置开始日期。");
                return;
            }
            DateTime value = LocalTime(start.Value);
            if (value == DateTime.MinValue || (!timed && value.TimeOfDay != TimeSpan.Zero))
                throw new ArgumentException("请设置有效的开始日期和时刻。");
            if (hasDeadline && (hasTime ? value > LocalTime(due) : value.Date > LocalTime(due).Date))
                throw new ArgumentException("计划开始时间不能晚于截止时间。");
        }

        public static bool IsOverdue(TodoItem item, DateTime now)
        {
            return item != null && item.HasDeadline && !item.IsCompleted && LocalTime(now) >= Deadline(item);
        }

        public static bool IsUrgent(TodoItem item, DateTime now)
        {
            if (item == null || item.IsCompleted || !item.HasDeadline) return false;
            TimeSpan remaining = Deadline(item) - LocalTime(now);
            return remaining > TimeSpan.Zero && remaining <= TimeSpan.FromHours(6);
        }

        public static double Urgency(TodoItem item, DateTime now)
        {
            if (item == null || item.IsCompleted || !item.HasDeadline || BeforeStart(item, now)) return 0;
            DateTime deadline = Deadline(item);
            double remaining = (deadline - LocalTime(now)).TotalSeconds;
            if (remaining <= 0) return 1;

            // The original scheduling interval is fixed until the deadline is
            // actually changed. Opening the app or editing text cannot restart it.
            DateTime scheduled = LocalTime(item.PlannedStart ?? item.DeadlineSetAt ?? item.CreatedAt);
            double window = Math.Min(TimeSpan.FromHours(24).TotalSeconds, (deadline - scheduled).TotalSeconds);
            if (window <= 0 || Double.IsNaN(window) || Double.IsInfinity(window)) return 0;
            double progress = Math.Max(0, Math.Min(1, 1 - remaining / window));
            return progress * progress;
        }

        public static double Expansion(TodoState state, DateTime now)
        {
            // Only the three strongest contributions influence the single panel.
            // This result is independent of settings and never changes manual bounds.
            double[] top = Items(state).Select(item => Urgency(item, now))
                .OrderByDescending(contribution => contribution).Take(3).ToArray();
            double value = top.Length > 0 ? top[0] : 0;
            if (top.Length > 1) value += 0.15 * top[1];
            if (top.Length > 2) value += 0.05 * top[2];
            return Math.Min(1, value);
        }

        public static int OverdueCount(TodoState state, DateTime now)
        {
            return Items(state).Count(item => IsOverdue(item, now));
        }

        public static int UrgentCount(TodoState state, DateTime now)
        {
            return Items(state).Count(item => IsUrgent(item, now));
        }

        public static string FormatDue(TodoItem item, DateTime now)
        {
            return FormatDue(item, now, false);
        }

        internal static string FormatDue(TodoItem item, DateTime now, bool includeWeekday)
        {
            if (item == null) throw new ArgumentNullException("item");
            if (!item.HasDeadline) return "未设截止";
            DateTime due = LocalTime(item.DueDate);
            DateTime today = LocalTime(now).Date;
            double days = (due.Date - today).TotalDays;
            string date;
            if (days == 0) date = "今天";
            else if (days == 1) date = "明天";
            else if (days == -1) date = "昨天";
            else date = due.ToString(due.Year == today.Year ? "M月d日" : "yyyy年M月d日", CultureInfo.InvariantCulture);
            if (includeWeekday) date += "（周" + "日一二三四五六"[(int)due.DayOfWeek] + "）";
            return item.HasTime ? date + (includeWeekday ? "" : " ") + due.ToString("HH:mm", CultureInfo.InvariantCulture) : date;
        }

        public static string FormatAttention(TodoItem item, DateTime now)
        {
            return FormatDue(item, now) + AttentionSuffix(item, now);
        }

        internal static string AttentionSuffix(TodoItem item, DateTime now)
        {
            if (item.IsCompleted || !item.HasDeadline) return "";
            DateTime localNow = LocalTime(now);
            DateTime deadline = Deadline(item);
            if (IsOverdue(item, localNow))
                return " · " + OverdueLabel(now.ToUniversalTime() - (item.HasTime ? item.DueDate : deadline).ToUniversalTime());
            if (IsUrgent(item, localNow))
                return " · 剩余" + RemainingLabel(deadline - localNow);
            return "";
        }

        public static IEnumerable<TodoItem> Pending(TodoState state)
        {
            IEnumerable<TodoItem> pending = Items(state).Where(item => !item.IsCompleted);
            IOrderedEnumerable<TodoItem> ordered = state != null && state.Settings != null && state.Settings.SortMode == TaskSortMode.Priority
                ? pending.OrderBy(item => Enum.IsDefined(typeof(TaskPriority), item.Priority) ? (int)item.Priority : (int)TaskPriority.Normal)
                    .ThenBy(item => item.HasDeadline ? 0 : 1)
                    .ThenBy(item => Deadline(item))
                : pending.OrderBy(item => item.HasDeadline ? 0 : 1).ThenBy(item => Deadline(item));
            return ordered
                .ThenBy(item => item.CreatedAt)
                .ThenBy(item => item.Id, StringComparer.Ordinal);
        }

        public static IEnumerable<TodoItem> Completed(TodoState state)
        {
            return Items(state).Where(item => item.IsCompleted)
                .OrderByDescending(item => item.CompletedAt ?? item.CreatedAt)
                .ThenByDescending(item => item.CreatedAt)
                .ThenBy(item => item.Id, StringComparer.Ordinal);
        }

        private static IEnumerable<TodoItem> Items(TodoState state)
        {
            return state == null || state.Items == null
                ? Enumerable.Empty<TodoItem>()
                : state.Items.Where(item => item != null);
        }

        private static DateTime LocalTime(DateTime value)
        {
            return value.Kind == DateTimeKind.Utc ? value.ToLocalTime() : value;
        }

        internal static string RemainingLabel(TimeSpan remaining)
        {
            if (remaining.TotalMinutes < 1) return "不足1分钟";
            // Round future durations upward so that a pending task never says zero.
            return Duration((long)Math.Ceiling(remaining.TotalMinutes));
        }

        internal static string OverdueLabel(TimeSpan elapsed)
        {
            if (elapsed <= TimeSpan.Zero) return "已到截止时间";
            long minutes = elapsed.Ticks / TimeSpan.TicksPerMinute;
            return "已逾期" + (minutes == 0 ? "不足1分钟" : Duration(minutes));
        }

        private static string Duration(long minutes)
        {
            long days = minutes / 1440, hours = (minutes % 1440) / 60, rest = minutes % 60;
            return (days > 0 ? days.ToString(CultureInfo.InvariantCulture) + "天" : "")
                + (hours > 0 ? hours.ToString(CultureInfo.InvariantCulture) + "小时" : "")
                + (rest > 0 ? rest.ToString(CultureInfo.InvariantCulture) + "分钟" : "");
        }
    }
}
