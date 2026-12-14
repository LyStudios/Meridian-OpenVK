using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Meridian.Converters
{
    public class SearchListBoxStyleSelector : IValueConverter
    {
        public Style TracksStyle { get; set; }

        public Style AlbumsStyle { get; set; }

        public Style ArtistsStyle { get; set; }

        public Style LocalArtistsStyle { get; set; }

        public Style SocietiesStyle { get; set; }

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var index = (int)value;
            switch (index)
            {
                case 0:
                    return TracksStyle;
                case 1:
                    return AlbumsStyle;
                case 2:
                    return ArtistsStyle;
                case 3:
                    return TracksStyle;
                case 4:
                    return AlbumsStyle;
                case 5:
                    return LocalArtistsStyle;
            }
            return null;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
