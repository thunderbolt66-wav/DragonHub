using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using DragonHub.Core.Models;
using DragonHub.Hardware.EvoFox;
using DragonHub.Hardware.Redragon;
using DragonHub.Profiles;
using RedDragon.Core.Models;
using RedDragon.Hardware;

namespace DragonHub.Tests
{
    internal static class Program
    {
        private static int _passed;
        private static int _failed;

        public static async Task<int> Main()
        {
            Console.WriteLine("=== Dragon Hub Verification Suite ===");

            TestK630Protocol();
            TestEvoFoxProtocol();
            TestProfileIsolation();
            await TestLiveHardwareDiscoveryAsync();

            Console.WriteLine($"Summary: {_passed} passed, {_failed} failed.");
            return _failed == 0 ? 0 : 1;
        }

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

        private static void TestK630Protocol()
        {
            var pkt = K630Protocol.BuildPacket(K630Protocol.CmdReadDeviceInfo, 0x2C, 0);
            Assert(pkt.Length == 64 && pkt[0] == 0x04 && pkt[3] == 0x03 && pkt[4] == 0x2C, "K630 packet framing (64B, ReportId 0x04)");
            int sum = 0;
            for (int i = 3; i < 64; i++) sum += pkt[i];
            Assert(pkt[1] == (byte)(sum & 0xFF) && pkt[2] == (byte)((sum >> 8) & 0xFF), "K630 16-bit LE checksum");
            Assert(K630Protocol.IsSupportedVidPid(0x320F, 0x5000), "K630 supports VID 0x320F / PID 0x5000");
        }

        private static void TestEvoFoxProtocol()
        {
            Assert(EvoFoxBlazeProtocol.IsSupportedVidPid(0x30FA, 0x1440), "EvoFox Blaze supports VID 0x30FA / PID 0x1440");

            var poll = EvoFoxBlazeProtocol.BuildPollingRatePacket(3);
            Assert(poll.Length == 8 && poll[0] == 0x07 && poll[1] == 0x0A && poll[2] == 0x03, "EvoFox polling rate packet (1000 Hz)");

            var led = EvoFoxBlazeProtocol.BuildLedModePacket(7);
            Assert(led.Length == 8 && led[0] == 0x07 && led[1] == 0x11 && led[2] == 0x07, "EvoFox LED mode packet (Neon)");

            var dpi = EvoFoxBlazeProtocol.BuildDpiConfigPacket(2, 6, EvoFoxBlazeProtocol.GetDpiStepIndex(1600));
            Assert(dpi.Length == 8 && dpi[0] == 0x07 && dpi[1] == 0x09 && dpi[2] == 0x02 && dpi[3] == 0x60, "EvoFox DPI config packet");

            byte[] sampleProbe = { 0x07, 0x00, 0x80, 0x09, 0x34, 0x00, 0x03, 0x0B };
            var info = EvoFoxBlazeProtocol.ParseProbeResponse(sampleProbe);
            Assert(info.SensorId == 0x80 && info.EepromSizeBytes == 0x0FF8, "EvoFox probe response parser (4 KB EEPROM)");
        }

        private static void TestProfileIsolation()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "DragonHubTest_" + Guid.NewGuid().ToString("N"));
            try
            {
                var svc = new ProfileManagementService(tempDir);
                Assert(!svc.BaseDirectory.Contains("RedDragonCommandCenter", StringComparison.OrdinalIgnoreCase), "Storage isolated from RedDragonCommandCenter");

                var p = new CombinedProfileData
                {
                    Name = "FPS Competitive",
                    Scope = ProfileScope.Combined,
                    KeyboardConfig = new UserProfileData { Name = "FPS", Brightness = 4 },
                    MouseConfig = new EvoFoxConfiguration { ActiveDpiStage = 1, PollingRateIndex = 3 }
                };
                svc.SaveProfile(p);
                var loaded = svc.LoadProfiles();
                Assert(loaded.Count == 1 && loaded[0].Name == "FPS Competitive", "Combined profile save/load");

                var dup = svc.DuplicateProfile(loaded[0], "FPS Copy");
                Assert(svc.LoadProfiles().Count == 2 && dup.Name == "FPS Copy", "Combined profile duplicate");
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }

        private static async Task TestLiveHardwareDiscoveryAsync()
        {
            using var k630 = new K630DeviceAdapter();
            k630.ConfigureSimulationPolicy(false, false);
            bool k630Ok = await k630.ConnectAsync();
            Console.WriteLine($"[INFO] Live K630 Connect: {k630Ok} -> {k630.CurrentStatus.StatusMessage}");
            Assert(k630Ok && k630.CurrentStatus.IsConnected, "Live physical K630 detected and probed");

            using var evofox = new EvoFoxBlazeDeviceAdapter();
            evofox.ConfigureSimulationPolicy(false, false);
            bool mouseOk = await evofox.ConnectAsync();
            Console.WriteLine($"[INFO] Live EvoFox Blaze Connect: {mouseOk} -> {evofox.CurrentStatus.StatusMessage}");
            Assert(mouseOk && evofox.CurrentStatus.IsConnected, "Live physical EvoFox Blaze detected and probed");
        }
    }
}
