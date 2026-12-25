using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace CornerTodo
{
    internal sealed partial class DataMigrationService
    {
        private const int DailyLimit = 7;
        private const string Marker = "CornerTodo.daily";

        private string DailyRoot()
        {
            string root = Path.Combine(currentDirectory, "DailyBackups");
            if (!String.Equals(PhysicalDirectory(root), PhysicalDirectory(currentDirectory) + "\\DailyBackups",
                StringComparison.OrdinalIgnoreCase))
                throw new IOException("DailyBackups 指向其他目录，已跳过每日备份。");
            return root;
        }

        // One immutable, validated copy of the persisted document per local date.
        // No generated placeholder, migration archives or linked files are copied.
        internal bool SaveDailyBackup(DateTime localDate)
        {
            string root = DailyRoot();
            string name = localDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            string target = Path.Combine(root, name);
            if (Directory.Exists(target)) {
                if (ReadDaily(target) == null) throw new IOException("当天的备份目录已存在但无法校验，已保留原文件。");
                return true;
            }
            Snapshot document = ReadSnapshot(currentDirectory);
            if (document.Selected == null || (document.State.Items.Count == 0 && document.State.RecurringRules.Count == 0))
                return false;
            string pending = Path.Combine(root, ".tmp-" + Guid.NewGuid().ToString("N").Substring(0, 12));
            if (Directory.Exists(pending)) throw new IOException("临时备份目录已存在。");
            Directory.CreateDirectory(pending);
            try {
                WriteVerified(Path.Combine(pending, DataFile), document.Selected.Bytes);
                WriteVerified(Path.Combine(pending, Marker), Encoding.ASCII.GetBytes(name + " " + document.Selected.Digest));
                Directory.Move(pending, target);
            }
            finally {
                if (Directory.Exists(pending) && !IsLink(pending)) {
                    File.Delete(Path.Combine(pending, Marker));
                    File.Delete(Path.Combine(pending, DataFile));
                    Directory.Delete(pending, false);
                }
            }
            // Only rotate our own, intact snapshots after the new copy is committed.
            // An unrelated or edited file in a date folder is never deleted.
            var saved = FindDailyBackups();
            foreach (var old in saved.Where(info => String.CompareOrdinal(Path.GetFileName(info.DirectoryPath), name) <= 0).Skip(DailyLimit)) {
                string directory = old.DirectoryPath;
                if (ReadDaily(directory) == null) continue;
                File.Delete(Path.Combine(directory, DataFile));
                File.Delete(Path.Combine(directory, Marker));
                if (Directory.GetFileSystemEntries(directory).Length == 0) Directory.Delete(directory, false);
            }
            return true;
        }

        internal List<MigrationDataInfo> FindDailyBackups()
        {
            string root = DailyRoot();
            var results = new List<MigrationDataInfo>();
            if (!Directory.Exists(root)) return results;
            foreach (string directory in Directory.GetDirectories(root).OrderByDescending(path => path, StringComparer.Ordinal)) {
                DateTime date;
                if (!DateTime.TryParseExact(Path.GetFileName(directory), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date)) continue;
                try {
                    var info = ReadDaily(directory);
                    if (info != null) results.Add(info);
                }
                catch (IOException) { }
                catch (InvalidDataException) { }
                catch (NotSupportedException) { }
                catch (UnauthorizedAccessException) { }
            }
            return results;
        }

        private static bool IsLink(string path)
        {
            return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
        }

        private static MigrationDataInfo ReadDaily(string directory)
        {
            string marker = Path.Combine(directory, Marker);
            string data = Path.Combine(directory, DataFile);
            if (IsLink(directory) || !File.Exists(marker) || !File.Exists(data) || File.Exists(data + ".bak") ||
                IsLink(marker) || IsLink(data) || new FileInfo(marker).Length > 128) return null;
            Snapshot document = ReadSnapshot(directory);
            string name = Path.GetFileName(directory);
            if (document.Main == null || document.Selected != document.Main ||
                File.ReadAllText(marker, Encoding.ASCII) != name + " " + document.Main.Digest) return null;
            document.Info.LocationLabel = name + "    ·    " + document.Info.TaskCount + " 条待办";
            return document.Info;
        }
    }
}
