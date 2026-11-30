using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using RedDragon.Core.Models;

namespace RedDragon.App.Controls
{
    public partial class HsvColorPicker : UserControl
    {
        private double _h;
        private double _s = 0.74;
        private double _v = 0.85;
        private bool _draggingSv;
        private bool _draggingHue;
        private bool _suppressTextEvents;

        private static readonly string[] PaletteHexes =
        {
            "#D9383A", "#FF2A00", "#FF7B00", "#FFD000", "#3FB950", "#00E5B0", "#00B4FF", "#2563EB",
            "#7C3AED", "#EC4899", "#FFFFFF", "#FFE8D6", "#94A3B8", "#475569", "#7F1D1D", "#000000"
        };

        public RgbColor SelectedColor { get; private set; } = RgbColor.RedragonRed;
        public event Action<RgbColor>? ColorChanged;

        public HsvColorPicker()
        {
            InitializeComponent();
            BuildSwatches();
            SetColor(RgbColor.RedragonRed, raiseEvent: false);
        }

        private void BuildSwatches()
        {
            SwatchGrid.Children.Clear();
            foreach (var hex in PaletteHexes)
            {
                if (!RgbColor.TryParseHex(hex, out var col)) continue;
                var btn = new Button
                {
                    Height = 20,
                    Margin = new Thickness(2),
                    Background = new SolidColorBrush(Color.FromRgb(col.R, col.G, col.B)),
                    BorderBrush = (Brush)FindResource("BorderStrongBrush"),
                    BorderThickness = new Thickness(1),
                    Cursor = Cursors.Hand,
                    ToolTip = hex,
                    Tag = col
                };
                btn.Click += (s, _) =>
                {
                    if (s is Button b && b.Tag is RgbColor c)
                        SetColor(c, raiseEvent: true);
                };
                SwatchGrid.Children.Add(btn);
            }
        }

        public void SetColor(RgbColor color, bool raiseEvent = false)
        {
            SelectedColor = color;
            color.ToHsv(out double h, out double s, out double v);
            if (s > 0.01) _h = h;
            _s = s;
            _v = v;
            UpdateVisuals();
            if (raiseEvent) ColorChanged?.Invoke(SelectedColor);
        }

        private void UpdateVisuals()
        {
            var pureHue = RgbColor.FromHsv(_h, 1.0, 1.0);
            HueBaseRect.Fill = new SolidColorBrush(Color.FromRgb(pureHue.R, pureHue.G, pureHue.B));
            ColorPreviewSwatch.Background = new SolidColorBrush(Color.FromRgb(SelectedColor.R, SelectedColor.G, SelectedColor.B));

            _suppressTextEvents = true;
            HexBox.Text = SelectedColor.ToHex();
            RBox.Text = SelectedColor.R.ToString();
            GBox.Text = SelectedColor.G.ToString();
            BBox.Text = SelectedColor.B.ToString();
            _suppressTextEvents = false;

            PositionThumbs();
        }

        private void PositionThumbs()
        {
            if (SvArea.ActualWidth > 0 && SvArea.ActualHeight > 0)
            {
                double x = Math.Clamp(_s, 0, 1) * SvArea.ActualWidth;
                double y = (1.0 - Math.Clamp(_v, 0, 1)) * SvArea.ActualHeight;
                Canvas.SetLeft(SvThumb, x - SvThumb.Width * 0.5);
                Canvas.SetTop(SvThumb, y - SvThumb.Height * 0.5);
            }
            if (HueArea.ActualHeight > 0)
            {
                double hy = (Math.Clamp(_h, 0, 360) / 360.0) * HueArea.ActualHeight;
                Canvas.SetLeft(HueThumb, 0);
                Canvas.SetTop(HueThumb, Math.Clamp(hy - 2, 0, Math.Max(0, HueArea.ActualHeight - 4)));
            }
        }

        private void SvArea_SizeChanged(object sender, SizeChangedEventArgs e) => PositionThumbs();
        private void HueArea_SizeChanged(object sender, SizeChangedEventArgs e) => PositionThumbs();

        private void SvArea_MouseDown(object sender, MouseButtonEventArgs e)
        {
            _draggingSv = true;
            SvArea.CaptureMouse();
            UpdateSvFromPoint(e.GetPosition(SvArea));
        }

        private void SvArea_MouseMove(object sender, MouseEventArgs e)
        {
            if (_draggingSv) UpdateSvFromPoint(e.GetPosition(SvArea));
        }

        private void SvArea_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_draggingSv)
            {
                _draggingSv = false;
                SvArea.ReleaseMouseCapture();
            }
        }

        private void UpdateSvFromPoint(Point p)
        {
            if (SvArea.ActualWidth <= 0 || SvArea.ActualHeight <= 0) return;
            _s = Math.Clamp(p.X / SvArea.ActualWidth, 0.0, 1.0);
            _v = 1.0 - Math.Clamp(p.Y / SvArea.ActualHeight, 0.0, 1.0);
            SelectedColor = RgbColor.FromHsv(_h, _s, _v);
            UpdateVisuals();
            ColorChanged?.Invoke(SelectedColor);
        }

        private void HueArea_MouseDown(object sender, MouseButtonEventArgs e)
        {
            _draggingHue = true;
            HueArea.CaptureMouse();
            UpdateHueFromPoint(e.GetPosition(HueArea));
        }

        private void HueArea_MouseMove(object sender, MouseEventArgs e)
        {
            if (_draggingHue) UpdateHueFromPoint(e.GetPosition(HueArea));
        }

        private void HueArea_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_draggingHue)
            {
                _draggingHue = false;
                HueArea.ReleaseMouseCapture();
            }
        }

        private void UpdateHueFromPoint(Point p)
        {
            if (HueArea.ActualHeight <= 0) return;
            _h = Math.Clamp(p.Y / HueArea.ActualHeight, 0.0, 1.0) * 360.0;
            SelectedColor = RgbColor.FromHsv(_h, _s, _v);
            UpdateVisuals();
            ColorChanged?.Invoke(SelectedColor);
        }

        private void HexBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) HexBox_Commit(sender, e);
        }

        private void HexBox_Commit(object sender, RoutedEventArgs e)
        {
            if (_suppressTextEvents) return;
            if (RgbColor.TryParseHex(HexBox.Text, out var c))
                SetColor(c, raiseEvent: true);
            else
                UpdateVisuals();
        }

        private void RgbBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) RgbBox_Commit(sender, e);
        }

        private void RgbBox_Commit(object sender, RoutedEventArgs e)
        {
            if (_suppressTextEvents) return;
            if (int.TryParse(RBox.Text, out int r) &&
                int.TryParse(GBox.Text, out int g) &&
                int.TryParse(BBox.Text, out int b))
            {
                var c = new RgbColor(
                    (byte)Math.Clamp(r, 0, 255),
                    (byte)Math.Clamp(g, 0, 255),
                    (byte)Math.Clamp(b, 0, 255));
                SetColor(c, raiseEvent: true);
            }
            else
            {
                UpdateVisuals();
            }
        }
    }
}
