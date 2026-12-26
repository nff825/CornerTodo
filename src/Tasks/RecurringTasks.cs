using System;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;

namespace CornerTodo
{
    public enum RecurrenceFrequency { Daily = 1, Weekly = 2, Monthly = 3, SelectedDates = 4 }
    public enum WorkdayMode { None, Every, FromStart, FromEnd }

    public sealed class RecurrenceOptions
    {
        public RecurrenceOptions()
        {
            Frequency = RecurrenceFrequency.Daily; IntervalDays = 1; WeekDays = 2; DayOfMonth = 1;
            StartDate = DateTime.Today; SelectedDates = new List<DateTime>();
        }
        public RecurrenceFrequency Frequency { get; set; }
        public int IntervalDays { get; set; }
        public List<DateTime> SelectedDates { get; set; }
        // Sunday is bit 0, Monday bit 1, ... Saturday bit 6.
        public int WeekDays { get; set; }
        public int DayOfMonth { get; set; }
        public bool UseLastDay { get; set; }
        public WorkdayMode Workdays { get; set; }
        public bool WeekdaysOnly { get; set; }
        public DateTime StartDate { get; set; }
    }

    public sealed class RecurringTaskRule
    {
        public RecurringTaskRule() { Notes = ""; FileLinks = new List<string>(); Priority = TaskPriority.Normal; Recurrence = new RecurrenceOptions(); PreparedOccurrences = new List<DateTime>(); }
        public string Id { get; set; }
        public string Text { get; set; }
        public string Notes { get; set; }
        public List<string> FileLinks { get; set; }
        public TaskPriority Priority { get; set; }
        public bool IsImportant { get; set; }
        public bool HasDeadline { get; set; }
        public bool HasTime { get; set; }
        public int DeadlineOffsetDays { get; set; }
        public long DeadlineTimeTicks { get; set; }
        public bool TrackProgress { get; set; }
        public bool HasPlannedStart { get; set; }
        public bool HasStartTime { get; set; }
        public long StartTimeTicks { get; set; }
        public RecurrenceOptions Recurrence { get; set; }
        public bool IsPaused { get; set; }
        public bool IsStopped { get; set; }
        public DateTime? ProcessedThrough { get; set; }
        public bool ReminderEnabled { get; set; }
        public int ReminderMinutesBefore { get; set; }
        public DateTime? ReminderSetAt { get; set; }
        // Tombstones for occurrences materialized before the calendar cursor reaches them.
        // A deletion must not make the calendar generator recreate that period.
        public List<DateTime> PreparedOccurrences { get; set; }
    }

    public sealed class RecurrenceSummary
    {
        public long MissedCount { get; set; }
        public int DueTodayCount { get; set; }
        public long TotalCount { get { return MissedCount + DueTodayCount; } }
    }

    /// <summary>Pure local-calendar recurrence calculations. No clock, storage or mutable cursors.</summary>
    public static class RecurringTasks
    {
        public const int MaximumBatchSize = 366;
        public const int MaximumRuleCount = 1000;
        internal const int MaximumPreparedOccurrences = 20000;

        public static RecurrenceOptions Copy(RecurrenceOptions source)
        {
            if (source == null) return null;
            return new RecurrenceOptions { Frequency = source.Frequency, WeekDays = source.WeekDays,
                Workdays = source.Workdays, WeekdaysOnly = source.WeekdaysOnly,
                IntervalDays = source.IntervalDays, SelectedDates = source.SelectedDates == null ? null : new List<DateTime>(source.SelectedDates),
                DayOfMonth = source.DayOfMonth, UseLastDay = source.UseLastDay, StartDate = source.StartDate };
        }

