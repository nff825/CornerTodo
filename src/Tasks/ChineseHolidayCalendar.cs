using System;
using System.Collections.Generic;

namespace CornerTodo
{
    internal sealed class HolidayAnnotation
    {
        internal HolidayAnnotation(string description, bool workday)
        {
            Description = description;
            IsWorkday = workday;
        }

        internal string Description { get; private set; }
        internal bool IsWorkday { get; private set; }
        internal string Mark { get { return IsWorkday ? "班" : "休"; } }
    }

    /// <summary>Published mainland China days off and makeup workdays, indexed by local calendar date.</summary>
    internal static class ChineseHolidayCalendar
    {
        private static readonly Dictionary<DateTime, HolidayAnnotation> Dates = BuildDates();

        internal static bool IsWorkday(DateTime date, bool weekdaysOnly)
        {
            HolidayAnnotation annotation;
            if (!weekdaysOnly && Dates.TryGetValue(date.Date, out annotation)) return annotation.IsWorkday;
            return date.DayOfWeek != DayOfWeek.Saturday && date.DayOfWeek != DayOfWeek.Sunday;
        }

        internal static long CountWorkdays(DateTime from, DateTime to, bool weekdaysOnly)
        {
            int days = (to - from).Days + 1;
            int count = (days / 7) * 5;
            for (int i = 0; i < days % 7; i++) if (IsWorkday(from.AddDays(i), true)) count++;
            if (!weekdaysOnly)
                foreach (var entry in Dates)
                    if (entry.Key >= from && entry.Key <= to && entry.Value.IsWorkday != IsWorkday(entry.Key, true))
                        count += entry.Value.IsWorkday ? 1 : -1;
            return count;
        }

        internal static HolidayAnnotation On(DateTime date)
        {
            HolidayAnnotation entry;
            return Dates.TryGetValue(RecurringTasks.LocalDate(date), out entry) ? entry : null;
        }

        private static Dictionary<DateTime, HolidayAnnotation> BuildDates()
        {
            // 国办发明电〔2026〕10号. Ordinary weekends are deliberately absent.
            var dates = new Dictionary<DateTime, HolidayAnnotation>();
            AddDays(dates, new DateTime(2027, 1, 1), 3, "元旦假期");
            AddDays(dates, new DateTime(2027, 2, 5), 1, "除夕 · 春节假期");
            AddDays(dates, new DateTime(2027, 2, 6), 8, "春节假期");
            AddDays(dates, new DateTime(2027, 4, 3), 3, "清明节假期");
            AddDays(dates, new DateTime(2027, 5, 1), 5, "劳动节假期");
            AddDays(dates, new DateTime(2027, 6, 9), 1, "端午节假期");
            AddDays(dates, new DateTime(2027, 9, 15), 1, "中秋节假期");
            AddDays(dates, new DateTime(2027, 10, 1), 7, "国庆节假期");
            AddDays(dates, new DateTime(2027, 1, 31), 1, "春节调休上班", true);
            AddDays(dates, new DateTime(2027, 2, 14), 1, "春节调休上班", true);
            AddDays(dates, new DateTime(2027, 5, 8), 1, "劳动节调休上班", true);
            AddDays(dates, new DateTime(2027, 9, 26), 1, "国庆节调休上班", true);
            AddDays(dates, new DateTime(2027, 10, 9), 1, "国庆节调休上班", true);
            return dates;
        }

        private static void AddDays(Dictionary<DateTime, HolidayAnnotation> dates, DateTime start,
            int count, string description, bool workday = false)
        {
            var entry = new HolidayAnnotation(description, workday);
            for (int i = 0; i < count; i++) dates.Add(start.AddDays(i), entry);
        }
    }
}
