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

        public double CurrentOffset { get; set; }

        public double TargetOffset { get; set; }

        public bool IsInternalScroll { get; set; }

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
                _lastFrameTicks = _stopwatch.ElapsedTicks;
                _isAnimating = true;
                CompositionTarget.Rendering += OnRendering;
            }
        }

        public void StopAnimation()
        {
            if (!_isAnimating)
                return;

            _isAnimating = false;
            CompositionTarget.Rendering -= OnRendering;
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
            IsInternalScroll = true;
            try
            {
                _scrollViewer.ScrollToVerticalOffset(offset);
            }
            finally
            {
                IsInternalScroll = false;
            }
        }
    }
}
