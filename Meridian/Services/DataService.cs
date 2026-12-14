using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using DeezerLib;
using DeezerLib.Data;
using LastFmLib;
using Meridian.Domain;
using Meridian.Extensions;
using Meridian.Helpers;
using Meridian.Model;
using Meridian.Resources.Localization;
using Meridian.ViewModel;
using OpenVkNetApi;
using OpenVkNetApi.Models;
using OpenVkNetApi.Models.Attachments;
using OpenVkNetApi.Models.Enums;
using OpenVkNetApi.Models.RequestParameters.Audio;
using OpenVkNetApi.Models.RequestParameters.Friends;
using OpenVkNetApi.Models.RequestParameters.Groups;
using OpenVkNetApi.Models.RequestParameters.Newsfeed;
using OpenVkNetApi.Models.RequestParameters.Users;
using OpenVkNetApi.Models.RequestParameters.Wall;
using OpenVkNetApi.Utils;
using DateTimeConverter = Meridian.Helpers.DateTimeConverter;
using VkAudio = Meridian.Model.VkAudio;

namespace Meridian.Services
{
    public static class DataService
    {
        private static OpenVkApi Api => ViewModelLocator.Vkontakte;
        private static LastFm LastFm => ViewModelLocator.LastFm;
        private static Deezer Deezer => ViewModelLocator.Deezer;
        private static readonly HttpClient DownloadHttpClient = CreateDownloadHttpClient();
        private static readonly ConcurrentDictionary<string, Uri> ArtistImageCache = new ConcurrentDictionary<string, Uri>(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<string, Uri> TrackImageCache = new ConcurrentDictionary<string, Uri>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, int> TagToGenreMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "rock", 1 },
            { "hard rock", 1 },
            { "pop", 2 },
            { "russian pop", 2 },
            { "rap", 3 },
            { "hip-hop", 3 },
            { "rap & hip-hop", 3 },
            { "russian rap", 3 },
            { "rap core", 3 },
            { "easy listening", 4 },
            { "house", 5 },
            { "dance", 5 },
            { "house & dance", 5 },
            { "instrumental", 6 },
            { "metal", 7 },
            { "hardcore", 7 },
            { "dubstep", 8 },
            { "drum & bass", 10 },
            { "trance", 11 },
            { "chanson", 12 },
            { "ethnic", 13 },
            { "folk", 14 },
            { "acoustic", 14 },
            { "acoustic & vocal", 14 },
            { "reggae", 15 },
            { "classic", 16 },
            { "classical", 16 },
            { "indie pop", 17 },
            { "indie rock", 17 },
            { "other", 18 },
            { "speech", 19 },
            { "alternative", 21 },
            { "grunge", 21 },
            { "punk", 21 },
            { "electronic", 22 },
            { "electropop & disco", 22 },
            { "ambient", 22 },
            { "industrial", 22 },
            { "trip-hop", 22 },
            { "jazz", 1001 },
            { "blues", 1001 },
            { "jazz & blues", 1001 },
            { "soul", 1001 },
            { "funk", 1001 },
            { "r&b", 1001 }
        };

        public static void ClearArtworkCache()
        {
            ArtistImageCache.Clear();
            TrackImageCache.Clear();
        }

        private static HttpClient CreateDownloadHttpClient()
        {
            var client = new HttpClient
            {
                Timeout = TimeSpan.FromMinutes(10)
            };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Meridian-OpenVK/5.6");
            return client;
        }

        private const UserFields DefaultUserFields =
            UserFields.Photo50 | UserFields.Photo100 | UserFields.Photo200 | UserFields.Photo400Orig | UserFields.PhotoMax | UserFields.ScreenName;

        private const GroupFields DefaultGroupFields =
            GroupFields.Photo50 | GroupFields.Photo100 | GroupFields.Photo200 | GroupFields.Photo400Orig | GroupFields.PhotoMax | GroupFields.IsAdmin | GroupFields.ScreenName;

        public static bool IsInvalidTokenError(OvkApiException ex)
        {
            return ex != null && (ex.ErrorCode == 5 || string.Equals(ex.OAuthError, "invalid_token", StringComparison.OrdinalIgnoreCase));
        }

        public static bool IsAccessDeniedError(OvkApiException ex)
        {
            return ex != null && (ex.ErrorCode == 7 || ex.ErrorCode == 15 || ex.ErrorCode == 201);
        }

        public static bool IsTwoFactorRequiredError(OvkApiException ex)
        {
            if (ex == null)
                return false;

            return string.Equals(ex.OAuthError, "need_validation", StringComparison.OrdinalIgnoreCase)
                || !string.IsNullOrWhiteSpace(ex.ValidationType)
                || ex.ErrorCode == 17;
        }

        public static async Task<OvkUser> GetUserInfo()
        {
            try
            {
                var userId = Settings.Instance.AccessToken?.UserId ?? 0;

                if (userId > 0)
                {
                    var users = await Api.Users.GetAsync(new UsersGetParams
                    {
                        UserIds = userId.ToString(),
                        Fields = DefaultUserFields
                    });

                    if (users != null && users.Count > 0)
                        return users[0].ToOvkUser(Api);
                }

                var profile = await Api.Account.GetProfileInfoAsync();
                if (profile != null)
                {
                    if (Settings.Instance.AccessToken != null && Settings.Instance.AccessToken.UserId == 0 && profile.Id > 0)
                    {
                        Settings.Instance.AccessToken.UserId = profile.Id;
                        Settings.Instance.Save();
                    }

                    if (profile.Id > 0)
                    {
                        var users = await Api.Users.GetAsync(new UsersGetParams
                        {
                            UserIds = profile.Id.ToString(),
                            Fields = DefaultUserFields
                        });

                        if (users != null && users.Count > 0)
                            return users[0].ToOvkUser(Api);
                    }

                    return profile.ToOvkUser(Api);
                }
            }
            catch (OvkApiException ex) when (IsInvalidTokenError(ex))
            {
                LoggingService.Log(ex);
                AccountManager.LogOutVk();
            }

            return null;
        }

        public static async Task<ItemsResponse<OvkAudioAlbum>> GetUserAlbums(long ownerId = 0, int count = 0, int offset = 0)
        {
            try
            {
                var resolvedOwnerId = ownerId != 0 ? (int)ownerId : (int)(Settings.Instance.AccessToken?.UserId ?? 0);
                var response = await Api.Audio.GetAlbumsAsync(new AudioGetAlbumsParams
                {
                    OwnerId = resolvedOwnerId,
                    Count = count > 0 ? count : 100,
                    Offset = Math.Max(0, offset)
                });

                if (response?.Items != null)
                {
                    var albums = response.Items.Select(a => a.ToAlbum(Api)).Where(a => a != null).ToList();
                    return new ItemsResponse<OvkAudioAlbum>(albums, response.Count);
                }
            }
            catch (OvkApiException ex) when (IsInvalidTokenError(ex))
            {
                LoggingService.Log(ex);
                AccountManager.LogOutVk();
            }

            return ItemsResponse<OvkAudioAlbum>.Empty;
        }

