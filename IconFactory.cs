using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BatteryWidget
{
    public static class IconFactory
    {
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool DestroyIcon(IntPtr handle);

        public static ImageSource GetAppWindowIcon()
        {
            try
            {
                string exePath = System.Reflection.Assembly.GetExecutingAssembly().Location;
                using (Icon ico = Icon.ExtractAssociatedIcon(exePath))
                {
                    if (ico != null)
                    {
                        ImageSource src = Imaging.CreateBitmapSourceFromHIcon(
                            ico.Handle,
                            Int32Rect.Empty,
                            BitmapSizeOptions.FromEmptyOptions());
                        src.Freeze();
                        return src;
                    }
                }
            }
            catch { }
            return null;
        }

        // Crisp 24x24 line-art geometries matched to the reference design
        public static Geometry GetDeviceGeometry(DeviceKind kind)
        {
            string data;
            switch (kind)
            {
                case DeviceKind.Laptop:
                    // Sleek open laptop bezel + rounded base lip
                    data = "M5.5,6.5 H18.5 A1.5,1.5 0 0,1 20,8 V16 H4 V8 A1.5,1.5 0 0,1 5.5,6.5 Z M2,17.5 H22 A1,1 0 0,1 21,18.5 H3 A1,1 0 0,1 2,17.5 Z";
                    break;
                case DeviceKind.Earbuds:
                    // Twin AirPods-style wireless earbuds with curved heads and stems
                    data = "M7.2,5.5 C5.2,5.5 4,7 4,8.8 C4,10.6 5.2,11.9 7,12 V18.2 A1.1,1.1 0 0,0 9.2,18.2 V8.8 C9.2,6.9 8.5,5.5 7.2,5.5 Z M6.1,8.3 A0.7,0.7 0 1,0 6.1,8.4 M16.8,5.5 C18.8,5.5 20,7 20,8.8 C20,10.6 18.8,11.9 17,12 V18.2 A1.1,1.1 0 0,1 14.8,18.2 V8.8 C14.8,6.9 15.5,5.5 16.8,5.5 Z M17.9,8.3 A0.7,0.7 0 1,0 17.9,8.4";
                    break;
                case DeviceKind.Speaker:
                    // Cylindrical portable speaker (SRS-XB100 style) with top ellipse and bottom rim
                    data = "M6.5,6.5 C6.5,5 9,4 12,4 C15,4 17.5,5 17.5,6.5 C17.5,8 15,9 12,9 C9,9 6.5,8 6.5,6.5 Z M6.5,6.5 V17.5 C6.5,19 9,20 12,20 C15,20 17.5,19 17.5,17.5 V6.5 M8,16.5 C9.3,17.3 14.7,17.3 16,16.5";
                    break;
                case DeviceKind.Headphones:
                    // Sleek curved headband + rounded ear cups
                    data = "M4,14 V11.5 A8,8 0 0,1 20,11.5 V14 M3.5,13.5 H6.5 A1,1 0 0,1 7.5,14.5 V18 A1.5,1.5 0 0,1 6,19.5 H5 A1.5,1.5 0 0,1 3.5,18 Z M16.5,14.5 A1,1 0 0,1 17.5,13.5 H20.5 V18 A1.5,1.5 0 0,1 19,19.5 H18 A1.5,1.5 0 0,1 16.5,18 Z";
                    break;
                case DeviceKind.Mouse:
                    data = "M12,3 C8.2,3 6,5.8 6,9.5 V14.5 C6,18.2 8.2,21 12,21 C15.8,21 18,18.2 18,14.5 V9.5 C18,5.8 15.8,3 12,3 Z M12,6.5 V10.5";
                    break;
                case DeviceKind.Keyboard:
                    data = "M3,6 H21 A1,1 0 0,1 22,7 V17 A1,1 0 0,1 21,18 H3 A1,1 0 0,1 2,17 V7 A1,1 0 0,1 3,6 Z M6,9.5 H8 M11,9.5 H13 M16,9.5 H18 M7,14 H17";
                    break;
                case DeviceKind.Gamepad:
                    data = "M6.5,8 H17.5 A4,4 0 0,1 21.5,12 L20.5,17 A2.2,2.2 0 0,1 17.5,18 L14.8,15 H9.2 L6.5,18 A2.2,2.2 0 0,1 3.5,17 L2.5,12 A4,4 0 0,1 6.5,8 Z M7.5,11 V14 M6,12.5 H9 M16,11.5 A0.6,0.6 0 1,0 16,11.6 M18,13 A0.6,0.6 0 1,0 18,13.1";
                    break;
                case DeviceKind.Phone:
                    data = "M7,2.5 H17 A1.5,1.5 0 0,1 18.5,4 V20 A1.5,1.5 0 0,1 17,21.5 H7 A1.5,1.5 0 0,1 5.5,20 V4 A1.5,1.5 0 0,1 7,2.5 Z M10.5,18 H13.5";
                    break;
                default:
                    data = "M12,3 L17,8 L12,12 L17,16 L12,21 Z M7,8 L12,12 L7,16";
                    break;
            }
            return Geometry.Parse(data);
        }

        public static Geometry GetBoltGeometry()
        {
            return Geometry.Parse("M13.5,2 L5,13 H11.5 L10.5,22 L19,11 H12.5 Z");
        }

        // Crisp notched gear icon
        public static Geometry GetSettingsGeometry()
        {
            return Geometry.Parse("M12,8.5 A3.5,3.5 0 1,0 12,15.5 A3.5,3.5 0 1,0 12,8.5 Z M10.4,3 H13.6 L14.1,5.2 A6.8,6.8 0 0,1 16,6.3 L18,5.3 L20.2,7.5 L19.2,9.5 A6.8,6.8 0 0,1 20.3,11.4 L22,11.9 V15.1 L19.8,15.6 A6.8,6.8 0 0,1 18.7,17.5 L19.7,19.5 L17.5,21.7 L15.5,20.7 A6.8,6.8 0 0,1 13.6,21.8 L13.1,23.5 H9.9 L9.4,21.3 A6.8,6.8 0 0,1 7.5,20.2 L5.5,21.2 L3.3,19 L4.3,17 A6.8,6.8 0 0,1 3.2,15.1 L1.5,14.6 V11.4 L3.7,10.9 A6.8,6.8 0 0,1 4.8,9 L3.8,7 L6,4.8 L8,5.8 A6.8,6.8 0 0,1 9.9,4.7 Z");
        }

        public static Geometry GetRefreshGeometry()
        {
            return Geometry.Parse("M19.5,12 A7.5,7.5 0 1,1 17.2,6.6 M19.5,3.2 V7.6 H15.1");
        }

        // Angled pushpin matching the reference image
        public static Geometry GetPinGeometry()
        {
            return Geometry.Parse("M14.5,3.5 L20.5,9.5 L18.5,11.5 L17,10.5 L13.5,14 L14,16 L12.5,17.5 L9.5,14.5 L4,20 L9.5,14.5 L6.5,11.5 L8,10 L10,10.5 L13.5,7 L12.5,5.5 Z");
        }

        public static Geometry GetCloseGeometry()
        {
            return Geometry.Parse("M6.5,6.5 L17.5,17.5 M17.5,6.5 L6.5,17.5");
        }

        public static Geometry GetBluetoothGeometry()
        {
            return Geometry.Parse("M12,3 L17.2,7.8 L12,12 L17.2,16.2 L12,21 Z M7.2,7.8 L12,12 L7.2,16.2");
        }

        public static Icon CreateTrayIcon(int? laptopPercent)
        {
            using (Bitmap bmp = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(System.Drawing.Color.Transparent);

                using (System.Drawing.Brush bg = new SolidBrush(System.Drawing.Color.FromArgb(245, 22, 28, 36)))
                {
                    g.FillEllipse(bg, 1, 1, 30, 30);
                }

                System.Drawing.Color accent = System.Drawing.Color.FromArgb(61, 224, 122);
                if (laptopPercent.HasValue)
                {
                    if (laptopPercent.Value <= 20) accent = System.Drawing.Color.FromArgb(248, 113, 113);
                    else if (laptopPercent.Value <= 45) accent = System.Drawing.Color.FromArgb(251, 191, 54);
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
