using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using ICSharpCode.SharpZipLib.Zip;
using Meridian.Domain;
using Meridian.Helpers;
using Meridian.Resources.Localization;
using Newtonsoft.Json.Linq;

namespace Meridian.Services
{
    public class UpdateService : INotifyPropertyChanged
    {
        private const string LatestReleaseApiUrl = "https://api.github.com/repos/LyStudios/Meridian-OpenVK/releases/latest";
        private const string ReleasesPageFallbackUrl = "https://github.com/LyStudios/Meridian-OpenVK/releases/latest";

        private static readonly HttpClient HttpClient = CreateHttpClient();
        private static readonly Regex RunNumberRegex = new Regex(@"run\s*#(\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex TagVersionRegex = new Regex(@"^v?(\d+\.\d+\.\d+(?:\.\d+)?)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex CommitHashRegex = new Regex(@"(?:\(|`)([0-9a-f]{7})(?:\)|`)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private bool _isCheckingUpdates;
        private bool _isUpdating;
        private int _updateProgress;
        private bool _isUpdateAvailable;
        private bool _isUpdateInstalled;
        private string _updateDescription;
        private string _latestVersionLabel;
        private string _releaseUrl = ReleasesPageFallbackUrl;
        private string _pendingAssetUrl;
        private string _pendingAssetName;
        private string _pendingApplyScriptPath;

        private static HttpClient CreateHttpClient()
        {
            var client = new HttpClient
            {
                Timeout = TimeSpan.FromMinutes(5)
            };
            client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Meridian-OpenVK", "5.6"));
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            return client;
        }

        public bool IsCheckingUpdates
        {
            get { return _isCheckingUpdates; }
            private set
            {
                if (_isCheckingUpdates == value)
                    return;

                _isCheckingUpdates = value;
                OnPropertyChanged(nameof(IsCheckingUpdates));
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
                OnPropertyChanged(nameof(IsUpdating));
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
                OnPropertyChanged(nameof(UpdateProgress));
            }
        }

        public bool IsUpdateAvailable
        {
            get { return _isUpdateAvailable; }
            private set
            {
                if (_isUpdateAvailable == value)
                    return;

                _isUpdateAvailable = value;
                OnPropertyChanged(nameof(IsUpdateAvailable));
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
                OnPropertyChanged(nameof(IsUpdateInstalled));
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
                OnPropertyChanged(nameof(UpdateDescription));
            }
        }

        public string LatestVersionLabel
        {
            get { return _latestVersionLabel; }
            private set
            {
                if (_latestVersionLabel == value)
                    return;

                _latestVersionLabel = value;
                OnPropertyChanged(nameof(LatestVersionLabel));
            }
        }

        public string ReleaseUrl
        {
            get { return _releaseUrl; }
            private set
            {
                if (_releaseUrl == value)
                    return;

                _releaseUrl = value;
                OnPropertyChanged(nameof(ReleaseUrl));
            }
        }

        public bool HasPendingUpdate => IsUpdateInstalled && !string.IsNullOrEmpty(_pendingApplyScriptPath) && File.Exists(_pendingApplyScriptPath);

        public void CheckUpdates()
        {
            _ = CheckUpdatesAsync(autoDownload: false, notifyIfAvailable: false);
        }

        public async Task<bool> CheckUpdatesAsync(bool autoDownload = false, bool notifyIfAvailable = false, CancellationToken token = default(CancellationToken))
        {
            if (IsCheckingUpdates || IsUpdating)
                return false;

            IsCheckingUpdates = true;
            try
            {
                using (var response = await HttpClient.GetAsync(LatestReleaseApiUrl, token).ConfigureAwait(false))
                {
                    if (!response.IsSuccessStatusCode)
                    {
                        SetUiProperty(() => UpdateDescription = MainResources.SettingsUpdatesFailed);
                        return false;
                    }

                    var json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    var release = JObject.Parse(json);

                    var tagName = release["tag_name"]?.ToString() ?? string.Empty;
                    var releaseName = release["name"]?.ToString() ?? tagName;
                    var body = release["body"]?.ToString() ?? string.Empty;
                    var htmlUrl = release["html_url"]?.ToString() ?? ReleasesPageFallbackUrl;
                    var assets = release["assets"] as JArray;

                    var releaseVersion = ExtractReleaseVersion(tagName, body);
                    var releaseSha = ExtractShortSha(releaseName, body);
                    var currentVersion = GetCurrentAssemblyVersion();
                    var currentSha = ExtractCurrentSha();

                    bool hasUpdate = IsNewerRelease(currentVersion, currentSha, releaseVersion, releaseSha);

                    var selectedAsset = SelectMatchingAsset(assets);
                    var assetUrl = selectedAsset?["browser_download_url"]?.ToString();
                    var assetName = selectedAsset?["name"]?.ToString();

                    var displayLabel = BuildReleaseLabel(releaseVersion, releaseSha, releaseName);

                    SetUiProperty(() =>
                    {
                        ReleaseUrl = htmlUrl;
                        LatestVersionLabel = displayLabel;
                        IsUpdateAvailable = hasUpdate;
                        _pendingAssetUrl = assetUrl;
                        _pendingAssetName = assetName;

                        if (hasUpdate)
                        {
                            var summary = string.Format(MainResources.SettingsUpdatesAvailable, displayLabel);
                            if (!string.IsNullOrWhiteSpace(body))
                                UpdateDescription = summary + Environment.NewLine + Environment.NewLine + body.Trim();
                            else
                                UpdateDescription = summary;
                        }
                        else
                        {
                            UpdateDescription = MainResources.SettingsUpdatesUpToDate + " (" + AppVersionHelper.GetDisplayVersion() + ")";
                        }
                    });

                    if (hasUpdate && notifyIfAvailable)
                    {
                        NotificationService.Notify(string.Format(MainResources.NotificationUpdateAvailable, displayLabel));
                    }

                    if (hasUpdate && autoDownload && !string.IsNullOrWhiteSpace(assetUrl))
                    {
                        await DownloadAndStageUpdateAsync(token).ConfigureAwait(false);
                    }

                    return hasUpdate;
                }
            }
            catch (Exception ex)
            {
                LoggingService.Log(ex);
                SetUiProperty(() => UpdateDescription = MainResources.SettingsUpdatesFailed);
                return false;
            }
            finally
            {
                SetUiProperty(() => IsCheckingUpdates = false);
            }
        }

        public async Task<bool> DownloadAndStageUpdateAsync(CancellationToken token = default(CancellationToken))
        {
            if (IsUpdating)
                return false;

            if (string.IsNullOrWhiteSpace(_pendingAssetUrl) || string.IsNullOrWhiteSpace(_pendingAssetName))
            {
                var found = await CheckUpdatesAsync(autoDownload: false, notifyIfAvailable: false, token: token).ConfigureAwait(false);
                if (!found || string.IsNullOrWhiteSpace(_pendingAssetUrl))
                {
                    if (!string.IsNullOrWhiteSpace(ReleaseUrl))
                        ProcessHelper.OpenUrl(ReleaseUrl);
                    return false;
                }
            }

            SetUiProperty(() =>
            {
                IsUpdating = true;
                UpdateProgress = 0;
            });

            var updatesDir = GetUpdatesDirectory();
            var downloadPath = Path.Combine(updatesDir, _pendingAssetName);
            var partPath = downloadPath + ".part";

            try
            {
                Directory.CreateDirectory(updatesDir);

                using (var response = await HttpClient.GetAsync(_pendingAssetUrl, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false))
                {
                    response.EnsureSuccessStatusCode();
                    var totalBytes = response.Content.Headers.ContentLength;

                    using (var input = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using (var output = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None, 65536, useAsync: true))
                    {
                        var buffer = new byte[65536];
                        long totalRead = 0;
                        int lastPercent = -1;
                        int read;

                        while ((read = await input.ReadAsync(buffer, 0, buffer.Length, token).ConfigureAwait(false)) > 0)
                        {
                            await output.WriteAsync(buffer, 0, read, token).ConfigureAwait(false);
                            totalRead += read;

                            if (totalBytes.HasValue && totalBytes.Value > 0)
                            {
                                int percent = (int)Math.Min(95, (totalRead * 95L) / totalBytes.Value);
                                if (percent != lastPercent)
                                {
                                    lastPercent = percent;
                                    SetUiProperty(() => UpdateProgress = percent);
                                }
                            }
                        }
                    }
                }

                if (File.Exists(downloadPath))
                    File.Delete(downloadPath);
                File.Move(partPath, downloadPath);

                var currentExe = ProcessHelper.GetExecutablePath();
                if (string.IsNullOrWhiteSpace(currentExe))
                    throw new InvalidOperationException("Cannot locate current executable path.");

                string scriptPath;
                if (downloadPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                {
                    scriptPath = CreateSingleExeUpdateScript(updatesDir, downloadPath, currentExe);
                }
                else if (downloadPath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                {
                    var stagingDir = Path.Combine(updatesDir, "staged");
                    if (Directory.Exists(stagingDir))
                        Directory.Delete(stagingDir, true);
                    Directory.CreateDirectory(stagingDir);

                    ExtractZipSafely(downloadPath, stagingDir);
                    scriptPath = CreatePortableZipUpdateScript(updatesDir, stagingDir, downloadPath, App.Root, currentExe);
                }
                else
                {
                    ProcessHelper.OpenUrl(ReleaseUrl);
                    return false;
                }

                _pendingApplyScriptPath = scriptPath;

                SetUiProperty(() =>
                {
                    UpdateProgress = 100;
                    IsUpdateInstalled = true;
                    IsUpdateAvailable = false;
                    Settings.Instance.NeedClean = true;
                    Settings.Instance.Save();
                });

                return true;
            }
            catch (Exception ex)
            {
                LoggingService.Log(ex);
                try
                {
                    if (File.Exists(partPath))
                        File.Delete(partPath);
                }
                catch
                {
                    // Ignore
                }

                SetUiProperty(() => UpdateDescription = MainResources.SettingsUpdatesFailed);
                return false;
            }
            finally
            {
                SetUiProperty(() => IsUpdating = false);
            }
        }

        public bool ApplyPendingUpdateAndRestart()
        {
            if (!HasPendingUpdate)
                return false;

            try
            {
                var startInfo = new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = "/c \"" + _pendingApplyScriptPath + "\"",
                    UseShellExecute = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };

                if (!CanWriteToDirectory(App.Root))
                    startInfo.Verb = "runas";

                Process.Start(startInfo);
                return true;
            }
            catch (Exception ex)
            {
                LoggingService.Log(ex);
                return false;
            }
        }

        public void OpenReleasePage()
        {
            ProcessHelper.OpenUrl(string.IsNullOrWhiteSpace(ReleaseUrl) ? ReleasesPageFallbackUrl : ReleaseUrl);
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

                var updatesDir = GetUpdatesDirectory();
                if (Directory.Exists(updatesDir))
                {
                    try
                    {
                        Directory.Delete(updatesDir, true);
                    }
                    catch
                    {
                        // Ignore files locked by updater script
                    }
                }
            }
            catch (Exception ex)
            {
                LoggingService.Log(ex);
            }
        }

        private static string GetUpdatesDirectory()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Meridian-OpenVK",
                "Updates");
        }

