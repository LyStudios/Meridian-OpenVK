using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using GalaSoft.MvvmLight.Command;
using Meridian.Model;
using Meridian.Resources.Localization;
using Meridian.Services;
using VkAudio = Meridian.Model.VkAudio;

namespace Meridian.ViewModel.Main
{
    public class PopularAudioViewModel : ViewModelBase
    {
        private ObservableCollection<VkAudio> _tracks;
        private List<OvkGenre> _genres;
        private OvkGenre _selectedGenre;
        private bool _foreignOnly;
        private CancellationTokenSource _cancellationToken = new CancellationTokenSource();

        #region Commands

        public RelayCommand<Audio> PlayAudioCommand { get; private set; }

        public RelayCommand RefreshCommand { get; private set; }

        #endregion

        public ObservableCollection<VkAudio> Tracks
        {
            get { return _tracks; }
            set { Set(ref _tracks, value); }
        }

        public List<OvkGenre> Genres
        {
            get { return _genres; }
            set { Set(ref _genres, value); }
        }

        public OvkGenre SelectedGenre
        {
            get { return _selectedGenre; }
            set
            {
                if (Set(ref _selectedGenre, value))
                {
                    CancelAsync();

                    LoadTracks(_cancellationToken.Token);
                }
            }
        }

        public bool ForeignOnly
        {
            get { return _foreignOnly; }
            set
            {
                if (Set(ref _foreignOnly, value))
                {
                    CancelAsync();

                    LoadTracks(_cancellationToken.Token);
                }
            }
        }

        public PopularAudioViewModel()
        {
            _genres = OvkGenres.GetAll();
            _genres.Insert(0, new OvkGenre() { Title = MainResources.PopularGenresAll });

            _selectedGenre = _genres.First();

            RegisterTasks("audio");

            InitializeCommands();
        }

        public override async void Activate()
        {
            if (Tracks == null || Tracks.Count == 0)
                await LoadTracks(_cancellationToken.Token);
        }

        private void InitializeCommands()
        {
            PlayAudioCommand = new RelayCommand<Audio>(audio =>
            {
                AudioService.Play(audio);
                AudioService.SetCurrentPlaylist(Tracks);
            });

            RefreshCommand = new RelayCommand(() =>
            {
                CancelAsync();
                LoadTracks(_cancellationToken.Token);
            });
        }

        private async Task LoadTracks(CancellationToken token)
        {
            OnTaskStarted("audio");

            try
            {
                var firstPage = true;
                var loaded = await DataService.GetAllPopularTracksAsync(SelectedGenre.Id, ForeignOnly, token, page =>
                {
                    if (token.IsCancellationRequested)
                        return;

                    if (firstPage)
                    {
                        firstPage = false;
                        Tracks = new ObservableCollection<VkAudio>(page);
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

                if (!token.IsCancellationRequested && (loaded == null || loaded.Count == 0))
                {
                    OnTaskError("audio", ErrorResources.LoadAudiosErrorEmpty);
                }
            }
            catch (Exception ex)
            {
                LoggingService.Log(ex);

                OnTaskError("audio", ErrorResources.LoadAudiosErrorCommon);
            }

            OnTaskFinished("audio");
        }

        private void CancelAsync()
        {
            _cancellationToken.Cancel();

            _cancellationToken = new CancellationTokenSource();
        }
    }
}
