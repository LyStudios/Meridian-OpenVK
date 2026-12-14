using System.Windows;
using System.Windows.Controls;
using Meridian.Model;

namespace Meridian.Converters
{
    public class SearchResultTemplateSelector : DataTemplateSelector
    {
        public DataTemplate TrackTemplate { get; set; }

        public DataTemplate LocalTrackTemplate { get; set; }

        public DataTemplate AlbumTemplate { get; set; }

        public DataTemplate LocalAlbumTemplate { get; set; }

        public DataTemplate ArtistTemplate { get; set; }

        public DataTemplate LocalArtistTemplate { get; set; }

        public DataTemplate SocietyTemplate { get; set; }

        public override DataTemplate SelectTemplate(object item, DependencyObject container)
        {
            if (item is LocalAudio)
                return LocalTrackTemplate;
            if (item is Audio)
                return TrackTemplate;
            if (item is OvkAudioAlbum)
                return AlbumTemplate;
            if (item is OvkArtist)
                return ArtistTemplate;
            if (item is OvkGroup)
                return SocietyTemplate;
            if (item is AudioAlbum)
                return LocalAlbumTemplate;
            if (item is AudioArtist)
                return LocalArtistTemplate;
            return null;
        }
    }
}
