using System.Windows;
using System.Windows.Controls;
using Meridian.Model;

namespace Meridian.Converters
{
    public class SearchResultStyleSelector : StyleSelector
    {
        public Style TrackStyle { get; set; }

        public Style AlbumStyle { get; set; }

        public Style ArtistStyle { get; set; }

        public Style LocalArtistStyle { get; set; }

        public Style SocietyStyle { get; set; }

        public override Style SelectStyle(object item, DependencyObject container)
        {
            if (item is Audio)
                return TrackStyle;
            if (item is OvkAudioAlbum || item is AudioAlbum)
                return AlbumStyle;
            if (item is OvkArtist)
                return ArtistStyle;
            if (item is AudioArtist)
                return LocalArtistStyle;
            if (item is OvkGroup)
                return SocietyStyle;
            return null;
        }
    }
}
