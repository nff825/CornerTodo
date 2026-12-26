using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;

namespace CornerTodo
{
    internal sealed class DataImportWindow : Window
    {
        private readonly DataMigrationService service;
        private readonly MigrationDataInfo current;
        private readonly ComboBox locations = new ComboBox { DisplayMemberPath = "LocationLabel", MinHeight = 32, FontSize = 14 };
        private readonly DockPanel locationBar = new DockPanel { Margin = new Thickness(0, 16, 0, 0) };
        private readonly TextBlock locationLabel = Theme.Text("", 14, Theme.Ink);
        private readonly bool missingHistory;
        private readonly bool history;
        private readonly StackPanel sourceCard = new StackPanel();
        private readonly TextBlock hint = Theme.Text("", 13, Theme.Brush("#814E1C"));
        private readonly TextBlock error = Theme.Text("", 13, Theme.Warning);
        private readonly Button import = new Button { Content = "备份并导入", Style = Theme.PrimaryButton(), Margin = new Thickness(6, 3, 0, 3) };
        internal MigrationResult Imported { get; private set; }
        internal bool UseCurrent { get; private set; }
        internal bool StartedEmpty { get; private set; }

        internal DataImportWindow(DataMigrationService service, MigrationDataInfo current, IList<MigrationDataInfo> candidates, bool history = false)
        {
            EditorStyles.Apply(this);
            this.service = service;
            this.current = current;
            this.history = history;
            bool damaged = current.IsDamaged;
            missingHistory = history && !current.Exists && !damaged && candidates.Count > 0;
            Title = damaged ? "恢复待办数据" : history ? "恢复历史备份" : "导入旧数据";
            Width = 640; MinWidth = 350; MinHeight = 240;
            Height = damaged ? 515 : missingHistory ? 482 : history ? 440 : candidates.Count > 1 ? 432 : 386;
            FontFamily = new FontFamily("Microsoft YaHei UI"); Background = Theme.Brush("#F5F9FB");
            Foreground = Theme.Ink; ShowInTaskbar = false; UseLayoutRounding = true;
            var layout = new DockPanel { Margin = new Thickness(22, 18, 22, 15) };
            Content = layout;
            var actions = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
            DockPanel.SetDock(actions, Dock.Bottom); layout.Children.Add(actions);
            var choose = new Button { Content = damaged ? "选择其他数据或备份" : "选择其他文件夹",
                Style = Theme.FlatButton(), HorizontalAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(0, 7, 5, 7), FontSize = 14 };
            var keep = new Button { Content = damaged ? "稍后处理" : history ? "取消" : "继续使用当前数据",
                Style = new PanelPalette(AppearanceSettings.CreateLight()).ButtonStyle, Foreground = Theme.Ink,
                Background = Brushes.White, BorderBrush = Theme.Brush("#CBDDE4"), BorderThickness = new Thickness(1),
                Padding = new Thickness(13, 8, 13, 8), Margin = new Thickness(0, 3, 3, 3) };
            import.Content = damaged ? "备份并恢复" : missingHistory ? "恢复备份" : history ? "备份并恢复" : "备份并导入";
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            buttons.Children.Add(keep); buttons.Children.Add(import);
            DockPanel.SetDock(buttons, Dock.Right); actions.Children.Add(buttons);
            FrameworkElement alternate = history && !damaged
                ? (FrameworkElement)Theme.Text(missingHistory ? "" : "保留最近 7 个备份日期", 13, Theme.Muted)
                : choose;
            alternate.VerticalAlignment = VerticalAlignment.Center; actions.Children.Add(alternate);
            actions.SizeChanged += delegate {
                DockPanel.SetDock(buttons, actions.ActualWidth < 432 ? Dock.Bottom : Dock.Right);
            };
            choose.Click += delegate { ChooseSource(); };
            keep.Click += delegate { UseCurrent = !current.IsDamaged; DialogResult = false; };
            import.Click += delegate { Import(); };
            error.Margin = new Thickness(0, 8, 0, 0); error.Visibility = Visibility.Collapsed;
            AutomationProperties.SetLiveSetting(error, AutomationLiveSetting.Polite);
            var errorArea = new ScrollViewer { MaxHeight = 62, Content = error, Style = Theme.PanelScrollViewer(),
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            DockPanel.SetDock(errorArea, Dock.Bottom); layout.Children.Add(errorArea);
            var body = new StackPanel();
            layout.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = body, Style = Theme.PanelScrollViewer(), Foreground = Theme.Muted });
            var title = Theme.Text(missingHistory ? "发现历史备份" : Title, 22, Theme.Ink);
            title.FontWeight = FontWeights.SemiBold; body.Children.Add(title);
            if (damaged || missingHistory) {
                var guidance = Theme.Text(damaged
                    ? "主文件和上次备份均无法读取。原文件已保留，稍后可从「数据与备份 → 导入旧数据」继续。"
                    : "当前目录缺少待办存档。请核对下方的备份日期和内容。", 13, damaged ? Theme.Warning : Theme.Muted);
                guidance.Margin = new Thickness(0, 8, 0, 0); body.Children.Add(guidance);
            }
            locationLabel.Width = 85; locationLabel.FontWeight = FontWeights.SemiBold;
            locationLabel.VerticalAlignment = VerticalAlignment.Center;
            locationBar.Children.Add(locationLabel); locationBar.Children.Add(locations); body.Children.Add(locationBar);
            var cards = new Grid { Margin = new Thickness(0, 16, 0, 14) };
            cards.ColumnDefinitions.Add(new ColumnDefinition());
            cards.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38) });
            cards.ColumnDefinitions.Add(new ColumnDefinition());
            var targetCard = new StackPanel();
            cards.Children.Add(Card(sourceCard, true)); var target = Card(targetCard, false);
            Grid.SetColumn(target, 2); cards.Children.Add(target);
            var arrow = new System.Windows.Shapes.Path { Data = Geometry.Parse("M2,10 L20,10 M13,3 L20,10 L13,17"),
                Stroke = Theme.Brush("#147E87"), StrokeThickness = 1.8, Width = 22, Height = 20,
                StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            Grid.SetColumn(arrow, 1); cards.Children.Add(arrow);
            body.Children.Add(cards);
            ShowSummary(targetCard, "当前目录", current, false);
            AutomationProperties.SetLiveSetting(hint, AutomationLiveSetting.Polite);
            body.Children.Add(new Border { Background = Theme.Brush("#FFF2DE"), CornerRadius = new CornerRadius(6),
                Padding = new Thickness(12, 10, 12, 10), Child = hint });
            if (damaged) {
                var tools = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
                var reset = new Button { Content = "新建空清单", Style = Theme.FlatButton(), Foreground = Theme.Warning,
                    Padding = new Thickness(0, 5, 6, 5), ToolTip = "将备份无法读取的文件，新建空清单并恢复默认设置" };
                reset.Click += delegate { StartEmpty(); }; tools.Children.Add(reset);
                var open = new Button { Content = "打开当前目录", Style = Theme.FlatButton(), HorizontalAlignment = HorizontalAlignment.Right };
                open.Click += delegate {
                    try { new WindowsFileLinkService().Open(current.DirectoryPath); }
                    catch (Exception ex) { ShowError(ex.Message); }
                };
                tools.Children.Add(open); body.Children.Add(tools);
            }
            body.Children.Add(new Border { Height = 1, Background = Theme.Brush("#D1E1E8"), Margin = new Thickness(0, 16, 0, 0) });
            foreach (MigrationDataInfo candidate in candidates) locations.Items.Add(candidate);
            locations.SelectionChanged += delegate { UpdateSelection(); };
            if (locations.Items.Count > 0) locations.SelectedIndex = 0;
            else UpdateSelection();
        }

        private void ShowError(string message)
        {
            error.Text = message; error.Visibility = String.IsNullOrEmpty(message) ? Visibility.Collapsed : Visibility.Visible;
        }

        private static Border Card(StackPanel content, bool source)
        {
            return new Border { Background = source ? Theme.Brush("#EEF9F8") : Brushes.White,
                BorderBrush = Theme.Brush(source ? "#92C8C4" : "#CBDDE4"), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7), Padding = new Thickness(13, 12, 13, 12), Child = content };
        }

        private void ShowSummary(StackPanel card, string label, MigrationDataInfo info, bool source)
        {
            card.Children.Clear();
            card.Children.Add(Theme.Text(label, 13, Theme.Muted));
            if (info == null) {
                card.Children.Add(Theme.Text("请选择旧版 Data 文件夹", 15, Theme.Ink)); return;
            }
            string status = info.IsDamaged ? "无法读取" : info.Exists ? info.TaskCount + " 条待办" : "暂无存档";
            var count = Theme.Text(status, 21, info.IsDamaged ? Theme.Warning : source ? Theme.Brush("#147E87") : Theme.Ink);
            count.FontWeight = FontWeights.SemiBold; count.Margin = new Thickness(0, 6, 0, 3); card.Children.Add(count);
            string date = info.IsDamaged ? "已暂停保存" : !info.LastModified.HasValue ? (history ? "待恢复" : "待导入") :
                (info.FromBackup ? "可用备份  " : "修改于 ") + info.LastModified.Value.ToString("yyyy-MM-dd HH:mm");
            card.Children.Add(Theme.Text(date, 12, Theme.Muted));
            var path = Theme.Text(info.DirectoryPath, 12, Theme.Ink);
            path.ToolTip = info.DirectoryPath; path.Margin = new Thickness(0, 9, 0, 0); card.Children.Add(path);
        }

        private void UpdateSelection()
        {
            var selected = locations.SelectedItem as MigrationDataInfo;
            locationBar.Visibility = locations.Items.Count > 1 || (history && locations.Items.Count == 1) ? Visibility.Visible : Visibility.Collapsed;
            bool daily = selected != null && selected.LocationLabel != selected.DirectoryPath;
            locationLabel.Text = history ? "备份日期" : current.IsDamaged ? "恢复来源" : "数据来源";
            AutomationProperties.SetName(locations, history ? "选择每日备份" : "选择数据来源");
            locations.ToolTip = selected == null ? null : selected.DirectoryPath;
            if (history && selected == null) {
                sourceCard.Children.Clear();
                sourceCard.Children.Add(Theme.Text("暂无可用的每日备份", 15, Theme.Muted));
            }
            else ShowSummary(sourceCard, daily ? "所选备份" : "旧版目录", selected, true);
            ShowError("");
            import.IsEnabled = selected != null && !(daily && current.SameDataAs(selected));
            if (selected == null) {
                hint.Text = current.IsDamaged ? "请选择旧版 Data 文件夹，或在 ImportBackups 中选择某次备份的 BeforeImport 或 Source 文件夹。"
                    : history ? "如需从其他目录找回待办，请使用「数据与备份 → 导入旧数据」。"
                    : "可选择旧版的 Data 文件夹，也可从导入前备份恢复。";
                return;
            }
            string incoming = selected.TaskCount + " 条待办和设置";
            if (!import.IsEnabled) hint.Text = "所选备份与当前数据相同，无需恢复。";
            else if (current.IsDamaged) hint.Text = "先备份无法读取的文件，再恢复 " + incoming + "。来源保持不变。";
            else if (missingHistory) hint.Text = "恢复后将显示 " + incoming + "。取消后可从「数据与备份 → 恢复历史备份」重新选择。";
            else if (!current.Exists) hint.Text = "将导入 " + incoming + "，旧目录保留原件。";
            else hint.Text = "先备份当前 " + current.TaskCount + " 条待办，" +
                (daily ? "再恢复所选的 " + incoming : "再用旧版的 " + incoming + "替换") + "。两份清单不会合并。";
        }

        private void ChooseSource()
        {
            try {
                SelectSource(WindowsFileLinkService.ChooseFolder(this, current.IsDamaged ? current.DirectoryPath : null,
                    "选择旧版 Data 文件夹，或导入备份中的 BeforeImport、Source 文件夹。"));
            }
            catch (Exception ex) { ShowError(ex.Message); }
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
                ShowError(ex.Message);
            }
        }

        private void StartEmpty()
        {
            var dialog = new DecisionDialog("新建空清单？", "此操作不会找回原待办",
                "程序会先备份无法读取的文件，再创建空清单并恢复默认设置。", "备份并新建") { Owner = this, Topmost = Topmost };
            if (dialog.ShowDialog() != true) return;
            try { Imported = service.StartEmpty(current); }
            catch (Exception ex) { ShowError("未能新建清单。" + ex.Message); return; }
            StartedEmpty = true;
            DialogResult = true;
        }

        private void Import()
        {
            var selected = locations.SelectedItem as MigrationDataInfo;
            if (selected == null) return;
            try { Imported = service.Import(selected, current); }
            catch (Exception ex) { ShowError((history || current.IsDamaged ? "恢复未完成。" : "导入未完成。") + ex.Message); return; }
            DialogResult = true;
        }
    }
}