        public static RecurringTaskRule Copy(RecurringTaskRule source)
        {
            if (source == null) throw new ArgumentNullException("source");
            return new RecurringTaskRule { Id = source.Id, Text = source.Text, Notes = source.Notes,
                FileLinks = FileLinkRules.Copy(source.FileLinks),
                Priority = source.Priority, IsImportant = source.IsImportant, HasDeadline = source.HasDeadline, HasTime = source.HasTime,
                DeadlineOffsetDays = source.DeadlineOffsetDays, DeadlineTimeTicks = source.DeadlineTimeTicks,
                TrackProgress = source.TrackProgress, HasPlannedStart = source.HasPlannedStart,
                HasStartTime = source.HasStartTime, StartTimeTicks = source.StartTimeTicks,
                Recurrence = Copy(source.Recurrence), IsPaused = source.IsPaused, IsStopped = source.IsStopped,
                ProcessedThrough = source.ProcessedThrough, ReminderEnabled = source.ReminderEnabled,
                ReminderMinutesBefore = source.ReminderMinutesBefore, ReminderSetAt = source.ReminderSetAt,
                PreparedOccurrences = source.PreparedOccurrences == null ? null : new List<DateTime>(source.PreparedOccurrences) };
        }

        public static void Validate(RecurrenceOptions options)
        {
            if (options == null || !Enum.IsDefined(typeof(RecurrenceFrequency), options.Frequency))
                throw new ArgumentException("请选择有效的重复方式。");
            if (options.StartDate == DateTime.MinValue || options.StartDate.TimeOfDay != TimeSpan.Zero || options.StartDate.Kind == DateTimeKind.Utc)
                throw new ArgumentException("请选择有效的本地开始日期。");
            if (options.WeekDays < 0 || options.WeekDays > 127 || (options.Frequency == RecurrenceFrequency.Weekly && options.WeekDays == 0))
                throw new ArgumentException("每周重复至少选择一个星期。");
            if (options.DayOfMonth < 1 || options.DayOfMonth > 31) throw new ArgumentException("每月日期须为1至31日。");
            if (options.IntervalDays < 1) throw new ArgumentException("重复间隔须为正整数天。");
            if (!Enum.IsDefined(typeof(WorkdayMode), options.Workdays) ||
                (options.Workdays == WorkdayMode.Every && (options.Frequency != RecurrenceFrequency.Daily || options.IntervalDays != 1)) ||
                ((options.Workdays == WorkdayMode.FromStart || options.Workdays == WorkdayMode.FromEnd) &&
                    (options.Frequency != RecurrenceFrequency.Monthly || options.UseLastDay || options.DayOfMonth > 23)))
                throw new ArgumentException("工作日规则与重复方式不符。");
            if (options.Frequency == RecurrenceFrequency.SelectedDates) {
                if (options.SelectedDates == null || options.SelectedDates.Count == 0)
                    throw new ArgumentException("请至少选择一个重复日期。");
                if (options.StartDate != options.SelectedDates[0]) throw new ArgumentException("首个选定日期须与开始日期一致。");
                DateTime previous = DateTime.MinValue;
                foreach (DateTime date in options.SelectedDates) {
                    if (date <= previous || date.TimeOfDay != TimeSpan.Zero || date.Kind == DateTimeKind.Utc)
                        throw new ArgumentException("指定日期须为按先后排列且不重复的本地日期。");
                    previous = date;
                }
            } else if (options.SelectedDates == null || options.SelectedDates.Count != 0) {
                throw new ArgumentException("仅指定日期规则可保存日期列表。");
            }
        }

