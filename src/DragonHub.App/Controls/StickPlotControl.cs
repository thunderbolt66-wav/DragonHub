using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace DragonHub.App.Controls
{
    public sealed class StickPlotControl : FrameworkElement
    {
        private const int Sectors = 36;
        private readonly double[] _maxRadius = new double[Sectors];
        private double _nx;
        private double _ny;

        public StickPlotControl()
        {
            MinWidth = 120;
            MinHeight = 120;
            Width = 136;
            Height = 136;
        }

        public void Reset()
        {
            Array.Clear(_maxRadius, 0, _maxRadius.Length);
            InvalidateVisual();
        }

        public void UpdateStick(short rawX, short rawY)
        {
            _nx = Math.Clamp(rawX / 32767.0, -1.0, 1.0);
            _ny = Math.Clamp(rawY / 32767.0, -1.0, 1.0);
            double r = Math.Sqrt(_nx * _nx + _ny * _ny);
            if (r > 0.12)
            {
                double ang = Math.Atan2(-_ny, _nx);
                if (ang < 0) ang += Math.PI * 2.0;
                int idx = (int)(ang / (Math.PI * 2.0) * Sectors) % Sectors;
                double clampedR = Math.Min(1.25, r);
                if (clampedR > _maxRadius[idx])
                    _maxRadius[idx] = clampedR;
            }
            InvalidateVisual();
        }

        public double GetCircularityErrorPercent()
        {
            int count = 0;
            double sumErr = 0;
            for (int i = 0; i < Sectors; i++)
            {
                if (_maxRadius[i] > 0.5)
                {
                    sumErr += Math.Abs(1.0 - _maxRadius[i]);
                    count++;
                }
            }
            return count < 8 ? 0.0 : (sumErr / count) * 100.0;
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            double size = Math.Min(ActualWidth, ActualHeight);
            if (size < 40) return;
            double cx = ActualWidth / 2.0;
            double cy = ActualHeight / 2.0;
            double r = size * 0.43;

            var borderBrush = Application.Current.TryFindResource("BorderStrongBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(60, 68, 82));
            var accentBrush = Application.Current.TryFindResource("AccentRedBrush") as Brush ?? Brushes.DodgerBlue;
            var accentColor = (accentBrush as SolidColorBrush)?.Color ?? Colors.DodgerBlue;

            // Crosshair & rings
            dc.DrawEllipse(Brushes.Transparent, new Pen(borderBrush, 1.0), new Point(cx, cy), r, r);
            dc.DrawEllipse(Brushes.Transparent, new Pen(new SolidColorBrush(Color.FromArgb(80, 130, 140, 155)), 0.8), new Point(cx, cy), r * 0.5, r * 0.5);
            dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(70, 130, 140, 155)), 0.8), new Point(cx - r, cy), new Point(cx + r, cy));
            dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(70, 130, 140, 155)), 0.8), new Point(cx, cy - r), new Point(cx, cy + r));

            // Swept circularity polygon
            bool anySector = false;
            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                for (int i = 0; i < Sectors; i++)
                {
                    double sr = Math.Max(0.05, _maxRadius[i]);
                    if (_maxRadius[i] > 0.12) anySector = true;
                    double ang = (i + 0.5) * (Math.PI * 2.0 / Sectors);
                    var pt = new Point(cx + Math.Cos(ang) * r * sr, cy + Math.Sin(ang) * r * sr);
                    if (i == 0) ctx.BeginFigure(pt, true, true);
                    else ctx.LineTo(pt, true, false);
                }
            }
            geo.Freeze();
            if (anySector)
            {
                dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(55, accentColor.R, accentColor.G, accentColor.B)),
                    new Pen(accentBrush, 1.2), geo);
            }

            // Live stick position dot
            double px = cx + _nx * r;
            double py = cy - _ny * r;
            dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(140, 63, 185, 80)), 1.2), new Point(cx, cy), new Point(px, py));
            dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(63, 185, 80)), new Pen(Brushes.White, 1.2), new Point(px, py), 4.5, 4.5);
        }
    }
}
