using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using GalaSoft.MvvmLight.Command;
using Meridian.Model;
using Meridian.Resources.Localization;
using Meridian.Services;

namespace Meridian.ViewModel.Main
{
    public class RecommendationsViewModel : ViewModelBase
    {
        private readonly RecommendationsCollection _recommendationsCollection;

        private Recommendation _selectedRecommendation;
        private int _selectedRecommendationIndex;
        private ObservableCollection<Audio> _tracks;
        private CancellationTokenSource _cancellationToken;

        #region Commands

        public RelayCommand<Audio> PlayAudioCommand { get; private set; }

        public RelayCommand RefreshCommand { get; private set; }

        #endregion

        public RecommendationsCollection RecommendationsCollection
        {
            get { return _recommendationsCollection; }
        }

        public Recommendation SelectedRecommendation
        {
            get { return _selectedRecommendation; }
            set
            {
                if (Set(ref _selectedRecommendation, value) && value != null)
                {
                    LoadRecommendation(value);
                }
            }
        }

        public int SelectedRecommendationIndex
        {
            get { return _selectedRecommendationIndex; }
            set { Set(ref _selectedRecommendationIndex, value); }
        }

        public ObservableCollection<Audio> Tracks
        {
            get { return _tracks; }
            set { Set(ref _tracks, value); }
        }

        public RecommendationsViewModel()
        {
            _cancellationToken = new CancellationTokenSource();
            _recommendationsCollection = BuildRecommendationsCollection();

            RegisterTasks("audio");

            InitializeCommands();
        }

        private static RecommendationsCollection BuildRecommendationsCollection()
        {
            var collection = new RecommendationsCollection
            {
                new Recommendation { Title = MainResources.RecommendationsMusicGeneral, Key = "vk", Group = MainResources.RecommendationsMusicGroup },

                new MoodRecommendation { Title = MainResources.MoodsVintage, Key = "vintage" },
                new MoodRecommendation { Title = MainResources.MoodsUrban, Key = "urban" },
                new MoodRecommendation { Title = MainResources.MoodsSad, Key = "sad" },
                new MoodRecommendation { Title = MainResources.MoodsCool, Key = "cool" },
                new MoodRecommendation { Title = MainResources.MoodsDreamy, Key = "dreamy" },
                new MoodRecommendation { Title = MainResources.MoodsNostalgia, Key = "nostalgia" },
                new MoodRecommendation { Title = MainResources.MoodsLoneliness, Key = "loneliness" },
                new MoodRecommendation { Title = MainResources.MoodsOptimism, Key = "optimism" },
                new MoodRecommendation { Title = MainResources.MoodsPsychedelic, Key = "psychedelic" },
                new MoodRecommendation { Title = MainResources.MoodsRomantic, Key = "romantic" },
                new MoodRecommendation { Title = MainResources.MoodsFreedom, Key = "freedom" },
                new MoodRecommendation { Title = MainResources.MoodsSexy, Key = "sexy" },
                new MoodRecommendation { Title = MainResources.MoodsNight, Key = "night" },
                new MoodRecommendation { Title = MainResources.MoodsHappy, Key = "happy" },
                new MoodRecommendation { Title = MainResources.MoodsExtreme, Key = "extreme" },
                new MoodRecommendation { Title = MainResources.MoodsEnergy, Key = "energy" },
                new MoodRecommendation { Title = MainResources.MoodsEpic, Key = "epic" },
                new MoodRecommendation { Title = MainResources.MoodsSport, Key = "sport" }
            };

            foreach (var genre in OvkGenres.GetAll())
            {
                collection.Add(new GenreRecommendation
                {
                    Title = genre.Title,
                    Key = genre.Title,
                    GenreId = genre.Id
                });
            }

            return collection;
        }

        public void Activate()
        {
        }

        public void Deactivate()
        {
            CancelAsync();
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
                if (SelectedRecommendation != null)
                {
                    LoadRecommendation(SelectedRecommendation);
                }
            });
        }

        private void LoadRecommendation(Recommendation recommendation)
        {
            CancelAsync();

            if (recommendation.Group == MainResources.RecommendationsMusicGroup)
            {
                LoadGeneralRecommendations(_cancellationToken.Token);
            }
            else if (recommendation is GenreRecommendation genreRec)
            {
                LoadRecommendationsByGenre(genreRec, _cancellationToken.Token);
            }
            else
            {
                LoadRecommendationsByTag(recommendation.Key, _cancellationToken.Token);
            }
        }

        private async void LoadGeneralRecommendations(CancellationToken token)
        {
            OnTaskStarted("audio");
            Tracks = new ObservableCollection<Audio>();

            try
            {
                var audios = await DataService.GetRecommendations();

                if (token.IsCancellationRequested)
                {
                    Debug.WriteLine("My recommendations cancelled");
                    return;
                }

                if (audios != null && audios.Count > 0)
                {
                    foreach (var audio in audios)
                    {
                        Tracks.Add(audio);
                    }
                }
                else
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

        private async void LoadRecommendationsByGenre(GenreRecommendation genre, CancellationToken token)
        {
            OnTaskStarted("audio");
            Tracks = null;

            try
            {
                var audios = await DataService.GetGenreTracks(genre.GenreId, genre.Key, 100);

                if (token.IsCancellationRequested)
                {
                    Debug.WriteLine("Genre recommendations cancelled");
                    return;
                }

                if (audios != null && audios.Count > 0)
                {
                    Tracks = new ObservableCollection<Audio>(audios);
                }
                else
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

        private async void LoadRecommendationsByTag(string tag, CancellationToken token)
        {
            OnTaskStarted("audio");
            Tracks = null;

            try
            {
                var audios = await DataService.GetTagTopTracks(tag, 100);

                if (token.IsCancellationRequested)
                {
                    Debug.WriteLine("Tag recommendations cancelled");
                    return;
                }

                if (audios != null && audios.Count > 0)
                {
                    Tracks = new ObservableCollection<Audio>(audios);
                }
                else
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
            if (_cancellationToken != null)
                _cancellationToken.Cancel();

            _cancellationToken = new CancellationTokenSource();
        }
    }
}
