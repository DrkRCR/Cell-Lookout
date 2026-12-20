using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

namespace BatteryWidget
{
    public class BatterySample
    {
        public long UnixSeconds { get; set; }
        public int Percent { get; set; }
        public bool IsCharging { get; set; }
    }

    public class DeviceTrend
    {
        public bool HasEnoughData { get; set; }
        public double DrainPercentPerHour { get; set; }
        public bool IsChargingTrend { get; set; }
        public string SummaryText { get; set; }
    }

    public static class HistoryStore
    {
        private const int MaxSamplesPerDevice = 288; // 24h at 5-min resolution
        private const long RetentionSeconds = 24 * 60 * 60;
        private const long MinGapSeconds = 5 * 60;

        private static Dictionary<string, List<BatterySample>> _data;
        private static bool _dirty;
        private static DateTime _lastSaveUtc = DateTime.MinValue;

        public static string HistoryFilePath
        {
            get { return Path.Combine(SettingsStore.SettingsDirectory, "history.json"); }
        }

        private static void EnsureLoaded()
        {
            if (_data != null) return;
            _data = new Dictionary<string, List<BatterySample>>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (File.Exists(HistoryFilePath))
                {
                    string json = File.ReadAllText(HistoryFilePath);
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    Dictionary<string, List<BatterySample>> loaded =
                        ser.Deserialize<Dictionary<string, List<BatterySample>>>(json);
                    if (loaded != null)
                    {
                        _data = loaded;
                    }
                }
            }
            catch (Exception ex)
            {
                SettingsStore.LogError("HistoryStore.Load", ex);
            }
        }

        public static long NowUnix()
        {
            DateTime epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            return (long)(DateTime.UtcNow - epoch).TotalSeconds;
        }

        public static DateTime FromUnixLocal(long unixSeconds)
        {
            DateTime epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            return epoch.AddSeconds(unixSeconds).ToLocalTime();
        }

        public static void RecordBatch(List<BatteryDevice> devices)
        {
            if (devices == null) return;
            EnsureLoaded();

            long now = NowUnix();
            long cutoff = now - RetentionSeconds;

            for (int i = 0; i < devices.Count; i++)
            {
                BatteryDevice d = devices[i];
                if (!d.IsConnected || !d.BatteryPercent.HasValue) continue;

                List<BatterySample> list;
                if (!_data.TryGetValue(d.Id, out list))
                {
                    list = new List<BatterySample>();
                    _data[d.Id] = list;
                }

                // Prune older than 24h
                while (list.Count > 0 && list[0].UnixSeconds < cutoff)
                {
                    list.RemoveAt(0);
                    _dirty = true;
                }

                bool shouldAdd = false;
                if (list.Count == 0)
                {
                    shouldAdd = true;
                }
                else
                {
                    BatterySample last = list[list.Count - 1];
                    if (last.Percent != d.BatteryPercent.Value ||
                        last.IsCharging != d.IsCharging ||
                        (now - last.UnixSeconds) >= MinGapSeconds)
                    {
                        shouldAdd = true;
                    }
                }

                if (shouldAdd)
                {
                    list.Add(new BatterySample
                    {
                        UnixSeconds = now,
                        Percent = d.BatteryPercent.Value,
                        IsCharging = d.IsCharging
                    });
                    while (list.Count > MaxSamplesPerDevice)
                    {
                        list.RemoveAt(0);
                    }
                    _dirty = true;
                }
            }

            // Throttle disk writes to at most once every 30 seconds
            if (_dirty && (DateTime.UtcNow - _lastSaveUtc).TotalSeconds >= 30)
            {
                Save();
            }
        }

        public static void Save()
        {
            if (_data == null) return;
            try
            {
                if (!Directory.Exists(SettingsStore.SettingsDirectory))
                    Directory.CreateDirectory(SettingsStore.SettingsDirectory);

                JavaScriptSerializer ser = new JavaScriptSerializer();
                string json = ser.Serialize(_data);
                File.WriteAllText(HistoryFilePath, json);
                _dirty = false;
                _lastSaveUtc = DateTime.UtcNow;
            }
            catch (Exception ex)
            {
                SettingsStore.LogError("HistoryStore.Save", ex);
            }
        }

        public static List<BatterySample> GetSamples(string deviceId)
        {
            EnsureLoaded();
            List<BatterySample> list;
            if (_data.TryGetValue(deviceId, out list) && list != null)
            {
                return new List<BatterySample>(list);
            }
            return new List<BatterySample>();
        }

        public static DeviceTrend EstimateTrend(string deviceId, BatteryDevice current)
        {
            DeviceTrend trend = new DeviceTrend
            {
                HasEnoughData = false,
                SummaryText = "Collecting trend data..."
            };

            if (current == null || !current.BatteryPercent.HasValue)
            {
                trend.SummaryText = "Battery percentage not reported";
                return trend;
            }

            List<BatterySample> samples = GetSamples(deviceId);
            if (samples.Count < 2)
            {
                return trend;
            }

            // Look back up to 2 hours of same charging state
            BatterySample latest = samples[samples.Count - 1];
            BatterySample anchor = null;

            for (int i = samples.Count - 2; i >= 0; i--)
            {
                BatterySample s = samples[i];
                if (s.IsCharging != latest.IsCharging) break;
                long ageSec = latest.UnixSeconds - s.UnixSeconds;
                if (ageSec > 7200) break;
                anchor = s;
            }

            if (anchor == null) return trend;

            double hours = (latest.UnixSeconds - anchor.UnixSeconds) / 3600.0;
            int delta = latest.Percent - anchor.Percent;

            if (hours < 0.08) // less than ~5 min
            {
                return trend;
            }

            double ratePerHour = Math.Abs(delta) / hours;
            if (Math.Abs(delta) == 0)
            {
                trend.HasEnoughData = true;
                trend.DrainPercentPerHour = 0;
                trend.SummaryText = current.IsCharging
                    ? (current.BatteryPercent.Value >= 100 ? "Fully charged" : "Holding steady on charger")
                    : "Steady · minimal drain";
                return trend;
            }

            if (delta < 0)
            {
                // Discharging
                double hoursLeft = current.BatteryPercent.Value / Math.Max(0.5, ratePerHour);
                trend.HasEnoughData = true;
                trend.DrainPercentPerHour = ratePerHour;
                trend.IsChargingTrend = false;
                trend.SummaryText = string.Format("~{0:0.#}%/hr · ~{1} left", ratePerHour, FormatDuration(hoursLeft));
            }
            else
            {
                // Charging
                int remaining = Math.Max(0, 100 - current.BatteryPercent.Value);
                double hoursToFull = remaining / Math.Max(1.0, ratePerHour);
                trend.HasEnoughData = true;
                trend.DrainPercentPerHour = ratePerHour;
                trend.IsChargingTrend = true;
                trend.SummaryText = remaining == 0
                    ? "Fully charged"
                    : string.Format("+{0:0.#}%/hr · ~{1} to full", ratePerHour, FormatDuration(hoursToFull));
            }

            return trend;
        }

        private static string FormatDuration(double hours)
        {
            if (hours > 48) return "48h+";
            int totalMins = (int)Math.Round(hours * 60);
            int h = totalMins / 60;
            int m = totalMins % 60;
            if (h > 0 && m > 0) return string.Format("{0}h {1}m", h, m);
            if (h > 0) return string.Format("{0}h", h);
            return string.Format("{0}m", Math.Max(1, m));
        }
    }
}
