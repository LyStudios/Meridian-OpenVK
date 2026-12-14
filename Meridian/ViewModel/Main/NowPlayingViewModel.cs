using System;
using System.Collections.ObjectModel;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using GalaSoft.MvvmLight.Command;
using GongSolutions.Wpf.DragDrop;
using Meridian.Domain;
using Meridian.Helpers;
using Meridian.Model;
using Meridian.Resources.Localization;
using Meridian.Services;
using Meridian.ViewModel.Messages;
using Neptune.Desktop.Storage;

namespace Meridian.ViewModel.Main
{
    public class NowPlayingViewModel : ViewModelBase, IDropTarget
    {
        private ImageSource _artistImage;
        private string _lastArtist;
        private CancellationTokenSource _cancellationToken;
        private CancellationTokenSource _lyricsCts;
        private bool _artRequested;

        private int _selectedTabIndex;
        private ObservableCollection<LyricLine> _syncedLyrics = new ObservableCollection<LyricLine>();
        private string _plainLyrics;
        private bool _isLyricsLoading;
        private bool _isSyncedLyrics;
        private bool _isPlainLyrics;
        private bool _isLyricsEmpty;
        private string _lyricsStatusText;
        private string _lyricsSourceText;
        private int _activeLyricIndex = -1;
        private string _loadedLyricsTrackKey;

        public event EventHandler<int> ActiveLyricIndexChanged;

        public event EventHandler LyricsLoaded;

        public event EventHandler TrackHeaderChanged;

        #region Commands

        public RelayCommand<Audio> PlayAudioCommand { get; private set; }

        public RelayCommand ClearCommand { get; private set; }

        public RelayCommand<LyricLine> SeekToLyricCommand { get; private set; }

        public RelayCommand RefreshLyricsCommand { get; private set; }

        #endregion

        public ImageSource ArtistImage
        {
            get { return _artistImage; }
            set { Set(ref _artistImage, value); }
        }

        public int SelectedTabIndex
        {
            get { return _selectedTabIndex; }
            set
            {
                if (Set(ref _selectedTabIndex, value) && value == 1)
                {
                    LoadCurrentTrackLyrics(forceReload: false);
                }
            }
        }

        public ObservableCollection<LyricLine> SyncedLyrics
        {
            get { return _syncedLyrics; }
            private set { Set(ref _syncedLyrics, value); }
        }

        public string PlainLyrics
        {
            get { return _plainLyrics; }
            private set { Set(ref _plainLyrics, value); }
        }

        public bool IsLyricsLoading
        {
            get { return _isLyricsLoading; }
            private set { Set(ref _isLyricsLoading, value); }
        }

        public bool IsSyncedLyrics
        {
            get { return _isSyncedLyrics; }
            private set { Set(ref _isSyncedLyrics, value); }
        }

        public bool IsPlainLyrics
        {
            get { return _isPlainLyrics; }
            private set { Set(ref _isPlainLyrics, value); }
        }

        public bool IsLyricsEmpty
        {
            get { return _isLyricsEmpty; }
            private set { Set(ref _isLyricsEmpty, value); }
        }

        public string LyricsStatusText
        {
            get { return _lyricsStatusText; }
            private set { Set(ref _lyricsStatusText, value); }
        }

        public string LyricsSourceText
        {
            get { return _lyricsSourceText; }
            private set { Set(ref _lyricsSourceText, value); }
        }

        public int ActiveLyricIndex
        {
            get { return _activeLyricIndex; }
            private set { Set(ref _activeLyricIndex, value); }
        }

        public NowPlayingViewModel()
        {
            _cancellationToken = new CancellationTokenSource();

            InitializeCommands();
        }

        public override void Activate()
        {
            ViewModelLocator.Main.ShowWindowButtons = false;

            GetArtistImage(_cancellationToken.Token);

            InitializeMessageInterception();

            if (SelectedTabIndex == 1)
                LoadCurrentTrackLyrics(forceReload: false);
        }

        public override void Deactivate()
        {
            DeinitializeMessageInterception();

            ViewModelLocator.Main.ShowWindowButtons = true;

            CancelAsync();
            CancelLyrics();
        }

