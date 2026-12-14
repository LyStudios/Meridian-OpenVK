using System;
using System.Collections.ObjectModel;
using System.Threading;
using GalaSoft.MvvmLight.Command;
using Meridian.Helpers;
using Meridian.Model;
using Meridian.Resources.Localization;
using Meridian.Services;
using Meridian.ViewModel.Messages;

namespace Meridian.ViewModel.Flyouts
{
    public class LyricsViewModel : ViewModelBase
    {
        private Audio _track;
        private string _lyrics;
        private ObservableCollection<LyricLine> _syncedLyrics = new ObservableCollection<LyricLine>();
        private bool _isSyncedLyrics;
        private bool _isPlainLyrics;
        private bool _isLyricsEmpty;
        private string _statusText;
        private string _sourceText;
        private int _activeLineIndex = -1;
        private CancellationTokenSource _cts;

        public event EventHandler<int> ActiveLineChanged;

        public RelayCommand<LyricLine> SeekToLyricCommand { get; private set; }

        public Audio Track
        {
            get { return _track; }
            set
            {
                if (Set(ref _track, value))
                    LoadLyrics();
            }
        }

        public string Lyrics
        {
            get { return _lyrics; }
            set { Set(ref _lyrics, value); }
        }

        public ObservableCollection<LyricLine> SyncedLyrics
        {
            get { return _syncedLyrics; }
            private set { Set(ref _syncedLyrics, value); }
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

        public string StatusText
        {
            get { return _statusText; }
            private set { Set(ref _statusText, value); }
        }

        public string SourceText
        {
            get { return _sourceText; }
            private set { Set(ref _sourceText, value); }
        }

        public LyricsViewModel()
        {
            SeekToLyricCommand = new RelayCommand<LyricLine>(line =>
            {
                if (line == null || !IsViewingCurrentAudio())
                    return;

                AudioService.CurrentAudioPosition = line.Timestamp;
                UpdateActiveLine(line.Timestamp, forceNotify: true);
                ViewModelLocator.Main.UpdateDiscordPresence();
            });

            MessengerInstance.Register<PlayerPositionChangedMessage>(this, OnPlayerPositionChanged);
        }

        public void DisposeSubscriptions()
        {
            MessengerInstance.Unregister<PlayerPositionChangedMessage>(this, OnPlayerPositionChanged);
            CancelLoad();
        }

        private void OnPlayerPositionChanged(PlayerPositionChangedMessage message)
        {
            if (IsSyncedLyrics && IsViewingCurrentAudio())
                UpdateActiveLine(message.NewPosition);
        }

        private bool IsViewingCurrentAudio()
        {
            var current = AudioService.CurrentAudio;
            if (current == null || Track == null)
                return false;

            if (ReferenceEquals(current, Track))
                return true;

            if (!string.IsNullOrEmpty(current.Id) && !string.IsNullOrEmpty(Track.Id) && current.Id == Track.Id)
                return true;

            return string.Equals(current.Artist, Track.Artist, StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(current.Title, Track.Title, StringComparison.OrdinalIgnoreCase);
        }

        private async void LoadLyrics()
        {
            CancelLoad();

            SyncedLyrics = new ObservableCollection<LyricLine>();
            Lyrics = null;
            IsSyncedLyrics = false;
            IsPlainLyrics = false;
            IsLyricsEmpty = false;
            StatusText = null;
            SourceText = null;
            _activeLineIndex = -1;

            if (Track == null)
                return;

            _cts = new CancellationTokenSource();
            var token = _cts.Token;

            IsWorking = true;
            try
            {
                var result = await LyricsService.GetLyricsAsync(Track, token);
                if (token.IsCancellationRequested)
                    return;

                if (result.IsSynced)
                {
                    SyncedLyrics = new ObservableCollection<LyricLine>(result.SyncedLines);
                    IsSyncedLyrics = true;
                    SourceText = string.Format(MainResources.LyricsSourceSynced, result.SourceName ?? "LRCLIB");

                    if (IsViewingCurrentAudio())
                        UpdateActiveLine(AudioService.CurrentAudioPosition, forceNotify: true);
                }
                else if (!string.IsNullOrWhiteSpace(result.PlainLyrics))
                {
                    Lyrics = result.PlainLyrics;
                    IsPlainLyrics = true;
                    SourceText = result.SourceName ?? "LRCLIB";
                }
                else
                {
                    IsLyricsEmpty = true;
                    StatusText = result.IsInstrumental ? MainResources.LyricsInstrumental : MainResources.LyricsNotFound;
                    SourceText = result.IsInstrumental ? (result.SourceName ?? "LRCLIB") : null;
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                LoggingService.Log(ex);
                IsLyricsEmpty = true;
                StatusText = MainResources.LyricsNotFound;
            }
            finally
            {
                if (!token.IsCancellationRequested)
                    IsWorking = false;
            }
        }

        private void UpdateActiveLine(TimeSpan position, bool forceNotify = false)
        {
            if (SyncedLyrics == null || SyncedLyrics.Count == 0)
                return;

            int newIndex = LrcParser.FindActiveLineIndex(SyncedLyrics, position);
            if (newIndex == _activeLineIndex && !forceNotify)
                return;

            for (int i = 0; i < SyncedLyrics.Count; i++)
            {
                SyncedLyrics[i].IsActive = (i == newIndex);
                SyncedLyrics[i].IsPast = (newIndex >= 0 && i < newIndex);
            }

            _activeLineIndex = newIndex;
            if (newIndex >= 0)
                ActiveLineChanged?.Invoke(this, newIndex);
        }

        private void CancelLoad()
        {
            if (_cts != null)
            {
                try
                {
                    _cts.Cancel();
                    _cts.Dispose();
                }
                catch
                {
                }
                _cts = null;
            }
        }
    }
}
