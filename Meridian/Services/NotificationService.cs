using System;
using System.Windows;
using Meridian.Controls;

namespace Meridian.Services
{
    public static class NotificationService
    {
        private static NotificationControl _control;

        public static void Initialize(NotificationControl control)
        {
            _control = control;
        }

        private static void RunOnUi(Action action)
        {
            if (_control == null)
                return;

            var dispatcher = _control.Dispatcher ?? Application.Current?.Dispatcher;
            if (dispatcher == null || dispatcher.CheckAccess())
                action();
            else
                dispatcher.BeginInvoke(action);
        }

        public static void Notify(string message)
        {
            RunOnUi(() => _control.Status = message);
        }

        public static void NotifyProgressStarted(string message = null)
        {
            RunOnUi(() =>
            {
                _control.Progress = 0;

                if (!string.IsNullOrEmpty(message))
                    _control.Status = message;
            });
        }

        public static void NotifyProgressChanged(int progress, string message = null)
        {
            RunOnUi(() =>
            {
                _control.Progress += progress;

                if (!string.IsNullOrEmpty(message))
                    _control.Status = message;
            });
        }

        public static void NotifyProgressSet(int progress, string message = null)
        {
            RunOnUi(() =>
            {
                _control.Progress = Math.Max(0, Math.Min(100, progress));

                if (!string.IsNullOrEmpty(message))
                    _control.Status = message;
            });
        }

        public static void NotifyProgressFinished(string message = null)
        {
            RunOnUi(() =>
            {
                _control.Progress = 100;

                if (!string.IsNullOrEmpty(message))
                    _control.Status = message;
            });
        }
    }
}
