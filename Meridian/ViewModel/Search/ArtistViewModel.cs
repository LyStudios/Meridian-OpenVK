using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GalaSoft.MvvmLight.Command;
using Meridian.Controls;
using Meridian.Model;
using Meridian.Services;
using Meridian.View.Flyouts;
using Meridian.ViewModel.Flyouts;
using Neptune.Messages;

namespace Meridian.ViewModel.Search
{
    public class ArtistViewModel : ViewModelBase
    {
        private const int MAX_TRACKS_COUNT = 100;

        private OvkArtist _artist;
        private List<VkAudio> _tracks;
        private List<VkAudio> _allTracks;
        private List<OvkAudioAlbum> _albums;
        private List<OvkAudioAlbum> _allAlbums;
        private List<OvkArtist> _similarArtists;
        private ImageSource _artistImage;
        private List<string> _tags;

        #region Commands

        public RelayCommand<Audio> PlayAudioCommand { get; private set; }

        public RelayCommand ShowAllTracksCommand { get; private set; }

        public RelayCommand ShowAllAlbumsCommand { get; private set; }

        public RelayCommand<OvkAudioAlbum> GoToAlbumCommand { get; private set; }

        public RelayCommand<OvkArtist> GoToArtistCommand { get; private set; }

        public RelayCommand ShareCommand { get; private set; }

        #endregion

        public OvkArtist Artist
        {
            get { return _artist; }
            set { Set(ref _artist, value); }
        }

        public List<VkAudio> Tracks
        {
            get { return _tracks; }
            set { Set(ref _tracks, value); }
        }

        public List<VkAudio> AllTracks
        {
            get { return _allTracks; }
            set { Set(ref _allTracks, value); }
        }

        public List<OvkAudioAlbum> Albums
        {
            get { return _albums; }
            set { Set(ref _albums, value); }
        }

        public List<OvkAudioAlbum> AllAlbums
        {
            get { return _allAlbums; }
            set { Set(ref _allAlbums, value); }
        }

        public List<OvkArtist> SimilarArtists
        {
            get { return _similarArtists; }
            set { Set(ref _similarArtists, value); }
        }

        public ImageSource ArtistImage
        {
            get { return _artistImage; }
            set { Set(ref _artistImage, value); }
        }

        public List<string> Tags
        {
            get { return _tags; }
            set
            {
                if (Set(ref _tags, value))
                    RaisePropertyChanged("TagsString");
            }
        }

        public string TagsString
        {
            get
            {
                if (_tags != null && _tags.Count > 0)
                    return string.Join(", ", _tags);

                return null;
            }
        }

        public ArtistViewModel()
        {
            InitializeCommands();
        }

        public void Activate()
        {
            LoadTopTracks();
            LoadAlbums();
            LoadRelatedArtists();
            GetArtistImage();
        }

        private void InitializeCommands()
        {
            PlayAudioCommand = new RelayCommand<Audio>(audio =>
            {
                AudioService.Play(audio);
                AudioService.SetCurrentPlaylist(AllTracks);
            });

            ShowAllTracksCommand = new RelayCommand(() =>
            {
                MessengerInstance.Send(new NavigateToPageMessage()
                {
                    Page = "/Search.ArtistAudioView",
                    Parameters = new Dictionary<string, object>()
                    {
                        {"viewModel", this}
                    }
                });
            });

            ShowAllAlbumsCommand = new RelayCommand(() =>
            {
                MessengerInstance.Send(new NavigateToPageMessage()
                {
                    Page = "/Search.ArtistAlbumsView",
                    Parameters = new Dictionary<string, object>()
                    {
                        {"viewModel", this}
                    }
                });
            });

            GoToAlbumCommand = new RelayCommand<OvkAudioAlbum>(album =>
            {
                MessengerInstance.Send(new NavigateToPageMessage()
                {
                    Page = "/Search.AlbumView",
                    Parameters = new Dictionary<string, object>()
                    {
                        {"album", album}
                    }
                });
            });

            GoToArtistCommand = new RelayCommand<OvkArtist>(artist =>
            {
                MessengerInstance.Send(new NavigateToPageMessage()
                {
                    Page = "/Search.ArtistView",
                    Parameters = new Dictionary<string, object>()
                    {
                        {"artist", artist}
                    }
                });
            });

            ShareCommand = new RelayCommand(() =>
            {
                var shareViewModel = new ShareViewModel();
                if (AllTracks != null && AllTracks.Count > 0)
                {
                    foreach (var track in AllTracks.Take(15))
                    {
                        shareViewModel.Tracks.Add(track);
                    }
                }

                if (Artist != null)
                {
                    var cachedPath = Path.Combine(App.Root, "Cache", "artists", CacheService.GetSafeFileName(Artist.Name + "_big.jpg"));
                    if (File.Exists(cachedPath))
                    {
                        shareViewModel.ImagePath = cachedPath;
                        shareViewModel.Image = new BitmapImage(new Uri(shareViewModel.ImagePath));
                    }
                }

                var flyout = new FlyoutControl();
                flyout.FlyoutContent = new ShareView() { DataContext = shareViewModel };
                flyout.Show();

                shareViewModel.Activate();
            });
        }

