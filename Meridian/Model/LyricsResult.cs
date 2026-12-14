using System.Collections.Generic;

namespace Meridian.Model
{
    public class LyricsResult
    {
        public List<LyricLine> SyncedLines { get; set; } = new List<LyricLine>();

        public string PlainLyrics { get; set; }

        public bool IsSynced => SyncedLines != null && SyncedLines.Count > 0;

        public bool IsInstrumental { get; set; }

        public string SourceName { get; set; }

        public bool HasLyrics => IsSynced || !string.IsNullOrWhiteSpace(PlainLyrics);
    }
}