        private static JObject SelectMatchingAsset(JArray assets)
        {
            if (assets == null || assets.Count == 0)
                return null;

            var list = assets.OfType<JObject>().ToList();
            if (list.Count == 0)
                return null;

            bool isStandalone = IsRunningStandaloneSingleFile();

#if NET6_0_OR_GREATER
            if (isStandalone)
            {
                return list.FirstOrDefault(a => NameContains(a, "standalone.exe"))
                    ?? list.FirstOrDefault(a => NameEndsWith(a, ".exe"))
                    ?? list.FirstOrDefault(a => NameContains(a, "net10") && NameEndsWith(a, ".zip"));
            }

            return list.FirstOrDefault(a => NameContains(a, "net10") && NameEndsWith(a, ".zip"))
                ?? list.FirstOrDefault(a => NameContains(a, "standalone.exe"))
                ?? list.FirstOrDefault(a => NameEndsWith(a, ".zip"));
#else
            return list.FirstOrDefault(a => NameContains(a, "net48") && NameEndsWith(a, ".zip"))
                ?? list.FirstOrDefault(a => NameContains(a, "win7") && NameEndsWith(a, ".zip"))
                ?? list.FirstOrDefault(a => NameEndsWith(a, ".zip"));
#endif
        }

        private static bool IsRunningStandaloneSingleFile()
        {
#if NET6_0_OR_GREATER
            var exePath = ProcessHelper.GetExecutablePath();
            if (string.IsNullOrWhiteSpace(exePath))
                return false;

            var dir = Path.GetDirectoryName(exePath);
            if (string.IsNullOrWhiteSpace(dir))
                return false;

            return !File.Exists(Path.Combine(dir, "Meridian.dll"));
#else
            return false;
#endif
        }

