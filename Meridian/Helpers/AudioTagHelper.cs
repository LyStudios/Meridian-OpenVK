using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Meridian.Model;
using Meridian.Services;

namespace Meridian.Helpers
{
    public static class AudioTagHelper
    {
        private const int MaxCoverBytes = 4 * 1024 * 1024;
        private static readonly HttpClient CoverHttpClient = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(8)
        };

        public static async Task<byte[]> TryDownloadCoverBytesAsync(Uri coverUri, CancellationToken token = default(CancellationToken))
        {
            if (coverUri == null)
                return null;

            try
            {
                if (coverUri.IsFile)
                {
                    if (File.Exists(coverUri.LocalPath))
                        return File.ReadAllBytes(coverUri.LocalPath);
                    return null;
                }

                using (var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(token))
                {
                    linkedCts.CancelAfter(TimeSpan.FromSeconds(6));
                    using (var response = await CoverHttpClient.GetAsync(coverUri, HttpCompletionOption.ResponseHeadersRead, linkedCts.Token).ConfigureAwait(false))
                    {
                        if (!response.IsSuccessStatusCode)
                            return null;

                        var contentLength = response.Content.Headers.ContentLength;
                        if (contentLength.HasValue && contentLength.Value > MaxCoverBytes)
                            return null;

                        var bytes = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                        if (bytes == null || bytes.Length < 16 || bytes.Length > MaxCoverBytes)
                            return null;

                        return bytes;
                    }
                }
            }
            catch
            {
                return null;
            }
        }

        public static async Task ApplyTagsAndCoverAsync(
            string destinationPath,
            VkAudio audio,
            string albumTitle = null,
            uint trackNumber = 0,
            byte[] preloadedCoverBytes = null,
            CancellationToken token = default(CancellationToken))
        {
            if (string.IsNullOrWhiteSpace(destinationPath) || audio == null || !File.Exists(destinationPath))
                return;

            try
            {
                byte[] coverBytes = preloadedCoverBytes;
                bool needsCover = false;

                using (var inspectFile = TagLib.File.Create(destinationPath))
                {
                    needsCover = inspectFile.Tag.Pictures == null || inspectFile.Tag.Pictures.Length == 0;
                }

                if (needsCover && (coverBytes == null || coverBytes.Length == 0))
                {
                    Uri coverUri = audio.AlbumCover;
                    if (coverUri == null)
                    {
                        try
                        {
                            var lookupTask = DataService.GetTrackImage(audio.Artist, audio.Title);
                            var completed = await Task.WhenAny(lookupTask, Task.Delay(TimeSpan.FromSeconds(4), token)).ConfigureAwait(false);
                            if (completed == lookupTask && !lookupTask.IsFaulted && !lookupTask.IsCanceled)
                            {
                                coverUri = lookupTask.Result;
                            }
                        }
                        catch
                        {
                            coverUri = null;
                        }
                    }

                    if (coverUri != null)
                    {
                        coverBytes = await TryDownloadCoverBytesAsync(coverUri, token).ConfigureAwait(false);
                    }
                }

                using (var tagFile = TagLib.File.Create(destinationPath))
                {
                    bool changed = false;

                    if (string.IsNullOrWhiteSpace(tagFile.Tag.Title) && !string.IsNullOrWhiteSpace(audio.Title))
                    {
                        tagFile.Tag.Title = audio.Title;
                        changed = true;
                    }

                    if ((tagFile.Tag.Performers == null || tagFile.Tag.Performers.Length == 0) && !string.IsNullOrWhiteSpace(audio.Artist))
                    {
                        tagFile.Tag.Performers = new[] { audio.Artist };
                        changed = true;
                    }

                    if (!string.IsNullOrWhiteSpace(albumTitle) && string.IsNullOrWhiteSpace(tagFile.Tag.Album))
                    {
                        tagFile.Tag.Album = albumTitle;
                        changed = true;
                    }

                    if (trackNumber > 0 && tagFile.Tag.Track == 0)
                    {
                        tagFile.Tag.Track = trackNumber;
                        changed = true;
                    }

                    if (needsCover && coverBytes != null && coverBytes.Length >= 16)
                    {
                        var picture = new TagLib.Picture(new TagLib.ByteVector(coverBytes))
                        {
                            Type = TagLib.PictureType.FrontCover,
                            MimeType = DetectMimeType(coverBytes),
                            Description = "Cover"
                        };

                        tagFile.Tag.Pictures = new TagLib.IPicture[] { picture };
                        changed = true;
                    }

                    if (changed)
                        tagFile.Save();
                }
            }
            catch
            {
                // Tagging and cover art embedding are optional and must never fail a download
            }
        }

        public static string DetectMimeType(byte[] data)
        {
            if (data != null && data.Length >= 12)
            {
                // PNG: 89 50 4E 47 0D 0A 1A 0A
                if (data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E && data[3] == 0x47)
                    return "image/png";

                // GIF: 47 49 46 38
                if (data[0] == 0x47 && data[1] == 0x49 && data[2] == 0x46 && data[3] == 0x38)
                    return "image/gif";

                // WEBP: RIFF....WEBP
                if (data[0] == 0x52 && data[1] == 0x49 && data[2] == 0x46 && data[3] == 0x46 &&
                    data[8] == 0x57 && data[9] == 0x45 && data[10] == 0x42 && data[11] == 0x50)
                    return "image/webp";
            }

            return "image/jpeg";
        }
    }
}
