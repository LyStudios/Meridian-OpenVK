using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Meridian.Model;
using Meridian.ViewModel;

namespace Meridian.View.Main
{
    /// <summary>
    /// Interaction logic for NowPlayingView.xaml
    /// </summary>
    public partial class NowPlayingView : Page
    {
        private DateTime _manualScrollUntilUtc = DateTime.MinValue;
        private double _targetLyricsScrollOffset;
        private bool _isAnimatingLyricsScroll;
        private long _lastRenderTimestamp;

        public NowPlayingView()
        {
            InitializeComponent();

            this.DataContext = ViewModelLocator.NowPlaying;
        }

        private void MenuItem_OnClick(object sender, RoutedEventArgs e)
        {
            HeaderMenuPopup.SetCurrentValue(Popup.IsOpenProperty, false);
        }

        private void NowPlayingView_OnLoaded(object sender, RoutedEventArgs e)
        {
            ViewModelLocator.NowPlaying.ActiveLyricIndexChanged += NowPlaying_ActiveLyricIndexChanged;
            ViewModelLocator.NowPlaying.LyricsLoaded += NowPlaying_LyricsLoaded;
            ViewModelLocator.NowPlaying.TrackHeaderChanged += NowPlaying_TrackHeaderChanged;
            ViewModelLocator.NowPlaying.Activate();

            LocalSearchBox.Filter = Filter;
        }

        private void NowPlayingView_OnUnloaded(object sender, RoutedEventArgs e)
        {
            StopLyricsScrollAnimation();
            ViewModelLocator.NowPlaying.ActiveLyricIndexChanged -= NowPlaying_ActiveLyricIndexChanged;
            ViewModelLocator.NowPlaying.LyricsLoaded -= NowPlaying_LyricsLoaded;
            ViewModelLocator.NowPlaying.TrackHeaderChanged -= NowPlaying_TrackHeaderChanged;
            ViewModelLocator.NowPlaying.Deactivate();
        }

        private void NowPlaying_TrackHeaderChanged(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (NowPlayingTrackHeader != null && TryFindResource("TrackHeaderSlideAnim") is Storyboard sb)
                    sb.Begin(NowPlayingTrackHeader);
            }));
        }

        private void NowPlaying_LyricsLoaded(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!(TryFindResource("LyricsLoadAnim") is Storyboard sb))
                    return;

                if (LyricsScrollViewer != null && LyricsScrollViewer.Visibility == Visibility.Visible && SyncedLyricsItemsControl != null)
                    sb.Begin(SyncedLyricsItemsControl);
                else if (PlainLyricsScrollViewer != null && PlainLyricsScrollViewer.Visibility == Visibility.Visible)
                    sb.Begin(PlainLyricsScrollViewer);
            }), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        private void LocalSearchItem_OnClick(object sender, RoutedEventArgs e)
        {
            HeaderMenuPopup.SetCurrentValue(Popup.IsOpenProperty, false);
            LocalSearchBox.IsActive = true;
        }

        private bool Filter(object o)
        {
            var track = (Audio)o;
            var query = LocalSearchBox.Query.ToLower();
            return track.Title.ToLower().StartsWith(query) || track.Artist.ToLower().StartsWith(query);
        }

        private void LyricsScrollViewer_OnUserScroll(object sender, EventArgs e)
        {
            // Pause auto-scroll for 5 seconds when user manually browses lyrics
            _manualScrollUntilUtc = DateTime.UtcNow.AddSeconds(5);
            StopLyricsScrollAnimation();
        }

        private void NowPlaying_ActiveLyricIndexChanged(object sender, int index)
        {
            if (index < 0 || DateTime.UtcNow < _manualScrollUntilUtc)
                return;

            Dispatcher.BeginInvoke(new Action(() => ScrollToLyricIndex(index)), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        private void ScrollToLyricIndex(int index)
        {
            if (LyricsScrollViewer == null || SyncedLyricsItemsControl == null)
                return;

            if (LyricsScrollViewer.Visibility != Visibility.Visible)
                return;

            var container = SyncedLyricsItemsControl.ItemContainerGenerator.ContainerFromIndex(index) as FrameworkElement;
            if (container == null)
                return;

            try
            {
                var relativePoint = container.TransformToAncestor(SyncedLyricsItemsControl).Transform(new Point(0, 0));
                double desiredOffset = relativePoint.Y - (LyricsScrollViewer.ViewportHeight * 0.34);
                desiredOffset = Math.Max(0, Math.Min(LyricsScrollViewer.ScrollableHeight, desiredOffset));

                _targetLyricsScrollOffset = desiredOffset;
                StartLyricsScrollAnimation();
            }
            catch
            {
                // Ignore visual tree layout races during tab switch
            }
        }

        private void StartLyricsScrollAnimation()
        {
            if (_isAnimatingLyricsScroll)
                return;

            _isAnimatingLyricsScroll = true;
            _lastRenderTimestamp = Stopwatch.GetTimestamp();
            CompositionTarget.Rendering += OnLyricsScrollRendering;
        }

        private void StopLyricsScrollAnimation()
        {
            if (!_isAnimatingLyricsScroll)
                return;

            _isAnimatingLyricsScroll = false;
            CompositionTarget.Rendering -= OnLyricsScrollRendering;
        }

        private void OnLyricsScrollRendering(object sender, EventArgs e)
        {
            if (LyricsScrollViewer == null)
            {
                StopLyricsScrollAnimation();
                return;
            }

            long now = Stopwatch.GetTimestamp();
            double dt = (now - _lastRenderTimestamp) / (double)Stopwatch.Frequency;
            _lastRenderTimestamp = now;
            if (dt <= 0 || dt > 0.1)
                dt = 1.0 / 60.0;

            double current = LyricsScrollViewer.VerticalOffset;
            double diff = _targetLyricsScrollOffset - current;
            if (Math.Abs(diff) < 0.75)
            {
                LyricsScrollViewer.ScrollToVerticalOffset(_targetLyricsScrollOffset);
                StopLyricsScrollAnimation();
                return;
            }

            // Frame-rate independent smooth exponential ease (identical feel at 60Hz, 120Hz, 240Hz)
            double factor = 1.0 - Math.Exp(-10.0 * dt);
            LyricsScrollViewer.ScrollToVerticalOffset(current + (diff * factor));
        }
    }
}
