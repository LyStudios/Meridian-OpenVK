using Meridian.Services;

namespace Meridian.Model
{
    public class VkAccount : Account
    {
        public override async void Login(LoginParams loginParams)
        {
            var instance = loginParams.AdditionalParams.ContainsKey("instanceUrl")
                ? loginParams.AdditionalParams["instanceUrl"]
                : Domain.Settings.Instance.InstanceAddress;
            var twoFactorCode = loginParams.AdditionalParams.ContainsKey("twoFactorCode")
                ? loginParams.AdditionalParams["twoFactorCode"]
                : null;

            await AccountManager.LoginVk(instance, loginParams.Login, loginParams.Password, twoFactorCode);
        }
    }
}
