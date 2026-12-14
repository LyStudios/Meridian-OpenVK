using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using GalaSoft.MvvmLight.Command;
using Meridian.Controls;
using Meridian.Model;
using Meridian.Resources.Localization;
using Meridian.Services;
using Meridian.View.Flyouts;
using Meridian.ViewModel.Flyouts;
using VkAudio = Meridian.Model.VkAudio;

namespace Meridian.ViewModel.Search
{
    public class AlbumViewModel : ViewModelBase
    {
        private OvkAudioAlbum _album;
        private List<VkAudio> _tracks;
        private ObservableCollection<OvkAudioAlbum> _artistAlbums;
        private int _selectedAlbumIndex = -1;

        #region Commands

        public RelayCommand<Audio> PlayAudioCommand { get; private set; }

        public RelayCommand SaveCommand { get; private set; }

        public RelayCommand ShareCommand { get; private set; }

        public RelayCommand DownloadCommand { get; private set; }

        #endregion

        public OvkAudioAlbum Album
        {
            get { return _album; }
            set { Set(ref _album, value); }
        }

        public List<VkAudio> Tracks
        {
            get { return _tracks; }
            set { Set(ref _tracks, value); }
        }

        public ObservableCollection<OvkAudioAlbum> ArtistAlbums
        {
            get { return _artistAlbums; }
            set { Set(ref _artistAlbums, value); }
        }

        public int SelectedAlbumIndex
        {
            get { return _selectedAlbumIndex; }
            set
            {
                if (Set(ref _selectedAlbumIndex, value) &&
                    value >= 0 &&
                    ArtistAlbums != null &&
                    value < ArtistAlbums.Count)
                {
                    Album = ArtistAlbums[value];
                    LoadTracks();
                }
            }
        }

        public AlbumViewModel()
        {
            InitializeCommands();
        }

        public void Activate()
        {
            LoadRelatedAlbums();
        }

        private void InitializeCommands()
        {
            PlayAudioCommand = new RelayCommand<Audio>(audio =>
            {
                AudioService.Play(audio);
                AudioService.SetCurrentPlaylist(Tracks);
            });

            SaveCommand = new RelayCommand(Save);

            DownloadCommand = new RelayCommand(DownloadAlbum);

            ShareCommand = new RelayCommand(() =>
            {
                var shareViewModel = new ShareViewModel();
                if (Tracks != null && Tracks.Count > 0)
                {
                    foreach (var track in Tracks.Take(15))
                    {
                        shareViewModel.Tracks.Add(track);
                    }
                }

                var flyout = new FlyoutControl();
                flyout.FlyoutContent = new ShareView() { DataContext = shareViewModel };
                flyout.Show();

                shareViewModel.Activate();
            });
        }

        private async void LoadTracks()
        {
            if (Album == null)
                return;

            IsWorking = true;
            Tracks = null;

            try
            {
                List<VkAudio> loadedTracks = null;
                if (!string.IsNullOrWhiteSpace(Album.DeezerId))
                {
                    loadedTracks = await DataService.GetDeezerAlbumTracks(Album.DeezerId, Album.CoverUrl);
                }
                else
                {
                    loadedTracks = await DataService.GetAllUserTracksAsync(albumId: Album.Id, ownerId: Album.OwnerId);
                }

                if (loadedTracks != null && loadedTracks.Count > 0)
                {
                    var tracks = new List<VkAudio>(loadedTracks.Count);
                    for (var i = 0; i < loadedTracks.Count; i++)
                    {
                        var track = loadedTracks[i];
                        track.Order = i + 1;
                        tracks.Add(track);
                    }

                    Tracks = tracks;
                }
            }
            catch (Exception ex)
            {
                LoggingService.Log(ex);
            }

            IsWorking = false;
        }

