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
                new FrameworkPropertyMetadata(4.5, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty TrackColorProperty =
            DependencyProperty.Register("TrackColor", typeof(Color), typeof(BatteryRingControl),
                new FrameworkPropertyMetadata(Color.FromArgb(55, 255, 255, 255), FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty IconColorProperty =
            DependencyProperty.Register("IconColor", typeof(Color), typeof(BatteryRingControl),
                new FrameworkPropertyMetadata(Color.FromRgb(241, 245, 249), FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty InnerFillColorProperty =
            DependencyProperty.Register("InnerFillColor", typeof(Color), typeof(BatteryRingControl),
                new FrameworkPropertyMetadata(Color.FromArgb(80, 15, 23, 42), FrameworkPropertyMetadataOptions.AffectsRender));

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

        public static Color GetLevelColor(int? percent, bool isConnected)
        {
            if (!isConnected) return Color.FromRgb(100, 116, 139); // slate
            if (!percent.HasValue) return Color.FromRgb(96, 165, 250); // soft blue (connected, no %)
            if (percent.Value <= 20) return Color.FromRgb(248, 113, 113); // coral red
            if (percent.Value <= 45) return Color.FromRgb(251, 191, 36); // amber
            return Color.FromRgb(52, 211, 153); // emerald green
        }

        protected override void OnRender(DrawingContext dc)
        {
            double size = Math.Min(ActualWidth, ActualHeight);
            if (size <= 4) return;

            double thickness = StrokeThickness;
            double radius = (size - thickness) / 2.0;
            Point center = new Point(ActualWidth / 2.0, ActualHeight / 2.0);

            // Subtle inner circle fill
            Brush innerFill = new SolidColorBrush(InnerFillColor);
            dc.DrawEllipse(innerFill, null, center, Math.Max(0, radius - thickness * 0.4), Math.Max(0, radius - thickness * 0.4));

            // Background track ring
            Pen trackPen = new Pen(new SolidColorBrush(TrackColor), thickness);
            dc.DrawEllipse(null, trackPen, center, radius, radius);

            // Progress arc
            Color accentColor = GetLevelColor(Percentage, IsConnected);
            if (Percentage.HasValue && Percentage.Value > 0 && IsConnected)
            {
                double pct = Math.Max(0, Math.Min(100, Percentage.Value));
                Pen arcPen = new Pen(new SolidColorBrush(accentColor), thickness);
                arcPen.StartLineCap = PenLineCap.Round;
                arcPen.EndLineCap = PenLineCap.Round;

                if (pct >= 99.5)
                {
                    dc.DrawEllipse(null, arcPen, center, radius, radius);
                }
                else
                {
                    double angle = (pct / 100.0) * 360.0;
                    StreamGeometry geo = BuildArcGeometry(center, radius, -90.0, angle);
                    dc.DrawGeometry(null, arcPen, geo);
                }
            }

            // Center device vector icon (24x24 viewbox scaled down)
            Geometry iconGeo = IconFactory.GetDeviceGeometry(Kind);
            double iconSize = size * 0.42;
            double scale = iconSize / 24.0;
            TransformGroup tg = new TransformGroup();
            tg.Children.Add(new ScaleTransform(scale, scale));
            tg.Children.Add(new TranslateTransform(center.X - iconSize / 2.0, center.Y - iconSize / 2.0));

            Brush iconBrush = new SolidColorBrush(IsConnected ? IconColor : Color.FromArgb(140, 148, 163, 184));
            Pen iconPen = new Pen(iconBrush, 1.8 / scale);
            iconPen.LineJoin = PenLineJoin.Round;
            iconPen.StartLineCap = PenLineCap.Round;
            iconPen.EndLineCap = PenLineCap.Round;

            dc.PushTransform(tg);
            dc.DrawGeometry(null, iconPen, iconGeo);
            dc.Pop();

            // Charging lightning badge (bottom-right)
            if (IsCharging && IsConnected)
            {
                double badgeR = size * 0.16;
                Point badgeCenter = new Point(center.X + radius * 0.72, center.Y + radius * 0.72);
                dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(15, 23, 42)), null, badgeCenter, badgeR + 1.5, badgeR + 1.5);
                dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(52, 211, 153)), null, badgeCenter, badgeR, badgeR);

                Geometry bolt = IconFactory.GetBoltGeometry();
                double bSize = badgeR * 1.45;
                double bScale = bSize / 24.0;
                TransformGroup btg = new TransformGroup();
                btg.Children.Add(new ScaleTransform(bScale, bScale));
                btg.Children.Add(new TranslateTransform(badgeCenter.X - bSize / 2.0, badgeCenter.Y - bSize / 2.0));

                dc.PushTransform(btg);
                dc.DrawGeometry(new SolidColorBrush(Color.FromRgb(10, 20, 18)), null, bolt);
                dc.Pop();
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
