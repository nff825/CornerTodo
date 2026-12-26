using System;
using System.Linq;

namespace CornerTodo
{
    /// <summary>Explicit value copies, independent of JSON and its compatibility defaults.</summary>
    internal static class TodoStateCopy
    {
        public static TodoState Copy(TodoState state)
        {
            if (state == null) throw new ArgumentNullException("state");
            if (state.Items == null || state.Settings == null || state.RecurringRules == null) throw new ArgumentException("待办列表、重复规则或窗口设置缺失。", "state");
            WidgetSettings settings = state.Settings;
            return new TodoState {
                Version = state.Version,
                Items = state.Items.Select(Copy).ToList(),
                RecurringRules = state.RecurringRules.Select(RecurringTasks.Copy).ToList(),
                Settings = new WidgetSettings {
                    Left = settings.Left, Top = settings.Top, Width = settings.Width, Height = settings.Height,
                    Collapsed = settings.Collapsed, CompletedCollapsed = settings.CompletedCollapsed,
                    AutoExpand = settings.AutoExpand, EdgeAutoHide = settings.EdgeAutoHide,
                    AlwaysOnTop = settings.AlwaysOnTop, FloatingAutoExpand = settings.FloatingAutoExpand,
                    Appearance = AppearanceSettings.Normalize(settings.Appearance), SortMode = settings.SortMode,
                    QuadrantUrgentHours = settings.QuadrantUrgentHours,
                    ProgressMode = settings.ProgressMode, QuadrantOverview = settings.QuadrantOverview
                }
            };
        }

        public static TodoItem Copy(TodoItem item)
        {
            if (item == null) throw new ArgumentNullException("item");
            return new TodoItem {
                Id = item.Id, Text = item.Text, Notes = item.Notes, Priority = item.Priority, IsImportant = item.IsImportant,
                FileLinks = FileLinkRules.Copy(item.FileLinks),
                IsCompleted = item.IsCompleted,
                PlannedStart = item.PlannedStart, HasStartTime = item.HasStartTime, Progress = item.Progress,
                CreatedAt = item.CreatedAt, CompletedAt = item.CompletedAt,
                DueDate = item.DueDate, HasDeadline = item.HasDeadline, HasTime = item.HasTime, DeadlineSetAt = item.DeadlineSetAt,
                RecurringRuleId = item.RecurringRuleId, OccurrenceDate = item.OccurrenceDate, RepeatLabel = item.RepeatLabel,
                ReminderEnabled = item.ReminderEnabled, ReminderMinutesBefore = item.ReminderMinutesBefore,
                ReminderPlanId = item.ReminderPlanId, ReminderSetAt = item.ReminderSetAt, ReminderHandledAt = item.ReminderHandledAt
            };
        }
    }
}
