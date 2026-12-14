using System.Windows.Controls;
using System.Windows.Input;
using Meridian.Helpers;

namespace Meridian.View.Settings
{
    /// <summary>
    /// Interaction logic for SettingsAboutView.xaml
    /// </summary>
    public partial class SettingsAboutView : Page
    {
        public SettingsAboutView()
        {
            InitializeComponent();
        }

        private void SiteLink_OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            ProcessHelper.OpenUrl("https://github.com/LyStudios/Meridian-OpenVK");
        }

        private void OpenVkLink_OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            ProcessHelper.OpenUrl("https://openvk.org");
        }

        private void OpenVkNetApiLink_OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            ProcessHelper.OpenUrl("https://github.com/LyStudios/OpenVkNetApi");
        }

        private void LastFmLink_OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            ProcessHelper.OpenUrl("https://last.fm");
        }
    }
}
