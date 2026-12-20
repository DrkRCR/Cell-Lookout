using System;
using System.Collections.Generic;

namespace BatteryWidget
{
    public enum DeviceKind
    {
        Laptop,
        Headphones,
        Earbuds,
        Speaker,
        Mouse,
        Keyboard,
        Gamepad,
        Phone,
        Other
    }

    public enum ThemeMode
    {
        DarkGlass,
        AmoledBlack,
        LightFrost,
        AccentSync
    }

    public enum LayoutMode
    {
        Grid,
        Compact,
        Pill
    }

    public class BatteryDevice
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public int? BatteryPercent { get; set; }
        public bool IsConnected { get; set; }
        public bool IsCharging { get; set; }
        public bool HasBatteryData { get; set; }
        public string StatusText { get; set; }
        public DeviceKind Kind { get; set; }
        public DateTime LastUpdated { get; set; }

        public BatteryDevice()
        {
            Id = string.Empty;
            Name = "Unknown Device";
            StatusText = string.Empty;
            Kind = DeviceKind.Other;
            LastUpdated = DateTime.Now;
        }
    }

    public class WidgetSettings
    {
        public bool AutoShowNewDevices { get; set; }
        public List<string> HiddenDeviceIds { get; set; }
        public List<string> VisibleDeviceIds { get; set; }
        public bool ShowOfflineDevices { get; set; }
        public bool AlwaysOnTop { get; set; }
        public bool ShowInTaskbar { get; set; }
        public bool CompactMode { get; set; }
        public LayoutMode Layout { get; set; }
        public ThemeMode Theme { get; set; }
        public bool LockPosition { get; set; }
        public bool ClickThrough { get; set; }
        public bool AutoHideFullscreen { get; set; }
        public bool HotkeyEnabled { get; set; }
        public int RefreshSeconds { get; set; }
        public double Opacity { get; set; }
        public double WindowLeft { get; set; }
        public double WindowTop { get; set; }
        public bool HasSavedPosition { get; set; }
        public bool StartWithWindows { get; set; }
        public bool LowBatteryAlerts { get; set; }
        public int LowBatteryThreshold { get; set; }
        public bool FullChargeAlert { get; set; }
        public int FullChargeThreshold { get; set; }

        public WidgetSettings()
        {
            AutoShowNewDevices = true;
            HiddenDeviceIds = new List<string>();
            VisibleDeviceIds = new List<string>();
            ShowOfflineDevices = false;
            AlwaysOnTop = true;
            ShowInTaskbar = true;
            CompactMode = false;
            Layout = LayoutMode.Grid;
            Theme = ThemeMode.DarkGlass;
            LockPosition = false;
            ClickThrough = false;
            AutoHideFullscreen = false;
            HotkeyEnabled = true;
            RefreshSeconds = 15;
            Opacity = 0.94;
            WindowLeft = double.NaN;
            WindowTop = double.NaN;
            HasSavedPosition = false;
            StartWithWindows = false;
            LowBatteryAlerts = true;
            LowBatteryThreshold = 20;
            FullChargeAlert = true;
            FullChargeThreshold = 80;
        }

        public bool IsDeviceSelected(string deviceId)
        {
            if (string.IsNullOrEmpty(deviceId)) return false;
            if (AutoShowNewDevices)
            {
                return HiddenDeviceIds == null || !HiddenDeviceIds.Contains(deviceId);
            }
            return VisibleDeviceIds != null && VisibleDeviceIds.Contains(deviceId);
        }

        public void SetDeviceSelected(string deviceId, bool selected)
        {
            if (string.IsNullOrEmpty(deviceId)) return;
            if (HiddenDeviceIds == null) HiddenDeviceIds = new List<string>();
            if (VisibleDeviceIds == null) VisibleDeviceIds = new List<string>();

            if (AutoShowNewDevices)
            {
                if (selected)
                {
                    HiddenDeviceIds.Remove(deviceId);
                }
                else
                {
                    if (!HiddenDeviceIds.Contains(deviceId))
                    {
                        HiddenDeviceIds.Add(deviceId);
                    }
                }
            }
            else
            {
                if (selected)
                {
                    if (!VisibleDeviceIds.Contains(deviceId))
                    {
                        VisibleDeviceIds.Add(deviceId);
                    }
                }
                else
                {
                    VisibleDeviceIds.Remove(deviceId);
                }
            }
        }
    }
}
