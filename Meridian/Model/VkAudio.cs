namespace Meridian.Model
{
    /// <summary>
    /// Vk audio
    /// </summary>
    public class VkAudio : Audio
    {
        private string _lyrics;
        private bool _isAddedByCurrentUser;

        /// <summary>
        /// Album id
        /// </summary>
        public long AlbumId { get; set; }

        /// <summary>
        /// Owner id
        /// </summary>
        public long OwnerId { get; set; }

        /// <summary>
        /// Lyrics
        /// </summary>
        public string Lyrics
        {
            get { return _lyrics; }
            set
            {
                if (_lyrics == value)
                    return;

                _lyrics = value;
                OnPropertyChanged("Lyrics");
            }
        }

        /// <summary>
        /// Lyrics id
        /// </summary>
        public long LyricsId { get; set; }

        /// <summary>
        /// Genre id
        /// </summary>
        public long GenreId { get; set; }

        /// <summary>
        /// Has lyrics (used for binding)
        /// </summary>
        public bool HasLyrics
        {
            get { return LyricsId != 0; }
        }

        /// <summary>
        /// Is audio added by current user
        /// </summary>
        public bool IsAddedByCurrentUser
        {
            get { return _isAddedByCurrentUser; }
            set
            {
                if (_isAddedByCurrentUser == value)
                    return;

                _isAddedByCurrentUser = value;
                OnPropertyChanged("IsAddedByCurrentUser");
            }
        }

        public override Audio Clone()
        {
            var audio = new VkAudio();
            audio.Id = this.Id;
            audio.OwnerId = this.OwnerId;
            audio.AlbumId = this.AlbumId;
            audio.Title = this.Title;
            audio.Artist = this.Artist;
            audio.Duration = this.Duration;
            audio.GenreId = this.GenreId;
            audio.Lyrics = this.Lyrics;
            audio.LyricsId = this.LyricsId;
            audio.IsAddedByCurrentUser = this.IsAddedByCurrentUser;
            audio.AlbumCover = this.AlbumCover;

            return audio;
        }
    }
}
