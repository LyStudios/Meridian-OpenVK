using System;
using System.ComponentModel;

namespace Meridian.Model
{
    public class LyricLine : INotifyPropertyChanged
    {
        private bool _isActive;
        private bool _isPast;

        public TimeSpan Timestamp { get; set; }

        public string Text { get; set; }

        public bool IsActive
        {
            get { return _isActive; }
            set
            {
                if (_isActive == value)
                    return;

                _isActive = value;
                OnPropertyChanged(nameof(IsActive));
            }
        }

        public bool IsPast
        {
            get { return _isPast; }
            set
            {
                if (_isPast == value)
                    return;

                _isPast = value;
                OnPropertyChanged(nameof(IsPast));
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
