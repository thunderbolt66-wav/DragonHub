using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using RedDragon.Core.Models;

namespace RedDragon.Core.Services
{
    public sealed class KeyImpulse
    {
        public double X { get; init; }
        public double Y { get; init; }
        public double CreatedSeconds { get; init; }
        public string KeyId { get; init; } = string.Empty;
    }

    public sealed class SoftwareEffectEngine
    {
        private readonly ConcurrentQueue<KeyImpulse> _impulses = new();
        private readonly List<KeyImpulse> _activeImpulses = new();
        private readonly Random _rng = new();
        private readonly Dictionary<string, (RgbColor A, RgbColor B, double Phase)> _randomTiles = new();
        private readonly double[] _rainDrops = new double[16];
        private readonly double[] _rainSpeeds = new double[16];
        private double _nextLightningTime = 1.5;
        private double _lightningFlash = 0.0;
        private double _lightningX = 7.5;

        public SoftwareEffectEngine()
        {
            for (int i = 0; i < _rainDrops.Length; i++)
            {
                _rainDrops[i] = _rng.NextDouble() * 6.0;
                _rainSpeeds[i] = 0.7 + _rng.NextDouble() * 0.9;
            }
            foreach (var k in K630Layout.Keys)
            {
                _randomTiles[k.Id] = (
                    RgbColor.FromHsv(_rng.NextDouble() * 360.0, 0.9, 1.0),
                    RgbColor.FromHsv(_rng.NextDouble() * 360.0, 0.9, 1.0),
                    _rng.NextDouble());
            }
        }

        public void TriggerKeyImpulse(int virtualKeyCode, double elapsedSeconds)
        {
            foreach (var k in K630Layout.Keys)
            {
                if (k.VirtualKeyCode == virtualKeyCode && virtualKeyCode != 0)
                {
                    _impulses.Enqueue(new KeyImpulse
                    {
                        KeyId = k.Id,
                        X = k.XUnits + k.WidthUnits * 0.5,
                        Y = k.YUnits + 0.5,
                        CreatedSeconds = elapsedSeconds
                    });
                    break;
                }
            }
        }

        public void TriggerKeyImpulseById(string keyId, double elapsedSeconds)
        {
            foreach (var k in K630Layout.Keys)
            {
                if (k.Id == keyId)
                {
                    _impulses.Enqueue(new KeyImpulse
                    {
                        KeyId = k.Id,
                        X = k.XUnits + k.WidthUnits * 0.5,
                        Y = k.YUnits + 0.5,
                        CreatedSeconds = elapsedSeconds
                    });
                    break;
                }
            }
        }

        public Dictionary<string, RgbColor> RenderFrame(
            PresetDefinition preset,
            LightingConfiguration config,
            double elapsedSeconds,
            bool applyBrightnessScale)
        {
            while (_impulses.TryDequeue(out var imp))
                _activeImpulses.Add(imp);
            _activeImpulses.RemoveAll(i => elapsedSeconds - i.CreatedSeconds > 1.8);

            // Map speed 0..4 -> multiplier 0.45x .. 2.4x
            double speedMult = 0.45 + Math.Clamp(config.Speed, 0, 4) * 0.48;
            double t = elapsedSeconds * speedMult;
            double dirSign = config.DirectionLeft ? 1.0 : -1.0;
            double brightFactor = applyBrightnessScale
                ? Math.Clamp(config.Brightness, 0, 4) / 4.0
                : 1.0;

            var result = new Dictionary<string, RgbColor>(K630Layout.Keys.Count);

            if (preset.ExecutionMode == EffectExecutionMode.Hardware)
            {
                RenderHardwarePreview(preset, config, t, dirSign, result);
            }
            else
            {
                RenderSoftwareEffect(preset, config, t, elapsedSeconds, dirSign, result);
            }

            if (applyBrightnessScale && brightFactor < 0.999)
            {
                foreach (var k in K630Layout.Keys)
                {
                    if (result.TryGetValue(k.Id, out var c))
                        result[k.Id] = c.Scale(brightFactor);
                }
            }

            return result;
        }

