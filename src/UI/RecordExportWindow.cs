using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Markup;
using System.Windows.Media;
using Microsoft.Win32;

namespace CornerTodo
{
    internal sealed class RecordExportWindow : Window
    {
        private const int PreviewLimit = 50;
        private readonly TodoState snapshot;
        private readonly DateTime now;
        private readonly Func<string, string> choosePath;
        private readonly Action<string, IEnumerable<TaskExportRow>> writeRows;
        private readonly RadioButton all, byDate, current, previous, custom;
        private readonly StackPanel periodOptions;
        private readonly WrapPanel customDates;
        private readonly DatePicker from, until;
        private readonly TextBlock range, previewTitle, empty, count, message;
        private readonly DataGrid preview;
        private readonly Button save;
        private List<TaskExportRow> rows;

        internal RecordExportWindow(TodoState snapshot, DateTime now, Func<string, string> choosePath = null,
            Action<string, IEnumerable<TaskExportRow>> writeRows = null)
        {
            if (snapshot == null) throw new ArgumentNullException("snapshot");
            this.snapshot = snapshot;
            this.now = now;
            this.choosePath = choosePath ?? ChoosePath;
            this.writeRows = writeRows ?? TaskCsvExport.Write;

            Title = "CornerTodo · 导出待办记录";
            Width = 680; Height = 535; MinWidth = 360; MinHeight = 300;
            ShowInTaskbar = false; WindowStartupLocation = WindowStartupLocation.CenterOwner;
            UseLayoutRounding = true; SnapsToDevicePixels = true;
            Language = XmlLanguage.GetLanguage("zh-CN");
            Background = Theme.Brush("#F4F9FB"); Foreground = Theme.Ink;
            FontFamily = new FontFamily("Microsoft YaHei UI"); FontSize = 14;
            var root = new Grid { Margin = new Thickness(22, 16, 22, 16) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition());
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Content = root;
            root.Children.Add(Heading("导出待办记录", 22));

            var fields = new StackPanel { Margin = new Thickness(0, 0, 4, 4) };
            var scroll = new ScrollViewer { Content = fields, Style = Theme.PanelScrollViewer(), Foreground = Theme.Muted,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            Grid.SetRow(scroll, 1); root.Children.Add(scroll);
            var scope = new WrapPanel { Margin = new Thickness(0, 12, 0, 4) };
            var segment = Theme.SegmentedOption();
            scope.Children.Add(Heading("导出范围", 14, 83));
            all = Option("全部记录", "ExportAll", "scope", segment);
            byDate = Option("按完成日期", "ExportByDate", "scope", segment);
            scope.Children.Add(all); scope.Children.Add(byDate); fields.Children.Add(scope);

            periodOptions = new StackPanel { Margin = new Thickness(0, 6, 0, 2) };
            var periods = new WrapPanel();
            periods.Children.Add(Heading("日期范围", 14, 83));
            current = Option("本季度", "ExportCurrent", "period", segment);
            previous = Option("上季度", "ExportPrevious", "period", segment);
            custom = Option("自选日期", "ExportCustom", "period", segment);
            periods.Children.Add(current); periods.Children.Add(previous); periods.Children.Add(custom);
            range = Theme.Text("", 13, Theme.Muted); range.Margin = new Thickness(15, 4, 0, 2);
            range.VerticalAlignment = VerticalAlignment.Center;
            AutomationProperties.SetAutomationId(range, "ExportRange");
            periods.Children.Add(range);
            periodOptions.Children.Add(periods);
            DateTime start, end; TaskCsvExport.Quarter(now, false, out start, out end);
            from = DateField("开始日期", "ExportFrom", start);
            until = DateField("结束日期", "ExportUntil", end);
            customDates = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            customDates.Children.Add(from);
            var to = Theme.Text("至", 14, Theme.Muted);
            to.Margin = new Thickness(7, 0, 7, 0); to.VerticalAlignment = VerticalAlignment.Center;
            customDates.Children.Add(to); customDates.Children.Add(until); periodOptions.Children.Add(customDates);
            fields.Children.Add(periodOptions);

            var previewLine = new WrapPanel { Margin = new Thickness(0, 14, 0, 9) };
            previewTitle = Heading("记录预览", 15); previewLine.Children.Add(previewTitle);
            count = Theme.Text("", 13, Theme.Muted);
            count.VerticalAlignment = VerticalAlignment.Center; count.Margin = new Thickness(13, 0, 0, 0);
            AutomationProperties.SetAutomationId(count, "ExportCount");
            previewLine.Children.Add(count); fields.Children.Add(previewLine);
            preview = new DataGrid { IsReadOnly = true, AutoGenerateColumns = false, CanUserAddRows = false,
                CanUserDeleteRows = false, CanUserReorderColumns = false, CanUserSortColumns = false,
                HeadersVisibility = DataGridHeadersVisibility.Column, RowHeaderWidth = 0,
                Background = Brushes.White, Foreground = Theme.Ink, BorderThickness = new Thickness(0),
                GridLinesVisibility = DataGridGridLinesVisibility.Horizontal, HorizontalGridLinesBrush = Theme.Brush("#E2EDF0"),
                FontSize = 13 * AppearanceSettings.Normalize(snapshot.Settings == null ? null : snapshot.Settings.Appearance).TextScale,
                MinRowHeight = 31, MaxHeight = 258, MinHeight = 54 };
            var headerStyle = new Style(typeof(DataGridColumnHeader));
            headerStyle.Setters.Add(new Setter(Control.BackgroundProperty, Theme.Brush("#EEF4F6")));
            headerStyle.Setters.Add(new Setter(Control.ForegroundProperty, Theme.Muted));
            headerStyle.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.SemiBold));
            headerStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(8, 7, 8, 7)));
            preview.ColumnHeaderStyle = headerStyle;
            AutomationProperties.SetName(preview, "导出记录预览");
            AutomationProperties.SetAutomationId(preview, "ExportPreview");
            AddColumn("事项", "Text", new DataGridLength(1, DataGridLengthUnitType.Star), 105);
            AddColumn("截止时间", "Due", DataGridLength.Auto, 100);
            AddColumn("完成日期", "Completed", DataGridLength.Auto, 100);
            AddColumn("状态", "Status", DataGridLength.Auto, 65);
            fields.Children.Add(preview);
            empty = Theme.Text("", 13, Theme.Muted);
            empty.Margin = new Thickness(2, 6, 0, 0); fields.Children.Add(empty);

            message = Theme.Text("", 13, Theme.Warning);
            message.TextTrimming = TextTrimming.CharacterEllipsis; message.MaxHeight = 52;
            AutomationProperties.SetAutomationId(message, "ExportMessage");
            AutomationProperties.SetLiveSetting(message, AutomationLiveSetting.Polite);
            Grid.SetRow(message, 2); root.Children.Add(message);
            var footer = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            DockPanel.SetDock(buttons, Dock.Right); footer.Children.Add(buttons);
            var cancel = new Button { Content = "取消", Style = Theme.FlatButton(), IsCancel = true,
                Padding = new Thickness(13, 7, 13, 7), Margin = new Thickness(0, 0, 8, 0) };
            cancel.Click += delegate { Close(); };
            save = new Button { Content = "导出 CSV", Style = Theme.PrimaryButton(), IsDefault = true };
            AutomationProperties.SetAutomationId(save, "ExportSave");
            save.Click += delegate { Export(); }; buttons.Children.Add(cancel); buttons.Children.Add(save);
            var format = Theme.Text("含计划开始时间和完成进度，可用 Excel 或 WPS 打开。", 12, Theme.Muted);
            format.Margin = new Thickness(0, 0, 8, 0); format.VerticalAlignment = VerticalAlignment.Center;
            footer.Children.Add(format);
            Grid.SetRow(footer, 3); root.Children.Add(footer);

            current.IsChecked = true; all.IsChecked = true;
            foreach (RadioButton option in new[] { all, byDate, current, previous, custom })
                option.Checked += delegate { Refresh(); };
            from.SelectedDateChanged += delegate { Refresh(); };
            until.SelectedDateChanged += delegate { Refresh(); };
            Refresh();
        }

        private static TextBlock Heading(string label, double size, double width = Double.NaN)
        {
            var result = Theme.Text(label, size, Theme.Ink);
            result.Width = width;
            result.FontWeight = FontWeights.SemiBold; result.VerticalAlignment = VerticalAlignment.Center;
            return result;
        }

        private static RadioButton Option(string label, string id, string group, Style segment)
        {
            var option = new RadioButton { Content = label, GroupName = group, Style = segment,
                Margin = new Thickness(0, 2, 4, 2), VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetAutomationId(option, id);
            return option;
        }

        private static DatePicker DateField(string label, string id, DateTime initial)
        {
            var picker = new DatePicker { SelectedDate = initial, SelectedDateFormat = DatePickerFormat.Short, MinWidth = 120 };
            AutomationProperties.SetName(picker, label); AutomationProperties.SetAutomationId(picker, id);
            // Selecting from the calendar also avoids exporting an older range after mistyped date text.
            picker.Loaded += delegate {
                var template = picker.Template;
                var input = template == null ? null : template.FindName("PART_TextBox", picker) as DatePickerTextBox;
                if (input != null) input.IsReadOnly = true;
            };
            return picker;
        }

        private void AddColumn(string heading, string property, DataGridLength width, double minimum)
        {
            var style = new Style(typeof(TextBlock));
            style.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(7, 6, 7, 6)));
            style.Setters.Add(new Setter(FrameworkElement.ToolTipProperty, new Binding(property)));
            style.Setters.Add(new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis));
            preview.Columns.Add(new DataGridTextColumn { Header = heading, Binding = new Binding(property) { Mode = BindingMode.OneWay },
                Width = width, MinWidth = minimum, ElementStyle = style });
        }

        private void Refresh()
        {
            bool filtered = byDate.IsChecked == true;
            bool customRange = filtered && custom.IsChecked == true;
            periodOptions.Visibility = filtered ? Visibility.Visible : Visibility.Collapsed;
            customDates.Visibility = customRange ? Visibility.Visible : Visibility.Collapsed;
            range.Visibility = filtered && !customRange ? Visibility.Visible : Visibility.Collapsed;
            DateTime? start = null, end = null;
            if (filtered) {
                if (customRange) { start = from.SelectedDate; end = until.SelectedDate; }
                else {
                    DateTime a, b;
                    TaskCsvExport.Quarter(now, previous.IsChecked == true, out a, out b);
                    start = a; end = b;
                    range.Text = a.ToString("yyyy年M月d日", CultureInfo.InvariantCulture) + " — " +
                        b.ToString("yyyy年M月d日", CultureInfo.InvariantCulture);
                }
            }
            string error = null;
            if (customRange && (!start.HasValue || !end.HasValue)) error = "请选择开始和结束日期。";
            else if (customRange && start > end) error = "开始日期应早于或等于结束日期。";
            rows = error == null ? TaskCsvExport.SelectRows(snapshot.Items, start, end) : new List<TaskExportRow>();
            preview.ItemsSource = rows.Take(PreviewLimit).Select(r => new {
                r.Text, Due = r.Due.Length == 0 ? "—" : r.Due, Completed = r.Completed.Length == 0 ? "—" : r.Completed.Split(' ')[0], r.Status
            }).ToArray();
            previewTitle.Text = rows.Count > PreviewLimit ? "记录预览（前 " + PreviewLimit + " 条）" : "记录预览";
            empty.Visibility = rows.Count == 0 && error == null ? Visibility.Visible : Visibility.Collapsed;
            empty.Text = filtered ? "所选日期范围内没有完成记录。" : "当前没有可导出的待办记录。";
            count.Text = "共 " + rows.Count + " 条记录";
            save.IsEnabled = rows.Count > 0;
            SetMessage(error, true);
        }

        private void Export()
        {
            if (!save.IsEnabled) return;
            try {
                string filename = "CornerTodo-待办记录-" + now.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + ".csv";
                string path = choosePath(filename);
                if (String.IsNullOrWhiteSpace(path)) return;
                writeRows(path, rows);
                SetMessage("已导出 " + rows.Count + " 条记录至 " + path, false);
            }
            catch (Exception error) { SetMessage("导出失败，请重试。" + error.Message, true); }
        }

        private string ChoosePath(string filename)
        {
            var picker = new SaveFileDialog { Title = "导出待办记录", Filter = "CSV 文件 (*.csv)|*.csv",
                DefaultExt = ".csv", AddExtension = true, OverwritePrompt = true, FileName = filename };
            return picker.ShowDialog(this) == true ? picker.FileName : null;
        }

        private void SetMessage(string text, bool isError)
        {
            message.Text = text ?? ""; message.ToolTip = text;
            message.Foreground = isError ? Theme.Warning : Theme.Accent;
            message.Visibility = String.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
        }
    }
}
