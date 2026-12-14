using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;

namespace Meridian.Helpers
{
    public static class ProcessHelper
    {
        public static void OpenUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return;

            try
            {
                Process.Start(new ProcessStartInfo(url)
                {
                    UseShellExecute = true
                });
            }
            catch
            {
                // Ignore shell launch errors
            }
        }

        public static string GetExecutablePath()
        {
#if NET6_0_OR_GREATER
            if (!string.IsNullOrEmpty(Environment.ProcessPath))
                return Environment.ProcessPath;
#endif
            try
            {
                var modulePath = Process.GetCurrentProcess().MainModule?.FileName;
                if (!string.IsNullOrEmpty(modulePath))
                    return modulePath;
            }
            catch
            {
                // Fallback below
            }

            var location = Assembly.GetExecutingAssembly().Location;
            if (!string.IsNullOrEmpty(location) && location.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            {
                var exeCandidate = Path.ChangeExtension(location, ".exe");
                if (File.Exists(exeCandidate))
                    return exeCandidate;
            }

            return location;
        }

        public static void RestartApplication(bool asAdmin = false)
        {
            var exePath = GetExecutablePath();
            if (string.IsNullOrEmpty(exePath))
                return;

            var info = new ProcessStartInfo(exePath)
            {
                UseShellExecute = true
            };

            if (asAdmin)
                info.Verb = "runas";

            Process.Start(info);
        }
    }
}
