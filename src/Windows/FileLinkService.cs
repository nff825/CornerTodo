using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace CornerTodo
{
    internal interface IFileLinkService
    {
        IList<string> PickFiles(Window owner);
        string PickReplacement(Window owner, string currentPath);
        string PickFolder(Window owner, string currentPath);
        void Open(string path);
        void Locate(string path);
    }

    /// <summary>Chooses or opens original files only after an explicit user action.</summary>
    internal sealed class WindowsFileLinkService : IFileLinkService
    {
        public IList<string> PickFiles(Window owner)
        {
            OpenFileDialog dialog = CreateDialog("关联本地文件", true);
            if (Show(dialog, owner) != true) return new List<string>();
            var selected = new List<string>();
            foreach (string path in dialog.FileNames) selected.Add(ExistingPath(path));
            return selected;
        }

        public string PickReplacement(Window owner, string currentPath)
        {
            OpenFileDialog dialog = CreateDialog("重新关联文件", false);
            if (!String.IsNullOrWhiteSpace(currentPath)) {
                try {
                    dialog.FileName = Path.GetFileName(currentPath.Replace('/', '\\'));
                    string directory = Path.GetDirectoryName(currentPath);
                    if (IsWindowsAbsolutePath(currentPath) && Directory.Exists(directory)) dialog.InitialDirectory = directory;
                }
                catch (ArgumentException) { }
                catch (NotSupportedException) { }
                catch (PathTooLongException) { }
            }
            return Show(dialog, owner) == true ? ExistingPath(dialog.FileName) : null;
        }

        public string PickFolder(Window owner, string currentPath)
        {
            return ChooseFolder(owner, currentPath, "选择要关联的文件夹");
        }

        internal static string ChooseFolder(Window owner, string currentPath, string description)
        {
            using (var dialog = new Forms.FolderBrowserDialog { Description = description, ShowNewFolderButton = false }) {
                if (IsWindowsAbsolutePath(currentPath) && Directory.Exists(currentPath)) dialog.SelectedPath = currentPath;
                IntPtr handle = owner == null ? IntPtr.Zero : new WindowInteropHelper(owner).Handle;
                Forms.DialogResult result = handle == IntPtr.Zero ? dialog.ShowDialog() : dialog.ShowDialog(new DialogOwner(handle));
                return result == Forms.DialogResult.OK ? ExistingPath(dialog.SelectedPath) : null;
            }
        }

        private sealed class DialogOwner : Forms.IWin32Window
        {
            internal DialogOwner(IntPtr handle) { Handle = handle; }
            public IntPtr Handle { get; private set; }
        }

        public void Open(string path)
        {
            string existing = ExistingPath(path);
            try {
                // ShellExecute opens the document's registered default action.
                // The path is a FileName value, never executable command text.
                using (Process process = Process.Start(new ProcessStartInfo {
                    FileName = existing, UseShellExecute = true, Verb = "open"
                })) { }
            }
            catch (Win32Exception error) {
                throw new InvalidOperationException("无法打开文件。请确认有访问权限，并已设置该文件类型的默认应用。", error);
            }
        }

        public void Locate(string path)
        {
            string existing = ExistingPath(path);
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            try {
                using (Process process = Process.Start(new ProcessStartInfo {
                    FileName = Path.Combine(windows, "explorer.exe"), UseShellExecute = false,
                    Arguments = "/select," + LaunchOptions.QuoteArgument(existing), WorkingDirectory = windows
                })) { }
            }
            catch (Win32Exception error) {
                throw new InvalidOperationException("无法打开所在文件夹。请确认资源管理器可用并有访问权限。", error);
            }
        }

        private static OpenFileDialog CreateDialog(string title, bool multiple)
        {
            return new OpenFileDialog {
                Title = title, Filter = "所有文件 (*.*)|*.*", Multiselect = multiple,
                CheckFileExists = true, CheckPathExists = true, ValidateNames = true, AddExtension = false
            };
        }

        private static bool? Show(OpenFileDialog dialog, Window owner)
        {
            return owner == null ? dialog.ShowDialog() : dialog.ShowDialog(owner);
        }

        internal static string ExistingPath(string path)
        {
            if (!IsWindowsAbsolutePath(path))
                throw new InvalidOperationException("此文件位置无法在当前电脑打开，请选择本机文件重新关联。");
            string full;
            try { full = Path.GetFullPath(path); }
            catch (ArgumentException error) { throw InvalidPath(error); }
            catch (NotSupportedException error) { throw InvalidPath(error); }
            catch (PathTooLongException error) { throw InvalidPath(error); }
            if (Directory.Exists(full)) {
                string root = Path.GetPathRoot(full);
                return full.Length > root.Length ? full.TrimEnd(Path.DirectorySeparatorChar) : full;
            }
            if (!File.Exists(full))
                throw new FileNotFoundException("找不到文件或文件夹，可能已被移动、重命名或暂时无法访问。请重新关联。", full);
            return full;
        }

        private static bool IsWindowsAbsolutePath(string path)
        {
            if (String.IsNullOrWhiteSpace(path)) return false;
            return FileLinkRules.WindowsAbsolute(path.Replace('/', '\\'));
        }

        private static Exception InvalidPath(Exception error)
        {
            return new InvalidOperationException("文件位置无效，请重新关联本机文件。", error);
        }
    }
}