        public static void Validate(RecurringTaskRule rule)
        {
            if (rule == null || String.IsNullOrWhiteSpace(rule.Id) || String.IsNullOrWhiteSpace(rule.Text))
                throw new ArgumentException("重复规则缺少标识或事项。");
            Validate(rule.Recurrence);
            if ((!rule.HasPlannedStart && rule.HasStartTime) || (!rule.HasStartTime && rule.StartTimeTicks != 0) ||
                rule.StartTimeTicks < 0 || rule.StartTimeTicks >= TimeSpan.TicksPerDay ||
                (rule.HasPlannedStart && rule.HasTime && rule.DeadlineOffsetDays == 0 && rule.StartTimeTicks > rule.DeadlineTimeTicks))
                throw new ArgumentException("每期开始时刻无效或晚于截止时刻。");
            FileLinkRules.Normalize(rule.FileLinks);
            if (!Enum.IsDefined(typeof(TaskPriority), rule.Priority)) throw new ArgumentException("重复规则优先级无效。");
            if (rule.DeadlineOffsetDays < 0 || rule.DeadlineOffsetDays > 3652058 || rule.DeadlineTimeTicks < 0 || rule.DeadlineTimeTicks >= TimeSpan.TicksPerDay)
                throw new ArgumentException("重复事项截止间隔无效。");
            if (!rule.HasDeadline && (rule.HasTime || rule.DeadlineOffsetDays != 0 || rule.DeadlineTimeTicks != 0))
                throw new ArgumentException("无截止日期规则不能保存截止间隔或具体时刻。");
            if (!rule.HasTime && rule.DeadlineTimeTicks != 0) throw new ArgumentException("未设置具体时刻的规则不能保存时间。");
            if (rule.HasDeadline && rule.Recurrence.StartDate.Date > LatestDate(rule)) throw new ArgumentException("开始日期和截止间隔超出日期范围。");
            if (rule.HasDeadline && rule.Recurrence.Frequency == RecurrenceFrequency.SelectedDates &&
                rule.Recurrence.SelectedDates[rule.Recurrence.SelectedDates.Count - 1] > LatestDate(rule))
                throw new ArgumentException("末个选定日期的截止时间超出日期范围。");
            if (rule.ProcessedThrough.HasValue && (rule.ProcessedThrough.Value.TimeOfDay != TimeSpan.Zero || rule.ProcessedThrough.Value.Kind == DateTimeKind.Utc))
                throw new ArgumentException("重复规则处理进度必须为本地日期。");
            ReminderRules.ValidateRule(rule);
            if (rule.PreparedOccurrences == null || rule.PreparedOccurrences.Count > MaximumPreparedOccurrences || rule.PreparedOccurrences.Distinct().Count() != rule.PreparedOccurrences.Count)
                throw new ArgumentException("提前生成的周期记录无效或过多。");
            foreach (DateTime prepared in rule.PreparedOccurrences)
                if (prepared == DateTime.MinValue || prepared.Kind == DateTimeKind.Utc || prepared.TimeOfDay != TimeSpan.Zero ||
                    (rule.ProcessedThrough.HasValue && prepared <= rule.ProcessedThrough.Value))
                    throw new ArgumentException("提前生成的周期记录必须为尚未被日历进度覆盖的本地日期。");
        }

        public static string Label(RecurrenceOptions options)
        {
            if (options == null) return "";
            if (options.Workdays == WorkdayMode.Every) return options.WeekdaysOnly ? "周一至周五" : "每个工作日";
            if (options.Workdays == WorkdayMode.FromStart || options.Workdays == WorkdayMode.FromEnd) {
                bool reverse = options.Workdays == WorkdayMode.FromEnd;
                string ordinal = options.DayOfMonth == 1 ? (reverse ? "最后一个" : "第一个") :
                    (reverse ? "倒数第" : "第") + options.DayOfMonth + "个";
                return "每月" + ordinal + "工作日" + (options.WeekdaysOnly ? "（双休）" : "");
            }
            if (options.Frequency == RecurrenceFrequency.Daily)
                return options.IntervalDays == 1 ? "每日" : "每 " + options.IntervalDays.ToString(CultureInfo.InvariantCulture) + " 天";
            if (options.Frequency == RecurrenceFrequency.SelectedDates)
                return "指定日期（" + options.SelectedDates.Count.ToString(CultureInfo.InvariantCulture) + " 天）";
            if (options.Frequency == RecurrenceFrequency.Monthly)
                return options.UseLastDay ? "每月最后一天" : "每月" + options.DayOfMonth.ToString(CultureInfo.InvariantCulture) + "日";
            string[] names = { "日", "一", "二", "三", "四", "五", "六" };
            string label = "";
            for (int index = 1; index <= 7; index++) {
                int day = index % 7;
                if ((options.WeekDays & (1 << day)) != 0) label += (label.Length == 0 ? "每周" : "、周") + names[day];
            }
            return label;
        }

