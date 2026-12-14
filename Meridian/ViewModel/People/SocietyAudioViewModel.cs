using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using GalaSoft.MvvmLight.Command;
using Meridian.Model;
using Meridian.Resources.Localization;
using Meridian.Services;
using OpenVkNetApi.Utils;

namespace Meridian.ViewModel.People
{
    public class SocietyAudioViewModel : ViewModelBase
    {
        private const int MAX_WALL_AUDIOS = 100;

        private OvkGroup _selectedSociety;
        private ObservableCollection<Audio> _tracks;
        private ObservableCollection<OvkAudioAlbum> _albums;
        private OvkAudioAlbum _selectedAlbum;
        private CancellationTokenSource _cancellationToken;
        private int _totalAlbumsCount;

        #region Commands

        public RelayCommand<Audio> PlayAudioCommand { get; private set; }

        public RelayCommand LoadMoreAlbumsCommand { get; private set; }

        public RelayCommand RefreshCommand { get; private set; }

        public RelayCommand<OvkAudioAlbum> PlayAlbumCommand { get; private set; }

        public RelayCommand<OvkAudioAlbum> AddAlbumToNowPlayingCommand { get; private set; }

        public RelayCommand<OvkAudioAlbum> CopyAlbumCommand { get; private set; }

        public RelayCommand<OvkAudioAlbum> DownloadAlbumCommand { get; private set; }

        public RelayCommand DownloadCurrentCommand { get; private set; }

        #endregion

        public OvkGroup SelectedSociety
        {
            get { return _selectedSociety; }
            set { Set(ref _selectedSociety, value); }
        }

        public ObservableCollection<OvkAudioAlbum> Albums
        {
            get { return _albums; }
            set { Set(ref _albums, value); }
        }

        public ObservableCollection<Audio> Tracks
        {
            get { return _tracks; }
            set { Set(ref _tracks, value); }
        }

        public OvkAudioAlbum SelectedAlbum
        {
            get { return _selectedAlbum; }
            set
            {
                if (Set(ref _selectedAlbum, value))
                {
                    CancelAsync();

                    if (value != null)
                    {
                        switch ((int)value.Id)
                        {
                            case -101:
                                LoadWallAudios(_cancellationToken.Token);
                                break;
                            default:
                                LoadTracks(_cancellationToken.Token);
                                break;
                        }
                    }
                }
            }
        }

        public async void Activate()
        {
            await LoadAlbums();
        }

        public void Deactivate()
        {
            CancelAsync();
        }

        public SocietyAudioViewModel()
        {
            _cancellationToken = new CancellationTokenSource();

            RegisterTasks("audio", "albums");

            InitializeCommands();
        }

        private void InitializeCommands()
        {
            PlayAudioCommand = new RelayCommand<Audio>(audio =>
            {
                AudioService.Play(audio);
                AudioService.SetCurrentPlaylist(Tracks);
            });

            LoadMoreAlbumsCommand = new RelayCommand(() => LoadMoreAlbums());

            RefreshCommand = new RelayCommand(() => LoadTracks(_cancellationToken.Token));

            PlayAlbumCommand = new RelayCommand<OvkAudioAlbum>(PlayAlbum);

            AddAlbumToNowPlayingCommand = new RelayCommand<OvkAudioAlbum>(AddAlbumToNowPlaying);

            CopyAlbumCommand = new RelayCommand<OvkAudioAlbum>(CopyAlbum);

            DownloadAlbumCommand = new RelayCommand<OvkAudioAlbum>(DownloadAlbum);

            DownloadCurrentCommand = new RelayCommand(DownloadCurrentList);
        }

