using System;
using Meridian.Domain;
using Meridian.Model;
using Meridian.ViewModel;
using OpenVkNetApi;
using OpenVkNetApi.Models.Account;
using OpenVkNetApi.Models.Audio;
using OpenVkNetApi.Models.Groups;
using OpenVkNetApi.Models.Users;

namespace Meridian.Extensions
{
    public static class AudioExtensions
    {
        public static VkAudio ToAudio(this OpenVkNetApi.Models.Audio.Audio audio, OpenVkApi api = null)
        {
            if (audio == null)
                return null;

            api = api ?? ViewModelLocator.Vkontakte;
            var currentUserId = Settings.Instance.AccessToken?.UserId ?? 0;

            var id = audio.Id ?? audio.AudioId ?? 0;
            var ownerId = audio.OwnerId != 0 ? audio.OwnerId : (audio.Oid ?? 0);

            var result = new VkAudio
            {
                Id = id != 0 ? id.ToString() : (audio.UniqueId ?? string.Empty),
                Title = audio.Title ?? string.Empty,
                Artist = !string.IsNullOrEmpty(audio.Artist) ? audio.Artist : (audio.Performer ?? string.Empty),
                Duration = TimeSpan.FromSeconds(audio.Duration ?? 0),
                LyricsId = audio.LyricsId ?? audio.LegacyLyricsId ?? 0,
                OwnerId = ownerId,
                Source = ResolveUrl(api, audio.Url),
                GenreId = audio.GenreId != 0 ? audio.GenreId : audio.Genre,
                IsAddedByCurrentUser = audio.Added || (currentUserId != 0 && ownerId == currentUserId)
            };

            if (long.TryParse(audio.AlbumId, out var parsedAlbumId))
                result.AlbumId = parsedAlbumId;
            else if (audio.Album != null)
                result.AlbumId = audio.Album.Id;

            var coverRaw = audio.Album?.Thumb?.Photo300
                ?? audio.Album?.Thumb?.Photo600
                ?? audio.Album?.Thumb?.Photo270
                ?? audio.Album?.Thumb?.Photo135
                ?? audio.Album?.CoverUrl;

            var coverResolved = ResolveUrl(api, coverRaw);
            if (!string.IsNullOrWhiteSpace(coverResolved) && Uri.TryCreate(coverResolved, UriKind.Absolute, out var coverUri))
            {
                result.AlbumCover = coverUri;
            }

            return result;
        }

        public static OvkAudioAlbum ToAlbum(this Album album, OpenVkApi api = null)
        {
            if (album == null)
                return null;

            api = api ?? ViewModelLocator.Vkontakte;
            var coverRaw = album.Thumb?.Photo300
                ?? album.Thumb?.Photo600
                ?? album.Thumb?.Photo270
                ?? album.CoverUrl;

            return new OvkAudioAlbum
            {
                Id = album.Id,
                OwnerId = album.OwnerId,
                Title = album.Title ?? string.Empty,
                Description = album.Description ?? string.Empty,
                Count = album.Size,
                CoverUrl = ResolveUrl(api, coverRaw)
            };
        }

        public static OvkUser ToOvkUser(this User user, OpenVkApi api = null)
        {
            if (user == null)
                return null;

            api = api ?? ViewModelLocator.Vkontakte;
            var small = ResolveUrl(api, FirstNonEmpty(user.Photo50, user.Photo, user.Photo100, user.Photo200, user.PhotoMax));
            var medium = ResolveUrl(api, FirstNonEmpty(user.Photo100, user.PhotoMedium, user.Photo200, user.Photo50, user.Photo, user.PhotoMax));
            var large = ResolveUrl(api, FirstNonEmpty(user.Photo400Orig, user.PhotoMaxOrig, user.PhotoMax, user.Photo200Orig, user.Photo200, user.PhotoBig, medium, small));

            return new OvkUser
            {
                Id = user.Id,
                FirstName = user.FirstName ?? string.Empty,
                LastName = user.LastName ?? string.Empty,
                Name = user.Name,
                ScreenName = user.ScreenName ?? string.Empty,
                Photo = small,
                PhotoMedium = medium,
                PhotoLarge = large
            };
        }

        public static OvkUser ToOvkUser(this ProfileInfo profile, OpenVkApi api = null)
        {
            if (profile == null)
                return null;

            api = api ?? ViewModelLocator.Vkontakte;
            var small = ResolveUrl(api, FirstNonEmpty(profile.Photo50, profile.Photo, profile.Photo100, profile.Photo200));
            var medium = ResolveUrl(api, FirstNonEmpty(profile.Photo100, profile.PhotoMedium, profile.Photo200, profile.Photo50, profile.Photo));
            var large = ResolveUrl(api, FirstNonEmpty(profile.Photo200, profile.PhotoBig, medium, small));

            return new OvkUser
            {
                Id = profile.Id,
                FirstName = profile.FirstName ?? string.Empty,
                LastName = profile.LastName ?? string.Empty,
                Name = profile.Name,
                ScreenName = profile.ScreenName ?? string.Empty,
                Photo = small,
                PhotoMedium = medium,
                PhotoLarge = large
            };
        }

        public static OvkGroup ToOvkGroup(this Group group, OpenVkApi api = null)
        {
            if (group == null)
                return null;

            api = api ?? ViewModelLocator.Vkontakte;
            var small = ResolveUrl(api, FirstNonEmpty(group.Photo50, group.Photo, group.Photo100, group.Photo200, group.PhotoMax));
            var medium = ResolveUrl(api, FirstNonEmpty(group.Photo100, group.PhotoMedium, group.Photo200, group.Photo50, group.Photo, group.PhotoMax));
            var large = ResolveUrl(api, FirstNonEmpty(group.Photo400Orig, group.PhotoMax, group.Photo200Orig, group.Photo200, group.PhotoBig, medium, small));

            return new OvkGroup
            {
                Id = group.Id,
                Name = group.Name ?? string.Empty,
                ScreenName = group.ScreenName ?? string.Empty,
                IsAdmin = group.IsAdmin ?? false,
                Photo = small,
                PhotoMedium = medium,
                PhotoLarge = large
            };
        }

        public static string ResolveUrl(OpenVkApi api, string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return string.Empty;

            if (url.StartsWith("//", StringComparison.Ordinal))
                return "https:" + url;

            if (api != null)
            {
                try
                {
                    return api.ResolveAbsoluteUrl(url);
                }
                catch
                {
                    // Fallback to raw url
                }
            }

            return url;
        }

        private static string FirstNonEmpty(params string[] values)
        {
            foreach (var v in values)
            {
                if (!string.IsNullOrWhiteSpace(v))
                    return v;
            }

            return string.Empty;
        }
    }
}
