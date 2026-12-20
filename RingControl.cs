using System;
using System.Windows;
using System.Windows.Media;

namespace BatteryWidget
{
    public class BatteryRingControl : FrameworkElement
    {
        public static readonly DependencyProperty PercentageProperty =
            DependencyProperty.Register("Percentage", typeof(int?), typeof(BatteryRingControl),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty IsChargingProperty =
            DependencyProperty.Register("IsCharging", typeof(bool), typeof(BatteryRingControl),
                new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty IsConnectedProperty =
            DependencyProperty.Register("IsConnected", typeof(bool), typeof(BatteryRingControl),
                new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty KindProperty =
            DependencyProperty.Register("Kind", typeof(DeviceKind), typeof(BatteryRingControl),
                new FrameworkPropertyMetadata(DeviceKind.Other, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty StrokeThicknessProperty =
            DependencyProperty.Register("StrokeThickness", typeof(double), typeof(BatteryRingControl),
                new FrameworkPropertyMetadata(6.8, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty TrackColorProperty =
            DependencyProperty.Register("TrackColor", typeof(Color), typeof(BatteryRingControl),
                new FrameworkPropertyMetadata(Color.FromArgb(55, 255, 255, 255), FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty IconColorProperty =
            DependencyProperty.Register("IconColor", typeof(Color), typeof(BatteryRingControl),
                new FrameworkPropertyMetadata(Color.FromRgb(226, 232, 240), FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty InnerFillColorProperty =
            DependencyProperty.Register("InnerFillColor", typeof(Color), typeof(BatteryRingControl),
                new FrameworkPropertyMetadata(Color.FromArgb(0, 0, 0, 0), FrameworkPropertyMetadataOptions.AffectsRender));

        public int? Percentage
        {
            get { return (int?)GetValue(PercentageProperty); }
            set { SetValue(PercentageProperty, value); }
        }

        public bool IsCharging
        {
            get { return (bool)GetValue(IsChargingProperty); }
            set { SetValue(IsChargingProperty, value); }
        }

        public bool IsConnected
        {
            get { return (bool)GetValue(IsConnectedProperty); }
            set { SetValue(IsConnectedProperty, value); }
        }

        public DeviceKind Kind
        {
            get { return (DeviceKind)GetValue(KindProperty); }
            set { SetValue(KindProperty, value); }
        }

        public double StrokeThickness
        {
            get { return (double)GetValue(StrokeThicknessProperty); }
            set { SetValue(StrokeThicknessProperty, value); }
        }

        public Color TrackColor
        {
            get { return (Color)GetValue(TrackColorProperty); }
            set { SetValue(TrackColorProperty, value); }
        }

        public Color IconColor
        {
            get { return (Color)GetValue(IconColorProperty); }
            set { SetValue(IconColorProperty, value); }
        }

        public Color InnerFillColor
        {
            get { return (Color)GetValue(InnerFillColorProperty); }
            set { SetValue(InnerFillColorProperty, value); }
        }

        public static Color GetLevelColor(int? percent, bool isConnected)
        {
            if (!isConnected) return Color.FromRgb(100, 116, 139); // slate
            if (!percent.HasValue) return Color.FromRgb(96, 165, 250); // soft blue
            if (percent.Value <= 20) return Color.FromRgb(248, 113, 113); // coral red
            if (percent.Value <= 45) return Color.FromRgb(251, 186, 56); // warm amber
            return Color.FromRgb(61, 224, 122); // crisp emerald green
        }

        protected override void OnRender(DrawingContext dc)
        {
            double size = Math.Min(ActualWidth, ActualHeight);
            if (size <= 4) return;

            double thickness = StrokeThickness;
            double glowPad = Math.Max(2.0, thickness * 0.45);
            double radius = (size - thickness) / 2.0 - glowPad * 0.5;
            Point center = new Point(ActualWidth / 2.0, ActualHeight / 2.0);

            Color accentColor = GetLevelColor(Percentage, IsConnected);

            // Optional inner fill
            if (InnerFillColor.A > 0)
            {
                Brush innerFill = new SolidColorBrush(InnerFillColor);
                dc.DrawEllipse(innerFill, null, center, Math.Max(0, radius - thickness * 0.4), Math.Max(0, radius - thickness * 0.4));
            }

            // Soft tinted track ring matching the device's battery color (like the reference mockup)
            Color trackCol = IsConnected
                ? Color.FromArgb(62, accentColor.R, accentColor.G, accentColor.B)
                : TrackColor;
            Pen trackPen = new Pen(new SolidColorBrush(trackCol), thickness);
            dc.DrawEllipse(null, trackPen, center, radius, radius);

            // Leave a tiny top notch when charging so the emerald lightning bolt sits cleanly at 12 o'clock
            bool topBolt = IsCharging && IsConnected && size >= 44;

            if (Percentage.HasValue && Percentage.Value > 0 && IsConnected)
            {
                double pct = Math.Max(0, Math.Min(100, Percentage.Value));

                // Subtle outer halo glow (pure DrawingContext — zero GPU DropShadowEffect cost!)
                Pen glowPen = new Pen(new SolidColorBrush(Color.FromArgb(38, accentColor.R, accentColor.G, accentColor.B)), thickness + 5.0);
                glowPen.StartLineCap = PenLineCap.Round;
                glowPen.EndLineCap = PenLineCap.Round;

                Pen arcPen = new Pen(new SolidColorBrush(accentColor), thickness);
                arcPen.StartLineCap = PenLineCap.Round;
                arcPen.EndLineCap = PenLineCap.Round;

                if (pct >= 99.5 && !topBolt)
                {
                    dc.DrawEllipse(null, glowPen, center, radius, radius);
                    dc.DrawEllipse(null, arcPen, center, radius, radius);
                }
                else
                {
                    double startDeg = topBolt ? -72.0 : -90.0;
                    double maxSweep = topBolt ? 324.0 : 360.0;
                    double angle = (pct / 100.0) * maxSweep;
                    if (angle > 0.5)
                    {
                        StreamGeometry geo = BuildArcGeometry(center, radius, startDeg, angle);
                        dc.DrawGeometry(null, glowPen, geo);
                        dc.DrawGeometry(null, arcPen, geo);
                    }
                }
            }

            // Center device vector icon (24x24 viewbox scaled cleanly)
            Geometry iconGeo = IconFactory.GetDeviceGeometry(Kind);
            double iconSize = size * 0.44;
            double scale = iconSize / 24.0;
            TransformGroup tg = new TransformGroup();
            tg.Children.Add(new ScaleTransform(scale, scale));
            tg.Children.Add(new TranslateTransform(center.X - iconSize / 2.0, center.Y - iconSize / 2.0));

            Brush iconBrush = new SolidColorBrush(IsConnected ? IconColor : Color.FromArgb(140, 148, 163, 184));
            Pen iconPen = new Pen(iconBrush, 1.55 / scale);
            iconPen.LineJoin = PenLineJoin.Round;
            iconPen.StartLineCap = PenLineCap.Round;
            iconPen.EndLineCap = PenLineCap.Round;

            dc.PushTransform(tg);
            dc.DrawGeometry(null, iconPen, iconGeo);
            dc.Pop();

            // Charging lightning bolt sitting cleanly at 12 o'clock notch (exact match to reference!)
            if (topBolt)
            {
                Point boltCenter = new Point(center.X, center.Y - radius);
                double bSize = Math.Max(14.0, size * 0.23);
                double bScale = bSize / 24.0;
                TransformGroup btg = new TransformGroup();
                btg.Children.Add(new ScaleTransform(bScale, bScale));
                btg.Children.Add(new TranslateTransform(boltCenter.X - bSize / 2.0, boltCenter.Y - bSize / 2.0));

                Geometry bolt = IconFactory.GetBoltGeometry();
                dc.PushTransform(btg);
                dc.DrawGeometry(new SolidColorBrush(accentColor), null, bolt);
                dc.Pop();
            }
            else if (IsCharging && IsConnected)
            {
                // Tiny bottom-right bolt for mini compact rings
                double badgeR = size * 0.17;
                Point badgeCenter = new Point(center.X + radius * 0.72, center.Y + radius * 0.72);
                dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(18, 24, 32)), null, badgeCenter, badgeR + 1.2, badgeR + 1.2);
                dc.DrawEllipse(new SolidColorBrush(accentColor), null, badgeCenter, badgeR, badgeR);
            }
        }

        private static StreamGeometry BuildArcGeometry(Point center, double radius, double startDeg, double sweepDeg)
        {
            double startRad = startDeg * Math.PI / 180.0;
            double endRad = (startDeg + sweepDeg) * Math.PI / 180.0;

            Point start = new Point(
                center.X + radius * Math.Cos(startRad),
                center.Y + radius * Math.Sin(startRad));
            Point end = new Point(
                center.X + radius * Math.Cos(endRad),
                center.Y + radius * Math.Sin(endRad));

            bool isLargeArc = sweepDeg > 180.0;

            StreamGeometry geo = new StreamGeometry();
            using (StreamGeometryContext ctx = geo.Open())
            {
                ctx.BeginFigure(start, false, false);
                ctx.ArcTo(end, new Size(radius, radius), 0, isLargeArc, SweepDirection.Clockwise, true, false);
            }
            geo.Freeze();
            return geo;
        }
    }
}
