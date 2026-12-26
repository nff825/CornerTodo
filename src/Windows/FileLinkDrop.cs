using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;

namespace CornerTodo
{
    internal static class FileLinkDrop
    {
        internal static bool HasPaths(IDataObject data)
        {
            if (data == null) return false;
            try { return data.GetDataPresent(DataFormats.FileDrop, false); }
            catch (COMException) { return false; }
        }

        internal static DragDropEffects Effect(IDataObject data, DragDropEffects allowed)
        {
            if (!HasPaths(data)) return DragDropEffects.None;
            if ((allowed & DragDropEffects.Link) != 0) return DragDropEffects.Link;
            return allowed & DragDropEffects.Copy;
        }

        internal static List<string> ReadPaths(IDataObject data)
        {
            string[] paths = HasPaths(data) ? data.GetData(DataFormats.FileDrop, false) as string[] : null;
            if (paths == null || paths.Length == 0) throw new InvalidOperationException("请从资源管理器拖入文件或文件夹。");
            var valid = new List<string>(paths.Length);
            foreach (string path in paths) valid.Add(WindowsFileLinkService.ExistingPath(path));
            return FileLinkRules.Normalize(valid);
        }
    }
}
