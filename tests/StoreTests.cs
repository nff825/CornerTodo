using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using CornerTodo;

internal static class StoreTests
{
    private static int passed;
    private static string root;

    public static int Main()
    {
        // Keep test data independent of the source/build directory depth.
        root = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "CornerTodo-StoreTests-" + Guid.NewGuid().ToString("N")));
        Directory.CreateDirectory(root);
        try
        {
            Run("First launch has usable defaults without writing files", Defaults);
            Run("Unicode, timestamps, status and window settings survive restart", UnicodeRoundTrip);
            Run("Every successful replacement preserves the previous generation", BackupGenerations);
            Run("A locked destination cannot destroy the last saved data", FailedSavePreservesData);
            Run("Stale sessions cannot overwrite a new, edited or removed document", ConcurrentSessions);
            Run("A competing writer blocks publication and recovery preserves the good backup", WriterExclusion);
            Run("A corrupt main file is archived and recovered from backup", CorruptMainRecovery);
            Run("Invalid UTF-8 bytes are preserved and recover from backup", InvalidUtf8Recovery);
            Run("Unrecoverable JSON remains available and produces a warning", UnrecoverableJson);
            Run("Missing main data recovers the backup", MissingMainRecovery);
            Run("Missing settings use compatible defaults", SettingsCompatibility);
            Run("Optional edge auto-hide is disabled for old or malformed preferences without rewriting tasks", EdgeHideCompatibility);
            Run("Edge auto-hide saves and reloads independently of tasks and expanded geometry", EdgeHideRoundTrip);
            Run("Optional floating preferences default off and malformed values preserve valid data", FloatingCompatibility);
            Run("Display mode and independent expansion preferences survive restart without changing schema or tasks", FloatingRoundTrip);
            Run("Semantically invalid tasks are preserved rather than discarded", InvalidTaskIsNotDropped);
            Run("Date-only and exact-time overdue boundaries are correct", DeadlineBoundaries);
            Run("Pending order uses the effective deadline; completed order uses completion time", Ordering);
            Run("Complete, restart, reopen, restart preserves task identity and date", CompleteAndReopen);
            Run("Due labels include only the time the user supplied", DueLabels);
            Run("Long tasks grow only in their last 24 hours and accelerate toward the deadline", LongTaskCurve);
            Run("A five-minute task grows across its original five-minute interval", ShortTaskCurve);
            Run("Six-hour urgent and overdue counts never overlap", AttentionCounts);
            Run("Overdue attention persists until completion and returns when reopened", PersistentOverdue);
            Run("Expansion uses only the top three contributions and stays bounded", ExpansionAggregation);
            Run("Invalid scheduling intervals remain finite before and after the deadline", InvalidSchedulingWindow);
            Run("Attention labels match remaining, overdue and completed states", AttentionLabels);
            Run("Original version-one files migrate without corruption or resetting scheduling", LegacyAttentionCompatibility);
            Run("Actual rescheduling resets progress while text and completion changes preserve it", ScheduleAndStateChanges);
            Run("Date-only attention uses next midnight, including after a reschedule", DateOnlyAttention);
            Run("Restart preserves timing, auto-expand preference and manual geometry without drift", AttentionRestartStability);
            Run("New users get independent readable light appearance defaults", AppearanceDefaults);
            Run("Old files retain their original appearance, even without Settings", LegacyAppearanceMigration);
            Run("Appearance fields save independently without changing task dates or identity", AppearanceRoundTrip);
            Run("Invalid optional appearance data cannot discard valid tasks", InvalidAppearanceRecovery);
            Run("Saving invalid appearance normalizes only the affected fields", InvalidAppearanceSave);
            Run("Opaque and fully transparent background endpoints survive restart", AppearanceTransparencyEndpoints);
            Run("Cloning and normalization isolate live appearance from draft edits", AppearanceCloneIsolation);
            Run("Optional text scale defaults independently and accepts supported saved values", TextScaleReadCompatibility);
            Run("Panel title is visible by default, tolerates invalid input and round-trips independently", PanelTitlePersistence);
            Run("Optional header controls default safely and survive restarting", HeaderOptionsPersistence);
            Run("Text scale saves with existing data version and repairs invalid fields independently", TextScalePersistence);
            Run("Legacy importance defaults false and migrates to the current schema only on save", ImportanceCompatibility);
            Run("Quadrant thresholds and independent importance persist and repair optional fields", QuadrantPersistence);
            Run("Version-one files load optional task fields without rewriting or losing data", TaskDetailsMigration);
            Run("Notes, priority and sort preference survive restart and clearing notes", TaskDetailsRoundTrip);
            Run("Invalid optional ranks fall back and malformed note content is preserved for recovery", TaskDetailsReadPolicy);
            Run("Invalid in-memory ranks are rejected before replacing the saved generation", InvalidRankSave);
            Run("Priority sorting is optional, deterministic and does not affect completion history", PriorityOrdering);
            Run("Time progress follows each full 3-, 5- and 30-day interval linearly", FullIntervalProgress);
            Run("Time progress handles date-only, UTC, overdue and invalid scheduling bounds", TimeProgressBoundaries);
            Run("Optional deadlines survive mixed-task restart without fake dates", OptionalDeadlineRoundTrip);
            Run("Version-one documents migrate in memory only and save explicitly as version two", OptionalDeadlineMigration);
            Run("Unscheduled tasks never contribute urgency, time progress or attention statistics", OptionalDeadlineAttention);
            Run("Both sort modes distinguish undated tasks and preserve stable creation ordering", OptionalDeadlineOrdering);
            Run("Contradictory optional deadline data is preserved and rejected before replacing saved data", OptionalDeadlineValidation);
            Run("Future schema documents fail without archiving or restoring an older backup", FutureSchemaProtection);
            Console.WriteLine("PASS: " + passed + " tests");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("FAIL: " + error);
            return 1;
        }
        finally
        {
            // Delete only the unique directory created by this test in Temp.
            string tempPrefix = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            try {
                if (root.StartsWith(tempPrefix, StringComparison.OrdinalIgnoreCase) &&
                    Path.GetFileName(root).StartsWith("CornerTodo-StoreTests-", StringComparison.Ordinal))
                    Directory.Delete(root, true);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static void Run(string name, Action test)
    {
        test();
        passed++;
        Console.WriteLine("  OK " + name);
    }

    private static TodoStore Store(string name) { return new TodoStore(Path.Combine(root, name)); }
    private static TodoItem Item(string id, DateTime due, bool hasTime)
    {
        return new TodoItem { Id = id, Text = "待办 " + id, CreatedAt = new DateTime(2026, 10, 20, 9, 0, 0), DueDate = due, HasTime = hasTime };
    }
    private static TodoState State(string text)
    {
        TodoState state = new TodoState();
        TodoItem item = Item("stable-id", new DateTime(2026, 10, 21), false);
        item.Text = text;
        state.Items.Add(item);
        return state;
    }

    private static void Defaults()
    {
        TodoStore store = Store("first-run");
        TodoState state = store.Load();
        Assert(state.Version == TodoState.CurrentVersion && state.Items.Count == 0, "Default state is invalid.");
        Assert(state.Settings.Width == 430 && state.Settings.Height == 475 && !state.Settings.Collapsed, "Default geometry is invalid.");
        Assert(state.Settings.Left == null && state.Settings.Top == null, "First-run position should be unset.");
        Assert(!state.Settings.EdgeAutoHide, "Edge auto-hide must be opt-in on first launch.");
        Assert(store.LoadWarning == null && !File.Exists(store.DataFilePath), "First load should not write data or warn.");
    }

    private static void UnicodeRoundTrip()
    {
        TodoStore store = Store("unicode");
        TodoState state = State("联系小王：提交测量报告 📌\n第二行\t\"引用\" \\ 路径");
        TodoItem item = state.Items[0];
        item.CreatedAt = new DateTime(2026, 10, 20, 18, 20, 30, DateTimeKind.Local).AddTicks(1234);
        item.DueDate = new DateTime(2026, 11, 1, 0, 15, 0, DateTimeKind.Unspecified);
        item.HasTime = true;
        item.IsCompleted = true;
        item.CompletedAt = new DateTime(2026, 10, 20, 18, 30, 0, DateTimeKind.Utc);
        state.Settings.Left = -1280.5;
        state.Settings.Top = 12.25;
        state.Settings.Width = 456.5;
        state.Settings.Height = 610.75;
        state.Settings.CompletedCollapsed = true;
        state.Settings.Collapsed = true;
        store.Save(state);
        TodoStore restarted = new TodoStore(Path.GetDirectoryName(store.DataFilePath));
        TodoState loaded = restarted.Load();
        TodoItem actual = loaded.Items.Single();
        Assert(actual.Text == item.Text && actual.Id == item.Id, "Unicode text or identity changed.");
        Assert(actual.CreatedAt == item.CreatedAt && actual.CreatedAt.Kind == item.CreatedAt.Kind, "Creation timestamp or kind changed.");
        Assert(actual.DueDate == item.DueDate && actual.DueDate.Kind == item.DueDate.Kind, "Wall-clock due date changed.");
        Assert(actual.CompletedAt == item.CompletedAt && actual.CompletedAt.Value.Kind == DateTimeKind.Utc && actual.IsCompleted, "Completion state changed.");
        Assert(loaded.Settings.Left == -1280.5 && loaded.Settings.Top == 12.25 && loaded.Settings.Width == 456.5 && loaded.Settings.Height == 610.75 && loaded.Settings.CompletedCollapsed && loaded.Settings.Collapsed, "Window settings changed.");
        Assert(restarted.LoadWarning == null, "Valid data should not warn.");
    }

    private static void BackupGenerations()
    {
        TodoStore store = Store("backup-generations");
        store.Save(State("第一版"));
        store.Save(State("第二版"));
        store.Save(State("第三版"));
        Assert(store.Load().Items[0].Text == "第三版", "Newest state was not saved.");
        File.Delete(store.DataFilePath);
        Assert(store.Load().Items[0].Text == "第二版", "Backup did not retain the previous generation.");
        Assert(!String.IsNullOrEmpty(store.LoadWarning), "Backup recovery must be visible.");
    }

    private static void FailedSavePreservesData()
    {
        TodoStore store = Store("failed-save");
        store.Save(State("原始资料"));
        byte[] original = File.ReadAllBytes(store.DataFilePath);
        bool failed = false;
        using (FileStream blocker = new FileStream(store.DataFilePath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            try { store.Save(State("未成功的新资料")); }
            catch (IOException) { failed = true; }
            catch (UnauthorizedAccessException) { failed = true; }
        }
        Assert(failed, "The real destination lock did not trigger a write failure.");
        Assert(original.SequenceEqual(File.ReadAllBytes(store.DataFilePath)), "Failed save modified the original bytes.");
        Assert(store.Load().Items[0].Text == "原始资料", "Failed save lost the original task.");
        Assert(Directory.GetFiles(Path.GetDirectoryName(store.DataFilePath), ".todos-*.tmp").Length == 0, "Failed save left a partial temporary file.");
    }

    private static void ConcurrentSessions()
    {
        TodoStore first = Store("shared"), other = Store("shared");
        TodoState stale = other.Load();
        first.Save(State("初稿"));
        stale.Settings.AlwaysOnTop = true;
        ExpectConflict(other, stale);
        Assert(!File.Exists(first.DataFilePath + ".bak") && other.Load().Items.Single().Text == "初稿",
            "Saving settings from an empty session replaced the first writer's tasks.");

        TodoState loaded = other.Load();
        DateTime stamp = File.GetLastWriteTimeUtc(first.DataFilePath);
        first.Save(State("新稿"));
        File.SetLastWriteTimeUtc(first.DataFilePath, stamp);
        byte[] current = File.ReadAllBytes(first.DataFilePath), previous = File.ReadAllBytes(first.DataFilePath + ".bak");
        Assert(current.Length == previous.Length, "The concurrency fixture should have equal-length documents.");
        ExpectConflict(other, loaded);
        Assert(current.SequenceEqual(File.ReadAllBytes(first.DataFilePath)) &&
            previous.SequenceEqual(File.ReadAllBytes(first.DataFilePath + ".bak")), "Conflict changed the main or backup.");
        loaded = other.Load();
        loaded.Items.Single().Text = "重新打开后保存";
        other.Save(loaded);
        Assert(first.Load().Items.Single().Text == "重新打开后保存", "Reload did not reset the baseline.");
        File.Delete(first.DataFilePath);
        ExpectConflict(first, loaded);
        Assert(!File.Exists(first.DataFilePath), "A stale session recreated a deleted main.");
    }

    private static void ExpectConflict(TodoStore store, TodoState state)
    {
        try { store.Save(state); }
        catch (IOException error) { if (error.Message.Contains("未覆盖")) return; throw; }
        throw new Exception("Expected the stale save to be refused.");
    }

    private static void WriterExclusion()
    {
        TodoStore store = Store("writer-lock");
        store.Save(State("健康备份"));
        byte[] healthy = File.ReadAllBytes(store.DataFilePath);
        store.Save(State("下一版"));
        string directory = Path.GetDirectoryName(store.DataFilePath);
        File.WriteAllText(store.DataFilePath, "broken");
        TodoState recovered;
        using (TodoStore.AcquireWriter(directory))
        {
            recovered = store.Load();
            Assert(recovered.Items.Single().Text == "健康备份" && File.ReadAllText(store.DataFilePath) == "broken",
                "Automatic repair ignored the active writer.");
        }
        recovered.Items.Single().Text = "保留备份";
        store.Save(recovered);
        Assert(healthy.SequenceEqual(File.ReadAllBytes(store.DataFilePath + ".bak")),
            "A later successful retry rotated damaged bytes over the good backup.");
        Assert(store.Load().Items.Single().Text == "保留备份" && Directory.GetFiles(directory, ".todos*").Length == 0,
            "Retry did not commit or left temporary files behind.");
    }

    private static void CorruptMainRecovery()
    {
        TodoStore store = Store("corrupt-main");
        store.Save(State("安全备份"));
        store.Save(State("最新资料"));
        const string broken = "{\"Items\":[损坏";
        File.WriteAllText(store.DataFilePath, broken, Encoding.UTF8);
        TodoState recovered = store.Load();
        Assert(recovered.Items.Single().Text == "安全备份", "Valid backup was not recovered.");
        Assert(!String.IsNullOrEmpty(store.LoadWarning), "Corruption was silent.");
        string[] preserved = Directory.GetFiles(Path.GetDirectoryName(store.DataFilePath), "todos.json.corrupt-*");
        Assert(preserved.Length == 1 && File.ReadAllText(preserved[0], Encoding.UTF8) == broken, "Corrupt input was not preserved verbatim.");
        Assert(store.Load().Items[0].Text == "安全备份" && store.LoadWarning == null, "Recovered main data did not survive the next load.");
    }

    private static void UnrecoverableJson()
    {
        TodoStore store = Store("unrecoverable");
        Directory.CreateDirectory(Path.GetDirectoryName(store.DataFilePath));
        const string broken = "[无法读取的原始待办";
        File.WriteAllText(store.DataFilePath, broken, Encoding.UTF8);
        File.WriteAllText(store.DataFilePath + ".bak", "broken backup", Encoding.UTF8);
        Assert(store.Load().Items.Count == 0, "Unrecoverable data should yield a usable empty state.");
        Assert(!String.IsNullOrEmpty(store.LoadWarning), "Both corrupt files were silently lost.");
        string[] preserved = Directory.GetFiles(Path.GetDirectoryName(store.DataFilePath), "*.corrupt-*");
        Assert(preserved.Length == 2, "Not all damaged inputs were archived.");
        bool blocked = false;
        try { store.Save(State("重新添加")); } catch (InvalidOperationException) { blocked = true; }
        Assert(blocked && store.RecoveryRequired && File.ReadAllText(store.DataFilePath, Encoding.UTF8) == broken &&
            File.ReadAllText(store.DataFilePath + ".bak", Encoding.UTF8) == "broken backup", "An implicit save replaced damaged originals.");
        Assert(preserved.Any(path => File.ReadAllText(path, Encoding.UTF8) == broken), "Recovery did not preserve the damaged original.");
    }

    private static void InvalidUtf8Recovery()
    {
        TodoStore store = Store("invalid-utf8");
        store.Save(State("可以恢复的备份"));
        store.Save(State("第二份资料"));
        byte[] broken = new byte[] { 0x7B, 0x22, 0xC3, 0x28, 0x22, 0x7D };
        File.WriteAllBytes(store.DataFilePath, broken);
        Assert(store.Load().Items.Single().Text == "可以恢复的备份", "Malformed UTF-8 prevented backup recovery.");
        string preserved = Directory.GetFiles(Path.GetDirectoryName(store.DataFilePath), "todos.json.corrupt-*").Single();
        Assert(File.ReadAllBytes(preserved).SequenceEqual(broken) && !String.IsNullOrEmpty(store.LoadWarning), "Malformed bytes were not preserved or announced.");
    }

    private static void MissingMainRecovery()
    {
        TodoStore store = Store("missing-main");
        store.Save(State("前一版"));
        store.Save(State("最后一版"));
        File.Delete(store.DataFilePath);
        Assert(store.Load().Items.Single().Text == "前一版", "Missing main did not recover its backup.");
        Assert(File.Exists(store.DataFilePath) && !String.IsNullOrEmpty(store.LoadWarning), "Recovery was not materialized or announced.");
    }

    private static void SettingsCompatibility()
    {
        TodoStore store = Store("settings-compatibility");
        Directory.CreateDirectory(Path.GetDirectoryName(store.DataFilePath));
        File.WriteAllText(store.DataFilePath, "{\"Items\":[],\"Settings\":{\"Left\":-400,\"Top\":20}}", Encoding.UTF8);
        TodoState state = store.Load();
        Assert(state.Version == TodoState.CurrentVersion && state.Settings.Width == 430 && state.Settings.Height == 475 && !state.Settings.Collapsed, "Missing optional fields did not use defaults.");
        Assert(state.Settings.Left == -400 && state.Settings.Top == 20 && store.LoadWarning == null, "Existing optional settings were not preserved.");
        Assert(!state.Settings.EdgeAutoHide, "An older settings document silently enabled edge auto-hide.");
    }

    private static void FloatingCompatibility()
    {
        string[] values = { null, "false", "true", "null", "\"true\"", "1", "[]", "{}" };
        for (int i = 0; i < values.Length; i++)
        {
            TodoStore store = Store("floating-compatibility-" + i);
            Directory.CreateDirectory(Path.GetDirectoryName(store.DataFilePath));
            string settings = "{\"AutoExpand\":false,\"EdgeAutoHide\":true"
                + (values[i] == null ? "" : ",\"AlwaysOnTop\":" + values[i] + ",\"FloatingAutoExpand\":" + values[i]) + "}";
            string json = AppearanceDocument(settings).Replace("\"Version\":1", "\"Version\":3");
            File.WriteAllText(store.DataFilePath, json, Encoding.UTF8);
            byte[] before = File.ReadAllBytes(store.DataFilePath);
            TodoState loaded = store.Load();
            Assert(loaded.Settings.AlwaysOnTop == (values[i] == "true") && loaded.Settings.FloatingAutoExpand == (values[i] == "true"),
                "An old or malformed display preference was unexpectedly enabled, or an enabled value was lost.");
            Assert(!loaded.Settings.AutoExpand && loaded.Settings.EdgeAutoHide, "Floating defaults changed existing desktop or edge preferences.");
            AssertAppearanceTask(loaded);
            Assert(store.LoadWarning == null && before.SequenceEqual(File.ReadAllBytes(store.DataFilePath)), "Loading optional settings rewrote or damaged saved tasks.");
        }
        var defaults = new WidgetSettings();
        Assert(!defaults.AlwaysOnTop && !defaults.FloatingAutoExpand && defaults.AutoExpand && defaults.EffectiveAutoExpand,
            "Fresh users no longer start in desktop mode with only desktop expansion enabled.");
    }

    private static void FloatingRoundTrip()
    {
        TodoStore store = Store("floating-round-trip");
        TodoState state = State("窗口切换不能改变事项");
        state.Settings.Left = 111.25; state.Settings.Top = 55.75;
        state.Settings.Width = 490; state.Settings.Height = 610;
        state.Settings.EdgeAutoHide = true;
        foreach (bool floating in new[] { false, true })
        foreach (bool desktopExpansion in new[] { false, true })
        foreach (bool floatingExpansion in new[] { false, true })
        {
            state.Settings.AlwaysOnTop = floating; state.Settings.AutoExpand = desktopExpansion;
            state.Settings.FloatingAutoExpand = floatingExpansion;
            store.Save(state);
            TodoState loaded = new TodoStore(Path.GetDirectoryName(store.DataFilePath)).Load();
            Assert(loaded.Version == TodoState.CurrentVersion && loaded.Settings.AlwaysOnTop == floating && loaded.Settings.AutoExpand == desktopExpansion
                && loaded.Settings.FloatingAutoExpand == floatingExpansion && loaded.Settings.EffectiveAutoExpand == (floating ? floatingExpansion : desktopExpansion),
                "Restart lost a display preference or mixed the desktop and floating expansion switches.");
            Assert(loaded.Items.Single().Id == state.Items.Single().Id && loaded.Items.Single().DueDate == state.Items.Single().DueDate
                && loaded.Settings.Left == 111.25 && loaded.Settings.Top == 55.75 && loaded.Settings.Width == 490 && loaded.Settings.Height == 610
                && loaded.Settings.EdgeAutoHide, "Display persistence changed tasks, timing, baseline geometry or edge settings.");
            Assert(!File.ReadAllText(store.DataFilePath).Contains("EffectiveAutoExpand"), "A derived display preference was persisted as independent state.");
        }
    }

    private static void EdgeHideCompatibility()
    {
        string[] values = { null, "false", "true", "null", "\"true\"", "1", "[]", "{}" };
        for (int i = 0; i < values.Length; i++)
        {
            TodoStore store = Store("edge-hide-compatibility-" + i);
            Directory.CreateDirectory(Path.GetDirectoryName(store.DataFilePath));
            string settings = "{\"Left\":12.25,\"Top\":55.75,\"Width\":460,\"Height\":530,\"AutoExpand\":false,\"SortMode\":1"
                + (values[i] == null ? "" : ",\"EdgeAutoHide\":" + values[i]) + "}";
            string json = AppearanceDocument(settings);
            File.WriteAllText(store.DataFilePath, json, Encoding.UTF8);
            byte[] original = File.ReadAllBytes(store.DataFilePath);
            TodoState loaded = store.Load();
            Assert(loaded.Settings.EdgeAutoHide == (values[i] == "true"), "Missing or malformed display preference was enabled, or true was lost.");
            Assert(loaded.Settings.Width == 460 && loaded.Settings.Height == 530 && loaded.Settings.Left == 12.25
                && loaded.Settings.Top == 55.75 && !loaded.Settings.AutoExpand && loaded.Settings.SortMode == TaskSortMode.Priority,
                "Reading edge auto-hide changed unrelated preferences or expanded geometry.");
            AssertAppearanceTask(loaded);
            Assert(store.LoadWarning == null, "An optional edge preference marked valid tasks as damaged.");
            Assert(original.SequenceEqual(File.ReadAllBytes(store.DataFilePath)), "Loading an edge preference rewrote the saved document.");
            Assert(Directory.GetFiles(Path.GetDirectoryName(store.DataFilePath), "*.corrupt-*").Length == 0, "Valid tasks were unnecessarily archived as corrupt.");
        }
    }

    private static void EdgeHideRoundTrip()
    {
        TodoStore store = Store("edge-hide-round-trip");
        TodoState state = State("贴边开关不能修改任务内容");
        state.Items[0].Notes = "保留备注\n第二行"; state.Items[0].Priority = TaskPriority.High;
        state.Items[0].DeadlineSetAt = state.Items[0].CreatedAt.AddHours(1).AddTicks(1234);
        state.Settings.Left = 111.25; state.Settings.Top = 55.75;
        state.Settings.Width = 490; state.Settings.Height = 610;
        state.Settings.SortMode = TaskSortMode.Priority; state.Settings.Appearance = AppearanceSettings.CreateDark();
        foreach (bool enabled in new[] { true, false, true })
        {
            state.Settings.EdgeAutoHide = enabled;
            store.Save(state);
            var restarted = new TodoStore(Path.GetDirectoryName(store.DataFilePath));
            TodoState loaded = restarted.Load(); TodoItem item = loaded.Items.Single();
            Assert(loaded.Settings.EdgeAutoHide == enabled && restarted.LoadWarning == null, "The selected edge auto-hide preference did not survive restart.");
            Assert(loaded.Settings.Left == 111.25 && loaded.Settings.Top == 55.75 && loaded.Settings.Width == 490
                && loaded.Settings.Height == 610 && loaded.Settings.AutoExpand && !loaded.Settings.Collapsed
                && loaded.Settings.SortMode == TaskSortMode.Priority && loaded.Settings.Appearance.Matches(state.Settings.Appearance),
                "Saving auto-hide replaced expanded geometry or other settings.");
            Assert(item.Id == state.Items[0].Id && item.Text == state.Items[0].Text && item.Notes == state.Items[0].Notes
                && item.Priority == TaskPriority.High && item.CreatedAt == state.Items[0].CreatedAt && item.DueDate == state.Items[0].DueDate
                && item.DeadlineSetAt == state.Items[0].DeadlineSetAt && !item.IsCompleted && !item.HasTime,
                "Changing edge auto-hide altered task details, status or scheduling.");
            string saved = File.ReadAllText(store.DataFilePath, Encoding.UTF8);
            Assert(saved.Contains("\"EdgeAutoHide\":" + (enabled ? "true" : "false")), "The persisted preference was not a JSON Boolean.");
            Assert(!saved.Contains("\"EdgeHidden\"") && !saved.Contains("\"Docked\""), "Transient capsule state leaked into persisted settings.");
        }
    }

    private static void InvalidTaskIsNotDropped()
    {
        TodoStore store = Store("invalid-task");
        Directory.CreateDirectory(Path.GetDirectoryName(store.DataFilePath));
        string json = "{\"Version\":1,\"Items\":[{\"Id\":\"missing-due\",\"Text\":\"不能静默删除\",\"CreatedAt\":\"2026-10-20T09:00:00.0000000\"}]}";
        File.WriteAllText(store.DataFilePath, json, Encoding.UTF8);
        store.Load();
        Assert(!String.IsNullOrEmpty(store.LoadWarning), "Malformed task was silently discarded.");
        string preserved = Directory.GetFiles(Path.GetDirectoryName(store.DataFilePath), "todos.json.corrupt-*").Single();
        Assert(File.ReadAllText(preserved, Encoding.UTF8) == json, "Semantically invalid source was not preserved.");
    }

    private static void DeadlineBoundaries()
    {
        TodoItem day = Item("day", new DateTime(2026, 10, 20, 13, 14, 15), false);
        Assert(TodoRules.Deadline(day) == new DateTime(2026, 10, 21), "Date-only deadline is not next midnight.");
        Assert(!TodoRules.IsOverdue(day, new DateTime(2026, 10, 20, 23, 59, 59).AddTicks(9999999)), "Date-only task became overdue before its day ended.");
        Assert(TodoRules.IsOverdue(day, new DateTime(2026, 10, 21)), "Date-only task should be overdue at next midnight.");
        TodoItem timed = Item("time", new DateTime(2026, 10, 20, 15, 30, 0), true);
        Assert(!TodoRules.IsOverdue(timed, timed.DueDate.AddTicks(-1)) && TodoRules.IsOverdue(timed, timed.DueDate), "Exact-time deadline boundary is incorrect.");
        timed.IsCompleted = true;
        Assert(!TodoRules.IsOverdue(timed, timed.DueDate.AddYears(1)), "Completed task should not be overdue.");
    }

    private static void Ordering()
    {
        TodoState state = new TodoState();
        TodoItem tomorrowMorning = Item("tomorrow", new DateTime(2026, 10, 21, 8, 0, 0), true);
        TodoItem allDay = Item("all-day", new DateTime(2026, 10, 20), false);
        TodoItem tonight = Item("tonight", new DateTime(2026, 10, 20, 20, 0, 0), true);
        TodoItem earlierCompletion = Item("done-first", new DateTime(2026, 10, 25), false);
        earlierCompletion.IsCompleted = true;
        earlierCompletion.CompletedAt = new DateTime(2026, 10, 20, 11, 0, 0);
        TodoItem laterCompletion = Item("done-last", new DateTime(2026, 10, 19), false);
        laterCompletion.IsCompleted = true;
        laterCompletion.CompletedAt = new DateTime(2026, 10, 20, 12, 0, 0);
        state.Items.AddRange(new[] { tomorrowMorning, earlierCompletion, allDay, laterCompletion, tonight });
        Assert(String.Join(",", TodoRules.Pending(state).Select(item => item.Id)) == "tonight,all-day,tomorrow", "Pending order ignored effective date-only deadline.");
        Assert(String.Join(",", TodoRules.Completed(state).Select(item => item.Id)) == "done-last,done-first", "Completed order ignored completion timestamp.");
    }

    private static void CompleteAndReopen()
    {
        TodoStore store = Store("state-transitions");
        TodoState state = State("可以完成和恢复");
        state.Items[0].IsCompleted = true;
        state.Items[0].CompletedAt = new DateTime(2026, 10, 20, 10, 30, 0);
        store.Save(state);
        state = store.Load();
        Assert(TodoRules.Completed(state).Count() == 1 && !TodoRules.Pending(state).Any(), "Completed state did not survive restart.");
        state.Items[0].IsCompleted = false;
        state.Items[0].CompletedAt = null;
        store.Save(state);
        state = store.Load();
        Assert(TodoRules.Pending(state).Single().Id == "stable-id" && state.Items[0].CompletedAt == null && state.Items[0].DueDate == new DateTime(2026, 10, 21), "Reopening changed identity, date or completion state.");
    }

    private static void DueLabels()
    {
        DateTime now = new DateTime(2026, 10, 20, 14, 0, 0);
        Assert(TodoRules.FormatDue(Item("today", now.Date, false), now) == "今天", "Date-only label contains unwanted time.");
        Assert(TodoRules.FormatDue(Item("tomorrow", new DateTime(2026, 10, 21, 9, 5, 0), true), now) == "明天 09:05", "Timed label lost the entered time.");
        Assert(TodoRules.FormatDue(Item("next-year", new DateTime(2027, 1, 1), false), now) == "2027年1月1日", "Cross-year label is ambiguous.");
    }

    private static void LongTaskCurve()
    {
        DateTime created = new DateTime(2026, 10, 1, 9, 0, 0);
        TodoItem item = Item("thirty-days", created.AddDays(30), true);
        item.CreatedAt = created;
        AssertNear(TodoRules.Urgency(item, created.AddDays(1)), 0, "A 30-day task enlarged the panel a month early.");
        AssertNear(TodoRules.Urgency(item, item.DueDate.AddHours(-24)), 0, "The 24-hour growth window starts at zero.");
        AssertNear(TodoRules.Urgency(item, item.DueDate.AddHours(-12)), 0.25, "The halfway growth point is incorrect.");
        AssertNear(TodoRules.Urgency(item, item.DueDate.AddHours(-6)), 0.5625, "Quadratic growth should accelerate near the deadline.");
        double previous = 0;
        for (int hour = 24; hour >= 0; hour--)
        {
            double actual = TodoRules.Urgency(item, item.DueDate.AddHours(-hour));
            Assert(actual >= previous && actual >= 0 && actual <= 1, "An unchanged deadline grew backward or outside its bounds.");
            previous = actual;
        }
    }

    private static void ShortTaskCurve()
    {
        DateTime created = new DateTime(2026, 10, 20, 14, 0, 0);
        TodoItem item = Item("five-minutes", created.AddMinutes(5), true);
        item.CreatedAt = created;
        Assert(TodoRules.IsUrgent(item, created), "A newly created five-minute task should be urgent immediately.");
        AssertNear(TodoRules.Urgency(item, created), 0, "A new short task immediately jumped to full expansion.");
        AssertNear(TodoRules.Urgency(item, created.AddMinutes(1)), 0.04, "One minute into a five-minute task has the wrong progress.");
        AssertNear(TodoRules.Urgency(item, created.AddMinutes(2.5)), 0.25, "A short task did not use its fixed original interval.");
        AssertNear(TodoRules.Urgency(item, created.AddMinutes(4)), 0.64, "Short task progress did not accelerate.");
        AssertNear(TodoRules.Urgency(item, item.DueDate), 1, "A deadline reached its cutoff without full attention.");
    }

    private static void AttentionCounts()
    {
        DateTime now = new DateTime(2026, 10, 20, 14, 0, 0);
        TodoItem boundary = Item("six-hours", now.AddHours(6), true);
        TodoItem afterBoundary = Item("too-early", now.AddHours(6).AddTicks(1), true);
        TodoItem imminent = Item("one-tick-left", now.AddTicks(1), true);
        TodoItem cutoff = Item("exact-cutoff", now, true);
        TodoItem old = Item("old", now.AddDays(-2), true);
        TodoItem completed = Item("completed", now.AddMinutes(1), true);
        completed.IsCompleted = true;
        TodoState state = new TodoState { Items = new List<TodoItem> { boundary, afterBoundary, imminent, cutoff, old, completed } };
        Assert(TodoRules.IsUrgent(boundary, now) && !TodoRules.IsUrgent(afterBoundary, now), "The six-hour inclusive boundary is wrong.");
        Assert(TodoRules.OverdueCount(state, now) == 2 && TodoRules.UrgentCount(state, now) == 2, "Urgent and overdue counts are incorrect.");
        Assert(state.Items.All(item => !(TodoRules.IsUrgent(item, now) && TodoRules.IsOverdue(item, now))), "A task was counted in both attention groups.");
    }

    private static void PersistentOverdue()
    {
        DateTime due = new DateTime(2026, 10, 20, 14, 0, 0);
        TodoItem item = Item("persistent", due, true);
        item.DeadlineSetAt = due.AddHours(-1);
        AssertNear(TodoRules.Urgency(item, due.AddMinutes(1)), 1, "Freshly overdue task should demand maximum attention.");
        AssertNear(TodoRules.Urgency(item, due.AddYears(10)), 1, "Old overdue task incorrectly faded away.");
        item.IsCompleted = true;
        AssertNear(TodoRules.Urgency(item, due.AddYears(10)), 0, "Completed task still enlarges the panel.");
        item.IsCompleted = false;
        AssertNear(TodoRules.Urgency(item, due.AddYears(10)), 1, "Reopened overdue task lost its persistent attention.");
        Assert(item.DeadlineSetAt == due.AddHours(-1), "Completion changes reset the scheduling epoch.");
    }

    private static TodoItem ProgressItem(string id, DateTime now, double progress)
    {
        TodoItem item = Item(id, now.AddHours(24 * (1 - progress)), true);
        item.CreatedAt = item.DueDate.AddHours(-24);
        return item;
    }

    private static void ExpansionAggregation()
    {
        DateTime now = new DateTime(2026, 10, 20, 14, 0, 0);
        TodoState state = new TodoState();
        state.Items.AddRange(new[] { ProgressItem("strong", now, 0.8), ProgressItem("second", now, 0.6), ProgressItem("third", now, 0.4) });
        AssertNear(TodoRules.Expansion(state, now), 0.702, "The top-three contributions have incorrect weights.");
        for (int i = 0; i < 100; i++) state.Items.Add(ProgressItem("ordinary-" + i, now, 0.3));
        AssertNear(TodoRules.Expansion(state, now), 0.702, "Adding many lower-priority tasks accumulated unbounded growth.");
        TodoItem done = Item("completed-overdue", now.AddDays(-10), true); done.IsCompleted = true;
        state.Items.Add(done);
        AssertNear(TodoRules.Expansion(state, now), 0.702, "Completed overdue tasks still contribute to expansion.");
        state.Items = new List<TodoItem> { ProgressItem("a", now, 0.95), ProgressItem("b", now, 0.95), ProgressItem("c", now, 0.95) };
        AssertNear(TodoRules.Expansion(state, now), 1, "Combined attention exceeded or did not reach its cap.");
        state.Items = new List<TodoItem> { Item("one-overdue", now.AddTicks(-1), true) };
        AssertNear(TodoRules.Expansion(state, now), 1, "A single overdue task must reach the hard cap.");
        AssertNear(TodoRules.Expansion(new TodoState(), now), 0, "An empty panel should not grow.");
    }

    private static void InvalidSchedulingWindow()
    {
        DateTime due = new DateTime(2026, 10, 20, 14, 0, 0);
        TodoItem item = Item("invalid-interval", due, true);
        item.DeadlineSetAt = due;
        AssertNear(TodoRules.Urgency(item, due.AddMinutes(-1)), 0, "Zero window caused premature growth.");
        item.DeadlineSetAt = due.AddHours(1);
        AssertNear(TodoRules.Urgency(item, due.AddMinutes(-1)), 0, "Negative window caused growth or NaN.");
        AssertNear(TodoRules.Urgency(item, due), 1, "An invalid scheduling interval suppressed a genuinely overdue task.");
        item.DeadlineSetAt = due.AddHours(-1);
        AssertNear(TodoRules.Urgency(item, due.AddHours(-2)), 0, "Clock movement before the scheduling epoch produced negative growth.");
        AssertNear(TodoRules.Urgency(null, due), 0, "Null task produced an invalid contribution.");
    }

    private static void AttentionLabels()
    {
        DateTime now = new DateTime(2026, 10, 20, 14, 0, 0);
        TodoItem item = Item("label", now.AddHours(7), true);
        Assert(TodoRules.FormatAttention(item, now) == TodoRules.FormatDue(item, now), "Nonurgent task has an attention suffix.");
        item.DueDate = now.AddMinutes(90);
        Assert(TodoRules.FormatAttention(item, now) == "今天 15:30 · 剩余1小时30分钟", "Remaining hours and minutes are ambiguous.");
        item.DueDate = now.AddSeconds(20);
        Assert(TodoRules.FormatAttention(item, now).EndsWith(" · 剩余不足1分钟"), "An unfinished task showed zero remaining minutes.");
        item.DueDate = now.AddMinutes(-15);
        Assert(TodoRules.FormatAttention(item, now).EndsWith(" · 已逾期15分钟"), "Overdue minute label is incorrect.");
        item.DueDate = now.AddHours(-2);
        Assert(TodoRules.FormatAttention(item, now).EndsWith(" · 已逾期2小时"), "Overdue hour label is incorrect.");
        item.DueDate = now.AddDays(-2);
        Assert(TodoRules.FormatAttention(item, now).EndsWith(" · 已逾期2天"), "Overdue day label is incorrect.");
        item.IsCompleted = true;
        Assert(TodoRules.FormatAttention(item, now) == TodoRules.FormatDue(item, now), "Completed task retained its overdue suffix.");
    }

    private static void LegacyAttentionCompatibility()
    {
        TodoStore store = Store("legacy-attention");
        Directory.CreateDirectory(Path.GetDirectoryName(store.DataFilePath));
        string original = "{\"Version\":1,\"Items\":[{\"Id\":\"old-task\",\"Text\":\"旧版任务\",\"CreatedAt\":\"2026-10-20T12:00:00.0000000\",\"DueDate\":\"2026-10-20T14:00:00.0000000\",\"HasTime\":true}],\"Settings\":{\"Width\":460,\"Height\":530}}";
        File.WriteAllText(store.DataFilePath, original, Encoding.UTF8);
        TodoState state = store.Load();
        DateTime now = new DateTime(2026, 10, 20, 13, 0, 0);
        Assert(store.LoadWarning == null && state.Version == TodoState.CurrentVersion && state.Items.Count == 1, "Original schema-version-one data was mistaken for corruption.");
        Assert(state.Items[0].DeadlineSetAt == null && state.Settings.AutoExpand, "New optional fields did not use compatible defaults.");
        AssertNear(TodoRules.Urgency(state.Items[0], now), 0.25, "Missing scheduling timestamp did not fall back to CreatedAt.");
        store.Save(state);
        state = new TodoStore(Path.GetDirectoryName(store.DataFilePath)).Load();
        Assert(state.Items[0].DeadlineSetAt == null && state.Settings.Width == 460 && state.Settings.Height == 530, "Migrating optional fields changed manual geometry or the legacy epoch.");
        AssertNear(TodoRules.Expansion(state, now), 0.25, "Migration changed existing task attention.");
        Assert(Directory.GetFiles(Path.GetDirectoryName(store.DataFilePath), "*.corrupt-*").Length == 0, "A valid old file was archived as damaged.");
    }

    private static void ScheduleAndStateChanges()
    {
        TodoStore store = Store("schedule-state-changes");
        DateTime scheduled = new DateTime(2026, 10, 20, 14, 0, 0);
        TodoItem item = Item("rescheduled", scheduled.AddHours(1), true);
        item.CreatedAt = scheduled.AddDays(-30);
        Assert(TodoRules.Urgency(item, scheduled) > 0.9, "A long-standing near-due task should already demand attention.");
        item.DeadlineSetAt = scheduled;
        AssertNear(TodoRules.Urgency(item, scheduled), 0, "Actual rescheduling did not begin a new short growth interval.");
        TodoState state = new TodoState { Items = new List<TodoItem> { item } };
        store.Save(state);
        DateTime now = scheduled.AddMinutes(30);
        state = store.Load();
        state.Items[0].Text = "只修改文字，继续原来的时钟";
        store.Save(state);
        state = store.Load();
        AssertNear(TodoRules.Urgency(state.Items[0], now), 0.25, "Text editing restarted attention progress.");
        state.Items[0].IsCompleted = true; state.Items[0].CompletedAt = now;
        store.Save(state);
        state = store.Load();
        AssertNear(TodoRules.Expansion(state, now), 0, "Completion did not release automatic expansion.");
        state.Items[0].IsCompleted = false; state.Items[0].CompletedAt = null;
        store.Save(state);
        state = store.Load();
        Assert(state.Items[0].DeadlineSetAt == scheduled && state.Items[0].CreatedAt == scheduled.AddDays(-30), "Restoring a task rewrote its scheduling timestamps.");
        AssertNear(TodoRules.Urgency(state.Items[0], now), 0.25, "Restoring a pending task restarted or advanced the original interval.");
    }

    private static void DateOnlyAttention()
    {
        DateTime scheduled = new DateTime(2026, 10, 20, 20, 0, 0);
        TodoItem item = Item("date-only-attention", scheduled.Date, false);
        item.DeadlineSetAt = scheduled;
        DateTime midnight = new DateTime(2026, 10, 21);
        AssertNear(TodoRules.Urgency(item, scheduled), 0, "A date-only reschedule started from the stored midnight instead of the following midnight.");
        AssertNear(TodoRules.Urgency(item, scheduled.AddHours(2)), 0.25, "Date-only growth used the wrong duration.");
        Assert(TodoRules.IsUrgent(item, midnight.AddTicks(-1)) && !TodoRules.IsOverdue(item, midnight.AddTicks(-1)), "Date-only task became overdue before its calendar day ended.");
        Assert(!TodoRules.IsUrgent(item, midnight) && TodoRules.IsOverdue(item, midnight), "The midnight boundary was counted twice or missed.");
        AssertNear(TodoRules.Urgency(item, midnight), 1, "Date-only task did not reach maximum at next midnight.");
        item.DueDate = scheduled.Date.AddDays(1);
        item.DeadlineSetAt = midnight;
        Assert(TodoRules.Deadline(item) == midnight.AddDays(1), "Moving a date-only deadline changed its calendar meaning.");
        AssertNear(TodoRules.Urgency(item, midnight), 0, "A next-day reschedule did not reset its scheduling epoch.");
        AssertNear(TodoRules.Urgency(item, midnight.AddHours(12)), 0.25, "Rescheduled date-only growth did not use its new interval.");
    }

    private static void AttentionRestartStability()
    {
        TodoStore store = Store("attention-restart");
        DateTime scheduled = new DateTime(2026, 10, 20, 14, 0, 0, DateTimeKind.Local).AddTicks(1234);
        TodoItem item = Item("stable-attention", scheduled.AddHours(1), true);
        item.DeadlineSetAt = scheduled;
        TodoState state = new TodoState { Items = new List<TodoItem> { item } };
        state.Settings.AutoExpand = false;
        state.Settings.Width = 456.5; state.Settings.Height = 610.75;
        state.Settings.Left = -1280.5; state.Settings.Top = 12.25;
        store.Save(state);
        for (int restart = 0; restart < 5; restart++)
        {
            store = new TodoStore(Path.GetDirectoryName(store.DataFilePath));
            state = store.Load();
            Assert(state.Items[0].DeadlineSetAt == scheduled && state.Items[0].DeadlineSetAt.Value.Kind == DateTimeKind.Local, "Restart changed the fixed epoch or its DateTime kind.");
            AssertNear(TodoRules.Expansion(state, scheduled.AddMinutes(30)), 0.25, "Restart or disabling auto expansion changed the task's urgency calculation.");
            TodoRules.Expansion(state, scheduled.AddYears(2));
            Assert(!state.Settings.AutoExpand && state.Settings.Width == 456.5 && state.Settings.Height == 610.75 && state.Settings.Left == -1280.5 && state.Settings.Top == 12.25, "Automatic attention overwrote the manual geometry or preference.");
            store.Save(state);
        }
        string json = File.ReadAllText(store.DataFilePath, Encoding.UTF8);
        Assert(json.Contains("\"DeadlineSetAt\":\"2026-10-20T14:00:00.0001234"), "Nullable scheduling timestamp was not saved in precise ISO format.");
    }

    private static void AppearanceDefaults()
    {
        AppearanceSettings light = new WidgetSettings().Appearance;
        Assert(light != null && light.BackgroundTransparency == 20 && light.BackgroundColor == "#F4F9FB"
            && light.PrimaryTextColor == "#193C50" && light.SecondaryTextColor == "#537486", "New settings are not the readable light preset.");
        TodoStore store = Store("appearance-first-run");
        Assert(store.Load().Settings.Appearance.Matches(light), "First launch did not use the new default appearance.");
        Assert(!File.Exists(store.DataFilePath) && store.LoadWarning == null, "New appearance defaults unexpectedly wrote data or warned.");
        AppearanceSettings dark = AppearanceSettings.CreateDark();
        Assert(dark.BackgroundTransparency == 15 && dark.BackgroundColor == "#182B38"
            && dark.PrimaryTextColor == "#F1F5F8" && dark.SecondaryTextColor == "#BAC8D2", "The dark preset does not match the agreed colors.");
        AppearanceSettings original = AppearanceSettings.CreateOriginal();
        AssertNear(original.BackgroundTransparency, 100.0 - 32.0 / 255.0 * 100.0, "Original background alpha was rounded or inverted.");
        Assert(original.BackgroundColor == "#FFFFFF" && original.PrimaryTextColor == "#193C50"
            && original.SecondaryTextColor == "#537486", "Original preset did not preserve version-one colors.");
        light.BackgroundColor = "#123456";
        Assert(new WidgetSettings().Appearance.BackgroundColor == "#F4F9FB", "New settings share a mutable appearance instance.");
    }

    private static string AppearanceDocument(string settingsJson)
    {
        return "{\"Version\":1,\"Items\":[{\"Id\":\"appearance-stable\",\"Text\":\"颜色不能影响任务 📌\",\"IsCompleted\":true,"
            + "\"CreatedAt\":\"2026-10-20T09:00:00.0001234Z\",\"CompletedAt\":\"2026-10-24T10:00:00.0002468Z\","
            + "\"DueDate\":\"2026-10-25T18:30:00.0005678\",\"HasTime\":true,\"DeadlineSetAt\":\"2026-10-24T08:00:00.0009876Z\"}]"
            + (settingsJson == null ? "" : ",\"Settings\":" + settingsJson) + "}";
    }

    private static void AssertAppearanceTask(TodoState state)
    {
        Assert(state.Version == TodoState.CurrentVersion && state.Items.Count == 1, "Appearance migration lost tasks or did not upgrade the in-memory schema.");
        TodoItem item = state.Items.Single();
        Assert(item.Id == "appearance-stable" && item.Text == "颜色不能影响任务 📌" && item.IsCompleted && item.HasTime, "Appearance changed task identity, Unicode text or status.");
        Assert(item.CreatedAt == new DateTime(2026, 10, 20, 9, 0, 0, DateTimeKind.Utc).AddTicks(1234)
            && item.CreatedAt.Kind == DateTimeKind.Utc, "Appearance changed the creation timestamp.");
        Assert(item.CompletedAt == new DateTime(2026, 10, 24, 10, 0, 0, DateTimeKind.Utc).AddTicks(2468)
            && item.CompletedAt.Value.Kind == DateTimeKind.Utc, "Appearance changed the completion timestamp.");
        Assert(item.DueDate == new DateTime(2026, 10, 25, 18, 30, 0, DateTimeKind.Unspecified).AddTicks(5678)
            && item.DueDate.Kind == DateTimeKind.Unspecified, "Appearance changed the wall-clock deadline.");
        Assert(item.DeadlineSetAt == new DateTime(2026, 10, 24, 8, 0, 0, DateTimeKind.Utc).AddTicks(9876)
            && item.DeadlineSetAt.Value.Kind == DateTimeKind.Utc, "Appearance restarted the scheduling clock.");
    }

    private static void LegacyAppearanceMigration()
    {
        string[] legacySettings = { null, "null", "{}", "{\"Width\":460,\"Height\":530,\"AutoExpand\":false}" };
        for (int i = 0; i < legacySettings.Length; i++)
        {
            TodoStore store = Store("appearance-migration-" + i);
            Directory.CreateDirectory(Path.GetDirectoryName(store.DataFilePath));
            File.WriteAllText(store.DataFilePath, AppearanceDocument(legacySettings[i]), Encoding.UTF8);
            byte[] originalBytes = File.ReadAllBytes(store.DataFilePath);
            TodoState state = store.Load();
            AssertAppearanceTask(state);
            Assert(state.Settings.Appearance.Matches(AppearanceSettings.CreateOriginal()), "An old file silently changed to the new light preset.");
            Assert(store.LoadWarning == null && originalBytes.SequenceEqual(File.ReadAllBytes(store.DataFilePath)), "Loading a legacy file warned or rewrote the document.");
            if (i == 3) Assert(state.Settings.Width == 460 && state.Settings.Height == 530 && !state.Settings.AutoExpand, "Appearance migration reset existing preferences.");
            store.Save(state);
            state = new TodoStore(Path.GetDirectoryName(store.DataFilePath)).Load();
            AssertAppearanceTask(state);
            Assert(state.Settings.Appearance.Matches(AppearanceSettings.CreateOriginal()), "The migrated original appearance did not survive restart.");
            Assert(Directory.GetFiles(Path.GetDirectoryName(store.DataFilePath), "*.corrupt-*").Length == 0, "A valid legacy file was treated as damaged.");
        }
    }

    private static void AppearanceRoundTrip()
    {
        TodoStore store = Store("appearance-round-trip");
        Directory.CreateDirectory(Path.GetDirectoryName(store.DataFilePath));
        File.WriteAllText(store.DataFilePath, AppearanceDocument("{\"Left\":-400,\"Top\":20,\"Width\":470,\"Height\":510,\"AutoExpand\":false}"), Encoding.UTF8);
        TodoState state = store.Load();
        AppearanceSettings draft = new AppearanceSettings {
            BackgroundTransparency = 12.375, BackgroundColor = "#0a1b2c",
            PrimaryTextColor = "#FeDcBa", SecondaryTextColor = "#987654"
        };
        state.Settings.Appearance = draft;
        store.Save(state);
        Assert(draft.BackgroundColor == "#0a1b2c" && draft.PrimaryTextColor == "#FeDcBa", "Saving unexpectedly mutated the caller's draft.");
        state = store.Load();
        AppearanceSettings appearance = state.Settings.Appearance;
        Assert(appearance.BackgroundTransparency == 12.375 && appearance.BackgroundColor == "#0A1B2C"
            && appearance.PrimaryTextColor == "#FEDCBA" && appearance.SecondaryTextColor == "#987654", "Independent appearance values were lost or not canonicalized.");
        appearance.BackgroundColor = "#112233";
        store.Save(state); state = store.Load();
        Assert(state.Settings.Appearance.BackgroundColor == "#112233" && state.Settings.Appearance.BackgroundTransparency == 12.375
            && state.Settings.Appearance.PrimaryTextColor == "#FEDCBA" && state.Settings.Appearance.SecondaryTextColor == "#987654", "Changing the background color reset another field.");
        state.Settings.Appearance.BackgroundTransparency = 73.25;
        store.Save(state); state = store.Load();
        Assert(state.Settings.Appearance.BackgroundTransparency == 73.25 && state.Settings.Appearance.BackgroundColor == "#112233"
            && state.Settings.Appearance.PrimaryTextColor == "#FEDCBA" && state.Settings.Appearance.SecondaryTextColor == "#987654", "Changing transparency reset a color.");
        state.Settings.Appearance.PrimaryTextColor = "#445566";
        store.Save(state); state = store.Load();
        Assert(state.Settings.Appearance.PrimaryTextColor == "#445566" && state.Settings.Appearance.SecondaryTextColor == "#987654", "Primary and secondary text colors are coupled.");
        state.Settings.Appearance.SecondaryTextColor = "#778899";
        store.Save(state); state = new TodoStore(Path.GetDirectoryName(store.DataFilePath)).Load();
        Assert(state.Settings.Appearance.SecondaryTextColor == "#778899" && state.Settings.Appearance.PrimaryTextColor == "#445566"
            && state.Settings.Appearance.BackgroundColor == "#112233" && state.Settings.Appearance.BackgroundTransparency == 73.25, "Changing secondary text reset another appearance field.");
        Assert(state.Settings.Left == -400 && state.Settings.Top == 20 && state.Settings.Width == 470 && state.Settings.Height == 510
            && !state.Settings.AutoExpand && store.LoadWarning == null, "Appearance changes altered geometry, growth or data validity.");
        AssertAppearanceTask(state);
    }

    private static void InvalidAppearanceRecovery()
    {
        string[] invalidObjects = { "null", "false", "[]", "\"not-an-object\"", "42" };
        for (int i = 0; i < invalidObjects.Length; i++)
        {
            TodoStore store = Store("appearance-invalid-object-" + i);
            Directory.CreateDirectory(Path.GetDirectoryName(store.DataFilePath));
            File.WriteAllText(store.DataFilePath, AppearanceDocument("{\"Appearance\":" + invalidObjects[i] + "}"), Encoding.UTF8);
            TodoState state = store.Load();
            AssertAppearanceTask(state);
            Assert(state.Settings.Appearance.Matches(AppearanceSettings.CreateLight()) && store.LoadWarning == null, "Malformed optional appearance invalidated the user's data.");
            Assert(Directory.GetFiles(Path.GetDirectoryName(store.DataFilePath), "*.corrupt-*").Length == 0, "Appearance alone caused a damaged-data archive.");
        }
        string[] invalidNumbers = { "-0.01", "100.01", "null", "\"20\"", "false", "{}", "[]" };
        for (int i = 0; i < invalidNumbers.Length; i++)
        {
            TodoStore store = Store("appearance-invalid-field-" + i);
            Directory.CreateDirectory(Path.GetDirectoryName(store.DataFilePath));
            File.WriteAllText(store.DataFilePath, AppearanceDocument("{\"Appearance\":{\"BackgroundTransparency\":" + invalidNumbers[i]
                + ",\"BackgroundColor\":\"#abcdef\",\"PrimaryTextColor\":\"#12345G\",\"SecondaryTextColor\":\"#112233\"}}"), Encoding.UTF8);
            TodoState state = store.Load();
            AssertAppearanceTask(state);
            Assert(state.Settings.Appearance.BackgroundTransparency == 20 && state.Settings.Appearance.BackgroundColor == "#ABCDEF"
                && state.Settings.Appearance.PrimaryTextColor == "#193C50" && state.Settings.Appearance.SecondaryTextColor == "#112233", "Invalid fields did not fall back independently.");
            Assert(store.LoadWarning == null && Directory.GetFiles(Path.GetDirectoryName(store.DataFilePath), "*.corrupt-*").Length == 0, "Invalid optional fields caused task recovery or data loss.");
            store.Save(state);
            AssertAppearanceTask(store.Load());
        }
    }

    private static void InvalidAppearanceSave()
    {
        TodoStore store = Store("appearance-save-normalization");
        double[] invalidNumbers = { Double.NaN, Double.PositiveInfinity, Double.NegativeInfinity, -1, 101 };
        TodoState state = State("外观异常也不能丢失");
        for (int i = 0; i < invalidNumbers.Length; i++)
        {
            state.Settings.Appearance = new AppearanceSettings {
                BackgroundTransparency = invalidNumbers[i], BackgroundColor = "#123456",
                PrimaryTextColor = "#FF000000", SecondaryTextColor = "#abcdef"
            };
            store.Save(state);
            TodoState loaded = store.Load();
            Assert(loaded.Settings.Appearance.BackgroundTransparency == 20 && loaded.Settings.Appearance.BackgroundColor == "#123456"
                && loaded.Settings.Appearance.PrimaryTextColor == "#193C50" && loaded.Settings.Appearance.SecondaryTextColor == "#ABCDEF", "Invalid appearance made a valid state unsavable or discarded good fields.");
            Assert(loaded.Items.Single().Id == "stable-id" && loaded.Items[0].Text == state.Items[0].Text && store.LoadWarning == null, "Appearance normalization changed tasks or produced damaged data.");
        }
        state.Settings.Appearance = null;
        store.Save(state);
        Assert(store.Load().Settings.Appearance.Matches(AppearanceSettings.CreateLight()), "A missing new in-memory appearance could not be saved safely.");
        string[] invalidColors = { null, "", "red", "#FFF", "#11223344", "112233", "#１２３４５６", "#11223Z" };
        foreach (string color in invalidColors)
        {
            AppearanceSettings normalized = AppearanceSettings.Normalize(new AppearanceSettings {
                BackgroundTransparency = 55, BackgroundColor = color, PrimaryTextColor = "#A1B2C3", SecondaryTextColor = "#D4E5F6"
            });
            Assert(normalized.BackgroundColor == "#F4F9FB" && normalized.BackgroundTransparency == 55
                && normalized.PrimaryTextColor == "#A1B2C3" && normalized.SecondaryTextColor == "#D4E5F6", "Invalid color affected another appearance field.");
        }
    }

    private static void AppearanceTransparencyEndpoints()
    {
        TodoStore store = Store("appearance-endpoints");
        TodoState state = State("背景透明不会改变文字颜色");
        state.Settings.Appearance = AppearanceSettings.CreateDark();
        state.Settings.Appearance.BackgroundTransparency = 100;
        store.Save(state);
        state = new TodoStore(Path.GetDirectoryName(store.DataFilePath)).Load();
        Assert(state.Settings.Appearance.BackgroundTransparency == 100 && state.Settings.Appearance.BackgroundColor == "#182B38"
            && state.Settings.Appearance.PrimaryTextColor == "#F1F5F8" && state.Settings.Appearance.SecondaryTextColor == "#BAC8D2", "Full background transparency erased independent colors.");
        state.Settings.Appearance.BackgroundTransparency = 0;
        store.Save(state); state = store.Load();
        Assert(state.Settings.Appearance.BackgroundTransparency == 0 && state.Settings.Appearance.PrimaryTextColor == "#F1F5F8"
            && state.Settings.Appearance.SecondaryTextColor == "#BAC8D2", "Opaque background was rejected or affected text color.");
        Assert(state.Items.Single().Text == "背景透明不会改变文字颜色" && store.LoadWarning == null, "Transparency endpoints damaged the saved state.");
    }

    private static void AppearanceCloneIsolation()
    {
        AppearanceSettings original = AppearanceSettings.CreateDark();
        AppearanceSettings draft = original.Clone();
        Assert(!Object.ReferenceEquals(original, draft) && draft.Matches(original), "Clone did not create an equal independent value.");
        draft.BackgroundTransparency = 100; draft.BackgroundColor = "#112233";
        draft.PrimaryTextColor = "#445566"; draft.SecondaryTextColor = "#778899";
        Assert(original.Matches(AppearanceSettings.CreateDark()), "Draft editing changed the saved appearance before confirmation.");
        draft.BackgroundColor = "#abcdef";
        AppearanceSettings normalized = AppearanceSettings.Normalize(draft);
        Assert(!Object.ReferenceEquals(normalized, draft) && normalized.BackgroundColor == "#ABCDEF" && draft.BackgroundColor == "#abcdef", "Normalization mutated its caller.");
        normalized.PrimaryTextColor = "#123456";
        Assert(draft.PrimaryTextColor == "#445566", "Normalized preview and draft share a mutable object.");
        AppearanceSettings light = AppearanceSettings.Normalize(null);
        Assert(light.Matches(AppearanceSettings.CreateLight()) && !light.Matches(null), "Null appearance behavior is inconsistent.");
        AppearanceSettings fresh = AppearanceSettings.CreateLight();
        light.BackgroundColor = "#000000";
        Assert(fresh.BackgroundColor == "#F4F9FB", "Factory or normalization returns a shared preset object.");
    }

    private static void TextScaleReadCompatibility()
    {
        Assert(new AppearanceSettings().TextScale == 1 && AppearanceSettings.CreateLight().TextScale == 1 &&
            AppearanceSettings.CreateDark().TextScale == 1 && AppearanceSettings.CreateOriginal().TextScale == 1,
            "An appearance preset does not use the standard text scale.");
        for (int version = 1; version <= TodoState.CurrentVersion; version++) {
            string[] settings = { null, "{}", "{\"Appearance\":{\"BackgroundColor\":\"#ABCDEF\"}}" };
            for (int index = 0; index < settings.Length; index++) {
                TodoStore store = Store("text-scale-legacy-" + version + "-" + index);
                Directory.CreateDirectory(Path.GetDirectoryName(store.DataFilePath));
                string json = AppearanceDocument(settings[index]).Replace("\"Version\":1", "\"Version\":" + version);
                File.WriteAllText(store.DataFilePath, json, Encoding.UTF8);
                byte[] saved = File.ReadAllBytes(store.DataFilePath);
                TodoState loaded = store.Load();
                AssertAppearanceTask(loaded);
                Assert(loaded.Settings.Appearance.TextScale == 1 && store.LoadWarning == null &&
                    saved.SequenceEqual(File.ReadAllBytes(store.DataFilePath)), "Loading a missing scale rewrote or recovered valid legacy data.");
                if (index == 2) Assert(loaded.Settings.Appearance.BackgroundColor == "#ABCDEF", "A missing scale reset another appearance preference.");
            }
        }

        string[] fields = { "0.9", "1", "1.2345", "1.5", "null", "\"1.2\"", "false", "{}", "[]", "0", "0.8999", "1.5001", "1e308" };
        double[] expected = { 0.9, 1, 1.2345, 1.5, 1, 1, 1, 1, 1, 1, 1, 1, 1 };
        for (int index = 0; index < fields.Length; index++) {
            TodoStore store = Store("text-scale-fields-" + index);
            Directory.CreateDirectory(Path.GetDirectoryName(store.DataFilePath));
            string json = AppearanceDocument("{\"Appearance\":{\"TextScale\":" + fields[index] +
                ",\"BackgroundTransparency\":37,\"BackgroundColor\":\"#ABCDEF\",\"PrimaryTextColor\":\"#123456\",\"SecondaryTextColor\":\"#345678\"}}");
            File.WriteAllText(store.DataFilePath, json, Encoding.UTF8);
            byte[] saved = File.ReadAllBytes(store.DataFilePath);
            TodoState loaded = store.Load();
            AssertAppearanceTask(loaded);
            AppearanceSettings appearance = loaded.Settings.Appearance;
            Assert(appearance.TextScale == expected[index] && appearance.BackgroundTransparency == 37 &&
                appearance.BackgroundColor == "#ABCDEF" && appearance.PrimaryTextColor == "#123456" &&
                appearance.SecondaryTextColor == "#345678", "Text scale parsing reset another appearance field or accepted an unsupported value.");
            Assert(store.LoadWarning == null && saved.SequenceEqual(File.ReadAllBytes(store.DataFilePath)) &&
                Directory.GetFiles(Path.GetDirectoryName(store.DataFilePath), "*.corrupt-*").Length == 0,
                "An optional text scale damaged, recovered or rewrote valid tasks.");
        }
    }

    private static void PanelTitlePersistence()
    {
        TodoStore store = Store("panel-title");
        Directory.CreateDirectory(Path.GetDirectoryName(store.DataFilePath));
        foreach (string field in new[] { "", ",\"ShowPanelTitle\":null", ",\"ShowPanelTitle\":\"false\"", ",\"ShowPanelTitle\":false" }) {
            string json = AppearanceDocument("{\"Appearance\":{\"TextScale\":1.25" + field + "}}");
            File.WriteAllText(store.DataFilePath, json, Encoding.UTF8);
            TodoState state = store.Load();
            AssertAppearanceTask(state);
            Assert(state.Settings.Appearance.ShowPanelTitle == (field != ",\"ShowPanelTitle\":false") &&
                state.Settings.Appearance.TextScale == 1.25 && store.LoadWarning == null, "Title parsing changed other data or recovered an intact file.");
            Assert(File.ReadAllText(store.DataFilePath) == json, "Reading an old appearance updated its bytes.");
        }
        TodoState saved = store.Load();
        foreach (bool visible in new[] { false, true }) {
            saved.Settings.Appearance.ShowPanelTitle = visible;
            store.Save(saved);
            TodoState loaded = new TodoStore(Path.GetDirectoryName(store.DataFilePath)).Load();
            AssertAppearanceTask(loaded);
            Assert(loaded.Settings.Appearance.ShowPanelTitle == visible && loaded.Settings.Appearance.TextScale == 1.25,
                "Display title changed after restarting.");
        }
    }

    private static void HeaderOptionsPersistence()
    {
        TodoStore store = Store("header-options");
        Directory.CreateDirectory(Path.GetDirectoryName(store.DataFilePath));
        foreach (string fields in new[] { "", ",\"ShowTodayDate\":\"no\",\"UrgencySummaryMode\":14",
            ",\"UrgencySummaryMode\":\"Hidden\"", ",\"UrgencySummaryMode\":1.5" }) {
            string document = AppearanceDocument("{\"Appearance\":{\"ShowPanelTitle\":false" + fields + "}}");
            File.WriteAllText(store.DataFilePath, document, Encoding.UTF8);
            TodoState restored = store.Load();
            AssertAppearanceTask(restored);
            Assert(restored.Settings.Appearance.ShowTodayDate && !restored.Settings.Appearance.ShowPanelTitle &&
                restored.Settings.Appearance.UrgencySummaryMode == HeaderSummaryMode.Always && store.LoadWarning == null,
                "Invalid or missing header preferences must default independently.");
            Assert(File.ReadAllText(store.DataFilePath) == document, "Opening old header preferences changed the source file.");
        }
        TodoState state = store.Load();
        foreach (HeaderSummaryMode mode in Enum.GetValues(typeof(HeaderSummaryMode))) {
            state.Settings.Appearance.ShowTodayDate = false;
            state.Settings.Appearance.UrgencySummaryMode = mode;
            store.Save(state);
            var reopened = new TodoStore(Path.GetDirectoryName(store.DataFilePath)).Load();
            Assert(reopened.Settings.Appearance.Matches(state.Settings.Appearance), "Header settings changed on restart.");
        }
    }

    private static void TextScalePersistence()
    {
        TodoStore store = Store("text-scale-persistence");
        Directory.CreateDirectory(Path.GetDirectoryName(store.DataFilePath));
        File.WriteAllText(store.DataFilePath, AppearanceDocument("{\"Appearance\":{\"BackgroundColor\":\"#ABCDEF\"}}"), Encoding.UTF8);
        TodoState state = store.Load();
        foreach (double scale in new[] { 0.9, 1.0, 1.2345, 1.5 }) {
            state.Settings.Appearance.TextScale = scale;
            store.Save(state);
            state = new TodoStore(Path.GetDirectoryName(store.DataFilePath)).Load();
            AssertAppearanceTask(state);
            Assert(state.Version == TodoState.CurrentVersion && state.Settings.Appearance.TextScale == scale &&
                state.Settings.Appearance.BackgroundColor == "#ABCDEF", "Restart lost scale, palette or the existing data version.");
            var json = (IDictionary<string, object>)new JavaScriptSerializer().DeserializeObject(File.ReadAllText(store.DataFilePath));
            var settings = (IDictionary<string, object>)json["Settings"];
            var appearance = (IDictionary<string, object>)settings["Appearance"];
            Assert(appearance.ContainsKey("TextScale") && !settings.ContainsKey("TextScale"), "Text scale was not saved within Appearance.");
        }

        foreach (double invalid in new[] { Double.NaN, Double.NegativeInfinity, Double.PositiveInfinity, -1.0, 0.8999, 1.5001 }) {
            state.Settings.Appearance.TextScale = invalid;
            state.Settings.Appearance.BackgroundTransparency = 37;
            store.Save(state);
            TodoState loaded = store.Load();
            AssertAppearanceTask(loaded);
            Assert(loaded.Settings.Appearance.TextScale == 1 && loaded.Settings.Appearance.BackgroundColor == "#ABCDEF" &&
                loaded.Settings.Appearance.BackgroundTransparency == 37 && store.LoadWarning == null,
                "Invalid in-memory scale did not normalize independently before saving.");
            Assert(state.Settings.Appearance.TextScale.Equals(invalid), "Save normalized the caller's appearance in place.");
        }

        AppearanceSettings original = AppearanceSettings.CreateDark();
        original.TextScale = 1.4;
        AppearanceSettings clone = original.Clone();
        AppearanceSettings normalized = AppearanceSettings.Normalize(original);
        Assert(clone.TextScale == 1.4 && normalized.TextScale == 1.4 && original.Matches(clone) &&
            !Object.ReferenceEquals(original, clone) && !Object.ReferenceEquals(original, normalized),
            "Cloning or normalization lost the supported scale or reused mutable state.");
        clone.TextScale = 0.9;
        normalized.TextScale = 1.5;
        Assert(original.TextScale == 1.4 && !original.Matches(clone) && !original.Matches(normalized),
            "Scale edits escaped the draft or were ignored by appearance matching.");
        AppearanceSettings invalidColor = AppearanceSettings.Normalize(new AppearanceSettings { BackgroundColor = "bad", TextScale = 1.2 });
        Assert(invalidColor.TextScale == 1.2 && invalidColor.BackgroundColor == "#F4F9FB", "Repairing a color discarded a valid scale.");
    }

    private static void ImportanceCompatibility()
    {
        Assert(TodoState.CurrentVersion >= 5, "Independent importance must be protected by schema version five or later.");
        for (int version = 1; version <= 4; version++) {
            TodoStore store = Store("importance-legacy-" + version);
            Directory.CreateDirectory(Path.GetDirectoryName(store.DataFilePath));
            string json = AppearanceDocument("{\"Width\":460}").Replace("\"Version\":1", "\"Version\":" + version)
                .Replace("\"Text\":", "\"Priority\":1,\"Text\":");
            File.WriteAllText(store.DataFilePath, json, Encoding.UTF8);
            byte[] saved = File.ReadAllBytes(store.DataFilePath);
            TodoState loaded = store.Load();
            AssertAppearanceTask(loaded);
            Assert(!loaded.Items.Single().IsImportant && loaded.Items.Single().Priority == TaskPriority.High &&
                loaded.Settings.QuadrantUrgentHours == 24 && loaded.Settings.Width == 460,
                "Legacy data inferred importance from priority or lost a default.");
            Assert(store.LoadWarning == null && saved.SequenceEqual(File.ReadAllBytes(store.DataFilePath)), "Legacy importance migration rewrote or recovered the source file.");
            store.Save(loaded);
            TodoState restarted = store.Load();
            Assert(restarted.Version == TodoState.CurrentVersion && !restarted.Items[0].IsImportant &&
                File.ReadAllText(store.DataFilePath).Contains("\"Version\":" + TodoState.CurrentVersion), "Explicit save did not migrate legacy importance to the current schema.");
        }
    }

    private static void QuadrantPersistence()
    {
        TodoStore store = Store("quadrant-roundtrip");
        TodoState state = State("重要性独立于优先级");
        state.Items[0].IsImportant = true;
        state.Items[0].Priority = TaskPriority.Low;
        state.Settings.Appearance.TextScale = 1.3;
        state.RecurringRules.Add(new RecurringTaskRule { Id = "important-rule", Text = "重要的重复任务", IsImportant = true,
            Priority = TaskPriority.Low, Recurrence = new RecurrenceOptions { StartDate = new DateTime(2026, 11, 21) } });
        foreach (int hours in new[] { 6, 24, 72, 168 }) {
            state.Settings.QuadrantUrgentHours = hours;
            store.Save(state);
            TodoState loaded = new TodoStore(Path.GetDirectoryName(store.DataFilePath)).Load();
            Assert(loaded.Items.Single().IsImportant && loaded.Items.Single().Priority == TaskPriority.Low &&
                loaded.RecurringRules.Single().IsImportant && loaded.RecurringRules.Single().Priority == TaskPriority.Low &&
                loaded.Settings.QuadrantUrgentHours == hours && loaded.Settings.Appearance.TextScale == 1.3 && loaded.Version == TodoState.CurrentVersion,
                "Importance or quadrant threshold was lost on restart or changed another setting.");
        }
        string valid = File.ReadAllText(store.DataFilePath);
        string[] importance = { "true", "false", "null", "1", "\"true\"", "[]", "{}" };
        for (int index = 0; index < importance.Length; index++) {
            TodoStore malformed = Store("importance-optional-" + index);
            Directory.CreateDirectory(Path.GetDirectoryName(malformed.DataFilePath));
            string json = valid.Replace("\"IsImportant\":true", "\"IsImportant\":" + importance[index]);
            File.WriteAllText(malformed.DataFilePath, json, Encoding.UTF8);
            byte[] saved = File.ReadAllBytes(malformed.DataFilePath);
            TodoState loaded = malformed.Load();
            Assert(loaded.Items.Single().IsImportant == (index == 0) && loaded.RecurringRules.Single().IsImportant == (index == 0) &&
                loaded.Items[0].Text == state.Items[0].Text && loaded.Items[0].DueDate == state.Items[0].DueDate &&
                loaded.Settings.QuadrantUrgentHours == 168 && loaded.Settings.Appearance.TextScale == 1.3,
                "Malformed optional importance discarded a task, rule or unrelated preference.");
            Assert(malformed.LoadWarning == null && saved.SequenceEqual(File.ReadAllBytes(malformed.DataFilePath)) &&
                Directory.GetFiles(Path.GetDirectoryName(malformed.DataFilePath), "*.corrupt-*").Length == 0,
                "Importance fallback archived or rewrote valid data.");
        }
        string[] thresholds = { "6", "24", "72", "168", "0", "25", "null", "\"72\"", "true", "{}", "[]", "72.0", "2147483648" };
        int[] expected = { 6, 24, 72, 168, 24, 24, 24, 24, 24, 24, 24, 24, 24 };
        for (int index = 0; index < thresholds.Length; index++) {
            TodoStore malformed = Store("quadrant-optional-" + index);
            Directory.CreateDirectory(Path.GetDirectoryName(malformed.DataFilePath));
            string json = valid.Replace("\"QuadrantUrgentHours\":168", "\"QuadrantUrgentHours\":" + thresholds[index]);
            File.WriteAllText(malformed.DataFilePath, json, Encoding.UTF8);
            byte[] saved = File.ReadAllBytes(malformed.DataFilePath);
            TodoState loaded = malformed.Load();
            Assert(loaded.Settings.QuadrantUrgentHours == expected[index] && loaded.Items.Single().IsImportant && loaded.RecurringRules.Single().IsImportant &&
                loaded.Settings.Appearance.TextScale == 1.3 && malformed.LoadWarning == null && saved.SequenceEqual(File.ReadAllBytes(malformed.DataFilePath)),
                "An optional threshold changed valid task data or did not use an independent fallback.");
        }
        state.Settings.QuadrantUrgentHours = -10;
        store.Save(state);
        Assert(state.Settings.QuadrantUrgentHours == -10 && store.Load().Settings.QuadrantUrgentHours == 24 &&
            store.Load().Items[0].IsImportant, "Saving an unsupported threshold mutated its caller or discarded task importance.");
    }

    private static void TaskDetailsMigration()
    {
        Assert(new TodoItem().Notes == "" && new TodoItem().Priority == TaskPriority.Normal
            && new WidgetSettings().SortMode == TaskSortMode.Deadline, "New task defaults do not match the agreed optional fields.");
        foreach (string settings in new[] { (string)null, "{}", "{\"Width\":460,\"Height\":530}" })
        {
            TodoStore store = Store("details-legacy-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.GetDirectoryName(store.DataFilePath));
            File.WriteAllText(store.DataFilePath, AppearanceDocument(settings), Encoding.UTF8);
            byte[] original = File.ReadAllBytes(store.DataFilePath);
            TodoState state = store.Load();
            AssertAppearanceTask(state);
            Assert(state.Items.Single().Notes == "" && state.Items.Single().Priority == TaskPriority.Normal
                && state.Settings.SortMode == TaskSortMode.Deadline, "Legacy data did not receive empty notes/normal priority/deadline sorting.");
            Assert(store.LoadWarning == null && original.SequenceEqual(File.ReadAllBytes(store.DataFilePath)), "Loading valid old data rewrote it or warned.");
            store.Save(state);
            AssertAppearanceTask(new TodoStore(Path.GetDirectoryName(store.DataFilePath)).Load());
        }
    }

    private static void TaskDetailsRoundTrip()
    {
        TodoStore store = Store("details-roundtrip");
        TodoState state = State("含备注事项");
        string notes = "  保留缩进与空格  \r\n联系维修人员 📌\n路径 D:\\work\\文档，\"引号\"\t制表符";
        state.Items[0].Notes = notes;
        state.Items[0].Priority = TaskPriority.High;
        state.Settings.SortMode = TaskSortMode.Priority;
        state.Items[0].IsCompleted = true;
        state.Items[0].CompletedAt = new DateTime(2026, 10, 28, 10, 0, 0, DateTimeKind.Utc);
        store.Save(state);
        state = new TodoStore(Path.GetDirectoryName(store.DataFilePath)).Load();
        Assert(state.Items.Single().Notes == notes && state.Items[0].Priority == TaskPriority.High
            && state.Settings.SortMode == TaskSortMode.Priority && state.Items[0].IsCompleted, "Restart lost note content/rank/sort/completion.");
        state.Items[0].Notes = ""; state.Items[0].Priority = TaskPriority.Low;
        store.Save(state); state = store.Load();
        Assert(state.Items[0].Notes == "" && state.Items[0].Priority == TaskPriority.Low, "Clearing notes or changing rank was not persisted.");
        // A future/externally authored long note must never be truncated by a geometry or appearance save.
        string longNotes = new string('备', TodoRules.MaxNotesLength + 100);
        state.Items[0].Notes = longNotes; store.Save(state); state = store.Load();
        state.Settings.Width += 1; store.Save(state);
        Assert(store.Load().Items[0].Notes == longNotes, "An unrelated save silently truncated an existing long note.");
        state.Items[0].Notes = null; store.Save(state);
        Assert(store.Load().Items[0].Notes == "", "Null optional notes could not be represented as empty text.");
    }

    private static void TaskDetailsReadPolicy()
    {
        string[] invalidRanks = { "0", "9", "null", "\"高\"", "true", "{}", "1.5" };
        for (int i = 0; i < invalidRanks.Length; i++)
        {
            TodoStore store = Store("details-rank-recovery-" + i);
            Directory.CreateDirectory(Path.GetDirectoryName(store.DataFilePath));
            string json = AppearanceDocument("{\"SortMode\":" + (i == 0 ? "9" : invalidRanks[i]) + "}")
                .Replace("\"Text\":", "\"Notes\":null,\"Priority\":" + invalidRanks[i] + ",\"Text\":");
            File.WriteAllText(store.DataFilePath, json, Encoding.UTF8);
            byte[] before = File.ReadAllBytes(store.DataFilePath);
            TodoState state = store.Load();
            AssertAppearanceTask(state);
            Assert(state.Items[0].Notes == "" && state.Items[0].Priority == TaskPriority.Normal && state.Settings.SortMode == TaskSortMode.Deadline,
                "Invalid optional ranks did not fall back independently.");
            Assert(store.LoadWarning == null && before.SequenceEqual(File.ReadAllBytes(store.DataFilePath)), "Optional rank fallback destroyed or rewrote valid tasks.");
        }
        TodoStore malformed = Store("details-malformed-notes");
        TodoState saved = State("备份事项"); saved.Items[0].Notes = "有效备注";
        malformed.Save(saved); malformed.Save(saved);
        string broken = File.ReadAllText(malformed.DataFilePath).Replace("\"Notes\":\"有效备注\"", "\"Notes\":{\"unexpected\":true}");
        File.WriteAllText(malformed.DataFilePath, broken, Encoding.UTF8);
        byte[] corrupt = File.ReadAllBytes(malformed.DataFilePath);
        TodoState recovered = malformed.Load();
        Assert(recovered.Items.Single().Notes == "有效备注" && malformed.LoadWarning != null, "Non-text notes were silently discarded instead of recovering known data.");
        Assert(Directory.GetFiles(Path.GetDirectoryName(malformed.DataFilePath), "*.corrupt-*").Any(p => corrupt.SequenceEqual(File.ReadAllBytes(p))),
            "Malformed note content was not preserved byte-for-byte.");
    }

    private static void InvalidRankSave()
    {
        TodoStore store = Store("invalid-rank-save"); TodoState state = State("保留原文件");
        store.Save(state); byte[] before = File.ReadAllBytes(store.DataFilePath);
        state.Items[0].Priority = (TaskPriority)99;
        bool rejected = false;
        try { store.Save(state); } catch (InvalidDataException) { rejected = true; }
        Assert(rejected && before.SequenceEqual(File.ReadAllBytes(store.DataFilePath)), "Invalid rank replaced saved data.");
        state.Items[0].Priority = TaskPriority.Normal; state.Settings.SortMode = (TaskSortMode)99;
        rejected = false;
        try { store.Save(state); } catch (InvalidDataException) { rejected = true; }
        Assert(rejected && before.SequenceEqual(File.ReadAllBytes(store.DataFilePath)), "Invalid sort mode replaced saved data.");
    }

    private static void PriorityOrdering()
    {
        DateTime due = new DateTime(2026, 11, 1, 12, 0, 0);
        TodoItem lowToday = Item("low-today", due, true); lowToday.Priority = TaskPriority.Low;
        TodoItem highMonth = Item("high-month", due.AddMonths(1), true); highMonth.Priority = TaskPriority.High;
        TodoItem normalLater = Item("normal-later", due.AddDays(2), true);
        TodoItem normalB = Item("normal-b", due.AddDays(1), true), normalA = Item("normal-a", due.AddDays(1), true);
        TodoItem normalOld = Item("normal-old", due.AddDays(1), true); normalOld.CreatedAt = normalOld.CreatedAt.AddDays(-1);
        TodoItem done = Item("done", due.AddDays(-2), true); done.Priority = TaskPriority.High; done.IsCompleted = true; done.CompletedAt = due;
        TodoState state = new TodoState { Items = new List<TodoItem> { normalB, highMonth, done, normalLater, normalA, lowToday, normalOld } };
        string originalMembership = String.Join(",", state.Items.Select(item => item.Id));
        Assert(String.Join(",", TodoRules.Pending(state).Select(item => item.Id)) == "low-today,normal-old,normal-a,normal-b,normal-later,high-month",
            "The default deadline order changed when priority was added.");
        state.Settings.SortMode = TaskSortMode.Priority;
        Assert(String.Join(",", TodoRules.Pending(state).Select(item => item.Id)) == "high-month,normal-old,normal-a,normal-b,normal-later,low-today",
            "Priority order did not apply deadline, creation time and ordinal ID as deterministic ties.");
        Assert(String.Join(",", state.Items.Select(item => item.Id)) == originalMembership, "Sorting mutated the stored item order.");
        Assert(TodoRules.Completed(state).Single().Id == "done", "Priority sorting changed completed membership.");
        Assert(TodoRules.PriorityLabel(TaskPriority.High) == "高" && TodoRules.PriorityLabel(TaskPriority.Normal) == "中"
            && TodoRules.PriorityLabel(TaskPriority.Low) == "低", "Priority labels contain numeric P tags or wrong translations.");
    }

    private static void FullIntervalProgress()
    {
        DateTime start = new DateTime(2026, 10, 1, 8, 0, 0, DateTimeKind.Local);
        foreach (int days in new[] { 3, 5, 30 })
        {
            TodoItem item = Item("time-" + days, start.AddDays(days), true); item.CreatedAt = start; item.DeadlineSetAt = start;
            AssertNear(TodoRules.TimeProgress(item, start), 0, "Time progress did not start at zero.");
            AssertNear(TodoRules.TimeProgress(item, start.AddDays(days * 0.25)), 0.25, "Time progress used the urgency curve or last-24-hour window.");
            AssertNear(TodoRules.TimeProgress(item, start.AddDays(days * 0.5)), 0.5, "Full-interval midpoint was incorrect.");
            AssertNear(TodoRules.TimeProgress(item, start.AddDays(days * 0.75)), 0.75, "Full-interval three-quarter point was incorrect.");
            AssertNear(TodoRules.TimeProgress(item, start.AddDays(days)), 1, "Exact deadline was not full.");
            AssertNear(TodoRules.TimeProgress(item, start.AddDays(days + 30)), 1, "Overdue time progress exceeded or fell below full.");
        }
        TodoItem longTask = Item("independent-attention", start.AddDays(30), true); longTask.DeadlineSetAt = start;
        AssertNear(TodoRules.TimeProgress(longTask, start.AddDays(15)), 0.5, "Long-task progress was not halfway.");
        AssertNear(TodoRules.Urgency(longTask, start.AddDays(15)), 0, "Time progress changed the existing attention behavior.");
    }

    private static void TimeProgressBoundaries()
    {
        DateTime start = new DateTime(2026, 10, 28, 12, 0, 0, DateTimeKind.Local);
        TodoItem item = Item("date-only-progress", start.Date, false); item.CreatedAt = start;
        AssertNear(TodoRules.TimeProgress(item, start.AddHours(6)), 0.5, "A date-only time bar did not use next midnight.");
        Assert(TodoRules.TimeProgress(item, start.Date.AddDays(1).AddTicks(-1)) < 1, "Date-only time bar filled before midnight.");
        AssertNear(TodoRules.TimeProgress(item, start.Date.AddDays(1)), 1, "Date-only time bar did not fill at midnight.");
        item.HasTime = true; item.DueDate = start.ToUniversalTime().AddHours(4); item.DeadlineSetAt = start.ToUniversalTime();
        AssertNear(TodoRules.TimeProgress(item, start.AddHours(2)), 0.5, "UTC and local timestamps calculated different intervals.");
        AssertNear(TodoRules.TimeProgress(item, start.AddHours(-1)), 0, "A clock before the schedule start gave negative progress.");
        item.DeadlineSetAt = item.DueDate.AddDays(1);
        AssertNear(TodoRules.TimeProgress(item, start), 0, "Negative scheduling interval was not handled safely.");
        AssertNear(TodoRules.TimeProgress(item, item.DueDate), 1, "Invalid scheduling interval prevented an overdue bar from filling.");
        item.DeadlineSetAt = item.DueDate;
        AssertNear(TodoRules.TimeProgress(item, start), 0, "Zero interval produced non-finite progress.");
        item.IsCompleted = true;
        AssertNear(TodoRules.TimeProgress(item, start.AddYears(1)), 0, "A completed task still produced an active time bar value.");
        AssertNear(TodoRules.TimeProgress(null, start), 0, "Missing task did not safely return zero.");
    }

    private static TodoItem Undated(string id, DateTime created, TaskPriority priority)
    {
        return new TodoItem { Id = id, Text = "没有截止的 " + id, HasDeadline = false,
            CreatedAt = created, DueDate = DateTime.MinValue, Priority = priority };
    }

    private static void OptionalDeadlineRoundTrip()
    {
        TodoStore store = Store("optional-deadline-roundtrip");
        TodoState state = State("保留已有截止");
        TodoItem dated = state.Items[0]; dated.DueDate = DateTime.SpecifyKind(dated.DueDate, DateTimeKind.Utc).AddTicks(4321);
        TodoItem undated = Undated("undated-one", dated.CreatedAt.ToUniversalTime().AddTicks(1234), TaskPriority.High);
        undated.Notes = "随手记，之后再安排\n保留备注";
        state.Items.Add(undated); state.Settings.SortMode = TaskSortMode.Priority;
        store.Save(state);
        string json = File.ReadAllText(store.DataFilePath);
        Assert(json.Contains("\"Version\":" + TodoState.CurrentVersion) && json.Contains("\"HasDeadline\":false") && json.Contains("\"DueDate\":null"),
            "Unscheduled data did not explicitly serialize a missing deadline in schema two.");
        Assert(!json.Contains("0001-") && !json.Contains("9999-"), "Unscheduled data stored a fake calendar date.");
        TodoStore restarted = new TodoStore(Path.GetDirectoryName(store.DataFilePath));
        TodoState loaded = restarted.Load(); TodoItem actual = loaded.Items.Single(i => i.Id == undated.Id);
        Assert(loaded.Version == TodoState.CurrentVersion && loaded.Items.Count == 2 && restarted.LoadWarning == null, "Mixed deadlines failed to reload cleanly.");
        Assert(!actual.HasDeadline && actual.DueDate == DateTime.MinValue && !actual.HasTime && !actual.DeadlineSetAt.HasValue,
            "Unscheduled state gained scheduling information on restart.");
        Assert(actual.Text == undated.Text && actual.Notes == undated.Notes && actual.Priority == undated.Priority &&
            actual.CreatedAt.Ticks == undated.CreatedAt.Ticks && actual.CreatedAt.Kind == undated.CreatedAt.Kind,
            "Unscheduled fields, priority or creation history changed.");
        TodoItem actualDated = loaded.Items.Single(i => i.Id == dated.Id);
        Assert(actualDated.HasDeadline && actualDated.DueDate.Ticks == dated.DueDate.Ticks && actualDated.DueDate.Kind == dated.DueDate.Kind,
            "Adding an undated task changed an existing dated task.");
        actual.IsCompleted = true; actual.CompletedAt = dated.CreatedAt.AddDays(5); store.Save(loaded);
        TodoItem completed = store.Load().Items.Single(i => i.Id == undated.Id);
        Assert(completed.IsCompleted && completed.CompletedAt == actual.CompletedAt && !completed.HasDeadline,
            "Completed undated history lost its completion timestamp or acquired a deadline.");
    }

    private static void OptionalDeadlineMigration()
    {
        Assert(new TodoItem().HasDeadline, "Existing TodoItem initializers no longer default to a deadline.");
        string itemJson = "\"Items\":[{\"Id\":\"legacy\",\"Text\":\"原有截止不能丢\",\"CreatedAt\":\"2026-10-20T09:00:00.0000000Z\",\"DueDate\":\"2026-11-02T17:23:45.1234567Z\",\"HasTime\":true,\"DeadlineSetAt\":\"2026-10-21T08:00:00.0000000Z\"}]";
        foreach (bool explicitVersion in new[] { false, true })
        {
            TodoStore store = Store("deadline-migration-" + explicitVersion); Directory.CreateDirectory(Path.GetDirectoryName(store.DataFilePath));
            File.WriteAllText(store.DataFilePath, "{" + (explicitVersion ? "\"Version\":1," : "") + itemJson + "}", Encoding.UTF8);
            byte[] before = File.ReadAllBytes(store.DataFilePath); TodoState loaded = store.Load();
            TodoItem item = loaded.Items.Single();
            Assert(loaded.Version == TodoState.CurrentVersion && item.HasDeadline && item.HasTime && item.DueDate.Kind == DateTimeKind.Utc &&
                item.DueDate.Ticks == DateTime.Parse("2026-11-02T17:23:45.1234567Z", null, System.Globalization.DateTimeStyles.RoundtripKind).Ticks,
                "Legacy date precision, Kind or presence changed during migration.");
            Assert(store.LoadWarning == null && before.SequenceEqual(File.ReadAllBytes(store.DataFilePath)) && !File.Exists(store.DataFilePath + ".bak"),
                "Loading legacy data wrote files or treated it as corruption.");
            store.Save(loaded);
            Assert(File.ReadAllText(store.DataFilePath).Contains("\"Version\":" + TodoState.CurrentVersion) &&
                before.SequenceEqual(File.ReadAllBytes(store.DataFilePath + ".bak")), "The first new save did not preserve the legacy generation.");
        }
    }

    private static void OptionalDeadlineAttention()
    {
        DateTime now = new DateTime(2026, 10, 31, 12, 0, 0);
        TodoItem item = Undated("not-scheduled", now.AddYears(-1), TaskPriority.High);
        foreach (DateTime clock in new[] { DateTime.MinValue, now, DateTime.MaxValue })
        {
            Assert(!TodoRules.IsOverdue(item, clock) && !TodoRules.IsUrgent(item, clock), "An unscheduled task became overdue or urgent.");
            AssertNear(TodoRules.TimeProgress(item, clock), 0, "Unscheduled task acquired a time bar.");
            AssertNear(TodoRules.Urgency(item, clock), 0, "Unscheduled task expanded the panel.");
            Assert(TodoRules.FormatDue(item, clock) == "未设截止" && TodoRules.FormatAttention(item, clock) == "未设截止",
                "Unscheduled task displayed a fake date, countdown or overdue label.");
        }
        TodoState state = new TodoState(); state.Items.Add(item);
        Assert(TodoRules.Pending(state).Count() == 1 && TodoRules.UrgentCount(state, now) == 0 && TodoRules.OverdueCount(state, now) == 0,
            "Unscheduled task was omitted from pending count or included in attention totals.");
        AssertNear(TodoRules.Expansion(state, now), 0, "An all-undated panel expanded.");
        TodoItem urgent = Item("urgent-dated", now.AddHours(1), true); urgent.DeadlineSetAt = now.AddHours(-3);
        double expected = TodoRules.Urgency(urgent, now); state.Items.Add(urgent);
        AssertNear(TodoRules.Expansion(state, now), expected, "An undated task changed another task's contribution.");
        item.IsCompleted = true;
        Assert(TodoRules.Completed(state).Single().Id == item.Id && TodoRules.FormatAttention(item, now) == "未设截止",
            "Completed undated task lost its label or history membership.");
    }

    private static void OptionalDeadlineOrdering()
    {
        DateTime created = new DateTime(2026, 10, 1);
        TodoItem highUndated = Undated("high-undated", created.AddDays(3), TaskPriority.High);
        TodoItem normalB = Undated("normal-b", created.AddDays(1), TaskPriority.Normal);
        TodoItem normalA = Undated("normal-a", created.AddDays(1), TaskPriority.Normal);
        TodoItem normalOld = Undated("normal-old", created, TaskPriority.Normal);
        TodoItem lowDated = Item("low-dated", created.AddDays(1), false); lowDated.Priority = TaskPriority.Low;
        TodoItem highDated = Item("high-dated", DateTime.MaxValue, true); highDated.Priority = TaskPriority.High;
        TodoItem done = Undated("done", created, TaskPriority.High); done.IsCompleted = true; done.CompletedAt = created.AddDays(5);
        TodoState state = new TodoState { Items = new List<TodoItem> { normalB, highUndated, done, highDated, normalOld, lowDated, normalA } };
        string membership = String.Join(",", state.Items.Select(i => i.Id));
        Assert(String.Join(",", TodoRules.Pending(state).Select(i => i.Id)) == "low-dated,high-dated,normal-old,normal-a,normal-b,high-undated",
            "Deadline order did not put all dated tasks first and undated tasks in stable creation order.");
        state.Settings.SortMode = TaskSortMode.Priority;
        Assert(String.Join(",", TodoRules.Pending(state).Select(i => i.Id)) == "high-dated,high-undated,normal-old,normal-a,normal-b,low-dated",
            "Priority mode did not prioritize ranks and then put dated tasks before undated in each rank.");
        Assert(String.Join(",", state.Items.Select(i => i.Id)) == membership && TodoRules.Completed(state).Single().Id == done.Id,
            "Optional deadline sorting mutated data or completion history.");
    }

    private static void OptionalDeadlineValidation()
    {
        TodoStore store = Store("optional-deadline-invalid"); TodoState saved = State("保持原始数据"); store.Save(saved);
        byte[] before = File.ReadAllBytes(store.DataFilePath);
        foreach (int contradiction in new[] { 0, 1, 2 })
        {
            TodoState next = State("不应替换"); TodoItem item = next.Items[0]; item.HasDeadline = false; item.DueDate = DateTime.MinValue;
            if (contradiction == 0) item.DueDate = DateTime.Today;
            if (contradiction == 1) item.HasTime = true;
            if (contradiction == 2) item.DeadlineSetAt = DateTime.Today;
            bool rejected = false; try { store.Save(next); } catch (InvalidDataException) { rejected = true; }
            Assert(rejected && before.SequenceEqual(File.ReadAllBytes(store.DataFilePath)), "Contradictory optional deadline replaced valid data.");
        }
        string[] badItems = {
            "\"HasDeadline\":false,\"DueDate\":\"2026-11-02T00:00:00.0000000\"",
            "\"HasDeadline\":false,\"DueDate\":null,\"HasTime\":true",
            "\"HasDeadline\":false,\"DueDate\":null,\"DeadlineSetAt\":\"2026-11-01T00:00:00.0000000\"",
            "\"HasDeadline\":\"false\",\"DueDate\":null",
            "\"DueDate\":null"
        };
        for (int index = 0; index < badItems.Length; index++)
        {
            TodoStore malformed = Store("deadline-invalid-json-" + index); Directory.CreateDirectory(Path.GetDirectoryName(malformed.DataFilePath));
            File.WriteAllText(malformed.DataFilePath, "{\"Version\":2,\"Items\":[{\"Id\":\"bad\",\"Text\":\"保留矛盾输入\",\"CreatedAt\":\"2026-10-20T00:00:00.0000000\"," + badItems[index] + "}]}", Encoding.UTF8);
            byte[] broken = File.ReadAllBytes(malformed.DataFilePath); TodoState loaded = malformed.Load();
            Assert(loaded.Items.Count == 0 && malformed.LoadWarning != null && broken.SequenceEqual(File.ReadAllBytes(malformed.DataFilePath)),
                "Invalid deadline data was silently accepted, deleted or overwritten.");
            Assert(Directory.GetFiles(Path.GetDirectoryName(malformed.DataFilePath), "*.corrupt-*").Any(p => broken.SequenceEqual(File.ReadAllBytes(p))),
                "Contradictory deadline data was not preserved for recovery.");
        }
    }

    private static void FutureSchemaProtection()
    {
        TodoStore store = Store("future-schema-protection"); store.Save(State("旧备份")); store.Save(State("当前文件"));
        string future = File.ReadAllText(store.DataFilePath).Replace("\"Version\":" + TodoState.CurrentVersion, "\"Version\":99");
        File.WriteAllText(store.DataFilePath, future, Encoding.UTF8);
        byte[] main = File.ReadAllBytes(store.DataFilePath), backup = File.ReadAllBytes(store.DataFilePath + ".bak");
        bool rejected = false; try { store.Load(); } catch (NotSupportedException error) { rejected = error.Message.Contains("99"); }
        Assert(rejected && main.SequenceEqual(File.ReadAllBytes(store.DataFilePath)) && backup.SequenceEqual(File.ReadAllBytes(store.DataFilePath + ".bak")),
            "An unsupported schema was replaced by an older backup or modified.");
        Assert(store.LoadWarning == null && Directory.GetFiles(Path.GetDirectoryName(store.DataFilePath), "*.corrupt-*").Length == 0,
            "A future schema was mislabeled as corrupt.");
        TodoState unsupported = State("不支持的写入"); unsupported.Version = 99;
        rejected = false; try { store.Save(unsupported); } catch (NotSupportedException) { rejected = true; }
        Assert(rejected && main.SequenceEqual(File.ReadAllBytes(store.DataFilePath)), "Saving an unsupported schema changed the current document.");
    }

    private static void AssertNear(double actual, double expected, string message)
    {
        Assert(!Double.IsNaN(actual) && !Double.IsInfinity(actual) && Math.Abs(actual - expected) < 0.000000001, message + " Actual: " + actual + "; expected: " + expected);
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
