using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;

namespace CornerTodo
{
    internal sealed class RecurrenceDatesPicker : StackPanel
    {
        private readonly ObservableCollection<DateTime> selected;
        private readonly UniformGrid days = new UniformGrid { Columns = 7 };
        private readonly TextBlock monthTitle = Theme.Text("", 14, Theme.Ink);
        private readonly TextBlock count = Theme.Text("", 12, Theme.Ink);
        private readonly Grid calendar = new Grid();
        private readonly Grid columns = new Grid();
        private readonly StackPanel selection = new StackPanel();
        private readonly ListBox chips;
        private readonly Button previous, next;
        private readonly Style dayStyle;
        private DateTime month;
        private bool initialized;
        internal event Action SelectionChanged;
        internal List<DateTime> SelectedDates { get { return selected.ToList(); } }

        internal RecurrenceDatesPicker(IEnumerable<DateTime> dates, DateTime initialMonth, Style dayStyle)
        {
            this.dayStyle = dayStyle;
            selected = new ObservableCollection<DateTime>((dates ?? Enumerable.Empty<DateTime>())
                .Select(RecurringTasks.LocalDate).Distinct().OrderBy(day => day));
            month = new DateTime(initialMonth.Year, initialMonth.Month, 1);
            Margin = new Thickness(0, 5, 0, 4);
            columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
            columns.ColumnDefinitions.Add(new ColumnDefinition());
            columns.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            columns.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Children.Add(columns);
            var body = new StackPanel();
            calendar.Children.Add(body); columns.Children.Add(calendar);
            var navigation = new DockPanel { Margin = new Thickness(0, 0, 0, 3) };
            var buttonStyle = Theme.FlatButton();
            previous = new Button { Content = MenuDesign.Icon("left", Theme.Accent, 16), Width = 28, Height = 26, Style = buttonStyle, Padding = new Thickness(2) };
            next = new Button { Content = MenuDesign.Icon("right", Theme.Accent, 16), Width = 28, Height = 26, Style = buttonStyle, Padding = new Thickness(2) };
            AutomationProperties.SetName(previous, "指定日期上个月"); AutomationProperties.SetName(next, "指定日期下个月");
            previous.Click += delegate { MoveMonth(-1); }; next.Click += delegate { MoveMonth(1); };
            DockPanel.SetDock(previous, Dock.Left); DockPanel.SetDock(next, Dock.Right);
            monthTitle.VerticalAlignment = VerticalAlignment.Center; monthTitle.TextAlignment = TextAlignment.Center;
            monthTitle.FontWeight = FontWeights.SemiBold; AutomationProperties.SetName(monthTitle, "指定日期月份");
            navigation.Children.Add(previous); navigation.Children.Add(next); navigation.Children.Add(monthTitle);
            body.Children.Add(navigation);
            var weekdays = new UniformGrid { Columns = 7 };
            foreach (char name in "日一二三四五六") {
                var label = Theme.Text(name.ToString(), 11, Theme.Muted);
                label.TextAlignment = TextAlignment.Center; weekdays.Children.Add(label);
            }
            body.Children.Add(weekdays); body.Children.Add(days);
            Grid.SetColumn(selection, 1); columns.Children.Add(selection);
            selection.Margin = new Thickness(9, 0, 0, 0);
            count.FontWeight = FontWeights.SemiBold; count.Margin = new Thickness(2, 5, 0, 4);
            AutomationProperties.SetName(count, "已选日期数量"); selection.Children.Add(count);
            var remove = new FrameworkElementFactory(typeof(Button));
            remove.SetValue(Button.StyleProperty, buttonStyle);
            remove.SetValue(Button.BackgroundProperty, Theme.Brush("#E3F0F1"));
            remove.SetValue(Button.PaddingProperty, new Thickness(5, 3, 5, 3));
            remove.SetValue(Button.FontSizeProperty, 11.0);
            remove.SetBinding(Button.ContentProperty, new Binding());
            remove.SetValue(ContentControl.ContentStringFormatProperty, "{0:yyyy/M/d}  ×");
            remove.SetBinding(AutomationProperties.NameProperty, new Binding { StringFormat = "移除日期 {0:yyyy-MM-dd}" });
            chips = new ListBox { ItemsSource = selected, BorderThickness = new Thickness(0), Background = Brushes.Transparent,
                MaxHeight = 170, ItemTemplate = new DataTemplate { VisualTree = remove }, Language = System.Windows.Markup.XmlLanguage.GetLanguage("zh-CN") };
            ScrollViewer.SetHorizontalScrollBarVisibility(chips, ScrollBarVisibility.Disabled);
            if (!SystemParameters.HighContrast) {
                var scroller = new FrameworkElementFactory(typeof(ScrollViewer));
                scroller.SetValue(StyleProperty, Theme.PanelScrollViewer());
                scroller.SetValue(ScrollViewer.CanContentScrollProperty, true);
                scroller.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Auto);
                scroller.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled);
                scroller.SetValue(ScrollViewer.ForegroundProperty, Theme.Muted);
                scroller.SetValue(FocusableProperty, false);
                scroller.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter)));
                chips.Template = new ControlTemplate(typeof(ListBox)) { VisualTree = scroller };
            }
            chips.AddHandler(Button.ClickEvent, new RoutedEventHandler(delegate(object sender, RoutedEventArgs args) {
                var button = args.OriginalSource as Button;
                if (button == null || !(button.DataContext is DateTime)) return;
                DateTime day = (DateTime)button.DataContext;
                if (selected.Remove(day)) {
                    var cell = days.Children.OfType<CheckBox>().FirstOrDefault(box => (DateTime)box.Tag == day);
                    if (cell != null) cell.IsChecked = false;
                    NotifySelection();
                }
            }));
            selection.Children.Add(chips);
            SizeChanged += delegate {
                bool narrow = ActualWidth > 0 && ActualWidth < 346;
                Grid.SetColumnSpan(calendar, narrow ? 2 : 1);
                Grid.SetRow(selection, narrow ? 1 : 0); Grid.SetColumn(selection, narrow ? 0 : 1);
                Grid.SetColumnSpan(selection, narrow ? 2 : 1);
                selection.Margin = narrow ? new Thickness(0, 4, 0, 0) : new Thickness(9, 0, 0, 0);
                chips.MaxHeight = narrow ? 104 : 170;
            };
            count.ToolTip = "再次点击日期可取消选择，每个日期生成一期。";
        }

        internal void EnsureCalendar(DateTime initialStart)
        {
            if (initialized) return;
            initialized = true;
            if (selected.Count == 0) month = new DateTime(initialStart.Year, initialStart.Month, 1);
            DrawMonth(); UpdateCount();
        }

        private void MoveMonth(int offset)
        {
            month = month.AddMonths(offset);
            DrawMonth();
        }

        private void DrawMonth()
        {
            monthTitle.Text = month.ToString("yyyy年M月", CultureInfo.InvariantCulture);
            previous.IsEnabled = month > DateTime.MinValue;
            next.IsEnabled = month.Year != 9999 || month.Month != 12;
            days.Children.Clear();
            foreach (DateTime? candidate in DeadlineCalendarData.GetMonthDays(month)) {
                if (!candidate.HasValue || candidate.Value == DateTime.MinValue) { days.Children.Add(new Border()); continue; }
                DateTime day = candidate.Value;
                var cell = new CheckBox { Content = day.Day, Tag = day, Style = dayStyle, FontSize = 12,
                    Margin = new Thickness(1), Opacity = day.Month == month.Month ? 1 : 0.62, IsChecked = selected.Contains(day) };
                AutomationProperties.SetName(cell, "选择日期 " + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                cell.Checked += delegate {
                    int index = 0;
                    while (index < selected.Count && selected[index] < day) index++;
                    selected.Insert(index, day);
                    NotifySelection();
                };
                cell.Unchecked += delegate { if (selected.Remove(day)) NotifySelection(); };
                days.Children.Add(cell);
            }
        }

        private void UpdateCount() { count.Text = "已选 " + selected.Count + " 天"; }
        private void NotifySelection()
        {
            UpdateCount();
            if (SelectionChanged != null) SelectionChanged();
        }
    }
}
