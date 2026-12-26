using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace CornerTodo
{
    internal sealed partial class TaskEditor : Window
    {
        private readonly TextBox taskText;
        private readonly CheckBox useDeadline;
        private readonly StackPanel deadlineFields;
        private readonly TextBlock noDeadlineHint;
        private readonly DraftDatePicker date;
        private readonly CheckBox useTime;
        private readonly ComboBox hour;
        private readonly ComboBox minute;
        private readonly CheckBox useReminder;
        private readonly StackPanel reminderFields;
        private readonly TextBlock reminderAvailability;
        private readonly ComboBox reminderDays;
        private readonly ComboBox reminderHours;
        private readonly ComboBox reminderMinutes;
        private readonly TextBlock reminderSummary;
        private readonly TextBox notes;
        private readonly Expander notesSection;
        private readonly TextBlock notesCount;
        private readonly FileLinksEditor fileLinksEditor;
        private readonly RadioButton highPriority;
        private readonly RadioButton normalPriority;
        private readonly RadioButton lowPriority;
        private readonly CheckBox important;
        private readonly TextBlock quadrantPreview;
        private readonly int quadrantUrgentHours;
        private readonly TextBlock error;
        private readonly TodoItem original;
        private readonly Func<TaskDraft, bool> saveDraft;
        private readonly double fullEditorHeight;
        private readonly CheckBox useRecurrence;
        private readonly StackPanel recurrenceFields;
        private RecurrenceFrequency recurrenceFrequency;
        private readonly FrameworkElement intervalRow;
        private readonly TextBox intervalDays;
        private readonly RecurrenceDatesPicker specificDates;
        private DateTime? firstSelectedDate;
        private DateTime? deadlineAnchor, ordinaryDeadline, savedRecurringDeadline;
        private bool hasExplicitAnchor, changingDeadline;
        private readonly RecurringTaskRule initialRule;
        private readonly StackPanel weekDaysRow;
        private readonly CheckBox[] weekDays = new CheckBox[7];
        private readonly StackPanel monthDayRow;
        private readonly ComboBox monthDay;
        private readonly DraftDatePicker recurrenceStart;
        private readonly FrameworkElement recurrenceStartRow;
        private readonly TextBlock recurrenceSummary;
        private readonly TextBlock previewGeneration, previewDeadline, previewReminder;
        private readonly StackPanel nextPlan;
        private readonly Border recurrencePreview;
        private readonly TextBlock deadlineHint;
        private readonly bool editingRule;
        private readonly Button recoverRecurrence;
        public TaskDraft Result { get; private set; }
        internal Func<string> SaveErrorProvider { get; set; }
        internal Func<bool> RecoverRecurrenceHistory { get; set; }

        // DatePicker silently replaces an invalid entry with the previous selection
        // on blur. Reject that fallback even if Save runs before the dispatcher.
        private sealed class DraftDatePicker : DatePicker
        {
            private string rejected;

            public DraftDatePicker()
            {
                SelectedDateChanged += delegate { rejected = null; };
                DateValidationError += delegate(object sender, DatePickerDateValidationErrorEventArgs e) {
                    e.ThrowException = false;
                    rejected = e.Text;
                    Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.DataBind, new Action(delegate {
                        var input = GetTemplateChild("PART_TextBox") as TextBox;
                        if (rejected == null || input == null) return;
                        string raw = rejected;
                        rejected = null;
                        input.Text = raw;
                    }));
                };
            }

            public bool TryGetDate(out DateTime value)
            {
                var input = GetTemplateChild("PART_TextBox") as TextBox;
                return DateTime.TryParse(rejected ?? (input == null ? Text : input.Text),
                    CultureInfo.GetCultureInfo("zh-CN"), DateTimeStyles.AllowWhiteSpaces, out value) && rejected == null;
            }
        }

        public TaskEditor(TodoItem item) : this(item, false) { }

        internal TaskEditor(TodoItem item, bool focusNotes) : this(item, focusNotes, null) { }

        internal TaskEditor(TodoItem item, bool focusNotes, Func<TaskDraft, bool> saveDraft)
            : this(item, focusNotes, saveDraft, null, item == null || String.IsNullOrEmpty(item.RecurringRuleId)) { }

        internal TaskEditor(TodoItem item, bool focusNotes, Func<TaskDraft, bool> saveDraft,
            RecurrenceOptions initialRecurrence, bool allowRecurrence, int urgentHours = 24, IFileLinkService fileLinkService = null,
            RecurringTaskRule initialRule = null)
        {
            original = item;
            this.initialRule = initialRule;
            this.saveDraft = saveDraft;
            quadrantUrgentHours = QuadrantRules.NormalizeUrgentHours(urgentHours);
            DateTime displayedDue = item == null || !item.HasDeadline ? DateTime.Today :
                item.DueDate.Kind == DateTimeKind.Utc ? item.DueDate.ToLocalTime() : item.DueDate;
            editingRule = initialRecurrence != null;
            Title = editingRule ? "修改后续重复规则" : item == null ? "添加待办" : "编辑待办";
            bool showNotes = focusNotes || (item != null && !String.IsNullOrEmpty(item.Notes));
            fullEditorHeight = (showNotes ? 690 : 535) + (allowRecurrence ? 36 : 26) + 40 + 112 + 32;
            Width = 460; Height = fullEditorHeight - (item != null && !item.HasDeadline ? 85 : 0);
            MinWidth = 320; MinHeight = 300;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = false;
            Background = Theme.Brush("#F4F9FB");
            Foreground = Theme.Ink;
            FontFamily = new FontFamily("Microsoft YaHei UI"); FontSize = 14;
            UseLayoutRounding = true; SnapsToDevicePixels = true;
            var root = new Grid { Margin = new Thickness(25, 18, 25, 20) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Content = root;
            var heading = Theme.Text(Title, 23, Theme.Ink); heading.FontWeight = FontWeights.SemiBold;
            Add(root, heading, 0);
            var fields = new StackPanel { Margin = new Thickness(0, 0, 6, 4) };
            var scroll = new ScrollViewer { Content = fields, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Margin = new Thickness(0, 0, -6, 0),
                PanningMode = PanningMode.VerticalOnly, Style = Theme.PanelScrollViewer(), Foreground = Theme.Muted };
            AutomationProperties.SetName(scroll, "待办编辑内容"); Add(root, scroll, 1);
            var label = Theme.Text("事项", 13, Theme.Muted); label.Margin = new Thickness(0, 14, 0, 7); fields.Children.Add(label);
            taskText = new TextBox { Text = item == null ? "" : item.Text, Height = 76, AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap, MaxLength = 500, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(10, 8, 10, 8), Background = Brushes.White, BorderBrush = Theme.Brush("#BDD0D8"), FontSize = 15 };
            AutomationProperties.SetName(taskText, "待办事项"); fields.Children.Add(taskText);
            SetupStart(fields, item);
            useDeadline = new CheckBox { Content = "设置截止日期", IsChecked = item == null || item.HasDeadline,
                Foreground = Theme.Ink, Margin = new Thickness(0, 16, 0, 7) };
            AutomationProperties.SetName(useDeadline, "设置截止日期"); fields.Children.Add(useDeadline);
            noDeadlineHint = Theme.Text("未设截止，可随时补充", 12, Theme.Muted);
            AutomationProperties.SetName(noDeadlineHint, "无截止日期说明"); fields.Children.Add(noDeadlineHint);
            deadlineFields = new StackPanel();
            AutomationProperties.SetName(deadlineFields, "截止日期与时刻设置"); fields.Children.Add(deadlineFields);
            date = new DraftDatePicker { SelectedDate = displayedDue.Date,
                SelectedDateFormat = DatePickerFormat.Long, FontSize = 14, Padding = new Thickness(5),
                Language = System.Windows.Markup.XmlLanguage.GetLanguage("zh-CN") };
            ordinaryDeadline = date.SelectedDate;
            date.SelectedDateChanged += delegate {
                if (!changingDeadline) {
                    ordinaryDeadline = date.SelectedDate; savedRecurringDeadline = null;
                    if (useRecurrence != null && useRecurrence.IsChecked == true && deadlineAnchor.HasValue) hasExplicitAnchor = true;
                }
                UpdateRecurrenceFields();
            };
            AutomationProperties.SetName(date, "截止日期"); deadlineFields.Children.Add(date);
            var timeRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
            useTime = new CheckBox { Content = "设置具体时刻", IsChecked = item != null && item.HasDeadline && item.HasTime, VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(useTime, "设置具体时刻");
            hour = TimePart(24, item != null && item.HasDeadline && item.HasTime ? displayedDue.Hour : 18, "截止小时，24小时制");
            minute = TimePart(60, item != null && item.HasDeadline && item.HasTime ? displayedDue.Minute : 0, "截止分钟");
            hour.Margin = new Thickness(14, 0, 0, 0);
            hour.IsEnabled = minute.IsEnabled = useTime.IsChecked == true;
            useTime.Checked += delegate { hour.IsEnabled = minute.IsEnabled = true; UpdateReminderAvailability(); };
            useTime.Unchecked += delegate { hour.IsEnabled = minute.IsEnabled = false; UpdateReminderAvailability(); };
            var separator = Theme.Text(":", 15, Theme.Ink); separator.Width = 14;
            separator.TextAlignment = TextAlignment.Center; separator.VerticalAlignment = VerticalAlignment.Center;
            timeRow.Children.Add(useTime); timeRow.Children.Add(hour); timeRow.Children.Add(separator); timeRow.Children.Add(minute);
            deadlineFields.Children.Add(timeRow);
            useDeadline.Checked += delegate { UpdateDeadlineFields(); };
            useDeadline.Unchecked += delegate { UpdateDeadlineFields(); };
            UpdateDeadlineFields();
            useReminder = new CheckBox { Content = "提醒我", IsChecked = item != null && item.ReminderEnabled && item.HasDeadline && item.HasTime,
                Margin = new Thickness(0, 14, 0, 6), Foreground = Theme.Ink };
            AutomationProperties.SetName(useReminder, "提醒我"); fields.Children.Add(useReminder);
            reminderAvailability = Theme.Text("请先设置截止日期和具体时刻。", 11, Theme.Muted);
            AutomationProperties.SetName(reminderAvailability, "提醒启用说明"); fields.Children.Add(reminderAvailability);
            reminderFields = new StackPanel { Margin = new Thickness(12, 0, 0, 0) };
            AutomationProperties.SetName(reminderFields, "提醒提前时长设置"); fields.Children.Add(reminderFields);
            int lead = item != null && item.ReminderEnabled ? Math.Max(0, Math.Min(ReminderRules.MaxMinutes, item.ReminderMinutesBefore)) : 15;
            var reminderParts = new WrapPanel { Margin = new Thickness(0, 2, 0, 3) };
            var before = Theme.Text("提前", 12, Theme.Muted); before.Margin = new Thickness(0, 6, 8, 0); reminderParts.Children.Add(before);
            reminderDays = ReminderPart(ReminderRules.MaxDays, lead / 1440, "提醒提前天数", false);
            reminderHours = ReminderPart(23, (lead % 1440) / 60, "提醒提前小时数", true);
            reminderMinutes = ReminderPart(59, lead % 60, "提醒提前分钟数", true);
            AddReminderPart(reminderParts, reminderDays, "天"); AddReminderPart(reminderParts, reminderHours, "小时"); AddReminderPart(reminderParts, reminderMinutes, "分钟");
            reminderFields.Children.Add(reminderParts);
            var reminderHint = Theme.Text("可点选或输入；全部为0时，到期提醒。", 11, Theme.Muted);
            reminderHint.Margin = new Thickness(0, 2, 0, 4); reminderFields.Children.Add(reminderHint);
            reminderSummary = Theme.Text("", 12, Theme.Accent); reminderSummary.Margin = new Thickness(0, 0, 0, 3);
            AutomationProperties.SetName(reminderSummary, "提醒时间预览"); reminderFields.Children.Add(reminderSummary);
            useReminder.Checked += delegate { UpdateReminderFields(); };
            useReminder.Unchecked += delegate { UpdateReminderFields(); };
            foreach (ComboBox input in new[] { reminderDays, reminderHours, reminderMinutes, hour, minute }) {
                input.SelectionChanged += delegate { UpdateReminderPreview(); };
                input.AddHandler(TextBoxBase.TextChangedEvent, new TextChangedEventHandler(delegate { UpdateReminderPreview(); }));
            }
            date.SelectedDateChanged += delegate { UpdateReminderPreview(); };
            date.AddHandler(TextBoxBase.TextChangedEvent, new TextChangedEventHandler(delegate { UpdateReminderPreview(); }));
            UpdateReminderAvailability();
            SetupProgress(fields, item);
            useRecurrence = new CheckBox { Content = "重复任务", IsChecked = initialRecurrence != null,
                Margin = new Thickness(0, 15, 0, 6), Visibility = allowRecurrence ? Visibility.Visible : Visibility.Collapsed,
                IsEnabled = true };
            AutomationProperties.SetName(useRecurrence, "重复任务"); fields.Children.Add(useRecurrence);
            if (editingRule) useRecurrence.ToolTip = "取消后保存会要求确认停止后续重复，已有事项保留。";
            if (!allowRecurrence) {
                var originHint = Theme.Text("仅编辑本次事项，不改变后续重复规则。", 12, Theme.Muted);
                originHint.Margin = new Thickness(0, 14, 0, 0); fields.Children.Add(originHint);
            }
            recurrenceFields = new StackPanel { Margin = new Thickness(12, 0, 0, 0) };
            AutomationProperties.SetName(recurrenceFields, "重复任务设置"); fields.Children.Add(recurrenceFields);
            recurrenceFrequency = initialRecurrence == null ? RecurrenceFrequency.Daily : initialRecurrence.Frequency;
            var modes = new UniformGrid { Columns = 4 };
            var modeStyle = Theme.SegmentedOption();
            string[] modeNames = { "按天", "按周", "按月", "指定日期" };
            for (int index = 0; index < modeNames.Length; index++) {
                RecurrenceFrequency mode = (RecurrenceFrequency)(index + 1);
                var option = new RadioButton { Content = modeNames[index], Style = modeStyle, IsChecked = mode == recurrenceFrequency,
                    FontSize = 12, Padding = new Thickness(1, 6, 1, 6) };
                AutomationProperties.SetName(option, "重复方式：" + modeNames[index]);
                option.Checked += delegate {
                    recurrenceFrequency = mode;
                    MoveDeadlineAnchor(ActiveStart(), true);
                    UpdateRecurrenceFields();
                };
                modes.Children.Add(option);
            }
            var modeLabel = Theme.Text("重复方式", 12, Theme.Muted); modeLabel.Margin = new Thickness(0, 3, 0, 4);
            recurrenceFields.Children.Add(modeLabel); recurrenceFields.Children.Add(modes);
            SetupWorkdays(initialRecurrence);
            var interval = new StackPanel { Orientation = Orientation.Horizontal };
            var every = Theme.Text("每", 13, Theme.Ink); every.VerticalAlignment = VerticalAlignment.Center; interval.Children.Add(every);
            intervalDays = new TextBox { Text = (initialRecurrence == null ? 1 : initialRecurrence.IntervalDays).ToString(CultureInfo.InvariantCulture),
                Width = 56, Padding = new Thickness(3), TextAlignment = TextAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
                Margin = new Thickness(7, 0, 0, 0) };
            AutomationProperties.SetName(intervalDays, "重复间隔天数"); interval.Children.Add(intervalDays);
            var steppers = new StackPanel(); AddStepButton(steppers, 1); AddStepButton(steppers, -1); interval.Children.Add(steppers);
            var unit = Theme.Text("天一次", 13, Theme.Ink); unit.Margin = new Thickness(7, 0, 0, 0);
            unit.VerticalAlignment = VerticalAlignment.Center; interval.Children.Add(unit);
            intervalRow = RecurrenceField("重复间隔", interval); recurrenceFields.Children.Add(intervalRow);
            weekDaysRow = new StackPanel(); var dayChoices = new UniformGrid { Columns = 7 };
            Style dayStyle = WeekDayStyle();
            string[] dayLabels = { "日", "一", "二", "三", "四", "五", "六" };
            for (int order = 0; order < 7; order++) {
                int day = (order + 1) % 7;
                weekDays[day] = new CheckBox { Content = dayLabels[day], Style = dayStyle,
                    IsChecked = initialRecurrence == null ? day == (int)DateTime.Today.DayOfWeek : (initialRecurrence.WeekDays & (1 << day)) != 0,
                    Margin = new Thickness(0, 0, order == 6 ? 0 : 3, 0) };
                AutomationProperties.SetName(weekDays[day], "重复星期" + dayLabels[day]);
                dayChoices.Children.Add(weekDays[day]);
                weekDays[day].Checked += delegate { UpdateRecurrenceFields(); };
                weekDays[day].Unchecked += delegate { UpdateRecurrenceFields(); };
            }
            weekDaysRow.Children.Add(RecurrenceField("重复日", dayChoices)); recurrenceFields.Children.Add(weekDaysRow);
            monthDayRow = new StackPanel();
            monthDay = new ComboBox { MinWidth = 140, HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(7, 5, 7, 5), MaxDropDownHeight = 220 };
            for (int day = 1; day <= 31; day++) monthDay.Items.Add(day + "日");
            monthDay.Items.Add("每月最后一天");
            monthDay.SelectedIndex = initialRecurrence == null ? DateTime.Today.Day - 1 : initialRecurrence.UseLastDay ? 31 : initialRecurrence.DayOfMonth - 1;
            AutomationProperties.SetName(monthDay, "每月生成日期");
            monthDayRow.Children.Add(RecurrenceField("生成日期", monthDay));
            var shortMonthHint = Theme.Text("短月按当月最后一天生成，下月仍按原定日期。", 11, Theme.Muted);
            shortMonthHint.Margin = new Thickness(0, 3, 0, 6); monthDayRow.Children.Add(shortMonthHint);
            recurrenceFields.Children.Add(monthDayRow);
            recurrenceStart = new DraftDatePicker { SelectedDate = initialRecurrence == null ? DateTime.Today : initialRecurrence.StartDate,
                SelectedDateFormat = DatePickerFormat.Long, Padding = new Thickness(5), Language = System.Windows.Markup.XmlLanguage.GetLanguage("zh-CN") };
            AutomationProperties.SetName(recurrenceStart, "重复开始日期");
            recurrenceStartRow = RecurrenceField("开始日期", recurrenceStart); recurrenceFields.Children.Add(recurrenceStartRow);
            var dates = initialRecurrence == null ? null : initialRecurrence.SelectedDates;
            firstSelectedDate = dates != null && dates.Count > 0 ? (DateTime?)dates[0] : null;
            deadlineAnchor = ActiveStart();
            hasExplicitAnchor = editingRule;
            specificDates = new RecurrenceDatesPicker(dates, firstSelectedDate ?? DateTime.Today, dayStyle);
            AutomationProperties.SetName(specificDates, "指定日期选择"); recurrenceFields.Children.Add(specificDates);
            specificDates.SelectionChanged += UpdateSelectedStart;
            recurrenceSummary = Theme.Text("", 11, Theme.Muted);
            AutomationProperties.SetName(recurrenceSummary, "接下来三次预览");
            var previewBody = new StackPanel();
            var previewHeading = Theme.Text("下次计划", 13, Theme.Ink);
            previewHeading.FontWeight = FontWeights.SemiBold;
            previewBody.Children.Add(previewHeading);
            nextPlan = new StackPanel { Margin = new Thickness(0, 3, 0, 5) };
            previewGeneration = PlanRow(nextPlan, "生成日期");
            previewDeadline = PlanRow(nextPlan, "截止时间");
            previewReminder = PlanRow(nextPlan, "提醒时间");
            previewBody.Children.Add(nextPlan); previewBody.Children.Add(recurrenceSummary);
            recurrencePreview = new Border { Background = Theme.Brush("#E7F2F4"), CornerRadius = new CornerRadius(5),
                Padding = new Thickness(9, 6, 9, 6), Margin = new Thickness(0, 3, 0, 4), Child = previewBody };
            recurrenceFields.Children.Add(recurrencePreview);
            deadlineHint = Theme.Text("", 11, Theme.Muted);
            recurrenceFields.Children.Add(deadlineHint);
            useRecurrence.Checked += delegate {
                if (savedRecurringDeadline.HasValue) SetDisplayedDeadline(savedRecurringDeadline);
                MoveDeadlineAnchor(ActiveStart(), false); UpdateRecurrenceFields();
            };
            useRecurrence.Unchecked += delegate {
                savedRecurringDeadline = date.SelectedDate;
                SetDisplayedDeadline(ordinaryDeadline); UpdateRecurrenceFields();
            };
            intervalDays.TextChanged += delegate { UpdateRecurrenceFields(); };
            intervalDays.PreviewKeyDown += delegate(object sender, KeyEventArgs args) {
                if (args.Key == Key.Up || args.Key == Key.Down) { StepInterval(args.Key == Key.Up ? 1 : -1); args.Handled = true; }
            };
            monthDay.SelectionChanged += delegate { UpdateRecurrenceFields(); };
            recurrenceStart.SelectedDateChanged += delegate {
                hasExplicitAnchor = true;
                if (recurrenceFrequency != RecurrenceFrequency.SelectedDates) MoveDeadlineAnchor(recurrenceStart.SelectedDate, false);
                UpdateRecurrenceFields();
            };
            recurrenceStart.AddHandler(TextBoxBase.TextChangedEvent, new TextChangedEventHandler(delegate {
                if (useRecurrence.IsChecked == true && recurrenceFrequency != RecurrenceFrequency.SelectedDates) UpdateRecurrenceFields();
            }));
            UpdateRecurrenceFields();
            var priorityLabel = Theme.Text("优先级", 13, Theme.Muted); priorityLabel.Margin = new Thickness(0, 16, 0, 7); fields.Children.Add(priorityLabel);
            var priorities = new Grid();
            for (int i = 0; i < 3; i++) priorities.ColumnDefinitions.Add(new ColumnDefinition());
            Style priorityStyle = Theme.SegmentedOption();
            highPriority = PriorityOption("高", TaskPriority.High, priorityStyle);
            normalPriority = PriorityOption("中", TaskPriority.Normal, priorityStyle);
            lowPriority = PriorityOption("低", TaskPriority.Low, priorityStyle);
            Grid.SetColumn(normalPriority, 1); Grid.SetColumn(lowPriority, 2);
            priorities.Children.Add(highPriority); priorities.Children.Add(normalPriority); priorities.Children.Add(lowPriority);
            TaskPriority selectedPriority = item == null ? TaskPriority.Normal : item.Priority;
            highPriority.IsChecked = selectedPriority == TaskPriority.High;
            lowPriority.IsChecked = selectedPriority == TaskPriority.Low;
            normalPriority.IsChecked = !highPriority.IsChecked.Value && !lowPriority.IsChecked.Value;
            fields.Children.Add(priorities);

            var importanceContent = new StackPanel();
            important = new CheckBox { Content = "标为重要", IsChecked = item != null && item.IsImportant,
                Foreground = Theme.Ink, FontWeight = FontWeights.SemiBold, FontSize = 14 };
            AutomationProperties.SetName(important, "标为重要"); importanceContent.Children.Add(important);
            var importanceHint = Theme.Text("用于四象限分类，紧急程度按截止时间判断。", 11, Theme.Muted);
            importanceHint.Margin = new Thickness(22, 5, 0, 0); importanceContent.Children.Add(importanceHint);
            var importanceCard = new Border { Child = importanceContent, Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 14, 0, 0), CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1),
                BorderBrush = Theme.Brush("#A5D3D6"), Background = Theme.Brush("#E9F5F6") };
            fields.Children.Add(importanceCard);

            notes = new TextBox { Text = item == null ? "" : item.Notes ?? "", Height = 120, AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap, MaxLength = TodoRules.MaxNotesLength, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(10, 8, 10, 8), Background = Brushes.White, BorderBrush = Theme.Brush("#BDD0D8"), FontSize = 14,
                Margin = new Thickness(0, 8, 0, 0) };
            AutomationProperties.SetName(notes, "备注，选填");
            notesCount = Theme.Text("", 11, Theme.Muted); notesCount.Margin = new Thickness(0, 6, 0, 0);
            AutomationProperties.SetName(notesCount, "备注字数");
            var notesContent = new StackPanel(); notesContent.Children.Add(notes); notesContent.Children.Add(notesCount);
            notesSection = new Expander { Header = "备注（选填）", Content = notesContent, IsExpanded = showNotes,
                Margin = new Thickness(0, 18, 0, 0), Foreground = Theme.Ink, FontSize = 13 };
            AutomationProperties.SetName(notesSection, "展开或收起备注"); fields.Children.Add(notesSection);
            notes.TextChanged += delegate { UpdateNotesCount(); }; UpdateNotesCount();

            fileLinksEditor = new FileLinksEditor(item == null ? null : item.FileLinks,
                fileLinkService ?? new WindowsFileLinkService(), delegate { return this; });
            fields.Children.Add(fileLinksEditor);
            AllowDrop = true;
            PreviewDragEnter += PreviewFileDrag;
            PreviewDragOver += PreviewFileDrag;
            PreviewDragLeave += delegate { fileLinksEditor.FinishDrag(); };
            PreviewDrop += delegate(object sender, DragEventArgs args) {
                if (!FileLinkDrop.HasPaths(args.Data)) return;
                DragDropEffects effect = FileLinkDrop.Effect(args.Data, args.AllowedEffects);
                args.Handled = true;
                args.Effects = effect != DragDropEffects.None && fileLinksEditor.DropFiles(args.Data) ? effect : DragDropEffects.None;
                fileLinksEditor.FinishDrag();
            };
            fileLinksEditor.Expanded += delegate { UpdateEditorHeight(); };
            fileLinksEditor.Collapsed += delegate { UpdateEditorHeight(); };
            fileLinksEditor.LinksChanged += delegate { UpdateEditorHeight(); };
            UpdateEditorHeight();

            var quadrantRow = new WrapPanel { Margin = new Thickness(0, 14, 0, 0) };
            var quadrantLabel = Theme.Text(item != null && item.IsCompleted && item.CompletedAt.HasValue ?
                "按完成时的紧急程度归类" : "归类预览", 12, Theme.Muted);
            quadrantLabel.Margin = new Thickness(0, 5, 12, 4); quadrantRow.Children.Add(quadrantLabel);
            quadrantPreview = Theme.Text("", 12, Theme.Accent); quadrantPreview.FontWeight = FontWeights.SemiBold;
            AutomationProperties.SetName(quadrantPreview, "四象限归类预览");
            var quadrantBadge = new Border { Child = quadrantPreview, CornerRadius = new CornerRadius(5),
                Padding = new Thickness(9, 5, 9, 5), Background = Theme.Brush("#E0F0F2") };
            quadrantRow.Children.Add(quadrantBadge); fields.Children.Add(quadrantRow);
            important.Checked += delegate { UpdateQuadrantPreview(); };
            important.Unchecked += delegate { UpdateQuadrantPreview(); };
            useDeadline.Checked += delegate { UpdateQuadrantPreview(); };
            useDeadline.Unchecked += delegate { UpdateQuadrantPreview(); };
            useTime.Checked += delegate { UpdateQuadrantPreview(); };
            useTime.Unchecked += delegate { UpdateQuadrantPreview(); };
            date.SelectedDateChanged += delegate { UpdateQuadrantPreview(); };
            date.AddHandler(TextBoxBase.TextChangedEvent, new TextChangedEventHandler(delegate { UpdateQuadrantPreview(); }));
            foreach (ComboBox input in new[] { hour, minute }) {
                input.SelectionChanged += delegate { UpdateQuadrantPreview(); };
                input.AddHandler(TextBoxBase.TextChangedEvent, new TextChangedEventHandler(delegate { UpdateQuadrantPreview(); }));
            }
            UpdateQuadrantPreview();

            error = Theme.Text("", 12, Theme.Warning); error.Margin = new Thickness(0, 8, 0, 0);
            AutomationProperties.SetName(error, "待办编辑错误提示");
            WatchDateError(date, "请选择有效的截止日期。");
            WatchDateError(plannedDate, "请选择有效的计划开始日期。");
            WatchDateError(recurrenceStart, "请选择有效的重复开始日期。");
            var errorArea = new StackPanel(); errorArea.Children.Add(error);
            recoverRecurrence = new Button { Content = "处理遗漏并保留输入…", Style = Theme.FlatButton(),
                HorizontalAlignment = HorizontalAlignment.Left, Visibility = Visibility.Collapsed, Padding = new Thickness(0, 4, 8, 4) };
            AutomationProperties.SetName(recoverRecurrence, "保留草稿处理遗漏周期");
            recoverRecurrence.Click += delegate {
                if (RecoverRecurrenceHistory != null && RecoverRecurrenceHistory()) {
                    error.Text = "遗漏周期已处理，输入仍保留，请再次点击保存。";
                    recoverRecurrence.Visibility = Visibility.Collapsed;
                }
                else error.Text = "遗漏周期尚未处理完，输入仍保留，可继续处理或稍后重试。";
            };
            errorArea.Children.Add(recoverRecurrence);
            var errorScroll = new ScrollViewer { Content = errorArea, MaxHeight = 120,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            AutomationProperties.SetName(errorScroll, "待办保存错误详情"); Add(root, errorScroll, 2);
            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 12, 0, 0) };
            var cancel = new Button { Content = "取消", MinWidth = 70, Style = Theme.FlatButton(), IsCancel = true };
            var save = new Button { Content = "保存", MinWidth = 78, Margin = new Thickness(10, 0, 0, 0),
                Padding = new Thickness(16, 8, 16, 8), Style = Theme.PrimaryButton() };
            cancel.Click += delegate { DialogResult = false; };
            save.Click += delegate { Save(); };
            AutomationProperties.SetName(cancel, "取消编辑待办"); AutomationProperties.SetName(save, "保存待办");
            actions.Children.Add(cancel); actions.Children.Add(save); Add(root, actions, 3);
            TextBox initialFocus = focusNotes ? notes : taskText;
            FocusManager.SetFocusedElement(this, initialFocus);
            Loaded += delegate {
                initialFocus.Focus(); initialFocus.CaretIndex = initialFocus.Text.Length;
                if (focusNotes) initialFocus.BringIntoView();
            };
            CommandBindings.Add(new CommandBinding(ApplicationCommands.Save, delegate(object sender, ExecutedRoutedEventArgs e) { Save(); e.Handled = true; }));
            InputBindings.Add(new KeyBinding(ApplicationCommands.Save, new KeyGesture(Key.Enter, ModifierKeys.Control)));
        }

        private void WatchDateError(DraftDatePicker picker, string message)
        {
            picker.DateValidationError += delegate { error.Text = message; };
            picker.AddHandler(TextBoxBase.TextChangedEvent, new TextChangedEventHandler(delegate {
                DateTime value;
                if (error.Text == message && picker.TryGetDate(out value)) error.Text = "";
            }));
        }

        private static void Add(Grid grid, UIElement element, int row) { Grid.SetRow(element, row); grid.Children.Add(element); }

        private static ComboBox TimePart(int count, int selected, string name)
        {
            var input = new ComboBox { Width = 60, IsEditable = true, IsTextSearchEnabled = false,
                StaysOpenOnEdit = true, MaxDropDownHeight = 180, Padding = new Thickness(6, 5, 3, 5),
                Background = Brushes.White, BorderBrush = Theme.Brush("#BDD0D8"), Foreground = Theme.Ink,
                VerticalContentAlignment = VerticalAlignment.Center };
            for (int value = 0; value < count; value++) input.Items.Add(value.ToString("00", CultureInfo.InvariantCulture));
            input.SelectedIndex = selected;
            AutomationProperties.SetName(input, name);
            return input;
        }

        private static bool TryTimePart(ComboBox input, int maximum, out int value)
        {
            string text = input.Text.Trim(); value = 0;
            if (text.Length < 1 || text.Length > 2) return false;
            for (int index = 0; index < text.Length; index++)
                if (text[index] < '0' || text[index] > '9') return false;
            return Int32.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value <= maximum;
        }

        private static ComboBox ReminderPart(int maximum, int selected, string name, bool padded)
        {
            var input = new ComboBox { Width = padded ? 52 : 62, IsEditable = true, IsTextSearchEnabled = false,
                StaysOpenOnEdit = true, MaxDropDownHeight = 180, Padding = new Thickness(4, 5, 2, 5),
                Background = Brushes.White, BorderBrush = Theme.Brush("#BDD0D8"), Foreground = Theme.Ink,
                VerticalContentAlignment = VerticalAlignment.Center };
            // Long day counts remain directly editable without creating thousands
            // of visual dropdown items every time an editor is opened.
            int regular = Math.Min(maximum, padded ? maximum : 31);
            for (int value = 0; value <= regular; value++) input.Items.Add(value.ToString(padded ? "00" : "0", CultureInfo.InvariantCulture));
            if (!padded) foreach (int value in new[] { 60, 90, 180, 365, 730, 1095, 1825, maximum })
                if (value > regular && !input.Items.Contains(value.ToString(CultureInfo.InvariantCulture))) input.Items.Add(value.ToString(CultureInfo.InvariantCulture));
            string selectedText = selected.ToString(padded ? "00" : "0", CultureInfo.InvariantCulture);
            input.SelectedItem = selectedText; input.Text = selectedText;
            input.ToolTip = "可点选或输入0–" + maximum.ToString(CultureInfo.InvariantCulture);
            AutomationProperties.SetName(input, name); return input;
        }

        private static void AddReminderPart(Panel parent, ComboBox input, string unit)
        {
            var group = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 8, 4) };
            var label = Theme.Text(unit, 12, Theme.Ink); label.Margin = new Thickness(4, 0, 0, 0); label.VerticalAlignment = VerticalAlignment.Center;
            group.Children.Add(input); group.Children.Add(label); parent.Children.Add(group);
        }

        private bool TryReminderLead(out int lead)
        {
            lead = 0; int days, hours, minutes;
            if (!TryReminderPart(reminderDays, ReminderRules.MaxDays, out days) || !TryReminderPart(reminderHours, 23, out hours)
                || !TryReminderPart(reminderMinutes, 59, out minutes)) return false;
            lead = days * 1440 + hours * 60 + minutes;
            return lead <= ReminderRules.MaxMinutes;
        }

        private static bool TryReminderPart(ComboBox input, int maximum, out int value)
        {
            value = 0; string text = input.Text.Trim();
            if (text.Length == 0 || text.Length > 4) return false;
            foreach (char character in text) if (character < '0' || character > '9') return false;
            return Int32.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value <= maximum;
        }

        private void UpdateReminderAvailability()
        {
            if (useReminder == null || reminderFields == null) return;
            bool available = useDeadline.IsChecked == true && useTime.IsChecked == true;
            useReminder.IsEnabled = available;
            useReminder.ToolTip = available ? "默认关闭，开启后可选择提前多久提醒。" : "请先设置截止日期和具体时刻。";
            if (!available) useReminder.IsChecked = false;
            reminderAvailability.Visibility = available ? Visibility.Collapsed : Visibility.Visible;
            UpdateReminderFields();
        }

        private void UpdateReminderFields()
        {
            if (reminderFields == null) return;
            reminderFields.Visibility = useReminder.IsChecked == true && useReminder.IsEnabled ? Visibility.Visible : Visibility.Collapsed;
            UpdateReminderPreview(); UpdateEditorHeight();
        }

        private static TextBlock PlanRow(Panel panel, string label)
        {
            var row = new DockPanel { Margin = new Thickness(0, 1, 0, 1) };
            var caption = Theme.Text(label, 12, Theme.Muted);
            caption.Width = 70;
            var value = Theme.Text("", 12, Theme.Ink);
            AutomationProperties.SetName(value, "下次" + label);
            row.Children.Add(caption); row.Children.Add(value); panel.Children.Add(row);
            return value;
        }

        private static string PlanDate(DateTime day, bool time)
        {
            string format = day.Year == DateTime.Today.Year ? "M月d日" : "yyyy年M月d日";
            return day.ToString(format + (time ? " HH:mm" : ""), CultureInfo.InvariantCulture);
        }

        private void UpdateReminderPreview()
        {
            if (reminderSummary == null) return;
            bool repeating = deadlineHint != null && useRecurrence.IsChecked == true;
            bool remind = reminderFields.Visibility == Visibility.Visible;
            reminderSummary.Visibility = repeating ? Visibility.Collapsed : Visibility.Visible;
            if (!remind && !repeating) return;
            bool deadline = useDeadline.IsChecked == true, timed = deadline && useTime.IsChecked == true;
            DateTime due = DateTime.MinValue;
            int selectedHour, selectedMinute;
            string issue = null;
            if (deadline && !date.TryGetDate(out due)) issue = "请先填写有效的截止日期。";
            else if (timed) {
                if (!TryTimePart(hour, 23, out selectedHour) || !TryTimePart(minute, 59, out selectedMinute))
                    issue = "请先填写有效的具体时刻。";
                else due = due.Date.AddHours(selectedHour).AddMinutes(selectedMinute);
            }
            if (repeating) {
                RecurringTaskRule rule = null;
                if (issue == null) issue = BuildPreviewRule(due, out rule);
                DateTime? day = issue == null ? NextGeneration(rule) : null;
                if (issue == null && !day.HasValue) issue = "没有后续日期";
                if (issue == null && deadline && !TryOccurrenceDeadline(rule, day.Value, ref due))
                    issue = "下次截止日期超出范围，请调整开始或截止日期。";
                nextPlan.Visibility = issue == null ? Visibility.Visible : Visibility.Collapsed;
                recurrenceSummary.Foreground = issue == null ? Theme.Muted : Theme.Warning;
                recurrenceSummary.Text = issue ?? ("近期生成  " + UpcomingDates(rule, day.Value));
                if (issue == null) {
                    previewGeneration.Text = PlanDate(day.Value, false) + "（周" + "日一二三四五六"[(int)day.Value.DayOfWeek] + "）";
                    previewDeadline.Text = deadline ? PlanDate(due, timed) : "未设截止";
                    previewReminder.Text = "未开启"; previewReminder.Foreground = Theme.Muted;
                }
            }
            if (!remind) return;
            int lead = 0;
            if (issue == null && !TryReminderLead(out lead)) issue = "请填写有效的天数、小时数和分钟数。";
            DateTime? reminderAt = issue != null ? (DateTime?)null : ReminderRules.GetReminderTime(new TodoItem { HasDeadline = true, HasTime = true, DueDate = due,
                ReminderEnabled = true, ReminderMinutesBefore = lead });
            if (!reminderAt.HasValue) {
                reminderSummary.Text = issue ?? "提前时长超出可用日期范围，请减少。";
                reminderSummary.Foreground = Theme.Warning;
                if (repeating) { previewReminder.Text = reminderSummary.Text; previewReminder.Foreground = Theme.Warning; }
                return;
            }
            DateTime local = reminderAt.Value.Kind == DateTimeKind.Utc ? reminderAt.Value.ToLocalTime() : reminderAt.Value;
            bool passed = local < DateTime.Now;
            if (!repeating && original != null && original.IsCompleted) {
                reminderSummary.Text = passed ? "任务已完成，提醒时间已过，不补弹。" :
                    "任务已完成，需在" + PlanDate(local, true) + " 前恢复为未完成才会提醒。";
                reminderSummary.Foreground = Theme.Muted;
                return;
            }
            string warning = passed ? "（时间已过，保存后不补弹）" : "";
            reminderSummary.Text = "将于" + PlanDate(local, true) + " 提醒" + warning;
            reminderSummary.Foreground = passed ? Theme.Muted : Theme.Accent;
            if (repeating) {
                previewReminder.Text = PlanDate(local, true) + warning;
                previewReminder.Foreground = reminderSummary.Foreground;
            }
        }

        private static RadioButton PriorityOption(string label, TaskPriority priority, Style style)
        {
            var option = new RadioButton { Content = label, Tag = priority, GroupName = "task-priority", Style = style,
                Margin = new Thickness(priority == TaskPriority.High ? 0 : 5, 0, priority == TaskPriority.Low ? 0 : 5, 0) };
            AutomationProperties.SetName(option, "优先级：" + label); return option;
        }

        private void UpdateNotesCount()
        {
            notesCount.Text = "仅在详情中显示 · " + notes.Text.Length.ToString(CultureInfo.InvariantCulture) + " / " + TodoRules.MaxNotesLength.ToString(CultureInfo.InvariantCulture);
            notesCount.Foreground = notes.Text.Length > TodoRules.MaxNotesLength ? Theme.Warning : Theme.Muted;
        }

        private void UpdateQuadrantPreview()
        {
            bool hasDeadline = useDeadline.IsChecked == true;
            bool hasTime = hasDeadline && useTime.IsChecked == true;
            DateTime due = DateTime.MinValue;
            if (hasDeadline) {
                DateTime selected;
                if (!date.TryGetDate(out selected)) {
                    quadrantPreview.Text = "请先填写有效截止日期"; quadrantPreview.Foreground = Theme.Warning; return;
                }
                due = selected.Date;
                if (hasTime) {
                    int selectedHour, selectedMinute;
                    if (!TryTimePart(hour, 23, out selectedHour) || !TryTimePart(minute, 59, out selectedMinute)) {
                        quadrantPreview.Text = "请先填写有效具体时刻"; quadrantPreview.Foreground = Theme.Warning; return;
                    }
                    due = due.AddHours(selectedHour).AddMinutes(selectedMinute);
                }
                due = PreserveOriginalDeadline(due, hasTime);
                string issue;
                if ((original == null || !original.IsCompleted) && !TryPreviewDeadline(ref due, out issue)) {
                    quadrantPreview.Text = issue; quadrantPreview.Foreground = Theme.Warning; return;
                }
            }
            var preview = new TodoItem { IsImportant = important.IsChecked == true, HasDeadline = hasDeadline,
                IsCompleted = original != null && original.IsCompleted, CompletedAt = original == null ? null : original.CompletedAt,
                HasTime = hasTime, DueDate = due };
            quadrantPreview.Text = QuadrantRules.Label(QuadrantRules.Classify(preview, DateTime.Now, quadrantUrgentHours));
            quadrantPreview.Foreground = Theme.Accent;
        }

        private DateTime PreserveOriginalDeadline(DateTime due, bool hasTime)
        {
            if (original != null && original.HasDeadline && hasTime == original.HasTime) {
                DateTime localOriginal = original.DueDate.Kind == DateTimeKind.Utc ? original.DueDate.ToLocalTime() : original.DueDate;
                if (due.Date == localOriginal.Date && (!hasTime || (due.Hour == localOriginal.Hour && due.Minute == localOriginal.Minute)))
                    return original.DueDate;
            }
            return due;
        }

        private void UpdateDeadlineFields()
        {
            bool enabled = useDeadline.IsChecked == true;
            deadlineFields.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
            noDeadlineHint.Visibility = enabled ? Visibility.Collapsed : Visibility.Visible;
            if (deadlineHint != null && useRecurrence.IsChecked == true) MoveDeadlineAnchor(ActiveStart(), false);
            UpdateRecurrenceFields();
            UpdateReminderAvailability();
            UpdateEditorHeight();
        }

        private void UpdateEditorHeight()
        {
            double extra = useRecurrence != null && useRecurrence.IsChecked == true ? (recurrenceFrequency == RecurrenceFrequency.SelectedDates ? 458 : 315) : 0;
            if (reminderFields != null && reminderFields.Visibility == Visibility.Visible) extra += 92;
            extra += 65;
            if (useStart != null && useStart.IsChecked == true) extra += 78;
            if (trackProgress != null && trackProgress.IsChecked == true) extra += 52;
            if (useRecurrence != null && useRecurrence.IsChecked == true && CurrentWorkdays() != WorkdayMode.None) extra += 110;
            if (reminderAvailability != null && reminderAvailability.Visibility == Visibility.Visible) extra += 18;
            if (fileLinksEditor != null && fileLinksEditor.IsExpanded) extra += Math.Min(220, 84 + fileLinksEditor.FileLinks.Count * 64);
            Height = Math.Max(MinHeight, Math.Min(MaxHeight, fullEditorHeight - (useDeadline.IsChecked == true ? 0 : 85) + extra));
        }

        private void UpdateRecurrenceFields()
        {
            if (recurrenceFields == null || deadlineHint == null) return;
            recurrenceFields.Visibility = useRecurrence.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            UpdatePlanFields();
            intervalRow.Visibility = recurrenceFrequency == RecurrenceFrequency.Daily && !IsWorkdayRule ? Visibility.Visible : Visibility.Collapsed;
            weekDaysRow.Visibility = recurrenceFrequency == RecurrenceFrequency.Weekly ? Visibility.Visible : Visibility.Collapsed;
            monthDayRow.Visibility = recurrenceFrequency == RecurrenceFrequency.Monthly && !IsWorkdayRule ? Visibility.Visible : Visibility.Collapsed;
            bool specified = recurrenceFrequency == RecurrenceFrequency.SelectedDates;
            specificDates.Visibility = specified ? Visibility.Visible : Visibility.Collapsed;
            recurrenceStartRow.Visibility = specified ? Visibility.Collapsed : Visibility.Visible;
            if (specified && useRecurrence.IsChecked == true) specificDates.EnsureCalendar(recurrenceStart.SelectedDate ?? DateTime.Today);
            deadlineHint.Text = specified ? "设置截止日期后，每期按与首个选定日期的间隔顺延。" : "设置截止日期后，每期按与开始日期的间隔顺延。";
            deadlineHint.Visibility = useDeadline.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            UpdateReminderPreview();
            if (quadrantPreview != null) UpdateQuadrantPreview();
            UpdateEditorHeight();
        }

        private string BuildPreviewRule(DateTime? due, out RecurringTaskRule rule)
        {
            rule = null;
            RecurrenceOptions options = ReadRecurrenceOptions();
            if (options.IntervalDays < 1) return "请输入正整数天数。";
            if (options.Frequency == RecurrenceFrequency.Weekly && options.WeekDays == 0) return "请选择重复星期。";
            if (options.Frequency == RecurrenceFrequency.SelectedDates) {
                if (!firstSelectedDate.HasValue) return "请选择重复日期。";
            } else {
                DateTime start;
                if (!recurrenceStart.TryGetDate(out start)) return "请选择有效的开始日期。";
                options.StartDate = start.Date;
            }
            if (initialRule != null && initialRule.IsPaused) return "当前规则已暂停，恢复后按所选日期生成。";
            DateTime today = DateTime.Today;
            bool scheduled = useDeadline.IsChecked == true && due.HasValue;
            if (scheduled && due.Value.Date < options.StartDate.Date) return "截止日期不能早于重复开始日期。";
            rule = new RecurringTaskRule { Recurrence = options, HasDeadline = scheduled,
                DeadlineOffsetDays = scheduled ? (due.Value.Date - options.StartDate.Date).Days : 0,
                DeadlineTimeTicks = scheduled ? due.Value.TimeOfDay.Ticks : 0 };
            if (editingRule) RecurringTasks.ApplyFutureEditHistory(rule, initialRule, today);
            return null;
        }

        private bool TryPreviewDeadline(ref DateTime due, out string issue)
        {
            issue = null;
            if (useRecurrence == null || useRecurrence.IsChecked != true || deadlineHint == null) return true;
            RecurringTaskRule rule;
            issue = BuildPreviewRule(due.Kind == DateTimeKind.Utc ? due.ToLocalTime() : due, out rule);
            if (issue != null) return false;
            DateTime? day = NextGeneration(rule);
            if (!day.HasValue) { issue = "没有后续日期"; return false; }
            if (TryOccurrenceDeadline(rule, day.Value, ref due)) return true;
            issue = "下次截止日期超出范围，请调整开始或截止日期。";
            return false;
        }

        private DateTime? NextGeneration(RecurringTaskRule rule)
        {
            return !editingRule && original != null
                ? RecurringTasks.NextOnOrAfter(rule, rule.Recurrence.StartDate)
                : RecurringTasks.NextOccurrence(rule, DateTime.Today);
        }

        private static bool TryOccurrenceDeadline(RecurringTaskRule rule, DateTime day, ref DateTime due)
        {
            if (rule.DeadlineOffsetDays > (DateTime.MaxValue.Date - day.Date).Days) return false;
            due = RecurringTasks.OccurrenceDeadline(rule, day);
            return true;
        }

        private static string UpcomingDates(RecurringTaskRule rule, DateTime first)
        {
            DateTime today = DateTime.Today;
            var dates = new List<string>(3);
            DateTime from = first;
            int previousYear = today.Year;
            for (int index = 0; index < 3; index++) {
                DateTime? result = RecurringTasks.NextOccurrence(rule, from);
                if (!result.HasValue) break;
                DateTime day = result.Value;
                dates.Add(day.ToString(day.Year == previousYear ? "M月d日" : "yyyy年M月d日", CultureInfo.InvariantCulture) +
                    "（周" + "日一二三四五六"[(int)day.DayOfWeek] + "）");
                previousYear = day.Year;
                if (day == DateTime.MaxValue.Date) break;
                from = day.AddDays(1);
            }
            return dates.Count == 0 ? "没有后续日期" : String.Join("  ›  ", dates);
        }

        private void AddStepButton(Panel panel, int delta)
        {
            var button = new Button { Content = delta > 0 ? "▴" : "▾", FontSize = 10, Padding = new Thickness(0),
                Width = 20, Height = 15, Background = Brushes.White, BorderBrush = Theme.Brush("#BDD0D8") };
            AutomationProperties.SetName(button, delta > 0 ? "增加重复间隔" : "减少重复间隔");
            button.Click += delegate { StepInterval(delta); }; panel.Children.Add(button);
        }

        private void StepInterval(int delta)
        {
            int number = ReadInterval();
            if (number == 0) number = 1;
            else if ((delta < 0 && number > 1) || (delta > 0 && number < Int32.MaxValue)) number += delta;
            intervalDays.Text = number.ToString(CultureInfo.InvariantCulture);
        }

        private int ReadInterval()
        {
            int number;
            return Int32.TryParse(intervalDays.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out number) && number > 0 ? number : 0;
        }

        private DateTime? ActiveStart()
        {
            return recurrenceFrequency == RecurrenceFrequency.SelectedDates ? firstSelectedDate : recurrenceStart.SelectedDate;
        }

        private void SetDisplayedDeadline(DateTime? value)
        {
            changingDeadline = true;
            try { date.SelectedDate = value; }
            finally { changingDeadline = false; }
        }

        private void MoveDeadlineAnchor(DateTime? start, bool keepOffset)
        {
            // Keep the last anchor while a finite selection is temporarily empty.
            if (!start.HasValue) return;
            if (useDeadline.IsChecked == true && date.SelectedDate.HasValue && useRecurrence.IsChecked == true) {
                DateTime due = date.SelectedDate.Value.Date;
                if (keepOffset && hasExplicitAnchor && deadlineAnchor.HasValue && start != deadlineAnchor) {
                    int offset = Math.Max(0, (due - deadlineAnchor.Value).Days);
                    SetDisplayedDeadline(start.Value.AddDays(Math.Min(offset, (DateTime.MaxValue.Date - start.Value).Days)));
                } else if (due < start.Value) SetDisplayedDeadline(start);
            }
            deadlineAnchor = start;
        }

        private void PreviewFileDrag(object sender, DragEventArgs args)
        {
            if (!FileLinkDrop.HasPaths(args.Data)) return;
            args.Effects = FileLinkDrop.Effect(args.Data, args.AllowedEffects);
            args.Handled = true;
            if (args.Effects != DragDropEffects.None) fileLinksEditor.ShowDropTarget();
            else fileLinksEditor.FinishDrag();
        }

        private void UpdateSelectedStart()
        {
            var dates = specificDates.SelectedDates;
            firstSelectedDate = dates.Count == 0 ? (DateTime?)null : dates[0];
            MoveDeadlineAnchor(firstSelectedDate, true);
            if (firstSelectedDate.HasValue) hasExplicitAnchor = true;
            UpdateRecurrenceFields();
        }

        private RecurrenceOptions ReadRecurrenceOptions()
        {
            if (useRecurrence.IsChecked != true) return null;
            int selectedDays = 0;
            for (int day = 0; day < weekDays.Length; day++) if (weekDays[day] != null && weekDays[day].IsChecked == true) selectedDays |= 1 << day;
            return new RecurrenceOptions { Frequency = recurrenceFrequency,
                Workdays = CurrentWorkdays(), WeekdaysOnly = IsWorkdayRule && workCalendar.SelectedIndex == 1,
                IntervalDays = recurrenceFrequency == RecurrenceFrequency.Daily && !IsWorkdayRule ? ReadInterval() : 1,
                SelectedDates = recurrenceFrequency == RecurrenceFrequency.SelectedDates ? specificDates.SelectedDates : new List<DateTime>(),
                WeekDays = selectedDays, DayOfMonth = IsWorkdayRule ? workNumber.SelectedIndex + 1 : monthDay.SelectedIndex == 31 ? 31 : monthDay.SelectedIndex + 1,
                UseLastDay = !IsWorkdayRule && monthDay.SelectedIndex == 31,
                StartDate = (recurrenceFrequency == RecurrenceFrequency.SelectedDates ? firstSelectedDate : recurrenceStart.SelectedDate) ?? DateTime.Today };
        }

        private static FrameworkElement RecurrenceField(string title, UIElement control)
        {
            var row = new Grid { Margin = new Thickness(0, 4, 0, 5) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(78) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var label = Theme.Text(title, 12, Theme.Muted); label.VerticalAlignment = VerticalAlignment.Center; row.Children.Add(label);
            Grid.SetColumn(control, 1); row.Children.Add(control); return row;
        }

        private static Style WeekDayStyle()
        {
            return (Style)System.Windows.Markup.XamlReader.Parse(@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='CheckBox'>
<Setter Property='Foreground' Value='#173D4F'/><Setter Property='Background' Value='White'/><Setter Property='BorderBrush' Value='#BDD0D8'/><Setter Property='HorizontalContentAlignment' Value='Center'/>
<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'><Border x:Name='surface' CornerRadius='4' Padding='2,6' BorderThickness='1' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'><ContentPresenter HorizontalAlignment='Center'/></Border><ControlTemplate.Triggers><Trigger Property='IsChecked' Value='True'><Setter Property='Background' Value='#187C87'/><Setter Property='BorderBrush' Value='#187C87'/><Setter Property='Foreground' Value='White'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='surface' Property='BorderBrush' Value='#173D4F'/><Setter TargetName='surface' Property='BorderThickness' Value='2'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>");
        }

        private void Save()
        {
            string text = taskText.Text.Trim();
            if (text.Length == 0) { error.Text = "请填写待办事项。"; taskText.Focus(); return; }
            if (notes.Text.Length > TodoRules.MaxNotesLength)
            { error.Text = "备注最多可填写" + TodoRules.MaxNotesLength.ToString(CultureInfo.InvariantCulture) + "个字符，请精简后保存。"; notesSection.IsExpanded = true; notes.Focus(); notes.BringIntoView(); return; }
            bool hasDeadline = useDeadline.IsChecked == true;
            bool hasTime = hasDeadline && useTime.IsChecked == true;
            DateTime due = DateTime.MinValue;
            if (hasDeadline)
            {
                DateTime selected;
                if (!date.TryGetDate(out selected))
                { error.Text = "请选择有效的截止日期。"; date.Focus(); return; }
                due = selected.Date;
                if (hasTime)
                {
                    int selectedHour, selectedMinute;
                    if (!TryTimePart(hour, 23, out selectedHour))
                    { error.Text = "请选择或填写有效时刻：小时为00–23。"; hour.Focus(); return; }
                    if (!TryTimePart(minute, 59, out selectedMinute))
                    { error.Text = "请选择或填写有效时刻：分钟为00–59。"; minute.Focus(); return; }
                    hour.Text = selectedHour.ToString("00", CultureInfo.InvariantCulture);
                    minute.Text = selectedMinute.ToString("00", CultureInfo.InvariantCulture);
                    due = due.AddHours(selectedHour).AddMinutes(selectedMinute);
                }
            }
            // Keep the original precision and time kind when the visible deadline
            // fields were not changed, including legacy deadlines with seconds.
            if (hasDeadline) due = PreserveOriginalDeadline(due, hasTime);
            TaskPriority priority = highPriority.IsChecked == true ? TaskPriority.High : lowPriority.IsChecked == true ? TaskPriority.Low : TaskPriority.Normal;
            RecurrenceOptions recurrence = ReadRecurrenceOptions();
            if (recurrence != null) {
                if (recurrence.Frequency == RecurrenceFrequency.SelectedDates) {
                    if (recurrence.SelectedDates.Count == 0) {
                        error.Text = "请至少选择一个重复日期。"; specificDates.BringIntoView(); return;
                    }
                } else {
                    DateTime start;
                    if (!recurrenceStart.TryGetDate(out start))
                    { error.Text = "请选择有效的重复开始日期。"; recurrenceStart.Focus(); return; }
                    recurrence.StartDate = start.Date;
                }
                if (recurrence.IntervalDays < 1)
                { error.Text = "请输入有效的正整数天数。"; intervalDays.Focus(); return; }
                if (recurrence.Frequency == RecurrenceFrequency.Weekly && recurrence.WeekDays == 0)
                { error.Text = "请至少选择一个重复星期。"; weekDays[1].Focus(); return; }
                if (hasDeadline && RecurringTasks.LocalDate(due) < recurrence.StartDate)
                { error.Text = "截止日期不能早于重复开始日期；也可取消设置截止日期。"; date.Focus(); return; }
            }
            DateTime? planned; int? progress;
            if (!TryPlan(recurrence, hasDeadline, due, hasTime, out planned, out progress)) return;
            bool reminderEnabled = hasTime && useReminder.IsChecked == true;
            int reminderLead = 0;
            if (reminderEnabled && !TryReminderLead(out reminderLead)) {
                error.Text = "提醒提前时长无效：天数为0–3650，小时为00–23，分钟为00–59。"; reminderDays.Focus(); return;
            }
            if (reminderEnabled && !ReminderRules.GetReminderTime(new TodoItem { HasDeadline = true, HasTime = true, DueDate = due,
                ReminderEnabled = true, ReminderMinutesBefore = reminderLead }).HasValue) {
                error.Text = "提前时长超出可用日期范围，请减少。"; reminderDays.Focus(); return;
            }
            var draft = new TaskDraft { Text = text, HasDeadline = hasDeadline, DueDate = due, HasTime = hasTime, Notes = notes.Text, Priority = priority, Recurrence = recurrence,
                PlannedStart = planned, HasStartTime = planned.HasValue && useStartTime.IsChecked == true, Progress = progress,
                FileLinks = fileLinksEditor.FileLinks, IsImportant = important.IsChecked == true, ReminderEnabled = reminderEnabled, ReminderMinutesBefore = reminderEnabled ? reminderLead : 0 };
            // Keep the editable fields open until persistence succeeds, so a
            // transient disk failure cannot discard a long note or other input.
            if (saveDraft != null && !saveDraft(draft))
            {
                string detail = SaveErrorProvider == null ? null : SaveErrorProvider();
                error.Text = !String.IsNullOrWhiteSpace(detail) ? detail : editingRule ?
                    "后续规则未保存，输入仍保留。若有遗漏周期，请先在规则管理中处理后重试。" : "保存失败，输入仍保留，请重试。";
                recoverRecurrence.Visibility = RecoverRecurrenceHistory == null ? Visibility.Collapsed : Visibility.Visible;
                return;
            }
            Result = draft;
            DialogResult = true;
        }
    }
}
