using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using GalaSoft.MvvmLight.Command;
using GongSolutions.Wpf.DragDrop;
using Meridian.Controls;
using Meridian.Domain;
using Meridian.Model;
using Meridian.Resources.Localization;
using Meridian.Services;
using Meridian.View.Flyouts;
using Meridian.ViewModel.Messages;
using Neptune.Extensions;

namespace Meridian.ViewModel.Main
{
    public class MusicViewModel : ViewModelBase, IDropTarget
    {
        private const int MAX_WALL_AUDIOS = 300;
        private const int MAX_NEWS_AUDIOS = 300;

        private ObservableCollection<OvkAudioAlbum> _albums;
        private ObservableCollection<Audio> _tracks;
        private ObservableCollection<AudioArtist> _artists;
        private ObservableCollection<Audio> _newsTracks;
        private ObservableCollection<Audio> _wallTracks;
        private ObservableCollection<Audio> _favoritesTracks;
        private OvkAudioAlbum _selectedAlbum;
        private CancellationTokenSource _cancellationToken;
        private int _totalAlbumsCount;
        private int _selectedTabIndex;
        private AudioArtist _selectedArtist;

        #region Commands

        /// <summary>
        /// Команда воспроизведения аудиозаписи
        /// </summary>
        public RelayCommand<Audio> PlayAudioCommand { get; private set; }

        /// <summary>
        /// Команда дозагрузки альбомов
        /// </summary>
        public RelayCommand LoadMoreAlbumsCommand { get; private set; }

        /// <summary>
        /// Команда добавления нового альбома
        /// </summary>
        public RelayCommand AddAlbumCommand { get; private set; }

        /// <summary>
        /// Команда редактирования альбома
        /// </summary>
        public RelayCommand<OvkAudioAlbum> EditAlbumCommand { get; private set; }

        /// <summary>
        /// Команда удаления альбома
        /// </summary>
        public RelayCommand<OvkAudioAlbum> RemoveAlbumCommand { get; private set; }

        /// <summary>
        /// Команда обновления списка аудиозаписей
        /// </summary>
        public RelayCommand RefreshCommand { get; private set; }

        /// <summary>
        /// Команда воспроизведения альбома
        /// </summary>
        public RelayCommand<OvkAudioAlbum> PlayAlbumCommand { get; private set; }

        /// <summary>
        /// Команда добавления альбома в NowPlaying
        /// </summary>
        public RelayCommand<OvkAudioAlbum> AddAlbumToNowPlayingCommand { get; private set; }

        /// <summary>
        /// Команда воспроизведения исполнителя
        /// </summary>
        public RelayCommand<AudioArtist> PlayArtistCommand { get; private set; }

        /// <summary>
        /// Команда добавления исполнителя в NowPlaying
        /// </summary>
        public RelayCommand<AudioArtist> AddArtistToNowPlayingCommand { get; private set; }

        /// <summary>
        /// Команда скачивания альбома (или всех аудиозаписей)
        /// </summary>
        public RelayCommand<OvkAudioAlbum> DownloadAlbumCommand { get; private set; }

        /// <summary>
        /// Команда скачивания треков исполнителя
        /// </summary>
        public RelayCommand<AudioArtist> DownloadArtistCommand { get; private set; }

        /// <summary>
        /// Команда скачивания текущего открытого списка
        /// </summary>
        public RelayCommand DownloadCurrentCommand { get; private set; }

        /// <summary>
        /// Команда скачивания всех моих треков
        /// </summary>
        public RelayCommand DownloadAllMyTracksCommand { get; private set; }

        #endregion

        /// <summary>
        /// Albums list
        /// </summary>
        public ObservableCollection<OvkAudioAlbum> Albums
        {
            get { return _albums; }
            set { Set(ref _albums, value); }
        }

        /// <summary>
        /// Tracks list
        /// </summary>
        public ObservableCollection<Audio> Tracks
        {
            get { return _tracks; }
            set { Set(ref _tracks, value); }
        }

        /// <summary>
        /// Artists list
        /// </summary>
        public ObservableCollection<AudioArtist> Artists
        {
            get { return _artists; }
            set { Set(ref _artists, value); }
        }


