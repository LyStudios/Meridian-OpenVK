namespace Meridian.Model
{
    public class OvkAudioAlbum
    {
        public long Id { get; set; }

        public long OwnerId { get; set; }

        public string Title { get; set; }

        public string Description { get; set; }

        public int Count { get; set; }

        public string CoverUrl { get; set; }

        public string Artist { get; set; }

        public string DeezerId { get; set; }

        public string DeezerArtistId { get; set; }
    }
}