        private async void LoadTopTracks()
        {
            if (Artist == null)
                return;

            IsWorking = true;

            try
            {
                var tracks = await DataService.GetArtistTopTracks(Artist.Name, Artist.DeezerId, MAX_TRACKS_COUNT);
                if (tracks != null && tracks.Count > 0)
                {
                    for (var i = 0; i < tracks.Count; i++)
                        tracks[i].Order = i + 1;

                    AllTracks = tracks;
                    Tracks = tracks.Take(5).ToList();

                    var genreTitles = tracks
                        .Where(t => t.GenreId > 0)
                        .Select(t => OvkGenres.GetTitleById(t.GenreId))
                        .Where(t => !string.IsNullOrWhiteSpace(t))
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .Take(5)
                        .ToList();

                    if (genreTitles.Count > 0)
                        Tags = genreTitles;

                    if (SimilarArtists == null || SimilarArtists.Count == 0)
                    {
                        var related = ExtractCollaboratingArtists(tracks, Artist.Name);
                        if (related.Count > 0)
                            SimilarArtists = related;
                    }

                    if (string.IsNullOrWhiteSpace(Artist.ImageUrl))
                    {
                        var trackCover = tracks.Select(t => t.AlbumCover?.AbsoluteUri).FirstOrDefault(u => !string.IsNullOrWhiteSpace(u));
                        if (!string.IsNullOrWhiteSpace(trackCover))
                        {
                            Artist.ImageUrl = trackCover;
                            RaisePropertyChanged("Artist");
                            if (ArtistImage == null)
                                GetArtistImage();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                LoggingService.Log(ex);
            }

            IsWorking = false;
        }

        private static List<OvkArtist> ExtractCollaboratingArtists(IEnumerable<VkAudio> tracks, string currentArtistName)
        {
            var result = new Dictionary<string, OvkArtist>(StringComparer.OrdinalIgnoreCase);
            var separators = new[] { ", ", " feat. ", " feat ", " ft. ", " Feat. ", " Feat ", " Ft. ", " & ", " x " };

            foreach (var track in tracks)
            {
                if (string.IsNullOrWhiteSpace(track.Artist))
                    continue;

                var parts = track.Artist.Split(separators, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length <= 1)
                    continue;

                foreach (var raw in parts)
                {
                    var name = raw.Trim();
                    if (string.IsNullOrWhiteSpace(name) ||
                        string.Equals(name, currentArtistName, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (!result.ContainsKey(name))
                    {
                        result[name] = new OvkArtist
                        {
                            Name = name,
                            ImageUrl = track.AlbumCover?.AbsoluteUri
                        };
                    }
                }
            }

            return result.Values.Take(10).ToList();
        }

        private async void LoadAlbums()
        {
            if (Artist == null)
                return;

            IsWorking = true;

            try
            {
                AllAlbums = await DataService.GetArtistAlbums(Artist.Name, Artist.DeezerId);
                if (AllAlbums != null && AllAlbums.Count > 0)
                {
                    Albums = AllAlbums.Take(10).ToList();

                    if (string.IsNullOrWhiteSpace(Artist.ImageUrl))
                    {
                        var albumCover = AllAlbums.Select(a => a.CoverUrl).FirstOrDefault(u => !string.IsNullOrWhiteSpace(u));
                        if (!string.IsNullOrWhiteSpace(albumCover))
                        {
                            Artist.ImageUrl = albumCover;
                            RaisePropertyChanged("Artist");
                            if (ArtistImage == null)
                                GetArtistImage();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                LoggingService.Log(ex);
            }

            IsWorking = false;
        }

        private async void LoadRelatedArtists()
        {
            if (Artist == null || string.IsNullOrWhiteSpace(Artist.DeezerId))
                return;

            try
            {
                var related = await DataService.GetRelatedArtists(Artist.DeezerId);
                if (related != null && related.Count > 0)
                    SimilarArtists = related.Take(10).ToList();
            }
            catch (Exception ex)
            {
                LoggingService.Log(ex);
            }
        }

        private async void GetArtistImage()
        {
            if (Artist == null)
                return;

            try
            {
                var cacheKey = "artists/" + CacheService.GetSafeFileName(Artist.Name + "_big.jpg");
                var cachedImage = await CacheService.GetCachedImage(cacheKey);
                if (cachedImage != null)
                {
                    ArtistImage = cachedImage;
                    return;
                }

                Uri imageUri = null;
                var preferredUrl = !string.IsNullOrWhiteSpace(Artist.ImageLargeUrl) ? Artist.ImageLargeUrl : Artist.ImageUrl;
                if (!string.IsNullOrWhiteSpace(preferredUrl))
                    Uri.TryCreate(preferredUrl, UriKind.Absolute, out imageUri);

                if (imageUri == null)
                    imageUri = await DataService.GetArtistImage(Artist.Name, true);

                if (imageUri != null)
                {
                    cachedImage = await CacheService.CacheImage(imageUri.OriginalString, cacheKey);
                    ArtistImage = cachedImage;
                    return;
                }

                ArtistImage = null;
            }
            catch (Exception ex)
            {
                LoggingService.Log(ex);
            }
        }
    }
}
