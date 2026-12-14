using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Meridian.Model
{
    /// <summary>
    /// Account
    /// </summary>
    public class Account : INotifyPropertyChanged
    {
        private bool _isLoggedIn;

        /// <summary>
        /// Id
        /// </summary>
        public string Id { get; set; }

        /// <summary>
        /// Title
        /// </summary>
        public string Title { get; set; }

        /// <summary>
        /// Is user logged in using this account
        /// </summary>
        public bool IsLoggedIn
        {
            get { return _isLoggedIn; }
            set
            {
                if (_isLoggedIn == value)
                    return;

                _isLoggedIn = value;
                OnPropertyChanged();
            }
        }

        public virtual void Login(LoginParams loginParams)
        {
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
