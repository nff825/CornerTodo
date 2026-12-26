using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CornerTodo;

internal static class RecurrenceTests
{
    private static DateTime clock;
    private static readonly DateTime Epoch = new DateTime(2026, 11, 2, 10, 0, 0);
    private static int passed;
    private static string root;
    public static int Main()
    {
        root = Path.Combine(Path.GetTempPath(), "CornerTodo-RecurrenceTests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try {
            Run("Ordinary tasks default to no repeat and retain their existing lifecycle", Ordinary);
            Run("Weekly masks select multiple weekdays including Sunday without drifting", Weekly);
            Run("Monthly 31 and last-day schedules handle short months and leap years", Monthly);
            Run("Workdays, makeup weekends, ordinal months and calendar limits", WorkingDays);
            Run("Start and completion progress persist, reset per occurrence and restore on undo", PlanProgress);
            Run("Custom day intervals stay anchored across months, catch-up and restarts", DayIntervals);
            Run("Selected dates deduplicate, preserve history and end after the last date", SpecificDates);
            Run("Custom schedules deliver early reminders once across restart and edits", CustomReminders);
            Run("Large calendar ranges are counted arithmetically and extrema terminate", ExtremeRanges);
            Run("Future starts save only a rule and first launch generation is exact-once", FutureStart);
            Run("Each period is independent of previous completion and snapshot labels", IndependentPeriods);
            Run("Important rules, instance edits and future edits preserve reminders and existing history", ImportanceTemplates);
            Run("Deleted occurrences and clock rollback cannot regenerate a processed period", DeletedAndClockRollback);
            Run("No-deadline repeats stay out of attention and deadline repeats preserve offsets", DeadlineTemplates);
            Run("Missed periods require an explicit choice while unaffected rules can run", MissedDeferral);
            Run("Rule-level summaries isolate pending periods and never mutate or save state", RuleSummary);
            Run("Single-rule catch-up and skip preserve every other rule's pending history", RuleCatchUp);
            Run("Explicit catch-up is capped and remaining periods remain pending", BoundedCatchUp);
            Run("Explicit skip retains all existing history and never regenerates skipped periods", SkipMissed);
            Run("Pause and resume skip only paused periods and preserve current occurrences", PauseResume);
            Run("Unresolved history cannot be silently discarded by pause or future-only edit", ProtectMissedHistory);
            Run("Stopping a rule preserves history and cancels future generation", Stop);
            Run("Future-only editing preserves all occurrences and same-day uniqueness", EditFuture);
            Run("Editing only this occurrence leaves its template and scheduling intact", EditInstance);
            Run("An ordinary item can become the first occurrence without a duplicate", ConvertOrdinary);
            Run("Converted weekly task and reminder follow the first actual occurrence", ConvertWeekly);
            Run("Earlier dates added to a converted item generate exactly once, including legacy schedules", ConvertFutureDates);
            Run("Converting a past start leaves every other missed period pending", ConvertPastStart);
            Run("Future edits and pauses preserve a current period before the timer runs", UnprocessedCurrentPeriod);
            Run("All recurrence mutations are save-before-commit and retry exactly once", FailedTransactions);
            Run("Rule and pattern snapshots isolate every mutable reference", SnapshotIsolation);
            Run("Version-three persistence survives restart and deleted-period history", Persistence);
            Run("Legacy versions one through seven migrate without touching bytes", LegacyVersions);
            Run("Invalid rule metadata and duplicate periods are preserved and rejected", InvalidState);
            Run("Unknown future versions never fall back over the main data", FutureVersion);
            Run("Preview generation and recurrence edits never touch the writer", Preview);
            Console.WriteLine("PASS: " + passed + " recurrence behavior groups.");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine("FAIL: " + error); return 1; }
        finally {
            string full = Path.GetFullPath(root), prefix = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && Path.GetFileName(full).StartsWith("CornerTodo-RecurrenceTests-", StringComparison.Ordinal))
                try { Directory.Delete(full, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }
    private static void Run(string name, Action test) { clock = Epoch; test(); passed++; Console.WriteLine("  OK " + name); }
    private static void Assert(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    private static void Throws<T>(Action action) where T : Exception
    { try { action(); } catch (T) { return; } throw new InvalidOperationException("Expected " + typeof(T).Name); }
    private static RecurrenceOptions Options(RecurrenceFrequency type)
    { return new RecurrenceOptions { Frequency = type, StartDate = Epoch.Date, WeekDays = 34, DayOfMonth = 31 }; }
    private static TaskDraft Draft(RecurrenceOptions repeat)
    { return new TaskDraft { Text = "整理研究记录", Notes = "保留每期历史", HasDeadline = false, Recurrence = repeat }; }
    private static TodoSession Session(Writer writer)
    { return new TodoSession(writer, new TodoState(), false, delegate { return clock; }); }
    private static RecurringTaskRule Rule(RecurrenceOptions options)
    { return new RecurringTaskRule { Id = "rule", Text = "每期任务", Recurrence = options }; }
    private static RecurringTaskRule OnlyRule(TodoSession session) { return session.Snapshot().RecurringRules.Single(); }
    private static string Id(TodoSession session) { return OnlyRule(session).Id; }
    private static void Ordinary()
    {
        var s = Session(new Writer()); TaskDraft draft = Draft(null);
        TodoItem item = s.Add(draft); s.Edit(item.Id, draft); s.SetCompleted(item.Id, true);
        Assert(s.Snapshot().RecurringRules.Count == 0 && s.Snapshot().Items.Single().RecurringRuleId == null, "Default created a repeat.");
        Assert(s.GenerateCurrentRecurrences() == 0 && s.GetRecurrenceSummary().TotalCount == 0, "Ordinary tasks entered scheduler.");
    }
    private static void ImportanceTemplates()
    {
        var writer = new Writer();
        TodoSession session = Session(writer);
        TaskDraft template = Draft(Options(RecurrenceFrequency.Daily));
        template.HasDeadline = true; template.HasTime = true; template.DueDate = Epoch.Date.AddHours(18);
        template.IsImportant = true; template.Priority = TaskPriority.Low;
        template.ReminderEnabled = true; template.ReminderMinutesBefore = 15;
        TodoItem first = session.Add(template);
        string ruleId = Id(session);
        Assert(first.IsImportant && OnlyRule(session).IsImportant && first.Priority == TaskPriority.Low,
            "A repeated occurrence did not inherit independent importance.");
        TodoState exposed = session.Snapshot();
        exposed.Items[0].IsImportant = false; exposed.RecurringRules[0].IsImportant = false;
        RecurringTaskRule exposedRule = session.GetRecurringRule(ruleId); exposedRule.IsImportant = false;
        Assert(session.Snapshot().Items[0].IsImportant && OnlyRule(session).IsImportant, "Importance leaked through a recurrence snapshot.");
        clock = clock.AddHours(1);
        var instance = new TaskDraft { Text = first.Text, Notes = first.Notes, Priority = first.Priority,
            HasDeadline = first.HasDeadline, HasTime = first.HasTime, DueDate = first.DueDate,
            IsImportant = false, ReminderEnabled = first.ReminderEnabled, ReminderMinutesBefore = first.ReminderMinutesBefore };
        session.Edit(first.Id, instance);
        TodoItem edited = session.Snapshot().Items.Single();
        Assert(!edited.IsImportant && OnlyRule(session).IsImportant && edited.DeadlineSetAt == first.DeadlineSetAt &&
            edited.ReminderPlanId == first.ReminderPlanId && edited.ReminderSetAt == first.ReminderSetAt,
            "Editing instance importance changed the template, scheduling epoch or reminder plan.");

        DateTime? originalReminderSetAt = OnlyRule(session).ReminderSetAt;
        template.IsImportant = false;
        session.EditRecurringRule(ruleId, template);
        Assert(!OnlyRule(session).IsImportant && OnlyRule(session).ReminderSetAt == originalReminderSetAt &&
            session.Snapshot().Items.Single().ReminderPlanId == first.ReminderPlanId,
            "Importance-only future edit reset a reminder or modified an existing period.");
        clock = Epoch.AddDays(1);
        Assert(session.GenerateCurrentRecurrences() == 1 && !session.Snapshot().Items.Last().IsImportant,
            "The next occurrence ignored the saved future importance.");
        template.IsImportant = true;
        writer.Fail = true;
        Throws<IOException>(delegate { session.EditRecurringRule(ruleId, template); });
        Assert(!OnlyRule(session).IsImportant && session.Snapshot().Items.Count == 2 &&
            OnlyRule(session).ReminderSetAt == originalReminderSetAt, "Failed importance edit partially committed a repeated rule.");
        writer.Fail = false;
        session.EditRecurringRule(ruleId, template);
        Assert(OnlyRule(session).IsImportant && OnlyRule(session).ReminderSetAt == originalReminderSetAt,
            "Retry lost the importance change or reset the rule reminder.");
        clock = Epoch.AddDays(2);
        Assert(session.GenerateCurrentRecurrences() == 1 && session.Snapshot().Items.Last().IsImportant &&
            session.Snapshot().Items.Take(2).All(item => !item.IsImportant), "Future importance rewrote existing occurrence history.");
        var store = new TodoStore(Path.Combine(root, "important-periods"));
        store.Save(session.Snapshot());
        TodoState loaded = store.Load();
        Assert(loaded.Version == TodoState.CurrentVersion && loaded.RecurringRules.Single().IsImportant &&
            loaded.Items.Select(item => item.IsImportant).SequenceEqual(new[] { false, false, true }),
            "Repeated importance did not survive real persistence.");
    }

    private static void Weekly()
    {
        RecurrenceOptions o = Options(RecurrenceFrequency.Weekly); RecurringTaskRule r = Rule(o);
        Assert(RecurringTasks.Label(o) == "每周一、周五", "Wrong compact weekly label.");
        Assert(RecurringTasks.NextOccurrence(r, Epoch) == Epoch.Date, "Monday missing.");
        Assert(RecurringTasks.NextOccurrence(r, Epoch.AddDays(1)) == Epoch.Date.AddDays(4), "Friday missing.");
        Assert(RecurringTasks.Count(r, Epoch.Date, Epoch.Date.AddDays(6)) == 2, "Weekly count wrong.");
        o.WeekDays = 1; Assert(RecurringTasks.NextOccurrence(r, Epoch) == Epoch.Date.AddDays(6), "Sunday bit wrong.");
        o.WeekDays = 0; Throws<ArgumentException>(delegate { RecurringTasks.Validate(o); });
        o.WeekDays = 128; Throws<ArgumentException>(delegate { RecurringTasks.Validate(o); });
    }
    private static void Monthly()
    {
        RecurrenceOptions o = Options(RecurrenceFrequency.Monthly); o.StartDate = new DateTime(2027, 1, 31);
        RecurringTaskRule r = Rule(o);
        Assert(RecurringTasks.NextOccurrence(r, new DateTime(2027, 2, 1)) == new DateTime(2027, 2, 28), "February clamp wrong.");
        Assert(RecurringTasks.NextOccurrence(r, new DateTime(2027, 3, 1)) == new DateTime(2027, 3, 31), "31 anchor drifted.");
        Assert(RecurringTasks.NextOccurrence(r, new DateTime(2028, 2, 1)) == new DateTime(2028, 2, 29), "Leap day lost.");
        Assert(RecurringTasks.Count(r, new DateTime(2027, 2, 1), new DateTime(2027, 3, 30)) == 1, "Monthly boundary count wrong.");
        o.UseLastDay = true; o.DayOfMonth = 1;
        Assert(RecurringTasks.NextOccurrence(r, new DateTime(2027, 4, 1)) == new DateTime(2027, 4, 30), "Last day used numeric day.");
        Assert(RecurringTasks.Label(o) == "每月最后一天", "Last day label wrong.");
    }
    private static void DayIntervals()
    {
        clock = new DateTime(2028, 2, 27, 10, 0, 0);
        var options = Options(RecurrenceFrequency.Daily);
        options.StartDate = clock.Date; options.IntervalDays = 3;
        var rule = Rule(options);
        Assert(RecurringTasks.NextOccurrence(rule, new DateTime(2028, 2, 28)) == new DateTime(2028, 3, 1) &&
            RecurringTasks.Count(rule, new DateTime(2028, 2, 28), new DateTime(2028, 3, 7)) == 3,
            "Interval lost its original anchor at leap-month boundary.");
        var store = new TodoStore(Path.Combine(root, "interval"));
        var session = new TodoSession(store, store.Load(), false, delegate { return clock; });
        TodoItem first = session.Add(Draft(options));
        Assert(!first.HasDeadline && first.RepeatLabel == "每 3 天", "A custom interval needs no deadline.");
        var restarted = new TodoSession(store, store.Load(), false, delegate { return clock; });
        clock = new DateTime(2028, 3, 7, 10, 0, 0);
        Assert(restarted.GetRecurrenceSummary().MissedCount == 2 && restarted.GetRecurrenceSummary().DueTodayCount == 1,
            "Interval catch-up counted the intervening days.");
        Assert(restarted.ResolveMissedRecurrences(true) == 3 && restarted.GenerateCurrentRecurrences() == 0 &&
            restarted.Snapshot().Items.Last().OccurrenceDate == clock.Date, "Restart changed interval generation.");
        options.IntervalDays = Int32.MaxValue;
        Assert(!RecurringTasks.NextOccurrence(rule, options.StartDate.AddDays(1)).HasValue &&
            RecurringTasks.Count(rule, options.StartDate, DateTime.MaxValue.Date) == 1, "Long interval overflow.");
        foreach (int invalid in new[] { -1, 0 }) {
            options.IntervalDays = invalid;
            Throws<ArgumentException>(delegate { restarted.Add(Draft(options)); });
        }
    }

    private static void SpecificDates()
    {
        clock = new DateTime(2027, 1, 1, 10, 0, 0);
        DateTime first = clock.Date, second = first.AddDays(1), third = first.AddDays(6), last = new DateTime(2027, 2, 2);
        var options = Options(RecurrenceFrequency.SelectedDates);
        options.SelectedDates.AddRange(new[] { last, third, first, second, second });
        var store = new TodoStore(Path.Combine(root, "dates"));
        var session = new TodoSession(store, store.Load(), false, delegate { return clock; });
        Assert(session.Add(Draft(options)).OccurrenceDate == first, "Earliest selected date was not used.");
        options.SelectedDates.Clear(); session.Snapshot().RecurringRules[0].Recurrence.SelectedDates.Clear();
        var restarted = new TodoSession(store, store.Load(), false, delegate { return clock; });
        var rule = OnlyRule(restarted);
        Assert(rule.Recurrence.StartDate == first && rule.Recurrence.SelectedDates.SequenceEqual(new[] { first, second, third, last }) &&
            rule.Recurrence.SelectedDates[0].Kind == DateTimeKind.Unspecified, "Calendar selection changed on round-trip.");
        clock = third.AddHours(10);
        Assert(restarted.GetRecurrenceSummary().MissedCount == 1 && restarted.GetRecurrenceSummary().DueTodayCount == 1,
            "Intervening days were marked missed.");
        var skip = new TodoSession(new Writer(), restarted.Snapshot(), false, delegate { return clock; });
        Assert(skip.ResolveMissedRecurrences(false) == 1 && skip.Snapshot().Items.All(item => item.OccurrenceDate != second), "Skip manufactured a missed period.");
        Assert(restarted.ResolveMissedRecurrences(true) == 2 && restarted.GenerateCurrentRecurrences() == 0, "Catch-up did not consume exactly the selected dates.");
        options.SelectedDates.AddRange(new[] { first, third, last.AddDays(1) });
        restarted.EditRecurringRule(rule.Id, Draft(options));
        clock = last.AddHours(10); Assert(restarted.GenerateCurrentRecurrences() == 0, "Removed future date still generated.");
        clock = clock.AddDays(1); Assert(restarted.GenerateCurrentRecurrences() == 1, "Added future date did not generate.");
        Assert(restarted.Snapshot().Items.Any(item => item.OccurrenceDate == second) &&
            !RecurringTasks.NextOccurrence(OnlyRule(restarted), clock).HasValue, "Finished schedule lost history or kept repeating.");
        clock = clock.AddYears(1);
        Assert(restarted.GetRecurrenceSummary().TotalCount == 0 && restarted.ResolveMissedRecurrences(true) == 0 &&
            restarted.GenerateCurrentRecurrences() == 0, "Exhausted dates generated phantom periods.");
        options.SelectedDates.Clear();
        Throws<ArgumentException>(delegate { restarted.Add(Draft(options)); });
        options.SelectedDates.Add(first.AddHours(6));
        Throws<ArgumentException>(delegate { restarted.Add(Draft(options)); });
    }

    private static void CustomReminders()
    {
        foreach (var frequency in new[] { RecurrenceFrequency.Daily, RecurrenceFrequency.SelectedDates }) {
            clock = Epoch;
            var store = new TodoStore(Path.Combine(root, "remind-" + frequency));
            var session = new TodoSession(store, store.Load(), false, delegate { return clock; });
            var options = Options(frequency);
            DateTime first = Epoch.Date.AddDays(1);
            options.StartDate = first;
            if (frequency == RecurrenceFrequency.Daily) options.IntervalDays = 3;
            else options.SelectedDates.AddRange(new[] { first, first.AddDays(3) });
            var draft = Draft(options);
            draft.HasDeadline = true; draft.HasTime = true; draft.DueDate = first.AddHours(11);
            draft.ReminderEnabled = true; draft.ReminderMinutesBefore = 1440;
            Assert(session.Add(draft) == null && session.ClaimDueReminders().Count == 0, "Future period announced early.");
            clock = Epoch.AddHours(1);
            Assert(session.ClaimDueReminders().Single().OccurrenceDate == first, "Early reminder missed its selected period.");
            Assert(RecurringTasks.NextOccurrence(OnlyRule(session), clock) == first.AddDays(3),
                "Next occurrence pointed at the already generated early reminder.");
            session = new TodoSession(store, store.Load(), false, delegate { return clock; });
            Assert(session.ClaimDueReminders().Count == 0 && session.Snapshot().Items.Count == 1, "Prepared reminder repeated on restart.");
            clock = clock.AddMinutes(1);
            session.EditRecurringRule(Id(session), draft);
            Assert(OnlyRule(session).ReminderSetAt == Epoch, "Unchanged reminder schedule reset its reference time.");
            if (frequency == RecurrenceFrequency.Daily) options.IntervalDays = 4;
            else options.SelectedDates[1] = first.AddDays(4);
            session.EditRecurringRule(Id(session), draft);
            Assert(OnlyRule(session).ReminderSetAt == clock, "Changed future reminder schedule kept the old reference time.");
            clock = first.AddHours(11);
            Assert(session.GenerateCurrentRecurrences() == 0 && session.Snapshot().Items.Count == 1, "Prepared period duplicated on calendar date.");
            clock = first.AddDays(3).AddHours(11);
            Assert(session.ClaimDueReminders().Single().OccurrenceDate == first.AddDays(4), "Changed future reminder missed its new date.");
        }
    }

    private static void ExtremeRanges()
    {
        var o = Options(RecurrenceFrequency.Daily); o.StartDate = new DateTime(1, 1, 2); var r = Rule(o);
        Assert(RecurringTasks.Count(r, o.StartDate, DateTime.MaxValue.Date) == 3652058, "Large daily range wrong.");
        o.Frequency = RecurrenceFrequency.Monthly;
        Assert(RecurringTasks.Count(r, o.StartDate, DateTime.MaxValue.Date) == 119988, "Large monthly range wrong.");
        r.ProcessedThrough = DateTime.MaxValue.Date;
        Assert(!RecurringTasks.NextOccurrence(r, Epoch).HasValue && !RecurringTasks.PendingStart(r).HasValue, "Maximum cursor overflowed.");
        r.ProcessedThrough = null; o.Frequency = RecurrenceFrequency.Weekly; o.WeekDays = 2; o.StartDate = DateTime.MaxValue.Date;
        Assert(!RecurringTasks.NextOccurrence(r, DateTime.MaxValue.Date).HasValue, "Weekly maximum should terminate.");
    }
    private static void FutureStart()
    {
        var w = new Writer(); var s = Session(w); var o = Options(RecurrenceFrequency.Daily); o.StartDate = Epoch.Date.AddDays(2);
        Assert(s.Add(Draft(o)) == null && s.Snapshot().Items.Count == 0 && w.Calls == 1, "Future start created an early row or failed to save rule.");
        clock = clock.AddDays(2); Assert(s.GenerateCurrentRecurrences() == 1, "First period not generated.");
        Assert(s.GenerateCurrentRecurrences() == 0 && s.Snapshot().Items.Count == 1, "Restart-equivalent check duplicated period.");
        var restarted = new TodoSession(w, s.Snapshot(), false, delegate { return clock; });
        Assert(restarted.GenerateCurrentRecurrences() == 0, "Session restart duplicated.");
    }
    private static void IndependentPeriods()
    {
        var s = Session(new Writer()); TodoItem one = s.Add(Draft(Options(RecurrenceFrequency.Daily)));
        s.SetCompleted(one.Id, true); clock = clock.AddDays(1); s.GenerateCurrentRecurrences();
        clock = clock.AddDays(1); s.GenerateCurrentRecurrences();
        TodoState state = s.Snapshot();
        Assert(state.Items.Count == 3 && state.Items.Count(i => i.IsCompleted) == 1 && state.Items[0].CompletedAt == Epoch, "Completion history changed.");
        Assert(state.Items.Select(i => i.Id).Distinct().Count() == 3 && state.Items[2].OccurrenceDate == clock.Date, "Occurrences share identity or drifted.");
    }
    private static void DeletedAndClockRollback()
    {
        var s = Session(new Writer()); TodoItem item = s.Add(Draft(Options(RecurrenceFrequency.Daily))); s.Delete(item.Id);
        Assert(s.GenerateCurrentRecurrences() == 0, "Deleted current period reappeared.");
        clock = clock.AddDays(-2); Assert(s.GetRecurrenceSummary().TotalCount == 0 && s.GenerateCurrentRecurrences() == 0, "Rollback regenerated old dates.");
        clock = Epoch.AddDays(1); Assert(s.GenerateCurrentRecurrences() == 1, "Forward clock failed after rollback.");
    }
    private static void DeadlineTemplates()
    {
        var s = Session(new Writer()); TaskDraft draft = Draft(Options(RecurrenceFrequency.Daily));
        TodoItem first = s.Add(draft);
        Assert(!first.HasDeadline && first.DueDate == DateTime.MinValue && !first.DeadlineSetAt.HasValue && TodoRules.Expansion(s.Snapshot(), clock.AddYears(3)) == 0, "Undated repeat gained urgency.");
        var dated = Session(new Writer()); draft.HasDeadline = draft.HasTime = true;
        draft.DueDate = Epoch.Date.AddDays(2).AddHours(17).AddMinutes(23).AddSeconds(45).AddTicks(1234);
        first = dated.Add(draft); clock = clock.AddDays(1); dated.GenerateCurrentRecurrences();
        TodoItem second = dated.Snapshot().Items.Last();
        Assert(first.DueDate == draft.DueDate && second.DueDate == draft.DueDate.AddDays(1) && second.DeadlineSetAt == clock, "Relative deadline or precision drifted.");
        draft.DueDate = Epoch.Date.AddDays(-1); Throws<ArgumentException>(delegate { dated.Add(draft); });
    }
    private static void MissedDeferral()
    {
        var s = Session(new Writer()); s.Add(Draft(Options(RecurrenceFrequency.Daily))); clock = clock.AddDays(3);
        Assert(s.GetRecurrenceSummary().MissedCount == 2 && s.GetRecurrenceSummary().DueTodayCount == 1, "Missed summary boundary wrong.");
        int before = s.Snapshot().Items.Count; Assert(s.GenerateCurrentRecurrences() == 0 && s.Snapshot().Items.Count == before, "Auto silently skipped/caught up missed periods.");
        var o = Options(RecurrenceFrequency.Daily); o.StartDate = clock.Date; s.Add(Draft(o));
        Assert(s.Snapshot().Items.Count == before + 1 && s.GetRecurrenceSummary().MissedCount == 2, "Unrelated current rule blocked or missed state changed.");
    }
    private static void RuleSummary()
    {
        var w = new Writer(); var state = new TodoState();
        var missed = Rule(Options(RecurrenceFrequency.Daily)); missed.Id = "missed"; missed.Recurrence.StartDate = Epoch.Date.AddDays(-3);
        var selected = Rule(Options(RecurrenceFrequency.Daily)); selected.Id = "selected";
        var paused = RecurringTasks.Copy(missed); paused.Id = "paused"; paused.IsPaused = true;
        var stopped = RecurringTasks.Copy(missed); stopped.Id = "stopped"; stopped.IsStopped = true;
        state.RecurringRules.AddRange(new[] { missed, selected, paused, stopped });
        var s = new TodoSession(w, state, false, delegate { return clock; });
        RecurrenceSummary all = s.GetRecurrenceSummary(), one = s.GetRecurrenceSummary(selected.Id), backlog = s.GetRecurrenceSummary(missed.Id);
        Assert(all.MissedCount == 3 && all.DueTodayCount == 2 && one.MissedCount == 0 && one.DueTodayCount == 1,
            "Another rule's missed periods contaminated the selected rule summary.");
        Assert(backlog.MissedCount == 3 && backlog.DueTodayCount == 1 && s.GetRecurrenceSummary(paused.Id).TotalCount == 0 && s.GetRecurrenceSummary(stopped.Id).TotalCount == 0,
            "Rule summary diverged from global active-rule semantics.");
        clock = clock.AddDays(1);
        Assert(s.GetRecurrenceSummary(selected.Id).MissedCount == 1, "Rule summary ignored the session clock.");
        Throws<KeyNotFoundException>(delegate { s.GetRecurrenceSummary("missing"); });
        Assert(w.Calls == 0 && s.Snapshot().Items.Count == 0 && s.Snapshot().RecurringRules.All(r => !r.ProcessedThrough.HasValue),
            "Reading recurrence summaries wrote data or advanced a cursor.");
    }
    private static void RuleCatchUp()
    {
        foreach (bool include in new[] { false, true }) {
            var state = new TodoState();
            foreach (string id in new[] { "B", "A" }) {
                var rule = Rule(Options(RecurrenceFrequency.Daily));
                rule.Id = id; rule.Recurrence.StartDate = Epoch.Date.AddDays(-2); state.RecurringRules.Add(rule);
            }
            var writer = new Writer();
            var session = new TodoSession(writer, state, false, delegate { return clock; });
            Throws<KeyNotFoundException>(delegate { session.ResolveMissedRecurrences(include, "absent"); });
            Assert(writer.Calls == 0 && session.GetRecurrenceSummary().MissedCount == 4, "Invalid ID fell back to all rules.");
            writer.Fail = true;
            Throws<IOException>(delegate { session.ResolveMissedRecurrences(include, "A"); });
            Assert(session.GetRecurrenceSummary().MissedCount == 4, "A failed scoped save consumed history.");
            writer.Fail = false;
            Assert(session.ResolveMissedRecurrences(include, "A") == (include ? 3 : 1) &&
                session.GetRecurrenceSummary("A").TotalCount == 0 && session.GetRecurrenceSummary("B").MissedCount == 2 &&
                session.GetRecurrenceSummary("B").DueTodayCount == 1 && !session.GetRecurringRule("B").ProcessedThrough.HasValue &&
                session.Snapshot().Items.All(item => item.RecurringRuleId == "A"), "Scoped operation affected another rule.");
            Assert(session.ResolveMissedRecurrences(true) == 3 && session.GetRecurrenceSummary().TotalCount == 0,
                "Global catch-up did not preserve the option of filling B's previous periods.");
            clock = Epoch.AddDays(1);
            Assert(session.GenerateCurrentRecurrences("A") == 1 && session.GetRecurrenceSummary("B").DueTodayCount == 1,
                "Scoped generation consumed B's current period.");
            clock = Epoch;
        }
    }
    private static void BoundedCatchUp()
    {
        var s = Session(new Writer()); s.Add(Draft(Options(RecurrenceFrequency.Daily))); clock = clock.AddDays(1000);
        Assert(s.ResolveMissedRecurrences(true) == 366 && s.Snapshot().Items.Count == 367, "Catch-up was not bounded.");
        Assert(s.GetRecurrenceSummary().TotalCount == 634, "Remaining periods were lost.");
        s.ResolveMissedRecurrences(true); s.ResolveMissedRecurrences(true);
        Assert(s.Snapshot().Items.Count == 1001 && s.GetRecurrenceSummary().TotalCount == 0, "Catch-up did not finish exact-once.");
    }
    private static void SkipMissed()
    {
        var s = Session(new Writer()); TodoItem first = s.Add(Draft(Options(RecurrenceFrequency.Daily))); clock = clock.AddDays(7);
        Assert(s.ResolveMissedRecurrences(false) == 1 && s.Snapshot().Items.Count == 2, "Skip created historical rows or lost first.");
        Assert(s.Snapshot().Items[0].Id == first.Id && s.GetRecurrenceSummary().TotalCount == 0, "Skip lost history or left cursor behind.");
        clock = clock.AddDays(-3); Assert(s.GenerateCurrentRecurrences() == 0, "Skipped date reappeared after clock rollback.");
    }
    private static void PauseResume()
    {
        var s = Session(new Writer()); s.Add(Draft(Options(RecurrenceFrequency.Daily))); string id = Id(s);
        s.SetRecurringPaused(id, true); clock = clock.AddDays(10);
        Assert(s.GetRecurrenceSummary().TotalCount == 0 && s.GenerateCurrentRecurrences() == 0, "Paused rule generated.");
        s.SetRecurringPaused(id, false);
        Assert(s.GetRecurrenceSummary().MissedCount == 0 && s.GenerateCurrentRecurrences() == 1, "Resume caught up paused days or missed today.");
        s.SetRecurringPaused(id, true); s.SetRecurringPaused(id, false);
        Assert(s.GenerateCurrentRecurrences() == 0 && s.Snapshot().Items.Count == 2, "Same-day resume duplicated.");
    }
    private static void ProtectMissedHistory()
    {
        var s = Session(new Writer()); s.Add(Draft(Options(RecurrenceFrequency.Daily))); string id = Id(s); clock = clock.AddDays(3);
        Throws<InvalidOperationException>(delegate { s.SetRecurringPaused(id, true); });
        Throws<InvalidOperationException>(delegate { s.EditRecurringRule(id, Draft(Options(RecurrenceFrequency.Weekly))); });
        Assert(!OnlyRule(s).IsPaused && s.GetRecurrenceSummary().MissedCount == 2, "Future-only operation discarded unprocessed history.");
        s.ResolveMissedRecurrences(false); s.SetRecurringPaused(id, true); Assert(OnlyRule(s).IsPaused, "Resolved history still blocked pause.");
    }
    private static void Stop()
    {
        var s = Session(new Writer()); TodoItem item = s.Add(Draft(Options(RecurrenceFrequency.Daily))); string id = Id(s);
        s.SetCompleted(item.Id, true); s.StopRecurringRule(id); clock = clock.AddDays(20);
        Assert(s.GetRecurrenceSummary().TotalCount == 0 && s.GenerateCurrentRecurrences() == 0 && s.Snapshot().Items.Single().IsCompleted, "Stop deleted history or generated.");
        Throws<InvalidOperationException>(delegate { s.SetRecurringPaused(id, false); });
        Throws<InvalidOperationException>(delegate { s.EditRecurringRule(id, Draft(Options(RecurrenceFrequency.Daily))); });
    }
    private static void EditFuture()
    {
        var s = Session(new Writer()); TodoItem item = s.Add(Draft(Options(RecurrenceFrequency.Daily))); string id = Id(s);
        var draft = Draft(Options(RecurrenceFrequency.Weekly)); draft.Text = "后续新内容"; s.EditRecurringRule(id, draft);
        Assert(s.Snapshot().Items.Single().Text == item.Text && s.Snapshot().Items.Single().RepeatLabel == "每日", "Future edit changed history.");
        Assert(s.GenerateCurrentRecurrences() == 0, "Future edit duplicated same day.");
        clock = clock.AddDays(4); s.GenerateCurrentRecurrences();
        Assert(s.Snapshot().Items.Last().Text == "后续新内容" && s.Snapshot().Items.Last().RepeatLabel == "每周一、周五", "Future edit not applied.");
    }
    private static void EditInstance()
    {
        var s = Session(new Writer()); TodoItem item = s.Add(Draft(Options(RecurrenceFrequency.Daily))); string id = Id(s);
        var draft = Draft(null); draft.Text = "仅本次"; s.Edit(item.Id, draft);
        Assert(OnlyRule(s).Text != draft.Text && s.Snapshot().Items.Single().RecurringRuleId == id, "Instance changed template or detached history.");
        Throws<ArgumentException>(delegate { s.Edit(item.Id, Draft(Options(RecurrenceFrequency.Weekly))); });
    }
    private static void ConvertOrdinary()
    {
        var s = Session(new Writer()); TodoItem item = s.Add(Draft(null)); s.Edit(item.Id, Draft(Options(RecurrenceFrequency.Daily)));
        Assert(s.Snapshot().Items.Single().Id == item.Id && s.Snapshot().RecurringRules.Count == 1, "Conversion duplicated or replaced item.");
        Assert(s.GenerateCurrentRecurrences() == 0, "Conversion regenerated first instance.");
        clock = clock.AddDays(1); Assert(s.GenerateCurrentRecurrences() == 1, "Converted future not generated.");
    }
    private static void ConvertWeekly()
    {
        var s = Session(new Writer());
        TodoItem item = s.Add(Draft(null));
        var draft = Draft(Options(RecurrenceFrequency.Weekly));
        draft.Recurrence.WeekDays = 1 << (int)DayOfWeek.Friday;
        draft.HasDeadline = draft.HasTime = draft.ReminderEnabled = true;
        draft.DueDate = Epoch.Date.AddHours(17); draft.ReminderMinutesBefore = 15;
        s.Edit(item.Id, draft);
        var first = s.Snapshot().Items.Single();
        DateTime friday = Epoch.Date.AddDays(4);
        Assert(first.OccurrenceDate == friday && first.DueDate == friday.AddHours(17) &&
            ReminderRules.GetReminderTime(first) == friday.AddHours(16).AddMinutes(45), "Conversion kept Monday's deadline.");
        clock = Epoch.Date.AddHours(16).AddMinutes(45);
        Assert(s.ClaimDueReminders().Count == 0, "Reminder fired on template day.");
        clock = friday.AddHours(16).AddMinutes(45);
        Assert(s.GenerateCurrentRecurrences() == 0 && s.ClaimDueReminders().Single().Id == item.Id &&
            s.ClaimDueReminders().Count == 0, "Friday reminder lost or duplicated.");
        clock = friday.AddDays(7);
        Assert(s.GenerateCurrentRecurrences() == 1 && s.Snapshot().Items.Last().DueDate == clock.AddHours(17),
            "First occurrence shifted the template.");
    }
    private static void ConvertFutureDates()
    {
        DateTime extra = Epoch.Date.AddDays(1), first = Epoch.Date.AddDays(10), last = Epoch.Date.AddDays(13);
        foreach (bool legacy in new[] { false, true }) {
            clock = Epoch;
            var store = new TodoStore(Path.Combine(root, "converted-" + legacy));
            var s = new TodoSession(store, store.Load(), false, delegate { return clock; });
            var ordinary = s.Add(Draft(null));
            var options = Options(RecurrenceFrequency.SelectedDates);
            options.SelectedDates.AddRange(new[] { first, last });
            s.Edit(ordinary.Id, Draft(options));
            Assert(OnlyRule(s).ProcessedThrough == Epoch.Date && OnlyRule(s).PreparedOccurrences.SequenceEqual(new[] {first}),
                "Conversion consumed a whole future interval.");
            if (legacy) {
                var old = s.Snapshot();
                old.RecurringRules[0].ProcessedThrough = first; old.RecurringRules[0].PreparedOccurrences.Clear();
                store.Save(old);
            }
            byte[] bytes = File.ReadAllBytes(store.DataFilePath);
            s = new TodoSession(store, store.Load(), false, delegate { return clock; });
            Assert(bytes.SequenceEqual(File.ReadAllBytes(store.DataFilePath)), "Opening a converted rule rewrote the store.");
            options.SelectedDates.Insert(0, extra);
            s.EditRecurringRule(Id(s), Draft(options));
            Assert(RecurringTasks.NextOccurrence(OnlyRule(s), clock) == extra, "Earlier future date was skipped.");
            s = new TodoSession(store, store.Load(), false, delegate { return clock; });
            clock = extra;
            Assert(s.GenerateCurrentRecurrences() == 1 && s.GenerateCurrentRecurrences() == 0 &&
                RecurringTasks.NextOccurrence(OnlyRule(s), clock) == last, "Inserted period was lost or duplicated.");
            clock = first;
            Assert(s.GenerateCurrentRecurrences() == 0 && s.Snapshot().Items.Single(item => item.OccurrenceDate == first).Id == ordinary.Id,
                "Converted first period duplicated or replaced the original.");
            clock = last;
            Assert(s.GenerateCurrentRecurrences() == 1 && s.Snapshot().Items.Count == 3, "Last period was lost.");
            clock = Epoch;
            s = new TodoSession(store, store.Load(), false, delegate { return clock; });
            Assert(OnlyRule(s).ProcessedThrough == last && !RecurringTasks.NextOccurrence(OnlyRule(s), clock).HasValue,
                "Clock rollback reopened genuinely processed history.");
        }
    }
    private static void ConvertPastStart()
    {
        var s = Session(new Writer()); TodoItem original = s.Add(Draft(null));
        RecurrenceOptions options = Options(RecurrenceFrequency.Daily); options.StartDate = Epoch.Date.AddDays(-4);
        s.Edit(original.Id, Draft(options));
        Assert(s.Snapshot().Items.Single().Id == original.Id && OnlyRule(s).ProcessedThrough == options.StartDate, "Conversion advanced over ungenerated history.");
        Assert(s.GetRecurrenceSummary().MissedCount == 3 && s.GetRecurrenceSummary().DueTodayCount == 1, "Conversion lost past periods.");
        Assert(s.GenerateCurrentRecurrences() == 0, "Past conversion silently resolved missed periods.");
        Assert(s.ResolveMissedRecurrences(true) == 4 && s.Snapshot().Items.Count == 5, "Conversion catch-up changed/duplicated original occurrence.");
    }
    private static void UnprocessedCurrentPeriod()
    {
        var s = Session(new Writer()); s.Add(Draft(Options(RecurrenceFrequency.Daily))); string id = Id(s);
        clock = clock.AddDays(1);
        var newDraft = Draft(Options(RecurrenceFrequency.Weekly)); newDraft.Text = "只影响未来";
        s.EditRecurringRule(id, newDraft);
        TodoState state = s.Snapshot();
        Assert(state.Items.Count == 2 && state.Items.Last().Text == "整理研究记录" && state.Items.Last().RepeatLabel == "每日", "Future edit skipped or rewrote today's old period.");
        Assert(state.RecurringRules.Single().Text == newDraft.Text && s.GenerateCurrentRecurrences() == 0, "Future edit did not preserve exactly-once cursor.");
        clock = Epoch;
        var paused = Session(new Writer()); paused.Add(Draft(Options(RecurrenceFrequency.Daily))); id = Id(paused);
        clock = clock.AddDays(1); paused.SetRecurringPaused(id, true);
        Assert(paused.Snapshot().Items.Count == 2 && OnlyRule(paused).IsPaused, "Pause discarded current period before timer.");
        clock = Epoch;
        var invalid = Session(new Writer()); invalid.Add(Draft(Options(RecurrenceFrequency.Daily))); id = Id(invalid); clock = clock.AddDays(1);
        newDraft.Recurrence.WeekDays = 0;
        Throws<ArgumentException>(delegate { invalid.EditRecurringRule(id, newDraft); });
        Assert(invalid.Snapshot().Items.Count == 1 && OnlyRule(invalid).ProcessedThrough == Epoch.Date, "Invalid draft committed today's period or cursor.");
    }
    private static void FailedTransactions()
    {
        var w = new Writer(); var s = Session(w); w.Fail = true;
        Throws<IOException>(delegate { s.Add(Draft(Options(RecurrenceFrequency.Daily))); });
        Assert(s.Snapshot().Items.Count == 0 && s.Snapshot().RecurringRules.Count == 0, "Failed add committed partial rule.");
        w.Fail = false; s.Add(Draft(Options(RecurrenceFrequency.Daily))); string id = Id(s); clock = clock.AddDays(1); w.Fail = true;
        Throws<IOException>(delegate { s.GenerateCurrentRecurrences(); });
        Assert(OnlyRule(s).ProcessedThrough == Epoch.Date && s.Snapshot().Items.Count == 1, "Failed generation moved cursor.");
        Throws<IOException>(delegate { s.SetRecurringPaused(id, true); });
        Throws<IOException>(delegate { s.StopRecurringRule(id); });
        Throws<IOException>(delegate { s.EditRecurringRule(id, Draft(Options(RecurrenceFrequency.Weekly))); });
        Assert(!OnlyRule(s).IsPaused && !OnlyRule(s).IsStopped && OnlyRule(s).Recurrence.Frequency == RecurrenceFrequency.Daily, "Failed management committed.");
        w.Fail = false; Assert(s.GenerateCurrentRecurrences() == 1 && s.GenerateCurrentRecurrences() == 0, "Retry duplicated/lost period.");
        clock = clock.AddDays(3); w.Fail = true;
        Throws<IOException>(delegate { s.ResolveMissedRecurrences(true); });
        Assert(s.Snapshot().Items.Count == 2 && s.GetRecurrenceSummary().MissedCount == 2, "Failed catchup committed.");
        w.Fail = false; Assert(s.ResolveMissedRecurrences(true) == 3, "Catchup retry wrong.");
    }
    private static void SnapshotIsolation()
    {
        var w = new Writer(); var s = Session(w); var input = Options(RecurrenceFrequency.Weekly); s.Add(Draft(input)); string id = Id(s);
        input.WeekDays = 1; TodoState copy = s.Snapshot(); copy.RecurringRules[0].Recurrence.WeekDays = 127; copy.RecurringRules.Clear();
        RecurringTaskRule rule = s.GetRecurringRule(id); rule.Recurrence.StartDate = Epoch.Date.AddYears(1); rule.Text = "变更";
        Assert(OnlyRule(s).Recurrence.WeekDays == 34 && OnlyRule(s).Recurrence.StartDate == Epoch.Date, "Snapshot retained mutable reference.");
        w.Last.RecurringRules[0].Text = "writer mutation"; Assert(OnlyRule(s).Text != "writer mutation", "Writer retained owned rule.");
    }
    private static void Persistence()
    {
        var store = new TodoStore(Path.Combine(root, "persist")); var s = new TodoSession(store, store.Load(), false, delegate { return clock; });
        TodoItem item = s.Add(Draft(Options(RecurrenceFrequency.Daily))); s.Delete(item.Id);
        string json = File.ReadAllText(store.DataFilePath); Assert(json.Contains("\"Version\":" + TodoState.CurrentVersion) && json.Contains("\"RecurringRules\""), "Current rule format not explicit.");
        var restarted = new TodoSession(store, store.Load(), false, delegate { return clock; });
        Assert(restarted.GenerateCurrentRecurrences() == 0 && restarted.Snapshot().Items.Count == 0, "Deleted period reappeared after actual restart.");
        clock = clock.AddDays(1); restarted.GenerateCurrentRecurrences();
        TodoState loaded = store.Load(); Assert(loaded.Items.Single().RecurringRuleId == loaded.RecurringRules.Single().Id && loaded.Items.Single().RepeatLabel == "每日", "Occurrence metadata lost.");
    }
    private static void WorkingDays()
    {
        var jan = new DateTime(2027, 1, 1);
        var opt = new RecurrenceOptions { Frequency = RecurrenceFrequency.Monthly, StartDate = jan, Workdays = WorkdayMode.FromStart };
        var rule = new RecurringTaskRule { Recurrence = opt };
        Assert(RecurringTasks.NextOnOrAfter(rule, jan) == jan.AddDays(3), "Jan holiday was not skipped.");
        opt.Workdays = WorkdayMode.FromEnd;
        Assert(RecurringTasks.NextOnOrAfter(rule, jan) == jan.AddDays(30), "Makeup Sunday must be the last working day.");
        opt.WeekdaysOnly = true;
        Assert(RecurringTasks.NextOnOrAfter(rule, jan) == jan.AddDays(28), "Friday expected on weekday-only calendar.");
        opt.DayOfMonth = 2;
        Assert(RecurringTasks.NextOnOrAfter(rule, jan) == jan.AddDays(27), "Reverse ordinal was ignored.");
        opt.DayOfMonth = 23; opt.Workdays = WorkdayMode.FromStart;
        Assert(RecurringTasks.NextOnOrAfter(rule, jan) == new DateTime(2027,3,31) &&
            RecurringTasks.Count(rule, jan, new DateTime(2027,3,31)) == 1, "Months without 23 workdays must be skipped.");
        opt.DayOfMonth = 24; Throws<ArgumentException>(delegate { RecurringTasks.Validate(opt); });
        opt.DayOfMonth = 1; opt.Frequency = RecurrenceFrequency.Daily; opt.Workdays = WorkdayMode.Every; opt.WeekdaysOnly = false;
        Assert(RecurringTasks.NextOnOrAfter(rule, new DateTime(2027,2,5)) == new DateTime(2027,2,14), "Spring break and Sunday shift.");
        Assert(RecurringTasks.Count(rule, jan, jan.AddDays(30)) == 21, "January workday count mismatch.");
        Assert(RecurringTasks.NextOnOrAfter(rule, new DateTime(2028,1,1)) == new DateTime(2028,1,3), "Fallback weekend policy.");
        foreach (WorkdayMode mode in new[] {WorkdayMode.Every, WorkdayMode.FromStart, WorkdayMode.FromEnd}) {
            opt.Workdays = mode;
            opt.Frequency = mode == WorkdayMode.Every ? RecurrenceFrequency.Daily : RecurrenceFrequency.Monthly;
            DateTime until = jan.AddYears(2); long count = 0;
            for (DateTime? d = RecurringTasks.NextOnOrAfter(rule, jan); d.HasValue && d <= until; d = RecurringTasks.NextOnOrAfter(rule, d.Value.AddDays(1))) {
                count++; Assert(count < 740, "Schedule failed to advance.");
            }
            Assert(RecurringTasks.Count(rule, jan, until) == count, "Count and next disagree.");
            RecurringTasks.NextOnOrAfter(rule, DateTime.MaxValue);
            RecurringTasks.Count(rule, DateTime.MaxValue.Date, DateTime.MaxValue);
        }
    }

    private static void PlanProgress()
    {
        var store = new TodoStore(Path.Combine(root, "plans"));
        clock = new DateTime(2027, 1, 29, 8, 0, 0);
        var session = new TodoSession(store, store.Load(), false, delegate { return clock; });
        var draft = new TaskDraft { Text = "月末核对", PlannedStart = clock.AddHours(1), HasStartTime = true,
            HasDeadline = true, HasTime = true, DueDate = clock.AddHours(9), Progress = 0, ReminderEnabled = true, ReminderMinutesBefore = 15,
            Recurrence = new RecurrenceOptions { Workdays = WorkdayMode.Every, StartDate = clock.Date } };
        TodoItem first = session.Add(draft);
        Assert(first.Progress == 0 && TodoRules.TimeProgress(first, clock) == 0 && TodoRules.Urgency(first, clock) == 0 &&
            TodoRules.TimeProgress(first, clock.AddHours(5)) == 0.5, "Planned start clock interval.");
        session.SetProgressDisplay(ProgressDisplay.Both, true);
        session.SetProgress(first.Id, 45);
        session = new TodoSession(store, store.Load(), false, delegate { return clock; });
        var copy = session.Snapshot();
        Assert(copy.Settings.ProgressMode == ProgressDisplay.Both && copy.Settings.QuadrantOverview && copy.Items.Single().Progress == 45 &&
            copy.Items[0].PlannedStart == draft.PlannedStart && copy.RecurringRules.Single().Recurrence.Workdays == WorkdayMode.Every, "Lost plan on reload.");
        Throws<ArgumentOutOfRangeException>(delegate { session.SetProgress(first.Id, 101); });
        session.SetProgress(first.Id, 100);
        var done = store.Load().Items.Single();
        Assert(done.IsCompleted && done.CompletedAt == clock && done.ReminderHandledAt.HasValue && done.CompletionPercent == 100, "100 must complete and consume reminder.");
        session.SetCompleted(first.Id, false);
        Assert(store.Load().Items.Single().CompletionPercent == 45, "Restoring should recover previous progress.");
        clock = clock.AddDays(1); Assert(session.GenerateCurrentRecurrences() == 0, "Unexpected Saturday.");
        clock = clock.AddDays(1); Assert(session.GenerateCurrentRecurrences() == 1, "Missing makeup Sunday.");
        var next = store.Load().Items.Single(i => i.Id != first.Id);
        Assert(next.Progress == 0 && next.PlannedStart == clock.AddHours(1) && next.HasStartTime, "Next occurrence did not reset.");
        draft.Recurrence = null; draft.PlannedStart = draft.DueDate.AddMinutes(1);
        Throws<ArgumentException>(delegate { session.Add(draft); });
        draft.HasDeadline = draft.HasTime = draft.ReminderEnabled = false; draft.ReminderMinutesBefore = 0;
        draft.Progress = 100; var noDue = session.Add(draft);
        Assert(noDue.CompletionPercent == 100 && noDue.IsCompleted && noDue.PlannedStart.HasValue && !noDue.HasDeadline, "Undated tracking.");
        var w = new Writer(); var failing = Session(w); draft.Progress = 10;
        var id = failing.Add(draft).Id; w.Fail = true;
        Throws<IOException>(delegate { failing.SetProgress(id, 55); });
        Assert(failing.Snapshot().Items.Single().Progress == 10, "Save failure mutated progress.");
    }

    private static void LegacyVersions()
    {
        for (int version = 1; version <= 7; version++) {
            var store = new TodoStore(Path.Combine(root, "legacy-" + version)); Directory.CreateDirectory(Path.GetDirectoryName(store.DataFilePath));
            string raw = "{\"Version\":" + version + ",\"Items\":[{\"Id\":\"legacy\",\"Text\":\"原有事项\",\"CreatedAt\":\"2026-10-20T00:00:00.0000000\",\"DueDate\":\"2026-11-10T00:00:00.0000000\"}]}";
            File.WriteAllText(store.DataFilePath, raw, new UTF8Encoding(false)); byte[] before = File.ReadAllBytes(store.DataFilePath);
            TodoState loaded = store.Load(); Assert(loaded.Version == TodoState.CurrentVersion && loaded.RecurringRules.Count == 0 && loaded.Items.Single().RecurringRuleId == null, "Legacy migration invented repeat.");
            Assert(!loaded.Items[0].Progress.HasValue && !loaded.Items[0].PlannedStart.HasValue && !loaded.Settings.QuadrantOverview &&
                loaded.Settings.ProgressMode == ProgressDisplay.Automatic, "Legacy migration invented progress.");
            Assert(before.SequenceEqual(File.ReadAllBytes(store.DataFilePath)) && !File.Exists(store.DataFilePath + ".bak"), "Legacy read wrote data.");
            if (version >= 3) {
                const string repeat = "{\"Id\":\"old-rule\",\"Text\":\"每日\",\"Recurrence\":{\"Frequency\":1,\"StartDate\":\"2026-10-20T00:00:00.0000000\"}}";
                string legacyRule = raw.Substring(0, raw.Length - 1) + ",\"RecurringRules\":[" + repeat + "]}";
                File.WriteAllText(store.DataFilePath, legacyRule, new UTF8Encoding(false));
                RecurrenceOptions options = store.Load().RecurringRules.Single().Recurrence;
                Assert(options.IntervalDays == 1 && options.SelectedDates.Count == 0 &&
                    File.ReadAllText(store.DataFilePath) == legacyRule && store.LoadWarning == null, "Legacy daily rule was lost or rewritten on read.");
            }
        }
    }
    private static void InvalidState()
    {
        var store = new TodoStore(Path.Combine(root, "invalid")); var s = new TodoSession(store, new TodoState(), false, delegate { return clock; }); s.Add(Draft(Options(RecurrenceFrequency.Daily)));
        byte[] before = File.ReadAllBytes(store.DataFilePath); TodoState invalid = s.Snapshot(); invalid.RecurringRules[0].Recurrence.Frequency = (RecurrenceFrequency)99;
        Throws<ArgumentException>(delegate { store.Save(invalid); });
        invalid = s.Snapshot(); invalid.Items.Add(TodoStateCopy.Copy(invalid.Items[0])); invalid.Items[1].Id += "-duplicate";
        Throws<InvalidDataException>(delegate { store.Save(invalid); });
        invalid = s.Snapshot(); invalid.Items[0].RecurringRuleId = "missing"; Throws<InvalidDataException>(delegate { store.Save(invalid); });
        invalid = s.Snapshot(); invalid.RecurringRules[0].ProcessedThrough = null; Throws<InvalidDataException>(delegate { store.Save(invalid); });
        Assert(before.SequenceEqual(File.ReadAllBytes(store.DataFilePath)), "Invalid recurrence replaced saved state.");
        string broken = Encoding.UTF8.GetString(before).Replace("\"Frequency\":1", "\"Frequency\":99"); File.WriteAllText(store.DataFilePath, broken, new UTF8Encoding(false));
        TodoState recovered = store.Load(); Assert(recovered.Items.Count == 0 && !String.IsNullOrEmpty(store.LoadWarning), "Malformed rule accepted.");
        Assert(Directory.GetFiles(Path.GetDirectoryName(store.DataFilePath), "todos.json.corrupt-*").Length == 1, "Malformed rule bytes not preserved.");
    }
    private static void FutureVersion()
    {
        var store = new TodoStore(Path.Combine(root, "future")); store.Save(new TodoState()); store.Save(new TodoState());
        string future = File.ReadAllText(store.DataFilePath).Replace("\"Version\":" + TodoState.CurrentVersion, "\"Version\":99"); File.WriteAllText(store.DataFilePath, future, new UTF8Encoding(false));
        byte[] main = File.ReadAllBytes(store.DataFilePath), backup = File.ReadAllBytes(store.DataFilePath + ".bak");
        Throws<NotSupportedException>(delegate { store.Load(); });
        Assert(main.SequenceEqual(File.ReadAllBytes(store.DataFilePath)) && backup.SequenceEqual(File.ReadAllBytes(store.DataFilePath + ".bak")), "Future version altered files.");
        Assert(Directory.GetFiles(Path.GetDirectoryName(store.DataFilePath), "*.corrupt-*").Length == 0, "Future version archived as corruption.");
    }
    private static void Preview()
    {
        var w = new Writer(); var s = new TodoSession(w, new TodoState(), true, delegate { return clock; }); s.Add(Draft(Options(RecurrenceFrequency.Daily)));
        string id = Id(s); clock = clock.AddDays(2); s.ResolveMissedRecurrences(true); s.SetRecurringPaused(id, true); s.SetRecurringPaused(id, false); s.StopRecurringRule(id);
        Assert(w.Calls == 0 && s.Snapshot().Items.Count == 3, "Preview wrote files or failed memory commands.");
    }
    private sealed class Writer : ITodoStore
    {
        public int Calls; public bool Fail; public TodoState Last;
        public void Save(TodoState state) { Calls++; if (Fail) throw new IOException("simulated disk failure"); Last = state; }
    }
}