        public static DateTime LocalDate(DateTime value)
        {
            if (value.Kind == DateTimeKind.Utc) value = value.ToLocalTime();
            return DateTime.SpecifyKind(value.Date, DateTimeKind.Unspecified);
        }

        public static DateTime OccurrenceDeadline(RecurringTaskRule rule, DateTime occurrence)
        {
            return rule.HasDeadline ? occurrence.Date.AddDays(rule.DeadlineOffsetDays).AddTicks(rule.DeadlineTimeTicks) : DateTime.MinValue;
        }

        // Share the same future-only boundary and reserved occurrences in the
        // editor preview and the persisted rule. Never mutate the original rule.
        internal static void ApplyFutureEditHistory(RecurringTaskRule target, RecurringTaskRule original, DateTime today)
        {
            DateTime through = original != null && original.ProcessedThrough > today ? original.ProcessedThrough.Value : today;
            target.ProcessedThrough = through;
            if (original != null) target.PreparedOccurrences = original.PreparedOccurrences.Where(date => date > through).ToList();
        }

        public static DateTime? NextOccurrence(RecurringTaskRule rule, DateTime now)
        {
            if (rule == null || rule.IsPaused || rule.IsStopped) return null;
            DateTime from = LocalDate(now);
            if (rule.ProcessedThrough.HasValue) {
                if (rule.ProcessedThrough.Value.Date == DateTime.MaxValue.Date) return null;
                DateTime afterCursor = rule.ProcessedThrough.Value.Date.AddDays(1);
                if (afterCursor > from) from = afterCursor;
            }
            DateTime? next = NextOnOrAfter(rule, from);
            if (rule.PreparedOccurrences.Count == 0) return next;
            var prepared = new HashSet<DateTime>(rule.PreparedOccurrences);
            while (next.HasValue && prepared.Contains(next.Value)) {
                if (next.Value == DateTime.MaxValue.Date) return null;
                next = NextOnOrAfter(rule, next.Value.AddDays(1));
            }
            return next;
        }

        internal static DateTime? PendingStart(RecurringTaskRule rule)
        {
            if (rule.ProcessedThrough.HasValue && rule.ProcessedThrough.Value.Date == DateTime.MaxValue.Date) return null;
            return rule.ProcessedThrough.HasValue ? (DateTime?)rule.ProcessedThrough.Value.Date.AddDays(1) : rule.Recurrence.StartDate.Date;
        }

        internal static DateTime LatestDate(RecurringTaskRule rule)
        {
            return rule.HasDeadline ? DateTime.MaxValue.Date.AddDays(-rule.DeadlineOffsetDays) : DateTime.MaxValue.Date;
        }

        internal static DateTime? NextOnOrAfter(RecurringTaskRule rule, DateTime from)
        {
            RecurrenceOptions options = rule.Recurrence;
            from = LocalDate(from);
            if (from < options.StartDate.Date) from = options.StartDate.Date;
            DateTime last = LatestDate(rule);
            if (from > last) return null;
            if (options.Workdays == WorkdayMode.Every) {
                while (!ChineseHolidayCalendar.IsWorkday(from, options.WeekdaysOnly)) {
                    if (from >= last) return null;
                    from = from.AddDays(1);
                }
                return from;
            }
            if (options.Workdays != WorkdayMode.None) {
                DateTime month = new DateTime(from.Year, from.Month, 1);
                while (month <= last) {
                    DateTime? day = MonthlyWorkday(options, month);
                    if (day >= from && day <= last) return day;
                    if (month.Year == 9999 && month.Month == 12) break;
                    month = month.AddMonths(1);
                }
                return null;
            }
            if (options.Frequency == RecurrenceFrequency.Daily) {
                int remainder = (from - options.StartDate.Date).Days % options.IntervalDays;
                int advance = remainder == 0 ? 0 : options.IntervalDays - remainder;
                return advance <= (last - from).Days ? (DateTime?)from.AddDays(advance) : null;
            }
            if (options.Frequency == RecurrenceFrequency.SelectedDates) {
                int index = options.SelectedDates.BinarySearch(from);
                if (index < 0) index = ~index;
                return index < options.SelectedDates.Count && options.SelectedDates[index] <= last ? (DateTime?)options.SelectedDates[index] : null;
            }
            if (options.Frequency == RecurrenceFrequency.Weekly) {
                for (int count = 0; count < 7 && from <= last; count++) {
                    if ((options.WeekDays & (1 << (int)from.DayOfWeek)) != 0) return from;
                    if (from.Date == DateTime.MaxValue.Date) return null;
                    from = from.AddDays(1);
                }
                return null;
            }
            DateTime candidate = MonthDate(options, from.Year, from.Month);
            if (candidate < from) {
                if (from.Year == 9999 && from.Month == 12) return null;
                DateTime next = new DateTime(from.Year, from.Month, 1).AddMonths(1);
                candidate = MonthDate(options, next.Year, next.Month);
            }
            return candidate <= last ? (DateTime?)candidate : null;
        }

