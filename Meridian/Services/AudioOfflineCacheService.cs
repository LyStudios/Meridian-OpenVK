using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Meridian.Domain;
using Meridian.Model;
using Newtonsoft.Json;
using SQLite;

namespace Meridian.Services
{
    /// <summary>
    /// Manages SQLite-indexed offline playback for downloaded tracks (O(1) single-row upsert/lookup at any library size)
    /// and a small rolling next-track preload cache in Temp.
    /// </summary>
    public static class AudioOfflineCacheService
    {
        private const string DbFileName = "music.library";
        private const string LegacyJsonFileName = "downloads_index.json";
        private const int MaxPreloadedFiles = 2;

        private static readonly object DbLock = new object();
        private static readonly object PreloadLock = new object();
        private static readonly HttpClient PreloadHttpClient = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(45)
        };

        private static SQLiteConnection _db;
        private static bool _dbInitialized;
        private static readonly Dictionary<string, string> _preloadedFiles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Queue<string> _preloadOrder = new Queue<string>();
        private static string _activePreloadKey;

        private static string DbFilePath => Path.Combine(App.Root, DbFileName);
        private static string LegacyJsonPath => Path.Combine(App.Root, LegacyJsonFileName);
        private static string PreloadDirectory => Path.Combine(Path.GetTempPath(), "MeridianOpenVK_Preload");

        public static string GetTrackKey(Audio audio)
        {
            if (audio == null)
                return null;

            if (audio is VkAudio vkAudio && vkAudio.OwnerId != 0 && !string.IsNullOrWhiteSpace(vkAudio.Id))
                return string.Format("id:{0}_{1}", vkAudio.OwnerId, vkAudio.Id);

            if (!string.IsNullOrWhiteSpace(audio.Id))
                return "id:" + audio.Id;

            return GetMetaKey(audio);
        }

        public static string GetMetaKey(Audio audio)
        {
            if (audio == null)
                return null;

            var artist = (audio.Artist ?? string.Empty).Trim().ToLowerInvariant();
            var title = (audio.Title ?? string.Empty).Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(artist) && string.IsNullOrEmpty(title))
                return null;

