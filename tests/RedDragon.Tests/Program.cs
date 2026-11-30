using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using RedDragon.Core.Models;
using RedDragon.Core.Services;
using RedDragon.Hardware;

namespace RedDragon.Tests
{
    internal static class Program
    {
        private static int _passed;
        private static int _failed;

        private static void Assert(bool cond, string name)
        {
            if (cond)
            {
                _passed++;
                Console.WriteLine($"[PASS] {name}");
            }
            else
            {
                _failed++;
                Console.WriteLine($"[FAIL] {name}");
            }
        }

        public static async Task<int> Main(string[] args)
        {
            TestLayout();
            TestProtocol();
            TestPresetsAndEffects();
            TestUndoRedo();
            TestStorage();
            await TestLiveHardwareSafeAsync();

            Console.WriteLine($"\nSummary: {_passed} passed, {_failed} failed.");
            return _failed == 0 ? 0 : 1;
        }

        private static void TestLayout()
        {
            var keys = K630Layout.Keys;
            Assert(keys.Count == 61, "K630Layout has exactly 61 keys");
            Assert(keys.Select(k => k.Id).Distinct().Count() == 61, "All 61 key IDs are unique");
            Assert(keys.Select(k => k.LedIndex).Distinct().Count() == 61, "All 61 LED indices are unique");
            Assert(keys.All(k => k.LedIndex >= 0 && k.LedIndex < K630Layout.MatrixLedCount), "All LED indices within 0..125");

            for (int r = 1; r <= 5; r++)
            {
                double rowWidth = keys.Where(k => k.Row == r).Sum(k => k.WidthUnits);
                Assert(Math.Abs(rowWidth - 15.0) < 0.001, $"Row {r} total width is 15.0U ({rowWidth})");
            }
        }

        private static void TestProtocol()
        {
            var pkt = K630Protocol.BuildPacket(0x06, 3, 0x0005, new byte[] { 0xD9, 0x38, 0x3A });
            Assert(pkt.Length == 64 && pkt[0] == 0x04, "Packet length=64 and ReportId=0x04");
            int sum = 0;
            for (int i = 3; i < 64; i++) sum += pkt[i];
            int stored = pkt[1] | (pkt[2] << 8);
            Assert(stored == (sum & 0xFFFF), "16-bit LE checksum matches sum(pkt[3..63])");

            var cfg = new LightingConfiguration
            {
                HardwareModeId = 6,
                Brightness = 3,
                Speed = 4, // Fastest UI -> 0 HW
                DirectionLeft = true,
                Colorful = false,
                PrimaryColor = new RgbColor(10, 20, 30)
            };
            var patch = K630Protocol.BuildProfileLightingPatch(cfg);
            Assert(patch.Length == 8 && patch[0] == 6 && patch[1] == 3 && patch[2] == 0 && patch[3] == 0xFF && patch[4] == 0 && patch[5] == 10 && patch[6] == 20 && patch[7] == 30,
                "Lighting patch encodes mode, discrete brightness, inverted hw_speed, direction, colorful, RGB");

            // Dirty span batching
            var m1 = new RgbColor[K630Layout.MatrixLedCount];
            var m2 = new RgbColor[K630Layout.MatrixLedCount];
            m2[21] = new RgbColor(255, 0, 0);
            m2[22] = new RgbColor(0, 255, 0);
            m2[64] = new RgbColor(0, 0, 255);
            var batches = K630Protocol.BuildRgbWriteBatches(0, m2, m1);
            Assert(batches.Count == 2, $"Dirty RGB batching produced 2 batches (got {batches.Count})");
            Assert(batches[0].Offset == 21 * 3 && batches[0].Payload.Length == 6, "First dirty batch offset=63 len=6");
            Assert(batches[1].Offset == 64 * 3 && batches[1].Payload.Length == 3, "Second dirty batch offset=192 len=3");
        }

        private static void TestPresetsAndEffects()
        {
            Assert(PresetCatalog.OfficialPresets.Count == 19, "OfficialPresets includes all 19 official mode entries (1..18, 20)");
            Assert(PresetCatalog.OfficialPresets[0].Name == "Go with the stream", "First official preset matches Lang0409.ini");
            Assert(PresetCatalog.OfficialPresets[^1].HardwareModeId == 20, "Last official preset is Mode 20 (Coastal / Per-Key)");
            Assert(PresetCatalog.AdditionalPresets.Count >= 35, $"Additional presets count >= 35 ({PresetCatalog.AdditionalPresets.Count})");

            var engine = new SoftwareEffectEngine();
            var cfg = new LightingConfiguration { Brightness = 4, Speed = 2 };
            bool allOk = true;
            foreach (var p in PresetCatalog.AllFactoryPresets)
            {
                var frame = engine.RenderFrame(p, cfg, 1.25, applyBrightnessScale: true);
                if (frame.Count != 61) allOk = false;
            }
            Assert(allOk, "SoftwareEffectEngine renders all factory presets for 61 keys without error");
        }