        private async Task LoadAlbums()
        {
            OnTaskStarted("albums");

            try
            {
                var albums = await DataService.GetAllUserAlbumsAsync(-SelectedSociety.Id);

                _totalAlbumsCount = albums.Count;

                albums.Insert(0, new OvkAudioAlbum() { Id = -1, Title = MainResources.MyMusicAllTracks });
                albums.Insert(1, new OvkAudioAlbum() { Id = -101, Title = MainResources.MyMusicWall });
                albums.Insert(2, new OvkAudioAlbum() { Id = int.MinValue }); //separator

                Albums = new ObservableCollection<OvkAudioAlbum>(albums);

                SelectedAlbum = albums.First();
            }
            catch (Exception ex)
            {
                LoggingService.Log(ex);

                OnTaskError("albums", ErrorResources.LoadAlbumsErrorCommon);
            }

            OnTaskFinished("albums");
        }

        private async Task LoadMoreAlbums()
        {
            if (Albums == null || Albums.Count - 3 >= _totalAlbumsCount)
                return;

            IsWorking = true;

            try
            {
                var response = await DataService.GetUserAlbums(-SelectedSociety.Id, 0, Albums.Count - 3);

                if (response.Items != null)
                {
                    foreach (var album in response.Items)
                    {
                        Albums.Add(album);
                    }
                }
            }
            catch (Exception ex)
            {
                LoggingService.Log(ex);
            }

            IsWorking = false;
        }


        private async void LoadTracks(CancellationToken token)
        {
            if (SelectedAlbum == null)
                return;

            OnTaskStarted("audio");

            try
            {
                var albumId = SelectedAlbum.Id > 0 ? SelectedAlbum.Id : 0;
                var firstPage = true;
                var loaded = await DataService.GetAllUserTracksAsync(albumId, -SelectedSociety.Id, token, page =>
                {
                    if (token.IsCancellationRequested)
                        return;

                    if (firstPage)
                    {
                        firstPage = false;
                        Tracks = new ObservableCollection<Audio>(page);
                        OnTaskFinished("audio");

                        if (AudioService.CurrentAudio == null && Tracks.Count > 0)
                        {
                            AudioService.CurrentAudio = Tracks.First();
                            AudioService.SetCurrentPlaylist(Tracks);
                        }
                    }
                    else if (Tracks != null)
                    {
                        foreach (var track in page)
                            Tracks.Add(track);
                    }
                });

                if (token.IsCancellationRequested)
                {
                    Debug.WriteLine("Tracks load cancelled");
                    return;
                }

                if (loaded == null || loaded.Count == 0)
                {
                    OnTaskError("audio", ErrorResources.LoadAudiosErrorEmpty);
                }
            }
            catch (OvkApiException ex) when (DataService.IsAccessDeniedError(ex))
            {
                LoggingService.Log(ex);

                OnTaskError("audio", ErrorResources.LoadAudiosErrorAccessDenied);
            }
            catch (Exception ex)
            {
                LoggingService.Log(ex);

                OnTaskError("audio", ErrorResources.LoadAudiosErrorCommon);
            }

            OnTaskFinished("audio");
        }

        private async void LoadWallAudios(CancellationToken token)
        {
            OnTaskStarted("audio");

            Tracks = new ObservableCollection<Audio>();

            try
            {
                int offset = 0;
                int count = 50;
                int requestsCount = 0;

                while (Tracks != null && Tracks.Count < MAX_WALL_AUDIOS)
                {
                    var a = await DataService.GetWallAudio(count, offset, -SelectedSociety.Id, token);
                    if (a == null || a.Count == 0)
                        break;
                    else if (a.Count > 0)
                    {
                        OnTaskFinished("audio");
                    }

                    if (token.IsCancellationRequested)
                    {
                        Debug.WriteLine("Wall audios cancelled");
                        break;
                    }

                    offset += count;

                    foreach (var audio in a)
                    {
                        Tracks.Add(audio);
                    }

                    requestsCount++;

                    if (requestsCount >= 2) //не больше 2-х запросов в секунду
                    {
                        requestsCount = 0;
                        await Task.Delay(1000, token);
                    }

                    Debug.WriteLine("Loading more audios from wall");
                }

                if ((Tracks == null || Tracks.Count == 0) && !token.IsCancellationRequested)
                    OnTaskError("audio", ErrorResources.LoadAudiosErrorEmpty);
            }
            catch (Exception ex)
            {
                OnTaskError("audio", ErrorResources.LoadAudiosErrorCommon);

                LoggingService.Log(ex);
            }

            OnTaskFinished("audio");
        }

