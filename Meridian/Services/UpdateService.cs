using System;
using System.ComponentModel;
using System.IO;

namespace Meridian.Services
{
    public class UpdateService : INotifyPropertyChanged
    {
        private bool _isCheckingUpdates;
        private bool _isUpdating;
        private int _updateProgress;
        private bool _isUpdateInstalled;
        private string _updateDescription;

        public bool IsCheckingUpdates
        {
            get { return _isCheckingUpdates; }
            private set
            {
                if (_isCheckingUpdates == value)
                    return;

                _isCheckingUpdates = value;
                OnPropertyChanged("IsCheckingUpdates");
            }
        }

        public bool IsUpdating
        {
            get { return _isUpdating; }
            private set
            {
                if (_isUpdating == value)
                    return;

                _isUpdating = value;
                OnPropertyChanged("IsUpdating");
            }
        }

        public int UpdateProgress
        {
            get { return _updateProgress; }
            private set
            {
                if (_updateProgress == value)
                    return;

                _updateProgress = value;
                OnPropertyChanged("UpdateProgress");
            }
        }

        public bool IsUpdateInstalled
        {
            get { return _isUpdateInstalled; }
            private set
            {
                if (_isUpdateInstalled == value)
                    return;

                _isUpdateInstalled = value;
                OnPropertyChanged("IsUpdateInstalled");
            }
        }

        public string UpdateDescription
        {
            get { return _updateDescription; }
            private set
            {
                if (_updateDescription == value)
                    return;

                _updateDescription = value;
                OnPropertyChanged("UpdateDescription");
            }
        }

        public void CheckUpdates()
        {
            // Legacy meridianvk.com updater disabled for OpenVK fork
        }

        public void Clean()
        {
            try
            {
                foreach (var file in Directory.GetFiles(App.Root, "*.old", SearchOption.AllDirectories))
                {
                    try
                    {
                        var info = new FileInfo(file);
                        if (info.IsReadOnly)
                            info.IsReadOnly = false;

                        File.Delete(file);
                    }
                    catch (Exception ex)
                    {
                        LoggingService.Log(ex);
                    }
                }
            }
            catch (Exception ex)
            {
                LoggingService.Log(ex);
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged(string propertyName = null)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