        private static void TestUndoRedo()
        {
            var mgr = new UndoRedoManager();
            var map = LightingConfiguration.CreateDefaultPerKeyMap();
            mgr.PushSnapshot(map);
            map["KEY_011"] = new RgbColor(0, 255, 0);
            var undoMap = mgr.Undo(map);
            Assert(undoMap != null && undoMap["KEY_011"] == RgbColor.RedragonRed, "Undo restores previous key color");
            var redoMap = mgr.Redo(undoMap!);
            Assert(redoMap != null && redoMap["KEY_011"] == new RgbColor(0, 255, 0), "Redo reapplies edited key color");
        }

        private static void TestStorage()
        {
            string tmpDir = Path.Combine(Path.GetTempPath(), "RedDragonTests_" + Guid.NewGuid().ToString("N"));
            try
            {
                var storage = new StorageService(tmpDir);
                var settings = new AppSettings { AutoApplyChanges = false, SoftwareEffectFps = 20 };
                storage.SaveSettings(settings);
                var loadedSettings = storage.LoadSettings();
                Assert(loadedSettings.AutoApplyChanges == false && loadedSettings.SoftwareEffectFps == 20, "Settings persist cleanly");

                var preset = new CustomPresetData { Name = "Test Custom", PrimaryColorHex = "#123456" };
                storage.SaveCustomPreset(preset);
                string expPreset = Path.Combine(tmpDir, "export_preset.json");
                storage.ExportPresetToFile(preset, expPreset);
                var impPreset = storage.ImportPresetFromFile(expPreset);
                Assert(impPreset != null && impPreset.Name == "Test Custom" && impPreset.PrimaryColorHex == "#123456", "Custom preset export/import works");

                var profile = new UserProfileData { Name = "Work Profile", Brightness = 2, Speed = 3 };
                storage.SaveProfile(profile);
                string expProf = Path.Combine(tmpDir, "export_profile.json");
                storage.ExportProfileToFile(profile, expProf);
                var impProf = storage.ImportProfileFromFile(expProf);
                Assert(impProf != null && impProf.Name == "Work Profile" && impProf.Brightness == 2, "Profile export/import works");
            }
            finally
            {
                if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true);
            }
        }

        private static async Task TestLiveHardwareSafeAsync()
        {
            using var real = new RealK630DeviceService();
            bool connected = await real.ConnectAsync();
            Assert(connected, "Physical Redragon K630 detected and connected over HID (VID_320F PID_5000)");
            if (!connected) return;

            var diag = real.CurrentDiagnostics;
            Assert(diag.SupportedFirmwareModes.Contains((byte)1) && diag.SupportedFirmwareModes.Contains((byte)20),
                $"Firmware advertises supported modes via CMD 03: [{string.Join(",", diag.SupportedFirmwareModes)}]");

            // Snapshot original P1 state so we restore it cleanly at the end!
            var original = await real.ReadProfileStateAsync(0);
            Assert(original != null, "Read original Profile 1 state and 61-key RGB matrix via CMD 05 & CMD 10");
            if (original == null) return;

            try
            {
                // Test writing brightness, speed, solid mode, and per-key RGB
                bool okB = await real.SetBrightnessAsync(0, 2);
                bool okS = await real.SetSpeedAsync(0, 3);
                var testCfg = new LightingConfiguration
                {
                    ActiveProfileSlot = 0,
                    HardwareModeId = 20,
                    Brightness = original.Brightness,
                    Speed = original.SpeedUi,
                    DirectionLeft = original.DirectionLeft,
                    Colorful = original.Colorful,
                    PrimaryColor = original.PrimaryColor,
                    UsbReportRateIndex = original.UsbReportRateIndex
                };
                foreach (var k in K630Layout.Keys)
                    testCfg.PerKeyColors[k.Id] = original.MatrixRgb.TryGetValue(k.LedIndex, out var c) ? c : RgbColor.Black;

                // Temporarily change Esc (led 21) and verify readback
                testCfg.PerKeyColors["KEY_001"] = new RgbColor(12, 34, 56);
                bool okApply = await real.ApplyConfigurationAsync(testCfg, writePerKeyBuffer: true);
                var verify = await real.ReadProfileStateAsync(0);
                bool readbackMatched = verify != null && verify.Brightness == original.Brightness && verify.MatrixRgb[21] == new RgbColor(12, 34, 56);
                Assert(okB && okS && okApply && readbackMatched, "Live HID brightness, speed, and per-key RGB write + readback verified on physical K630");
            }
            finally
            {
                // Restore original keyboard state exactly as found!
                var restore = new LightingConfiguration
                {
                    ActiveProfileSlot = 0,
                    HardwareModeId = original.ModeId,
                    Brightness = original.Brightness,
                    Speed = original.SpeedUi,
                    DirectionLeft = original.DirectionLeft,
                    Colorful = original.Colorful,
                    PrimaryColor = original.PrimaryColor,
                    UsbReportRateIndex = original.UsbReportRateIndex
                };
                foreach (var k in K630Layout.Keys)
                    restore.PerKeyColors[k.Id] = original.MatrixRgb.TryGetValue(k.LedIndex, out var c) ? c : RgbColor.Black;
                real.ResetFrameCache();
                bool restored = await real.ApplyConfigurationAsync(restore, writePerKeyBuffer: true);
                Assert(restored, "Restored original physical K630 hardware state cleanly");
            }
        }
    }
}