        private void InitializeCommands()
        {
            PlayAudioCommand = new RelayCommand<Audio>(audio =>
            {
                AudioService.Play(audio);
            });

            ClearCommand = new RelayCommand(() =>
            {
                AudioService.Playlist.Clear();
            });

            SeekToLyricCommand = new RelayCommand<LyricLine>(line =>
            {
                if (line == null || AudioService.CurrentAudio == null)
                    return;

                AudioService.CurrentAudioPosition = line.Timestamp;
                UpdateActiveLyricLine(line.Timestamp, forceNotify: true);
                ViewModelLocator.Main.UpdateDiscordPresence();
            });

            RefreshLyricsCommand = new RelayCommand(() =>
            {
                LoadCurrentTrackLyrics(forceReload: true);
            });
        }

        #region Messages

        private void InitializeMessageInterception()
        {
            MessengerInstance.Register<PlayerPositionChangedMessage>(this, OnPlayerPositionChanged);
            MessengerInstance.Register<CurrentAudioChangedMessage>(this, OnCurrentAudioChanged);
        }

        private void DeinitializeMessageInterception()
        {
            MessengerInstance.Unregister<PlayerPositionChangedMessage>(this, OnPlayerPositionChanged);
            MessengerInstance.Unregister<CurrentAudioChangedMessage>(this, OnCurrentAudioChanged);
        }

        private void OnPlayerPositionChanged(PlayerPositionChangedMessage message)
        {
            if (IsSyncedLyrics && SelectedTabIndex == 1)
            {
                UpdateActiveLyricLine(message.NewPosition);
            }

            if (message.NewPosition.TotalSeconds >= 3)
            {
                if (!_artRequested)
                {
                    CancelAsync();
                    _artRequested = true;
                    GetArtistImage(_cancellationToken.Token);
                }
            }
        }

        private void OnCurrentAudioChanged(CurrentAudioChangedMessage message)
        {
            _artRequested = false;
            _loadedLyricsTrackKey = null;
            TrackHeaderChanged?.Invoke(this, EventArgs.Empty);

            if (SelectedTabIndex == 1)
                LoadCurrentTrackLyrics(forceReload: false);
            else
                ResetLyricsState();
        }

        #endregion

        private async void LoadCurrentTrackLyrics(bool forceReload)
        {
            var audio = AudioService.CurrentAudio;
            if (audio == null)
            {
                ResetLyricsState();
                IsLyricsEmpty = true;
                LyricsStatusText = MainResources.LyricsNotFound;
                return;
            }

            var trackKey = (audio.Artist ?? string.Empty) + "|" + (audio.Title ?? string.Empty);
            if (!forceReload && string.Equals(_loadedLyricsTrackKey, trackKey, StringComparison.OrdinalIgnoreCase) && !IsLyricsLoading)
            {
                if (IsSyncedLyrics)
                    UpdateActiveLyricLine(AudioService.CurrentAudioPosition, forceNotify: true);
                return;
            }

            CancelLyrics();
            _lyricsCts = new CancellationTokenSource();
            var token = _lyricsCts.Token;

            _loadedLyricsTrackKey = trackKey;
            ResetLyricsState();
            IsLyricsLoading = true;

            try
            {
                var result = await LyricsService.GetLyricsAsync(audio, token, bypassCache: forceReload);
                if (token.IsCancellationRequested)
                    return;

                if (result.IsSynced)
                {
                    SyncedLyrics = new ObservableCollection<LyricLine>(result.SyncedLines);
                    IsSyncedLyrics = true;
                    IsPlainLyrics = false;
                    IsLyricsEmpty = false;
                    LyricsSourceText = string.Format(MainResources.LyricsSourceSynced, result.SourceName ?? "LRCLIB");
                    UpdateActiveLyricLine(AudioService.CurrentAudioPosition, forceNotify: true);
                    LyricsLoaded?.Invoke(this, EventArgs.Empty);
                }
                else if (!string.IsNullOrWhiteSpace(result.PlainLyrics))
                {
                    PlainLyrics = result.PlainLyrics;
                    IsSyncedLyrics = false;
                    IsPlainLyrics = true;
                    IsLyricsEmpty = false;
                    LyricsSourceText = result.SourceName ?? "LRCLIB";
                    LyricsLoaded?.Invoke(this, EventArgs.Empty);
                }
                else
                {
                    IsSyncedLyrics = false;
                    IsPlainLyrics = false;
                    IsLyricsEmpty = true;
                    LyricsStatusText = result.IsInstrumental
                        ? MainResources.LyricsInstrumental
                        : MainResources.LyricsNotFound;
                    LyricsSourceText = result.IsInstrumental ? (result.SourceName ?? "LRCLIB") : null;
                    LyricsLoaded?.Invoke(this, EventArgs.Empty);
                }
            }
            catch (OperationCanceledException)
            {
                // Ignore cancelled fetch on track switch
            }
            catch (Exception ex)
            {
                LoggingService.Log(ex);
                IsLyricsEmpty = true;
                LyricsStatusText = MainResources.LyricsNotFound;
            }
            finally
            {
                if (!token.IsCancellationRequested)
                    IsLyricsLoading = false;
            }
        }

