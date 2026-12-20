using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace BatteryWidget
{
    public static class SettingsStore
    {
        private const string RunRegistryPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "BatteryWidget";

        public static string SettingsDirectory
        {
            get
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                return Path.Combine(appData, "BatteryWidget");
            }
        }

        public static string SettingsFilePath
        {
            get { return Path.Combine(SettingsDirectory, "settings.json"); }
        }

        public static string ErrorLogPath
        {
            get { return Path.Combine(SettingsDirectory, "error.log"); }
        }

        public static WidgetSettings Load()
        {
            try
            {
                if (File.Exists(SettingsFilePath))
                {
                    string json = File.ReadAllText(SettingsFilePath);
                    JavaScriptSerializer serializer = new JavaScriptSerializer();
                    WidgetSettings loaded = serializer.Deserialize<WidgetSettings>(json);
                    if (loaded != null)
                    {
                        if (loaded.HiddenDeviceIds == null) loaded.HiddenDeviceIds = new List<string>();
                        if (loaded.VisibleDeviceIds == null) loaded.VisibleDeviceIds = new List<string>();
                        if (loaded.CustomNames == null) loaded.CustomNames = new Dictionary<string, string>();
                        if (loaded.CustomIcons == null) loaded.CustomIcons = new Dictionary<string, string>();
                        if (loaded.DeviceOrder == null) loaded.DeviceOrder = new List<string>();
                        if (loaded.RefreshSeconds < 5) loaded.RefreshSeconds = 5;
                        if (loaded.RefreshSeconds > 300) loaded.RefreshSeconds = 300;
                        if (loaded.Opacity < 0.45) loaded.Opacity = 0.45;
                        if (loaded.Opacity > 1.0) loaded.Opacity = 1.0;
                        if (loaded.LowBatteryThreshold < 5) loaded.LowBatteryThreshold = 5;
                        if (loaded.LowBatteryThreshold > 50) loaded.LowBatteryThreshold = 50;
                        loaded.StartWithWindows = IsStartupEnabled();
                        return loaded;
                    }
                }
            }
            catch (Exception ex)
            {
                LogError("SettingsStore.Load", ex);
            }

            WidgetSettings defaults = new WidgetSettings();
            defaults.StartWithWindows = IsStartupEnabled();
            return defaults;
        }

        public static void Save(WidgetSettings settings)
        {
            try
            {
                if (!Directory.Exists(SettingsDirectory))
                {
                    Directory.CreateDirectory(SettingsDirectory);
                }

                JavaScriptSerializer serializer = new JavaScriptSerializer();
                string json = serializer.Serialize(settings);
                File.WriteAllText(SettingsFilePath, json);
            }
            catch (Exception ex)
            {
                LogError("SettingsStore.Save", ex);
            }
        }

        public static bool IsStartupEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(RunValueName);
                    return val != null && !string.IsNullOrEmpty(val.ToString());
                }
            }
            catch
            {
                return false;
            }
        }

        public static void SetStartupEnabled(bool enable)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, true))
                {
                    if (key == null) return;
                    if (enable)
                    {
                        string exePath = Assembly.GetExecutingAssembly().Location;
                        key.SetValue(RunValueName, "\"" + exePath + "\"");
                    }
                    else
                    {
                        key.DeleteValue(RunValueName, false);
                    }
                }
            }
            catch (Exception ex)
            {
                LogError("SettingsStore.SetStartupEnabled", ex);
            }
        }

        public static void LogError(string context, Exception ex)
        {
            try
            {
                if (!Directory.Exists(SettingsDirectory))
                {
                    Directory.CreateDirectory(SettingsDirectory);
                }
                string line = string.Format("[{0:yyyy-MM-dd HH:mm:ss}] {1}: {2}{3}",
                    DateTime.Now, context, ex, Environment.NewLine);
                File.AppendAllText(ErrorLogPath, line);
            }
            catch
            {
                // Ignore logging failures
            }
        }
    }
}
