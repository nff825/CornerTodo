using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace CornerTodo
{
    /// <summary>
    /// A fixed, opaque light editor. Only values sent to preview affect the
    /// desktop panel. The caller owns restoring its saved appearance on cancel.
    /// </summary>
    internal sealed class AppearanceEditor : Window
    {
        private static readonly Brush EditorBackground = ColorBrush("#F4F9FB");
        private static readonly Brush Ink = ColorBrush("#193C50");
        private static readonly Brush Muted = ColorBrush("#537486");
        private static readonly Brush Accent = ColorBrush("#147E87");
        private static readonly Brush Outline = ColorBrush("#BDD0D8");
        private static readonly Brush ErrorColor = ColorBrush("#A1463C");
        private readonly Action<AppearanceSettings> preview;
        private readonly Func<AppearanceSettings, bool> save;
        private readonly List<ColorControl> colorControls = new List<ColorControl>();
        private readonly Dictionary<string, PresetControl> presets = new Dictionary<string, PresetControl>();
        private readonly Slider transparency;
        private readonly TextBlock transparencyValue;
        private readonly Slider textScale;
        private readonly TextBlock textScaleValue;
        private readonly CheckBox showPanelTitle;
        private readonly CheckBox showTodayDate;
        private readonly Dictionary<HeaderSummaryMode, RadioButton> summaryChoices = new Dictionary<HeaderSummaryMode, RadioButton>();
        private readonly TextBlock error;
        private AppearanceSettings current;
        private bool updating;

        internal AppearanceSettings CurrentAppearance { get { return current.Clone(); } }

        public AppearanceEditor(AppearanceSettings initial, Action<AppearanceSettings> preview,
            Func<AppearanceSettings, bool> save)
        {
            if (save == null) throw new ArgumentNullException("save");
            EditorStyles.Apply(this);
            this.preview = preview;
            this.save = save;
            current = AppearanceSettings.Normalize(initial);
            updating = true;
            Title = "外观设置";
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            // A modal editor without a taskbar entry must not be minimized away.
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Background = EditorBackground;
            Foreground = Ink;
            FontFamily = new FontFamily("Microsoft YaHei UI");
            FontSize = 14;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            Rect workArea = SystemParameters.WorkArea;
            Width = Math.Min(600, Math.Max(280, workArea.Width - 32));
            Height = Math.Min(638, Math.Max(280, workArea.Height - 40));
            MinWidth = Math.Min(440, Width);
            MinHeight = Math.Min(340, Height);
            MaxHeight = Math.Max(MinHeight, workArea.Height - 16);

            Grid layout = new Grid { Margin = new Thickness(24, 20, 24, 18) };
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Content = layout;
            var heading = TitleRow("外观设置", 23, "即时预览，保存后记住");
            heading.Margin = new Thickness(0, 0, 0, 16); layout.Children.Add(heading);
            var body = new StackPanel { Margin = new Thickness(0, 0, 3, 0) };
            var scroll = new ScrollViewer { Content = body, Style = Theme.PanelScrollViewer(), Foreground = Muted,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, PanningMode = PanningMode.VerticalOnly };
            AutomationProperties.SetName(scroll, "外观设置内容");
            Grid.SetRow(scroll, 1); layout.Children.Add(scroll);
            var presetHeading = Text("外观预设", 15, Ink);
            presetHeading.FontWeight = FontWeights.SemiBold; presetHeading.Margin = new Thickness(0, 0, 0, 9);
            body.Children.Add(presetHeading);
            var presetsRow = new UniformGrid { Columns = 3 };
            AddPreset(presetsRow, 0, "light", "清晰浅色", AppearanceSettings.CreateLight());
            AddPreset(presetsRow, 1, "dark", "清晰深色", AppearanceSettings.CreateDark());
            AddPreset(presetsRow, 2, "original", "原版通透", AppearanceSettings.CreateOriginal());
            body.Children.Add(presetsRow);
            body.Children.Add(Rule());

            var headerOptions = new WrapPanel();
            showPanelTitle = AddHeaderToggle(headerOptions, "显示标题", "显示「待办清单」标题");
            showTodayDate = AddHeaderToggle(headerOptions, "显示日期和星期", "显示今天日期与星期");
            body.Children.Add(SettingRow("面板顶部", headerOptions, null));
            var summaryOptions = new UniformGrid { Columns = 3 };
            AddSummaryChoice(summaryOptions, HeaderSummaryMode.Always, "始终显示");
            AddSummaryChoice(summaryOptions, HeaderSummaryMode.WhenUrgent, "仅临期或逾期");
            AddSummaryChoice(summaryOptions, HeaderSummaryMode.Hidden, "隐藏");
            var summaryRow = SettingRow("紧急统计", summaryOptions, null);
            summaryRow.Margin = new Thickness(0, 10, 0, 0); body.Children.Add(summaryRow);
            body.Children.Add(Rule());

            textScale = MakeSlider("文字大小", 90, 150, 5, "90% 到 150%，事项文字与日期随比例调整。");
            textScaleValue = ValueLabel("文字大小数值");
            textScale.ValueChanged += delegate {
                textScaleValue.Text = FormatTransparency(textScale.Value);
                if (!updating) ReadAndPreview();
            };
            var resetTextSize = Button("恢复 100%", "恢复100%", false);
            resetTextSize.MinWidth = 0; resetTextSize.Padding = new Thickness(0, 3, 5, 3);
            resetTextSize.HorizontalAlignment = HorizontalAlignment.Left;
            resetTextSize.Background = Brushes.Transparent; resetTextSize.BorderThickness = new Thickness(0);
            resetTextSize.Foreground = Accent; resetTextSize.FontSize = 12;
            resetTextSize.Click += delegate { textScale.Value = 100; };
            body.Children.Add(SettingRow("文字大小", SliderField(textScale, textScaleValue, "90%", "150%"), resetTextSize));

            transparency = MakeSlider("背景透明度", 0, 100, 10, "0% 为实色，100% 为全透明。只影响背景，文字与按钮不变淡。");
            transparencyValue = ValueLabel("背景透明度数值");
            transparency.ValueChanged += delegate {
                transparencyValue.Text = FormatTransparency(transparency.Value);
                if (!updating) ReadAndPreview();
            };
            var transparentRow = SettingRow("背景透明度", SliderField(transparency, transparencyValue, "0% 实色", "100% 全透明"),
                Text("仅调节背景", 12, Muted));
            transparentRow.Margin = new Thickness(0, 10, 0, 0); body.Children.Add(transparentRow);
            body.Children.Add(Rule());

            body.Children.Add(TitleRow("自定义颜色", 15, "临期与逾期保留状态配色"));
            var colors = new UniformGrid { Columns = 3, Margin = new Thickness(0, 12, 0, 0) };
            AddColor(colors, "background", "面板底色", "只调整背景色");
            AddColor(colors, "primary", "主要文字", "标题与事项");
            AddColor(colors, "secondary", "次要文字", "普通日期与已完成事项");
            body.Children.Add(colors);
            body.SizeChanged += delegate {
                int columns = body.ActualWidth < 432 ? 1 : 3;
                if (colors.Columns != columns) {
                    colors.Columns = columns; presetsRow.Columns = columns; summaryOptions.Columns = columns;
                    foreach (FrameworkElement child in colors.Children)
                        child.Margin = columns == 1 ? new Thickness(0, 0, 0, 8) : new Thickness(3, 0, 3, 0);
                }
            };
            body.Children.Add(new Border { Height = 1, Background = ColorBrush("#D6E2E8"), Margin = new Thickness(0, 16, 0, 0) });

            Grid footer = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            footer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            footer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            footer.ColumnDefinitions.Add(new ColumnDefinition());
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            error = Text("", 12, ErrorColor);
            error.Visibility = Visibility.Collapsed;
            error.Margin = new Thickness(0, 0, 0, 9);
            AutomationProperties.SetName(error, "外观设置错误提示");
            Grid.SetColumnSpan(error, 2); footer.Children.Add(error);
            Button reset = Button("恢复默认", "恢复默认", false);
            reset.HorizontalAlignment = HorizontalAlignment.Left;
            reset.Background = Brushes.Transparent; reset.BorderThickness = new Thickness(0);
            reset.Padding = new Thickness(0, 7, 10, 7); reset.Foreground = Accent;
            reset.Click += delegate { ApplyAppearance(AppearanceSettings.CreateLight(), true); };
            Grid.SetRow(reset, 1); footer.Children.Add(reset);
            StackPanel actions = new StackPanel { Orientation = Orientation.Horizontal };
            Button cancel = Button("取消", "取消外观设置", false);
            cancel.IsCancel = true;
            cancel.Click += delegate { DialogResult = false; };
            Button saveButton = Button("保存", "保存外观设置", true);
            saveButton.Margin = new Thickness(10, 0, 0, 0);
            saveButton.Click += delegate { if (TrySave()) DialogResult = true; };
            actions.Children.Add(cancel); actions.Children.Add(saveButton);
            Grid.SetRow(actions, 1); Grid.SetColumn(actions, 1); footer.Children.Add(actions);
            Grid.SetRow(footer, 2); layout.Children.Add(footer);
            ApplyAppearance(current, false);
        }

        internal void SelectPreset(string preset)
        {
            AppearanceSettings selected;
            if (String.Equals(preset, "light", StringComparison.OrdinalIgnoreCase) || preset == "清晰浅色")
                selected = AppearanceSettings.CreateLight();
            else if (String.Equals(preset, "dark", StringComparison.OrdinalIgnoreCase) || preset == "清晰深色")
                selected = AppearanceSettings.CreateDark();
            else if (String.Equals(preset, "original", StringComparison.OrdinalIgnoreCase) || preset == "原版通透")
                selected = AppearanceSettings.CreateOriginal();
            else throw new ArgumentException("Unknown appearance preset.", "preset");
            ApplyAppearance(current.WithColorsFrom(selected), true);
        }

        private static Border Rule()
        {
            return new Border { Height = 1, Background = ColorBrush("#D1E1E8"), Margin = new Thickness(0, 15, 0, 15) };
        }

        private static DockPanel TitleRow(string title, double size, string hint)
        {
            var row = new DockPanel();
            var label = Text(title, size, Ink); label.FontWeight = FontWeights.SemiBold;
            label.Margin = new Thickness(0, 0, 8, 0); row.Children.Add(label);
            var description = Text(hint, 12.5, Muted);
            description.TextAlignment = TextAlignment.Right; description.VerticalAlignment = VerticalAlignment.Center; row.Children.Add(description);
            return row;
        }

        private static DockPanel SettingRow(string title, FrameworkElement value, FrameworkElement note)
        {
            var row = new DockPanel();
            var labels = new StackPanel { Width = 105, VerticalAlignment = VerticalAlignment.Center };
            var label = Text(title, 14, Ink); label.FontWeight = FontWeights.SemiBold; labels.Children.Add(label);
            if (note != null) { note.Margin = new Thickness(0, 3, 0, 0); labels.Children.Add(note); }
            row.Children.Add(labels); row.Children.Add(value);
            return row;
        }

        private static Slider MakeSlider(string label, int min, int max, int tick, string hint)
        {
            var slider = new Slider { Minimum = min, Maximum = max, SmallChange = 1, LargeChange = 10,
                TickFrequency = tick, IsMoveToPointEnabled = true, Height = 26, ToolTip = hint };
            if (!SystemParameters.HighContrast) slider.Template = Theme.ProgressSlider();
            AutomationProperties.SetName(slider, label);
            AutomationProperties.SetHelpText(slider, hint);
            return slider;
        }

        private static TextBlock ValueLabel(string label)
        {
            var value = Text("", 15, Accent); value.FontWeight = FontWeights.SemiBold;
            value.MinWidth = 58; value.TextAlignment = TextAlignment.Right; value.Margin = new Thickness(8, 2, 0, 0);
            AutomationProperties.SetName(value, label);
            return value;
        }

        private static DockPanel SliderField(Slider slider, TextBlock value, string start, string end)
        {
            var field = new DockPanel(); DockPanel.SetDock(value, Dock.Right); field.Children.Add(value);
            var line = new StackPanel(); line.Children.Add(slider);
            var endpoints = new DockPanel(); endpoints.Children.Add(Text(start, 11.5, Muted));
            var max = Text(end, 11.5, Muted); max.TextAlignment = TextAlignment.Right; endpoints.Children.Add(max);
            line.Children.Add(endpoints); field.Children.Add(line);
            return field;
        }

        private CheckBox AddHeaderToggle(Panel row, string label, string accessibleName)
        {
            var control = new CheckBox { Content = label, Foreground = Ink, VerticalContentAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 3, 12, 3) };
            AutomationProperties.SetName(control, accessibleName);
            RoutedEventHandler changed = delegate { if (!updating) ReadAndPreview(); };
            control.Checked += changed;
            control.Unchecked += changed;
            row.Children.Add(control);
            return control;
        }

        private void AddSummaryChoice(Panel row, HeaderSummaryMode mode, string label)
        {
            var choice = new RadioButton { Content = label, FontSize = 13, Padding = new Thickness(5, 6, 5, 6),
                Style = Theme.SegmentedOption(), Margin = new Thickness(0, 2, 5, 2) };
            AutomationProperties.SetName(choice, "紧急统计：" + (mode == HeaderSummaryMode.WhenUrgent ? "仅有逾期或临期时显示" : label));
            choice.Checked += delegate { if (!updating) ReadAndPreview(); };
            summaryChoices.Add(mode, choice);
            row.Children.Add(choice);
        }

        internal bool TrySetColor(string role, string hex)
        {
            ColorControl control = ColorForRole(role);
            updating = true;
            try { control.Input.Text = hex ?? ""; }
            finally { updating = false; }
            return ReadAndPreview();
        }

        /// <summary>Validate and invoke the save callback. Closing is a button action.</summary>
        internal bool TrySave()
        {
            AppearanceSettings candidate;
            if (!ReadInputs(out candidate)) return false;
            current = candidate.Clone();
            try
            {
                if (!save(current.Clone()))
                {
                    ShowError("保存失败，外观尚未保存。请重试。");
                    return false;
                }
                HideError();
                return true;
            }
            catch (Exception exception)
            {
                ShowError("保存失败，外观尚未保存。" + exception.Message);
                return false;
            }
        }

        private void AddPreset(Panel parent, int column, string key, string label, AppearanceSettings preset)
        {
            var button = Button("", "预设：" + label, false);
            button.Margin = new Thickness(column == 0 ? 0 : 5, 2, column == 2 ? 0 : 5, 2);
            button.Padding = new Thickness(0); button.Height = 65; button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            var sample = new StackPanel();
            var name = Text(label, 14, ColorBrush(preset.PrimaryTextColor)); name.FontWeight = FontWeights.SemiBold;
            sample.Children.Add(name);
            var caption = Text("待办清单   3 项", 12, ColorBrush(preset.SecondaryTextColor)); caption.Margin = new Thickness(0, 4, 0, 0);
            sample.Children.Add(caption);
            var selected = new Border { Child = MenuDesign.Icon("tick", key == "dark" ? Brushes.White : Accent, 19),
                Margin = new Thickness(4, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            var content = new DockPanel { VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(selected, Dock.Right); content.Children.Add(selected); content.Children.Add(sample);
            // Composite the preset over the same sample wallpaper to show the transparency difference.
            var tint = (Color)ColorConverter.ConvertFromString(preset.BackgroundColor);
            tint.A = (byte)Math.Round(255 * (1 - preset.BackgroundTransparency / 100.0));
            var layer = new Border { Background = new SolidColorBrush(tint), Child = content,
                CornerRadius = new CornerRadius(4), Padding = new Thickness(10, 0, 9, 0) };
            button.Content = new Border { Background = ColorBrush("#BEDAE4"), CornerRadius = new CornerRadius(4), Child = layer, Height = 61 };
            button.Click += delegate { SelectPreset(key); };
            presets.Add(key, new PresetControl { Button = button, Selected = selected });
            parent.Children.Add(button);
        }

        private void AddColor(Panel parent, string role, string label, string description)
        {
            var group = new StackPanel { Margin = new Thickness(3, 0, 3, 0) };
            var heading = Text(label, 13, Muted);
            heading.Margin = new Thickness(0, 0, 0, 6); heading.ToolTip = description; group.Children.Add(heading);
            var row = new DockPanel();
            var box = new Border { Background = Brushes.White, BorderBrush = Outline, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5), Padding = new Thickness(5, 3, 5, 3), Child = row };
            var swatch = new Border { Width = 23, Height = 23, CornerRadius = new CornerRadius(4),
                BorderBrush = Outline, BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(swatch, label + "色块");
            var input = new TextBox { MaxLength = 7, Height = 30, Padding = new Thickness(4, 0, 0, 0),
                Background = Brushes.Transparent, Foreground = Ink, BorderThickness = new Thickness(0),
                VerticalContentAlignment = VerticalAlignment.Center, FontFamily = new FontFamily("Consolas"), FontSize = 14 };
            AutomationProperties.SetName(input, label + " HEX");
            AutomationProperties.SetHelpText(input, "输入六位 HEX 颜色，例如 #F4F9FB。");
            var control = new ColorControl { Role = role, Label = label, Input = input, Swatch = swatch, Field = box };
            colorControls.Add(control);
            input.TextChanged += delegate { if (!updating) ReadAndPreview(); };
            input.GotKeyboardFocus += delegate { if (box.BorderBrush != ErrorColor) box.BorderBrush = Accent; };
            input.LostKeyboardFocus += delegate {
                string normalized;
                if (!TryHex(input.Text, out normalized)) return;
                updating = true;
                try { input.Text = normalized; box.BorderBrush = Outline; }
                finally { updating = false; }
            };
            var swatchButton = new Button { Content = swatch, Style = Theme.FlatButton(), Padding = new Thickness(2),
                ToolTip = "选择" + label, IsTabStop = false };
            AutomationProperties.SetName(swatchButton, "选择" + label);
            var choose = new Button { Content = MenuDesign.Icon("down", Muted, 17), Style = Theme.FlatButton(),
                Padding = new Thickness(3, 5, 3, 5), ToolTip = "自定义" + label };
            AutomationProperties.SetName(choose, "自定义" + label);
            RoutedEventHandler select = delegate { ChooseColor(control); };
            choose.Click += select; swatchButton.Click += select;
            row.Children.Add(swatchButton); DockPanel.SetDock(choose, Dock.Right); row.Children.Add(choose); row.Children.Add(input);
            group.Children.Add(box); parent.Children.Add(group);
        }

        private bool ReadAndPreview()
        {
            AppearanceSettings candidate;
            if (!ReadInputs(out candidate)) return false;
            current = candidate.Clone();
            RefreshSelection();
            PreviewCurrent();
            return true;
        }

        private bool ReadInputs(out AppearanceSettings candidate)
        {
            candidate = current.Clone();
            candidate.BackgroundTransparency = transparency.Value;
            candidate.TextScale = textScale.Value / 100.0;
            candidate.ShowPanelTitle = showPanelTitle.IsChecked == true;
            candidate.ShowTodayDate = showTodayDate.IsChecked == true;
            foreach (var choice in summaryChoices)
                if (choice.Value.IsChecked == true) candidate.UrgencySummaryMode = choice.Key;
            string firstError = null;
            foreach (ColorControl control in colorControls)
            {
                string normalized;
                bool valid = TryHex(control.Input.Text, out normalized);
                control.Field.BorderBrush = !valid ? ErrorColor : control.Input.IsKeyboardFocused ? Accent : Outline;
                if (!valid)
                {
                    if (firstError == null) firstError = control.Label + "请输入 #RRGGBB 格式的颜色，例如 #F4F9FB。";
                    continue;
                }
                control.Swatch.Background = ColorBrush(normalized);
                SetColor(candidate, control.Role, normalized);
            }
            if (firstError != null) { ShowError(firstError); return false; }
            HideError();
            return true;
        }

        private void ApplyAppearance(AppearanceSettings value, bool notify)
        {
            current = AppearanceSettings.Normalize(value);
            updating = true;
            try
            {
                transparency.Value = current.BackgroundTransparency;
                transparencyValue.Text = FormatTransparency(current.BackgroundTransparency);
                textScale.Value = current.TextScale * 100;
                textScaleValue.Text = FormatTransparency(current.TextScale * 100);
                showPanelTitle.IsChecked = current.ShowPanelTitle;
                showTodayDate.IsChecked = current.ShowTodayDate;
                summaryChoices[current.UrgencySummaryMode].IsChecked = true;
                foreach (ColorControl control in colorControls)
                {
                    string color = GetColor(current, control.Role);
                    control.Input.Text = color;
                    control.Field.BorderBrush = Outline;
                    control.Swatch.Background = ColorBrush(color);
                }
                RefreshSelection(); HideError();
            }
            finally { updating = false; }
            if (notify) PreviewCurrent();
        }

        private void RefreshSelection()
        {
            foreach (KeyValuePair<string, PresetControl> pair in presets)
            {
                AppearanceSettings preset = pair.Key == "light" ? AppearanceSettings.CreateLight() :
                    pair.Key == "dark" ? AppearanceSettings.CreateDark() : AppearanceSettings.CreateOriginal();
                bool selected = current.Matches(current.WithColorsFrom(preset));
                pair.Value.Button.BorderBrush = selected ? Accent : Outline;
                pair.Value.Button.BorderThickness = new Thickness(selected ? 2 : 1);
                pair.Value.Selected.Visibility = selected ? Visibility.Visible : Visibility.Hidden;
            }
        }

        private void PreviewCurrent()
        {
            if (preview == null) return;
            try { preview(current.Clone()); }
            catch (Exception exception) { ShowError("预览暂未完成。" + exception.Message); }
        }

        private void ChooseColor(ColorControl control)
        {
            string normalized;
            if (!TryHex(control.Input.Text, out normalized)) normalized = GetColor(current, control.Role);
            using (Forms.ColorDialog dialog = new Forms.ColorDialog())
            {
                dialog.FullOpen = true;
                dialog.Color = Drawing.ColorTranslator.FromHtml(normalized);
                IntPtr owner = new WindowInteropHelper(this).Handle;
                Forms.DialogResult result = owner == IntPtr.Zero ? dialog.ShowDialog() : dialog.ShowDialog(new ColorDialogOwner(owner));
                if (result == Forms.DialogResult.OK)
                    TrySetColor(control.Role, "#" + dialog.Color.R.ToString("X2") + dialog.Color.G.ToString("X2") + dialog.Color.B.ToString("X2"));
            }
        }

        private ColorControl ColorForRole(string role)
        {
            foreach (ColorControl control in colorControls)
                if (String.Equals(role, control.Role, StringComparison.OrdinalIgnoreCase)) return control;
            throw new ArgumentException("Color role must be background, primary, or secondary.", "role");
        }
        private static string GetColor(AppearanceSettings value, string role)
        {
            return role == "background" ? value.BackgroundColor : role == "primary" ? value.PrimaryTextColor : value.SecondaryTextColor;
        }
        private static void SetColor(AppearanceSettings value, string role, string color)
        {
            if (role == "background") value.BackgroundColor = color;
            else if (role == "primary") value.PrimaryTextColor = color;
            else value.SecondaryTextColor = color;
        }
        private static bool TryHex(string text, out string normalized)
        {
            normalized = null;
            if (text == null) return false;
            string value = text.Trim();
            if (value.Length == 6) value = "#" + value;
            if (value.Length != 7 || value[0] != '#') return false;
            for (int i = 1; i < value.Length; i++)
                if (!Uri.IsHexDigit(value[i])) return false;
            normalized = value.ToUpperInvariant();
            return true;
        }
        private static string FormatTransparency(double value) { return value.ToString("0.#", CultureInfo.CurrentCulture) + "%"; }
        private void ShowError(string message) { error.Text = message; error.Visibility = Visibility.Visible; }
        private void HideError() { error.Text = ""; error.Visibility = Visibility.Collapsed; }
        private static Brush ColorBrush(string hex) { return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); }
        private static TextBlock Text(string value, double size, Brush brush)
        { return new TextBlock { Text = value, FontSize = size, Foreground = brush, TextWrapping = TextWrapping.Wrap }; }

        private static Button Button(string label, string automationName, bool primary)
        {
            Button button = new Button { Content = label, MinWidth = 82, Padding = new Thickness(15, 8, 15, 8),
                Background = primary ? Accent : Brushes.White, Foreground = primary ? Brushes.White : Ink,
                BorderBrush = primary ? Accent : Outline, BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand, HorizontalContentAlignment = HorizontalAlignment.Center };
            string hover = primary ? "#126C84" : "#E6F0F4";
            string pressed = primary ? "#10566A" : "#D9EAF0";
            button.Style = (Style)XamlReader.Parse(@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
              <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
                <Border x:Name='Surface' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='5' Padding='{TemplateBinding Padding}'>
                  <ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center'/>
                </Border><ControlTemplate.Triggers>
                  <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Surface' Property='Background' Value='" + hover + @"'/></Trigger>
                  <Trigger Property='IsPressed' Value='True'><Setter TargetName='Surface' Property='Background' Value='" + pressed + @"'/></Trigger>
                  <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Surface' Property='BorderBrush' Value='#0F809B'/></Trigger>
                  <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.5'/></Trigger>
                </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>");
            AutomationProperties.SetName(button, automationName);
            return button;
        }

        private sealed class ColorControl
        {
            public string Role, Label;
            public TextBox Input;
            public Border Swatch, Field;
        }
        private sealed class PresetControl
        {
            public Button Button;
            public Border Selected;
        }
        private sealed class ColorDialogOwner : Forms.IWin32Window
        {
            public ColorDialogOwner(IntPtr handle) { Handle = handle; }
            public IntPtr Handle { get; private set; }
        }
    }
}
