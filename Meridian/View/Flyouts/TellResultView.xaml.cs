using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Meridian.Controls;
using Meridian.Domain;
using Meridian.Helpers;
using Meridian.ViewModel;
using Neptune.UI.Extensions;

namespace Meridian.View.Flyouts
{
    /// <summary>
    /// Interaction logic for TellResultView.xaml
    /// </summary>
    public partial class TellResultView : UserControl
    {
        private readonly long _postId;

        public TellResultView(long postId)
        {
            _postId = postId;

            InitializeComponent();
        }

        private void CancelButton_OnClick(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void GoToPostButton_OnClick(object sender, RoutedEventArgs e)
        {
            var baseUrl = OpenVkUrlHelper.NormalizeInstanceUrl(Domain.Settings.Instance.InstanceAddress);
            var userId = Domain.Settings.Instance.AccessToken?.UserId ?? 0;
            var url = string.Format("{0}/wall{1}_{2}", baseUrl, userId, _postId);
            ProcessHelper.OpenUrl(url);

            Close();
        }

        private void Close()
        {
            var flyout = Application.Current.MainWindow.GetVisualDescendents().FirstOrDefault(c => c is FlyoutControl) as FlyoutControl;
            if (flyout != null)
            {
                flyout.Close();
            }
        }
    }
}