        internal static long Count(RecurringTaskRule rule, DateTime from, DateTime to)
        {
            from = LocalDate(from); to = LocalDate(to);
            if (from < rule.Recurrence.StartDate.Date) from = rule.Recurrence.StartDate.Date;
            if (to > LatestDate(rule)) to = LatestDate(rule);
            if (from > to) return 0;
            RecurrenceOptions options = rule.Recurrence;
            long days = (long)(to - from).TotalDays + 1;
            if (options.Workdays == WorkdayMode.Every)
                return ChineseHolidayCalendar.CountWorkdays(from, to, options.WeekdaysOnly);
            if (options.Workdays != WorkdayMode.None) {
                long count = 0;
                DateTime month = new DateTime(from.Year, from.Month, 1);
                while (month <= to) {
                    DateTime? occurrence = MonthlyWorkday(options, month);
                    if (occurrence >= from && occurrence <= to) count++;
                    if (month.Year == to.Year && month.Month == to.Month) break;
                    month = month.AddMonths(1);
                }
                return count;
            }
            if (options.Frequency == RecurrenceFrequency.Daily) {
                DateTime? first = NextOnOrAfter(rule, from);
                return first.HasValue && first.Value <= to ? (to - first.Value).Days / options.IntervalDays + 1 : 0;
            }
            if (options.Frequency == RecurrenceFrequency.SelectedDates) {
                int first = options.SelectedDates.BinarySearch(from);
                int last = options.SelectedDates.BinarySearch(to);
                return (last < 0 ? ~last : last + 1) - (first < 0 ? ~first : first);
            }
            if (options.Frequency == RecurrenceFrequency.Weekly) {
                int selected = 0;
                for (int bit = 0; bit < 7; bit++) if ((options.WeekDays & (1 << bit)) != 0) selected++;
                long result = days / 7 * selected;
                for (int offset = 0; offset < days % 7; offset++)
                    if ((options.WeekDays & (1 << (int)from.AddDays(offset).DayOfWeek)) != 0) result++;
                return result;
            }
            long months = (to.Year - from.Year) * 12L + to.Month - from.Month + 1;
            if (MonthDate(options, from.Year, from.Month) < from) months--;
            if (MonthDate(options, to.Year, to.Month) > to) months--;
            return Math.Max(0, months);
        }

        private static DateTime? MonthlyWorkday(RecurrenceOptions options, DateTime month)
        {
            int days = DateTime.DaysInMonth(month.Year, month.Month);
            int remaining = options.DayOfMonth;
            for (int i = 0; i < days; i++) {
                DateTime day = month.AddDays(options.Workdays == WorkdayMode.FromEnd ? days - 1 - i : i);
                if (ChineseHolidayCalendar.IsWorkday(day, options.WeekdaysOnly) && --remaining == 0) return day;
            }
            return null;
        }

        private static DateTime MonthDate(RecurrenceOptions options, int year, int month)
        {
            int last = DateTime.DaysInMonth(year, month);
            return new DateTime(year, month, options.UseLastDay ? last : Math.Min(last, options.DayOfMonth));
        }
    }
}