        private void CancelAsync()
        {
            if (_cancellationToken != null)
                _cancellationToken.Cancel();

            _cancellationToken = new CancellationTokenSource();
        }

        private long ResolveSocietyOwnerId(OvkAudioAlbum album)
        {
            if (album != null && album.OwnerId != 0)
                return album.OwnerId < 0 ? album.OwnerId : -album.OwnerId;

            return SelectedSociety != null ? -SelectedSociety.Id : 0;
        }

        private async void PlayAlbum(OvkAudioAlbum album)
        {
            if (album == null)
                return;

            try
            {
                if (album.Id == -101)
                {
                    var wallTracks = await DataService.GetWallAudio(MAX_WALL_AUDIOS, 0, -SelectedSociety.Id, CancellationToken.None);
                    if (wallTracks != null && wallTracks.Count > 0)
                    {
                        AudioService.Play(wallTracks.First());
                        AudioService.SetCurrentPlaylist(wallTracks);
                    }
                    return;
                }

                var items = await DataService.GetAllUserTracksAsync(albumId: album.Id, ownerId: ResolveSocietyOwnerId(album));
                if (items != null && items.Count > 0)
                {
                    AudioService.Play(items.First());
                    AudioService.SetCurrentPlaylist(items);
                }
            }
            catch (Exception ex)
            {
                LoggingService.Log(ex);
            }
        }

        private async void AddAlbumToNowPlaying(OvkAudioAlbum album)
        {
            if (album == null)
                return;

            try
            {
                if (album.Id == -101)
                {
                    var wallTracks = await DataService.GetWallAudio(MAX_WALL_AUDIOS, 0, -SelectedSociety.Id, CancellationToken.None);
                    if (wallTracks != null)
                    {
                        foreach (var track in wallTracks)
                            AudioService.Playlist.Add(track);
                    }
                    return;
                }

                var items = await DataService.GetAllUserTracksAsync(albumId: album.Id, ownerId: ResolveSocietyOwnerId(album));
                if (items != null && items.Count > 0)
                {
                    foreach (var track in items)
                    {
                        AudioService.Playlist.Add(track);
                    }
                }
            }
            catch (Exception ex)
            {
                LoggingService.Log(ex);
            }
        }

        private async void CopyAlbum(OvkAudioAlbum album)
        {
            try
            {
                await DataService.CopyAlbum(album.Title, album.Id, ResolveSocietyOwnerId(album));
            }
            catch (Exception ex)
            {
                LoggingService.Log(ex);
            }
        }

        private async void DownloadAlbum(OvkAudioAlbum album)
        {
            if (album == null)
                return;

            if (album.Id == -101)
            {
                var wallTracks = await DataService.GetWallAudio(MAX_WALL_AUDIOS, 0, -SelectedSociety.Id, CancellationToken.None);
                var folder = string.Format("{0} - {1}", SelectedSociety?.Name, MainResources.MyMusicWall).Trim(' ', '-');
                await ViewModelLocator.Main.DownloadTracksAsync(wallTracks, folder);
                return;
            }

            await ViewModelLocator.Main.DownloadUserAlbumAsync(album, ResolveSocietyOwnerId(album));
        }

        private async void DownloadCurrentList()
        {
            if (SelectedAlbum != null && SelectedAlbum.Id != -101)
            {
                await ViewModelLocator.Main.DownloadUserAlbumAsync(SelectedAlbum, ResolveSocietyOwnerId(SelectedAlbum));
                return;
            }

            var folder = SelectedAlbum != null ? SelectedAlbum.Title : SelectedSociety?.Name;
            await ViewModelLocator.Main.DownloadTracksAsync(Tracks, folder);
        }
    }
}
