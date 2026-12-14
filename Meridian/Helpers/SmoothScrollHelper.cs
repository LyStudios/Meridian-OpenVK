using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Meridian.Helpers
{
    public static class SmoothScrollHelper
    {
        private const double PixelsPerLine = 18.0;
        private const long TouchpadGestureWindowMs = 180;

        public static readonly DependencyProperty IsEnabledProperty =
            DependencyProperty.RegisterAttached(
                "IsEnabled",
                typeof(bool),
                typeof(SmoothScrollHelper),
                new PropertyMetadata(false, OnIsEnabledChanged));

        private static readonly DependencyProperty StateProperty =
            DependencyProperty.RegisterAttached(
                "State",
                typeof(SmoothScrollState),
                typeof(SmoothScrollHelper),
                new PropertyMetadata(null));

        public static bool GetIsEnabled(DependencyObject obj)
        {
            return (bool)obj.GetValue(IsEnabledProperty);
        }

        public static void SetIsEnabled(DependencyObject obj, bool value)
        {
            obj.SetValue(IsEnabledProperty, value);
        }

        private static SmoothScrollState GetOrCreateState(ScrollViewer scrollViewer)
        {
            var state = (SmoothScrollState)scrollViewer.GetValue(StateProperty);
            if (state == null)
            {
                state = new SmoothScrollState(scrollViewer);
                scrollViewer.SetValue(StateProperty, state);
            }

            return state;
        }

        private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (!(d is ScrollViewer scrollViewer))
                return;

            if ((bool)e.NewValue)
            {
                scrollViewer.PreviewMouseWheel += OnPreviewMouseWheel;
                scrollViewer.ScrollChanged += OnScrollChanged;
                scrollViewer.Unloaded += OnUnloaded;
            }
            else
            {
                scrollViewer.PreviewMouseWheel -= OnPreviewMouseWheel;
                scrollViewer.ScrollChanged -= OnScrollChanged;
                scrollViewer.Unloaded -= OnUnloaded;

                var state = (SmoothScrollState)scrollViewer.GetValue(StateProperty);
                state?.StopAnimation();
            }
        }

        private static void OnUnloaded(object sender, RoutedEventArgs e)
        {
            if (sender is ScrollViewer scrollViewer)
            {
                var state = (SmoothScrollState)scrollViewer.GetValue(StateProperty);
                state?.StopAnimation();
            }
        }

        private static void OnScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            if (!(sender is ScrollViewer scrollViewer))
                return;

            var state = (SmoothScrollState)scrollViewer.GetValue(StateProperty);
            if (state != null && state.IsAnimating && !state.IsInternalScroll && Math.Abs(e.VerticalChange) > 0.01)
            {
                state.StopAnimation();
            }
        }

        private static void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (e.Handled || Keyboard.Modifiers == ModifierKeys.Control)
                return;

            if (!(sender is ScrollViewer scrollViewer))
                return;

            if (scrollViewer.ScrollableHeight <= 0)
                return;

            if (scrollViewer.TemplatedParent is ComboBox)
                return;

            if (scrollViewer.TemplatedParent is ItemsControl itemsControl &&
                scrollViewer.CanContentScroll &&
                VirtualizingPanel.GetScrollUnit(itemsControl) == ScrollUnit.Item)
            {
                return;
            }

            int wheelLines = Math.Max(1, SystemParameters.WheelScrollLines);
            double pixelsPerDetent = wheelLines * PixelsPerLine;
            double pixelDelta = -(e.Delta / 120.0) * pixelsPerDetent;

            if (Math.Abs(pixelDelta) < 0.01)
                return;

            // PreviewMouseWheel tunnels outer -> inner; yield to any scrollable inner ScrollViewer unless it is already at its boundary
            if (HasScrollableInnerScrollViewer(e.OriginalSource as DependencyObject, scrollViewer, pixelDelta))
                return;

            var state = GetOrCreateState(scrollViewer);
            double currentBase = state.IsAnimating ? state.TargetOffset : scrollViewer.VerticalOffset;

            // Allow nested ScrollViewer to hand off when already at boundary
            if ((pixelDelta < 0 && scrollViewer.VerticalOffset <= 0.1 && !state.IsAnimating) ||
                (pixelDelta > 0 && scrollViewer.VerticalOffset >= scrollViewer.ScrollableHeight - 0.1 && !state.IsAnimating))
            {
                return;
            }

            long nowMs = state.NowMs;
            bool isSubDetent = Math.Abs(e.Delta) % 120 != 0;
            bool isPrecisionTouchpad = isSubDetent || (nowMs - state.LastTouchpadTimestampMs) < TouchpadGestureWindowMs;

            if (isSubDetent)
                state.LastTouchpadTimestampMs = nowMs;

            double targetOffset = Clamp(currentBase + pixelDelta, 0, scrollViewer.ScrollableHeight);

            if (isPrecisionTouchpad)
            {
                // Precision Touchpad already streams smooth 120Hz deltas + Windows inertia; apply 1:1 immediately
                state.StopAnimation();
                state.IsInternalScroll = true;
                try
                {
                    scrollViewer.ScrollToVerticalOffset(targetOffset);
                }
                finally
                {
                    state.IsInternalScroll = false;
                }
            }
            else
            {
                // Coarse mouse wheel notch: ease smoothly at native monitor refresh rate via CompositionTarget.Rendering
                state.StartAnimation(targetOffset);
            }

            e.Handled = true;
        }

        private static bool HasScrollableInnerScrollViewer(DependencyObject source, ScrollViewer outer, double pixelDelta)
        {
            var current = source;
            while (current != null && !ReferenceEquals(current, outer))
            {
                if (current is ScrollViewer inner && inner.ScrollableHeight > 0)
                {
                    var innerState = (SmoothScrollState)inner.GetValue(StateProperty);
                    bool innerAnimating = innerState != null && innerState.IsAnimating;
                    bool atTop = inner.VerticalOffset <= 0.1 && !innerAnimating;
                    bool atBottom = inner.VerticalOffset >= inner.ScrollableHeight - 0.1 && !innerAnimating;

                    if ((pixelDelta < 0 && !atTop) || (pixelDelta > 0 && !atBottom))
                        return true;
                }

                current = GetParentObject(current);
            }

            return false;
        }

        private static DependencyObject GetParentObject(DependencyObject child)
        {
            if (child == null)
                return null;

            if (child is ContentElement contentElement)
            {
                var parent = ContentOperations.GetParent(contentElement);
                if (parent != null)
                    return parent;

                return contentElement is FrameworkContentElement fce ? fce.Parent : null;
            }

            if (child is Visual || child is System.Windows.Media.Media3D.Visual3D)
            {
                var visualParent = VisualTreeHelper.GetParent(child);
                if (visualParent != null)
                    return visualParent;
            }

            return LogicalTreeHelper.GetParent(child);
        }

        private static double Clamp(double value, double min, double max)
        {
            if (value < min)
                return min;
            if (value > max)
                return max;
            return value;
        }
    }
}
