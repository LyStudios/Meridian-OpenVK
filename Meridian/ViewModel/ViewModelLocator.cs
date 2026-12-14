using System;
using DeezerLib;
using LastFmLib;
using Meridian.Domain;
using Meridian.Helpers;
using Meridian.Services;
using Meridian.Services.Discord;
using Meridian.ViewModel.Main;
using OpenVkNetApi;

namespace Meridian.ViewModel
{
    public class ViewModelLocator
    {
        private static readonly Lazy<MainViewModel> _main = new Lazy<MainViewModel>(() => new MainViewModel());
        private static readonly Lazy<NowPlayingViewModel> _nowPlaying = new Lazy<NowPlayingViewModel>(() => new NowPlayingViewModel());
        private static readonly Lazy<OpenVkApi> _vkontakte = new Lazy<OpenVkApi>(() =>
            new OpenVkApi(OpenVkUrlHelper.NormalizeInstanceUrl(Settings.Instance.InstanceAddress)));
        private static readonly LastFm _lastFm = new LastFm("a012acc1e5f8a61bc7e58238ce3021d8", "86776d4f43a72633fb37fb28713a7798");
        private static readonly Deezer _deezer = new Deezer("229622", "da90d8606bf99c8e1b403a80e03aefa3");
        private static readonly UpdateService _updateService = new UpdateService();
        private static readonly DiscordRpcService _discordRpcService = new DiscordRpcService();

        public static MainViewModel Main
        {
            get { return _main.Value; }
        }

        public static NowPlayingViewModel NowPlaying
        {
            get { return _nowPlaying.Value; }
        }

        public static OpenVkApi Vkontakte
        {
            get { return _vkontakte.Value; }
        }

        public static LastFm LastFm
        {
            get { return _lastFm; }
        }

        public static Deezer Deezer
        {
            get { return _deezer; }
        }

        public static UpdateService UpdateService
        {
            get { return _updateService; }
        }

        public static DiscordRpcService DiscordRpc
        {
            get { return _discordRpcService; }
        }

        public static void ConfigureInstance(string instanceUrl)
        {
            var normalized = OpenVkUrlHelper.NormalizeInstanceUrl(instanceUrl);
            Settings.Instance.InstanceAddress = normalized;
            Vkontakte.SetBaseUrl(normalized);
        }

        public ViewModelLocator()
        {

        }
    }
}
