namespace Meridian.Model
{
    public class LocalAudio : Audio
    {
        private string _album;

        /// <summary>
        /// Album
        /// </summary>
        public string Album
        {
            get { return _album; }
            set
            {
                if (_album == value)
                    return;

                _album = value;
                OnPropertyChanged();
            }
        }

        /// <summary>
        /// Album id
        /// </summary>
        public string AlbumId { get; set; }

        /// <summary>
        /// Artist id
        /// </summary>
        public string ArtistId { get; set; }
    }
}
