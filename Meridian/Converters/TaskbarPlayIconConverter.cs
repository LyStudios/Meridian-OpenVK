using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Meridian.Converters
{
    public class TaskbarPlayIconConverter : IValueConverter
    {
        private static readonly ImageSource PlayIcon = CreateFrozenIcon("pack://application:,,,/Meridian;component/Resources/Images/play_thumb.png");
        private static readonly ImageSource PauseIcon = CreateFrozenIcon("pack://application:,,,/Meridian;component/Resources/Images/pause_thumb.png");

        private static ImageSource CreateFrozenIcon(string uriString)
        {
            try
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.UriSource = new Uri(uriString, UriKind.Absolute);
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.EndInit();
                bitmap.Freeze();
                return bitmap;
            }
            catch
            {
                return null;
            }
        }

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            bool isPlaying = value is bool flag && flag;
            return isPlaying ? PauseIcon : PlayIcon;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
