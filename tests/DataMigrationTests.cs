using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using CornerTodo;

internal static class DataMigrationTests
{
    private static readonly byte[] Broken = { 0xff, 0xfb, 0x55 };
    private static string root;
    private static int checks;

    [STAThread]
    public static int Main()
    {
        root = Path.Combine(Path.GetTempPath(), "CornerTodo-Migration-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            InspectIsReadOnly();
            ImportAndRestore();
            DailyBackups();
            EmptyTargetAndLegacySource();
            UnusableInputs();
            RecoverDamagedDestination();
            LongDirectories();
            StalePreviews();
            ConcurrentImportAndSave();
            RunningSourceAndFailedCommit();
            OverlapIsRejected();
            Console.WriteLine("Data migration: {0} checks passed.", checks);
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
        finally { Directory.Delete(root, true); }
    }

    private static void DailyBackups()
    {
        string folder = Folder("daily");
        var store = new TodoStore(folder);
        var service = new DataMigrationService(folder);
        DateTime first = new DateTime(2026, 12, 28);
        Check(!service.SaveDailyBackup(first), "Missing data must not create history.");
        store.Save(Example(0));
        Check(!service.SaveDailyBackup(first), "Empty data must not occupy today's slot.");
        for (int i = 0; i < 9; i++) {
            store.Save(Example(i + 1));
            Check(service.SaveDailyBackup(first.AddDays(i)), "Snapshot not saved.");
        }
        store.Save(Example(10));
        service.SaveDailyBackup(first.AddDays(8).AddHours(17));
        var history = service.FindDailyBackups();
        Check(history.Count == 7 && history[0].TaskCount == 9 && history[6].TaskCount == 3,
            "Same day overwrite, order or rotation failed.");
        string keep = Path.Combine(history[6].DirectoryPath, "private.txt");
        File.WriteAllText(keep, "keep");
        service.SaveDailyBackup(first.AddDays(9));
        Check(File.ReadAllText(keep) == "keep" && service.FindDailyBackups().Count == 7, "Rotation deleted unrelated files or retained an extra date.");
        File.WriteAllText(Path.Combine(history[2].DirectoryPath, "todos.json"), "{}");
        Check(!service.FindDailyBackups().Any(x => x.DirectoryPath == history[2].DirectoryPath), "Altered snapshot offered.");
        var restored = service.Import(history[1], service.Inspect(folder));
        Check(store.Load().Items.Count == 8 && restored.State.Settings.AlwaysOnTop, "Daily restore lost data or settings.");
        Check(new TodoStore(Path.Combine(restored.BackupDirectory, "BeforeImport")).Load().Items.Count == 10,
            "Daily restore did not archive current data.");
        File.WriteAllBytes(store.DataFilePath, Broken);
        File.WriteAllBytes(store.DataFilePath + ".bak", Broken);
        Expect<InvalidDataException>(() => service.SaveDailyBackup(first.AddDays(10)));
        service.Import(history[0], service.InspectRecoveryTarget());
        Check(store.Load().Items.Count == 9, "Restore into damaged target failed.");
    }

    private static void InspectIsReadOnly()
    {
        string current = Path.Combine(root, "absent"), source = Folder("read-only");
        var service = new DataMigrationService(current);
        Check(!service.Inspect(current).Exists && !Directory.Exists(current), "Empty preview created files.");
        var store = new TodoStore(source);
        var state = Example(0); state.Settings.AlwaysOnTop = true;
        store.Save(state);
        Check(service.Inspect(source).Exists && service.Inspect(source).TaskCount == 0, "Lost settings-only data.");
        File.Move(store.DataFilePath, store.DataFilePath + ".bak");
        File.WriteAllBytes(store.DataFilePath, Broken);
        MigrationDataInfo fallback = service.Inspect(source);
        Check(fallback.FromBackup && fallback.LastModified.HasValue, "No backup preview.");
        Check(File.ReadAllBytes(store.DataFilePath).SequenceEqual(Broken) &&
            Directory.GetFiles(source).Length == 2, "Read-only discovery repaired damaged data.");
        var result = service.FindCandidates(new[] { current, source, source + Path.DirectorySeparatorChar,
            Path.Combine(root, "no data"), "relative", "bad\0path", null });
        Check(result.Count == 1 && result[0].DirectoryPath == source, "Candidate filtering failed.");
    }

    private static void ImportAndRestore()
    {
        string current = Folder("当前 1"), source = Folder("旧 14");
        var currentStore = new TodoStore(current);
        currentStore.Save(Example(2)); currentStore.Save(Example(1));
        var sourceStore = new TodoStore(source);
        sourceStore.Save(Example(3)); sourceStore.Save(Example(14));
        var sourceBytes = File.ReadAllBytes(sourceStore.DataFilePath);
        var currentBytes = File.ReadAllBytes(currentStore.DataFilePath);
        var previous = File.ReadAllBytes(currentStore.DataFilePath + ".bak");
        var service = new DataMigrationService(current);
        var result = service.Import(service.Inspect(source), service.Inspect(current));
        Check(result.State.Items.Count == 14 && result.State.Settings.AlwaysOnTop, "Wrong in-memory state.");
        Check(File.ReadAllBytes(currentStore.DataFilePath).SequenceEqual(sourceBytes), "Active document differs from source.");
        Check(service.Inspect(current).SameDataAs(service.Inspect(source)),
            "Different rolling backups hid that the active documents already match.");
        Check(File.ReadAllBytes(sourceStore.DataFilePath).SequenceEqual(sourceBytes) &&
            Directory.GetFiles(source).Length == 2, "Import altered source.");
        string before = Path.Combine(result.BackupDirectory, "BeforeImport");
        Check(File.ReadAllBytes(Path.Combine(before, "todos.json")).SequenceEqual(currentBytes) &&
            File.ReadAllBytes(Path.Combine(before, "todos.json.bak")).SequenceEqual(previous), "Bad destination archive.");
        Check(File.ReadAllBytes(Path.Combine(result.BackupDirectory, "Source", "todos.json.bak"))
            .SequenceEqual(File.ReadAllBytes(sourceStore.DataFilePath + ".bak")), "Source recovery file lost.");
        var restored = service.Import(service.Inspect(before), service.Inspect(current));
        Check(restored.State.Items.Count == 1 && currentStore.Load().Items.Count == 1, "Nested backup restoration failed.");
        Check(File.ReadAllBytes(Path.Combine(before, "todos.json")).SequenceEqual(currentBytes),
            "Restoration changed its source backup.");
    }

    private static void EmptyTargetAndLegacySource()
    {
        string current = Path.Combine(root, "fresh"), source = Folder("legacy");
        var service = new DataMigrationService(current);
        string recovery = Path.Combine(source, "todos.json.bak");
        File.WriteAllText(recovery, "{\"Version\":1,\"Items\":[]}", new UTF8Encoding(true));
        byte[] bytes = File.ReadAllBytes(recovery);
        var result = service.Import(service.Inspect(source), service.Inspect(current));
        Check(!File.Exists(Path.Combine(source, "todos.json")) && File.ReadAllBytes(recovery).SequenceEqual(bytes),
            "Old backup-only directory was modified.");
        Check(File.ReadAllBytes(Path.Combine(current, "todos.json")).SequenceEqual(bytes) &&
            result.State.Version == TodoState.CurrentVersion, "Legacy backup-only data not readable.");
        Check(service.Inspect(Path.Combine(result.BackupDirectory, "BeforeImport")).Exists, "Empty current was not restorable.");
    }

    private static void UnusableInputs()
    {
        string current = Folder("safe"), source = Folder("future");
        var store = new TodoStore(current); store.Save(Example(1));
        var service = new DataMigrationService(current);
        string file = Path.Combine(source, "todos.json");
        File.WriteAllText(file, "{\"Version\":9999,\"Items\":[]}");
        File.WriteAllText(file + ".bak", "{\"Version\":1,\"Items\":[]}");
        Expect<NotSupportedException>(() => service.Inspect(source));
        Check(service.FindCandidates(new[] { source }).Count == 0 && !File.Exists(Path.Combine(source, "todos.json.corrupt")),
            "Future document became an import candidate.");
        File.WriteAllBytes(file, Broken); File.WriteAllBytes(file + ".bak", Broken);
        Expect<InvalidDataException>(() => service.Inspect(source));
        Expect<InvalidOperationException>(() => service.Import(service.Inspect(current), service.Inspect(current)));
        Check(store.Load().Items.Count == 1 && Directory.GetDirectories(current).Length == 0, "Bad input changed current data.");
    }

    private static void RecoverDamagedDestination()
    {
        string current = Folder("damaged"), source = Folder("known-good");
        var store = new TodoStore(current);
        new TodoStore(source).Save(Example(14));
        var service = new DataMigrationService(current);
        File.WriteAllBytes(store.DataFilePath, Broken);
        File.WriteAllText(store.DataFilePath + ".bak", "malformed");
        store.Load();
        Expect<InvalidDataException>(() => service.Inspect(current));
        var old = service.InspectRecoveryTarget();
        Check(old.IsDamaged && !old.Exists, "Damaged data confused with a healthy source.");
        Expect<InvalidDataException>(() => service.Import(old, old));
        File.WriteAllText(store.DataFilePath + ".bak", "modified");
        Expect<IOException>(() => service.StartEmpty(old));
        Expect<IOException>(() => service.Import(service.Inspect(source), old));
        var result = service.Import(service.Inspect(source), service.InspectRecoveryTarget());
        string before = Path.Combine(result.BackupDirectory, "BeforeImport", "todos.json");
        Check(File.ReadAllBytes(before).SequenceEqual(Broken) && File.ReadAllText(before + ".bak") == "modified" &&
            store.Load().Items.Count == 14 && !store.RecoveryRequired, "Recovery did not preserve both damaged files or load the healthy source.");
        Expect<InvalidOperationException>(() => service.InspectRecoveryTarget());
        Expect<InvalidOperationException>(() => service.StartEmpty(service.Inspect(current)));
        File.WriteAllBytes(store.DataFilePath, Broken);
        var reset = service.StartEmpty(service.InspectRecoveryTarget());
        Check(store.Load().Items.Count == 0 && !store.RecoveryRequired &&
            File.ReadAllBytes(Path.Combine(reset.BackupDirectory, "BeforeImport", "todos.json")).SequenceEqual(Broken),
            "Explicit reset did not keep the originals.");
    }

    private static void LongDirectories()
    {
        string source = Folder("length-source");
        new TodoStore(source).Save(Example(3));
        foreach (int length in new[] { 180, 197, 210 }) {
            if (root.Length + 1 >= length) continue;
            string target = Folder(new string((char)('a' + length % 26), length - root.Length - 1));
            var service = new DataMigrationService(target);
            var store = new TodoStore(target);
            if (length != 180) { store.Save(Example(1)); store.Save(Example(2)); }
            if (length == 210) {
                try { service.Import(service.Inspect(source), service.Inspect(target)); throw new Exception("Unexpected long path success."); }
                catch (PathTooLongException ex) { Check(ex.Message.Contains("较短") && store.Load().Items.Count == 2 &&
                    !Directory.Exists(Path.Combine(target, "ImportBackups")), "Path limit discovered too late or without guidance."); }
                continue;
            }
            var result = service.Import(service.Inspect(source), service.Inspect(target));
            Check(store.Load().Items.Count == 3 && service.Inspect(Path.Combine(result.BackupDirectory, "BeforeImport")).TaskCount ==
                (length == 180 ? 0 : 2), "Long path import or its rollback copy failed.");
        }
    }

    private static void StalePreviews()
    {
        string current = Folder("changed-target"), source = Folder("changed-source");
        var store = new TodoStore(current); var old = new TodoStore(source);
        var service = new DataMigrationService(current);
        store.Save(Example(1)); old.Save(Example(2));
        MigrationDataInfo oldInfo = service.Inspect(source), currentInfo = service.Inspect(current);
        var edit = Example(2); edit.Items[0].Text = "Changed despite same item count"; old.Save(edit);
        Expect<IOException>(() => service.Import(oldInfo, currentInfo));
        store.Save(Example(3));
        Expect<IOException>(() => service.Import(service.Inspect(source), currentInfo));
        Check(store.Load().Items.Count == 3 && Directory.GetDirectories(current).Length == 0, "Stale preview committed.");
    }

    private static void RunningSourceAndFailedCommit()
    {
        string current = Folder("lock-target"), source = Folder("in-use");
        var store = new TodoStore(current); new TodoStore(source).Save(Example(4)); store.Save(Example(1));
        var service = new DataMigrationService(current);
        var old = service.Inspect(source); var target = service.Inspect(current);
        using (var running = new Mutex(false, @"Local\CornerTodo-" + LaunchOptions.GetInstanceKey(source, false)))
            Expect<IOException>(() => service.Import(old, target));
        // Allow reading and staging but deny rename of the destination at commit.
        using (var locked = new FileStream(store.DataFilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            Expect<IOException>(() => service.Import(old, target));
        Check(store.Load().Items.Count == 1 && Directory.GetFiles(current, ".import-*.tmp").Length == 0,
            "Failed replace left partial data.");
        Check(service.Import(old, target).State.Items.Count == 4, "Retry failed after a recoverable error.");
    }

    private static void ConcurrentImportAndSave()
    {
        string current = Folder("import-concurrent"), source = Folder("import-winner");
        var active = new TodoStore(current);
        active.Save(Example(1));
        var stale = new TodoSession(active, active.Load(), false);
        new TodoStore(source).Save(Example(2));
        var migration = new DataMigrationService(current);
        var previous = migration.Inspect(current);
        var requested = migration.Inspect(source);
        using (TodoStore.AcquireWriter(current))
        {
            bool refused = false;
            try { migration.Import(requested, previous); }
            catch (IOException) { refused = true; }
            catch (UnauthorizedAccessException) { refused = true; }
            Check(refused && migration.Inspect(current).TaskCount == 1, "Import bypassed the data writer lock.");
        }
        MigrationResult published = migration.Import(requested, previous);
        Expect<IOException>(() => stale.SetAlwaysOnTop(false));
        Check(stale.Snapshot().Settings.AlwaysOnTop && stale.Snapshot().Items.Count == 1,
            "A conflict advanced stale in-memory state.");

        // A second process can save between commit and adoption of the UI result.
        var external = new TodoStore(current);
        external.Load();
        external.Save(Example(3));
        stale.AdoptSavedState(published.State);
        active.AcceptCommittedRecovery(published.CommittedDigest);
        Expect<IOException>(() => stale.SetAlwaysOnTop(false));
        Check(active.Load().Items.Count == 3, "A late import acknowledgement accepted unrelated external data.");
    }

    private static TodoState Example(int count)
    {
        var state = new TodoState(); state.Settings.AlwaysOnTop = true;
        for (int i = 0; i < count; i++)
            state.Items.Add(new TodoItem { Id = i.ToString(), Text = "Task " + i, HasDeadline = false,
                CreatedAt = new DateTime(2026, 2, 1) });
        return state;
    }

    private static void OverlapIsRejected()
    {
        string current = Folder("nested"), source = Path.Combine(current, "ImportBackups");
        new TodoStore(source).Save(Example(4)); new TodoStore(current).Save(Example(1));
        var service = new DataMigrationService(current);
        Expect<InvalidOperationException>(() => service.Import(service.Inspect(source), service.Inspect(current)));
        Check(Directory.GetDirectories(source).Length == 0, "Archive was written into the old source itself.");
        string ancestor = Folder("ancestor"), nested = Path.Combine(ancestor, "new data");
        new TodoStore(ancestor).Save(Example(2)); service = new DataMigrationService(nested);
        Expect<InvalidOperationException>(() => service.Import(service.Inspect(ancestor), service.Inspect(nested)));
        Check(!Directory.Exists(nested), "A rejected overlap created data under source.");
    }

    private static string Folder(string name)
    {
        return Directory.CreateDirectory(Path.Combine(root, name)).FullName;
    }

    private static void Expect<T>(Action action) where T : Exception
    {
        try { action(); } catch (T) { checks++; return; }
        throw new Exception("Expected " + typeof(T).Name);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        checks++;
    }
}