        private static bool NameContains(JObject asset, string token)
        {
            var name = asset["name"]?.ToString();
            return !string.IsNullOrEmpty(name) && name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool NameEndsWith(JObject asset, string suffix)
        {
            var name = asset["name"]?.ToString();
            return !string.IsNullOrEmpty(name) && name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase);
        }

        private static Version ExtractReleaseVersion(string tagName, string body)
        {
            if (!string.IsNullOrWhiteSpace(tagName))
            {
                var tagMatch = TagVersionRegex.Match(tagName.Trim());
                if (tagMatch.Success && Version.TryParse(tagMatch.Groups[1].Value, out var tagVersion))
                    return NormalizeVersion(tagVersion);
            }

            if (!string.IsNullOrWhiteSpace(body))
            {
                var runMatch = RunNumberRegex.Match(body);
                if (runMatch.Success && int.TryParse(runMatch.Groups[1].Value, out var runNumber))
                    return new Version(5, 6, runNumber, 0);
            }

            return null;
        }

        private static string ExtractShortSha(string releaseName, string body)
        {
            foreach (var source in new[] { releaseName, body })
            {
                if (string.IsNullOrWhiteSpace(source))
                    continue;

                var match = CommitHashRegex.Match(source);
                if (match.Success)
                    return match.Groups[1].Value.ToLowerInvariant();
            }

            return null;
        }