        public static async Task<List<OvkAudioAlbum>> GetAllUserAlbumsAsync(long ownerId = 0, CancellationToken token = default(CancellationToken))
        {
            const int pageSize = 100;
            var allAlbums = new List<OvkAudioAlbum>();
            var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int offset = 0;
            bool serverReportedTotal = false;
            int requestCount = 0;

            try
            {
                var resolvedOwnerId = ownerId != 0 ? (int)ownerId : (int)(Settings.Instance.AccessToken?.UserId ?? 0);

                while (!token.IsCancellationRequested)
                {
                    var response = await Api.Audio.GetAlbumsAsync(new AudioGetAlbumsParams
                    {
                        OwnerId = resolvedOwnerId,
                        Count = pageSize,
                        Offset = offset
                    });

                    var rawItems = response?.Items;
                    if (rawItems == null || rawItems.Count == 0)
                        break;

                    if (response.Count > rawItems.Count)
                        serverReportedTotal = true;

                    int addedOnPage = 0;
                    foreach (var raw in rawItems)
                    {
                        var album = raw.ToAlbum(Api);
                        if (album == null)
                            continue;

                        var key = string.Format("{0}_{1}", album.OwnerId, album.Id);
                        if (seenKeys.Add(key))
                        {
                            allAlbums.Add(album);
                            addedOnPage++;
                        }
                    }

                    offset += rawItems.Count;

                    if (addedOnPage == 0)
                        break;

                    if (serverReportedTotal && response.Count > 0 && offset >= response.Count)
                        break;

                    if (response.Count > 0 && response.Count < 50 && offset >= response.Count)
                        break;

                    requestCount++;
                    if (requestCount % 3 == 0)
                        await Task.Delay(150, token);
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (OvkApiException ex) when (IsInvalidTokenError(ex))
            {
                LoggingService.Log(ex);
                AccountManager.LogOutVk();
            }

            return allAlbums;
        }

        public static async Task<ItemsResponse<VkAudio>> GetUserTracks(int count = 0, int offset = 0, long albumId = 0, long ownerId = 0)
        {
            try
            {
                var resolvedOwnerId = ownerId != 0 ? (int)ownerId : (int)(Settings.Instance.AccessToken?.UserId ?? 0);
                var resolvedAlbumId = albumId > 0 ? (int)albumId : 0;

                var response = await Api.Audio.GetAsync(new AudioGetParams
                {
                    OwnerId = resolvedOwnerId,
                    AlbumId = resolvedAlbumId,
                    Count = count > 0 ? count : 500,
                    Offset = Math.Max(0, offset)
                });

                if (response?.Items != null)
                {
                    var validTracks = RemoveCorruptedTracks(response.Items.Select(i => i.ToAudio(Api))).ToList();
                    return new ItemsResponse<VkAudio>(validTracks, response.Count);
                }
            }
            catch (OvkApiException ex) when (IsInvalidTokenError(ex))
            {
                LoggingService.Log(ex);
                AccountManager.LogOutVk();
            }

            return ItemsResponse<VkAudio>.Empty;
        }

        public static async Task<List<VkAudio>> GetAllUserTracksAsync(
            long albumId = 0,
            long ownerId = 0,
            CancellationToken token = default(CancellationToken),
            Action<List<VkAudio>> onPageLoaded = null)
        {
            const int pageSize = 500;
            var allTracks = new List<VkAudio>();
            var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int offset = 0;
            bool serverReportedTotal = false;
            int requestCount = 0;

            try
            {
                var resolvedOwnerId = ownerId != 0 ? (int)ownerId : (int)(Settings.Instance.AccessToken?.UserId ?? 0);
                var resolvedAlbumId = albumId > 0 ? (int)albumId : 0;

                while (!token.IsCancellationRequested)
                {
                    var response = await Api.Audio.GetAsync(new AudioGetParams
                    {
                        OwnerId = resolvedOwnerId,
                        AlbumId = resolvedAlbumId,
                        Count = pageSize,
                        Offset = offset
                    });

                    var rawItems = response?.Items;
                    if (rawItems == null || rawItems.Count == 0)
                        break;

                    if (response.Count > rawItems.Count)
                        serverReportedTotal = true;

                    var validPage = RemoveCorruptedTracks(rawItems.Select(i => i.ToAudio(Api))).ToList();
                    var pageAdded = new List<VkAudio>(validPage.Count);

                    foreach (var track in validPage)
                    {
                        var key = string.Format("{0}_{1}_{2}", track.OwnerId, track.Id, track.Source);
                        if (seenKeys.Add(key))
                        {
                            allTracks.Add(track);
                            pageAdded.Add(track);
                        }
                    }

                    if (pageAdded.Count > 0 && !token.IsCancellationRequested)
                        onPageLoaded?.Invoke(pageAdded);

                    offset += rawItems.Count;

                    if (pageAdded.Count == 0)
                        break;

                    if (serverReportedTotal && response.Count > 0 && offset >= response.Count)
                        break;

                    if (response.Count > 0 && response.Count < 50 && offset >= response.Count)
                        break;

                    requestCount++;
                    if (requestCount % 3 == 0)
                        await Task.Delay(150, token);
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (OvkApiException ex) when (IsInvalidTokenError(ex))
            {
                LoggingService.Log(ex);
                AccountManager.LogOutVk();
            }

            return allTracks;
        }

        public static async Task<ItemsResponse<VkAudio>> GetPopularTracks(int genreId = 0, bool foreignOnly = false, int count = 0, int offset = 0)
        {
            var response = await Api.Audio.GetPopularAsync(new AudioListRequestParams
            {
                GenreId = genreId > 0 ? (int?)genreId : null,
                Count = count > 0 ? count : 100,
                Offset = Math.Max(0, offset)
            });

            if (response?.Items != null)
            {
                var tracks = RemoveCorruptedTracks(response.Items.Select(i => i.ToAudio(Api))).ToList();
                return new ItemsResponse<VkAudio>(tracks, response.Count);
            }

            return ItemsResponse<VkAudio>.Empty;
        }

        public static async Task<List<VkAudio>> GetAllPopularTracksAsync(
            int genreId = 0,
            bool foreignOnly = false,
            CancellationToken token = default(CancellationToken),
            Action<List<VkAudio>> onPageLoaded = null)
        {
            const int pageSize = 200;
            var allTracks = new List<VkAudio>();
            var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int offset = 0;
            bool serverReportedTotal = false;
            int requestCount = 0;

            try
            {
                while (!token.IsCancellationRequested)
                {
                    var response = await Api.Audio.GetPopularAsync(new AudioListRequestParams
                    {
                        GenreId = genreId > 0 ? (int?)genreId : null,
                        Count = pageSize,
                        Offset = offset
                    });

                    var rawItems = response?.Items;
                    if (rawItems == null || rawItems.Count == 0)
                        break;

                    if (response.Count > rawItems.Count)
                        serverReportedTotal = true;

                    var validPage = RemoveCorruptedTracks(rawItems.Select(i => i.ToAudio(Api))).ToList();
                    var pageAdded = new List<VkAudio>(validPage.Count);

                    foreach (var track in validPage)
                    {
                        var key = string.Format("{0}_{1}_{2}", track.OwnerId, track.Id, track.Source);
                        if (seenKeys.Add(key))
                        {
                            allTracks.Add(track);
                            pageAdded.Add(track);
                        }
                    }

                    if (pageAdded.Count > 0 && !token.IsCancellationRequested)
                        onPageLoaded?.Invoke(pageAdded);

                    offset += rawItems.Count;

                    if (pageAdded.Count == 0)
                        break;

                    if (serverReportedTotal && response.Count > 0 && offset >= response.Count)
                        break;

                    if (response.Count > 0 && response.Count < 50 && offset >= response.Count)
                        break;

                    requestCount++;
                    if (requestCount % 3 == 0)
                        await Task.Delay(150, token);
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (OvkApiException ex) when (IsInvalidTokenError(ex))
            {
                LoggingService.Log(ex);
                AccountManager.LogOutVk();
            }

            return allTracks;
        }

        public static async Task<ItemsResponse<OvkUser>> GetFriends(int count = 0, int offset = 0, long userId = 0, string fields = null)
        {
            var resolvedUserId = userId != 0 ? (int)userId : (int)(Settings.Instance.AccessToken?.UserId ?? 0);
            var response = await Api.Friends.GetAsync(new FriendsGetParams
            {
                UserId = resolvedUserId,
                Fields = DefaultUserFields,
                Count = count > 0 ? count : 500,
                Offset = Math.Max(0, offset)
            });

            if (response?.Items != null)
            {
                var users = response.Items.Select(u => u.ToOvkUser(Api)).Where(u => u != null).ToList();
                return new ItemsResponse<OvkUser>(users, response.Count);
            }

            return ItemsResponse<OvkUser>.Empty;
        }

        public static async Task<ItemsResponse<OvkUser>> GetSubscriptions(int count = 0, int offset = 0, string fields = null)
        {
            var response = await Api.Friends.GetRequestsAsync(new FriendsGetRequestsParams
            {
                Out = true,
                Extended = true,
                Fields = DefaultUserFields,
                Count = count > 0 ? count : 500,
                Offset = Math.Max(0, offset)
            });

            if (response?.Items != null)
            {
                var users = response.Items.Select(u => u.ToOvkUser(Api)).Where(u => u != null).ToList();
                return new ItemsResponse<OvkUser>(users, response.Count);
            }

            return ItemsResponse<OvkUser>.Empty;
        }

        public static async Task<ItemsResponse<OvkGroup>> GetSocieties(int count = 0, int offset = 0, long userId = 0, string fields = null, string filter = null)
        {
            var resolvedUserId = userId != 0 ? (int)userId : (int)(Settings.Instance.AccessToken?.UserId ?? 0);
            var response = await Api.Groups.GetAsync(new GroupsGetParams
            {
                UserId = resolvedUserId,
                Extended = true,
                Filter = filter,
                Fields = DefaultGroupFields,
                Count = count > 0 ? count : 500,
                Offset = Math.Max(0, offset)
            });

            if (response?.Items != null)
            {
                var groups = response.Items.Select(g => g.ToOvkGroup(Api)).Where(g => g != null).ToList();
                return new ItemsResponse<OvkGroup>(groups, response.Count);
            }

            return ItemsResponse<OvkGroup>.Empty;
        }

        public static async Task<List<VkAudio>> GetRecommendations(int count = 0, int offset = 0)
        {
            var vkAudios = await Api.Audio.GetRecommendationsAsync();
            if (vkAudios?.Items != null)
            {
                return RemoveCorruptedTracks(vkAudios.Items.Select(a => a.ToAudio(Api))).ToList();
            }

            return new List<VkAudio>();
        }

        private static string ExtractPrimaryArtist(string artist)
        {
            if (string.IsNullOrWhiteSpace(artist))
                return string.Empty;

            var trimmed = artist.Trim();
            if (trimmed.Contains(", ") ||
                trimmed.Contains(" feat. ", StringComparison.OrdinalIgnoreCase) ||
                trimmed.Contains(" feat ", StringComparison.OrdinalIgnoreCase) ||
                trimmed.Contains(" ft. ", StringComparison.OrdinalIgnoreCase))
            {
                var parts = trimmed.Split(new[] { ", ", " feat. ", " feat ", " ft. ", " Feat. ", " Feat ", " Ft. " }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length > 0)
                    return parts[0].Trim();
            }

            return trimmed;
        }

        private static OvkArtist ToOvkArtist(DeezerArtist artist)
        {
            if (artist == null)
                return null;

            return new OvkArtist
            {
                DeezerId = artist.Id,
                Name = artist.Name ?? string.Empty,
                ImageUrl = artist.PictureMedium ?? artist.PictureBig ?? artist.Picture,
                ImageLargeUrl = artist.PictureXl ?? artist.PictureBig ?? artist.PictureMedium ?? artist.Picture
            };
        }

        private static OvkAudioAlbum ToOvkAlbum(DeezerAlbum album)
        {
            if (album == null)
                return null;

            var artistName = album.Artist?.Name ?? string.Empty;
            return new OvkAudioAlbum
            {
                DeezerId = album.Id,
                DeezerArtistId = album.Artist?.Id,
                Title = album.Title ?? string.Empty,
                Artist = artistName,
                Description = artistName,
                Count = album.NumberOfTracks,
                CoverUrl = album.CoverBig ?? album.CoverMedium ?? album.CoverXl ?? album.CoverSmall
            };
        }

        private static VkAudio ToVkAudio(DeezerTrack track, string fallbackCoverUrl = null)
        {
            if (track == null)
                return null;

            var audio = new VkAudio
            {
                Title = track.Title ?? string.Empty,
                Artist = track.Artist?.Name ?? string.Empty,
                Duration = TimeSpan.FromSeconds(track.Duration),
                Order = track.TrackPosition
            };

            var coverRaw = track.Album?.CoverBig ?? track.Album?.CoverMedium ?? fallbackCoverUrl;
            if (!string.IsNullOrWhiteSpace(coverRaw) && Uri.TryCreate(coverRaw, UriKind.Absolute, out var coverUri))
                audio.AlbumCover = coverUri;

            return audio;
        }

        public static async Task<Uri> GetArtistImage(string artist, bool big)
        {
            var primaryArtist = ExtractPrimaryArtist(artist);
            if (string.IsNullOrWhiteSpace(primaryArtist))
                return null;

            var cacheKey = primaryArtist + (big ? "|big" : "|med");
            if (ArtistImageCache.TryGetValue(cacheKey, out var cached))
                return cached;

            Uri resolvedUri = null;
            try
            {
                // 1. Try Deezer first for real high-res artist photography
                try
                {
                    var deezerArtists = await Deezer.SearchArtists(primaryArtist, 5);
                    if (deezerArtists != null && deezerArtists.Count > 0)
                    {
                        var match = deezerArtists.FirstOrDefault(a =>
                            string.Equals(a.Name, primaryArtist, StringComparison.OrdinalIgnoreCase))
                            ?? deezerArtists[0];

                        var url = big
                            ? (match.PictureXl ?? match.PictureBig ?? match.PictureMedium)
                            : (match.PictureBig ?? match.PictureMedium ?? match.PictureXl);

                        if (!string.IsNullOrWhiteSpace(url) && Uri.TryCreate(url, UriKind.Absolute, out var deezerUri))
                            resolvedUri = deezerUri;
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine("Deezer artist image lookup skipped: " + ex.Message);
                }

                // 2. Fallback to OpenVK track/album covers
                if (resolvedUri == null)
                {
                    var tracks = await GetArtistTopTracksFromOpenVk(primaryArtist, 20);
                    if (tracks != null)
                    {
                        var exactCover = tracks.FirstOrDefault(t =>
                            t.AlbumCover != null &&
                            string.Equals(ExtractPrimaryArtist(t.Artist), primaryArtist, StringComparison.OrdinalIgnoreCase))?.AlbumCover;

                        resolvedUri = exactCover ?? tracks.FirstOrDefault(t => t.AlbumCover != null)?.AlbumCover;
                    }
                }

                if (resolvedUri == null)
                {
                    var albums = await SearchOpenVkAlbums(primaryArtist, 10);
                    if (albums != null)
                    {
                        var matchedAlbum = albums.FirstOrDefault(a =>
                            !string.IsNullOrWhiteSpace(a.CoverUrl) &&
                            ((a.Title != null && a.Title.IndexOf(primaryArtist, StringComparison.OrdinalIgnoreCase) >= 0) ||
                             (a.Description != null && a.Description.IndexOf(primaryArtist, StringComparison.OrdinalIgnoreCase) >= 0)));

                        if (matchedAlbum != null && Uri.TryCreate(matchedAlbum.CoverUrl, UriKind.Absolute, out var albumUri))
                            resolvedUri = albumUri;
                    }
                }
            }
            catch (Exception ex)
            {
                LoggingService.Log(ex);
            }

            ArtistImageCache[cacheKey] = resolvedUri;
            return resolvedUri;
        }

        public static async Task<Uri> GetTrackImage(string artist, string title)
        {
            if (string.IsNullOrWhiteSpace(artist) || string.IsNullOrWhiteSpace(title))
                return null;

            var cacheKey = artist.Trim() + "\0" + title.Trim();
            if (TrackImageCache.TryGetValue(cacheKey, out var cached))
                return cached;

            Uri resolvedUri = null;
            try
            {
                // 1. Try Deezer for official track/album cover
                try
                {
                    var deezerTracks = await Deezer.SearchTracks(artist + " " + title, 5);
                    if (deezerTracks != null && deezerTracks.Count > 0)
                    {
                        var match = deezerTracks.FirstOrDefault(t =>
                            string.Equals(t.Title, title, StringComparison.OrdinalIgnoreCase) &&
                            string.Equals(t.Artist?.Name, artist, StringComparison.OrdinalIgnoreCase))
                            ?? deezerTracks.FirstOrDefault(t => string.Equals(t.Title, title, StringComparison.OrdinalIgnoreCase))
                            ?? deezerTracks[0];

                        var cover = match.Album?.CoverBig ?? match.Album?.CoverMedium ?? match.Album?.CoverXl;
                        if (!string.IsNullOrWhiteSpace(cover) && Uri.TryCreate(cover, UriKind.Absolute, out var deezerUri))
                            resolvedUri = deezerUri;
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine("Deezer track cover lookup skipped: " + ex.Message);
                }

                // 2. Fallback to OpenVK
                if (resolvedUri == null)
                {
                    var audios = await SearchAudio(artist + " - " + title, 10, 0);
                    if (audios != null && audios.Count > 0)
                    {
                        var exact = audios.FirstOrDefault(x =>
                            x.AlbumCover != null &&
                            string.Equals(x.Title, title, StringComparison.OrdinalIgnoreCase) &&
                            string.Equals(x.Artist, artist, StringComparison.OrdinalIgnoreCase));

                        resolvedUri = exact?.AlbumCover
                            ?? audios.FirstOrDefault(x => x.AlbumCover != null && string.Equals(x.Title, title, StringComparison.OrdinalIgnoreCase))?.AlbumCover;
                    }
                }
            }
            catch (Exception ex)
            {
                LoggingService.Log(ex);
            }

            TrackImageCache[cacheKey] = resolvedUri;
            return resolvedUri;
        }

        public static async Task<List<VkAudio>> GetGenreTracks(int genreId, string fallbackQuery = null, int count = 100)
        {
            if (genreId > 0)
            {
                var popular = await GetPopularTracks(genreId, false, count, 0);
                if (popular?.Items != null && popular.Items.Count > 0)
                    return popular.Items;
            }

            if (!string.IsNullOrWhiteSpace(fallbackQuery))
            {
                var searched = await SearchAudio(fallbackQuery, count, 0);
                if (searched != null && searched.Count > 0)
                    return searched;
            }

            return new List<VkAudio>();
        }

        public static async Task<List<VkAudio>> GetTagTopTracks(string tag, int count = 100)
        {
            if (string.IsNullOrWhiteSpace(tag))
                return new List<VkAudio>();

            if (TagToGenreMap.TryGetValue(tag.Trim(), out var genreId))
            {
                var popular = await GetPopularTracks(genreId, false, count, 0);
                if (popular?.Items != null && popular.Items.Count > 0)
                    return popular.Items;
            }

            var searched = await SearchAudio(tag, count, 0);
            return searched ?? new List<VkAudio>();
        }

        public static async Task<VkAudio> GetAudioByArtistAndTitle(string artist, string title)
        {
            var audios = await SearchAudio(artist + " - " + title, 10, 0);
            if (audios != null && audios.Count > 0)
            {
                var audio = audios.FirstOrDefault(x => String.Equals(x.Title, title, StringComparison.OrdinalIgnoreCase) && String.Equals(x.Artist, artist, StringComparison.OrdinalIgnoreCase));
                if (audio == null)
                    audio = audios.FirstOrDefault(x => String.Equals(x.Title, title, StringComparison.OrdinalIgnoreCase));
                if (audio == null)
                    audio = audios.First();

                return audio;
            }
            else
            {
                bool searchAgain = false;
                if (artist.Contains("(") && artist.Contains(")"))
                {
                    artist = artist.Substring(0, artist.IndexOf("(")) + artist.Substring(artist.LastIndexOf(")") + 1);
                    searchAgain = true;
                }

                if (title.Contains("(") && title.Contains(")"))
                {
                    title = title.Substring(0, title.IndexOf("(")) + title.Substring(title.LastIndexOf(")") + 1);
                    searchAgain = true;
                }

                if (searchAgain)
                    return await GetAudioByArtistAndTitle(artist, title);
            }

            return null;
        }

        public static async Task<List<VkAudio>> SearchAudio(string query, int count = 0, int offset = 0)
        {
            var vkAudios = await Api.Audio.SearchAsync(new AudioSearchParams
            {
                Query = query,
                Count = count > 0 ? count : 100,
                Offset = Math.Max(0, offset),
                Sort = 0
            });

            if (vkAudios?.Items != null)
            {
                return RemoveCorruptedTracks(vkAudios.Items.Select(a => a.ToAudio(Api))).ToList();
            }

            return null;
        }

        private static async Task<List<OvkAudioAlbum>> SearchOpenVkAlbums(string query, int limit = 50, int offset = 0)
        {
            var response = await Api.Audio.SearchAlbumsAsync(new AlbumSearchParams
            {
                Query = query,
                Limit = limit > 0 ? limit : 50,
                Offset = Math.Max(0, offset)
            });

            if (response?.Items != null)
            {
                return response.Items
                    .Select(a => a.ToAlbum(Api))
                    .Where(a => a != null && !string.IsNullOrWhiteSpace(a.Title))
                    .ToList();
            }

            return new List<OvkAudioAlbum>();
        }

        public static async Task<List<OvkAudioAlbum>> SearchAlbums(string query, int limit = 50, int offset = 0)
        {
            if (string.IsNullOrWhiteSpace(query))
                return new List<OvkAudioAlbum>();

            var result = new List<OvkAudioAlbum>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                var ovkAlbums = await SearchOpenVkAlbums(query, limit, offset);
                foreach (var album in ovkAlbums)
                {
                    var key = (album.Title ?? string.Empty).Trim() + "|" + (album.Description ?? string.Empty).Trim();
                    if (seen.Add(key))
                        result.Add(album);
                }
            }
            catch (Exception ex)
            {
                LoggingService.Log(ex);
            }

            try
            {
                var deezerAlbums = await Deezer.SearchAlbums(query, limit > 0 ? limit : 30);
                if (deezerAlbums != null)
                {
                    foreach (var dAlbum in deezerAlbums)
                    {
                        var mapped = ToOvkAlbum(dAlbum);
                        if (mapped == null || string.IsNullOrWhiteSpace(mapped.Title))
                            continue;

                        var key = mapped.Title.Trim() + "|" + (mapped.Artist ?? string.Empty).Trim();
                        if (seen.Add(key))
                            result.Add(mapped);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Deezer album search skipped: " + ex.Message);
            }

            return result;
        }

        public static async Task<List<VkAudio>> GetDeezerAlbumTracks(string deezerAlbumId, string coverUrl = null)
        {
            if (string.IsNullOrWhiteSpace(deezerAlbumId))
                return new List<VkAudio>();

            try
            {
                var tracks = await Deezer.GetAlbumTracks(deezerAlbumId);
                if (tracks != null)
                {
                    var result = new List<VkAudio>(tracks.Count);
                    for (int i = 0; i < tracks.Count; i++)
                    {
                        var mapped = ToVkAudio(tracks[i], coverUrl);
                        if (mapped != null)
                        {
                            if (mapped.Order <= 0)
                                mapped.Order = i + 1;
                            result.Add(mapped);
                        }
                    }

                    return result;
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Deezer album tracks skipped: " + ex.Message);
            }

            return new List<VkAudio>();
        }

        public static async Task<List<OvkArtist>> SearchArtists(string query)
        {
            if (string.IsNullOrWhiteSpace(query))
                return new List<OvkArtist>();

            try
            {
                var deezerArtists = await Deezer.SearchArtists(query, 30);
                if (deezerArtists != null && deezerArtists.Count > 0)
                {
                    return deezerArtists
                        .Select(ToOvkArtist)
                        .Where(a => a != null && !string.IsNullOrWhiteSpace(a.Name))
                        .ToList();
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Deezer artist search skipped: " + ex.Message);
            }

            var response = await Api.Audio.SearchAsync(new AudioSearchParams
            {
                Query = query,
                PerformerOnly = true,
                Count = 100,
                Offset = 0,
                Sort = 2
            });

            var tracks = response?.Items != null
                ? RemoveCorruptedTracks(response.Items.Select(a => a.ToAudio(Api))).ToList()
                : new List<VkAudio>();

            if (tracks.Count == 0)
            {
                var fallback = await SearchAudio(query, 100, 0);
                if (fallback != null)
                {
                    tracks = fallback
                        .Where(t => !string.IsNullOrWhiteSpace(t.Artist) &&
                                    t.Artist.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                        .ToList();
                }
            }

            return tracks
                .Where(t => !string.IsNullOrWhiteSpace(t.Artist))
                .GroupBy(t => t.Artist.Trim(), StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(g => g.Count())
                .Select(g => new OvkArtist
                {
                    Name = g.Key,
                    ImageUrl = g.Select(t => t.AlbumCover?.AbsoluteUri).FirstOrDefault(u => !string.IsNullOrWhiteSpace(u))
                })
                .ToList();
        }

        public static async Task<OvkArtist> GetArtistInfo(string artist)
        {
            if (string.IsNullOrWhiteSpace(artist))
                return null;

            var primary = ExtractPrimaryArtist(artist);

            try
            {
                var deezerArtists = await Deezer.SearchArtists(primary, 5);
                if (deezerArtists != null && deezerArtists.Count > 0)
                {
                    var match = deezerArtists.FirstOrDefault(a =>
                        string.Equals(a.Name, primary, StringComparison.OrdinalIgnoreCase))
                        ?? deezerArtists[0];

                    return ToOvkArtist(match);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Deezer artist info skipped: " + ex.Message);
            }

            var tracks = await GetArtistTopTracksFromOpenVk(primary, 20);
            var cover = tracks?.Select(t => t.AlbumCover?.AbsoluteUri).FirstOrDefault(u => !string.IsNullOrWhiteSpace(u));

            if (tracks != null && tracks.Count > 0)
            {
                var matchedName = tracks
                    .Select(t => t.Artist?.Trim())
                    .FirstOrDefault(a => string.Equals(a, primary, StringComparison.OrdinalIgnoreCase))
                    ?? primary;

                return new OvkArtist
                {
                    Name = matchedName,
                    ImageUrl = cover
                };
            }

            var albums = await SearchOpenVkAlbums(primary, 10);
            if (albums != null && albums.Count > 0)
            {
                return new OvkArtist
                {
                    Name = primary,
                    ImageUrl = albums.Select(a => a.CoverUrl).FirstOrDefault(u => !string.IsNullOrWhiteSpace(u))
                };
            }

            return null;
        }

        public static async Task<List<OvkAudioAlbum>> GetArtistAlbums(string artist, string deezerArtistId = null, int count = 30)
        {
            if (!string.IsNullOrWhiteSpace(deezerArtistId))
            {
                try
                {
                    var deezerAlbums = await Deezer.GetArtistAlbums(deezerArtistId, count > 0 ? count : 30);
                    if (deezerAlbums != null && deezerAlbums.Count > 0)
                    {
                        var mapped = deezerAlbums
                            .Select(a =>
                            {
                                var item = ToOvkAlbum(a);
                                if (item != null && string.IsNullOrWhiteSpace(item.Artist))
                                {
                                    item.Artist = artist;
                                    item.Description = artist;
                                    item.DeezerArtistId = deezerArtistId;
                                }
                                return item;
                            })
                            .Where(a => a != null && !string.IsNullOrWhiteSpace(a.Title))
                            .ToList();

                        if (mapped.Count > 0)
                            return mapped;
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine("Deezer artist albums skipped: " + ex.Message);
                }
            }

            if (string.IsNullOrWhiteSpace(artist))
                return new List<OvkAudioAlbum>();

            return await SearchOpenVkAlbums(ExtractPrimaryArtist(artist), count > 0 ? count : 30);
        }

        public static async Task<List<OvkArtist>> GetRelatedArtists(string deezerArtistId)
        {
            if (string.IsNullOrWhiteSpace(deezerArtistId))
                return new List<OvkArtist>();

            try
            {
                var related = await Deezer.GetArtistRelated(deezerArtistId);
                if (related != null)
                {
                    return related
                        .Select(ToOvkArtist)
                        .Where(a => a != null && !string.IsNullOrWhiteSpace(a.Name))
                        .ToList();
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Deezer related artists skipped: " + ex.Message);
            }

            return new List<OvkArtist>();
        }

        public static async Task<List<VkAudio>> GetArtistTopTracks(string artist, string deezerArtistId = null, int count = 100)
        {
            if (!string.IsNullOrWhiteSpace(deezerArtistId))
            {
                try
                {
                    var deezerTracks = await Deezer.GetArtistTopTracks(deezerArtistId, count > 0 ? count : 50);
                    if (deezerTracks != null && deezerTracks.Count > 0)
                    {
                        return deezerTracks
                            .Select(t => ToVkAudio(t))
                            .Where(t => t != null)
                            .ToList();
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine("Deezer artist top tracks skipped: " + ex.Message);
                }
            }

            return await GetArtistTopTracksFromOpenVk(artist, count);
        }

        private static async Task<List<VkAudio>> GetArtistTopTracksFromOpenVk(string artist, int count = 100)
        {
            if (string.IsNullOrWhiteSpace(artist))
                return new List<VkAudio>();

            var query = ExtractPrimaryArtist(artist);
            var response = await Api.Audio.SearchAsync(new AudioSearchParams
            {
                Query = query,
                PerformerOnly = true,
                Count = count > 0 ? count : 100,
                Offset = 0,
                Sort = 2
            });

            if (response?.Items == null)
                return new List<VkAudio>();

            var tracks = RemoveCorruptedTracks(response.Items.Select(a => a.ToAudio(Api))).ToList();
            return tracks
                .OrderByDescending(t => string.Equals(t.Artist?.Trim(), query, StringComparison.OrdinalIgnoreCase))
                .ThenByDescending(t => t.Artist != null && t.Artist.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                .ToList();
        }

        public static async Task<NewsItemsResponse<Audio>> GetNewsAudio(int count, string nextFrom, CancellationToken token, List<long> sourceIds = null)
        {
            try
            {
                if (sourceIds != null && sourceIds.Count > 0)
                {
                    int offset = 0;
                    if (!string.IsNullOrEmpty(nextFrom))
                        int.TryParse(nextFrom, out offset);

                    int perSourceCount = Math.Max(10, Math.Min(50, (count > 0 ? count : 50) / sourceIds.Count));
                    var combined = new List<Audio>();

                    foreach (var sourceId in sourceIds)
                    {
                        if (token.IsCancellationRequested)
                            return new NewsItemsResponse<Audio>(new List<Audio>());

                        var wallTracks = await GetWallAudio(perSourceCount, offset, sourceId, token);
                        if (wallTracks != null && wallTracks.Count > 0)
                            combined.AddRange(wallTracks);
                    }

                    var nextOffset = combined.Count > 0 ? (offset + perSourceCount).ToString() : null;
                    return new NewsItemsResponse<Audio>(combined) { NextFrom = nextOffset };
                }

                var vkNews = await Api.Newsfeed.GetAsync(new NewsfeedGetParams
                {
                    Filters = "post",
                    Count = Math.Min(count > 0 ? count : 50, 100),
                    StartFrom = string.IsNullOrWhiteSpace(nextFrom) ? null : nextFrom
                });

                if (vkNews?.Items != null)
                {
                    var result = await ExtractAudiosFromPostsAsync(vkNews.Items, token);
                    var next = !string.IsNullOrEmpty(vkNews.NextFrom) ? vkNews.NextFrom : vkNews.NewFrom;
                    return new NewsItemsResponse<Audio>(result) { NextFrom = next };
                }
            }
            catch (OvkApiException ex) when (IsAccessDeniedError(ex))
            {
                LoggingService.Log(ex);
            }

            return new NewsItemsResponse<Audio>(new List<Audio>());
        }

        public static async Task<List<Audio>> GetWallAudio(int count, int offset, long userId = 0, CancellationToken token = default(CancellationToken))
        {
            try
            {
                var resolvedOwnerId = userId != 0 ? (int)userId : (int)(Settings.Instance.AccessToken?.UserId ?? 0);
                var vkWallResult = await Api.Wall.GetAsync(new WallGetParams
                {
                    OwnerId = resolvedOwnerId,
                    Filter = "all",
                    Count = Math.Min(count > 0 ? count : 50, 100),
                    Offset = Math.Max(0, offset)
                }, token);

                if (token.IsCancellationRequested)
                    return null;

                if (vkWallResult == null || vkWallResult.Count <= offset || vkWallResult.Items == null || vkWallResult.Items.Count == 0)
                    return null;

                return await ExtractAudiosFromPostsAsync(vkWallResult.Items, token);
            }
            catch (OvkApiException ex) when (IsAccessDeniedError(ex))
            {
                LoggingService.Log(ex);
            }

            return null;
        }

        public static Task<List<Audio>> GetFavoritesAudio(int count, int offset, long userId = 0, CancellationToken token = default(CancellationToken))
        {
            // OpenVK does not implement VK's fave.getPosts endpoint
            return Task.FromResult(new List<Audio>());
        }

        public static async Task<bool> SetMusicStatus(VkAudio audio, List<long> targetIds = null)
        {
            var audioParam = audio != null ? string.Format("{0}_{1}", audio.OwnerId, audio.Id) : string.Empty;
            var targetsParam = targetIds != null && targetIds.Count > 0 ? string.Join(",", targetIds) : null;

            var result = await Api.Audio.SetBroadcastAsync(audioParam, targetsParam);
            return result != null;
        }

        public static async Task<bool> AddAudio(VkAudio audio, string captchaSid = null, string captchaKey = null)
        {
            if (string.IsNullOrEmpty(audio.Source))
            {
                var vkAudio = await GetAudioByArtistAndTitle(audio.Artist, audio.Title);
                if (vkAudio != null)
                {
                    audio.Id = vkAudio.Id;
                    audio.Artist = vkAudio.Artist;
                    audio.Title = vkAudio.Title;
                    audio.Source = vkAudio.Source;
                    audio.OwnerId = vkAudio.OwnerId;
                    audio.AlbumId = vkAudio.AlbumId;
                    audio.LyricsId = vkAudio.LyricsId;
                }
            }

            if (!int.TryParse(audio.Id, out var audioId))
                return false;

            var addedRaw = await Api.Audio.AddAsync(new AudioAddParams
            {
                AudioId = audioId,
                OwnerId = (int)audio.OwnerId
            });

            var newId = ParseAddedAudioId(addedRaw);
            if (newId > 0)
            {
                audio.Id = newId.ToString();
                if (Settings.Instance.AccessToken != null && Settings.Instance.AccessToken.UserId > 0)
                    audio.OwnerId = Settings.Instance.AccessToken.UserId;
                audio.IsAddedByCurrentUser = true;
                return true;
            }

            return false;
        }

        public static async Task<bool> DownloadAudioAsync(
            VkAudio audio,
            string destinationPath,
            IProgress<int> progress = null,
            CancellationToken token = default(CancellationToken),
            string albumTitle = null,
            uint trackNumber = 0)
        {
            if (audio == null || string.IsNullOrWhiteSpace(destinationPath))
                return false;

            var sourceUrl = audio.Source;
            if (string.IsNullOrWhiteSpace(sourceUrl))
            {
                var resolved = await GetAudioByArtistAndTitle(audio.Artist, audio.Title);
                if (resolved != null && !string.IsNullOrWhiteSpace(resolved.Source))
                {
                    sourceUrl = resolved.Source;
                    audio.Source = sourceUrl;
                }
            }

            if (string.IsNullOrWhiteSpace(sourceUrl))
                return false;

            sourceUrl = AudioExtensions.ResolveUrl(Api, sourceUrl);
            var tempPath = destinationPath + ".part";

            try
            {
                using (var response = await DownloadHttpClient.GetAsync(sourceUrl, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false))
                {
                    response.EnsureSuccessStatusCode();

                    var totalBytes = response.Content.Headers.ContentLength;
                    using (var contentStream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using (var fileStream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 65536, useAsync: true))
                    {
                        var buffer = new byte[65536];
                        long totalRead = 0;
                        int lastReportedPercent = -1;
                        int bytesRead;

                        while ((bytesRead = await contentStream.ReadAsync(buffer, 0, buffer.Length, token).ConfigureAwait(false)) > 0)
                        {
                            await fileStream.WriteAsync(buffer, 0, bytesRead, token).ConfigureAwait(false);
                            totalRead += bytesRead;

                            if (totalBytes.HasValue && totalBytes.Value > 0 && progress != null)
                            {
                                var percent = (int)Math.Min(99, (totalRead * 100L) / totalBytes.Value);
                                if (percent != lastReportedPercent)
                                {
                                    lastReportedPercent = percent;
                                    progress.Report(percent);
                                }
                            }
                        }
                    }
                }

                if (File.Exists(destinationPath))
                    File.Delete(destinationPath);

                File.Move(tempPath, destinationPath);

                // Best-effort ID3 tag population if missing
                try
                {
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
                        if (changed)
                            tagFile.Save();
                    }
                }
                catch
                {
                    // Tagging is optional and should never fail the download
                }

                progress?.Report(100);
                return true;
            }
            catch
            {
                try
                {
                    if (File.Exists(tempPath))
                        File.Delete(tempPath);
                }
                catch
                {
                    // Ignore temp cleanup failure
                }

                throw;
            }
        }

        public static async Task<bool> RemoveAudio(VkAudio audio)
        {
            if (!int.TryParse(audio.Id, out var audioId))
                return false;

            var result = await Api.Audio.DeleteAsync(audioId, (int)audio.OwnerId);
            if (result != 0)
            {
                audio.IsAddedByCurrentUser = false;
                return true;
            }

            return false;
        }

        public static async Task<string> GetLyrics(string lyricsId)
        {
            if (!int.TryParse(lyricsId, out var parsedId) || parsedId <= 0)
                return null;

            var result = await Api.Audio.GetLyricsAsync(parsedId);
            return result?.Text;
        }

        public static async Task<string> EditAudio(string audioId, string ownerId, string title, string artist, string lyrics = null)
        {
            var lyricsId = await Api.Audio.EditAsync(new AudioEditParams
            {
                OwnerId = int.Parse(ownerId),
                AudioId = int.Parse(audioId),
                Artist = artist,
                Title = title,
                Text = lyrics
            });

            return lyricsId.ToString();
        }

        public static async Task<long> AddAlbum(string title, string description = null)
        {
            return await Api.Audio.AddAlbumAsync(title, description);
        }

        public static async Task<bool> EditAlbum(long albumId, string title, string description = null)
        {
            var result = await Api.Audio.EditAlbumAsync((int)albumId, title, description);
            return result != 0;
        }

        public static async Task<bool> DeleteAlbum(long albumId)
        {
            var result = await Api.Audio.DeleteAlbumAsync((int)albumId);
            return result != 0;
        }

        public static async Task<bool> MoveToAlbum(long albumId, IEnumerable<long> audioIds)
        {
            var ids = string.Join(",", audioIds);
            if (string.IsNullOrEmpty(ids))
                return false;

            var result = await Api.Audio.MoveToAlbumAsync((int)albumId, ids);
            return result != 0;
        }

        public static async Task<string> UploadWallPhoto(string imagePath, long? groupId = null)
        {
            if (string.IsNullOrWhiteSpace(imagePath) || !File.Exists(imagePath))
                return null;

            using (var stream = File.OpenRead(imagePath))
            {
                var photos = await Api.Photos.UploadWallPhotoAsync(
                    stream,
                    Path.GetFileName(imagePath),
                    groupId.HasValue && groupId.Value > 0 ? (int?)groupId.Value : null);

                var photo = photos?.FirstOrDefault();
                if (photo == null)
                    return null;

                var photoId = photo.Id != 0 ? photo.Id : (photo.PhotoId ?? 0);
                return photoId > 0 ? string.Format("photo{0}_{1}", photo.OwnerId, photoId) : null;
            }
        }

        public static async Task<long> PostToWall(long ownerId, string message, IEnumerable<string> attachments, bool fromGroup = false, bool signed = false)
        {
            var response = await Api.Wall.PostAsync(new WallPostParams
            {
                OwnerId = ownerId != 0 ? ownerId.ToString() : null,
                Message = message,
                Attachments = attachments != null ? string.Join(",", attachments.Where(a => !string.IsNullOrWhiteSpace(a))) : null,
                FromGroup = fromGroup,
                Signed = signed
            });

            return response?.PostId ?? 0;
        }

        public static async Task<bool> UpdateNowPlaying(Audio audio)
        {
            await LastFm.Track.UpdateNowPlaying(audio.Artist, audio.Title, null, (int)audio.Duration.TotalSeconds);
            return true;
        }

        public static async Task<bool> Scrobble(Audio audio)
        {
            var time = (int)DateTimeConverter.ToUnixTime(DateTime.Now);
            await LastFm.Track.Scrobble(audio.Artist, audio.Title, time.ToString(), null, (int)audio.Duration.TotalSeconds);
            return true;
        }

        public static Task<List<AudioArtist>> GetArtistsFromTracks(IEnumerable<Audio> tracks, CancellationToken token)
        {
            return Task.Run(() =>
            {
                var artists = new Dictionary<string, AudioArtist>();

                foreach (var track in tracks)
                {
                    if (token.IsCancellationRequested)
                        break;

                    var artistName = track.Artist ?? string.Empty;
                    var artistId = Md5Helper.Md5(artistName.ToLowerInvariant());
                    if (!artists.ContainsKey(artistId))
                    {
                        var artist = new AudioArtist
                        {
                            Id = artistId,
                            Title = artistName
                        };
                        artists.Add(artistId, artist);
                    }

                    artists[artistId].Tracks.Add(track);
                }

                return artists.Values.OrderBy(a => a.Title).ToList();
            });
        }

        public static async Task CopyAlbum(string title, long albumId, long ownerId)
        {
            var newAlbumId = await AddAlbum(title);
            if (newAlbumId <= 0)
                return;

            var items = await GetAllUserTracksAsync(albumId: albumId, ownerId: ownerId);
            if (items != null && items.Count > 0)
            {
                NotificationService.NotifyProgressStarted(MainResources.NotificationSaving);
                int progressStep = Math.Max(1, (int)(100.0f / items.Count));

                var audioIds = new List<long>();

                int count = 0;
                items.Reverse();
                for (int i = 0; i < items.Count; i++)
                {
                    var track = items[i];

                    if (count > 1)
                    {
                        count = 0;
                        await Task.Delay(1000);
                    }

                    try
                    {
                        if (int.TryParse(track.Id, out var trackId))
                        {
                            var addedRaw = await Api.Audio.AddAsync(new AudioAddParams
                            {
                                AudioId = trackId,
                                OwnerId = (int)track.OwnerId
                            });

                            var newAudioId = ParseAddedAudioId(addedRaw);
                            if (newAudioId > 0)
                                audioIds.Add(newAudioId);
                        }
                    }
                    catch (Exception ex)
                    {
                        LoggingService.Log(ex);
                    }

                    count++;
                    NotificationService.NotifyProgressChanged(progressStep);
                }

                if (audioIds.Count > 0)
                    await MoveToAlbum(newAlbumId, audioIds);

                NotificationService.NotifyProgressFinished(MainResources.NotificationSaved);
            }
        }

        private static async Task<List<Audio>> ExtractAudiosFromPostsAsync(IEnumerable<Post> posts, CancellationToken token)
        {
            var directAudios = new List<Audio>();
            var missingIds = new List<string>();

            foreach (var post in posts)
            {
                if (token.IsCancellationRequested)
                    return directAudios;

                var attachments = post.Attachments;
                if ((attachments == null || attachments.Count == 0) && post.CopyHistory != null && post.CopyHistory.Count > 0)
                {
                    attachments = post.CopyHistory.Last().Attachments;
                }

                if (attachments == null)
                    continue;

                foreach (var audioAttachment in attachments.OfType<AudioAttachment>())
                {
                    var ovkAudio = audioAttachment.Audio;
                    if (ovkAudio == null)
                        continue;

                    if (!string.IsNullOrWhiteSpace(ovkAudio.Url))
                    {
                        var mapped = ovkAudio.ToAudio(Api);
                        if (mapped != null && !string.IsNullOrWhiteSpace(mapped.Source))
                            directAudios.Add(mapped);
                    }
                    else
                    {
                        var aid = ovkAudio.Id ?? ovkAudio.AudioId ?? 0;
                        var oid = ovkAudio.OwnerId != 0 ? ovkAudio.OwnerId : (ovkAudio.Oid ?? 0);
                        if (aid > 0 && oid != 0)
                            missingIds.Add(string.Format("{0}_{1}", oid, aid));
                    }
                }
            }

            if (missingIds.Count > 0)
            {
                const int batchSize = 100;
                for (int i = 0; i < missingIds.Count; i += batchSize)
                {
                    if (token.IsCancellationRequested)
                        break;

                    var batch = missingIds.Skip(i).Take(batchSize);
                    var fetched = await Api.Audio.GetByIdAsync(string.Join(",", batch), cancellationToken: token);
                    if (fetched?.Items != null)
                    {
                        directAudios.AddRange(RemoveCorruptedTracks(fetched.Items.Select(a => a.ToAudio(Api))));
                    }
                }
            }

            return directAudios;
        }

        private static long ParseAddedAudioId(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return 0;

            if (long.TryParse(raw.Trim(), out var direct))
                return direct;

            var parts = raw.Split('_');
            if (parts.Length >= 2 && long.TryParse(parts[parts.Length - 1], out var suffix))
                return suffix;

            return 0;
        }

        private static IEnumerable<VkAudio> RemoveCorruptedTracks(IEnumerable<VkAudio> source)
        {
            return source.Where(x => x != null && !string.IsNullOrWhiteSpace(x.Source));
        }
    }
}
