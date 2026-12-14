using System;
using System.ComponentModel;
using Newtonsoft.Json;
using SQLite;

namespace Meridian.Model
{
    /// <summary>
    /// Base audio class
    /// </summary>
    public class Audio : INotifyPropertyChanged
    {
        private string _title;
        private string _artist;
        private TimeSpan _duration;

        private bool _isPlaying;
        private int _order;

        /// <summary>
        /// Id
        /// </summary>
        [PrimaryKey]
        [Unique]
        [NotNull]
        public string Id { get; set; }

        /// <summary>
        /// File path or url
        /// </summary>
        public string Source { get; set; }

        /// <summary>
        /// Title
        /// </summary>
        public string Title
        {
            get { return _title; }
            set
            {
                if (_title == value)
                    return;

                _title = value;
                OnPropertyChanged("Title");
            }
        }

        /// <summary>
        /// Artist
        /// </summary>
        public string Artist
        {
            get { return _artist; }
            set
            {
                if (_artist == value)
                    return;

                _artist = value;
                OnPropertyChanged("Artist");
            }
        }

        /// <summary>
        /// Duration
        /// </summary>
        public TimeSpan Duration
        {
            get { return _duration; }
            set
            {
                if (_duration == value)
                    return;

                _duration = value;
                OnPropertyChanged("Duration");
            }
        }

        /// <summary>
        /// Is audio playing
        /// </summary>
        [JsonIgnore]
        [Ignore]
        public bool IsPlaying
        {
            get { return _isPlaying; }
            set
            {
                if (_isPlaying == value)
                    return;

                _isPlaying = value;
                OnPropertyChanged("IsPlaying");
            }
        }

        /// <summary>
        /// Audio order in list (used for numeric lists)
        /// </summary>
        [JsonIgnore]
        [Ignore]
        public int Order
        {
            get { return _order; }
            set
            {
                if (_order == value)
                    return;

                _order = value;
                OnPropertyChanged("Order");
            }
        }

        /// <summary>
        /// Album cover uri
        /// </summary>
        public Uri AlbumCover { get; set; }

        /// <summary>
        /// Returns a copy of current audio object
        /// </summary>
        /// <returns></returns>
        public virtual Audio Clone()
        {
            var audio = new Audio();
            audio.Id = this.Id;
            audio.Title = this.Title;
            audio.Artist = this.Artist;
            audio.Duration = this.Duration;
            audio.IsPlaying = this.IsPlaying;
            audio.AlbumCover = this.AlbumCover;

            return audio;
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged(string propertyName = null)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