        private void RenderHardwarePreview(
            PresetDefinition preset,
            LightingConfiguration config,
            double t,
            double dirSign,
            Dictionary<string, RgbColor> outMap)
        {
            if (preset.HardwareModeId == 20)
            {
                foreach (var k in K630Layout.Keys)
                    outMap[k.Id] = config.PerKeyColors.TryGetValue(k.Id, out var c) ? c : RgbColor.Black;
                return;
            }

            if (preset.HardwareModeId == 6)
            {
                var c = preset.SupportsPrimaryColor ? config.PrimaryColor : preset.DefaultColor;
                foreach (var k in K630Layout.Keys) outMap[k.Id] = c;
                return;
            }

            // Visual preview approximation for built-in hardware presets (1..5, 7..18)
            foreach (var k in K630Layout.Keys)
            {
                double nx = (k.XUnits + k.WidthUnits * 0.5) / K630Layout.TotalWidthUnits;
                double ny = (k.YUnits + 0.5) / K630Layout.TotalHeightUnits;
                RgbColor col;

                switch (preset.HardwareModeId)
                {
                    case 1: // Go with the stream
                    case 4: // The trial of light
                    {
                        double hue = ((nx * 260.0 + ny * 70.0) + t * 90.0 * dirSign) % 360.0;
                        col = RgbColor.FromHsv(hue, 1.0, 1.0);
                        break;
                    }
                    case 2: // Clouds fly
                    case 3: // Winding paths
                    case 12:
                    case 18:
                    {
                        double wave = 0.5 + 0.5 * Math.Sin((nx * 6.283 + ny * 1.5) + t * 2.5 * dirSign);
                        col = config.Colorful
                            ? RgbColor.FromHsv((nx * 360.0 + t * 80.0 * dirSign), 0.95, 0.35 + 0.65 * wave)
                            : config.PrimaryColor.Scale(0.2 + 0.8 * wave);
                        break;
                    }
                    case 5: // Breathing
                    {
                        double breath = 0.1 + 0.9 * (0.5 - 0.5 * Math.Cos(t * 2.2));
                        var baseCol = config.Colorful
                            ? RgbColor.FromHsv((elapsedSecondsHue(t) * 35.0), 1.0, 1.0)
                            : config.PrimaryColor;
                        col = baseCol.Scale(breath);
                        break;
                    }
                    case 7: // Pass without trace
                    case 8: // Ripple graff
                    case 9: // Fast run without trace
                    {
                        var baseCol = config.Colorful
                            ? RgbColor.FromHsv(nx * 360.0 + t * 40.0, 0.95, 1.0)
                            : config.PrimaryColor;
                        double cx = 0.5 + 0.35 * Math.Sin(t * 0.9);
                        double dist = Math.Sqrt((nx - cx) * (nx - cx) + (ny - 0.5) * (ny - 0.5));
                        double pulse = preset.HardwareModeId == 8
                            ? Math.Max(0.08, Math.Sin(dist * 18.0 - t * 5.0) * 0.5 + 0.5)
                            : Math.Max(0.12, 1.0 - dist * 2.2);
                        col = baseCol.Scale(pulse);
                        break;
                    }
                    default: // 10, 11, 13..17
                    {
                        double shimmer = 0.35 + 0.65 * (0.5 + 0.5 * Math.Sin(t * 2.4 + k.LedIndex * 0.7));
                        col = (config.Colorful || !preset.SupportsPrimaryColor)
                            ? RgbColor.FromHsv((k.LedIndex * 19.0 + t * 50.0), 0.95, shimmer)
                            : config.PrimaryColor.Scale(shimmer);
                        break;
                    }
                }
                outMap[k.Id] = col;
            }

            static double elapsedSecondsHue(double time) => Math.Floor(time / 2.8);
        }

