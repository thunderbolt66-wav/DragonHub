using System;
using System.Globalization;

namespace RedDragon.Core.Models
{
    public readonly struct RgbColor : IEquatable<RgbColor>
    {
        public byte R { get; }
        public byte G { get; }
        public byte B { get; }

        public RgbColor(byte r, byte g, byte b)
        {
            R = r;
            G = g;
            B = b;
        }

        public static readonly RgbColor Black = new(0, 0, 0);
        public static readonly RgbColor White = new(255, 255, 255);
        public static readonly RgbColor RedragonRed = new(217, 56, 58);

        public string ToHex() => $"#{R:X2}{G:X2}{B:X2}";

        public static bool TryParseHex(string? hex, out RgbColor color)
        {
            color = Black;
            if (string.IsNullOrWhiteSpace(hex)) return false;
            var s = hex.Trim();
            if (s.StartsWith("#")) s = s[1..];
            if (s.Length != 6) return false;
            if (byte.TryParse(s[0..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var r) &&
                byte.TryParse(s[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var g) &&
                byte.TryParse(s[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var b))
            {
                color = new RgbColor(r, g, b);
                return true;
            }
            return false;
        }

        public static RgbColor FromHsv(double h, double s, double v)
        {
            h = ((h % 360.0) + 360.0) % 360.0;
            s = Math.Clamp(s, 0.0, 1.0);
            v = Math.Clamp(v, 0.0, 1.0);
            double c = v * s;
            double x = c * (1.0 - Math.Abs((h / 60.0) % 2.0 - 1.0));
            double m = v - c;
            double r1, g1, b1;
            if (h < 60) { r1 = c; g1 = x; b1 = 0; }
            else if (h < 120) { r1 = x; g1 = c; b1 = 0; }
            else if (h < 180) { r1 = 0; g1 = c; b1 = x; }
            else if (h < 240) { r1 = 0; g1 = x; b1 = c; }
            else if (h < 300) { r1 = x; g1 = 0; b1 = c; }
            else { r1 = c; g1 = 0; b1 = x; }

            return new RgbColor(
                (byte)Math.Round((r1 + m) * 255.0),
                (byte)Math.Round((g1 + m) * 255.0),
                (byte)Math.Round((b1 + m) * 255.0));
        }

        public void ToHsv(out double h, out double s, out double v)
        {
            double r = R / 255.0, g = G / 255.0, b = B / 255.0;
            double max = Math.Max(r, Math.Max(g, b));
            double min = Math.Min(r, Math.Min(g, b));
            double d = max - min;
            v = max;
            s = max <= 1e-6 ? 0.0 : d / max;
            if (d <= 1e-6) { h = 0.0; return; }
            if (max == r) h = 60.0 * (((g - b) / d) % 6.0);
            else if (max == g) h = 60.0 * (((b - r) / d) + 2.0);
            else h = 60.0 * (((r - g) / d) + 4.0);
            if (h < 0) h += 360.0;
        }

        public static RgbColor Lerp(RgbColor a, RgbColor b, double t)
        {
            t = Math.Clamp(t, 0.0, 1.0);
            return new RgbColor(
                (byte)Math.Round(a.R + (b.R - a.R) * t),
                (byte)Math.Round(a.G + (b.G - a.G) * t),
                (byte)Math.Round(a.B + (b.B - a.B) * t));
        }

        public RgbColor Scale(double factor)
        {
            factor = Math.Clamp(factor, 0.0, 1.0);
            return new RgbColor(
                (byte)Math.Round(R * factor),
                (byte)Math.Round(G * factor),
                (byte)Math.Round(B * factor));
        }

        public bool Equals(RgbColor other) => R == other.R && G == other.G && B == other.B;
        public override bool Equals(object? obj) => obj is RgbColor other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(R, G, B);
        public static bool operator ==(RgbColor left, RgbColor right) => left.Equals(right);
        public static bool operator !=(RgbColor left, RgbColor right) => !left.Equals(right);
        public override string ToString() => ToHex();
    }
}
