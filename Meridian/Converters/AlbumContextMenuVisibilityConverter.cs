using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using Meridian.Model;

namespace Meridian.Converters
{
    public class AlbumContextMenuVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var album = value as OvkAudioAlbum;
            if (album == null)
                return Visibility.Visible;

            if (album.Id == int.MinValue)
                return Visibility.Collapsed;

            if (string.Equals(parameter as string, "realOnly", StringComparison.OrdinalIgnoreCase))
                return album.Id > 0 ? Visibility.Visible : Visibility.Collapsed;

            return Visibility.Visible;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
