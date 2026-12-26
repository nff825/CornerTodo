using System;
using System.IO;
using System.Text;

namespace CornerTodo
{
    // Local to a Windows account: moving/copying the portable Data folder must not
    // take a machine's discovery preferences or daily-use path along with it.
    internal sealed class DataLocationHistory
    {
        private readonly string directory;

        internal DataLocationHistory(string directory)
        {
            this.directory = directory;
        }

        internal static DataLocationHistory ForCurrentUser()
        {
            return new DataLocationHistory(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "CornerTodo", "DataLocations"));
        }

        internal string RecentDirectory()
        {
            string path = Path.Combine(directory, "last-location.txt");
            if (!File.Exists(path)) return null;
            string value = File.ReadAllText(path).Trim();
            return Path.IsPathRooted(value) ? value : null;
        }

        internal bool WasOffered(string dataDirectory)
        {
            return File.Exists(EntryPath(dataDirectory));
        }

        internal void Record(string dataDirectory, bool useAsRecent)
        {
            string entry = EntryPath(dataDirectory);
            if (!File.Exists(entry)) {
                Directory.CreateDirectory(directory);
                using (File.Open(entry, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read)) { }
            }
            if (!useAsRecent) return;
            if (String.Equals(RecentDirectory(), dataDirectory, StringComparison.OrdinalIgnoreCase)) return;
            string last = Path.Combine(directory, "last-location.txt");
            string temp = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
            try {
                File.WriteAllText(temp, dataDirectory, new UTF8Encoding(false));
                if (File.Exists(last)) File.Replace(temp, last, null);
                else File.Move(temp, last);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        private string EntryPath(string dataDirectory)
        {
            return Path.Combine(directory, LaunchOptions.GetInstanceKey(dataDirectory, false) + ".seen");
        }
    }
}
