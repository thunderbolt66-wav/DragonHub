using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using RedDragon.Core.Models;

namespace RedDragon.App.Controls
{
    public enum StudioInteractionTool
    {
        Select,
        PaintBrush,
        Eraser
    }

    public sealed class KeyboardCanvasControl : FrameworkElement
    {
        private readonly Dictionary<string, RgbColor> _displayColors = new();
        private readonly HashSet<string> _selectedKeyIds = new();
        private readonly Dictionary<string, Rect> _keyRects = new();
        private readonly Dictionary<string, DateTime> _liveFlashUntil = new();

        private string? _hoveredKeyId;
        private bool _isDragging;
        private bool _isMarqueeSelecting;
        private Point _dragStart;
        private Rect _marqueeRect;
        private bool _paintStrokeStarted;

        private static readonly Typeface PrimaryTypeface = new(new FontFamily("Segoe UI Variable Text, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        private static readonly Typeface SecondaryTypeface = new(new FontFamily("Segoe UI Variable Text, Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

        public StudioInteractionTool ActiveTool { get; set; } = StudioInteractionTool.Select;
        public bool ShowFnLegends { get; set; } = true;
        public bool AllowPerKeyEditing { get; set; } = true;
        public RgbColor ActivePaintColor { get; set; } = RgbColor.RedragonRed;

        public IReadOnlyCollection<string> SelectedKeyIds => _selectedKeyIds;

        public event Action<IReadOnlyCollection<string>>? SelectionChanged;
        public event Action<string, RgbColor>? KeyPainted;
        public event Action? PaintStrokeCompleted;
        public event Action<string>? KeyClickedInPreview;

        public KeyboardCanvasControl()
        {
            Focusable = true;
            SnapsToDevicePixels = true;
            ClipToBounds = true;
            foreach (var k in K630Layout.Keys)
                _displayColors[k.Id] = RgbColor.RedragonRed;
        }

        public bool HasActiveLiveFlashes => _liveFlashUntil.Count > 0;

        public void TriggerLiveKeyPress(int virtualKey)
        {
            var match = System.Linq.Enumerable.FirstOrDefault(K630Layout.Keys, k => k.VirtualKeyCode == virtualKey);
            if (match == null) return;
            _liveFlashUntil[match.Id] = DateTime.UtcNow.AddMilliseconds(220);
            InvalidateVisual();
        }

        public void SetDisplayColors(IReadOnlyDictionary<string, RgbColor> colors)
        {
            foreach (var k in K630Layout.Keys)
            {
                if (colors.TryGetValue(k.Id, out var c))
                    _displayColors[k.Id] = c;
            }
            InvalidateVisual();
        }

        public void SelectAll()
        {
            _selectedKeyIds.Clear();
            foreach (var k in K630Layout.Keys) _selectedKeyIds.Add(k.Id);
            InvalidateVisual();
            SelectionChanged?.Invoke(_selectedKeyIds);
        }

        public void ClearSelection()
        {
            if (_selectedKeyIds.Count == 0) return;
            _selectedKeyIds.Clear();
            InvalidateVisual();
            SelectionChanged?.Invoke(_selectedKeyIds);
        }

        public void SelectByPredicate(Func<KeyDefinition, bool> predicate)
        {
            _selectedKeyIds.Clear();
            foreach (var k in K630Layout.Keys)
            {
                if (predicate(k)) _selectedKeyIds.Add(k.Id);
            }
            InvalidateVisual();
            SelectionChanged?.Invoke(_selectedKeyIds);
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            double w = double.IsInfinity(availableSize.Width) ? 860 : Math.Max(480, availableSize.Width);
            double h = Math.Min(double.IsInfinity(availableSize.Height) ? 330 : availableSize.Height, w * 0.375);
            return new Size(w, Math.Max(210, h));
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            double w = ActualWidth;
            double h = ActualHeight;
            if (w <= 40 || h <= 40) return;

            // Compute proportional 15U x 5U deck inside machined chassis
            const double outerPad = 14.0;
            const double bezelPad = 12.0;
            double maxDeckW = w - outerPad * 2 - bezelPad * 2;
            double maxDeckH = h - outerPad * 2 - bezelPad * 2;

            double unit = Math.Min(maxDeckW / K630Layout.TotalWidthUnits, maxDeckH / K630Layout.TotalHeightUnits);
            double deckW = unit * K630Layout.TotalWidthUnits;
            double deckH = unit * K630Layout.TotalHeightUnits;

            double deckLeft = (w - deckW) * 0.5;
            double deckTop = (h - deckH) * 0.5;

            var chassisRect = new Rect(deckLeft - bezelPad, deckTop - bezelPad, deckW + bezelPad * 2, deckH + bezelPad * 2);
            var plateRect = new Rect(deckLeft - 4, deckTop - 4, deckW + 8, deckH + 8);

            // Machined anodized dark graphite chassis
            dc.DrawRoundedRectangle(
                new SolidColorBrush(Color.FromRgb(22, 25, 30)),
                new Pen(new SolidColorBrush(Color.FromRgb(48, 55, 66)), 1.0),
                chassisRect, 8, 8);

            // Recessed switch plate
            dc.DrawRoundedRectangle(
                new SolidColorBrush(Color.FromRgb(12, 14, 17)),
                new Pen(new SolidColorBrush(Color.FromRgb(32, 36, 44)), 1.0),
                plateRect, 5, 5);

            // Subtle Redragon K630 chassis badge etched in top-right bezel
            var badgeText = new FormattedText(
                "REDRAGON K630 · 61-KEY",
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                SecondaryTypeface,
                Math.Clamp(unit * 0.17, 8, 10.5),
                new SolidColorBrush(Color.FromRgb(105, 114, 128)),
                VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(badgeText, new Point(chassisRect.Right - badgeText.Width - 10, chassisRect.Top + 2));

            double gap = Math.Max(2.5, unit * 0.075);
            double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            _keyRects.Clear();
            var nowUtc = DateTime.UtcNow;
            var expired = new List<string>();
            foreach (var kv in _liveFlashUntil)
            {
                if (kv.Value <= nowUtc) expired.Add(kv.Key);
            }
            foreach (var id in expired) _liveFlashUntil.Remove(id);

            foreach (var key in K630Layout.Keys)
            {
                var r = new Rect(
                    deckLeft + key.XUnits * unit + gap * 0.5,
                    deckTop + key.YUnits * unit + gap * 0.5,
                    key.WidthUnits * unit - gap,
                    key.HeightUnits * unit - gap);
                _keyRects[key.Id] = r;

                var rgb = _displayColors.TryGetValue(key.Id, out var c) ? c : RgbColor.Black;
                bool isSelected = _selectedKeyIds.Contains(key.Id);
                bool isHovered = _hoveredKeyId == key.Id;
                bool isLivePressed = _liveFlashUntil.ContainsKey(key.Id);
                bool isLit = rgb.R > 6 || rgb.G > 6 || rgb.B > 6;

                // 1. Subtle underglow around switch housing
                if (isLivePressed)
                {
                    var liveGlow = new SolidColorBrush(Color.FromArgb(165, 255, 255, 255));
                    var glowRect = new Rect(r.X - 2.5, r.Y - 2.5, r.Width + 5.0, r.Height + 5.0);
                    dc.DrawRoundedRectangle(liveGlow, null, glowRect, 5, 5);
                }
                else if (isLit)
                {
                    var glowBrush = new SolidColorBrush(Color.FromArgb(85, rgb.R, rgb.G, rgb.B));
                    var glowRect = new Rect(r.X - 1.5, r.Y - 1.5, r.Width + 3.0, r.Height + 3.0);
                    dc.DrawRoundedRectangle(glowBrush, null, glowRect, 5, 5);
                }

                // 2. Keycap skirt
                var skirtColor = isLivePressed
                    ? Color.FromRgb(130, 42, 46)
                    : (isLit
                        ? Color.FromRgb(
                            (byte)Math.Clamp(26 + rgb.R * 0.16, 26, 78),
                            (byte)Math.Clamp(30 + rgb.G * 0.16, 30, 78),
                            (byte)Math.Clamp(36 + rgb.B * 0.16, 36, 82))
                        : Color.FromRgb(25, 29, 35));

                var borderColor = isLivePressed
                    ? Colors.White
                    : (isSelected
                        ? Color.FromRgb(217, 56, 58)
                        : (isHovered
                            ? Color.FromRgb(120, 130, 145)
                            : (isLit ? Color.FromArgb(180, rgb.R, rgb.G, rgb.B) : Color.FromRgb(46, 52, 62))));

                dc.DrawRoundedRectangle(
                    new SolidColorBrush(skirtColor),
                    new Pen(new SolidColorBrush(borderColor), isSelected ? 1.8 : 1.0),
                    r, 4.5, 4.5);

                // 3. Keycap top dish
                double dishInset = Math.Max(3.0, unit * 0.08);
                var topRect = new Rect(
                    r.X + dishInset,
                    r.Y + dishInset * 0.75,
                    Math.Max(6, r.Width - dishInset * 2),
                    Math.Max(6, r.Height - dishInset * 1.9));

                var topBrush = new SolidColorBrush(Color.FromRgb(
                    isHovered ? (byte)42 : (byte)33,
                    isHovered ? (byte)47 : (byte)38,
                    isHovered ? (byte)56 : (byte)45));
                dc.DrawRoundedRectangle(topBrush, null, topRect, 3.0, 3.0);

                // 4. North-facing SMD LED bar indicator at top of keycap
                var ledBarRect = new Rect(topRect.X + 4, r.Y + 2.2, Math.Max(4, topRect.Width - 8), Math.Max(2.2, unit * 0.06));
                var ledBrush = new SolidColorBrush(isLit ? Color.FromRgb(rgb.R, rgb.G, rgb.B) : Color.FromRgb(38, 42, 50));
                dc.DrawRoundedRectangle(ledBrush, null, ledBarRect, 1.2, 1.2);

                // 5. Legends (Primary illuminated by RGB or soft white when dim)
                var legendColor = isLit
                    ? Color.FromRgb(
                        (byte)Math.Clamp(135 + rgb.R * 0.47, 135, 255),
                        (byte)Math.Clamp(135 + rgb.G * 0.47, 135, 255),
                        (byte)Math.Clamp(135 + rgb.B * 0.47, 135, 255))
                    : Color.FromRgb(125, 134, 148);

                double fontSize = key.Label.Length > 2
                    ? Math.Clamp(unit * 0.21, 8.5, 11.5)
                    : Math.Clamp(unit * 0.25, 9.5, 13.5);

                var ft = new FormattedText(
                    key.Label,
                    CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight,
                    PrimaryTypeface,
                    fontSize,
                    new SolidColorBrush(legendColor),
                    dpi);

                double lx = key.Id == "KEY_039"
                    ? topRect.X + (topRect.Width - ft.Width) * 0.5
                    : topRect.X + 4.5;
                double ly = topRect.Y + (key.FnLabel != null && ShowFnLegends ? 2.0 : (topRect.Height - ft.Height) * 0.45);
                dc.DrawText(ft, new Point(lx, ly));

                if (ShowFnLegends && !string.IsNullOrEmpty(key.FnLabel) && unit >= 36)
                {
                    var fnFt = new FormattedText(
                        key.FnLabel,
                        CultureInfo.InvariantCulture,
                        FlowDirection.LeftToRight,
                        SecondaryTypeface,
                        Math.Clamp(unit * 0.165, 7.5, 9.5),
                        new SolidColorBrush(Color.FromRgb(118, 127, 142)),
                        dpi);
                    dc.DrawText(fnFt, new Point(topRect.Right - fnFt.Width - 3.5, topRect.Bottom - fnFt.Height - 1.5));
                }
            }

            // Selection marquee box
            if (_isMarqueeSelecting && _marqueeRect.Width > 2 && _marqueeRect.Height > 2)
            {
                dc.DrawRectangle(
                    new SolidColorBrush(Color.FromArgb(35, 217, 56, 58)),
                    new Pen(new SolidColorBrush(Color.FromRgb(217, 56, 58)), 1.2),
                    _marqueeRect);
            }
        }

        private string? HitTestKey(Point pt)
        {
            foreach (var kv in _keyRects)
            {
                if (kv.Value.Contains(pt)) return kv.Key;
            }
            return null;
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            Focus();
            CaptureMouse();
            _isDragging = true;
            _dragStart = e.GetPosition(this);
            var hit = HitTestKey(_dragStart);

            if (ActiveTool != StudioInteractionTool.Select && AllowPerKeyEditing)
            {
                _paintStrokeStarted = false;
                if (hit != null)
                {
                    _paintStrokeStarted = true;
                    PaintKey(hit);
                }
                return;
            }

            if (hit != null)
            {
                KeyClickedInPreview?.Invoke(hit);
                bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
                bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;

                if (ctrl)
                {
                    if (!_selectedKeyIds.Add(hit))
                        _selectedKeyIds.Remove(hit);
                }
                else if (shift && _selectedKeyIds.Count > 0)
                {
                    // Select range between last selected and clicked key in layout order
                    var keysList = K630Layout.Keys.ToList();
                    int idxA = keysList.FindIndex(k => _selectedKeyIds.Contains(k.Id));
                    int idxB = keysList.FindIndex(k => k.Id == hit);
                    if (idxA >= 0 && idxB >= 0)
                    {
                        int min = Math.Min(idxA, idxB);
                        int max = Math.Max(idxA, idxB);
                        for (int i = min; i <= max; i++)
                            _selectedKeyIds.Add(keysList[i].Id);
                    }
                }
                else
                {
                    _selectedKeyIds.Clear();
                    _selectedKeyIds.Add(hit);
                }
                InvalidateVisual();
                SelectionChanged?.Invoke(_selectedKeyIds);
            }
            else
            {
                _isMarqueeSelecting = true;
                _marqueeRect = new Rect(_dragStart, _dragStart);
                if ((Keyboard.Modifiers & ModifierKeys.Control) == 0)
                    _selectedKeyIds.Clear();
                InvalidateVisual();
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var pos = e.GetPosition(this);
            var hit = HitTestKey(pos);

            if (hit != _hoveredKeyId)
            {
                _hoveredKeyId = hit;
                UpdateTooltipForKey(hit);
                InvalidateVisual();
            }

            if (!_isDragging) return;

            if (ActiveTool != StudioInteractionTool.Select && AllowPerKeyEditing)
            {
                if (hit != null)
                {
                    _paintStrokeStarted = true;
                    PaintKey(hit);
                }
                return;
            }

            if (_isMarqueeSelecting || (pos - _dragStart).Length > 6)
            {
                _isMarqueeSelecting = true;
                _marqueeRect = new Rect(
                    Math.Min(_dragStart.X, pos.X),
                    Math.Min(_dragStart.Y, pos.Y),
                    Math.Abs(pos.X - _dragStart.X),
                    Math.Abs(pos.Y - _dragStart.Y));

                if ((Keyboard.Modifiers & ModifierKeys.Control) == 0)
                    _selectedKeyIds.Clear();

                foreach (var kv in _keyRects)
                {
                    if (_marqueeRect.IntersectsWith(kv.Value))
                        _selectedKeyIds.Add(kv.Key);
                }
                InvalidateVisual();
            }
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);
            if (_isDragging)
            {
                _isDragging = false;
                if (IsMouseCaptured) ReleaseMouseCapture();
                if (_isMarqueeSelecting)
                {
                    _isMarqueeSelecting = false;
                    InvalidateVisual();
                    SelectionChanged?.Invoke(_selectedKeyIds);
                }
                if (_paintStrokeStarted)
                {
                    _paintStrokeStarted = false;
                    PaintStrokeCompleted?.Invoke();
                }
            }
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoveredKeyId != null)
            {
                _hoveredKeyId = null;
                ToolTip = null;
                InvalidateVisual();
            }
        }

        private void PaintKey(string keyId)
        {
            var col = ActiveTool == StudioInteractionTool.Eraser ? RgbColor.Black : ActivePaintColor;
            if (_displayColors.TryGetValue(keyId, out var existing) && existing == col)
                return;
            _displayColors[keyId] = col;
            InvalidateVisual();
            KeyPainted?.Invoke(keyId, col);
        }

        private void UpdateTooltipForKey(string? keyId)
        {
            if (keyId == null)
            {
                ToolTip = null;
                return;
            }
            var def = K630Layout.Keys.FirstOrDefault(k => k.Id == keyId);
            if (def == null) return;
            var c = _displayColors.TryGetValue(keyId, out var col) ? col : RgbColor.Black;
            ToolTip = $"{def.Label}  ·  LED #{def.LedIndex}  ·  {c.ToHex()} ({c.R}, {c.G}, {c.B})";
        }
    }
}
