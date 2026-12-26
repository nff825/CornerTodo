using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace CornerTodo
{
    internal sealed class MigrationDataInfo
    {
        internal MigrationDataInfo(string directory, DateTime? modified, bool backup, int count, string fingerprint, string selectedDigest, bool damaged = false)
        {
            DirectoryPath = directory;
            LocationLabel = directory;
            LastModified = modified;
            FromBackup = backup;
            IsDamaged = damaged;
            TaskCount = count;
            Fingerprint = fingerprint;
            this.selectedDigest = selectedDigest;
        }

        public string DirectoryPath { get; private set; }
        public bool Exists { get { return LastModified.HasValue; } }
        public int TaskCount { get; private set; }
        public DateTime? LastModified { get; private set; }
        public bool FromBackup { get; private set; }
        public bool IsDamaged { get; private set; }
        public string LocationLabel { get; internal set; }
        internal string Fingerprint { get; private set; }
        private readonly string selectedDigest;

        public bool SameDataAs(MigrationDataInfo other)
        {
            return Exists && other != null && selectedDigest == other.selectedDigest;
        }
    }

    internal sealed class MigrationResult
    {
        public MigrationResult(TodoState state, string backupDirectory, string committedDigest)
        {
            State = state;
            BackupDirectory = backupDirectory;
            CommittedDigest = committedDigest;
        }
        public TodoState State { get; private set; }
        public string BackupDirectory { get; private set; }
        public string CommittedDigest { get; private set; }
    }

    internal sealed partial class DataMigrationService
    {
        private const string DataFile = "todos.json";
        private readonly string currentDirectory;

        public DataMigrationService(string currentDirectory)
        {
            this.currentDirectory = LaunchOptions.NormalizeDirectory(currentDirectory);
        }

        public MigrationDataInfo Inspect(string directory)
        {
            return ReadSnapshot(LaunchOptions.NormalizeDirectory(directory)).Info;
        }

        // Only the active, already protected destination may contain unreadable
        // documents. Sources must always pass normal schema and content validation.
        public MigrationDataInfo InspectRecoveryTarget()
        {
            MigrationDataInfo info = ReadSnapshot(currentDirectory, true).Info;
            if (!info.IsDamaged) throw new InvalidOperationException("当前数据已变化，请退出并重新启动待办，重新读取数据。");
            return info;
        }

        public List<MigrationDataInfo> FindCandidates(IEnumerable<string> knownDirectories)
        {
            var results = new List<MigrationDataInfo>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { currentDirectory };
            foreach (string path in knownDirectories)
            {
                try
                {
                    if (String.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path)) continue;
                    string directory = LaunchOptions.NormalizeDirectory(path);
                    if (!seen.Add(directory)) continue;
                    MigrationDataInfo info = Inspect(directory);
                    if (info.Exists) results.Add(info);
                }
                // A stale history entry must not prevent another location being offered.
                // Manual selection uses Inspect directly and reports its precise error.
                catch (UnauthorizedAccessException) { }
                catch (IOException) { }
                catch (InvalidDataException) { }
                catch (ArgumentException) { }
                catch (NotSupportedException) { }
                catch (System.Security.SecurityException) { }
            }
            return results;
        }

        public MigrationResult Import(MigrationDataInfo source, MigrationDataInfo current)
        {
            if (source == null || !source.Exists) throw new InvalidDataException("所选目录没有可导入的数据。");
            if (current == null || !String.Equals(current.DirectoryPath, currentDirectory, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("请先查看当前目录的数据。");
            if (String.Equals(source.DirectoryPath, currentDirectory, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("所选文件夹就是当前数据目录。");

            // The old Windows releases use this same named instance token for their data directory.
            // Reserve the source until commit so a second instance cannot start writing it.
            string sourceKey = LaunchOptions.GetInstanceKey(source.DirectoryPath, false);
            bool acquiredSource;
            using (var sourceToken = new Mutex(false, @"Local\CornerTodo-" + sourceKey, out acquiredSource))
            {
                if (!acquiredSource) throw new IOException("旧目录的待办仍在运行，请先从旧程序菜单退出，再重试。");
                return CommitImport(source, current);
            }
        }

        public MigrationResult StartEmpty(MigrationDataInfo current)
        {
            if (current == null || !current.IsDamaged || !String.Equals(current.DirectoryPath, currentDirectory, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("仅在当前数据无法读取时允许新建清单。");
            return CommitImport(null, current);
        }

        private MigrationResult CommitImport(MigrationDataInfo source, MigrationDataInfo current)
        {
            string key = LaunchOptions.GetInstanceKey(currentDirectory, false);
            bool acquired;
            using (var token = new Mutex(false, @"Local\CornerTodo-Import-" + key, out acquired))
            {
                if (!acquired) throw new IOException("此目录已在导入数据，请稍后重试。");
                try { return ImportSnapshots(source, current); }
                catch (PathTooLongException ex) {
                    throw new PathTooLongException("数据或备份路径过长。请将程序与 Data 文件夹一起移到较短的路径（如 D:\\Todo），再重新启动并导入。", ex);
                }
            }
        }

        private MigrationResult ImportSnapshots(MigrationDataInfo sourceInfo, MigrationDataInfo currentInfo)
        {
            string sourceLocation = sourceInfo == null ? null : PhysicalDirectory(sourceInfo.DirectoryPath);
            string destinationLocation = PhysicalDirectory(currentDirectory);
            string archiveRoot = Path.Combine(currentDirectory, "ImportBackups");
            string archiveLocation = destinationLocation + "\\ImportBackups";
            if (sourceLocation != null && (AtOrBelow(destinationLocation, sourceLocation) || AtOrBelow(archiveLocation, sourceLocation)))
                throw new InvalidOperationException("当前数据或备份目录位于所选来源内，请另选独立的旧数据文件夹。");
            if (!String.Equals(PhysicalDirectory(archiveRoot), archiveLocation, StringComparison.OrdinalIgnoreCase))
                throw new IOException("ImportBackups 指向其他目录，无法在当前数据目录内安全备份。");
            Snapshot source = sourceInfo == null ? null : ReadSnapshot(sourceInfo.DirectoryPath);
            Snapshot current = ReadSnapshot(currentDirectory, currentInfo.IsDamaged);
            if (source != null) CheckUnchanged(sourceInfo, source);
            CheckUnchanged(currentInfo, current);
            if (source != null && source.Info.Fingerprint == current.Info.Fingerprint)
                throw new InvalidOperationException("所选目录与当前目录的数据完全相同，无需导入。");
            TodoState replacement = source == null ? new TodoState() : source.State;
            byte[] bytes = source == null ? new TodoStore(currentDirectory).SerializeDocument(replacement) : source.Selected.Bytes;
            string token = Guid.NewGuid().ToString("N");
            DateTime now = DateTime.Now;
            string archive = Path.Combine(archiveRoot, now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" + token.Substring(0, 8));
            if (!FitsArchive(archive))
                archive = Path.Combine(archiveRoot, now.ToString("yyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" + token.Substring(0, 5));
            // Only the two data documents belong to the snapshot. Never traverse linked folders,
            // logs or prior migration archives (the chosen source may itself be an archive).
            string pending = Path.Combine(archiveRoot, ".partial-" + token.Substring(0, 10));
            if (!FitsArchive(pending) || !FitsArchive(archive)) throw new PathTooLongException();
            if (Directory.Exists(pending) || Directory.Exists(archive)) throw new IOException("备份目录已存在，请重试。");
            try
            {
                current.Archive(Path.Combine(pending, "BeforeImport"));
                if (source != null) source.Archive(Path.Combine(pending, "Source"));
                Directory.Move(pending, archive);
            }
            finally
            {
                // Remove only names created for this operation. Following an interruption
                // a remaining .partial directory is distinguishable from a completed backup.
                RemovePartialArchive(pending);
            }
            string staged = Path.Combine(currentDirectory, ".import-" + token + ".tmp");
            string target = Path.Combine(currentDirectory, DataFile);
            try
            {
                WriteVerified(staged, bytes);
                var result = new MigrationResult(replacement, archive, TodoStore.DocumentDigest(bytes));
                if (source != null) CheckUnchanged(sourceInfo, ReadSnapshot(sourceInfo.DirectoryPath));
                // Coordinate the last check and replacement with ordinary saves.
                // Return this commit's digest even if the file changes again before
                // the UI adopts the imported snapshot.
                using (TodoStore.AcquireWriter(currentDirectory))
                {
                    CheckUnchanged(currentInfo, ReadSnapshot(currentDirectory, currentInfo.IsDamaged));
                    // A damaged main must never replace a known-good rolling backup.
                    if (current.Main != null)
                        File.Replace(staged, target, current.Info.FromBackup || current.Info.IsDamaged ? null : target + ".bak", true);
                    else
                        File.Move(staged, target);
                }
                return result;
            }
            finally
            {
                // Cleanup must not turn a successful commit into a reported failure.
                try { File.Delete(staged); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        private static bool FitsArchive(string directory)
        {
            // The portable .NET Framework build must work with legacy Windows
            // path limits for both the staging tree and the final backup.
            string before = Path.Combine(directory, "BeforeImport");
            return before.Length < 248 && Path.Combine(before, DataFile + ".bak").Length < 260;
        }

        private static void RemovePartialArchive(string pending)
        {
            try
            {
                if (!Directory.Exists(pending)) return;
                if ((File.GetAttributes(pending) & FileAttributes.ReparsePoint) != 0) return;
                foreach (string name in new[] { "BeforeImport", "Source" })
                {
                    string directory = Path.Combine(pending, name);
                    if (!Directory.Exists(directory)) continue;
                    if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) return;
                    File.Delete(Path.Combine(directory, DataFile));
                    File.Delete(Path.Combine(directory, DataFile + ".bak"));
                    Directory.Delete(directory, false);
                }
                Directory.Delete(pending, false);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private static bool AtOrBelow(string directory, string parent)
        {
            return directory.Equals(parent, StringComparison.OrdinalIgnoreCase) ||
                directory.StartsWith(parent.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
        }

        // Resolve directory junctions before deciding where backups can be written. A fresh
        // destination may not exist yet; resolve its nearest existing ancestor first.
        private static string PhysicalDirectory(string path)
        {
            using (SafeFileHandle handle = CreateFile(path, 0, FileShare.ReadWrite | FileShare.Delete,
                IntPtr.Zero, FileMode.Open, 0x02000000, IntPtr.Zero))
            {
                if (handle.IsInvalid)
                {
                    int error = Marshal.GetLastWin32Error();
                    if (error == 2 || error == 3)
                    {
                        string parent = Path.GetDirectoryName(path);
                        if (!String.IsNullOrEmpty(parent)) return PhysicalDirectory(parent) + "\\" + Path.GetFileName(path);
                    }
                    throw new IOException("无法确认数据文件夹的位置。", new Win32Exception(error));
                }
                var buffer = new StringBuilder(32768);
                uint length = GetFinalPathNameByHandle(handle, buffer, (uint)buffer.Capacity, 0);
                if (length == 0 || length >= buffer.Capacity)
                    throw new IOException("无法读取数据文件夹的实际位置。", new Win32Exception(Marshal.GetLastWin32Error()));
                return buffer.ToString().TrimEnd('\\');
            }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFile(string path, uint access, FileShare share, IntPtr security,
            FileMode disposition, uint flags, IntPtr template);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetFinalPathNameByHandle(SafeFileHandle handle, StringBuilder path, uint capacity, uint flags);

        private static void CheckUnchanged(MigrationDataInfo expected, Snapshot actual)
        {
            if (expected.Fingerprint != actual.Info.Fingerprint)
                throw new IOException("预览后数据已变化，请重新打开导入窗口，核对条数后再导入。");
        }

        private sealed class DataDocument
        {
            public byte[] Bytes;
            public DateTime Modified;
            public string Digest;

            public static DataDocument Read(string path)
            {
                try
                {
                    using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                    {
                        // TodoStore accepts up to 16M JSON characters; allow four bytes per character plus BOM.
                        if (stream.Length > 64L * 1024 * 1024 + 4) throw new InvalidDataException("待办数据文件过大。");
                        byte[] bytes = new byte[(int)stream.Length];
                        int offset = 0;
                        while (offset < bytes.Length)
                        {
                            int length = stream.Read(bytes, offset, bytes.Length - offset);
                            if (length == 0) throw new EndOfStreamException("读取待办数据时文件发生变化。");
                            offset += length;
                        }
                        return new DataDocument { Bytes = bytes, Modified = File.GetLastWriteTime(path),
                            Digest = TodoStore.DocumentDigest(bytes) };
                    }
                }
                catch (FileNotFoundException) { return null; }
                catch (DirectoryNotFoundException) { return null; }
            }
        }

        private sealed class Snapshot
        {
            public DataDocument Main, Backup, Selected;
            public TodoState State;
            public MigrationDataInfo Info;

            public void Archive(string directory)
            {
                Directory.CreateDirectory(directory);
                if (Main != null) WriteVerified(Path.Combine(directory, DataFile), Main.Bytes);
                if (Backup != null) WriteVerified(Path.Combine(directory, DataFile + ".bak"), Backup.Bytes);
                if (Main == null && Backup == null)
                    WriteVerified(Path.Combine(directory, DataFile), new TodoStore(directory).SerializeDocument(State));
            }
        }

        private static Snapshot ReadSnapshot(string directory, bool allowDamaged = false)
        {
            var store = new TodoStore(directory);
            var snapshot = new Snapshot { Main = DataDocument.Read(store.DataFilePath),
                Backup = DataDocument.Read(store.DataFilePath + ".bak") };
            string error = null;
            foreach (DataDocument document in new[] { snapshot.Main, snapshot.Backup })
            {
                if (document == null) continue;
                using (var reader = new StreamReader(new MemoryStream(document.Bytes, false), new UTF8Encoding(false, true), true))
                {
                    if (store.TryReadDocument(reader, out snapshot.State, out error))
                    {
                        snapshot.Selected = document;
                        break;
                    }
                }
            }
            bool damaged = snapshot.Selected == null && (snapshot.Main != null || snapshot.Backup != null);
            if (snapshot.Selected == null)
            {
                if (damaged && !allowDamaged)
                    throw new InvalidDataException("没有可读取的待办数据：" + error);
                snapshot.State = new TodoState();
            }
            string fingerprint = (snapshot.Main == null ? "-" : snapshot.Main.Digest) + ":" +
                (snapshot.Backup == null ? "-" : snapshot.Backup.Digest);
            snapshot.Info = new MigrationDataInfo(directory, snapshot.Selected == null ? (DateTime?)null : snapshot.Selected.Modified,
                snapshot.Selected != null && snapshot.Selected == snapshot.Backup, snapshot.State.Items.Count, fingerprint,
                snapshot.Selected == null ? null : snapshot.Selected.Digest, damaged);
            return snapshot;
        }

        private static void WriteVerified(string path, byte[] bytes)
        {
            using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
                stream.Position = 0;
                using (var hash = SHA256.Create())
                {
                    string actual = Convert.ToBase64String(hash.ComputeHash(stream));
                    if (actual != Convert.ToBase64String(hash.ComputeHash(bytes)))
                        throw new IOException("备份或临时文件写入校验失败。");
                }
            }
        }
    }
}
