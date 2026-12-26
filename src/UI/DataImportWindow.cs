using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace CornerTodo
{
    internal sealed class DataImportWindow : Window
    {
        private readonly DataMigrationService service;
        private readonly MigrationDataInfo current;
        private readonly ComboBox locations = new ComboBox { DisplayMemberPath = "LocationLabel", Margin = new Thickness(0, 8, 0, 0), MinHeight = 30 };
        private readonly bool history;
        private readonly StackPanel sourceCard = new StackPanel();
        private readonly TextBlock hint = Theme.Text("", 14, Theme.Ink);
        private readonly TextBlock error = Theme.Text("", 13, Theme.Warning);
        private readonly Button import = new Button { Content = "备份并导入", Style = Theme.PrimaryButton(), Margin = new Thickness(6, 3, 0, 3) };
        internal MigrationResult Imported { get; private set; }
        internal bool UseCurrent { get; private set; }
        internal bool StartedEmpty { get; private set; }

        internal DataImportWindow(DataMigrationService service, MigrationDataInfo current, IList<MigrationDataInfo> candidates, bool history = false)
        {
            this.service = service;
            this.current = current;
            this.history = history;
            Title = "导入旧数据"; Width = 640; Height = 408; MinWidth = 350; MinHeight = 220;
            if (history) { Title = "恢复历史备份"; Height = 482; }
            if (current.IsDamaged) { Title = "恢复待办数据"; Height = 520; }
            FontFamily = new FontFamily("Microsoft YaHei UI"); Background = Theme.Brush("#F6FAFB");
            Foreground = Theme.Ink; ShowInTaskbar = false; UseLayoutRounding = true;
            var layout = new DockPanel { Margin = new Thickness(22, 15, 22, 14) };
            Content = layout;
            var actions = new WrapPanel { Margin = new Thickness(0, 10, 0, 0), HorizontalAlignment = HorizontalAlignment.Right };
            DockPanel.SetDock(actions, Dock.Bottom); layout.Children.Add(actions);
            var choose = new Button { Content = "选择其他数据文件夹…", Style = Theme.FlatButton(), Margin = new Thickness(0,3,6,3) };
            var keep = new Button { Content = "继续使用当前数据", Style = Theme.FlatButton(), Margin = new Thickness(0,3,3,3) };
            if (history) {
                keep.Content = "取消";
                choose.Visibility = Visibility.Collapsed;
                import.Content = "备份并恢复";
                System.Windows.Automation.AutomationProperties.SetName(locations, "选择每日备份");
            }
            if (current.IsDamaged) {
                choose.Visibility = Visibility.Visible;
                keep.Content = "稍后处理";
                choose.Content = "选择数据或备份…";
                import.Content = "备份并恢复";
            }
            actions.Children.Add(choose); actions.Children.Add(keep); actions.Children.Add(import);
            choose.Click += delegate { ChooseSource(); };
            keep.Click += delegate { UseCurrent = !current.IsDamaged; DialogResult = false; };
            import.Click += delegate { Import(); };
            var body = new StackPanel();
            layout.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = body });
            var title = Theme.Text(current.IsDamaged ? "待办数据暂时无法读取" : history ? "恢复历史备份" : candidates.Count == 0 ? "导入旧待办数据" : "发现旧待办数据", 24, Theme.Ink);
            title.FontWeight = FontWeights.SemiBold; body.Children.Add(title);
            body.Children.Add(Theme.Text(current.IsDamaged
                ? "主文件和上次备份都没有可用数据。原文件已保留，恢复前暂停保存。关闭窗口后可从“⋯ → 导入旧数据”继续。"
                : history && !current.Exists && candidates.Count > 0 ? "当前目录缺少待办存档，但找到了历史备份。请选择日期并核对内容，取消后仍可从“⋯ → 恢复历史备份”找回。"
                : history ? "每天首次有待办数据时备份一次，保留最近 7 个有备份的日期。请选择要恢复的日期。"
                : "请选择这份 CornerTodo 要使用的数据。", 14, Theme.Muted));
            body.Children.Add(locations);
            var cards = new Grid { Margin = new Thickness(0, 16, 0, 12) };
            cards.ColumnDefinitions.Add(new ColumnDefinition()); cards.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            cards.ColumnDefinitions.Add(new ColumnDefinition());
            var targetCard = new StackPanel();
            cards.Children.Add(Card(sourceCard)); var target = Card(targetCard); Grid.SetColumn(target, 2); cards.Children.Add(target);
            body.Children.Add(cards);
            ShowSummary(targetCard, "当前目录", current);
            body.Children.Add(new Border { Background = Theme.Brush("#E5F3F2"), CornerRadius = new CornerRadius(5), Padding = new Thickness(12, 8, 12, 8), Child = hint });
            if (current.IsDamaged) {
                var tools = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
                var open = new Button { Content = "打开当前数据目录", Style = Theme.FlatButton() };
                open.Click += delegate {
                    try { new WindowsFileLinkService().Open(current.DirectoryPath); }
                    catch (Exception ex) { error.Text = ex.Message; }
                };
                var reset = new Button { Content = "新建空清单…", Style = Theme.FlatButton(), Margin = new Thickness(8, 0, 0, 0) };
                reset.Click += delegate { StartEmpty(); };
                tools.Children.Add(open); tools.Children.Add(reset); body.Children.Add(tools);
            }
            error.Margin = new Thickness(0, 8, 0, 0); body.Children.Add(error);
            foreach (MigrationDataInfo candidate in candidates) locations.Items.Add(candidate);
            locations.SelectionChanged += delegate { UpdateSelection(); };
            if (locations.Items.Count > 0) locations.SelectedIndex = 0;
            UpdateSelection();
        }

        private static Border Card(StackPanel content)
        {
            return new Border { Background = Brushes.White, BorderBrush = Theme.Brush("#CFDDE1"), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6), Padding = new Thickness(12), Child = content };
        }

        private static void ShowSummary(StackPanel card, string label, MigrationDataInfo info)
        {
            card.Children.Clear();
            card.Children.Add(Theme.Text(label, 13, Theme.Muted));
            if (info == null) {
                card.Children.Add(Theme.Text("请选择旧版 Data 文件夹", 15, Theme.Ink)); return;
            }
            var count = Theme.Text(info.IsDamaged ? "暂时无法读取" : info.TaskCount + " 条待办", 22, info.IsDamaged ? Theme.Warning : Theme.Brush("#15776E"));
            count.FontWeight = FontWeights.SemiBold; card.Children.Add(count);
            var path = Theme.Text(info.DirectoryPath, 13, Theme.Ink);
            path.ToolTip = info.DirectoryPath; path.TextWrapping = TextWrapping.Wrap; card.Children.Add(path);
            card.Children.Add(Theme.Text(info.IsDamaged ? "已暂停保存" : info.LastModified.HasValue
                ? (info.FromBackup ? "可用备份  " : "最后修改  ") + info.LastModified.Value.ToString("yyyy-MM-dd HH:mm")
                : "首次使用", 12, Theme.Muted));
        }

        private void UpdateSelection()
        {
            var selected = locations.SelectedItem as MigrationDataInfo;
            locations.Visibility = locations.Items.Count > 1 || (history && locations.Items.Count == 1) ? Visibility.Visible : Visibility.Collapsed;
            bool daily = selected != null && selected.LocationLabel != selected.DirectoryPath;
            if (history && selected == null) {
                sourceCard.Children.Clear();
                sourceCard.Children.Add(Theme.Text("暂无可用的每日备份", 15, Theme.Muted));
            }
            else ShowSummary(sourceCard, daily ? "每日备份" : "旧目录", selected);
            error.Text = "";
            import.IsEnabled = selected != null && !(daily && current.SameDataAs(selected));
            hint.Text = current.IsDamaged ? (selected == null
                ? "请选择旧版 Data 文件夹，或在 ImportBackups 中选择某次备份的 BeforeImport 或 Source 文件夹。"
                : "将先备份无法读取的原文件，再恢复所选目录中的 " + selected.TaskCount + " 条待办及设置，来源保持不变。")
                : history && selected == null ? "如需从其他目录找回待办，请使用“⋯ → 导入旧数据”。"
                : daily && !import.IsEnabled ? "所选备份与当前数据相同，无需恢复。"
                : daily && !current.Exists ? "确认后将恢复所选日期的待办和设置，原备份会保留。"
                : daily ? "恢复会先备份当前清单，再用所选日期的待办和设置替换当前内容。两份清单不会合并。"
                : selected == null ? "可选择旧版的 Data 文件夹，也可从导入前备份恢复。"
                : current.Exists ? "导入会先备份当前待办与设置，再复制所选目录的数据。导入后显示 " + selected.TaskCount +
                    " 条，原有 " + current.TaskCount + " 条可从备份恢复。"
                : "将复制所选目录的待办与设置。导入后显示 " + selected.TaskCount + " 条，旧目录保留原件。";
        }

        private void ChooseSource()
        {
            try {
                SelectSource(WindowsFileLinkService.ChooseFolder(this, current.IsDamaged ? current.DirectoryPath : null,
                    "选择旧版 Data 文件夹，或导入备份中的 BeforeImport、Source 文件夹。"));
            }
            catch (Exception ex) { error.Text = ex.Message; }
        }

        internal void SelectSource(string path)
        {
            try {
                if (String.IsNullOrEmpty(path)) return;
                var info = service.Inspect(path);
                if (String.Equals(info.DirectoryPath, current.DirectoryPath, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("所选文件夹就是当前数据目录，请另选一个来源。");
                if (!info.Exists) throw new InvalidOperationException("所选文件夹内没有待办存档。请选择包含 todos.json 或 todos.json.bak 的文件夹。");
                for (int index = locations.Items.Count - 1; index >= 0; index--)
                    if (String.Equals(((MigrationDataInfo)locations.Items[index]).DirectoryPath, info.DirectoryPath, StringComparison.OrdinalIgnoreCase))
                        locations.Items.RemoveAt(index);
                locations.Items.Add(info); locations.SelectedItem = info;
            }
            catch (Exception ex) {
                error.Text = ex.Message;
            }
        }

        private void StartEmpty()
        {
            if (MessageBox.Show(this, "将备份当前无法读取的原文件，再创建一份空清单并使用默认设置。此操作不会找回原待办。确定继续吗？",
                "新建空清单", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            try { Imported = service.StartEmpty(current); }
            catch (Exception ex) { error.Text = "未能新建清单。" + ex.Message; return; }
            StartedEmpty = true;
            DialogResult = true;
        }

        private void Import()
        {
            var selected = locations.SelectedItem as MigrationDataInfo;
            if (selected == null) return;
            try { Imported = service.Import(selected, current); }
            catch (Exception ex) { error.Text = (history || current.IsDamaged ? "恢复未完成。" : "导入未完成。") + ex.Message; return; }
            DialogResult = true;
        }
    }
}
