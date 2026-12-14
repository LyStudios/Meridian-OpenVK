using SQLite;

namespace Meridian.Model
{
    [Table("DownloadedTracks")]
    public class DownloadedTrackRecord
    {
        [PrimaryKey]
        public string TrackKey { get; set; }

        [Indexed]
        public string MetaKey { get; set; }

        public string FilePath { get; set; }

        public long UpdatedAtUtc { get; set; }
    }
}
