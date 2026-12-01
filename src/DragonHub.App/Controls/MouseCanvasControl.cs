using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DragonHub.Core.Models;
using RedDragon.Core.Models;

namespace DragonHub.App.Controls
{
    public sealed class MouseCanvasControl : FrameworkElement
    {
        private readonly Dictionary<int, Rect> _hitRects = new();
        private readonly HashSet<int> _livePressedButtons = new();
        private readonly BitmapImage? _mouseImage;
        private int _hoveredButton;

        public int SelectedButtonIndex { get; private set; } = 1;
        public EvoFoxConfiguration Configuration { get; set; } = new();
        public RgbColor PreviewRgbColor { get; set; } = new(217, 56, 58);

        public event Action<int>? ButtonSelected;

        public MouseCanvasControl()
        {
            MinHeight = 360;
            MinWidth = 280;
            Cursor = Cursors.Hand;
            try
            {
                _mouseImage = new BitmapImage(new Uri("pack://application:,,,/Assets/evofox-blaze-mouse.png", UriKind.Absolute));
            }
            catch
            {
                _mouseImage = null;
            }
        }

        public void SelectButton(int buttonIndex)
        {
            SelectedButtonIndex = Math.Clamp(buttonIndex, 1, 8);
            InvalidateVisual();
            ButtonSelected?.Invoke(SelectedButtonIndex);
        }

        public void SetLivePressed(int buttonIndex, bool isDown)
        {
            if (isDown) _livePressedButtons.Add(buttonIndex);
            else _livePressedButtons.Remove(buttonIndex);
            InvalidateVisual();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int hit = HitTestButton(e.GetPosition(this));
            if (hit != _hoveredButton)
            {
                _hoveredButton = hit;
                InvalidateVisual();
            }
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoveredButton != 0)
            {
                _hoveredButton = 0;
                InvalidateVisual();
            }
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            int hit = HitTestButton(e.GetPosition(this));
            if (hit >= 1 && hit <= 8)
                SelectButton(hit);
        }

        private int HitTestButton(Point pt)
        {
            foreach (var kv in _hitRects)
            {
                if (kv.Value.Contains(pt))
                    return kv.Key;
            }
            return 0;
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            _hitRects.Clear();

            double w = ActualWidth;
            double h = ActualHeight;
            if (w < 120 || h < 160) return;

            double aspect = 218.0 / 388.0;
            double drawH = Math.Min(h - 16, 388);
            double drawW = drawH * aspect;
            if (drawW > w - 24)
            {
                drawW = w - 24;
                drawH = drawW / aspect;
            }

            double left = (w - drawW) / 2.0;
            double top = (h - drawH) / 2.0;
            var imgRect = new Rect(left, top, drawW, drawH);

            // Subtle under-glow matching active DPI / RGB color
            var glowColor = Color.FromArgb(45, PreviewRgbColor.R, PreviewRgbColor.G, PreviewRgbColor.B);
            dc.DrawEllipse(new SolidColorBrush(glowColor), null,
                new Point(left + drawW * 0.5, top + drawH * 0.62), drawW * 0.46, drawH * 0.36);

            if (_mouseImage != null)
            {
                dc.DrawImage(_mouseImage, imgRect);
            }

            var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

            // Exact normalized button coordinates on evofox-blaze-mouse.png (218 x 388)
            DrawHotspot(dc, 1, "1", left + drawW * 0.34, top + drawH * 0.28, dpi); // Left Click
            DrawHotspot(dc, 2, "2", left + drawW * 0.72, top + drawH * 0.28, dpi); // Right Click
            DrawHotspot(dc, 3, "3", left + drawW * 0.53, top + drawH * 0.33, dpi); // Middle Click
            DrawHotspot(dc, 8, "8", left + drawW * 0.16, top + drawH * 0.31, dpi); // Rapid Fire
            DrawHotspot(dc, 6, "6", left + drawW * 0.52, top + drawH * 0.47, dpi); // DPI +
            DrawHotspot(dc, 7, "7", left + drawW * 0.51, top + drawH * 0.56, dpi); // DPI -
            DrawHotspot(dc, 4, "4", left + drawW * 0.13, top + drawH * 0.47, dpi); // Forward
            DrawHotspot(dc, 5, "5", left + drawW * 0.14, top + drawH * 0.59, dpi); // Backward
        }

        private void DrawHotspot(DrawingContext dc, int btnIndex, string label, double cx, double cy, double dpi)
        {
            const double r = 12;
            var rect = new Rect(cx - r, cy - r, r * 2, r * 2);
            _hitRects[btnIndex] = rect;

            bool livePressed = _livePressedButtons.Contains(btnIndex);
            bool selected = SelectedButtonIndex == btnIndex;
            bool hovered = _hoveredButton == btnIndex;

            if (livePressed)
            {
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(95, 255, 255, 255)), null, new Point(cx, cy), r + 7, r + 7);
            }

            Color fill = livePressed
                ? Color.FromRgb(235, 64, 68)
                : (selected ? Color.FromRgb(217, 56, 58) : (hovered ? Color.FromRgb(42, 48, 60) : Color.FromArgb(225, 18, 22, 29)));

            Color border = livePressed
                ? Colors.White
                : (selected ? Colors.White : (hovered ? Color.FromRgb(217, 56, 58) : Color.FromRgb(0, 180, 255)));

            dc.DrawEllipse(new SolidColorBrush(fill), new Pen(new SolidColorBrush(border), livePressed || selected ? 2.0 : 1.5), new Point(cx, cy), r, r);

            var ft = new FormattedText(
                label,
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                11,
                Brushes.White,
                dpi);
            ft.TextAlignment = TextAlignment.Center;
            dc.DrawText(ft, new Point(cx, cy - ft.Height / 2.0));
        }
    }
}