        private void RenderSoftwareEffect(
            PresetDefinition preset,
            LightingConfiguration config,
            double t,
            double rawSeconds,
            double dirSign,
            Dictionary<string, RgbColor> outMap)
        {
            var pCol = preset.SupportsPrimaryColor ? config.PrimaryColor : preset.DefaultColor;
            var sCol = preset.SecondaryColor;

            // Update rain drops once per frame
            if (preset.SoftwareKind is SoftwareAnimationKind.DigitalRain or SoftwareAnimationKind.Matrix or SoftwareAnimationKind.MeteorShower)
            {
                for (int i = 0; i < _rainDrops.Length; i++)
                {
                    _rainDrops[i] = (t * _rainSpeeds[i] * 1.4 + i * 0.61) % 7.0;
                }
            }

            if (preset.SoftwareKind == SoftwareAnimationKind.Lightning && rawSeconds >= _nextLightningTime)
            {
                _lightningFlash = 1.0;
                _lightningX = 1.5 + _rng.NextDouble() * 12.0;
                _nextLightningTime = rawSeconds + 0.9 + _rng.NextDouble() * 2.4;
            }
            else
            {
                _lightningFlash = Math.Max(0.0, _lightningFlash - 0.14);
            }

            foreach (var k in K630Layout.Keys)
            {
                double x = k.XUnits + k.WidthUnits * 0.5;
                double y = k.YUnits + 0.5;
                double nx = x / K630Layout.TotalWidthUnits;
                double ny = y / K630Layout.TotalHeightUnits;
                RgbColor col = RgbColor.Black;

                switch (preset.SoftwareKind)
                {
                    case SoftwareAnimationKind.Aurora:
                    {
                        double w1 = 0.5 + 0.5 * Math.Sin(nx * 5.2 + t * 1.1 + Math.Sin(ny * 3.1 - t * 0.7));
                        double w2 = 0.5 + 0.5 * Math.Cos(nx * 3.6 - t * 0.8 + ny * 2.4);
                        col = RgbColor.Lerp(new(0, 225, 145), new(120, 65, 255), w1).Scale(0.35 + 0.65 * w2);
                        break;
                    }
                    case SoftwareAnimationKind.OceanWaves:
                    {
                        double swell = 0.5 + 0.5 * Math.Sin(nx * 7.0 - t * 1.8 + ny * 1.6);
                        col = RgbColor.Lerp(new(6, 52, 165), new(0, 228, 220), Math.Pow(swell, 1.4));
                        break;
                    }
                    case SoftwareAnimationKind.NorthernLights:
                    {
                        double band = 0.5 + 0.5 * Math.Sin(nx * 4.5 + ny * 2.8 - t * 1.3);
                        col = RgbColor.FromHsv(135.0 + band * 120.0, 0.88, 0.35 + 0.65 * Math.Sin(ny * 3.14 + t * 0.9) * 0.5 + 0.3);
                        break;
                    }
                    case SoftwareAnimationKind.Breathing:
                    {
                        double b = 0.06 + 0.94 * (0.5 - 0.5 * Math.Cos(t * 2.1));
                        col = pCol.Scale(b);
                        break;
                    }
                    case SoftwareAnimationKind.SoftGlow:
                    {
                        double g = 0.55 + 0.45 * Math.Sin(t * 1.3 + nx * 2.2 + ny * 1.4);
                        col = RgbColor.Lerp(pCol, sCol, 0.5 + 0.5 * Math.Cos(t * 0.9 + nx * 3.0)).Scale(g);
                        break;
                    }
                    case SoftwareAnimationKind.Sunset:
                    {
                        double mix = Math.Clamp(ny * 0.65 + 0.35 * (0.5 + 0.5 * Math.Sin(nx * 3.0 + t * 0.7)), 0, 1);
                        col = RgbColor.Lerp(new(255, 165, 35), new(195, 22, 72), mix);
                        break;
                    }
                    case SoftwareAnimationKind.Midnight:
                    {
                        double twinkle = Math.Pow(0.5 + 0.5 * Math.Sin(t * 2.7 + k.LedIndex * 1.93), 8.0);
                        col = RgbColor.Lerp(new(14, 30, 88), new(165, 200, 255), twinkle);
                        break;
                    }
                    case SoftwareAnimationKind.Ember:
                    {
                        double heat = Math.Pow(0.5 + 0.5 * Math.Sin(t * 2.1 + k.LedIndex * 1.37), 2.2);
                        col = RgbColor.Lerp(new(75, 10, 5), new(255, 115, 18), heat);
                        break;
                    }
                    case SoftwareAnimationKind.IceBlue:
                    {
                        double frost = 0.5 + 0.5 * Math.Sin(nx * 5.0 + t * 1.4 - ny * 2.0);
                        col = RgbColor.Lerp(new(35, 155, 245), new(215, 245, 255), Math.Pow(frost, 1.5));
                        break;
                    }
                    case SoftwareAnimationKind.RainbowWave:
                    {
                        double hue = (nx * 360.0 + t * 120.0 * dirSign) % 360.0;
                        col = RgbColor.FromHsv(hue, 1.0, 1.0);
                        break;
                    }
                    case SoftwareAnimationKind.SpectrumCycle:
                    {
                        double hue = (t * 70.0) % 360.0;
                        col = RgbColor.FromHsv(hue, 1.0, 1.0);
                        break;
                    }
                    case SoftwareAnimationKind.ColorFlow:
                    {
                        double hue = (nx * 220.0 + ny * 140.0 + t * 110.0 * dirSign) % 360.0;
                        col = RgbColor.FromHsv(hue, 0.92, 1.0);
                        break;
                    }
                    case SoftwareAnimationKind.ColorGradient:
                    case SoftwareAnimationKind.CustomGradient:
                    {
                        double mix = 0.5 + 0.5 * Math.Sin(nx * 3.14159 + t * 1.4);
                        col = RgbColor.Lerp(pCol, sCol, mix);
                        break;
                    }
                    case SoftwareAnimationKind.WaveSweep:
                    {
                        double beamPos = ((t * 0.65 * (config.DirectionLeft ? -1 : 1)) % 1.0 + 1.0) % 1.0;
                        double d = Math.Abs(nx - beamPos);
                        d = Math.Min(d, 1.0 - d);
                        double intensity = Math.Max(0.06, Math.Exp(-d * d * 42.0));
                        col = pCol.Scale(intensity);
                        break;
                    }
                    case SoftwareAnimationKind.DigitalRain:
                    case SoftwareAnimationKind.Matrix:
                    {
                        int colBucket = Math.Clamp((int)Math.Round(x), 0, _rainDrops.Length - 1);
                        double headY = _rainDrops[colBucket];
                        double dist = headY - k.YUnits;
                        if (dist >= 0 && dist < 3.2)
                        {
                            double intensity = 1.0 - dist / 3.2;
                            var headCol = preset.SoftwareKind == SoftwareAnimationKind.Matrix ? new RgbColor(190, 255, 200) : sCol;
                            var tailCol = preset.SoftwareKind == SoftwareAnimationKind.Matrix ? new RgbColor(0, 220, 60) : pCol;
                            col = dist < 0.65 ? headCol : tailCol.Scale(intensity);
                        }
                        else
                        {
                            col = (preset.SoftwareKind == SoftwareAnimationKind.Matrix ? new RgbColor(0, 20, 6) : pCol.Scale(0.05));
                        }
                        break;
                    }
                    case SoftwareAnimationKind.FireEffect:
                    {
                        double baseHeat = (5.0 - k.YUnits) / 5.0;
                        double flicker = 0.65 + 0.35 * Math.Sin(t * 6.5 + k.XUnits * 1.7 + k.YUnits * 2.3);
                        double v = Math.Clamp(baseHeat * flicker, 0.0, 1.0);
                        col = v > 0.68
                            ? RgbColor.Lerp(new(255, 110, 0), new(255, 225, 70), (v - 0.68) / 0.32)
                            : RgbColor.Lerp(new(35, 4, 0), new(255, 85, 0), v / 0.68);
                        break;
                    }
                    case SoftwareAnimationKind.CompetitiveRed:
                    {
                        bool isFocus = k.Zone == "WASD" || k.Id == "KEY_039";
                        double p = isFocus ? (0.75 + 0.25 * Math.Sin(t * 3.5)) : 0.25;
                        col = (isFocus ? new RgbColor(255, 40, 45) : new RgbColor(160, 20, 24)).Scale(p);
                        break;
                    }
                    case SoftwareAnimationKind.MonochromePulse:
                    {
                        double b = 0.22 + 0.78 * (0.5 + 0.5 * Math.Sin(t * 1.8 - nx * 2.0));
                        col = pCol.Scale(b);
                        break;
                    }
                    case SoftwareAnimationKind.MeteorShower:
                    {
                        double diag = nx * 12.0 + ny * 4.0;
                        double wave = ((t * 5.5 - diag) % 9.0 + 9.0) % 9.0;
                        double intensity = wave < 2.2 ? Math.Pow(1.0 - wave / 2.2, 1.8) : 0.04;
                        col = RgbColor.Lerp(pCol, sCol, intensity).Scale(intensity);
                        break;
                    }
                    case SoftwareAnimationKind.Starfield:
                    {
                        double star = Math.Pow(Math.Max(0.0, Math.Sin(t * 2.8 + k.LedIndex * 2.41)), 12.0);
                        col = RgbColor.Lerp(new(8, 12, 24), new(220, 240, 255), star);
                        break;
                    }
                    case SoftwareAnimationKind.Pulse:
                    {
                        double dx = x - 7.5, dy = y - 2.5;
                        double r = Math.Sqrt(dx * dx + dy * dy);
                        double wave = Math.Pow(0.5 + 0.5 * Math.Sin(r * 1.3 - t * 4.2), 3.0);
                        col = pCol.Scale(0.08 + 0.92 * wave);
                        break;
                    }
                    case SoftwareAnimationKind.RadarSweep:
                    {
                        double ang = Math.Atan2(y - 2.5, x - 7.5);
                        double beam = ((t * 2.2) % (Math.PI * 2)) - Math.PI;
                        double diff = ((ang - beam) % (Math.PI * 2) + Math.PI * 3) % (Math.PI * 2) - Math.PI;
                        double trail = diff < 0 && diff > -1.8 ? 1.0 + diff / 1.8 : (Math.Abs(diff) < 0.2 ? 1.0 : 0.06);
                        col = pCol.Scale(Math.Clamp(trail, 0.05, 1.0));
                        break;
                    }
                    case SoftwareAnimationKind.Lightning:
                    {
                        double d = Math.Abs(x - _lightningX);
                        double arc = _lightningFlash * Math.Exp(-d * 0.45);
                        col = RgbColor.Lerp(new(12, 18, 34), new(200, 230, 255), Math.Clamp(arc, 0, 1));
                        break;
                    }
                    case SoftwareAnimationKind.RandomColor:
                    {
                        if (_randomTiles.TryGetValue(k.Id, out var tile))
                        {
                            double p = 0.5 + 0.5 * Math.Sin(t * 1.4 + tile.Phase * Math.PI * 2.0);
                            col = RgbColor.Lerp(tile.A, tile.B, p);
                        }
                        break;
                    }
                    case SoftwareAnimationKind.Ripple:
                    case SoftwareAnimationKind.ReactiveTyping:
                    case SoftwareAnimationKind.ReactiveKeys:
                    case SoftwareAnimationKind.TypingParticle:
                    {
                        var ambient = preset.SoftwareKind == SoftwareAnimationKind.ReactiveKeys
                            ? sCol.Scale(0.35)
                            : pCol.Scale(0.06);
                        double peak = 0.0;
                        RgbColor impCol = pCol;

                        foreach (var imp in _activeImpulses)
                        {
                            double age = rawSeconds - imp.CreatedSeconds;
                            if (age < 0) continue;
                            if (preset.SoftwareKind is SoftwareAnimationKind.ReactiveTyping or SoftwareAnimationKind.ReactiveKeys)
                            {
                                if (imp.KeyId == k.Id)
                                    peak = Math.Max(peak, Math.Max(0, 1.0 - age * 1.4));
                            }
                            else if (preset.SoftwareKind == SoftwareAnimationKind.TypingParticle)
                            {
                                if (Math.Abs(y - imp.Y) < 0.6)
                                {
                                    double dx = Math.Abs(x - imp.X);
                                    double front = age * 14.0;
                                    double d = Math.Abs(dx - front);
                                    if (d < 1.3) peak = Math.Max(peak, (1.0 - d / 1.3) * Math.Max(0, 1.0 - age * 1.1));
                                }
                            }
                            else // Ripple
                            {
                                double dist = Math.Sqrt((x - imp.X) * (x - imp.X) + (y - imp.Y) * (y - imp.Y));
                                double radius = age * 11.0;
                                double ring = Math.Abs(dist - radius);
                                if (ring < 1.4)
                                    peak = Math.Max(peak, (1.0 - ring / 1.4) * Math.Max(0, 1.0 - age * 0.85));
                            }
                        }

                        // If user hasn't typed recently, show subtle demo ripple/pulse in preview when simulated
                        if (_activeImpulses.Count == 0 && preset.SoftwareKind == SoftwareAnimationKind.Ripple)
                        {
                            double demoAge = rawSeconds % 2.4;
                            double dist = Math.Sqrt((x - 7.5) * (x - 7.5) + (y - 2.5) * (y - 2.5));
                            double ring = Math.Abs(dist - demoAge * 6.5);
                            if (ring < 1.2) peak = (1.0 - ring / 1.2) * Math.Max(0, 1.0 - demoAge * 0.5);
                        }

                        col = RgbColor.Lerp(ambient, impCol, Math.Clamp(peak, 0.0, 1.0));
                        break;
                    }
                }

                outMap[k.Id] = col;
            }
        }
    }
}
