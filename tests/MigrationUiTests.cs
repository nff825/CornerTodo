using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using CornerTodo;

internal static class MigrationUiTests
{
    internal static void Run(string suiteRoot)
    {
        string root = Path.Combine(suiteRoot, "import-ui");
        string source = Path.Combine(root, "old"), target = Path.Combine(root, "new");
        var history = new DataLocationHistory(Path.Combine(root, "history"));
        Check(!history.WasOffered(target) && history.RecentDirectory() == null, "History starts empty");
        history.Record(source, true);
        history.Record(target, false);
        Check(history.WasOffered(target) && history.RecentDirectory() == source, "Closing acknowledges location without changing recent");
        history.Record(target, true);
        Check(history.RecentDirectory() == target, "Selecting current explicitly remembers it");
        Check(LaunchOptions.Parse(new[] { "--data-dir", target }, root).HasExplicitDataDirectory &&
            !LaunchOptions.Parse(new string[0], root).HasExplicitDataDirectory, "Explicit data path is isolated from desktop discovery");
        var old = new TodoState(); old.Items.Add(new TodoItem { Id = "import-ui-item", Text = "示例事项", CreatedAt = DateTime.Today, DueDate = DateTime.Today.AddDays(4) });
        old.Settings.AlwaysOnTop = true;
        new TodoStore(source).Save(old);
        var store = new TodoStore(target);
        store.Save(new TodoState());
        var service = new DataMigrationService(target);
        var candidates = service.FindCandidates(new[] { source });
        var window = new MainWindow(store, store.Load(), true, false);
        try {
            var dismissed = new DataImportWindow(service, service.Inspect(target), candidates);
            ClickOnLoad(dismissed, "继续使用当前数据");
            Check(dismissed.ShowDialog() != true && dismissed.UseCurrent && dismissed.Imported == null && store.Load().Items.Count == 0,
                "Continuing with current leaves data intact");
            var dialog = new DataImportWindow(service, service.Inspect(target), candidates);
            dialog.SelectSource(target);
            dialog.SelectSource(Directory.CreateDirectory(Path.Combine(root, "empty-source")).FullName);
            Check(Buttons(dialog).Single(button => Object.Equals(button.Content, "备份并导入")).IsEnabled,
                "An invalid manual path cleared the only good source.");
            ClickOnLoad(dialog, "备份并导入");
            Check(dialog.ShowDialog() == true && dialog.Imported != null, "Import action commits");
            window.ApplyImportedState(dialog.Imported);
            Check(window.CurrentState.Items.Single().Id == "import-ui-item" && window.Topmost, "Main panel adopts imported tasks and layer");
            Check(window.TrySetEdgeAutoHide(true) && store.Load().Items.Single().Id == "import-ui-item", "Next session write retains imported tasks");
            Check(new TodoStore(Path.Combine(dialog.Imported.BackupDirectory, "BeforeImport")).Load().Items.Count == 0, "Before-import backup remains available");
        }
        finally { window.Dispose(); window.Close(); }
        CheckFirstRun(root, source);
        CheckRecovery(root, source);
        CheckDailyHistory(root, old);
        Console.WriteLine("  OK Migration UI comparison, keep/import choices, live settings and next save");
    }

    private static void CheckDailyHistory(string root, TodoState sample)
    {
        string folder = Path.Combine(root, "daily");
        var service = new DataMigrationService(folder);
        var store = new TodoStore(folder);
        store.Save(sample);
        Check(!FirstRunShowsOffer(folder, new DataLocationHistory(Path.Combine(root, "daily-history"))) &&
            service.FindDailyBackups().Count == 1, "Loading a populated store must create one daily backup without a prompt.");
        store.Save(new TodoState());
        var known = new DataLocationHistory(Path.Combine(root, "daily-history"));
        Check(!FirstRunShowsOffer(folder, known), "A deliberately empty document must not trigger backup recovery.");
        var history = service.FindDailyBackups();
        var cancel = new DataImportWindow(service, service.Inspect(folder), history, true);
        Check(Labels(cancel).Contains("0 条待办") && !Labels(cancel).Contains("暂无存档"),
            "An existing empty document was presented as lost.");
        Check(Labels(cancel).Any(label => label.Contains("当前 0 条待办") && label.Contains("所选的 1 条待办") && label.Contains("不会合并")),
            "Restore warning should name both counts and explain replacement.");
        ClickOnLoad(cancel, "取消");
        Check(cancel.ShowDialog() != true && store.Load().Items.Count == 0, "Cancel does not restore history");
        var restore = new DataImportWindow(service, service.Inspect(folder), history, true);
        ClickOnLoad(restore, "备份并恢复");
        Check(restore.ShowDialog() == true && store.Load().Items.Count == 1, "Restore a selected date");
        File.Move(store.DataFilePath, Path.Combine(folder, "missing-main"));
        if (File.Exists(store.DataFilePath + ".bak")) File.Move(store.DataFilePath + ".bak", Path.Combine(folder, "missing-backup"));
        Check(FirstRunShowsOffer(folder, known, "恢复历史备份"), "An acknowledged directory with only daily backups needs recovery.");
        Check(FirstRunShowsOffer(folder, null, "恢复历史备份"), "Local snapshots are available even with discovery disabled.");
        Check(!File.Exists(store.DataFilePath), "Closing recovery created a new empty document.");
        var missing = new DataImportWindow(service, service.Inspect(folder), service.FindDailyBackups(), true);
        Check(Labels(missing).Contains("暂无存档") && Labels(missing).Contains("待恢复") &&
            !Labels(missing).Contains("0 条待办") && !Labels(missing).Contains("首次使用"),
            "Missing data must not be presented as a deliberately empty document.");
        ClickOnLoad(missing, "恢复备份");
        Check(missing.ShowDialog() == true && store.Load().Items.Single().Id == "import-ui-item", "Restore when both documents are missing");
    }

