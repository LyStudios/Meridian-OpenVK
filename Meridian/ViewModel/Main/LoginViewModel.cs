using System;
using GalaSoft.MvvmLight.Command;
using Meridian.Domain;
using Meridian.Helpers;
using Meridian.Resources.Localization;
using Meridian.Services;
using Neptune.Messages;
using OpenVkNetApi.Utils;

namespace Meridian.ViewModel.Main
{
    public class LoginViewModel : ViewModelBase
    {
        private string _instanceAddress;
        private string _login;
        private string _password;
        private string _twoFactorCode;
        private bool _showTwoFactor;
        private bool _canLogin;
        private bool _isLoginFormVisible;

        private string _captchaImg;
        private string _captchaKey;
        private bool _showCaptcha;
        private string _loginError;

        #region Commands

        /// <summary>
        /// Команда авторизации
        /// </summary>
        public RelayCommand LoginCommand { get; private set; }

        /// <summary>
        /// Команда перехода к регистрации в OpenVK
        /// </summary>
        public RelayCommand SignUpVkCommand { get; private set; }

        /// <summary>
        /// Команда перехода к форме авторизации
        /// </summary>
        public RelayCommand LoginVkCommand { get; private set; }

        /// <summary>
        /// Команда отмены авторизации
        /// </summary>
        public RelayCommand CancelLoginVkCommand { get; private set; }

        #endregion

        /// <summary>
        /// Адрес инстанции OpenVK
        /// </summary>
        public string InstanceAddress
        {
            get { return _instanceAddress; }
            set
            {
                if (_instanceAddress == value)
                    return;

                _instanceAddress = value;
                UpdateCanLogin();
                RaisePropertyChanged("InstanceAddress");
            }
        }

        /// <summary>
        /// Логин
        /// </summary>
        public string Login
        {
            get { return _login; }
            set
            {
                if (_login == value)
                    return;

                _login = value;
                UpdateCanLogin();
                RaisePropertyChanged("Login");
            }
        }

        /// <summary>
        /// Пароль
        /// </summary>
        public string Password
        {
            get { return _password; }
            set
            {
                if (_password == value)
                    return;

                _password = value;
                UpdateCanLogin();
                RaisePropertyChanged("Password");
            }
        }

        /// <summary>
        /// Код двухфакторной аутентификации (2FA)
        /// </summary>
        public string TwoFactorCode
        {
            get { return _twoFactorCode; }
            set { Set(ref _twoFactorCode, value); }
        }

        /// <summary>
        /// Отображается ли поле ввода кода 2FA
        /// </summary>
        public bool ShowTwoFactor
        {
            get { return _showTwoFactor; }
            set { Set(ref _showTwoFactor, value); }
        }

        /// <summary>
        /// Доступна ли кнопка авторизации
        /// </summary>
        public bool CanLogin
        {
            get { return _canLogin; }
            set
            {
                if (_canLogin == value)
                    return;

                _canLogin = value;
                RaisePropertyChanged("CanLogin");
            }
        }

        /// <summary>
        /// Отображается ли форма авторизации
        /// </summary>
        public bool IsLoginFormVisible
        {
            get { return _isLoginFormVisible; }
            set
            {
                if (_isLoginFormVisible == value)
                    return;

                _isLoginFormVisible = value;
                RaisePropertyChanged("IsLoginFormVisible");
            }
        }

        /// <summary>
        /// Ссылка на капчу
        /// </summary>
        public string CaptchaImg
        {
            get { return _captchaImg; }
            set { Set(ref _captchaImg, value); }
        }

        /// <summary>
        /// Ключ капчи
        /// </summary>
        public string CaptchaKey
        {
            get { return _captchaKey; }
            set { Set(ref _captchaKey, value); }
        }

        /// <summary>
        /// Отображается ли капча
        /// </summary>
        public bool ShowCaptcha
        {
            get { return _showCaptcha; }
            set { Set(ref _showCaptcha, value); }
        }

        public string LoginError
        {
            get { return _loginError; }
            set { Set(ref _loginError, value); }
        }

        public LoginViewModel()
        {
            _instanceAddress = OpenVkUrlHelper.NormalizeInstanceUrl(Settings.Instance.InstanceAddress);
            InitializeCommands();
            UpdateCanLogin();
        }

        private void InitializeCommands()
        {
            LoginCommand = new RelayCommand(DoLogin);
            SignUpVkCommand = new RelayCommand(DoSignUp);

            LoginVkCommand = new RelayCommand(() =>
            {
                InstanceAddress = OpenVkUrlHelper.NormalizeInstanceUrl(Settings.Instance.InstanceAddress);
                IsLoginFormVisible = true;
            });
            CancelLoginVkCommand = new RelayCommand(() =>
            {
                IsLoginFormVisible = false;
                LoginError = null;
                ShowTwoFactor = false;
                TwoFactorCode = null;
                ShowCaptcha = false;
                CaptchaKey = null;
            });
        }

        private void UpdateCanLogin()
        {
            CanLogin = !string.IsNullOrWhiteSpace(Login)
                       && !string.IsNullOrWhiteSpace(Password)
                       && OpenVkUrlHelper.IsValidInstanceUrl(InstanceAddress);
        }

        private async void DoLogin()
        {
            if (string.IsNullOrWhiteSpace(Login) || string.IsNullOrWhiteSpace(Password))
                return;

            if (!OpenVkUrlHelper.IsValidInstanceUrl(InstanceAddress))
            {
                LoginError = ErrorResources.LoginErrorInvalidInstance;
                return;
            }

            IsWorking = true;
            LoginError = null;

            try
            {
                var normalizedInstance = OpenVkUrlHelper.NormalizeInstanceUrl(InstanceAddress);
                InstanceAddress = normalizedInstance;

                await AccountManager.LoginVk(normalizedInstance, Login, Password, ShowTwoFactor ? TwoFactorCode : null);

                ShowTwoFactor = false;
                TwoFactorCode = null;
                ShowCaptcha = false;
                CaptchaKey = null;

                MessengerInstance.Send(new NavigateToPageMessage() { Page = "/Main.MusicView" });
            }
            catch (OvkApiException ex) when (DataService.IsTwoFactorRequiredError(ex))
            {
                ShowTwoFactor = true;
                LoginError = ErrorResources.LoginErrorNeedTwoFactor;
                IsWorking = false;
                IsLoginFormVisible = true;
            }
            catch (OvkApiException ex)
            {
                LoggingService.Log(ex.ToString());

                if (ex.ErrorCode == 5 || string.Equals(ex.OAuthError, "invalid_client", StringComparison.OrdinalIgnoreCase))
                    LoginError = ErrorResources.LoginErrorInvalidClient;
                else
                    LoginError = !string.IsNullOrWhiteSpace(ex.Message) ? ex.Message : ErrorResources.LoginCommonError;

                IsWorking = false;
                IsLoginFormVisible = true;
            }
            catch (Exception ex)
            {
                LoggingService.Log(ex.ToString());
                LoginError = ErrorResources.LoginCommonError;
                IsWorking = false;
                IsLoginFormVisible = true;
            }
        }

        private void DoSignUp()
        {
            var baseUrl = OpenVkUrlHelper.NormalizeInstanceUrl(InstanceAddress);
            ProcessHelper.OpenUrl(baseUrl + "/reg");
        }
    }
}
