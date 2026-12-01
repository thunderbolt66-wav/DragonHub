using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using DragonHub.Hardware.Native;

namespace DragonHub.App.Controls
{
    public sealed class ControllerCanvasControl : FrameworkElement
    {
        private XInputNative.XINPUT_GAMEPAD _state;
        private bool _connected;
        private ControllerFamily _family = ControllerFamily.Xbox;

        public ControllerCanvasControl()
        {
            MinWidth = 340;
            MinHeight = 230;
        }

        public void UpdateState(bool connected, XInputNative.XINPUT_GAMEPAD state, ControllerFamily family = ControllerFamily.Xbox)
        {
            _connected = connected;
            _state = state;
            _family = family == ControllerFamily.None ? ControllerFamily.Xbox : family;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            double w = ActualWidth;
            double h = ActualHeight;
            if (w < 200 || h < 150) return;

            double cw = Math.Min(w - 20, 400);
            double ch = cw * 0.58;
            if (ch > h - 20)
            {
                ch = h - 20;
                cw = ch / 0.58;
            }
            double left = (w - cw) / 2.0;
            double top = (h - ch) / 2.0;

            var accentBrush = Application.Current.TryFindResource("AccentRedBrush") as Brush ?? Brushes.DodgerBlue;
            var surfaceBrush = Application.Current.TryFindResource("BgElevatedBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(27, 31, 37));
            var borderBrush = Application.Current.TryFindResource("BorderStrongBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(53, 60, 71));
            var textBrush = Application.Current.TryFindResource("TextPrimaryBrush") as Brush ?? Brushes.White;
            var mutedBrush = Application.Current.TryFindResource("TextSecondaryBrush") as Brush ?? Brushes.Gray;
            var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

            // Main gamepad shell
            dc.DrawRoundedRectangle(surfaceBrush, new Pen(borderBrush, 1.5), new Rect(left, top + ch * 0.14, cw, ch * 0.72), 34, 34);

            var btns = (XInputNative.GamepadButtons)_state.wButtons;
            bool isPs = _family == ControllerFamily.PlayStation;

            // LT/L2 & RT/R2 bars
            DrawTrigger(dc, left + cw * 0.10, top, cw * 0.18, 16, isPs ? "L2" : "LT", _state.bLeftTrigger, accentBrush, borderBrush, textBrush, dpi);
            DrawTrigger(dc, left + cw * 0.72, top, cw * 0.18, 16, isPs ? "R2" : "RT", _state.bRightTrigger, accentBrush, borderBrush, textBrush, dpi);

            // LB/L1 & RB/R1
            DrawPill(dc, left + cw * 0.10, top + 20, cw * 0.18, 16, isPs ? "L1" : "LB", btns.HasFlag(XInputNative.GamepadButtons.LeftShoulder), accentBrush, borderBrush, textBrush, dpi);
            DrawPill(dc, left + cw * 0.72, top + 20, cw * 0.18, 16, isPs ? "R1" : "RB", btns.HasFlag(XInputNative.GamepadButtons.RightShoulder), accentBrush, borderBrush, textBrush, dpi);

            // Left Stick
            DrawStick(dc, left + cw * 0.22, top + ch * 0.42, cw * 0.085, _state.sThumbLX, _state.sThumbLY, btns.HasFlag(XInputNative.GamepadButtons.LeftThumb), isPs ? "L3" : "L", accentBrush, borderBrush, textBrush, dpi);

            // Right Stick
            DrawStick(dc, left + cw * 0.64, top + ch * 0.62, cw * 0.085, _state.sThumbRX, _state.sThumbRY, btns.HasFlag(XInputNative.GamepadButtons.RightThumb), isPs ? "R3" : "R", accentBrush, borderBrush, textBrush, dpi);

            // D-Pad
            double dcx = left + cw * 0.36;
            double dcy = top + ch * 0.62;
            double ds = 13;
            DrawPill(dc, dcx - ds / 2, dcy - ds * 1.5, ds, ds, "U", btns.HasFlag(XInputNative.GamepadButtons.DPadUp), accentBrush, borderBrush, textBrush, dpi);
            DrawPill(dc, dcx - ds / 2, dcy + ds * 0.5, ds, ds, "D", btns.HasFlag(XInputNative.GamepadButtons.DPadDown), accentBrush, borderBrush, textBrush, dpi);
            DrawPill(dc, dcx - ds * 1.5, dcy - ds / 2, ds, ds, "L", btns.HasFlag(XInputNative.GamepadButtons.DPadLeft), accentBrush, borderBrush, textBrush, dpi);
            DrawPill(dc, dcx + ds * 0.5, dcy - ds / 2, ds, ds, "R", btns.HasFlag(XInputNative.GamepadButtons.DPadRight), accentBrush, borderBrush, textBrush, dpi);

            // Back/Share & Start/Options
            DrawPill(dc, left + cw * 0.41, top + ch * 0.38, 22, 13, isPs ? "SH" : "BK", btns.HasFlag(XInputNative.GamepadButtons.Back), accentBrush, borderBrush, textBrush, dpi);
            DrawPill(dc, left + cw * 0.53, top + ch * 0.38, 22, 13, isPs ? "OP" : "ST", btns.HasFlag(XInputNative.GamepadButtons.Start), accentBrush, borderBrush, textBrush, dpi);

            // ABXY vs PlayStation Symbols
            double acx = left + cw * 0.78;
            double acy = top + ch * 0.42;
            DrawCircleBtn(dc, acx, acy - 18, 10, isPs ? "△" : "Y", btns.HasFlag(XInputNative.GamepadButtons.Y), accentBrush, borderBrush, textBrush, dpi);
            DrawCircleBtn(dc, acx, acy + 18, 10, isPs ? "✕" : "A", btns.HasFlag(XInputNative.GamepadButtons.A), accentBrush, borderBrush, textBrush, dpi);
            DrawCircleBtn(dc, acx - 18, acy, 10, isPs ? "□" : "X", btns.HasFlag(XInputNative.GamepadButtons.X), accentBrush, borderBrush, textBrush, dpi);
            DrawCircleBtn(dc, acx + 18, acy, 10, isPs ? "○" : "B", btns.HasFlag(XInputNative.GamepadButtons.B), accentBrush, borderBrush, textBrush, dpi);

            if (!_connected)
            {
                var ft = new FormattedText("No Controller Detected (Auto-detects Xbox & PlayStation)", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 11, mutedBrush, dpi)
                { TextAlignment = TextAlignment.Center };
                dc.DrawText(ft, new Point(left + cw / 2.0, top + ch * 0.90));
            }
            else
            {
                var badge = new FormattedText(isPs ? "PLAYSTATION LAYOUT" : "XBOX LAYOUT", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 10, mutedBrush, dpi)
                { TextAlignment = TextAlignment.Center };
                dc.DrawText(badge, new Point(left + cw / 2.0, top + ch * 0.90));
            }
        }

        private static void DrawTrigger(DrawingContext dc, double x, double y, double w, double h, string label, byte val, Brush accent, Brush border, Brush text, double dpi)
        {
            dc.DrawRoundedRectangle(Brushes.Transparent, new Pen(border, 1.0), new Rect(x, y, w, h), 3, 3);
            double fillW = w * (val / 255.0);
            if (fillW > 1) dc.DrawRoundedRectangle(accent, null, new Rect(x, y, fillW, h), 3, 3);
            var ft = new FormattedText($"{label} {val}", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 9.5, text, dpi) { TextAlignment = TextAlignment.Center };
            dc.DrawText(ft, new Point(x + w / 2.0, y + 1));
        }

        private static void DrawPill(DrawingContext dc, double x, double y, double w, double h, string label, bool active, Brush accent, Brush border, Brush text, double dpi)
        {
            dc.DrawRoundedRectangle(active ? accent : Brushes.Transparent, new Pen(active ? Brushes.White : border, 1.2), new Rect(x, y, w, h), 3, 3);
            var ft = new FormattedText(label, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 8.5, active ? Brushes.White : text, dpi) { TextAlignment = TextAlignment.Center };
            dc.DrawText(ft, new Point(x + w / 2.0, y + (h - ft.Height) / 2.0));
        }

        private static void DrawCircleBtn(DrawingContext dc, double cx, double cy, double r, string label, bool active, Brush accent, Brush border, Brush text, double dpi)
        {
            dc.DrawEllipse(active ? accent : Brushes.Transparent, new Pen(active ? Brushes.White : border, 1.4), new Point(cx, cy), r, r);
            var ft = new FormattedText(label, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 9.5, active ? Brushes.White : text, dpi) { TextAlignment = TextAlignment.Center };
            dc.DrawText(ft, new Point(cx, cy - ft.Height / 2.0));
        }

        private static void DrawStick(DrawingContext dc, double cx, double cy, double r, short lx, short ly, bool pressed, string label, Brush accent, Brush border, Brush text, double dpi)
        {
            dc.DrawEllipse(pressed ? accent : Brushes.Transparent, new Pen(pressed ? Brushes.White : border, 1.4), new Point(cx, cy), r, r);
            double nx = lx / 32768.0;
            double ny = -ly / 32768.0;
            double dx = cx + nx * (r * 0.55);
            double dy = cy + ny * (r * 0.55);
            dc.DrawEllipse(accent, null, new Point(dx, dy), 5, 5);
            var ft = new FormattedText(label, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 8.5, text, dpi) { TextAlignment = TextAlignment.Center };
            dc.DrawText(ft, new Point(cx, cy + r + 2));
        }
    }
}