        private static Version GetCurrentAssemblyVersion()
        {
            var version = Assembly.GetExecutingAssembly().GetName().Version;
            return version != null ? NormalizeVersion(version) : new Version(5, 6, 0, 0);
        }

        private static string ExtractCurrentSha()
        {
            var display = AppVersionHelper.GetDisplayVersion();
            int plusIdx = display.IndexOf('+');
            if (plusIdx >= 0 && plusIdx + 1 < display.Length)
                return display.Substring(plusIdx + 1).Trim().ToLowerInvariant();

            return null;
        }

        private static Version NormalizeVersion(Version v)
        {
            return new Version(
                Math.Max(0, v.Major),
                Math.Max(0, v.Minor),
                Math.Max(0, v.Build),
                Math.Max(0, v.Revision));
        }

        private static bool IsNewerRelease(Version currentVersion, string currentSha, Version releaseVersion, string releaseSha)
        {
            if (!string.IsNullOrEmpty(currentSha) && !string.IsNullOrEmpty(releaseSha) &&
                string.Equals(currentSha, releaseSha, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (releaseVersion != null && currentVersion != null)
            {
                int cmp = releaseVersion.CompareTo(currentVersion);
                if (cmp > 0)
                    return true;
                if (cmp < 0)
                    return false;
            }

            return !string.IsNullOrEmpty(releaseSha) &&
                   !string.Equals(currentSha, releaseSha, StringComparison.OrdinalIgnoreCase);
        }

        private static string BuildReleaseLabel(Version releaseVersion, string releaseSha, string releaseName)
        {
            if (releaseVersion != null && !string.IsNullOrEmpty(releaseSha))
                return string.Format("{0}.{1}.{2}+{3}", releaseVersion.Major, releaseVersion.Minor, releaseVersion.Build, releaseSha);

            if (releaseVersion != null)
                return string.Format("{0}.{1}.{2}", releaseVersion.Major, releaseVersion.Minor, releaseVersion.Build);

            if (!string.IsNullOrEmpty(releaseSha))
                return releaseSha;

            return string.IsNullOrWhiteSpace(releaseName) ? "latest" : releaseName;
        }

        private static void ExtractZipSafely(string zipPath, string destinationDir)
        {
            var fullDest = Path.GetFullPath(destinationDir);
            if (!fullDest.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal))
                fullDest += Path.DirectorySeparatorChar;

            using (var fs = File.OpenRead(zipPath))
            using (var zip = new ZipInputStream(fs))
            {
                ZipEntry entry;
                while ((entry = zip.GetNextEntry()) != null)
                {
                    if (string.IsNullOrWhiteSpace(entry.Name))
                        continue;

                    var targetPath = Path.GetFullPath(Path.Combine(fullDest, entry.Name));
                    if (!targetPath.StartsWith(fullDest, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("Zip entry escapes target directory.");

                    if (entry.IsDirectory)
                    {
                        Directory.CreateDirectory(targetPath);
                        continue;
                    }

                    var entryDir = Path.GetDirectoryName(targetPath);
                    if (!string.IsNullOrEmpty(entryDir))
                        Directory.CreateDirectory(entryDir);

                    using (var outStream = File.Create(targetPath))
                    {
                        zip.CopyTo(outStream);
                    }
                }
            }
        }

        private static string CreateSingleExeUpdateScript(string updatesDir, string downloadedExe, string currentExe)
        {
            var scriptPath = Path.Combine(updatesDir, "apply_update.cmd");
            var pid = Process.GetCurrentProcess().Id;

            var sb = new StringBuilder();
            sb.AppendLine("@echo off");
            sb.AppendLine("chcp 65001 >nul");
            sb.AppendLine(":wait");
            sb.AppendLine("tasklist /FI \"PID eq " + pid + "\" 2>nul | find \"" + pid + "\" >nul");
            sb.AppendLine("if not errorlevel 1 (");
            sb.AppendLine("  ping -n 2 127.0.0.1 >nul");
            sb.AppendLine("  goto wait");
            sb.AppendLine(")");
            sb.AppendLine("ping -n 2 127.0.0.1 >nul");
            sb.AppendLine("copy /Y \"" + downloadedExe + "\" \"" + currentExe + "\" >nul");
            sb.AppendLine("if errorlevel 1 (");
            sb.AppendLine("  ping -n 3 127.0.0.1 >nul");
            sb.AppendLine("  copy /Y \"" + downloadedExe + "\" \"" + currentExe + "\" >nul");
            sb.AppendLine(")");
            sb.AppendLine("start \"\" \"" + currentExe + "\"");
            sb.AppendLine("del /F /Q \"" + downloadedExe + "\" >nul 2>&1");
            sb.AppendLine("del /F /Q \"%~f0\" >nul 2>&1");

            File.WriteAllText(scriptPath, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            return scriptPath;
        }

        private static string CreatePortableZipUpdateScript(string updatesDir, string stagingDir, string zipPath, string appRoot, string currentExe)
        {
            var scriptPath = Path.Combine(updatesDir, "apply_update.cmd");
            var pid = Process.GetCurrentProcess().Id;
            var cleanRoot = appRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            var sb = new StringBuilder();
            sb.AppendLine("@echo off");
            sb.AppendLine("chcp 65001 >nul");
            sb.AppendLine(":wait");
            sb.AppendLine("tasklist /FI \"PID eq " + pid + "\" 2>nul | find \"" + pid + "\" >nul");
            sb.AppendLine("if not errorlevel 1 (");
            sb.AppendLine("  ping -n 2 127.0.0.1 >nul");
            sb.AppendLine("  goto wait");
            sb.AppendLine(")");
            sb.AppendLine("ping -n 2 127.0.0.1 >nul");
            sb.AppendLine("xcopy /E /Y /Q /H \"" + stagingDir + "\\*\" \"" + cleanRoot + "\\\" >nul");
            sb.AppendLine("start \"\" \"" + currentExe + "\"");
            sb.AppendLine("rd /S /Q \"" + stagingDir + "\" >nul 2>&1");
            sb.AppendLine("del /F /Q \"" + zipPath + "\" >nul 2>&1");
            sb.AppendLine("del /F /Q \"%~f0\" >nul 2>&1");

            File.WriteAllText(scriptPath, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            return scriptPath;
        }

        private static bool CanWriteToDirectory(string dir)
        {
            try
            {
                var probe = Path.Combine(dir, ".write_test_" + Guid.NewGuid().ToString("N"));
                File.WriteAllText(probe, "ok");
                File.Delete(probe);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void SetUiProperty(Action action)
        {
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher == null || dispatcher.CheckAccess())
                action();
            else
                dispatcher.BeginInvoke(action);
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged(string propertyName = null)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
