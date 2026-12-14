using System;
using System.Windows;
using System.Windows.Shell;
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

        private static void UpdateTaskbarProgress(TaskbarItemProgressState state, double progressValue = 0)
        {
            try
            {
                var taskbar = Application.Current?.MainWindow?.TaskbarItemInfo;
                if (taskbar == null)
                    return;

                taskbar.ProgressState = state;
                taskbar.ProgressValue = Math.Max(0.0, Math.Min(1.0, progressValue));
            }
            catch
            {
                // Ignore taskbar progress failures on unsupported shells
            }
        }

        public static void NotifyProgressStarted(string message = null)
        {
            RunOnUi(() =>
            {
                _control.Progress = 0;

                if (!string.IsNullOrEmpty(message))
                    _control.Status = message;

                UpdateTaskbarProgress(TaskbarItemProgressState.Indeterminate);
            });
        }

        public static void NotifyProgressChanged(int progress, string message = null)
        {
            RunOnUi(() =>
            {
                _control.Progress += progress;

                if (!string.IsNullOrEmpty(message))
                    _control.Status = message;

                UpdateTaskbarProgress(TaskbarItemProgressState.Normal, _control.Progress / 100.0);
            });
        }

        public static void NotifyProgressSet(int progress, string message = null)
        {
            RunOnUi(() =>
            {
                var clamped = Math.Max(0, Math.Min(100, progress));
                _control.Progress = clamped;

                if (!string.IsNullOrEmpty(message))
                    _control.Status = message;

                UpdateTaskbarProgress(TaskbarItemProgressState.Normal, clamped / 100.0);
            });
        }

        public static void NotifyProgressFinished(string message = null)
        {
            RunOnUi(() =>
            {
                _control.Progress = 100;

                if (!string.IsNullOrEmpty(message))
                    _control.Status = message;

                UpdateTaskbarProgress(TaskbarItemProgressState.None, 0);
            });
        }
    }
}