        private async void LoadRelatedAlbums()
        {
            if (Album == null)
                return;

            IsWorking = true;

            try
            {
                List<OvkAudioAlbum> relatedAlbums = null;

                if (!string.IsNullOrWhiteSpace(Album.DeezerArtistId))
                {
                    relatedAlbums = await DataService.GetArtistAlbums(Album.Artist, Album.DeezerArtistId, 15);
                }
                else if (Album.OwnerId != 0)
                {
                    var ownerAlbums = await DataService.GetUserAlbums(Album.OwnerId, 20, 0);
                    if (ownerAlbums?.Items != null && ownerAlbums.Items.Count > 0)
                        relatedAlbums = ownerAlbums.Items;
                }

                if (relatedAlbums != null && relatedAlbums.Count > 0)
                {
                    ArtistAlbums = new ObservableCollection<OvkAudioAlbum>(relatedAlbums);

                    var existing = relatedAlbums.FirstOrDefault(x =>
                        (!string.IsNullOrWhiteSpace(Album.DeezerId) && x.DeezerId == Album.DeezerId) ||
                        (Album.Id > 0 && x.Id == Album.Id && x.OwnerId == Album.OwnerId));
                    if (existing != null)
                    {
                        SelectedAlbumIndex = relatedAlbums.IndexOf(existing);
                    }
                    else
                    {
                        ArtistAlbums.Insert(0, Album);
                        SelectedAlbumIndex = 0;
                    }
                }
                else
                {
                    ArtistAlbums = new ObservableCollection<OvkAudioAlbum> { Album };
                    SelectedAlbumIndex = 0;
                }
            }
            catch (Exception ex)
            {
                LoggingService.Log(ex);

                ArtistAlbums = new ObservableCollection<OvkAudioAlbum> { Album };
                SelectedAlbumIndex = 0;
            }

            IsWorking = false;
        }

        private async void DownloadAlbum()
        {
            if (Album == null)
                return;

            if (Tracks != null && Tracks.Count > 0)
            {
                await ViewModelLocator.Main.DownloadTracksAsync(Tracks, Album.Title, Album.Title);
                return;
            }

            await ViewModelLocator.Main.DownloadUserAlbumAsync(Album);
        }

        private async void Save()
        {
            if (_album == null)
                return;

            var album = new OvkAudioAlbum { Title = _album.Title };

            var flyout = new FlyoutControl();
            flyout.FlyoutContent = new EditAlbumView(album);
            var result = await flyout.ShowAsync();
            if (result is bool confirmed && confirmed)
            {
                try
                {
                    Debug.WriteLine("Creating new album...");

                    NotificationService.NotifyProgressStarted(MainResources.NotificationSaving);

                    var newAlbumId = await DataService.AddAlbum(album.Title);
                    if (newAlbumId <= 0)
                    {
                        NotificationService.NotifyProgressFinished();
                        return;
                    }

                    var audios = Tracks != null && Tracks.Count > 0
                        ? Tracks.ToList()
                        : await DataService.GetAllUserTracksAsync(albumId: _album.Id, ownerId: _album.OwnerId);

                    int requestsCount = 0;
                    var audioIds = new List<long>();
                    int progressStep = Math.Max(1, (int)(100.0f / (audios.Count + 1)));

                    for (var i = audios.Count - 1; i >= 0; i--)
                    {
                        var vkAudio = audios[i];

                        try
                        {
                            var trackCopy = new VkAudio
                            {
                                Id = vkAudio.Id,
                                OwnerId = vkAudio.OwnerId,
                                Title = vkAudio.Title,
                                Artist = vkAudio.Artist,
                                Duration = vkAudio.Duration
                            };

                            if (await DataService.AddAudio(trackCopy) && long.TryParse(trackCopy.Id, out var newAudioId) && newAudioId != 0)
                            {
                                audioIds.Add(newAudioId);
                            }
                        }
                        catch (Exception ex)
                        {
                            LoggingService.Log(ex);
                        }

                        NotificationService.NotifyProgressChanged(progressStep);

                        requestsCount++;
                        if (requestsCount >= 2)
                        {
                            requestsCount = 0;
                            await Task.Delay(1000);
                        }
                    }

                    if (audioIds.Count > 0)
                    {
                        if (await DataService.MoveToAlbum(newAlbumId, audioIds))
                        {
                            NotificationService.NotifyProgressFinished(MainResources.NotificationSaved);
                            return;
                        }
                    }

                    NotificationService.NotifyProgressFinished(MainResources.NotificationSaved);
                }
                catch (Exception ex)
                {
                    LoggingService.Log(ex);
                    NotificationService.NotifyProgressFinished();
                }
            }
        }
    }
}
