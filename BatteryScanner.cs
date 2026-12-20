using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace BatteryWidget
{
    public static class BatteryScanner
    {
        public const string LaptopId = "__laptop__";

        private const int DIGCF_PRESENT = 0x00000002;
        private const int DIGCF_ALLCLASSES = 0x00000004;

        private const uint DEVPROP_TYPE_BYTE = 0x00000003;
        private const uint DEVPROP_TYPE_UINT32 = 0x00000007;
        private const uint DEVPROP_TYPE_GUID = 0x0000000D;
        private const uint DEVPROP_TYPE_BOOLEAN = 0x00000011;
        private const uint DEVPROP_TYPE_STRING = 0x00000012;

        private static readonly IntPtr INVALID_HANDLE_VALUE = new IntPtr(-1);

        // DEVPKEY_Bluetooth_Battery {104EA319-6EE2-4701-BD47-8DDBF425BBE5}, 2
        private static readonly DEVPROPKEY PKEY_Bluetooth_Battery = new DEVPROPKEY
        {
            fmtid = new Guid("104EA319-6EE2-4701-BD47-8DDBF425BBE5"),
            pid = 2
        };

        // DEVPKEY_Device_ContainerId {8C7ED206-3F8A-4827-B3AB-AE9E1FAEFC6C}, 2
        private static readonly DEVPROPKEY PKEY_Device_ContainerId = new DEVPROPKEY
        {
            fmtid = new Guid("8C7ED206-3F8A-4827-B3AB-AE9E1FAEFC6C"),
            pid = 2
        };

        // DEVPKEY_Device_FriendlyName {A45C254E-DF1C-4EFD-8020-67D146A850E0}, 14
        private static readonly DEVPROPKEY PKEY_Device_FriendlyName = new DEVPROPKEY
        {
            fmtid = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"),
            pid = 14
        };

        // DEVPKEY_Device_DeviceDesc {A45C254E-DF1C-4EFD-8020-67D146A850E0}, 2
        private static readonly DEVPROPKEY PKEY_Device_DeviceDesc = new DEVPROPKEY
        {
            fmtid = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"),
            pid = 2
        };

        // DEVPKEY_Device_IsConnected {83DA6326-97A6-4088-9453-A1923F573B29}, 15
        private static readonly DEVPROPKEY PKEY_Device_IsConnected = new DEVPROPKEY
        {
            fmtid = new Guid("83DA6326-97A6-4088-9453-A1923F573B29"),
            pid = 15
        };

        // DEVPKEY_Device_Class {A45C254E-DF1C-4EFD-8020-67D146A850E0}, 9
        private static readonly DEVPROPKEY PKEY_Device_Class = new DEVPROPKEY
        {
            fmtid = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"),
            pid = 9
        };

        [StructLayout(LayoutKind.Sequential)]
        private struct SYSTEM_POWER_STATUS
        {
            public byte ACLineStatus;
            public byte BatteryFlag;
            public byte BatteryLifePercent;
            public byte SystemStatusFlag;
            public int BatteryLifeTime;
            public int BatteryFullLifeTime;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SP_DEVINFO_DATA
        {
            public uint cbSize;
            public Guid ClassGuid;
            public uint DevInst;
            public IntPtr Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DEVPROPKEY
        {
            public Guid fmtid;
            public uint pid;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS lpSystemPowerStatus);

        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr SetupDiGetClassDevsW(
            IntPtr ClassGuid,
            string Enumerator,
            IntPtr hwndParent,
            uint Flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern bool SetupDiEnumDeviceInfo(
            IntPtr DeviceInfoSet,
            uint MemberIndex,
            ref SP_DEVINFO_DATA DeviceInfoData);

        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool SetupDiGetDeviceInstanceIdW(
            IntPtr DeviceInfoSet,
            ref SP_DEVINFO_DATA DeviceInfoData,
            StringBuilder DeviceInstanceId,
            int DeviceInstanceIdSize,
            out int RequiredSize);

        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool SetupDiGetDevicePropertyW(
            IntPtr DeviceInfoSet,
            ref SP_DEVINFO_DATA DeviceInfoData,
            ref DEVPROPKEY PropertyKey,
            out uint PropertyType,
            byte[] PropertyBuffer,
            uint PropertyBufferSize,
            out uint RequiredSize,
            uint Flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern bool SetupDiDestroyDeviceInfoList(IntPtr DeviceInfoSet);

        private class ContainerAgg
        {
            public string Key;
            public string BestName;
            public int NameScore;
            public int? BatteryPercent;
            public bool IsConnected;
            public bool HasBatteryProp;
            public bool LooksLikeBluetoothGadget;
        }

        public static List<BatteryDevice> ScanAll()
        {
            List<BatteryDevice> results = new List<BatteryDevice>();

            BatteryDevice laptop = ReadLaptopBattery();
            if (laptop != null)
            {
                results.Add(laptop);
            }

            List<BatteryDevice> peripherals = ReadBluetoothAndPeripheralDevices();
            peripherals.Sort(CompareDevices);
            results.AddRange(peripherals);

            return results;
        }

        private static int CompareDevices(BatteryDevice a, BatteryDevice b)
        {
            if (a.IsConnected != b.IsConnected)
                return a.IsConnected ? -1 : 1;
            if (a.HasBatteryData != b.HasBatteryData)
                return a.HasBatteryData ? -1 : 1;
            return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
        }

        private static BatteryDevice ReadLaptopBattery()
        {
            SYSTEM_POWER_STATUS status;
            if (!GetSystemPowerStatus(out status))
                return null;

            // 128 = No system battery; 255 = Unknown
            if ((status.BatteryFlag & 128) != 0 || status.BatteryLifePercent > 100)
                return null;

            bool onAc = status.ACLineStatus == 1;
            bool isCharging = (status.BatteryFlag & 8) != 0;

            string statusText;
            if (isCharging)
            {
                statusText = status.BatteryLifePercent >= 100 ? "Fully charged" : "Charging";
            }
            else if (onAc)
            {
                statusText = "Plugged in";
            }
            else if (status.BatteryLifeTime > 0)
            {
                int totalMins = status.BatteryLifeTime / 60;
                int hours = totalMins / 60;
                int mins = totalMins % 60;
                if (hours > 0)
                    statusText = string.Format("{0}h {1}m left", hours, mins);
                else
                    statusText = string.Format("{0}m left", mins);
            }
            else
            {
                statusText = "On battery";
            }

            return new BatteryDevice
            {
                Id = LaptopId,
                Name = "This Laptop",
                BatteryPercent = status.BatteryLifePercent,
                IsConnected = true,
                IsCharging = isCharging,
                HasBatteryData = true,
                StatusText = statusText,
                Kind = DeviceKind.Laptop,
                LastUpdated = DateTime.Now
            };
        }

        private static List<BatteryDevice> ReadBluetoothAndPeripheralDevices()
        {
            Dictionary<string, ContainerAgg> map = new Dictionary<string, ContainerAgg>(StringComparer.OrdinalIgnoreCase);
            IntPtr infoSet = SetupDiGetClassDevsW(IntPtr.Zero, null, IntPtr.Zero, DIGCF_PRESENT | DIGCF_ALLCLASSES);
            if (infoSet == INVALID_HANDLE_VALUE)
                return new List<BatteryDevice>();

            try
            {
                SP_DEVINFO_DATA devInfo = new SP_DEVINFO_DATA();
                devInfo.cbSize = (uint)Marshal.SizeOf(typeof(SP_DEVINFO_DATA));
                StringBuilder idBuilder = new StringBuilder(512);
                byte[] buffer = new byte[1024];

                uint index = 0;
                while (SetupDiEnumDeviceInfo(infoSet, index, ref devInfo))
                {
                    index++;
                    idBuilder.Length = 0;
                    int reqSize;
                    if (!SetupDiGetDeviceInstanceIdW(infoSet, ref devInfo, idBuilder, idBuilder.Capacity, out reqSize))
                        continue;

                    string instanceId = idBuilder.ToString();
                    int? battery = TryReadBatteryPercent(infoSet, ref devInfo, buffer);
                    bool isBth = instanceId.StartsWith("BTHENUM\\", StringComparison.OrdinalIgnoreCase) ||
                                 instanceId.StartsWith("BTHLE\\", StringComparison.OrdinalIgnoreCase) ||
                                 instanceId.StartsWith("BTHLEDEVICE\\", StringComparison.OrdinalIgnoreCase);

                    if (!isBth && !battery.HasValue)
                        continue;

                    // Skip generic Bluetooth radio/enumerators and service nodes
                    string friendly = TryReadString(infoSet, ref devInfo, PKEY_Device_FriendlyName, buffer);
                    string desc = TryReadString(infoSet, ref devInfo, PKEY_Device_DeviceDesc, buffer);
                    string devClass = TryReadString(infoSet, ref devInfo, PKEY_Device_Class, buffer);
                    string rawName = !string.IsNullOrEmpty(friendly) ? friendly : desc;

                    if (ShouldIgnoreNode(instanceId, rawName, devClass, battery.HasValue))
                        continue;

                    bool? connected = TryReadBool(infoSet, ref devInfo, PKEY_Device_IsConnected, buffer);
                    Guid? containerGuid = TryReadGuid(infoSet, ref devInfo, PKEY_Device_ContainerId, buffer);

                    string key;
                    if (containerGuid.HasValue && containerGuid.Value != Guid.Empty)
                    {
                        key = "bt:" + containerGuid.Value.ToString("N");
                    }
                    else
                    {
                        key = "inst:" + CleanDisplayName(rawName).ToLowerInvariant();
                    }

                    ContainerAgg agg;
                    if (!map.TryGetValue(key, out agg))
                    {
                        agg = new ContainerAgg { Key = key, BestName = string.Empty, NameScore = -1 };
                        map[key] = agg;
                    }

                    if (battery.HasValue)
                    {
                        agg.BatteryPercent = battery.Value;
                        agg.HasBatteryProp = true;
                    }

                    if (connected.HasValue && connected.Value)
                    {
                        agg.IsConnected = true;
                    }

                    if (isBth)
                    {
                        agg.LooksLikeBluetoothGadget = true;
                    }

                    int score = ScoreDeviceName(rawName, devClass, instanceId);
                    string cleaned = CleanDisplayName(rawName);
                    if (!string.IsNullOrEmpty(cleaned) && score > agg.NameScore)
                    {
                        agg.BestName = cleaned;
                        agg.NameScore = score;
                    }
                }
            }
            catch (Exception ex)
            {
                SettingsStore.LogError("BatteryScanner.ReadBluetoothAndPeripheralDevices", ex);
            }
            finally
            {
                SetupDiDestroyDeviceInfoList(infoSet);
            }

            List<BatteryDevice> list = new List<BatteryDevice>();
            foreach (ContainerAgg agg in map.Values)
            {
                if (string.IsNullOrEmpty(agg.BestName))
                    continue;

                if (IsGenericAdapterName(agg.BestName))
                    continue;

                if (!agg.HasBatteryProp && !agg.LooksLikeBluetoothGadget)
                    continue;

                // Trust Windows DEVPKEY_Device_IsConnected; Windows caches last battery % even when disconnected
                bool isConnected = agg.IsConnected;

                string statusText;
                if (isConnected && agg.HasBatteryProp)
                    statusText = "Connected";
                else if (isConnected)
                    statusText = "Connected · no battery info";
                else if (agg.HasBatteryProp && agg.BatteryPercent.HasValue)
                    statusText = string.Format("Offline · last {0}%", agg.BatteryPercent.Value);
                else
                    statusText = "Paired (offline)";

                list.Add(new BatteryDevice
                {
                    Id = agg.Key,
                    Name = agg.BestName,
                    BatteryPercent = agg.BatteryPercent,
                    IsConnected = isConnected,
                    IsCharging = false,
                    HasBatteryData = agg.HasBatteryProp,
                    StatusText = statusText,
                    Kind = GuessKind(agg.BestName),
                    LastUpdated = DateTime.Now
                });
            }

            return list;
        }

        private static bool ShouldIgnoreNode(string instanceId, string rawName, string devClass, bool hasBattery)
        {
            if (hasBattery) return false;
            if (string.IsNullOrEmpty(rawName)) return true;

            if (instanceId.IndexOf("{00001105-", StringComparison.OrdinalIgnoreCase) >= 0 || // Object Push
                instanceId.IndexOf("{00001106-", StringComparison.OrdinalIgnoreCase) >= 0 || // File Transfer
                instanceId.IndexOf("{00001108-", StringComparison.OrdinalIgnoreCase) >= 0 || // Headset service
                instanceId.IndexOf("{0000110A-", StringComparison.OrdinalIgnoreCase) >= 0 || // Audio Source
                instanceId.IndexOf("{0000110B-", StringComparison.OrdinalIgnoreCase) >= 0 || // Audio Sink
                instanceId.IndexOf("{0000110C-", StringComparison.OrdinalIgnoreCase) >= 0 || // AVRCP Target
                instanceId.IndexOf("{0000110E-", StringComparison.OrdinalIgnoreCase) >= 0 || // AVRCP Controller
                instanceId.IndexOf("{00001112-", StringComparison.OrdinalIgnoreCase) >= 0 || // Headset AG
                instanceId.IndexOf("{00001115-", StringComparison.OrdinalIgnoreCase) >= 0 || // PANU
                instanceId.IndexOf("{00001116-", StringComparison.OrdinalIgnoreCase) >= 0 || // NAP
                instanceId.IndexOf("{0000111F-", StringComparison.OrdinalIgnoreCase) >= 0 || // HFP AG
                instanceId.IndexOf("{0000112D-", StringComparison.OrdinalIgnoreCase) >= 0 || // SIM Access
                instanceId.IndexOf("{0000112F-", StringComparison.OrdinalIgnoreCase) >= 0 || // Phonebook
                instanceId.IndexOf("{00001132-", StringComparison.OrdinalIgnoreCase) >= 0 || // Message Access
                instanceId.IndexOf("{00001200-", StringComparison.OrdinalIgnoreCase) >= 0 || // Device ID
                instanceId.IndexOf("{00001800-", StringComparison.OrdinalIgnoreCase) >= 0 || // GAP
                instanceId.IndexOf("{00001801-", StringComparison.OrdinalIgnoreCase) >= 0)   // GATT
            {
                return true;
            }

            string lower = rawName.ToLowerInvariant();
            if (lower.Contains("standard serial over bluetooth") ||
                lower.Contains("standard modem over bluetooth") ||
                lower.Contains("rfcomm protocol") ||
                lower.Contains("bluetooth enumerator") ||
                lower.Contains("personal area network") ||
                lower.Contains("service discovery") ||
                lower.Contains("device identification") ||
                lower.Contains("generic access profile") ||
                lower.Contains("generic attribute profile") ||
                lower.Contains("object push") ||
                lower.Contains("phonebook access") ||
                lower.Contains("sim access") ||
                lower.Contains("cdp proximal") ||
                lower.Contains("nearbysharing") ||
                lower.Contains("smsmms") ||
                lower.Contains("sms/mms") ||
                lower.Contains("bluetooth peripheral device") ||
                lower == "serial port" ||
                lower == "jl_spp" ||
                lower == "icservice_new")
            {
                return true;
            }

            return false;
        }

        private static bool IsGenericAdapterName(string name)
        {
            string lower = name.Trim().ToLowerInvariant();
            return lower == "bluetooth" ||
                   lower.StartsWith("intel(r) wireless bluetooth") ||
                   lower.StartsWith("realtek bluetooth") ||
                   lower.StartsWith("mediatek bluetooth") ||
                   lower.StartsWith("microsoft bluetooth") ||
                   lower.Contains("wireless bluetooth(r)") ||
                   lower.Contains("bluetooth adapter");
        }

        private static int ScoreDeviceName(string rawName, string devClass, string instanceId)
        {
            if (string.IsNullOrEmpty(rawName)) return -1;
            int score = 10;
            string lower = rawName.ToLowerInvariant();

            if (string.Equals(devClass, "Bluetooth", StringComparison.OrdinalIgnoreCase)) score += 30;
            if (instanceId.StartsWith("BTHENUM\\DEV_", StringComparison.OrdinalIgnoreCase)) score += 50;
            if (instanceId.StartsWith("BTHLE\\DEV_", StringComparison.OrdinalIgnoreCase)) score += 50;
            if (lower.Contains("avrcp")) score -= 20;
            if (lower.Contains("hands-free")) score -= 15;
            if (lower.Contains("a2dp")) score -= 15;
            if (lower.Contains("stereo")) score -= 10;
            if (lower.Contains("headset audio gateway")) score -= 40;
            if (lower.Contains("generic attribute")) score -= 40;

            return score;
        }

        private static string CleanDisplayName(string name)
        {
            if (string.IsNullOrEmpty(name)) return string.Empty;
            string cleaned = name.Trim();
            string[] suffixes = new[]
            {
                " Hands-Free AG Audio",
                " Hands-Free HF Audio",
                " Hands-Free AG",
                " Hands-Free HF",
                " Hands-Free",
                " Avrcp Transport",
                " A2DP SNK",
                " Stereo",
                " Headset"
            };

            bool changed = true;
            while (changed)
            {
                changed = false;
                for (int i = 0; i < suffixes.Length; i++)
                {
                    if (cleaned.EndsWith(suffixes[i], StringComparison.OrdinalIgnoreCase) &&
                        cleaned.Length > suffixes[i].Length + 2)
                    {
                        cleaned = cleaned.Substring(0, cleaned.Length - suffixes[i].Length).Trim();
                        changed = true;
                    }
                }
            }

            return cleaned;
        }

        private static DeviceKind GuessKind(string name)
        {
            string n = name.ToLowerInvariant();

            if (n.Contains("buds") || n.Contains("airdopes") || n.Contains("earbud") ||
                n.Contains("airpods") || n.Contains("wf-") || n.Contains("tws") ||
                n.Contains("pods") || n.Contains("earphone") || n.Contains("neckband"))
                return DeviceKind.Earbuds;

            if (n.Contains("headphone") || n.Contains("wh-") || n.Contains("bose") ||
                n.Contains("sennheiser") || n.Contains("beats") || n.Contains("h300") ||
                n.Contains("headset") || n.Contains("rockerz") || n.Contains("crusher") ||
                n.Contains("qc"))
                return DeviceKind.Headphones;

            if (n.Contains("stone") || n.Contains("speaker") || n.Contains("srs-") ||
                n.Contains("soundbar") || n.Contains("jbl") || n.Contains("boom") ||
                n.Contains("fuze") || n.Contains("apollo") || n.Contains("pure sound") ||
                n.Contains("flip") || n.Contains("charge") || n.Contains("go 3") ||
                n.Contains("wuzhi"))
                return DeviceKind.Speaker;

            if (n.Contains("mouse") || n.Contains("mx master") || n.Contains("mx anywhere") ||
                n.Contains("m720") || n.Contains("g305") || n.Contains("viper") || n.Contains("deathadder"))
                return DeviceKind.Mouse;

            if (n.Contains("keyboard") || n.Contains("kbd") || n.Contains("keychron") ||
                n.Contains("mx keys") || n.Contains("k380") || n.Contains("k400"))
                return DeviceKind.Keyboard;

            if (n.Contains("xbox") || n.Contains("controller") || n.Contains("gamepad") ||
                n.Contains("dualsense") || n.Contains("dualshock") || n.Contains("joy-con"))
                return DeviceKind.Gamepad;

            if (n.Contains("phone") || n.Contains("pixel") || n.Contains("iphone") ||
                n.Contains("galaxy") || n.Contains("blackberry") || n.Contains("oneplus") ||
                n.Contains("redmi") || n.Contains("m04") || n.Contains("s2") || n.Contains("xiaomi"))
                return DeviceKind.Phone;

            return DeviceKind.Other;
        }

        private static int? TryReadBatteryPercent(IntPtr infoSet, ref SP_DEVINFO_DATA devInfo, byte[] buffer)
        {
            DEVPROPKEY key = PKEY_Bluetooth_Battery;
            uint propType;
            uint reqSize;
            if (!SetupDiGetDevicePropertyW(infoSet, ref devInfo, ref key, out propType, buffer, (uint)buffer.Length, out reqSize, 0))
                return null;

            if (propType == DEVPROP_TYPE_BYTE && reqSize >= 1)
            {
                int val = buffer[0];
                if (val >= 0 && val <= 100) return val;
            }
            else if (propType == DEVPROP_TYPE_UINT32 && reqSize >= 4)
            {
                uint val = BitConverter.ToUInt32(buffer, 0);
                if (val <= 100) return (int)val;
            }

            return null;
        }

        private static bool? TryReadBool(IntPtr infoSet, ref SP_DEVINFO_DATA devInfo, DEVPROPKEY key, byte[] buffer)
        {
            uint propType;
            uint reqSize;
            if (!SetupDiGetDevicePropertyW(infoSet, ref devInfo, ref key, out propType, buffer, (uint)buffer.Length, out reqSize, 0))
                return null;

            if (propType == DEVPROP_TYPE_BOOLEAN && reqSize >= 1)
            {
                return buffer[0] != 0;
            }

            return null;
        }

        private static Guid? TryReadGuid(IntPtr infoSet, ref SP_DEVINFO_DATA devInfo, DEVPROPKEY key, byte[] buffer)
        {
            uint propType;
            uint reqSize;
            if (!SetupDiGetDevicePropertyW(infoSet, ref devInfo, ref key, out propType, buffer, (uint)buffer.Length, out reqSize, 0))
                return null;

            if (propType == DEVPROP_TYPE_GUID && reqSize >= 16)
            {
                byte[] guidBytes = new byte[16];
                Array.Copy(buffer, guidBytes, 16);
                return new Guid(guidBytes);
            }

            return null;
        }

        private static string TryReadString(IntPtr infoSet, ref SP_DEVINFO_DATA devInfo, DEVPROPKEY key, byte[] buffer)
        {
            uint propType;
            uint reqSize;
            if (!SetupDiGetDevicePropertyW(infoSet, ref devInfo, ref key, out propType, buffer, (uint)buffer.Length, out reqSize, 0))
                return string.Empty;

            if (propType == DEVPROP_TYPE_STRING && reqSize >= 2)
            {
                string raw = Encoding.Unicode.GetString(buffer, 0, (int)reqSize);
                int nullIdx = raw.IndexOf('\0');
                if (nullIdx >= 0) raw = raw.Substring(0, nullIdx);
                return raw.Trim();
            }

            return string.Empty;
        }
    }
}
