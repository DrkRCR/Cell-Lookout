using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace BatteryWidget
{
    public class BatterySparklineControl : FrameworkElement
    {
        public List<BatterySample> Samples { get; set; }
        public Color AccentColor { get; set; }
        public Color GridColor { get; set; }
        public Color TextColor { get; set; }

        public BatterySparklineControl()
        {
            Samples = new List<BatterySample>();
            AccentColor = Color.FromRgb(52, 211, 153);
            GridColor = Color.FromArgb(40, 255, 255, 255);
            TextColor = Color.FromRgb(148, 163, 184);
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth;
            double h = ActualHeight;
            if (w < 40 || h < 30) return;

            double padLeft = 28;
            double padRight = 8;
            double padTop = 8;
            double padBottom = 18;
            double plotW = w - padLeft - padRight;
            double plotH = h - padTop - padBottom;

            Pen gridPen = new Pen(new SolidColorBrush(GridColor), 1.0);
            gridPen.DashStyle = new DashStyle(new double[] { 2, 3 }, 0);
            Typeface tf = new Typeface("Segoe UI");
            Brush labelBrush = new SolidColorBrush(TextColor);

            int[] levels = new[] { 100, 50, 0 };
            for (int i = 0; i < levels.Length; i++)
            {
                double y = padTop + plotH * (1.0 - levels[i] / 100.0);
                dc.DrawLine(gridPen, new Point(padLeft, y), new Point(padLeft + plotW, y));
                FormattedText ft = new FormattedText(
                    levels[i] + "%",
                    System.Globalization.CultureInfo.CurrentCulture,
                    FlowDirection.LeftToRight,
                    tf,
                    9.5,
                    labelBrush);
                dc.DrawText(ft, new Point(0, y - 6));
            }

            if (Samples == null || Samples.Count < 2)
            {
                FormattedText msg = new FormattedText(
                    "More samples needed for 24h trend chart",
                    System.Globalization.CultureInfo.CurrentCulture,
                    FlowDirection.LeftToRight,
                    tf,
                    11,
                    labelBrush);
                dc.DrawText(msg, new Point(padLeft + (plotW - msg.Width) / 2.0, padTop + plotH / 2.0 - 8));
                return;
            }

            long minT = Samples[0].UnixSeconds;
            long maxT = Samples[Samples.Count - 1].UnixSeconds;
            double span = Math.Max(60.0, (double)(maxT - minT));

            StreamGeometry lineGeo = new StreamGeometry();
            StreamGeometry areaGeo = new StreamGeometry();
            Point firstPt = new Point();
            Point lastPt = new Point();

            using (StreamGeometryContext lctx = lineGeo.Open())
            using (StreamGeometryContext actx = areaGeo.Open())
            {
                for (int i = 0; i < Samples.Count; i++)
                {
                    double tx = (Samples[i].UnixSeconds - minT) / span;
                    double px = padLeft + tx * plotW;
                    double py = padTop + (1.0 - Math.Max(0, Math.Min(100, Samples[i].Percent)) / 100.0) * plotH;
                    Point pt = new Point(px, py);

                    if (i == 0)
                    {
                        firstPt = pt;
                        lctx.BeginFigure(pt, false, false);
                        actx.BeginFigure(new Point(px, padTop + plotH), true, true);
                        actx.LineTo(pt, false, false);
                    }
                    else
                    {
                        lctx.LineTo(pt, true, true);
                        actx.LineTo(pt, false, false);
                    }
                    lastPt = pt;
                }
                actx.LineTo(new Point(lastPt.X, padTop + plotH), false, false);
            }
            lineGeo.Freeze();
            areaGeo.Freeze();

            LinearGradientBrush fill = new LinearGradientBrush(
                Color.FromArgb(85, AccentColor.R, AccentColor.G, AccentColor.B),
                Color.FromArgb(5, AccentColor.R, AccentColor.G, AccentColor.B),
                new Point(0, 0),
                new Point(0, 1));
            dc.DrawGeometry(fill, null, areaGeo);

            Pen linePen = new Pen(new SolidColorBrush(AccentColor), 2.0);
            linePen.LineJoin = PenLineJoin.Round;
            linePen.StartLineCap = PenLineCap.Round;
            linePen.EndLineCap = PenLineCap.Round;
            dc.DrawGeometry(null, linePen, lineGeo);

            // Latest point dot
            dc.DrawEllipse(new SolidColorBrush(AccentColor), null, lastPt, 3.5, 3.5);

            // Time axis labels
            string startLbl = HistoryStore.FromUnixLocal(minT).ToString("HH:mm");
            string endLbl = HistoryStore.FromUnixLocal(maxT).ToString("HH:mm");
            FormattedText ftStart = new FormattedText(startLbl, System.Globalization.CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight, tf, 9.5, labelBrush);
            FormattedText ftEnd = new FormattedText(endLbl, System.Globalization.CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight, tf, 9.5, labelBrush);
            dc.DrawText(ftStart, new Point(padLeft, padTop + plotH + 3));
            dc.DrawText(ftEnd, new Point(padLeft + plotW - ftEnd.Width, padTop + plotH + 3));
        }
    }

    public class HistoryPopupWindow : Window
    {
        private const string GuidPowerSaver = "a1841308-3541-4fab-bc81-f71556f20b4a";
        private const string GuidBalanced = "381b4222-f694-41f0-9685-ff5bb260df2e";
        private const string GuidHighPerf = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";

        private readonly BatteryDevice _device;
        private readonly ThemePalette _palette;
        private readonly string _displayName;
        private readonly DeviceKind _displayKind;
        private TextBlock _powerStatusText;

        public HistoryPopupWindow(BatteryDevice device, ThemePalette palette, string displayName, DeviceKind displayKind)
        {
            _device = device;
            _palette = palette;
            _displayName = string.IsNullOrEmpty(displayName) ? device.Name : displayName;
            _displayKind = displayKind;

            Title = _displayName + " — Battery Details";
            Icon = IconFactory.GetAppWindowIcon();
            Width = 340;
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ResizeMode = ResizeMode.NoResize;
            Background = new SolidColorBrush(_palette.WindowBg);
            Foreground = new SolidColorBrush(_palette.PrimaryText);
            FontFamily = new FontFamily("Segoe UI");
            Topmost = true;

            BuildUi();
        }

        private void BuildUi()
        {
            StackPanel root = new StackPanel { Margin = new Thickness(18) };

            // Header with ring + title
            Grid header = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            BatteryRingControl ring = new BatteryRingControl
            {
                Width = 58,
                Height = 58,
                StrokeThickness = 5,
                Percentage = _device.BatteryPercent,
                IsCharging = _device.IsCharging,
                IsConnected = _device.IsConnected,
                Kind = _displayKind,
                TrackColor = _palette.TrackColor,
                IconColor = _palette.PrimaryText,
                InnerFillColor = Color.FromArgb(_palette.IsLight ? (byte)20 : (byte)80, 15, 23, 42),
                Margin = new Thickness(0, 0, 14, 0)
            };
            Grid.SetColumn(ring, 0);
            header.Children.Add(ring);

            StackPanel info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            info.Children.Add(new TextBlock
            {
                Text = _displayName,
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(_palette.PrimaryText),
                TextTrimming = TextTrimming.CharacterEllipsis
            });

            string pct = _device.BatteryPercent.HasValue ? _device.BatteryPercent.Value + "% · " : "";
            info.Children.Add(new TextBlock
            {
                Text = pct + _device.StatusText,
                FontSize = 12,
                Foreground = new SolidColorBrush(_palette.SecondaryText),
                Margin = new Thickness(0, 2, 0, 0)
            });

            DeviceTrend trend = HistoryStore.EstimateTrend(_device.Id, _device);
            info.Children.Add(new TextBlock
            {
                Text = trend.SummaryText,
                FontSize = 11.5,
                Foreground = new SolidColorBrush(_palette.Accent),
                Margin = new Thickness(0, 2, 0, 0)
            });

            Grid.SetColumn(info, 1);
            header.Children.Add(info);
            root.Children.Add(header);

            // 24h Sparkline card
            Border chartCard = new Border
            {
                CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(_palette.TileBg),
                BorderBrush = new SolidColorBrush(_palette.TileBorder),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 8, 10, 6),
                Margin = new Thickness(0, 0, 0, 14)
            };
            StackPanel chartStack = new StackPanel();
            chartStack.Children.Add(new TextBlock
            {
                Text = "24-Hour Battery History",
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(_palette.SecondaryText),
                Margin = new Thickness(2, 0, 0, 6)
            });
            List<BatterySample> samples = HistoryStore.GetSamples(_device.Id);
            BatterySparklineControl spark = new BatterySparklineControl
            {
                Height = 110,
                Samples = samples,
                AccentColor = BatteryRingControl.GetLevelColor(_device.BatteryPercent, _device.IsConnected),
                GridColor = _palette.TrackColor,
                TextColor = _palette.MutedText
            };
            chartStack.Children.Add(spark);
            chartCard.Child = chartStack;
            root.Children.Add(chartCard);

            // Quick Actions section
            if (_device.Id == BatteryScanner.LaptopId)
            {
                root.Children.Add(new TextBlock
                {
                    Text = "Quick Power Plan",
                    FontSize = 11.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(_palette.SecondaryText),
                    Margin = new Thickness(2, 0, 0, 6)
                });

                UniformGridWrap(root);

                _powerStatusText = new TextBlock
                {
                    Text = "Select a plan to switch immediately",
                    FontSize = 10.5,
                    Foreground = new SolidColorBrush(_palette.MutedText),
                    Margin = new Thickness(2, 5, 0, 0)
                };
                root.Children.Add(_powerStatusText);
            }
            else
            {
                Button btBtn = new Button
                {
                    Content = "Open Windows Bluetooth Settings",
                    Padding = new Thickness(12, 8, 12, 8),
                    Background = new SolidColorBrush(_palette.TileBg),
                    Foreground = new SolidColorBrush(_palette.PrimaryText),
                    BorderBrush = new SolidColorBrush(_palette.TileBorder),
                    BorderThickness = new Thickness(1),
                    Cursor = Cursors.Hand,
                    FontSize = 12
                };
                btBtn.Click += delegate
                {
                    try { Process.Start("ms-settings:bluetooth"); } catch { }
                };
                root.Children.Add(btBtn);
            }

            // Close button
            Button closeBtn = new Button
            {
                Content = "Close",
                Padding = new Thickness(18, 6, 18, 6),
                Margin = new Thickness(0, 14, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Right,
                Background = new SolidColorBrush(_palette.Accent),
                Foreground = new SolidColorBrush(Color.FromRgb(10, 20, 18)),
                FontWeight = FontWeights.SemiBold,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            closeBtn.Click += delegate { Close(); };
            root.Children.Add(closeBtn);

            Content = root;
        }

        private void UniformGridWrap(StackPanel parent)
        {
            Grid row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Button b1 = CreatePowerButton("Saver", GuidPowerSaver);
            Button b2 = CreatePowerButton("Balanced", GuidBalanced);
            Button b3 = CreatePowerButton("High Perf", GuidHighPerf);

            b1.Margin = new Thickness(0, 0, 4, 0);
            b2.Margin = new Thickness(2, 0, 2, 0);
            b3.Margin = new Thickness(4, 0, 0, 0);

            Grid.SetColumn(b1, 0);
            Grid.SetColumn(b2, 1);
            Grid.SetColumn(b3, 2);

            row.Children.Add(b1);
            row.Children.Add(b2);
            row.Children.Add(b3);
            parent.Children.Add(row);
        }

        private Button CreatePowerButton(string label, string schemeGuid)
        {
            Button btn = new Button
            {
                Content = label,
                Padding = new Thickness(8, 7, 8, 7),
                Background = new SolidColorBrush(_palette.TileBg),
                Foreground = new SolidColorBrush(_palette.PrimaryText),
                BorderBrush = new SolidColorBrush(_palette.TileBorder),
                BorderThickness = new Thickness(1),
                FontSize = 11.5,
                Cursor = Cursors.Hand
            };
            btn.Click += delegate
            {
                bool ok = SetPowerPlan(schemeGuid);
                if (_powerStatusText != null)
                {
                    _powerStatusText.Text = ok
                        ? "Switched to " + label + " mode"
                        : "Plan not available on this laptop";
                    _powerStatusText.Foreground = new SolidColorBrush(ok ? _palette.Accent : Color.FromRgb(248, 113, 113));
                }
            };
            return btn;
        }

        private static bool SetPowerPlan(string guid)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("powercfg.exe", "/setactive " + guid)
                {
                    CreateNoWindow = true,
                    UseShellExecute = false
                };
                using (Process p = Process.Start(psi))
                {
                    p.WaitForExit(3000);
                    return p.ExitCode == 0;
                }
            }
            catch
            {
                return false;
            }
        }
    }
}
