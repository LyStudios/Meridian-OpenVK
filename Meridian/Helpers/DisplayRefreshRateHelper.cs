using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media.Animation;
using Microsoft.Win32;
using Meridian.Helpers.Native;

namespace Meridian.Helpers
{
    public static class DisplayRefreshRateHelper
    {
        private const int EnumCurrentSettings = -1;
        private const int DisplayDeviceActive = 0x00000001;
        private const int MaxEnumeratedModes = 512;
        private const int MinFrameRate = 60;
        private const int MaxFrameRate = 240;

        private static bool _configured;
        private static int _targetFrameRate = MinFrameRate;
        private static bool _highResolutionTimerActive;
        private static bool _appActive;
        private static bool _displayEventsSubscribed;

        public static int TargetFrameRate => _targetFrameRate;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool EnumDisplayDevices(string lpDevice, uint iDevNum, ref DisplayDevice lpDisplayDevice, uint dwFlags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool EnumDisplaySettings(string lpszDeviceName, int iModeNum, ref DevMode lpDevMode);

        [DllImport("winmm.dll")]
        private static extern uint timeBeginPeriod(uint uPeriod);

        [DllImport("winmm.dll")]
        private static extern uint timeEndPeriod(uint uPeriod);

        public static int GetMaxMonitorRefreshRate()
        {
            int maxHz = MinFrameRate;

            try
            {
                var primary = new DevMode { dmSize = (short)Marshal.SizeOf(typeof(DevMode)) };
                if (EnumDisplaySettings(null, EnumCurrentSettings, ref primary) && primary.dmDisplayFrequency > maxHz)
                {
                    maxHz = primary.dmDisplayFrequency;
                }

                uint index = 0;
                while (index < 32)
                {
                    var device = new DisplayDevice { cb = Marshal.SizeOf(typeof(DisplayDevice)) };
                    if (!EnumDisplayDevices(null, index, ref device, 0))
                        break;

                    if ((device.StateFlags & DisplayDeviceActive) != 0 && !string.IsNullOrWhiteSpace(device.DeviceName))
                    {
                        var mode = new DevMode { dmSize = (short)Marshal.SizeOf(typeof(DevMode)) };
                        if (EnumDisplaySettings(device.DeviceName, EnumCurrentSettings, ref mode))
                        {
                            if (mode.dmDisplayFrequency > maxHz)
                                maxHz = mode.dmDisplayFrequency;

                            // Also check max refresh rate supported at the current resolution so Windows 11 Dynamic Refresh Rate (DRR, e.g. 60/120Hz) does not lock WPF at 60fps
                            if (mode.dmPelsWidth > 0 && mode.dmPelsHeight > 0)
                            {
                                for (int modeNum = 0; modeNum < MaxEnumeratedModes; modeNum++)
                                {
                                    var candidate = new DevMode { dmSize = (short)Marshal.SizeOf(typeof(DevMode)) };
                                    if (!EnumDisplaySettings(device.DeviceName, modeNum, ref candidate))
                                        break;

                                    if (candidate.dmPelsWidth == mode.dmPelsWidth &&
                                        candidate.dmPelsHeight == mode.dmPelsHeight &&
                                        candidate.dmDisplayFrequency > maxHz)
                                    {
                                        maxHz = candidate.dmDisplayFrequency;
                                    }
                                }
                            }
                        }
                    }

                    index++;
                }
            }
            catch
            {
                // Fall back to default refresh rate
            }

            if (maxHz < MinFrameRate)
                return MinFrameRate;

            if (maxHz > MaxFrameRate)
                return MaxFrameRate;

            return maxHz;
        }

        public static void ConfigureWpfFrameRate()
        {
            if (_configured)
                return;

            _configured = true;
            _targetFrameRate = GetMaxMonitorRefreshRate();

            // Only override default metadata when a high-refresh display (>60Hz) is detected,
            // so 60Hz systems remain unlocked if a higher-Hz display is attached later.
            if (_targetFrameRate > MinFrameRate)
            {
                try
                {
                    Timeline.DesiredFrameRateProperty.OverrideMetadata(
                        typeof(Timeline),
                        new FrameworkPropertyMetadata { DefaultValue = _targetFrameRate });
                }
                catch
                {
                    // Ignore if metadata was already overridden
                }
            }
        }

        public static void AttachApplicationLifecycle(Application app)
        {
            if (app == null)
                return;

            app.Activated += OnAppActivated;
            app.Deactivated += OnAppDeactivated;
            app.Exit += OnAppExit;

            if (!_displayEventsSubscribed)
            {
                _displayEventsSubscribed = true;
                SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            }

            _appActive = true;
            UpdateTimerResolution();
        }

        private static void OnAppActivated(object sender, EventArgs e)
        {
            _appActive = true;
            UpdateTimerResolution();
        }

        private static void OnAppDeactivated(object sender, EventArgs e)
        {
            _appActive = false;
            UpdateTimerResolution();
        }

        private static void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            _targetFrameRate = GetMaxMonitorRefreshRate();
            UpdateTimerResolution();
        }

        private static void OnAppExit(object sender, ExitEventArgs e)
        {
            _appActive = false;
            UpdateTimerResolution();

            if (_displayEventsSubscribed)
            {
                _displayEventsSubscribed = false;
                SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            }
        }

        private static void UpdateTimerResolution()
        {
            // Windows default timer tick is 15.625ms (64Hz), which exceeds the 8.33ms frame budget of 120Hz+ displays.
            // Enable 1ms timer resolution only while Meridian is foreground on a >60Hz display, and release it when inactive.
            bool shouldEnable = _appActive && _targetFrameRate > MinFrameRate;
            if (shouldEnable == _highResolutionTimerActive)
                return;

            try
            {
                if (shouldEnable)
                {
                    if (timeBeginPeriod(1) == 0)
                        _highResolutionTimerActive = true;
                }
                else
                {
                    timeEndPeriod(1);
                    _highResolutionTimerActive = false;
                }
            }
            catch
            {
                _highResolutionTimerActive = false;
            }
        }
    }
}
