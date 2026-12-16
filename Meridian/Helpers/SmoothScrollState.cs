using System;
using System.Diagnostics;
using System.Windows.Controls;
using System.Windows.Media;

namespace Meridian.Helpers
{
    internal sealed class SmoothScrollState
    {
        private readonly ScrollViewer _scrollViewer;
        private readonly Stopwatch _stopwatch = new Stopwatch();
        private long _lastFrameTicks;
        private bool _isAnimating;
        private double _spanMin;
        private double _spanMax;

        public double CurrentOffset { get; set; }

        public double TargetOffset { get; set; }

        public long LastTouchpadTimestampMs { get; set; } = -10000;

        public bool IsAnimating => _isAnimating;

        public SmoothScrollState(ScrollViewer scrollViewer)
        {
            _scrollViewer = scrollViewer;
            _stopwatch.Start();
        }

        public long NowMs => _stopwatch.ElapsedMilliseconds;

        public void StartAnimation(double targetOffset)
        {
            TargetOffset = targetOffset;

            if (!_isAnimating)
            {
                CurrentOffset = _scrollViewer.VerticalOffset;
                _spanMin = Math.Min(CurrentOffset, targetOffset);
                _spanMax = Math.Max(CurrentOffset, targetOffset);
                _lastFrameTicks = _stopwatch.ElapsedTicks;
                _isAnimating = true;
                CompositionTarget.Rendering += OnRendering;
            }
            else
            {
                _spanMin = Math.Min(_spanMin, Math.Min(CurrentOffset, targetOffset));
                _spanMax = Math.Max(_spanMax, Math.Max(CurrentOffset, targetOffset));
            }
        }

        public void StopAnimation()
        {
            if (!_isAnimating)
                return;

            _isAnimating = false;
            CompositionTarget.Rendering -= OnRendering;
        }

        public void ApplyImmediate(double offset)
        {
            StopAnimation();
            CurrentOffset = offset;
            TargetOffset = offset;
            _spanMin = offset;
            _spanMax = offset;
            _scrollViewer.ScrollToVerticalOffset(offset);
        }

        public bool IsExternalScroll(double reportedOffset, double scrollableHeight)
        {
            if (!_isAnimating)
                return false;

            double minExpected = Clamp(_spanMin, 0, scrollableHeight) - 4.0;
            double maxExpected = Clamp(_spanMax, 0, scrollableHeight) + 4.0;

            return reportedOffset < minExpected || reportedOffset > maxExpected;
        }

        private void OnRendering(object sender, EventArgs e)
        {
            if (!_isAnimating || !_scrollViewer.IsLoaded)
            {
                StopAnimation();
                return;
            }

            long nowTicks = _stopwatch.ElapsedTicks;
            double dt = (double)(nowTicks - _lastFrameTicks) / Stopwatch.Frequency;
            _lastFrameTicks = nowTicks;

            if (dt <= 0)
                return;

            if (dt > 0.05)
                dt = 0.05;

            double maxOffset = _scrollViewer.ScrollableHeight;
            if (maxOffset <= 0)
            {
                StopAnimation();
                return;
            }

            if (TargetOffset < 0)
                TargetOffset = 0;
            else if (TargetOffset > maxOffset)
                TargetOffset = maxOffset;

            double diff = TargetOffset - CurrentOffset;
            if (Math.Abs(diff) < 0.35)
            {
                ApplyOffset(TargetOffset);
                StopAnimation();
                return;
            }

            // Refresh-rate-independent exponential smoothing (identical feel at 60Hz, 120Hz, 144Hz, 240Hz)
            double factor = 1.0 - Math.Exp(-18.0 * dt);
            double nextOffset = CurrentOffset + diff * factor;
            ApplyOffset(nextOffset);
        }

        private void ApplyOffset(double offset)
        {
            CurrentOffset = offset;
            _scrollViewer.ScrollToVerticalOffset(offset);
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
