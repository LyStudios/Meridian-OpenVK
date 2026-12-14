using System;
using GalaSoft.MvvmLight.Messaging;
using Meridian.ViewModel;
using Meridian.ViewModel.Messages;

namespace Meridian.Model
{
    public class LastFmAccount : Account
    {
        public override async void Login(LoginParams loginParams)
        {
            var lastFm = ViewModelLocator.LastFm;

            var result = await lastFm.Auth.GetMobileSession(loginParams.Login, loginParams.Password);
            if (result == null || result.Key == null)
            {
                throw new ArgumentException("Session key is empty");
            }
            else
            {
                lastFm.SessionKey = result.Key;
                Domain.Settings.Instance.LastFmUsername = result.Username;
                Domain.Settings.Instance.LastFmSession = result.Key;
                Domain.Settings.Instance.Save();

                Messenger.Default.Send(new LoginMessage() { Type = LoginType.LogIn, Service = "lastfm" });
            }
        }
    }
}
