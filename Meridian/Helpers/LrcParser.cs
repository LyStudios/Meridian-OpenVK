using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Meridian.Model;

namespace Meridian.Helpers
{
    public static class LrcParser
    {
        private static readonly Regex TimestampRegex = new Regex(@"\[(\d{1,3}):(\d{2})(?:[.:](\d{1,3}))?\]", RegexOptions.Compiled);
        private static readonly Regex OffsetRegex = new Regex(@"^\[offset:([+-]?\d+)\]$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex InlineWordTimestampRegex = new Regex(@"<\d{1,3}:\d{2}(?:[.:]\d{1,3})?>", RegexOptions.Compiled);

        public static List<LyricLine> Parse(string lrcContent)
        {
            var lines = new List<LyricLine>();
            if (string.IsNullOrWhiteSpace(lrcContent))
                return lines;

            TimeSpan globalOffset = TimeSpan.Zero;
            var rawLines = lrcContent.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None);

            foreach (var rawLine in rawLines)
            {
                if (string.IsNullOrWhiteSpace(rawLine))
                    continue;

                var trimmed = rawLine.Trim();
                var offsetMatch = OffsetRegex.Match(trimmed);
                if (offsetMatch.Success && int.TryParse(offsetMatch.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var offsetMs))
                {
                    // Per LRC spec, positive [offset:+ms] shifts timestamps earlier (so we subtract)
                    globalOffset = TimeSpan.FromMilliseconds(-offsetMs);
                    continue;
                }

                var matches = TimestampRegex.Matches(trimmed);
                if (matches.Count == 0)
                    continue;

                var text = TimestampRegex.Replace(trimmed, string.Empty);
                text = InlineWordTimestampRegex.Replace(text, string.Empty).Trim();

                foreach (Match match in matches)
                {
                    if (!int.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var minutes))
                        continue;
                    if (!int.TryParse(match.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var seconds))
                        continue;

                    int milliseconds = 0;
                    if (match.Groups[3].Success)
                    {
                        var frac = match.Groups[3].Value;
                        if (frac.Length == 1)
                            milliseconds = int.Parse(frac, CultureInfo.InvariantCulture) * 100;
                        else if (frac.Length == 2)
                            milliseconds = int.Parse(frac, CultureInfo.InvariantCulture) * 10;
                        else
                            milliseconds = int.Parse(frac.Substring(0, 3), CultureInfo.InvariantCulture);
                    }

                    var ts = new TimeSpan(0, 0, minutes, seconds, milliseconds) + globalOffset;
                    if (ts < TimeSpan.Zero)
                        ts = TimeSpan.Zero;

                    lines.Add(new LyricLine
                    {
                        Timestamp = ts,
                        Text = string.IsNullOrEmpty(text) ? "♪" : text
                    });
                }
            }

            var sorted = lines.OrderBy(l => l.Timestamp).ToList();

            // Remove trailing empty musical-note placeholder if it's the very last line
            while (sorted.Count > 1 && sorted[sorted.Count - 1].Text == "♪")
                sorted.RemoveAt(sorted.Count - 1);

            return sorted;
        }

        public static int FindActiveLineIndex(IList<LyricLine> lines, TimeSpan position)
        {
            if (lines == null || lines.Count == 0)
                return -1;

            // Slight 120ms lead so highlight feels crisp with vocal onset
            var adjusted = position + TimeSpan.FromMilliseconds(120);

            int low = 0;
            int high = lines.Count - 1;
            int result = -1;

            while (low <= high)
            {
                int mid = low + ((high - low) / 2);
                if (lines[mid].Timestamp <= adjusted)
                {
                    result = mid;
                    low = mid + 1;
                }
                else
                {
                    high = mid - 1;
                }
            }

            return result;
        }
    }
}
