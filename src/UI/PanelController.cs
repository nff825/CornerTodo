using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace CornerTodo
{
    internal interface IPanelHost
    {
        Rect GetBounds();
        void SetBounds(Rect bounds);
        Rect WorkArea();
    }

    /// <summary>Only adapts the existing desktop implementation to one window.</summary>
    internal sealed class DesktopPanelHost : IPanelHost
    {
        private readonly Window window;
        public DesktopPanelHost(Window window)
        {
            if (window == null) throw new ArgumentNullException("window");
            this.window = window;
        }
        public Rect GetBounds() { return DesktopHost.GetBounds(window); }
        public void SetBounds(Rect bounds) { DesktopHost.SetBounds(window, bounds); }
        public Rect WorkArea() { return DesktopHost.WorkArea(window); }
    }

    /// <summary>
    /// Owns panel geometry and pointer/animation state. It never writes task data,
    /// changes desktop z-order, or chooses urgency; those remain caller concerns.
    /// </summary>
    internal sealed class PanelController : IDisposable
    {
        private readonly Window window;
        private readonly UIElement surface;
        private readonly Thumb grip;
        private readonly Thumb leftGrip;
        private bool fromLeft;
        private readonly IPanelHost host;
        private readonly Func<bool> externallyBlocked;
        private readonly Func<bool> hostLost;
        private readonly Action scheduleSave;
        private readonly Action resumeAttention;
        private readonly Func<DateTime> utcNow;
        private readonly DispatcherTimer animationTimer;
        private readonly DispatcherTimer edgeTimer;
        private const double EdgeThreshold = 32;
        private static readonly TimeSpan EdgeHideDelay = TimeSpan.FromMilliseconds(800);
        private bool disposed;
        private bool initialized;
        private bool movePending;
        private bool moving;
        private bool resizing;
        private bool collapsed;
        internal bool ShowOverview { get; set; }
        private double baseWidth;
        private double baseHeight;
        private double anchorRight;
        private double anchorTop;
        private Point dragStart;
        private Rect dragBounds;
        private Rect animationStart;
        private Rect animationTarget;
        private DateTime animationStarted;
        private bool edgeAutoHide;
        private bool edgeDocked;
        private bool edgeHidden;
        private bool edgeHideArmed;
        private bool revealWaitsForEntry;
        private bool pointerInside;
        private DateTime? edgeHideDue;
        private double latestProgress;
        private Size? temporarySize;

        public PanelController(Window window, UIElement surface, Thumb grip, IPanelHost host,
            Func<bool> externallyBlocked, Func<bool> hostLost, Action scheduleSave, Action resumeAttention)
            : this(window, surface, grip, host, externallyBlocked, hostLost, scheduleSave, resumeAttention,
                delegate { return DateTime.UtcNow; }) { }

        internal PanelController(Window window, UIElement surface, Thumb grip, IPanelHost host,
            Func<bool> externallyBlocked, Func<bool> hostLost, Action scheduleSave, Action resumeAttention,
            Func<DateTime> utcNow, Thumb leftGrip = null)
        {
            if (window == null) throw new ArgumentNullException("window");
            if (surface == null) throw new ArgumentNullException("surface");
            if (grip == null) throw new ArgumentNullException("grip");
            if (host == null) throw new ArgumentNullException("host");
            if (externallyBlocked == null) throw new ArgumentNullException("externallyBlocked");
            if (hostLost == null) throw new ArgumentNullException("hostLost");
            if (scheduleSave == null) throw new ArgumentNullException("scheduleSave");
            if (resumeAttention == null) throw new ArgumentNullException("resumeAttention");
            if (utcNow == null) throw new ArgumentNullException("utcNow");
            this.window = window; this.surface = surface; this.grip = grip; this.host = host;
            this.externallyBlocked = externallyBlocked; this.hostLost = hostLost;
            this.scheduleSave = scheduleSave; this.resumeAttention = resumeAttention; this.utcNow = utcNow;
            animationTimer = new DispatcherTimer(DispatcherPriority.Background, window.Dispatcher);
            animationTimer.Interval = TimeSpan.FromMilliseconds(40);
            animationTimer.Tick += AnimationTick;
            edgeTimer = new DispatcherTimer(DispatcherPriority.Background, window.Dispatcher);
            edgeTimer.Interval = TimeSpan.FromMilliseconds(100);
            edgeTimer.Tick += EdgeTick;
            surface.PreviewMouseLeftButtonDown += SurfaceDown;
            surface.PreviewMouseMove += SurfaceMove;
            surface.PreviewMouseLeftButtonUp += SurfaceUp;
            surface.LostMouseCapture += LostCapture;
            grip.DragStarted += GripStarted;
            grip.DragDelta += GripDelta;
            grip.DragCompleted += GripCompleted;
            this.leftGrip = leftGrip;
            if (leftGrip != null) {
                leftGrip.DragStarted += GripStarted;
                leftGrip.DragDelta += GripDelta;
                leftGrip.DragCompleted += GripCompleted;
            }
            window.MouseEnter += WindowEntered;
            window.MouseLeave += WindowLeft;
            window.MouseMove += WindowPointerMoved;
        }

        public bool IsReady { get { return initialized && !disposed; } }
        public bool IsAnimating { get { return !disposed && animationTimer.IsEnabled; } }
        public event Action<bool> EdgeHiddenChanged;
        public bool IsEdgeHidden { get { return !disposed && edgeHidden; } }
        internal bool IsEdgeDocked { get { return !disposed && edgeAutoHide && edgeDocked; } }
        internal bool IsEdgeHidePending { get { return !disposed && edgeHideDue.HasValue; } }
        internal bool IsEdgeTimerRunning { get { return !disposed && edgeTimer.IsEnabled; } }
        public bool IsInteractionBlocked
        {
            get { return !disposed && (window.IsMouseOver || pointerInside || movePending || moving || resizing || externallyBlocked()); }
        }
        // Hover pauses window growth, but an idle pointer must not stop the calendar.
        internal bool IsInputActive
        {
            get { return !disposed && (movePending || moving || resizing || externallyBlocked() ||
                window.IsMouseCaptureWithin || ((window.IsMouseOver || pointerInside) &&
                (Mouse.LeftButton == MouseButtonState.Pressed || Mouse.RightButton == MouseButtonState.Pressed))); }
        }
        public Rect BaselineBounds
        {
            get
            {
                if (!initialized) return Rect.Empty;
                Rect baseline = new Rect(anchorRight - baseWidth, anchorTop, baseWidth, baseHeight);
                // A temporarily smaller panel can be moved closer to the left/bottom edge.
                // Save a position where the original size can still be restored.
                return temporarySize.HasValue && CanUseHost ? Clamp(baseline, host.WorkArea()) : baseline;
            }
        }

        public void Initialize(WidgetSettings settings)
        {
            if (disposed || hostLost()) return;
            if (settings == null) throw new ArgumentNullException("settings");
            StopAnimation();
            StopEdgeWatch(); edgeHideArmed = false; revealWaitsForEntry = false;
            Rect area = host.WorkArea();
            baseWidth = settings.Width; baseHeight = settings.Height;
            anchorRight = settings.Left.HasValue ? settings.Left.Value + baseWidth : area.Right - 24;
            anchorTop = settings.Top ?? (area.Top + 18);
            PanelBounds baseline = GrowthLayout.Target(ToPanel(area), anchorRight, anchorTop, baseWidth, baseHeight, 0, false);
            baseWidth = baseline.Width; baseHeight = baseline.Height;
            collapsed = settings.Collapsed;
            anchorRight = baseline.Right;
            // A saved folded position may be lower than an open panel can fit.
            // Restore it until the user expands, retaining the full height.
            anchorTop = collapsed ? GrowthLayout.Target(ToPanel(area), anchorRight, anchorTop,
                baseWidth, baseHeight, 0, true).Top : baseline.Top;
            ShowOverview = settings.QuadrantOverview;
            latestProgress = 0;
            temporarySize = null;
            edgeAutoHide = settings.EdgeAutoHide;
            edgeDocked = edgeAutoHide && NearRightEdge(area);
            if (edgeDocked) anchorRight = area.Right - 8;
            initialized = true;
            ChangeEdgeHidden(false);
            StartEdgeWatch();
        }

        internal void ClearTemporarySize()
        {
            if (!temporarySize.HasValue) return;
            Rect baseline = BaselineBounds;
            anchorRight = baseline.Right; anchorTop = baseline.Top;
            temporarySize = null;
        }

        public void UpdateExpansion(double progress, bool collapsed, bool immediate, bool allowDuringInteraction)
        {
            if (!CanUseHost) { StopAnimation(); StopEdgeWatch(); return; }
            latestProgress = progress;
            if (progress <= 0) ClearTemporarySize();
            this.collapsed = collapsed;
            if (edgeHidden)
            {
                StopAnimation(); ApplyCapsuleBounds(host.WorkArea()); return;
            }
            if (!allowDuringInteraction && IsInteractionBlocked) { StopAnimation(); return; }
            Rect area = host.WorkArea();
            if (edgeAutoHide && edgeDocked) anchorRight = area.Right - 8;
            // A manual adjustment during growth belongs to this expansion only.
            // Leave the stored ordinary size and the collapsed view independent.
            bool manual = temporarySize.HasValue && !collapsed;
            PanelBounds target = GrowthLayout.Target(ToPanel(area), anchorRight, anchorTop,
                manual ? temporarySize.Value.Width : baseWidth, manual ? temporarySize.Value.Height : baseHeight,
                manual ? 0 : progress, collapsed);
            anchorRight = target.Right; anchorTop = target.Top;
            Rect next = ToRect(target);
            if (collapsed && ShowOverview) {
                next.Height = Math.Min(296, Math.Max(1, area.Height - 16));
                next.Y = Math.Max(area.Top, Math.Min(next.Y, area.Bottom - next.Height - 8));
                anchorTop = next.Top;
            }
            if (immediate || collapsed)
            {
                StopAnimation(); host.SetBounds(next); return;
            }
            Rect current = host.GetBounds();
            if (Near(current, next)) { StopAnimation(); return; }
            if (animationTimer.IsEnabled && Near(animationTarget, next)) return;
            animationStart = current; animationTarget = next; animationStarted = utcNow();
            animationTimer.Start();
            Diagnostics.Log("Growth progress=" + progress.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) +
                ", target=" + next + ", baseline=" + baseWidth + "x" + baseHeight);
        }

        public void ResetPosition(double progress, bool collapsed)
        {
            if (!CanUseHost) return;
            Rect area = host.WorkArea();
            StopAnimation(); anchorRight = area.Right - 24; anchorTop = area.Top + 18;
            edgeHideArmed = false; edgeHideDue = null; revealWaitsForEntry = true;
            edgeDocked = edgeAutoHide;
            ChangeEdgeHidden(false);
            UpdateExpansion(progress, collapsed, true, true);
            StartEdgeWatch();
            scheduleSave();
        }

        public void StopAnimation() { animationTimer.Stop(); }

        /// <summary>Enables the optional edge mode without changing task urgency or saved baseline dimensions.</summary>
        public void SetEdgeAutoHide(bool enabled)
        {
            if (disposed || edgeAutoHide == enabled) return;
            edgeAutoHide = enabled;
            edgeHideArmed = false; revealWaitsForEntry = false; StopEdgeWatch();
            if (!CanUseHost) return;
            bool wasHidden = edgeHidden;
            Rect area = host.WorkArea();
            edgeDocked = enabled && NearRightEdge(area);
            if (edgeDocked) anchorRight = area.Right - 8;
            if (!enabled) ChangeEdgeHidden(false);
            if (wasHidden || edgeDocked) UpdateExpansion(latestProgress, collapsed, true, true);
            StartEdgeWatch();
            if (edgeDocked) scheduleSave();
        }

        /// <summary>Explicit reveal. Merely hovering over the capsule never calls this.</summary>
        public void RevealFromEdge(double progress, bool collapsed)
        {
            if (!CanUseHost) return;
            edgeHideArmed = false; edgeHideDue = null; revealWaitsForEntry = true;
            ChangeEdgeHidden(false);
            UpdateExpansion(progress, collapsed, true, true);
            StartEdgeWatch();
        }

        /// <summary>Called by the short timer and tests; only a real leave event arms automatic hiding.</summary>
        public void PollEdgeAutoHide()
        {
            if (!CanUseHost) { StopAnimation(); StopEdgeWatch(); return; }
            if (!edgeAutoHide || !edgeDocked) { StopEdgeWatch(); return; }
            if (edgeHidden) { ApplyCapsuleBounds(host.WorkArea()); return; }
            if (!edgeHideArmed || revealWaitsForEntry || window.IsMouseOver || pointerInside || movePending || moving || resizing ||
                externallyBlocked() || (window.IsKeyboardFocusWithin && BlocksEdgeHideForKeyboard(Keyboard.FocusedElement as DependencyObject)))
            { edgeHideDue = null; return; }
            DateTime now = utcNow();
            if (!edgeHideDue.HasValue) { edgeHideDue = now.Add(EdgeHideDelay); return; }
            if (now < edgeHideDue.Value) return;
            StopAnimation(); edgeHideDue = null;
            ChangeEdgeHidden(true);
            ApplyCapsuleBounds(host.WorkArea());
        }

        internal static bool BlocksEdgeHideForKeyboard(DependencyObject focused)
        {
            while (focused != null)
            {
                if (focused is TextBoxBase || focused is ComboBox || focused is DatePicker) return true;
                focused = ParentOf(focused);
            }
            return false;
        }

        private bool NearRightEdge(Rect area) { return Math.Abs(area.Right - anchorRight) <= EdgeThreshold; }
        private void StartEdgeWatch()
        { if (CanUseHost && edgeAutoHide && edgeDocked) edgeTimer.Start(); }
        private void StopEdgeWatch() { edgeTimer.Stop(); edgeHideDue = null; }
        private void ChangeEdgeHidden(bool hidden)
        {
            if (edgeHidden == hidden) return;
            edgeHidden = hidden;
            Action<bool> changed = EdgeHiddenChanged;
            if (changed != null) changed(hidden);
        }
        private void ApplyCapsuleBounds(Rect area)
        {
            double width = Math.Min(ShowOverview ? 60 : 48, Math.Max(1, area.Width));
            double height = Math.Min(ShowOverview ? 184 : 152, Math.Max(1, area.Height));
            double top = Math.Max(area.Top, Math.Min(anchorTop, area.Bottom - height));
            Rect next = new Rect(area.Right - width, top, width, height);
            if (!Near(host.GetBounds(), next)) host.SetBounds(next);
        }

        internal void BeginMove(Point screenPosition)
        {
            if (!CanUseHost || edgeHidden || resizing || externallyBlocked()) return;
            edgeHideArmed = false; edgeHideDue = null;
            moving = true; StopAnimation(); dragStart = screenPosition; dragBounds = host.GetBounds();
        }

        internal void MoveTo(Point screenPosition)
        {
            if (!CanUseHost) return;
            if (movePending)
            {
                if (Math.Abs(screenPosition.X - dragStart.X) < SystemParameters.MinimumHorizontalDragDistance &&
                    Math.Abs(screenPosition.Y - dragStart.Y) < SystemParameters.MinimumVerticalDragDistance) return;
                movePending = false;
                BeginMove(dragStart);
                if (!moving) { FinishPointerMove(); return; }
            }
            if (!moving) return;
            Rect bounds = dragBounds;
            bounds.X += screenPosition.X - dragStart.X;
            bounds.Y += screenPosition.Y - dragStart.Y;
            bounds = Clamp(bounds, host.WorkArea());
            host.SetBounds(bounds); anchorRight = bounds.Right; anchorTop = bounds.Top;
        }

        internal void EndMove()
        {
            bool wasMoving = moving; moving = false;
            if (!wasMoving || !CanUseHost) return;
            if (edgeAutoHide)
            {
                Rect area = host.WorkArea();
                edgeDocked = NearRightEdge(area);
                if (edgeDocked) UpdateExpansion(latestProgress, collapsed, true, true);
                else StopEdgeWatch();
                StartEdgeWatch();
            }
            scheduleSave(); resumeAttention();
        }

        internal void BeginResize(bool resizeFromLeft = false)
        {
            if (!CanUseHost || edgeHidden || collapsed || moving || movePending || externallyBlocked()) return;
            if (!(resizeFromLeft && leftGrip != null ? leftGrip : grip).IsEnabled) return;
            edgeHideArmed = false; edgeHideDue = null;
            fromLeft = resizeFromLeft;
            resizing = true; StopAnimation();
        }

        internal void ResizeBy(double horizontal, double vertical)
        {
            if (!CanUseHost || !resizing || collapsed || !(fromLeft && leftGrip != null ? leftGrip : grip).IsEnabled) return;
            Rect bounds = host.GetBounds(); Rect area = host.WorkArea();
            Rect before = bounds;
            double right = bounds.Right;
            double room = fromLeft ? right - area.Left - 8 : area.Right - bounds.Left - 8;
            double requested = bounds.Width + (fromLeft ? -horizontal : horizontal);
            bounds.Width = Math.Min(Math.Max(320, requested), Math.Max(1, Math.Min(area.Width * 0.5, room)));
            if (fromLeft) bounds.X = right - bounds.Width;
            bounds.Height = Math.Min(Math.Max(280, bounds.Height + vertical), area.Bottom - bounds.Top - 8);
            bounds.Height = Math.Min(bounds.Height, area.Height * (1100.0 / 1528.0));
            if (Near(bounds, before)) return;
            if (latestProgress > 0) temporarySize = bounds.Size;
            else { baseWidth = bounds.Width; baseHeight = bounds.Height; }
            anchorRight = bounds.Right; anchorTop = bounds.Top;
            host.SetBounds(bounds);
        }

        internal void EndResize()
        {
            bool wasResizing = resizing; resizing = false;
            if (!wasResizing || !CanUseHost) return;
            if (edgeAutoHide)
            {
                edgeDocked = NearRightEdge(host.WorkArea());
                if (!edgeDocked) StopEdgeWatch();
                StartEdgeWatch();
            }
            scheduleSave(); resumeAttention();
        }

        internal void AdvanceAnimation()
        {
            if (!IsAnimating) return;
            if (!CanUseHost || IsInteractionBlocked) { StopAnimation(); return; }
            double time = Math.Max(0, Math.Min(1, (utcNow() - animationStarted).TotalSeconds / 3.0));
            double blend = time * time * (3 - 2 * time);
            Rect next = new Rect(
                animationStart.Left + (animationTarget.Left - animationStart.Left) * blend,
                animationStart.Top + (animationTarget.Top - animationStart.Top) * blend,
                animationStart.Width + (animationTarget.Width - animationStart.Width) * blend,
                animationStart.Height + (animationTarget.Height - animationStart.Height) * blend);
            host.SetBounds(next);
            if (time >= 1) StopAnimation();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true; movePending = false; moving = false; resizing = false; edgeHidden = false;
            StopEdgeWatch(); edgeTimer.Tick -= EdgeTick;
            EdgeHiddenChanged = null;
            animationTimer.Stop(); animationTimer.Tick -= AnimationTick;
            surface.PreviewMouseLeftButtonDown -= SurfaceDown; surface.PreviewMouseMove -= SurfaceMove;
            surface.PreviewMouseLeftButtonUp -= SurfaceUp; surface.LostMouseCapture -= LostCapture;
            grip.DragStarted -= GripStarted; grip.DragDelta -= GripDelta; grip.DragCompleted -= GripCompleted;
            if (leftGrip != null) {
                leftGrip.DragStarted -= GripStarted; leftGrip.DragDelta -= GripDelta; leftGrip.DragCompleted -= GripCompleted;
            }
            window.MouseEnter -= WindowEntered; window.MouseLeave -= WindowLeft; window.MouseMove -= WindowPointerMoved;
            if (surface.IsMouseCaptured) surface.ReleaseMouseCapture();
        }

        private bool CanUseHost { get { return !disposed && initialized && !hostLost(); } }
        private void AnimationTick(object sender, EventArgs e) { AdvanceAnimation(); }
        private void EdgeTick(object sender, EventArgs e) { PollEdgeAutoHide(); }
        private void GripStarted(object sender, DragStartedEventArgs e) { BeginResize(sender == leftGrip); }
        private void GripDelta(object sender, DragDeltaEventArgs e) { ResizeBy(e.HorizontalChange, e.VerticalChange); }
        private void GripCompleted(object sender, DragCompletedEventArgs e) { EndResize(); }
        private void WindowEntered(object sender, MouseEventArgs e)
        {
            pointerInside = true; edgeHideDue = null; StopAnimation();
            if (!edgeHidden) revealWaitsForEntry = false;
        }
        private void WindowPointerMoved(object sender, MouseEventArgs e)
        {
            // A revealed panel may already contain the pointer, so no enter
            // event is guaranteed. A move inside it also confirms actual use.
            if (!edgeHidden) revealWaitsForEntry = false;
        }
        private void WindowLeft(object sender, MouseEventArgs e)
        {
            pointerInside = false;
            if (!CanUseHost) return;
            if (edgeAutoHide && edgeDocked && !edgeHidden && !revealWaitsForEntry)
            { edgeHideArmed = true; edgeHideDue = null; PollEdgeAutoHide(); }
            resumeAttention();
        }
        private void LostCapture(object sender, MouseEventArgs e)
        {
            if (!Object.ReferenceEquals(e.OriginalSource, surface)) return;
            movePending = false;
            EndMove();
        }

        internal static bool CanStartMove(DependencyObject hit, UIElement surface)
        {
            // Inspect ancestors too: a click on a template's glyph, label or track
            // belongs to its button, scroll bar or resize handle.
            while (hit != null)
            {
                if (hit == surface) return true;
                if (hit is ButtonBase || hit is Thumb || hit is ScrollBar || hit is Slider ||
                    hit is TextBoxBase || hit is ComboBox || hit is DatePicker) return false;
                hit = ParentOf(hit);
            }
            return false;
        }

        private void SurfaceDown(object sender, MouseButtonEventArgs e)
        {
            // The second press must still reach the task's double-click handler.
            if (e.ClickCount != 1 || e.StylusDevice != null || !CanUseHost || edgeHidden ||
                resizing || moving || externallyBlocked() || !CanStartMove(e.OriginalSource as DependencyObject, surface)) return;
            dragStart = ScreenPointer(e);
            if (!surface.CaptureMouse()) return;
            movePending = true;
            e.Handled = true;
        }

        private void SurfaceMove(object sender, MouseEventArgs e)
        {
            if (!movePending && !moving) return;
            if (e.LeftButton != MouseButtonState.Pressed || !CanUseHost) { FinishPointerMove(); return; }
            MoveTo(ScreenPointer(e));
            e.Handled = true;
        }

        private void SurfaceUp(object sender, MouseButtonEventArgs e)
        {
            if (!movePending && !moving) return;
            FinishPointerMove();
            e.Handled = true;
        }

        private void FinishPointerMove()
        {
            movePending = false;
            EndMove();
            if (surface.IsMouseCaptured) surface.ReleaseMouseCapture();
        }

        private Point ScreenPointer(MouseEventArgs e)
        {
            Point pixels = window.PointToScreen(e.GetPosition(window));
            PresentationSource source = PresentationSource.FromVisual(window);
            return source != null && source.CompositionTarget != null ?
                source.CompositionTarget.TransformFromDevice.Transform(pixels) : pixels;
        }
        private static DependencyObject ParentOf(DependencyObject item)
        {
            if (item is Visual || item is System.Windows.Media.Media3D.Visual3D) return VisualTreeHelper.GetParent(item);
            ContentElement content = item as ContentElement;
            return content != null ? ContentOperations.GetParent(content) : LogicalTreeHelper.GetParent(item);
        }
        private static bool Near(Rect left, Rect right)
        {
            return Math.Abs(left.Left - right.Left) < 0.8 && Math.Abs(left.Top - right.Top) < 0.8 &&
                Math.Abs(left.Width - right.Width) < 0.8 && Math.Abs(left.Height - right.Height) < 0.8;
        }
        private static PanelBounds ToPanel(Rect value) { return new PanelBounds(value.Left, value.Top, value.Width, value.Height); }
        private static Rect ToRect(PanelBounds value) { return new Rect(value.Left, value.Top, value.Width, value.Height); }
        private static Rect Clamp(Rect bounds, Rect area)
        {
            bounds.Width = Math.Min(bounds.Width, Math.Max(1, area.Width - 16));
            bounds.Height = Math.Min(bounds.Height, Math.Max(1, area.Height - 16));
            bounds.X = Math.Max(area.Left + 8, Math.Min(bounds.Left, area.Right - bounds.Width - 8));
            bounds.Y = Math.Max(area.Top + 8, Math.Min(bounds.Top, area.Bottom - bounds.Height - 8));
            return bounds;
        }
    }
}