        /// <summary>
        /// Selected album
        /// </summary>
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
                            case -100:
                                LoadNewsAudios(_cancellationToken.Token);
                                break;
                            case -101:
                                LoadWallAudios(_cancellationToken.Token);
                                break;
                            case -102:
                                LoadFavoritesAudios(_cancellationToken.Token);
                                break;
                            default:
                                LoadTracks(_cancellationToken.Token);
                                break;
                        }
                    }
                }
            }
        }

        public int SelectedTabIndex
        {
            get { return _selectedTabIndex; }
            set
            {
                if (Set(ref _selectedTabIndex, value))
                {
                    CancelAsync();

                    switch (_selectedTabIndex)
                    {
                        case 2:
                            LoadNewsAudios(_cancellationToken.Token);
                            break;

                        case 3:
                            LoadWallAudios(_cancellationToken.Token);
                            break;

                        case 4:
                            LoadFavoritesAudios(_cancellationToken.Token);
                            break;
                    }
                }
            }
        }

        public AudioArtist SelectedArtist
        {
            get { return _selectedArtist; }
            set { Set(ref _selectedArtist, value); }
        }

        public ObservableCollection<Audio> NewsTracks
        {
            get { return _newsTracks; }
            set { Set(ref _newsTracks, value); }
        }

        public ObservableCollection<Audio> WallTracks
        {
            get { return _wallTracks; }
            set { Set(ref _wallTracks, value); }
        }

        public ObservableCollection<Audio> FavoritesTracks
        {
            get { return _favoritesTracks; }
            set { Set(ref _favoritesTracks, value); }
        }

        public MusicViewModel()
        {
            _cancellationToken = new CancellationTokenSource();

            InitializeCommands();
            InitializeMessageInterception();

            RegisterTasks("audio", "albums", "news", "wall", "favorites");
        }

        public override async void Activate()
        {
            if (Albums.IsNullOrEmpty())
                await LoadAlbums();

            if (Artists.IsNullOrEmpty())
                await LoadArtists(_cancellationToken.Token);
        }

        public override void Deactivate()
        {
            CancelAsync();

            MessengerInstance.Unregister<UserTracksChangedMessage>(this, OnUserTracksChanged);
        }

        private void InitializeCommands()
        {
            PlayAudioCommand = new RelayCommand<Audio>(audio =>
            {
                AudioService.Play(audio);

                switch (SelectedTabIndex)
                {
                    case 0:
                        var searchControl = LocalSearchControl.GetForCurrentView();
                        if (searchControl != null && searchControl.IsFiltering)
                        {
                            AudioService.SetCurrentPlaylist((searchControl.Source.View).Cast<Audio>());
                        }
                        else
                            AudioService.SetCurrentPlaylist(Tracks);
                        break;

                    case 1:
                        if (SelectedArtist != null)
                            AudioService.SetCurrentPlaylist(SelectedArtist.Tracks);
                        break;

                    case 2:
                        AudioService.SetCurrentPlaylist(NewsTracks);
                        break;

                    case 3:
                        AudioService.SetCurrentPlaylist(WallTracks);
                        break;

                    case 4:
                        AudioService.SetCurrentPlaylist(FavoritesTracks);
                        break;
                }
            });

            LoadMoreAlbumsCommand = new RelayCommand(() => LoadMoreAlbums());

            RefreshCommand = new RelayCommand(() =>
            {
                CancelAsync();
                LoadTracks(_cancellationToken.Token);
                LoadArtists(_cancellationToken.Token);
            });

            AddAlbumCommand = new RelayCommand(AddNewAlbum);

            EditAlbumCommand = new RelayCommand<OvkAudioAlbum>(EditAlbum);

            RemoveAlbumCommand = new RelayCommand<OvkAudioAlbum>(RemoveAlbum);

            PlayAlbumCommand = new RelayCommand<OvkAudioAlbum>(PlayAlbum);

            AddAlbumToNowPlayingCommand = new RelayCommand<OvkAudioAlbum>(AddAlbumToNowPlaying);

            PlayArtistCommand = new RelayCommand<AudioArtist>(artist =>
            {
                AudioService.Play(artist.Tracks.First());
                AudioService.SetCurrentPlaylist(artist.Tracks);
            });

            AddArtistToNowPlayingCommand = new RelayCommand<AudioArtist>(artist =>
            {
                foreach (var track in artist.Tracks)
                {
                    AudioService.Playlist.Add(track);
                }
            });

            DownloadAlbumCommand = new RelayCommand<OvkAudioAlbum>(DownloadAlbum);

            DownloadArtistCommand = new RelayCommand<AudioArtist>(async artist =>
            {
                if (artist?.Tracks == null || artist.Tracks.Count == 0)
                    return;

                await ViewModelLocator.Main.DownloadTracksAsync(artist.Tracks, artist.Title);
            });

            DownloadCurrentCommand = new RelayCommand(DownloadCurrentList);

            DownloadAllMyTracksCommand = new RelayCommand(DownloadAllMyTracks);
        }

        private void InitializeMessageInterception()
        {
            MessengerInstance.Register<UserTracksChangedMessage>(this, OnUserTracksChanged);
        }

        private async void OnUserTracksChanged(UserTracksChangedMessage message)
        {
            if (SelectedAlbum.Id == -1)
            {
                CancelAsync();
                await LoadTracks(_cancellationToken.Token);
            }
        }

        private async Task LoadAlbums()
        {
            IsWorking = true;
            OnTaskStarted("albums");

            try
            {
                var albums = await DataService.GetAllUserAlbumsAsync();

                _totalAlbumsCount = albums.Count;

                albums.Insert(0, new OvkAudioAlbum() { Id = -1, Title = MainResources.MyMusicAllTracks });

                Albums = new ObservableCollection<OvkAudioAlbum>(albums);

                SelectedAlbum = albums.First();
            }
            catch (Exception ex)
            {
                LoggingService.Log(ex);

                OnTaskError("albums", ErrorResources.LoadAlbumsErrorCommon);
            }

            IsWorking = false;
            OnTaskFinished("albums");
        }

        private async Task LoadMoreAlbums()
        {
            if (Albums == null || Albums.Count - 1 >= _totalAlbumsCount)
                return;

            IsWorking = true;

            try
            {
                var response = await DataService.GetUserAlbums(0, 100, Albums.Count - 1);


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

        private async Task LoadTracks(CancellationToken token)
        {
            if (SelectedAlbum == null)
                return;

            IsWorking = true;
            OnTaskStarted("audio");

            try
            {
                var albumId = SelectedAlbum.Id > 0 ? SelectedAlbum.Id : 0;
                var firstPage = true;
                var loaded = await DataService.GetAllUserTracksAsync(albumId, 0, token, page =>
                {
                    if (token.IsCancellationRequested)
                        return;

                    if (firstPage)
                    {
                        firstPage = false;
                        Tracks = new ObservableCollection<Audio>(page);
                        OnTaskFinished("audio");
                        IsWorking = false;

                        if (AudioService.CurrentAudio == null && Tracks.Count > 0)
                        {
                            AudioService.SetCurrentPlaylist(Tracks.ToList());
                            AudioService.CurrentAudio = Tracks.First();
                            AudioService.CurrentAudio.IsPlaying = true;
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
                    Tracks = null;
                }
            }
            catch (Exception ex)
            {
                LoggingService.Log(ex);

                OnTaskError("audio", ErrorResources.LoadAudiosErrorCommon);
            }

            IsWorking = false;
            OnTaskFinished("audio");
        }

        private async void LoadNewsAudios(CancellationToken token)
        {
            IsWorking = true;
            OnTaskStarted("news");

            NewsTracks = new ObservableCollection<Audio>();

            try
            {
                var nextFrom = string.Empty;
                int count = 150;
                int requestsCount = 0;

                while (NewsTracks != null && NewsTracks.Count < MAX_NEWS_AUDIOS)
                {
                    if (token.IsCancellationRequested)
                    {
                        Debug.WriteLine("News audio cancelled");
                        break;
                    }

                    var a = await DataService.GetNewsAudio(count, nextFrom, token);
                    if (a.Items.IsNullOrEmpty())
                        break;
                    else if (a.Items.Count > 0)
                    {
                        OnTaskFinished("news");
                    }

                    if (token.IsCancellationRequested)
                    {
                        Debug.WriteLine("News audio cancelled");
                        break;
                    }

                    nextFrom = a.NextFrom;

                    foreach (var audio in a.Items)
                    {
                        NewsTracks.Add(audio);
                    }

                    requestsCount++;

                    if (requestsCount >= 2) //не больше 2-х запросов в секунду
                    {
                        requestsCount = 0;
                        await Task.Delay(1000);
                    }

                    Debug.WriteLine("Loading more audios from news");
                }

                if (NewsTracks.IsNullOrEmpty() && !token.IsCancellationRequested)
                    OnTaskError("news", ErrorResources.LoadAudiosErrorEmpty);
            }
            catch (Exception ex)
            {
                LoggingService.Log(ex);
                OnTaskError("news", ErrorResources.LoadAudiosErrorCommon);
            }

            IsWorking = false;
            OnTaskFinished("news");
        }

        private async void LoadWallAudios(CancellationToken token)
        {
            IsWorking = true;
            OnTaskStarted("wall");

            WallTracks = new ObservableCollection<Audio>();

            try
            {
                int offset = 0;
                int count = 50;
                int requestsCount = 0;

                while (WallTracks != null && WallTracks.Count < MAX_WALL_AUDIOS)
                {
                    var a = await DataService.GetWallAudio(count, offset, 0, token);
                    if (a == null || a.Count == 0)
                        break;
                    else if (a.Count > 0)
                    {
                        OnTaskFinished("wall");
                    }

                    if (token.IsCancellationRequested)
                    {
                        Debug.WriteLine("Wall audios cancelled");
                        break;
                    }

                    offset += count;

                    foreach (var audio in a)
                    {
                        WallTracks.Add(audio);
                    }

                    requestsCount++;

                    if (requestsCount >= 2) //не больше 2-х запросов в секунду
                    {
                        requestsCount = 0;
                        await Task.Delay(1000);
                    }

                    Debug.WriteLine("Loading more audios from wall");
                }

                if (WallTracks.IsNullOrEmpty() && !token.IsCancellationRequested)
                    OnTaskError("wall", ErrorResources.LoadAudiosErrorEmpty);
            }
            catch (Exception ex)
            {
                OnTaskError("wall", ErrorResources.LoadAudiosErrorCommon);

                LoggingService.Log(ex);
            }

            IsWorking = false;
            OnTaskFinished("wall");
        }

        private async void LoadFavoritesAudios(CancellationToken token)
        {
            IsWorking = true;
            OnTaskStarted("favorites");

            FavoritesTracks = new ObservableCollection<Audio>();

            try
            {
                int offset = 0;
                int count = 50;
                int requestsCount = 0;

                while (FavoritesTracks != null && FavoritesTracks.Count < MAX_WALL_AUDIOS)
                {
                    var a = await DataService.GetFavoritesAudio(count, offset, 0, token);
                    if (a == null || a.Count == 0)
                        break;
                    else if (a.Count > 0)
                    {
                        OnTaskFinished("favorites");
                    }

                    if (token.IsCancellationRequested)
                    {
                        Debug.WriteLine("Favorites audios cancelled");
                        break;
                    }

                    offset += count;

                    foreach (var audio in a)
                    {
                        FavoritesTracks.Add(audio);
                    }

                    requestsCount++;

                    if (requestsCount >= 2) //не больше 2-х запросов в секунду
                    {
                        requestsCount = 0;
                        await Task.Delay(1000);
                    }

                    Debug.WriteLine("Loading more audios from favorites");
                }

                if (FavoritesTracks.IsNullOrEmpty() && !token.IsCancellationRequested)
                    OnTaskError("favorites", ErrorResources.LoadAudiosErrorEmpty);
            }
            catch (Exception ex)
            {
                LoggingService.Log(ex);

                OnTaskError("favorites", ErrorResources.LoadAudiosErrorCommon);
            }

            IsWorking = false;
            OnTaskFinished("favorites");
        }

        private async Task LoadArtists(CancellationToken token)
        {
            try
            {
                var tracks = await DataService.GetAllUserTracksAsync(0, 0, token);

                if (tracks == null || tracks.Count == 0 || token.IsCancellationRequested)
                {
                    return;
                }

                var artists = await DataService.GetArtistsFromTracks(tracks, token);
                if (artists != null)
                {
                    Artists = new ObservableCollection<AudioArtist>(artists);

                    SelectedArtist = Artists.FirstOrDefault();
                }
            }
            catch (Exception ex)
            {
                LoggingService.Log(ex);
            }
        }

        private void CancelAsync()
        {
            if (_cancellationToken != null)
                _cancellationToken.Cancel();

            _cancellationToken = new CancellationTokenSource();
        }

        private async void AddNewAlbum()
        {
            var album = new OvkAudioAlbum() { Title = "New album" };

            var flyout = new FlyoutControl();
            flyout.FlyoutContent = new EditAlbumView(album);
            var result = await flyout.ShowAsync();
            if (result is bool confirmed && confirmed)
            {
                try
                {
                    var newAlbumId = await DataService.AddAlbum(album.Title);
                    if (newAlbumId != 0)
                    {
                        album.Id = newAlbumId;
                        album.OwnerId = Settings.Instance.AccessToken?.UserId ?? 0;
                        Albums.Insert(Math.Min(1, Albums.Count), album);
                    }
                }
                catch (Exception ex)
                {
                    LoggingService.Log(ex);
                }
            }
        }

        private async void EditAlbum(OvkAudioAlbum album)
        {
            var flyout = new FlyoutControl();
            flyout.FlyoutContent = new EditAlbumView(album);

            var result = await flyout.ShowAsync();
            if (result != null && (bool)result)
            {
                try
                {
                    if (await DataService.EditAlbum(album.Id, album.Title))
                    {
                        Albums[Albums.IndexOf(album)].Title = album.Title;
                    }
                }
                catch (Exception ex)
                {
                    LoggingService.Log(ex);
                }
            }
        }

        private async void RemoveAlbum(OvkAudioAlbum album)
        {
            try
            {
                var result = await DataService.DeleteAlbum(album.Id);
                if (result)
                {
                    Albums.Remove(Albums.FirstOrDefault(a => a.Id == album.Id));

                    SelectedAlbum = Albums.FirstOrDefault();
                }
            }
            catch (Exception ex)
            {
                LoggingService.Log(ex);
            }
        }

        private async void PlayAlbum(OvkAudioAlbum album)
        {
            try
            {
                var items = await DataService.GetAllUserTracksAsync(albumId: album.Id, ownerId: album.OwnerId);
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
            try
            {
                var items = await DataService.GetAllUserTracksAsync(albumId: album.Id, ownerId: album.OwnerId);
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

        private async void DownloadAlbum(OvkAudioAlbum album)
        {
            if (album == null)
                return;

            await ViewModelLocator.Main.DownloadUserAlbumAsync(album);
        }

        private async void DownloadAllMyTracks()
        {
            var allSongsAlbum = new OvkAudioAlbum
            {
                Id = -1,
                Title = MainResources.MainMenuMyMusic
            };

            await ViewModelLocator.Main.DownloadUserAlbumAsync(allSongsAlbum);
        }

        private async void DownloadCurrentList()
        {
            switch (SelectedTabIndex)
            {
                case 0:
                    if (SelectedAlbum != null)
                        await ViewModelLocator.Main.DownloadUserAlbumAsync(SelectedAlbum);
                    else
                        await ViewModelLocator.Main.DownloadTracksAsync(Tracks, MainResources.MainMenuMyMusic);
                    break;

                case 1:
                    if (SelectedArtist != null)
                        await ViewModelLocator.Main.DownloadTracksAsync(SelectedArtist.Tracks, SelectedArtist.Title);
                    break;

                case 2:
                    await ViewModelLocator.Main.DownloadTracksAsync(NewsTracks, MainResources.NewsTab);
                    break;

                case 3:
                    await ViewModelLocator.Main.DownloadTracksAsync(WallTracks, MainResources.WallTab);
                    break;

                case 4:
                    await ViewModelLocator.Main.DownloadTracksAsync(FavoritesTracks, MainResources.FavoritesTab);
                    break;
            }
        }

        #region Drag&Drop

        public void DragOver(IDropInfo dropInfo)
        {
            if (dropInfo.Data is Audio && !ViewModelLocator.Main.ShowShareBar)
            {
                if (dropInfo.TargetCollection == Albums && (dropInfo.TargetItem is OvkAudioAlbum && ((OvkAudioAlbum)dropInfo.TargetItem).Id >= -1))
                {
                    dropInfo.Effects = DragDropEffects.Move;
                    dropInfo.DropTargetAdorner = DropTargetAdorners.Highlight;
                }
            }
        }

        public async void Drop(IDropInfo dropInfo)
        {
            if (dropInfo.Data is Audio)
            {
                var source = (Audio)dropInfo.Data;
                IEnumerable targetCollection = dropInfo.TargetCollection;

                if (targetCollection is ListCollectionView)
                {
                    var c = (ListCollectionView)targetCollection;
                    targetCollection = c.SourceCollection;
                }

                if (targetCollection == Albums && dropInfo.TargetItem is OvkAudioAlbum target)
                {
                    long targetId = target.Id;
                    try
                    {
                        if (targetId < 0)
                            targetId = 0;

                        if (long.TryParse(source.Id, out var audioId) &&
                            await DataService.MoveToAlbum(targetId, new List<long>() { audioId }))
                        {
                            if (SelectedAlbum != null && SelectedAlbum.Id > 0 && dropInfo.DragInfo.SourceCollection is ListCollectionView view)
                                view.Remove(source);
                        }
                        else
                        {
                            LoggingService.Log("Unable to move track to album.");
                        }
                    }
                    catch (Exception ex)
                    {
                        LoggingService.Log(ex);
                    }
                }
            }
        }

        #endregion
    }
}
