using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Meridian.Controls;
using Meridian.Model;
using Meridian.ViewModel.Flyouts;
using Neptune.UI.Extensions;

namespace Meridian.View.Flyouts
{
    /// <summary>
    /// Interaction logic for LyricsView.xaml
    /// </summary>
    public partial class LyricsView : UserControl
    {
        private readonly LyricsViewModel _viewModel;
        private DateTime _manualScrollUntilUtc = DateTime.MinValue;

        public LyricsView(Audio audio)
        {
            InitializeComponent();

            _viewModel = new LyricsViewModel();
            _viewModel.ActiveLineChanged += ViewModel_ActiveLineChanged;
            this.DataContext = _viewModel;
            _viewModel.Track = audio;
        }

        private void LyricsView_OnUnloaded(object sender, RoutedEventArgs e)
        {
            _viewModel.ActiveLineChanged -= ViewModel_ActiveLineChanged;
            _viewModel.DisposeSubscriptions();
        }

        private void FlyoutLyricsScrollViewer_OnUserScroll(object sender, EventArgs e)
        {
            _manualScrollUntilUtc = DateTime.UtcNow.AddSeconds(5);
        }

        private void ViewModel_ActiveLineChanged(object sender, int index)
        {
            if (index < 0 || DateTime.UtcNow < _manualScrollUntilUtc)
                return;

            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (FlyoutLyricsScrollViewer == null || FlyoutSyncedItemsControl == null)
                    return;

                var container = FlyoutSyncedItemsControl.ItemContainerGenerator.ContainerFromIndex(index) as FrameworkElement;
                if (container == null)
                    return;

                try
                {
                    var pos = container.TransformToAncestor(FlyoutSyncedItemsControl).Transform(new Point(0, 0));
                    double offset = Math.Max(0, Math.Min(FlyoutLyricsScrollViewer.ScrollableHeight, pos.Y - (FlyoutLyricsScrollViewer.ViewportHeight * 0.35)));
                    FlyoutLyricsScrollViewer.ScrollToVerticalOffset(offset);
                }
                catch
                {
                }
            }), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        private void Close(bool now = false)
        {
            var flyout = Application.Current.MainWindow.GetVisualDescendents().FirstOrDefault(c => c is FlyoutControl) as FlyoutControl;
            if (flyout != null)
            {
                if (now)
                    flyout.CloseNow();
                else
                    flyout.Close();
            }
        }

        private void ButtonBase_OnClick(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
