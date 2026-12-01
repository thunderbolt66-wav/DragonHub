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
            MinWidth = 420;
            MinHeight = 300;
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
            if (w < 260 || h < 180) return;

            var accentBrush = Application.Current.TryFindResource("AccentRedBrush") as Brush ?? Brushes.DodgerBlue;
            var surfaceBrush = Application.Current.TryFindResource("BgElevatedBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(27, 31, 37));
            var baseBrush = Application.Current.TryFindResource("BgBaseBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(15, 17, 20));
            var borderBrush = Application.Current.TryFindResource("BorderStrongBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(53, 60, 71));
            var textBrush = Application.Current.TryFindResource("TextPrimaryBrush") as Brush ?? Brushes.White;
            var mutedBrush = Application.Current.TryFindResource("TextSecondaryBrush") as Brush ?? Brushes.Gray;
            var activeGreen = new SolidColorBrush(Color.FromRgb(63, 185, 80));
            var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

            // Subtle engineering grid
            var gridPen = new Pen(new SolidColorBrush(Color.FromArgb(22, 140, 150, 170)), 0.8);
            for (double gx = 0; gx < w; gx += 24) dc.DrawLine(gridPen, new Point(gx, 0), new Point(gx, h));
            for (double gy = 0; gy < h; gy += 24) dc.DrawLine(gridPen, new Point(0, gy), new Point(w, gy));

            double gw = Math.Min(w * 0.54, 340);
            double gh = gw * 0.68;
            if (gh > h - 44) { gh = h - 44; gw = gh / 0.68; }
            double left = (w - gw) / 2.0;
            double top = (h - gh) / 2.0 + 8;

            var btns = (XInputNative.GamepadButtons)_state.wButtons;
            bool isPs = _family == ControllerFamily.PlayStation;

            // Triggers (LT/RT or L2/R2)
            var ltRect = new Rect(left + gw * 0.16, top - 16, gw * 0.14, 15);
            var rtRect = new Rect(left + gw * 0.70, top - 16, gw * 0.14, 15);
            DrawTriggerCap(dc, ltRect, _state.bLeftTrigger, activeGreen, surfaceBrush, borderBrush);
            DrawTriggerCap(dc, rtRect, _state.bRightTrigger, activeGreen, surfaceBrush, borderBrush);

            // Bumpers (LB/RB or L1/R1)
            DrawBumper(dc, new Rect(left + gw * 0.12, top - 2, gw * 0.20, 14), btns.HasFlag(XInputNative.GamepadButtons.LeftShoulder), activeGreen, surfaceBrush, borderBrush);
            DrawBumper(dc, new Rect(left + gw * 0.68, top - 2, gw * 0.20, 14), btns.HasFlag(XInputNative.GamepadButtons.RightShoulder), activeGreen, surfaceBrush, borderBrush);

            // Ergonomic Gamepad Silhouette (Bezier path)
            var body = BuildControllerOutline(left, top, gw, gh);
            dc.DrawGeometry(surfaceBrush, new Pen(borderBrush, 1.8), body);

            // Center Guide / Home button
            dc.DrawEllipse(baseBrush, new Pen(borderBrush, 1.3), new Point(left + gw * 0.50, top + gh * 0.22), 11, 11);

            // Back/Share & Start/Options
            DrawCircleBtn(dc, left + gw * 0.40, top + gh * 0.28, 7.5, isPs ? "SH" : "VW", btns.HasFlag(XInputNative.GamepadButtons.Back), activeGreen, baseBrush, borderBrush, textBrush, dpi, 7.5);
            DrawCircleBtn(dc, left + gw * 0.60, top + gh * 0.28, 7.5, isPs ? "OP" : "MN", btns.HasFlag(XInputNative.GamepadButtons.Start), activeGreen, baseBrush, borderBrush, textBrush, dpi, 7.5);

            // Stick & D-Pad positions adapt between Xbox (asymmetrical) and PlayStation (symmetrical)
            Point lStickPos = isPs ? new Point(left + gw * 0.36, top + gh * 0.52) : new Point(left + gw * 0.24, top + gh * 0.32);
            Point rStickPos = new Point(left + gw * 0.63, top + gh * 0.52);
            Point dpadPos = isPs ? new Point(left + gw * 0.23, top + gh * 0.32) : new Point(left + gw * 0.36, top + gh * 0.52);

            DrawStick(dc, lStickPos.X, lStickPos.Y, gw * 0.075, _state.sThumbLX, _state.sThumbLY, btns.HasFlag(XInputNative.GamepadButtons.LeftThumb), activeGreen, baseBrush, borderBrush);
            DrawStick(dc, rStickPos.X, rStickPos.Y, gw * 0.075, _state.sThumbRX, _state.sThumbRY, btns.HasFlag(XInputNative.GamepadButtons.RightThumb), activeGreen, baseBrush, borderBrush);

            // D-Pad Cross
            double ds = Math.Max(11, gw * 0.038);
            DrawDpadArm(dc, dpadPos.X - ds / 2, dpadPos.Y - ds * 1.45, ds, ds, btns.HasFlag(XInputNative.GamepadButtons.DPadUp), activeGreen, baseBrush, borderBrush);
            DrawDpadArm(dc, dpadPos.X - ds / 2, dpadPos.Y + ds * 0.45, ds, ds, btns.HasFlag(XInputNative.GamepadButtons.DPadDown), activeGreen, baseBrush, borderBrush);
            DrawDpadArm(dc, dpadPos.X - ds * 1.45, dpadPos.Y - ds / 2, ds, ds, btns.HasFlag(XInputNative.GamepadButtons.DPadLeft), activeGreen, baseBrush, borderBrush);
            DrawDpadArm(dc, dpadPos.X + ds * 0.45, dpadPos.Y - ds / 2, ds, ds, btns.HasFlag(XInputNative.GamepadButtons.DPadRight), activeGreen, baseBrush, borderBrush);

            // Face Buttons (ABXY or PlayStation Symbols)
            double fx = left + gw * 0.77;
            double fy = top + gh * 0.32;
            double fr = Math.Max(9.5, gw * 0.032);
            double fOff = fr * 2.05;
            DrawCircleBtn(dc, fx, fy - fOff, fr, isPs ? "△" : "Y", btns.HasFlag(XInputNative.GamepadButtons.Y), activeGreen, baseBrush, borderBrush, textBrush, dpi, 10);
            DrawCircleBtn(dc, fx, fy + fOff, fr, isPs ? "✕" : "A", btns.HasFlag(XInputNative.GamepadButtons.A), activeGreen, baseBrush, borderBrush, textBrush, dpi, 10);
            DrawCircleBtn(dc, fx - fOff, fy, fr, isPs ? "□" : "X", btns.HasFlag(XInputNative.GamepadButtons.X), activeGreen, baseBrush, borderBrush, textBrush, dpi, 10);
            DrawCircleBtn(dc, fx + fOff, fy, fr, isPs ? "○" : "B", btns.HasFlag(XInputNative.GamepadButtons.B), activeGreen, baseBrush, borderBrush, textBrush, dpi, 10);

            // Dashed callout lines + live telemetry
            var dashPen = new Pen(new SolidColorBrush(Color.FromArgb(140, 140, 155, 175)), 1.0) { DashStyle = DashStyles.Dash };
            int ltPct = (int)Math.Round(_state.bLeftTrigger / 255.0 * 100);
            int rtPct = (int)Math.Round(_state.bRightTrigger / 255.0 * 100);
            double lx = _state.sThumbLX / 32767.0;
            double ly = _state.sThumbLY / 32767.0;
            double rx = _state.sThumbRX / 32767.0;
            double ry = _state.sThumbRY / 32767.0;

            DrawCallout(dc, new Point(ltRect.Left, ltRect.Top + 6), new Point(16, top - 12), $"{(isPs ? "L2" : "LT")} · Left trigger\n{ltPct}%", TextAlignment.Left, dashPen, textBrush, mutedBrush, dpi);
            DrawCallout(dc, new Point(rtRect.Right, rtRect.Top + 6), new Point(w - 16, top - 12), $"{(isPs ? "R2" : "RT")} · Right trigger\n{rtPct}%", TextAlignment.Right, dashPen, textBrush, mutedBrush, dpi);
            DrawCallout(dc, new Point(lStickPos.X - gw * 0.08, lStickPos.Y), new Point(16, top + gh * 0.40), $"Left stick\n{lx:0.00}, {ly:0.00}", TextAlignment.Left, dashPen, textBrush, mutedBrush, dpi);
            DrawCallout(dc, new Point(rStickPos.X + gw * 0.08, rStickPos.Y), new Point(w - 16, top + gh * 0.72), $"Right stick\n{rx:0.00}, {ry:0.00}", TextAlignment.Right, dashPen, textBrush, mutedBrush, dpi);

            if (!_connected)
            {
                var ft = new FormattedText("No Controller Connected — Preview Mode", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 11, mutedBrush, dpi)
                { TextAlignment = TextAlignment.Center };
                dc.DrawText(ft, new Point(w / 2.0, h - 20));
            }
        }

        private static StreamGeometry BuildControllerOutline(double l, double t, double w, double h)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(l + w * 0.22, t + h * 0.04), true, true);
                c.LineTo(new Point(l + w * 0.78, t + h * 0.04), true, true);
                c.BezierTo(new Point(l + w * 0.90, t + h * 0.06), new Point(l + w * 0.96, t + h * 0.28), new Point(l + w * 0.99, t + h * 0.74), true, true);
                c.BezierTo(new Point(l + w * 1.00, t + h * 0.96), new Point(l + w * 0.84, t + h * 1.02), new Point(l + w * 0.76, t + h * 0.86), true, true);
                c.BezierTo(new Point(l + w * 0.70, t + h * 0.70), new Point(l + w * 0.62, t + h * 0.68), new Point(l + w * 0.50, t + h * 0.68), true, true);
                c.BezierTo(new Point(l + w * 0.38, t + h * 0.68), new Point(l + w * 0.30, t + h * 0.70), new Point(l + w * 0.24, t + h * 0.86), true, true);
                c.BezierTo(new Point(l + w * 0.16, t + h * 1.02), new Point(l + w * 0.00, t + h * 0.96), new Point(l + w * 0.01, t + h * 0.74), true, true);
                c.BezierTo(new Point(l + w * 0.04, t + h * 0.28), new Point(l + w * 0.10, t + h * 0.06), new Point(l + w * 0.22, t + h * 0.04), true, true);
            }
            g.Freeze();
            return g;
        }

        private static void DrawTriggerCap(DrawingContext dc, Rect r, byte val, Brush active, Brush bg, Brush border)
        {
            bool pressed = val > 8;
            dc.DrawRoundedRectangle(pressed ? active : bg, new Pen(pressed ? Brushes.White : border, 1.2), r, 4, 4);
        }

        private static void DrawBumper(DrawingContext dc, Rect r, bool pressed, Brush active, Brush bg, Brush border)
        {
            dc.DrawRoundedRectangle(pressed ? active : bg, new Pen(pressed ? Brushes.White : border, 1.2), r, 5, 5);
        }

        private static void DrawDpadArm(DrawingContext dc, double x, double y, double w, double h, bool pressed, Brush active, Brush bg, Brush border)
        {
            dc.DrawRoundedRectangle(pressed ? active : bg, new Pen(pressed ? Brushes.White : border, 1.1), new Rect(x, y, w, h), 2, 2);
        }

        private static void DrawCircleBtn(DrawingContext dc, double cx, double cy, double r, string label, bool active, Brush activeBrush, Brush bg, Brush border, Brush text, double dpi, double fontSize)
        {
            dc.DrawEllipse(active ? activeBrush : bg, new Pen(active ? Brushes.White : border, 1.3), new Point(cx, cy), r, r);
            var ft = new FormattedText(label, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), fontSize, active ? Brushes.White : text, dpi) { TextAlignment = TextAlignment.Center };
            dc.DrawText(ft, new Point(cx, cy - ft.Height / 2.0));
        }

        private static void DrawStick(DrawingContext dc, double cx, double cy, double r, short lx, short ly, bool pressed, Brush activeBrush, Brush bg, Brush border)
        {
            dc.DrawEllipse(bg, new Pen(pressed ? activeBrush : border, 1.6), new Point(cx, cy), r, r);
            double nx = Math.Clamp(lx / 32767.0, -1.0, 1.0);
            double ny = Math.Clamp(ly / 32767.0, -1.0, 1.0);
            double dx = cx + nx * (r * 0.55);
            double dy = cy - ny * (r * 0.55);
            dc.DrawEllipse(pressed ? activeBrush : new SolidColorBrush(Color.FromRgb(45, 52, 64)), new Pen(border, 1.2), new Point(dx, dy), r * 0.58, r * 0.58);
        }

        private static void DrawCallout(DrawingContext dc, Point from, Point to, string text, TextAlignment align, Pen dashPen, Brush textBrush, Brush mutedBrush, double dpi)
        {
            dc.DrawLine(dashPen, from, to);
            dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(63, 185, 80)), null, from, 2.5, 2.5);
            var ft = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 10.5, textBrush, dpi)
            { TextAlignment = align };
            dc.DrawText(ft, new Point(to.X, to.Y - ft.Height * 0.5));
        }
    }
}