        private void ResetLyricsState()
        {
            SyncedLyrics = new ObservableCollection<LyricLine>();
            PlainLyrics = null;
            IsSyncedLyrics = false;
            IsPlainLyrics = false;
            IsLyricsEmpty = false;
            LyricsStatusText = null;
            LyricsSourceText = null;
            ActiveLyricIndex = -1;
        }

        private void UpdateActiveLyricLine(TimeSpan position, bool forceNotify = false)
        {
            if (SyncedLyrics == null || SyncedLyrics.Count == 0)
                return;

            int newIndex = LrcParser.FindActiveLineIndex(SyncedLyrics, position);
            if (newIndex == _activeLyricIndex && !forceNotify)
                return;

            for (int i = 0; i < SyncedLyrics.Count; i++)
            {
                SyncedLyrics[i].IsActive = (i == newIndex);
                SyncedLyrics[i].IsPast = (newIndex >= 0 && i < newIndex);
            }

            ActiveLyricIndex = newIndex;
            if (newIndex >= 0)
                ActiveLyricIndexChanged?.Invoke(this, newIndex);
        }

        private async void GetArtistImage(CancellationToken token)
        {
            var audio = AudioService.CurrentAudio;

            if (audio == null)
                return;

            if (audio.Artist == _lastArtist)
                return;

            _lastArtist = audio.Artist;
            string imageType = "big";

            try
            {
                var cachedImage = await CacheService.GetCachedImage("artists/" + CacheService.GetSafeFileName(audio.Artist + "_" + imageType + ".jpg"));
                if (cachedImage != null)
                {
                    var lastUpdateTime = FileStorage.GetFileUpdateTime("artists/" + CacheService.GetSafeFileName(audio.Artist + "_" + imageType + ".jpg"));
                    if ((DateTime.Now - lastUpdateTime).TotalDays < 14)
                    {
                        ArtistImage = cachedImage;
                        return;
                    }
                }

                if (Settings.Instance.DownloadArtistArt)
                {
                    var imageUri = audio.AlbumCover ?? await DataService.GetArtistImage(audio.Artist, true);
                    if (imageUri != null)
                    {
                        if (token.IsCancellationRequested)
                            return;

                        cachedImage = await CacheService.CacheImage(imageUri.OriginalString, "artists/" + CacheService.GetSafeFileName(audio.Artist + "_" + imageType + ".jpg"));

                        if (token.IsCancellationRequested)
                            return;

                        ArtistImage = cachedImage;
                        return;
                    }
                }

                ArtistImage = null;
            }
            catch (Exception ex)
            {
                LoggingService.Log(ex);
            }
        }

        private void CancelAsync()
        {
            _cancellationToken.Cancel();
            _cancellationToken = new CancellationTokenSource();
        }

        private void CancelLyrics()
        {
            if (_lyricsCts != null)
            {
                try
                {
                    _lyricsCts.Cancel();
                    _lyricsCts.Dispose();
                }
                catch
                {
                    // Ignore
                }
                _lyricsCts = null;
            }
        }

        #region Drag&Drop

        public void DragOver(IDropInfo dropInfo)
        {
            if (dropInfo.Data is Audio)
            {
                dropInfo.Effects = DragDropEffects.Move;
                dropInfo.DropTargetAdorner = DropTargetAdorners.Insert;
            }
        }

        public void Drop(IDropInfo dropInfo)
        {
            if (dropInfo.Data is Audio)
            {
                var source = (Audio)dropInfo.Data;
                var target = (Audio)dropInfo.TargetItem;
                if (source == target)
                    return;

                int index = ViewModelLocator.Main.CurrentPlaylist.IndexOf(target);
                if (index >= 0)
                {
                    ViewModelLocator.Main.CurrentPlaylist.Remove(source);
                    ViewModelLocator.Main.CurrentPlaylist.Insert(index, source);
                }
            }
        }

        #endregion
    }
}
