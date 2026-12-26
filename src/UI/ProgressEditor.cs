using System;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace CornerTodo
{
    // Shared with the full task form so the two entry points accept the same values.
    internal sealed class ProgressPicker : DockPanel
    {
        internal readonly TextBox Input;

        internal ProgressPicker(int percent)
        {
            var suffix = Theme.Text("%", 14, Theme.Ink);
            suffix.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(suffix, Dock.Right); Children.Add(suffix);
            Input = new TextBox { Text = percent.ToString(CultureInfo.InvariantCulture), TextAlignment = TextAlignment.Center,
                Width = 52, Padding = new Thickness(4), Margin = new Thickness(12, 0, 5, 0), BorderBrush = Theme.Brush("#BDD0D8") };
            AutomationProperties.SetName(Input, "完成进度百分比");
            DockPanel.SetDock(Input, Dock.Right); Children.Add(Input);
            var slider = new Slider { Minimum = 0, Maximum = 100, Value = percent, Foreground = Theme.Brush("#108785"),
                TickFrequency = 1, IsSnapToTickEnabled = true, IsMoveToPointEnabled = true, VerticalAlignment = VerticalAlignment.Center };
            if (!SystemParameters.HighContrast) slider.Template = Theme.ProgressSlider();
            AutomationProperties.SetName(slider, "调整完成进度"); Children.Add(slider);
            bool syncingProgress = false;
            slider.ValueChanged += delegate {
                if (!syncingProgress) Input.Text = ((int)slider.Value).ToString(CultureInfo.InvariantCulture);
            };
            Input.TextChanged += delegate {
                int number;
                if (TryValue(out number)) {
                    syncingProgress = true;
                    try { slider.Value = number; }
                    finally { syncingProgress = false; }
                }
            };
        }

        internal bool TryValue(out int number)
        {
            return Int32.TryParse(Input.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out number) && number <= 100;
        }
    }

    // DesktopHost intentionally prevents the main HWND from becoming active.
    // Use an owned, activatable window only while editing a tracked task.
    internal sealed class ProgressEditor : Window
    {
        private readonly ProgressPicker picker;
        private readonly TextBlock hint;
        private readonly Func<int, bool> save;

        internal ProgressEditor(TodoItem item, Func<int, bool> save)
        {
            this.save = save;
            Title = "修改完成进度";
            ShowInTaskbar = false; ShowActivated = true;
            WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize;
            Width = 328; Height = 142;
            UseLayoutRounding = true;
            FontFamily = new FontFamily("Microsoft YaHei UI"); FontSize = 14;
            Foreground = Theme.Ink; Background = Theme.Brush("#F5FAFC");
            var body = new StackPanel();
            Content = new Border { BorderBrush = Theme.Brush("#9CBCC7"), BorderThickness = new Thickness(1),
                Padding = new Thickness(14, 11, 14, 10), Child = body };
            var title = Theme.Text("完成进度  ·  " + item.Text.Replace('\r', ' ').Replace('\n', ' '), 14, Theme.Ink);
            title.TextWrapping = TextWrapping.NoWrap; title.TextTrimming = TextTrimming.CharacterEllipsis;
            title.FontWeight = FontWeights.SemiBold; title.ToolTip = item.Text;
            body.Children.Add(title);
            picker = new ProgressPicker(item.Progress.Value) { Margin = new Thickness(0, 11, 0, 13) };
            body.Children.Add(picker);
            var footer = new DockPanel();
            var confirm = new Button { Content = "保存", Style = Theme.PrimaryButton(), IsDefault = true,
                Padding = new Thickness(13, 6, 13, 6), Margin = new Thickness(4, 0, 0, 0) };
            var cancel = new Button { Content = "取消", Style = Theme.FlatButton(), IsCancel = true };
            DockPanel.SetDock(confirm, Dock.Right); footer.Children.Add(confirm);
            DockPanel.SetDock(cancel, Dock.Right); footer.Children.Add(cancel);
            hint = Theme.Text("填 100% 会完成任务", 12, Theme.Muted);
            hint.VerticalAlignment = VerticalAlignment.Center;
            footer.Children.Add(hint); body.Children.Add(footer);
            confirm.Click += delegate { Submit(); };
            FocusManager.SetFocusedElement(this, picker.Input);
            ContentRendered += delegate { FocusInput(); };
        }

        private void FocusInput()
        {
            picker.Input.Focus();
            picker.Input.SelectAll();
        }

        private void Submit()
        {
            int value;
            if (!picker.TryValue(out value)) hint.Text = "请输入 0 到 100 的整数";
            else if (!save(value)) hint.Text = "未保存，请重试";
            else { DialogResult = true; return; }
            hint.Foreground = Theme.Warning;
            FocusInput();
        }
    }
}
