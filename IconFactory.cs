using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;

namespace BatteryWidget
{
    public static class IconFactory
    {
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool DestroyIcon(IntPtr handle);

        public static Geometry GetDeviceGeometry(DeviceKind kind)
        {
            string data;
            switch (kind)
            {
                case DeviceKind.Laptop:
                    data = "M4,6 H20 V16 H4 Z M2,17 H22 V19 H2 Z";
                    break;
                case DeviceKind.Headphones:
                    data = "M4,14 V12 A8,8 0 0,1 20,12 V14 M4,13 H7 V19 H4 A1,1 0 0,1 3,18 V14 A1,1 0 0,1 4,13 Z M17,13 H20 A1,1 0 0,1 21,14 V18 A1,1 0 0,1 20,19 H17 Z";
                    break;
                case DeviceKind.Earbuds:
                    data = "M7,6 A3,3 0 1,1 7,12 V18 H5 V11.5 A3,3 0 0,1 7,6 Z M17,6 A3,3 0 1,0 17,12 V18 H19 V11.5 A3,3 0 0,0 17,6 Z";
                    break;
                case DeviceKind.Speaker:
                    data = "M6,3 H18 V21 H6 Z M12,7 A2,2 0 1,0 12,11 A2,2 0 1,0 12,7 Z M12,13 A3.5,3.5 0 1,0 12,20 A3.5,3.5 0 1,0 12,13 Z";
                    break;
                case DeviceKind.Mouse:
                    data = "M12,3 C8.5,3 6,5.8 6,9.5 V14.5 C6,18.2 8.5,21 12,21 C15.5,21 18,18.2 18,14.5 V9.5 C18,5.8 15.5,3 12,3 Z M12,6 V10";
                    break;
                case DeviceKind.Keyboard:
                    data = "M3,6 H21 V18 H3 Z M6,9 H8 V11 H6 Z M10,9 H12 V11 H10 Z M14,9 H16 V11 H14 Z M17,9 H19 V11 H17 Z M7,13 H17 V15 H7 Z";
                    break;
                case DeviceKind.Gamepad:
                    data = "M6,8 H18 A4,4 0 0,1 22,12 L21,17 A2,2 0 0,1 18,18 L15,15 H9 L6,18 A2,2 0 0,1 3,17 L2,12 A4,4 0 0,1 6,8 Z M7,11 V14 M5.5,12.5 H8.5 M16.5,11.5 A0.8,0.8 0 1,0 16.5,11.6 M18.5,13 A0.8,0.8 0 1,0 18.5,13.1";
                    break;
                case DeviceKind.Phone:
                    data = "M7,2 H17 V22 H7 Z M11,18.5 H13";
                    break;
                default:
                    // Bluetooth glyph
                    data = "M12,3 L17,8 L12,12 L17,16 L12,21 Z M7,8 L12,12 L7,16";
                    break;
            }
            return Geometry.Parse(data);
        }

        public static Geometry GetBoltGeometry()
        {
            return Geometry.Parse("M13,2 L4,14 H11 L10,22 L20,10 H13 Z");
        }

        public static Geometry GetSettingsGeometry()
        {
            return Geometry.Parse("M12,8 A4,4 0 1,0 12,16 A4,4 0 1,0 12,8 Z M12,2 V4 M12,20 V22 M2,12 H4 M20,12 H22 M4.9,4.9 L6.3,6.3 M17.7,17.7 L19.1,19.1 M4.9,19.1 L6.3,17.7 M17.7,6.3 L19.1,4.9");
        }

        public static Geometry GetRefreshGeometry()
        {
            return Geometry.Parse("M20,12 A8,8 0 1,1 17.6,6.3 M20,3 V7.5 H15.5");
        }

        public static Geometry GetPinGeometry()
        {
            return Geometry.Parse("M9,4 H15 L14,10 L17,13 H7 L10,10 Z M12,13 V21");
        }

        public static Geometry GetCloseGeometry()
        {
            return Geometry.Parse("M6,6 L18,18 M18,6 L6,18");
        }

        public static Geometry GetBluetoothGeometry()
        {
            return Geometry.Parse("M12,3 L17,8 L12,12 L17,16 L12,21 Z M7,8 L12,12 L7,16");
        }

        public static Icon CreateTrayIcon(int? laptopPercent)
        {
            using (Bitmap bmp = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(System.Drawing.Color.Transparent);

                // Outer rounded dark circle background
                using (System.Drawing.Brush bg = new SolidBrush(System.Drawing.Color.FromArgb(240, 24, 28, 38)))
                {
                    g.FillEllipse(bg, 1, 1, 30, 30);
                }

                // Ring color based on battery level
                System.Drawing.Color accent = System.Drawing.Color.FromArgb(52, 211, 153); // green
                if (laptopPercent.HasValue)
                {
                    if (laptopPercent.Value <= 20) accent = System.Drawing.Color.FromArgb(248, 113, 113); // red
                    else if (laptopPercent.Value <= 45) accent = System.Drawing.Color.FromArgb(251, 191, 36); // amber
                }

                using (System.Drawing.Pen pen = new System.Drawing.Pen(System.Drawing.Color.FromArgb(70, 255, 255, 255), 3f))
                {
                    g.DrawEllipse(pen, 5, 5, 22, 22);
                }

                float sweep = laptopPercent.HasValue ? (laptopPercent.Value / 100f) * 360f : 270f;
                using (System.Drawing.Pen accentPen = new System.Drawing.Pen(accent, 3f))
                {
                    accentPen.StartCap = LineCap.Round;
                    accentPen.EndCap = LineCap.Round;
                    g.DrawArc(accentPen, 5, 5, 22, 22, -90f, sweep);
                }

                // Tiny inner dot/battery bar
                using (System.Drawing.Brush dot = new SolidBrush(accent))
                {
                    g.FillRectangle(dot, 12, 12, 8, 8);
                }

                IntPtr hIcon = bmp.GetHicon();
                Icon clone = (Icon)Icon.FromHandle(hIcon).Clone();
                DestroyIcon(hIcon);
                return clone;
            }
        }
    }
}
