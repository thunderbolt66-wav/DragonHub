using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace RedDragon.App
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            DispatcherUnhandledException += App_DispatcherUnhandledException;
            TaskScheduler.UnobservedTaskException += TaskScheduler_UnobservedTaskException;
            AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;

            if (e.Args.Length > 0 && e.Args[0] == "--capture-all")
            {
                CaptureScreenshotsAndExit();
            }
        }

        private void CaptureScreenshotsAndExit()
        {
            var win = new MainWindow();
            win.Show();

            _ = Task.Run(async () =>
            {
                await Task.Delay(1800);
                string outDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\..\..\..\docs\screenshots");
                try { Directory.CreateDirectory(outDir); } catch { }

                void SaveView(string fileName)
                {
                    Dispatcher.Invoke(() =>
                    {
                        int w = (int)win.ActualWidth;
                        int h = (int)win.ActualHeight;
                        if (w <= 0 || h <= 0) { w = 1300; h = 840; }
                        var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(w, h, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                        rtb.Render(win);
                        var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
                        enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
                        string fullPath = Path.GetFullPath(Path.Combine(outDir, fileName));
                        using var fs = File.Create(fullPath);
                        enc.Save(fs);
                        Console.WriteLine($"CAPTURED: {fullPath} ({new FileInfo(fullPath).Length} bytes)");
                    });
                }

                SaveView("01_lighting_studio.png");

                Dispatcher.Invoke(() => win.NavPresets.IsChecked = true);
                await Task.Delay(900);
                SaveView("02_rgb_presets.png");

                Dispatcher.Invoke(() => win.NavProfiles.IsChecked = true);
                await Task.Delay(900);
                SaveView("03_profiles_manager.png");

                Dispatcher.Invoke(() => win.NavDevice.IsChecked = true);
                await Task.Delay(900);
                SaveView("04_device_diagnostics.png");

                Console.WriteLine("ALL_CAPTURED_SUCCESSFULLY");
                Dispatcher.Invoke(() =>
                {
                    win.Close();
                    Shutdown(0);
                });
            });
        }

        private static void WriteCrashLog(string source, Exception? ex)
        {
            if (ex == null) return;
            try
            {
                var logDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "RedDragonCommandCenter");
                Directory.CreateDirectory(logDir);
                File.AppendAllText(Path.Combine(logDir, "crash.log"),
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{source}] {ex}\n\n");
            }
            catch { }
        }

        private void App_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            WriteCrashLog("Dispatcher", e.Exception);
            e.Handled = true;
        }

        private static void TaskScheduler_UnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
        {
            WriteCrashLog("UnobservedTask", e.Exception);
            e.SetObserved();
        }

        private static void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            WriteCrashLog("AppDomain", e.ExceptionObject as Exception);
        }
    }
}
