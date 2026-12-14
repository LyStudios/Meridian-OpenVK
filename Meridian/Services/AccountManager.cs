using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GalaSoft.MvvmLight.Messaging;
using LastFmLib;
using Meridian.Domain;
using Meridian.Helpers;
using Meridian.Model;
using Meridian.Resources.Localization;
using Meridian.ViewModel;
using Meridian.ViewModel.Messages;
using Neptune.Messages;
using OpenVkNetApi;

namespace Meridian.Services
{
    public static class AccountManager
    {
        private static readonly LastFm _lastFm;

        private static OpenVkApi Api => ViewModelLocator.Vkontakte;

        public static List<Account> Accounts
        {
            get { return Settings.Instance.Accounts; }
        }

        static AccountManager()
        {
            _lastFm = ViewModelLocator.LastFm;
            Initialize();
        }

        private static void Initialize()
        {
            if (!Accounts.Any(a => a is VkAccount))
                Accounts.Add(new VkAccount { Id = "vk", Title = MainResources.SettingsAccountsVk });

            if (!Accounts.Any(a => a is LastFmAccount))
                Accounts.Add(new LastFmAccount { Id = "lastfm", Title = MainResources.SettingsAccountsLastFm });
        }

        public static void RestoreSession()
        {
            var token = Settings.Instance.AccessToken;
            var instanceUrl = OpenVkUrlHelper.NormalizeInstanceUrl(
                !string.IsNullOrWhiteSpace(token?.InstanceUrl)
                    ? token.InstanceUrl
                    : Settings.Instance.InstanceAddress);

            ViewModelLocator.ConfigureInstance(instanceUrl);

            if (token != null && !token.HasExpired)
            {
                Api.SetAccessToken(token.Token);
            }
            else
            {
                Api.SetAccessToken(null);
            }
        }

        public static async Task LoginVk(string instanceUrl, string login, string password, string twoFactorCode = null)
        {
            var normalizedInstance = OpenVkUrlHelper.NormalizeInstanceUrl(instanceUrl);
            ViewModelLocator.ConfigureInstance(normalizedInstance);

            var auth = await Api.AuthorizeAsync(
                login,
                password,
                clientName: "Meridian for OpenVK",
                twoFactorCode: string.IsNullOrWhiteSpace(twoFactorCode) ? null : twoFactorCode.Trim());

            if (auth == null || string.IsNullOrWhiteSpace(auth.AccessToken))
            {
                throw new ArgumentException("AccessToken is empty");
            }

            long userId = auth.UserId;
            if (userId == 0)
            {
                try
                {
                    var profile = await Api.Account.GetProfileInfoAsync();
                    if (profile != null)
                        userId = profile.Id;
                }
                catch (Exception ex)
                {
                    LoggingService.Log(ex);
                }
            }

            var expires = auth.ExpiresIn > 0
                ? DateTime.UtcNow.AddSeconds(auth.ExpiresIn)
                : DateTime.MaxValue;

            var token = new OvkAccessToken
            {
                Token = auth.AccessToken,
                UserId = userId,
                InstanceUrl = normalizedInstance,
                ExpiresIn = expires
            };

            SetLoginVk(token);
        }

        public static void SetLoginVk(OvkAccessToken token)
        {
            if (token == null || string.IsNullOrWhiteSpace(token.Token))
            {
                throw new ArgumentException("AccessToken is empty");
            }

            var instanceUrl = OpenVkUrlHelper.NormalizeInstanceUrl(
                !string.IsNullOrWhiteSpace(token.InstanceUrl)
                    ? token.InstanceUrl
                    : Settings.Instance.InstanceAddress);

            token.InstanceUrl = instanceUrl;
            ViewModelLocator.ConfigureInstance(instanceUrl);
            Api.SetAccessToken(token.Token);

            Settings.Instance.AccessToken = token;
            Settings.Instance.Save();

            Messenger.Default.Send(new LoginMessage() { Type = LoginType.LogIn, Service = "vk" });
        }

        public static async Task LoginLastFm(string login, string password)
        {
            var lastFm = ViewModelLocator.LastFm;

            var result = await lastFm.Auth.GetMobileSession(login, password);
            if (result == null || result.Key == null)
            {
                throw new ArgumentException("Session key is empty");
            }

            _lastFm.SessionKey = result.Key;
            Settings.Instance.LastFmUsername = result.Username;
            Settings.Instance.LastFmSession = result.Key;
            Settings.Instance.Save();

            Messenger.Default.Send(new LoginMessage() { Type = LoginType.LogIn, Service = "lastfm" });
        }

        public static void LogoutLastFm()
        {
            Settings.Instance.LastFmUsername = null;
            Settings.Instance.LastFmSession = null;
            Settings.Instance.Save();

            Messenger.Default.Send(new LoginMessage() { Type = LoginType.LogOut, Service = "lastfm" });
        }

        public static void LogOutVk()
        {
            AudioService.Stop();
            AudioService.CurrentAudio = null;
            AudioService.SetCurrentPlaylist(null);
            AudioService.Clear();

            Api.SetAccessToken(null);
            DataService.ClearArtworkCache();

            Settings.Instance.AccessToken = null;
            Settings.Instance.Save();

            ViewModelLocator.Main.ShowSidebar = false;
            ViewModelLocator.Main.User = null;
            Messenger.Default.Send(new NavigateToPageMessage() { Page = "/Main.LoginView" });
        }

        public static bool IsLoggedInLastFm()
        {
            return !string.IsNullOrEmpty(Settings.Instance.LastFmSession);
        }
    }
}
