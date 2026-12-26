using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace CornerTodo
{
    /// <summary>One app-owned card; it never attaches to the desktop or activates on automatic show.</summary>
    internal sealed class ReminderWindow : Window
    {
        private readonly StackPanel rows;
        private readonly TextBlock count;
        private readonly TextBlock error;
        private TodoItem failedReminder;
        private readonly ScrollViewer scroll;
        private readonly Func<DateTime> now;
        private readonly Style secondaryStyle;
        private readonly List<TodoItem> renderedItems = new List<TodoItem>();
        private readonly List<Border> badges = new List<Border>();
        private static readonly Brush LateBackground = Theme.Brush("#FBE9E5");
        private static readonly Brush UpcomingBackground = Theme.Brush("#E0F2F0");
        private static readonly Brush UpcomingInk = Theme.Brush("#116F73");
        private Action<TodoItem> view, complete;
        internal event Action DismissRequested;
        internal ScrollViewer ReminderScroll { get { return scroll; } }
        internal StackPanel ReminderRows { get { return rows; } }
        internal TextBlock ErrorText { get { return error; } }

        internal ReminderWindow(Func<DateTime> now)
        {
            if (now == null) throw new ArgumentNullException("now");
            this.now = now;
            secondaryStyle = new PanelPalette(AppearanceSettings.CreateLight()).ButtonStyle;
            Title = "CornerTodo · 事项提醒"; Width = 400; SizeToContent = SizeToContent.Height;
            MinWidth = 260; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false; ShowActivated = false; Topmost = true;
            AllowsTransparency = true; Background = Brushes.Transparent;
            FontFamily = new FontFamily("Microsoft YaHei UI"); Foreground = Theme.Ink;
            UseLayoutRounding = true; SnapsToDevicePixels = true;
            var surface = new Border { CornerRadius = new CornerRadius(10), Background = Theme.Brush("#F4F9FB"),
                BorderBrush = Theme.Brush("#9CB7C4"), BorderThickness = new Thickness(1), Padding = new Thickness(16, 12, 16, 14) };
            var root = new StackPanel(); surface.Child = root; Content = surface;
            var header = new Grid(); header.ColumnDefinitions.Add(new ColumnDefinition());
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var heading = Theme.Text("事项提醒", 17, Theme.Ink);
            heading.FontWeight = FontWeights.SemiBold;
            count = Theme.Text("", 13, Theme.Muted); count.Margin = new Thickness(10, 0, 0, 0);
            count.VerticalAlignment = VerticalAlignment.Center;
            var labels = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            labels.Children.Add(heading); labels.Children.Add(count); header.Children.Add(labels);
            var cross = new System.Windows.Shapes.Path { Data = Geometry.Parse("M3,3 L13,13 M3,13 L13,3"), Width = 16, Height = 16,
                Stroke = Theme.Muted, StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            var close = new Button { Content = cross, Width = 28, Height = 28, Padding = new Thickness(0),
                Style = Theme.FlatButton(), ToolTip = "关闭本次提示，不改变事项状态", Tag = "reminder-dismiss" };
            AutomationProperties.SetName(close, "关闭提醒，不改变事项状态");
            close.Click += delegate { Action handler = DismissRequested; if (handler != null) handler(); };
            Grid.SetColumn(close, 1); header.Children.Add(close); root.Children.Add(header);
            rows = new StackPanel();
            scroll = new ScrollViewer { Content = rows, MaxHeight = 390, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Style = Theme.PanelScrollViewer(), Foreground = Theme.Muted };
            AutomationProperties.SetName(scroll, "提醒事项列表"); root.Children.Add(scroll);
            error = Theme.Text("", 12, Theme.Warning); error.Visibility = Visibility.Collapsed; error.Margin = new Thickness(0, 8, 0, 0);
            root.Children.Add(error);
        }

        internal void UpdateItems(IList<TodoItem> items, Action<TodoItem> view, Action<TodoItem> complete)
        {
            if (items == null) throw new ArgumentNullException("items");
            this.view = view; this.complete = complete;
            // Keep active click targets and scroll position stable on timer-only refreshes.
            bool unchanged = items.Count == renderedItems.Count;
            for (int index = 0; unchanged && index < items.Count; index++) {
                TodoItem next = items[index], previous = renderedItems[index];
                unchanged = next.Id == previous.Id && next.ReminderPlanId == previous.ReminderPlanId
                    && next.Text == previous.Text && next.DueDate == previous.DueDate;
            }
            DateTime stamp = now();
            if (unchanged) {
                for (int index = 0; index < items.Count; index++) UpdateBadge(badges[index], items[index], stamp);
                return;
            }
            // A failed completion belongs to its reminder plan, not the entire batch.
            if (failedReminder != null && !items.Any(item => item.Id == failedReminder.Id && item.ReminderPlanId == failedReminder.ReminderPlanId)) {
                failedReminder = null;
                error.Text = "";
                error.Visibility = Visibility.Collapsed;
            }
            double offset = scroll.VerticalOffset;
            renderedItems.Clear(); badges.Clear();
            rows.Children.Clear();
            count.Text = items.Count + " 项";
            foreach (TodoItem source in items) {
                TodoItem item = TodoStateCopy.Copy(source);
                renderedItems.Add(item);
                rows.Children.Add(BuildRow(item, stamp));
            }
            scroll.ScrollToVerticalOffset(offset);
        }

        private StackPanel BuildRow(TodoItem item, DateTime stamp)
        {
            var row = new StackPanel { Tag = item.Id };
            row.Children.Add(new Border { Height = 1, Background = Theme.Brush("#D4E2E8"), Margin = new Thickness(0, 10, 0, 10) });
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            for (int i = 0; i < 4; ++i) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            row.Children.Add(grid);
            var title = Theme.Text(item.Text, 16, Theme.Ink);
            title.FontWeight = FontWeights.SemiBold; title.VerticalAlignment = VerticalAlignment.Center;
            title.Margin = new Thickness(0, 0, 8, 0); grid.Children.Add(title);
            var badge = new Border { Child = Theme.Text("", 12, Theme.Muted), Padding = new Thickness(8, 4, 8, 4),
                CornerRadius = new CornerRadius(5), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
            UpdateBadge(badge, item, stamp); badges.Add(badge); grid.Children.Add(badge);

            DateTime due = item.DueDate.Kind == DateTimeKind.Utc ? item.DueDate.ToLocalTime() : item.DueDate;
            var deadline = Theme.Text(due.ToString("M月d日 HH:mm", CultureInfo.InvariantCulture) + " 截止", 12.5, Theme.Muted);
            deadline.Margin = new Thickness(0, 7, 0, 0); deadline.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetRow(deadline, 2); grid.Children.Add(deadline);
            var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 7, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Right };
            var open = new Button { Content = "查看事项", Style = Theme.FlatButton(), FontSize = 13,
                Padding = new Thickness(10, 5, 10, 5), Tag = "reminder-view" };
            open.Click += delegate { if (this.view != null) this.view(item); };
            var finish = new Button { Content = "标记完成", Style = secondaryStyle, FontSize = 13, Background = Brushes.White,
                BorderBrush = Theme.Brush("#BED2D9"), BorderThickness = new Thickness(1), Padding = new Thickness(10, 5, 10, 5), Tag = "reminder-complete" };
            finish.Click += delegate { if (this.complete != null) this.complete(item); };
            actions.Children.Add(open); actions.Children.Add(finish); grid.Children.Add(actions);
            ArrangeRow(title, badge, deadline, actions, Width < 355);
            grid.SizeChanged += delegate { ArrangeRow(title, badge, deadline, actions, grid.ActualWidth < 300); };
            return row;
        }

        private static void ArrangeRow(TextBlock title, Border badge, TextBlock deadline, StackPanel actions, bool narrow)
        {
            int span = narrow ? 2 : 1;
            Grid.SetColumnSpan(title, span); Grid.SetColumnSpan(deadline, span);
            Grid.SetRow(badge, narrow ? 1 : 0); Grid.SetColumn(badge, narrow ? 0 : 1); Grid.SetColumnSpan(badge, span);
            Grid.SetRow(actions, narrow ? 3 : 2); Grid.SetColumn(actions, narrow ? 0 : 1); Grid.SetColumnSpan(actions, span);
            badge.HorizontalAlignment = narrow ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            badge.Margin = new Thickness(0, narrow ? 5 : 0, 0, 0);
        }

        private static void UpdateBadge(Border badge, TodoItem item, DateTime stamp)
        {
            bool late = ReminderRules.ToUtc(item.DueDate) <= ReminderRules.ToUtc(stamp);
            var label = (TextBlock)badge.Child;
            label.Text = Remaining(item, stamp);
            label.FontWeight = FontWeights.SemiBold;
            label.Foreground = late ? Theme.Warning : UpcomingInk;
            badge.Background = late ? LateBackground : UpcomingBackground;
        }

        internal void ShowFailure(TodoItem notification, string text)
        {
            failedReminder = notification;
            error.Text = text;
            error.Visibility = Visibility.Visible;
        }
        internal void FitTo(Rect area)
        {
            double availableWidth = Math.Max(1, area.Width - 24), availableHeight = Math.Max(1, area.Height - 24);
            MinWidth = Math.Min(260, availableWidth); MaxWidth = availableWidth; Width = Math.Min(400, availableWidth);
            MaxHeight = availableHeight; scroll.MaxHeight = Math.Max(40, Math.Min(390, availableHeight - 110));
            Left = Math.Max(area.Left + 12, area.Right - Width - 16);
            UpdateLayout();
            double height = ActualHeight > 0 ? ActualHeight : DesiredSize.Height;
            if (height <= 0) height = Math.Min(240, availableHeight);
            Top = Math.Max(area.Top + 12, area.Bottom - Math.Min(height, availableHeight) - 16);
        }

        internal static string Remaining(TodoItem item, DateTime stamp)
        {
            TimeSpan remaining = ReminderRules.ToUtc(item.DueDate) - ReminderRules.ToUtc(stamp);
            if (remaining <= TimeSpan.Zero) return TodoRules.OverdueLabel(-remaining);
            return (remaining.TotalMinutes < 1 ? "距截止" : "距截止还有") + TodoRules.RemainingLabel(remaining);
        }
    }

    internal sealed class ReminderWindowPresenter : IReminderPresenter
    {
        private readonly Func<Rect> workArea;
        private readonly Func<DateTime> now;
        private ReminderWindow window;
        private Action dismissed;
        private bool clearing, disposed;
        internal ReminderWindowPresenter(Func<Rect> workArea, Func<DateTime> now) { this.workArea = workArea; this.now = now; }
        public void Present(IList<TodoItem> items, Action<TodoItem> view, Action<TodoItem> complete, Action dismissed)
        {
            if (disposed) return;
            this.dismissed = dismissed;
            if (window == null) {
                window = new ReminderWindow(now);
                window.DismissRequested += UserDismissed;
                window.Closed += WindowClosed;
            }
            window.UpdateItems(items, view, complete); window.FitTo(workArea());
            if (!window.IsVisible) window.Show();
            window.FitTo(workArea());
        }
        private void UserDismissed() { Action handler = dismissed; Clear(); if (handler != null) handler(); }
        private void WindowClosed(object sender, EventArgs e)
        {
            if (!Object.ReferenceEquals(window, sender)) return;
            window = null;
            if (!clearing) { Action handler = dismissed; if (handler != null) handler(); }
        }
        public void Hide() { if (window != null && window.IsVisible) window.Hide(); }
        public void Clear()
        {
            ReminderWindow existing = window;
            if (existing == null) return;
            window = null; clearing = true;
            try { existing.DismissRequested -= UserDismissed; existing.Closed -= WindowClosed; existing.Close(); }
            finally { clearing = false; }
        }
        public void ShowError(TodoItem notification, string text) { if (window != null) window.ShowFailure(notification, text); }
        public void Dispose() { if (disposed) return; disposed = true; Clear(); dismissed = null; }
    }
}
