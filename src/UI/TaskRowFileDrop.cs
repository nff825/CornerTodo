using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace CornerTodo
{
    /// <summary>Accepts Explorer drops only on the current main panel's task rows.</summary>
    internal sealed class TaskRowFileDrop
    {
        private readonly TodoPanelView panel;
        private readonly Func<bool> available;
        private readonly Func<string, List<string>, bool> save;
        private readonly Action<string> report;
        private Grid highlighted;
        private Border overlay;
        private DispatcherOperation pendingLeave;

        internal bool IsActive { get { return highlighted != null; } }

        internal TaskRowFileDrop(Window window, TodoPanelView panel, Func<bool> available,
            Func<string, List<string>, bool> save, Action<string> report)
        {
            this.panel = panel;
            this.available = available;
            this.save = save;
            this.report = report;
            window.AllowDrop = true;
            DragEventHandler hover = delegate(object sender, DragEventArgs e) {
                e.Effects = Hover(e.OriginalSource as DependencyObject, e.Data, e.AllowedEffects);
                e.Handled = true;
            };
            window.PreviewDragEnter += hover;
            window.PreviewDragOver += hover;
            window.PreviewDragLeave += delegate(object sender, DragEventArgs e) {
                Leave();
                e.Handled = true;
            };
            window.PreviewDrop += delegate(object sender, DragEventArgs e) {
                e.Effects = Drop(e.OriginalSource as DependencyObject, e.Data, e.AllowedEffects);
                e.Handled = true;
            };
        }

        private Grid FindRow(DependencyObject source)
        {
            if (!available() || panel.Surface.Child != panel.Root || panel.Scroll.Visibility != Visibility.Visible) return null;
            while (source != null && source != panel.List) {
                Grid row = source as Grid;
                if (row != null && row.Parent == panel.List && row.Tag is string) return row;
                source = source is Visual ? VisualTreeHelper.GetParent(source) : LogicalTreeHelper.GetParent(source);
            }
            return null;
        }

        internal DragDropEffects Hover(DependencyObject source, IDataObject data, DragDropEffects allowed)
        {
            if (pendingLeave != null) { pendingLeave.Abort(); pendingLeave = null; }
            Grid row = FindRow(source);
            DragDropEffects effect = row == null ? DragDropEffects.None : FileLinkDrop.Effect(data, allowed);
            Highlight(effect == DragDropEffects.None ? null : row);
            return effect;
        }

        internal void Leave()
        {
            // OLE sends leave/enter pairs when the pointer crosses nested WPF controls.
            // Keep the outline if the next enter belongs to the same task.
            if (highlighted == null || pendingLeave != null) return;
            pendingLeave = panel.List.Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(delegate {
                pendingLeave = null;
                Highlight(null);
            }));
        }

        internal void Clear()
        {
            if (pendingLeave != null) { pendingLeave.Abort(); pendingLeave = null; }
            Highlight(null);
        }

        internal DragDropEffects Drop(DependencyObject source, IDataObject data, DragDropEffects allowed)
        {
            Grid row = FindRow(source);
            Clear();
            if (row == null) return DragDropEffects.None;
            DragDropEffects effect = FileLinkDrop.Effect(data, allowed);
            if (effect == DragDropEffects.None) return effect;
            try {
                return save((string)row.Tag, FileLinkDrop.ReadPaths(data)) ? effect : DragDropEffects.None;
            }
            catch (Exception error) {
                report("文件关联未保存。" + error.Message);
                return DragDropEffects.None;
            }
        }

        private void Highlight(Grid row)
        {
            if (highlighted == row) return;
            if (highlighted != null) highlighted.Children.Remove(overlay);
            highlighted = row;
            overlay = null;
            if (row == null) return;
            var palette = panel.Palette;
            var hint = Theme.Text("松开以关联到此任务", 11 * palette.TextScale, palette.Ink);
            hint.TextWrapping = TextWrapping.NoWrap;
            hint.TextTrimming = TextTrimming.CharacterEllipsis;
            var label = new Border { Background = palette.CapsuleBackground, Child = hint,
                CornerRadius = new CornerRadius(4), Padding = new Thickness(5, 1, 5, 1), Margin = new Thickness(3),
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom };
            overlay = new Border { BorderThickness = new Thickness(1), BorderBrush = palette.Accent,
                Background = palette.HolidayTint, CornerRadius = new CornerRadius(5), Child = label, IsHitTestVisible = false };
            AutomationProperties.SetAutomationId(overlay, "FileDropTarget");
            Grid.SetColumnSpan(overlay, row.ColumnDefinitions.Count);
            row.Children.Add(overlay);
        }
    }
}