            return "meta:" + artist + "|" + title;
        }

        public static void RegisterDownload(Audio audio, string localFilePath)
        {
            if (audio == null || string.IsNullOrWhiteSpace(localFilePath))
                return;

            try
            {
                var fullPath = Path.GetFullPath(localFilePath);
                if (!File.Exists(fullPath))
                    return;

                var trackKey = GetTrackKey(audio);
                var metaKey = GetMetaKey(audio);
                if (string.IsNullOrEmpty(trackKey))
                    trackKey = metaKey;
                if (string.IsNullOrEmpty(trackKey))
                    return;

                lock (DbLock)
                {
                    var db = EnsureDbLocked();
                    if (db == null)
                        return;

                    db.InsertOrReplace(new DownloadedTrackRecord
                    {
                        TrackKey = trackKey,
                        MetaKey = metaKey ?? trackKey,
                        FilePath = fullPath,
                        UpdatedAtUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
                    });
                }
            }
            catch (Exception ex)
            {
                LoggingService.Log(ex);
            }
        }

        public static string TryGetDownloadedPath(Audio audio)
        {
            if (audio == null || audio is LocalAudio)
                return null;

            var trackKey = GetTrackKey(audio);
            var metaKey = GetMetaKey(audio);
            if (string.IsNullOrEmpty(trackKey) && string.IsNullOrEmpty(metaKey))
                return null;

            lock (DbLock)
            {
                var db = EnsureDbLocked();
                if (db == null)
                    return null;

                DownloadedTrackRecord record = null;
                try
                {
                    if (!string.IsNullOrEmpty(trackKey))
                        record = db.Find<DownloadedTrackRecord>(trackKey);

                    if (record == null && !string.IsNullOrEmpty(metaKey))
                        record = db.Table<DownloadedTrackRecord>().FirstOrDefault(r => r.MetaKey == metaKey);
                }
                catch (Exception ex)
                {
                    LoggingService.Log(ex);
                    return null;
                }

                if (record == null)
                    return null;

                if (!string.IsNullOrWhiteSpace(record.FilePath) && File.Exists(record.FilePath))
                {
                    try
                    {
                        if (new FileInfo(record.FilePath).Length > 0)
                            return record.FilePath;
                    }
                    catch
                    {
                        // Ignore file access error
                    }
                }

                // Prune stale row if the user deleted/moved the file
                try
                {
                    db.Delete<DownloadedTrackRecord>(record.TrackKey);
                }
                catch
                {
                    // Ignore delete error
                }
            }

            return null;
        }

        public static string TryGetPreloadedPath(Audio audio)
        {
            if (audio == null || audio is LocalAudio)
                return null;

            var key = GetTrackKey(audio);
            var metaKey = GetMetaKey(audio);

            lock (PreloadLock)
            {
                foreach (var candidateKey in new[] { key, metaKey })
                {
                    if (string.IsNullOrEmpty(candidateKey))
                        continue;

                    if (_preloadedFiles.TryGetValue(candidateKey, out var path))
                    {
                        if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
                        {
                            try
                            {
                                if (new FileInfo(path).Length > 0)
                                    return path;
                            }
                            catch
                            {
                                // Ignore
                            }
                        }

                        _preloadedFiles.Remove(candidateKey);
                    }
                }
            }

            return null;
        }

        public static async Task PreloadTrackAsync(Audio track, CancellationToken token = default(CancellationToken))
        {
            if (track == null || track is LocalAudio)
                return;

            if (TryGetDownloadedPath(track) != null || TryGetPreloadedPath(track) != null)
                return;

            var key = GetTrackKey(track);
            if (string.IsNullOrEmpty(key))
                return;

            lock (PreloadLock)
            {
                if (string.Equals(_activePreloadKey, key, StringComparison.OrdinalIgnoreCase))
                    return;
                _activePreloadKey = key;
            }

            string partPath = null;
            try
            {
                var sourceUrl = track.Source;
                if (string.IsNullOrWhiteSpace(sourceUrl))
                {
                    var resolved = await DataService.GetAudioByArtistAndTitle(track.Artist, track.Title).ConfigureAwait(false);
                    if (resolved != null && !string.IsNullOrWhiteSpace(resolved.Source))
                    {
                        sourceUrl = resolved.Source;
                        track.Source = sourceUrl;
                        if (track is VkAudio targetVk)
                        {
                            if (string.IsNullOrWhiteSpace(targetVk.Id))
                                targetVk.Id = resolved.Id;
                            if (targetVk.OwnerId == 0)
                                targetVk.OwnerId = resolved.OwnerId;
                            if (targetVk.AlbumCover == null)
                                targetVk.AlbumCover = resolved.AlbumCover;
                        }
                    }
                }

                // Also warm artwork cache in background
                if (Settings.Instance.DownloadAlbumArt && track.AlbumCover == null)
                {
                    _ = Task.Run(async () =>
                    {
                        try
                        {
                            await DataService.GetTrackImage(track.Artist, track.Title).ConfigureAwait(false);
                        }
                        catch
                        {
                            // Best-effort artwork warm-up
                        }
                    });
                }

                if (string.IsNullOrWhiteSpace(sourceUrl) || token.IsCancellationRequested)
                    return;

                if (!Uri.TryCreate(sourceUrl, UriKind.Absolute, out var sourceUri) ||
                    (sourceUri.Scheme != Uri.UriSchemeHttp && sourceUri.Scheme != Uri.UriSchemeHttps))
                {
                    return;
                }

                Directory.CreateDirectory(PreloadDirectory);

                var extension = GetSafeExtension(sourceUri);
                var fileHash = ComputeHash(key);
                var finalPath = Path.Combine(PreloadDirectory, fileHash + extension);
                partPath = finalPath + ".part";

                using (var response = await PreloadHttpClient.GetAsync(sourceUri, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false))
                {
                    if (!response.IsSuccessStatusCode)
                        return;

                    using (var input = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using (var output = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None, 65536, useAsync: true))
                    {
                        var buffer = new byte[65536];
                        int read;
                        while ((read = await input.ReadAsync(buffer, 0, buffer.Length, token).ConfigureAwait(false)) > 0)
                        {
                            await output.WriteAsync(buffer, 0, read, token).ConfigureAwait(false);
                        }
                    }
                }

                if (token.IsCancellationRequested)
                {
                    TryDeleteFile(partPath);
                    return;
                }

                if (File.Exists(finalPath))
                    TryDeleteFile(finalPath);

                File.Move(partPath, finalPath);
                partPath = null;

                var metaKey = GetMetaKey(track);
                lock (PreloadLock)
                {
                    _preloadedFiles[key] = finalPath;
                    if (!string.IsNullOrEmpty(metaKey))
                        _preloadedFiles[metaKey] = finalPath;

                    _preloadOrder.Enqueue(key);
                    PrunePreloadCacheLocked(finalPath);
                }
            }
            catch (OperationCanceledException)
            {
                TryDeleteFile(partPath);
            }
            catch
            {
                TryDeleteFile(partPath);
            }
            finally
            {
                lock (PreloadLock)
                {
                    if (string.Equals(_activePreloadKey, key, StringComparison.OrdinalIgnoreCase))
                        _activePreloadKey = null;
                }
            }
        }

        public static void CleanupPreloadCache()
        {
            lock (PreloadLock)
            {
                _preloadedFiles.Clear();
                _preloadOrder.Clear();
                _activePreloadKey = null;
            }

            lock (DbLock)
            {
                if (_db != null)
                {
                    try
                    {
                        _db.Close();
                        _db.Dispose();
                    }
                    catch
                    {
                        // Ignore close errors
                    }

                    _db = null;
                    _dbInitialized = false;
                }
            }

            try
            {
                if (Directory.Exists(PreloadDirectory))
                    Directory.Delete(PreloadDirectory, true);
            }
            catch
            {
                // Ignore locked files on shutdown
            }
        }

        private static SQLiteConnection EnsureDbLocked()
        {
            if (_dbInitialized && _db != null)
                return _db;

            try
            {
                _db = new SQLiteConnection(DbFilePath, SQLiteOpenFlags.ReadWrite | SQLiteOpenFlags.Create | SQLiteOpenFlags.FullMutex);
                try
                {
                    _db.ExecuteScalar<string>("PRAGMA journal_mode=WAL;");
                }
                catch
                {
                    // Fallback to default journal mode if WAL unavailable on network drives
                }

                _db.CreateTable<DownloadedTrackRecord>();
                _dbInitialized = true;

                MigrateLegacyJsonLocked(_db);
                return _db;
            }
            catch (Exception ex)
            {
                LoggingService.Log(ex);
                return null;
            }
        }

        private static void MigrateLegacyJsonLocked(SQLiteConnection db)
        {
            try
            {
                if (!File.Exists(LegacyJsonPath))
                    return;

                var json = File.ReadAllText(LegacyJsonPath);
                if (!string.IsNullOrWhiteSpace(json))
                {
                    var legacy = JsonConvert.DeserializeObject<Dictionary<string, string>>(json);
                    if (legacy != null && legacy.Count > 0)
                    {
                        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                        db.RunInTransaction(() =>
                        {
                            foreach (var kv in legacy)
                            {
                                if (string.IsNullOrWhiteSpace(kv.Key) || string.IsNullOrWhiteSpace(kv.Value))
                                    continue;

                                db.InsertOrReplace(new DownloadedTrackRecord
                                {
                                    TrackKey = kv.Key,
                                    MetaKey = kv.Key.StartsWith("meta:", StringComparison.OrdinalIgnoreCase) ? kv.Key : string.Empty,
                                    FilePath = kv.Value,
                                    UpdatedAtUtc = now
                                });
                            }
                        });
                    }
                }

                TryDeleteFile(LegacyJsonPath);
            }
            catch (Exception ex)
            {
                LoggingService.Log(ex);
            }
        }

        private static void PrunePreloadCacheLocked(string keepPath)
        {
            while (_preloadOrder.Count > MaxPreloadedFiles)
            {
                var oldestKey = _preloadOrder.Dequeue();
                if (_preloadedFiles.TryGetValue(oldestKey, out var oldPath))
                {
                    _preloadedFiles.Remove(oldestKey);

                    var staleAliases = _preloadedFiles
                        .Where(kv => string.Equals(kv.Value, oldPath, StringComparison.OrdinalIgnoreCase))
                        .Select(kv => kv.Key)
                        .ToList();
                    foreach (var alias in staleAliases)
                        _preloadedFiles.Remove(alias);

                    if (!string.Equals(oldPath, keepPath, StringComparison.OrdinalIgnoreCase))
                        TryDeleteFile(oldPath);
                }
            }
        }

        private static string GetSafeExtension(Uri uri)
        {
            var ext = Path.GetExtension(uri.AbsolutePath);
            if (!string.IsNullOrWhiteSpace(ext) &&
                (ext.Equals(".mp3", StringComparison.OrdinalIgnoreCase) ||
                 ext.Equals(".m4a", StringComparison.OrdinalIgnoreCase) ||
                 ext.Equals(".ogg", StringComparison.OrdinalIgnoreCase) ||
                 ext.Equals(".flac", StringComparison.OrdinalIgnoreCase) ||
                 ext.Equals(".wav", StringComparison.OrdinalIgnoreCase)))
            {
                return ext.ToLowerInvariant();
            }

            return ".mp3";
        }

        private static string ComputeHash(string input)
        {
            using (var sha = SHA256.Create())
            {
                var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(input));
                var sb = new StringBuilder(16);
                for (int i = 0; i < 8; i++)
                    sb.Append(bytes[i].ToString("x2"));
                return sb.ToString();
            }
        }

        private static void TryDeleteFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return;

            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch
            {
                // File may currently be playing
            }
        }
    }
}