    private static void CheckRecovery(string root, string source)
    {
        string target = Directory.CreateDirectory(Path.Combine(root, "damaged")).FullName;
        var store = new TodoStore(target);
        File.WriteAllText(store.DataFilePath, "damaged");
        File.WriteAllText(store.DataFilePath + ".bak", "also damaged");
        Check(FirstRunShowsOffer(target, null) && File.ReadAllText(store.DataFilePath) == "damaged" &&
            File.ReadAllText(store.DataFilePath + ".bak") == "also damaged", "Cancelled recovery wrote over original files.");
        var history = new DataLocationHistory(Path.Combine(root, "known-history"));
        history.Record(target, true);
        Check(FirstRunShowsOffer(target, history), "An existing history entry suppressed recovery.");
        var window = new MainWindow(store, store.Load(), true, false);
        try {
            var service = new DataMigrationService(target);
            var dialog = new DataImportWindow(service, service.InspectRecoveryTarget(), service.FindCandidates(new[] { source }));
            ClickOnLoad(dialog, "备份并恢复");
            Check(dialog.ShowDialog() == true && dialog.Imported != null, "Recovery did not commit.");
            window.ApplyImportedState(dialog.Imported);
            Check(!store.RecoveryRequired && window.TrySetEdgeAutoHide(true) && store.Load().Items.Single().Id == "import-ui-item",
                "Recovery left saving disabled or saved a stale empty state.");
        }
        finally { window.Dispose(); window.Close(); }
    }

    private static void CheckFirstRun(string root, string source)
    {
        string target = Path.Combine(root, "fresh");
        var recent = new DataLocationHistory(Path.Combine(root, "first-run-history"));
        recent.Record(source, true);
        Check(FirstRunShowsOffer(target, recent), "Fresh manual launch discovers recent data");
        Check(!FirstRunShowsOffer(target, recent) && recent.RecentDirectory() == source,
            "Closing the first-run prompt is remembered and keeps the previous daily path");

        string copy = Path.Combine(root, "copy");
        Directory.CreateDirectory(copy);
        File.Copy(Path.Combine(source, "todos.json"), Path.Combine(copy, "todos.json"));
        Check(!FirstRunShowsOffer(copy, recent), "An identical data copy needs no import prompt");
        Check(recent.RecentDirectory() == copy, "The new working copy should be remembered");
        Check(!FirstRunShowsOffer(source, recent) && recent.RecentDirectory() == source,
            "Returning to a known, populated folder should refresh its location without another prompt");
        Check(FirstRunShowsOffer(Path.Combine(root, "third"), recent) && recent.RecentDirectory() == source,
            "A third folder should find the last working directory and keep it after dismissal");

        var emptyHistory = new DataLocationHistory(Path.Combine(root, "empty-history"));
        emptyHistory.Record(Path.Combine(root, "removed-old-location"), true);
        Check(!FirstRunShowsOffer(Path.Combine(root, "empty"), emptyHistory) &&
            emptyHistory.RecentDirectory() == Path.Combine(root, "removed-old-location"),
            "A new empty folder does not displace a prior daily location");
        Check(!File.Exists(Path.Combine(root, "empty", "todos.json")), "Unchanged initial geometry wrote an empty data file.");
    }

    private static bool FirstRunShowsOffer(string target, DataLocationHistory history, string expectedTitle = null)
    {
        var store = new TodoStore(target);
        var window = new MainWindow(store, new TodoSession(store, store.Load(), false), true, false,
            new UnavailableStartupManager(null), null, new ApplicationInteraction(), locationHistory: history);
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(15) };
        bool sawDialog = false;
        timer.Tick += delegate {
            var dialog = Application.Current.Windows.OfType<DataImportWindow>().FirstOrDefault(item => item.IsVisible);
            if (dialog != null) { sawDialog = expectedTitle == null || dialog.Title == expectedTitle; dialog.Close(); }
        };
        try {
            timer.Start();
            window.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            window.SaveGeometry(); window.SaveGeometry();
        }
        finally { timer.Stop(); window.Dispose(); window.Close(); }
        return sawDialog;
    }

    private static void ClickOnLoad(Window dialog, string label)
    {
        dialog.ShowInTaskbar = false; dialog.Left = -10000; dialog.Top = -10000;
        dialog.ContentRendered += delegate {
            try { Buttons(dialog).Single(button => Object.Equals(button.Content, label)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
            finally { if (dialog.IsVisible) dialog.Close(); }
        };
    }

    private static IEnumerable<string> Labels(DependencyObject element)
    {
        var label = element as TextBlock;
        if (label != null) yield return label.Text;
        foreach (object child in LogicalTreeHelper.GetChildren(element)) {
            var nested = child as DependencyObject;
            if (nested != null)
                foreach (string text in Labels(nested)) yield return text;
        }
    }

    private static IEnumerable<Button> Buttons(DependencyObject element)
    {
        var button = element as Button;
        if (button != null) yield return button;
        foreach (object child in LogicalTreeHelper.GetChildren(element)) {
            var nested = child as DependencyObject;
            if (nested != null)
                foreach (Button found in Buttons(nested)) yield return found;
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
