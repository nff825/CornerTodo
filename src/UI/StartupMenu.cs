using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace CornerTodo
{
    /// <summary>The user's one startup shortcut can belong to a different portable copy.</summary>
    internal sealed class StartupMenu : MenuItem
    {
        private readonly IStartupManager manager;
        private readonly bool preview;
        private readonly StackPanel details = new StackPanel { Margin = new Thickness(4, 6, 8, 3) };
        private readonly MenuItem enable = new MenuItem { Tag = "startup-enable", FontWeight = FontWeights.SemiBold, Foreground = Theme.Accent };
        private readonly MenuItem disable = new MenuItem { Header = "关闭自启", Tag = "startup-disable" };
        private readonly Separator divider = new Separator();

        internal StartupMenu(IStartupManager manager, bool preview, Action<bool> change)
        {
            this.manager = manager;
            this.preview = preview;
            Tag = "login-startup";
            Header = "开机自启";
            Items.Add(new MenuItem { Header = details, Tag = "startup-details", Focusable = false, IsHitTestVisible = false, StaysOpenOnClick = true });
            Items.Add(divider);
            Items.Add(enable);
            Items.Add(disable);
            enable.Click += delegate { change(true); Refresh(true); };
            disable.Click += delegate { change(false); Refresh(true); };
            SubmenuOpened += delegate { Refresh(true); };
        }

        internal void Refresh(bool showDetails)
        {
            enable.Visibility = disable.Visibility = divider.Visibility = Visibility.Collapsed;
            details.Children.Clear();
            if (preview) {
                InputGestureText = "示例模式";
                IsEnabled = false;
                return;
            }
            try {
                StartupRegistration registration = manager.Inspect();
                IsEnabled = true;
                ToolTip = "显示此账号登记的登录启动位置。系统级启用状态可在 Windows 启动应用中查看。";
                string status = Describe(registration, showDetails);
                InputGestureText = status == "已登记当前程序" ? "已登记" : status;
                System.Windows.Automation.AutomationProperties.SetName(this, "开机自启，" + status);
                if (showDetails) {
                    details.MaxWidth = Math.Max(100, Math.Min(390, SystemParameters.WorkArea.Width - 120));
                    var heading = Theme.Text(status, 16, registration.MatchesCurrent ? Theme.Accent : Theme.Ink);
                    heading.FontWeight = FontWeights.SemiBold;
                    details.Children.Add(heading);
                    if (registration.IsManaged && !registration.MatchesCurrent)
                        AddLocation("登录时启动", registration.TargetPath, registration.RegisteredDataDirectory);
                    AddLocation(registration.MatchesCurrent ? "登录时启动当前程序" : "当前打开", registration.CurrentTargetPath, registration.CurrentDataDirectory);
                    if (registration.Exists && !registration.IsManaged)
                        details.Children.Add(Theme.Text("启动文件夹中的同名项目由其他程序管理或已损坏。", 12, Theme.Muted));
                }
                if (registration.Exists && !registration.IsManaged) return;
                divider.Visibility = Visibility.Visible;
                if (!registration.MatchesCurrent) {
                    enable.Header = registration.Exists ? "改用当前程序自启" : "开启当前程序自启";
                    enable.Visibility = Visibility.Visible;
                }
                if (registration.IsManaged) disable.Visibility = Visibility.Visible;
            }
            catch (Exception ex) {
                InputGestureText = "无法检查";
                System.Windows.Automation.AutomationProperties.SetName(this, "开机自启，无法检查");
                IsEnabled = false;
                ToolTip = "无法检查开机自启：" + ex.Message;
            }
        }

        private static string Describe(StartupRegistration registration, bool checkFile)
        {
            if (!registration.Exists) return "未登记";
            if (!registration.IsManaged) return "同名启动项被占用";
            if (registration.MatchesCurrent) return "已登记当前程序";
            if (checkFile && !File.Exists(registration.TargetPath)) return "已登记位置不可用";
            if (!String.Equals(registration.TargetPath, registration.CurrentTargetPath, StringComparison.OrdinalIgnoreCase))
                return "已登记其他位置";
            if (registration.RegisteredDataDirectory == null) return "启动参数需更新";
            if (!String.Equals(registration.RegisteredDataDirectory, registration.CurrentDataDirectory, StringComparison.OrdinalIgnoreCase))
                return "已登记其他数据位置";
            return "已登记的启动参数有变";
        }

        private void AddLocation(string caption, string executable, string dataDirectory)
        {
            var title = Theme.Text(caption, 13, Theme.Ink);
            title.FontWeight = FontWeights.SemiBold;
            title.Margin = new Thickness(0, 9, 0, 2);
            details.Children.Add(title);
            details.Children.Add(Theme.Text("CornerTodo  " + VersionText(executable), 13, Theme.Ink));
            details.Children.Add(Theme.Text(String.IsNullOrEmpty(executable) ? "程序位置未知" : executable, 12, Theme.Ink));
            details.Children.Add(Theme.Text("数据目录  " + (dataDirectory ?? "未识别"), 12, Theme.Muted));
        }

        private static string VersionText(string path)
        {
            if (!File.Exists(path)) return "（文件不可用）";
            try {
                var info = FileVersionInfo.GetVersionInfo(path);
                if (!String.IsNullOrEmpty(info.FileVersion)) {
                    return "v" + info.FileMajorPart + "." + info.FileMinorPart + "." + info.FileBuildPart
                        + (info.FilePrivatePart > 0 ? "." + info.FilePrivatePart : "");
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (System.ComponentModel.Win32Exception) { }
            return "（版本未知）";
        }
    }
}
