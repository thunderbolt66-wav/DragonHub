using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using DragonHub.App.Services;
using DragonHub.Core.Interfaces;
using DragonHub.Core.Models;
using DragonHub.Hardware.EvoFox;
using DragonHub.Hardware.Native;
using DragonHub.Hardware.Redragon;
using DragonHub.Profiles;
using Microsoft.Win32;
using RedDragon.App.Dialogs;
using RedDragon.App.Services;
using RedDragon.Core.Models;
using RedDragon.Core.Services;

namespace DragonHub.App
{
    public partial class MainWindow : Window
    {
        private const int WM_DEVICECHANGE = 0x0219;
        private const int DBT_DEVNODES_CHANGED = 0x0007;

        private readonly ProfileManagementService _storage = new();
        private readonly K630DeviceAdapter _k630 = new();
        private readonly EvoFoxBlazeDeviceAdapter _evofox = new();
        private readonly UndoRedoManager _undoRedo = new();
        private readonly SoftwareEffectEngine _effectEngine = new();
        private readonly KeyboardHookService _keyboardHook = new();
        private readonly MouseHookService _mouseHook = new();

        private readonly Stopwatch _animClock = Stopwatch.StartNew();
        private readonly DispatcherTimer _animTimer = new();

        private DragonHubSettings _settings = new();
        private LightingConfiguration _kbdConfig = new();
        private EvoFoxConfiguration _mouseConfig = new();
        private List<CombinedProfileData> _profiles = new();
        private List<PresetEntry> _presetEntries = new();
        private readonly ObservableCollection<DpiStageRowVm> _dpiRows = new();

        private bool _suppressUi;
        private volatile bool _isClosing;
        private double _lastStreamSentSec;
        private int _controllerSlot;
        private readonly HashSet<int> _sysPressedMouseButtons = new();

        private sealed class PresetEntry
        {
            public string Id { get; init; } = string.Empty;
            public string DisplayName { get; init; } = string.Empty;
            public PresetDefinition Definition { get; init; } = null!;
            public override string ToString() => DisplayName;
        }

        public sealed class DpiStageRowVm
        {
            public int StageIndex { get; init; }
            public string StageLabel => $"Stage {StageIndex + 1}";
            public bool Enabled { get; set; }
            public int DpiValue { get; set; }
            public IReadOnlyList<int> AvailableDpi => EvoFoxCatalog.SupportedDpiSteps;
            public Brush ColorBrush { get; init; } = Brushes.Crimson;
            public bool IsActive { get; init; }
            public string ActiveButtonText => IsActive ? "Active" : "Set Active";
        }

        public MainWindow()
        {
            _suppressUi = true;
            InitializeComponent();
            WireEvents();
            LoadState();
            SetupTimer();

            Loaded += MainWindow_Loaded;
            ContentRendered += MainWindow_ContentRendered;
            Closing += MainWindow_Closing;
        }

        private void WireEvents()
        {
            _k630.StatusChanged += st => Dispatcher.InvokeAsync(() => OnK630StatusChanged(st));
            _evofox.StatusChanged += st => Dispatcher.InvokeAsync(() => OnEvoFoxStatusChanged(st));
            _k630.LogMessage += line => Dispatcher.InvokeAsync(() => AppendBoxLine(KbdDiagLogBox, line));
            _evofox.LogMessage += line => Dispatcher.InvokeAsync(() => AppendBoxLine(MouseDiagLogBox, line));
            _undoRedo.StateChanged += () => Dispatcher.InvokeAsync(UpdateUndoRedoButtons);

            KeyboardCanvas.SelectionChanged += _ => { };
            KeyboardCanvas.KeyPainted += OnKeyboardKeyPainted;
            KeyboardCanvas.PaintStrokeCompleted += () =>
            {
                if (_settings.AutoApplyChanges) _ = ApplyKeyboardConfigAsync(true);
            };
            KeyboardCanvas.KeyClickedInPreview += keyId => _effectEngine.TriggerKeyImpulseById(keyId, _animClock.Elapsed.TotalSeconds);
            KbdColorPicker.ColorChanged += OnKeyboardColorChanged;
            _keyboardHook.KeyPressed += vk =>
            {
                if (_isClosing) return;
                Dispatcher.InvokeAsync(() =>
                {
                    if (_isClosing) return;
                    _effectEngine.TriggerKeyImpulse(vk, _animClock.Elapsed.TotalSeconds);
                    KeyboardCanvas.TriggerLiveKeyPress(vk);
                    var key = System.Windows.Input.KeyInterop.KeyFromVirtualKey(vk);
                    SysLiveKeyText.Text = $"Last Key Pressed: {key} (VK 0x{vk:X2})";
                });
            };
            _mouseHook.MouseButtonChanged += (btn, down) =>
            {
                if (_isClosing) return;
                Dispatcher.InvokeAsync(() =>
                {
                    if (_isClosing) return;
                    MouseCanvas.SetLivePressed(btn, down);
                    if (down) _sysPressedMouseButtons.Add(btn); else _sysPressedMouseButtons.Remove(btn);
                    GetCursorPos(out var pt);
                    string active = _sysPressedMouseButtons.Count == 0 ? "None" : string.Join(", ", _sysPressedMouseButtons.OrderBy(x => x).Select(x => $"K{x}"));
                    SysLiveMouseText.Text = $"Mouse Buttons: {active} | Cursor: ({pt.X}, {pt.Y})";
                });
            };

            MouseCanvas.ButtonSelected += OnMouseCanvasButtonSelected;
        }

        private void LoadState()
        {
            _settings = _storage.LoadSettings();
            _mouseConfig = _storage.LoadMouseConfig();
            _profiles = _storage.LoadProfiles().ToList();

            _suppressUi = true;
            SetAutoApplyCheck.IsChecked = _settings.AutoApplyChanges;
            SetAutoReconnectCheck.IsChecked = _settings.AutoReconnect;
            SetSimFallbackCheck.IsChecked = _settings.UseSimulationWhenDisconnected;
            SetForceSimCheck.IsChecked = _settings.ForceSimulationMode;
            SetFnLegendsCheck.IsChecked = _settings.ShowFnLegends;
            SelectComboByTag(SetThemeModeCombo, _settings.ThemeMode);
            SelectComboByTag(SetAccentCombo, _settings.AccentTheme);
            KeyboardCanvas.ShowFnLegends = _settings.ShowFnLegends;
            SettingsStoragePathText.Text = $"Storage Directory: {_storage.BaseDirectory}";
            RailStorageModeText.Text = $"Data: {_storage.BaseDirectory}";

            ApplyTheme(_settings.ThemeMode, _settings.AccentTheme);

            _k630.ConfigureSimulationPolicy(_settings.ForceSimulationMode, _settings.UseSimulationWhenDisconnected);
            _evofox.ConfigureSimulationPolicy(_settings.ForceSimulationMode, _settings.UseSimulationWhenDisconnected);

            PopulateKeyboardPresets(null);
            SyncKeyboardUiFromConfig();
            PopulateMouseControls();
            SyncMouseUiFromConfig();
            RefreshProfilesUi();
            LoadSystemInputSettings();
            _suppressUi = false;
        }

        private void SetupTimer()
        {
            _animTimer.Interval = TimeSpan.FromMilliseconds(33);
            _animTimer.Tick += (_, _) => OnAnimTick();
            _animTimer.Start();
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            ApplyTheme(_settings.ThemeMode, _settings.AccentTheme);
            SystemEvents.UserPreferenceChanged += SystemEvents_UserPreferenceChanged;
            var src = PresentationSource.FromVisual(this) as HwndSource;
            src?.AddHook(WndProc);
            _keyboardHook.SetEnabled(true);
            _mouseHook.SetEnabled(true);
            await RefreshAllDevicesAsync();
        }

        private async void MainWindow_ContentRendered(object? sender, EventArgs e)
        {
            var args = Environment.GetCommandLineArgs();
            int capIdx = Array.IndexOf(args, "--capture");
            if (capIdx >= 0 && capIdx + 1 < args.Length)
            {
                await Task.Delay(500);
                await CaptureAllTabsAsync(args[capIdx + 1]);
                Application.Current.Shutdown();
            }
        }

        private async Task CaptureAllTabsAsync(string outDir)
        {
            System.IO.Directory.CreateDirectory(outDir);
            var tabs = new (System.Windows.Controls.RadioButton btn, string file)[]
            {
                (NavOverviewBtn, "01_overview.png"),
                (NavKeyboardBtn, "02_keyboard_studio.png"),
                (NavMouseBtn, "03_mouse_studio.png"),
                (NavSystemBtn, "04_system_controller.png"),
                (NavSettingsBtn, "05_settings_theme.png")
            };

            foreach (var (btn, file) in tabs)
            {
                btn.IsChecked = true;
                await Task.Delay(350);
                await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Render);
                var root = (FrameworkElement)Content;
                int w = 1380;
                int h = 860;
                root.Measure(new Size(w, h));
                root.Arrange(new Rect(0, 0, w, h));
                root.UpdateLayout();
                var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(root);
                var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
                enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
                using var fs = System.IO.File.Create(System.IO.Path.Combine(outDir, file));
                enc.Save(fs);
            }
            NavOverviewBtn.IsChecked = true;
        }

        private void SystemEvents_UserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (_settings.ThemeMode == "System")
                Dispatcher.InvokeAsync(() => ApplyTheme(_settings.ThemeMode, _settings.AccentTheme));
        }

        private void ApplyTitleBarTheme(bool isDark)
        {
            try
            {
                var hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd == IntPtr.Zero) return;
                int dark = isDark ? 1 : 0;
                DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int));
                int caption = isDark ? 0x0014110F : 0x00F7F5F2; // BGR
                DwmSetWindowAttribute(hwnd, 35, ref caption, sizeof(int));
            }
            catch { }
        }

        private static bool IsSystemLightTheme()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                if (key?.GetValue("AppsUseLightTheme") is int val)
                    return val != 0;
            }
            catch { }
            return false;
        }

        private void ApplyTheme(string themeMode, string accentTheme)
        {
            bool isLight = themeMode switch
            {
                "Light" => true,
                "Dark" => false,
                _ => IsSystemLightTheme()
            };

            var res = Application.Current.Resources;
            if (isLight)
            {
                res["BgBaseBrush"] = new SolidColorBrush(Color.FromRgb(243, 245, 248));
                res["BgSurfaceBrush"] = new SolidColorBrush(Color.FromRgb(255, 255, 255));
                res["BgElevatedBrush"] = new SolidColorBrush(Color.FromRgb(235, 238, 244));
                res["BgInputBrush"] = new SolidColorBrush(Color.FromRgb(250, 251, 253));
                res["BgHoverBrush"] = new SolidColorBrush(Color.FromRgb(226, 231, 239));
                res["BgPressedBrush"] = new SolidColorBrush(Color.FromRgb(212, 219, 230));
                res["BorderSubtleBrush"] = new SolidColorBrush(Color.FromRgb(216, 222, 232));
                res["BorderStrongBrush"] = new SolidColorBrush(Color.FromRgb(184, 193, 208));
                res["TextPrimaryBrush"] = new SolidColorBrush(Color.FromRgb(20, 24, 31));
                res["TextSecondaryBrush"] = new SolidColorBrush(Color.FromRgb(82, 92, 108));
                res["TextMutedBrush"] = new SolidColorBrush(Color.FromRgb(126, 136, 152));
            }
            else
            {
                res["BgBaseBrush"] = new SolidColorBrush(Color.FromRgb(15, 17, 20));
                res["BgSurfaceBrush"] = new SolidColorBrush(Color.FromRgb(21, 24, 28));
                res["BgElevatedBrush"] = new SolidColorBrush(Color.FromRgb(27, 31, 37));
                res["BgInputBrush"] = new SolidColorBrush(Color.FromRgb(18, 21, 25));
                res["BgHoverBrush"] = new SolidColorBrush(Color.FromRgb(34, 39, 48));
                res["BgPressedBrush"] = new SolidColorBrush(Color.FromRgb(41, 47, 58));
                res["BorderSubtleBrush"] = new SolidColorBrush(Color.FromRgb(37, 42, 50));
                res["BorderStrongBrush"] = new SolidColorBrush(Color.FromRgb(53, 60, 71));
                res["TextPrimaryBrush"] = new SolidColorBrush(Color.FromRgb(236, 239, 244));
                res["TextSecondaryBrush"] = new SolidColorBrush(Color.FromRgb(150, 159, 173));
                res["TextMutedBrush"] = new SolidColorBrush(Color.FromRgb(99, 108, 122));
            }

            (Color main, Color hover, Color pressed, Color subtleDark, Color subtleLight) = accentTheme switch
            {
                "Emerald" => (Color.FromRgb(46, 160, 67), Color.FromRgb(59, 185, 80), Color.FromRgb(35, 134, 54), Color.FromRgb(20, 43, 28), Color.FromRgb(223, 246, 229)),
                "Amber" => (Color.FromRgb(210, 153, 34), Color.FromRgb(227, 179, 65), Color.FromRgb(176, 125, 22), Color.FromRgb(46, 36, 18), Color.FromRgb(252, 243, 218)),
                "Slate" => (Color.FromRgb(100, 116, 139), Color.FromRgb(120, 136, 160), Color.FromRgb(78, 92, 112), Color.FromRgb(28, 33, 42), Color.FromRgb(228, 233, 240)),
                "Crimson" => (Color.FromRgb(217, 56, 58), Color.FromRgb(231, 74, 76), Color.FromRgb(184, 43, 45), Color.FromRgb(43, 22, 24), Color.FromRgb(252, 228, 228)),
                _ => (Color.FromRgb(47, 129, 247), Color.FromRgb(72, 148, 255), Color.FromRgb(31, 111, 235), Color.FromRgb(20, 34, 54), Color.FromRgb(224, 238, 255)), // Cobalt
            };

            res["AccentRedBrush"] = new SolidColorBrush(main);
            res["AccentRedHoverBrush"] = new SolidColorBrush(hover);
            res["AccentRedPressedBrush"] = new SolidColorBrush(pressed);
            res["AccentRedSubtleBrush"] = new SolidColorBrush(isLight ? subtleLight : subtleDark);

            ApplyTitleBarTheme(!isLight);
        }

        private static void SelectComboByTag(ComboBox combo, string tag)
        {
            foreach (ComboBoxItem item in combo.Items)
            {
                if (string.Equals(item.Tag?.ToString(), tag, StringComparison.OrdinalIgnoreCase))
                {
                    combo.SelectedItem = item;
                    return;
                }
            }
            if (combo.Items.Count > 0) combo.SelectedIndex = 0;
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            _isClosing = true;
            SystemEvents.UserPreferenceChanged -= SystemEvents_UserPreferenceChanged;
            _animTimer.Stop();
            _keyboardHook.Dispose();
            _mouseHook.Dispose();
            _storage.SaveSettings(_settings);
            _storage.SaveMouseConfig(_mouseConfig);
            _k630.Dispose();
            _evofox.Dispose();
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_DEVICECHANGE && wParam.ToInt32() == DBT_DEVNODES_CHANGED && _settings.AutoReconnect && !_isClosing)
            {
                _usbDebounceCts?.Cancel();
                _usbDebounceCts?.Dispose();
                _usbDebounceCts = new System.Threading.CancellationTokenSource();
                var token = _usbDebounceCts.Token;
                _ = Task.Run(async () =>
                {
                    try
                    {
                        await Task.Delay(450, token).ConfigureAwait(false);
                        if (!token.IsCancellationRequested && !_isClosing)
                            await Dispatcher.InvokeAsync(RefreshAllDevicesAsync);
                    }
                    catch (OperationCanceledException) { }
                }, token);
            }
            return IntPtr.Zero;
        }

        private async Task RefreshAllDevicesAsync()
        {
            try
            {
                SetFooter("Scanning USB HID devices...");
                await _k630.ConnectAsync();
                await _evofox.ConnectAsync();
                _cachedControllerInfo = await Task.Run(() => XInputNative.DetectConnectedController(_controllerSlot));
                ApplyControllerPillUi(_cachedControllerInfo);
                SetFooter("Device scan complete.");
            }
            catch (Exception ex)
            {
                SetFooter($"Device scan error: {ex.Message}");
            }
        }

        private void ApplyControllerPillUi(DetectedControllerInfo info)
        {
            if (info.IsConnected)
            {
                ControllerStatusPill.Visibility = Visibility.Visible;
                ControllerStatusPillText.Text = $"Controller: {info.FamilyLabel} Connected";
            }
            else
            {
                ControllerStatusPill.Visibility = Visibility.Collapsed;
            }
        }

        private void UpdateControllerHeaderPillFast()
        {
            try
            {
                bool anyXInput = false;
                for (uint i = 0; i < 4; i++)
                {
                    if (XInputNative.XInputGetState(i, out _) == XInputNative.ERROR_SUCCESS)
                    {
                        anyXInput = true;
                        break;
                    }
                }
                if (anyXInput != _cachedControllerInfo.IsConnected)
                {
                    _ = Task.Run(() => XInputNative.DetectConnectedController(_controllerSlot))
                        .ContinueWith(t =>
                        {
                            if (!t.IsFaulted && !_isClosing)
                            {
                                _cachedControllerInfo = t.Result;
                                Dispatcher.InvokeAsync(() => ApplyControllerPillUi(_cachedControllerInfo));
                            }
                        });
                }
            }
            catch { }
        }

        private async void RefreshAllDevices_Click(object sender, RoutedEventArgs e) => await RefreshAllDevicesAsync();

        private void OnK630StatusChanged(PeripheralStatus st)
        {
            K630StatusDot.Fill = new SolidColorBrush(st.IsConnected
                ? Color.FromRgb(63, 185, 80)
                : (st.IsSimulated ? Color.FromRgb(210, 153, 34) : Color.FromRgb(110, 118, 129)));
            K630StatusPillText.Text = st.IsConnected ? "K630: Connected" : (st.IsSimulated ? "K630: Simulated" : "K630: Disconnected");
            OverviewK630Badge.Text = st.StatusMessage;
            OverviewK630Id.Text = $"VID {st.Identity.VendorId} / PID {st.Identity.ProductId} (FW {st.Identity.FirmwareVersion})";
            KbdDiagSummaryText.Text = $"{st.StatusMessage}\nVID: {st.Identity.VendorId} | PID: {st.Identity.ProductId} | FW: {st.Identity.FirmwareVersion} | {st.Identity.HidInterfaceSummary}";
            PopulateKeyboardPresets(st.Capabilities.SupportedHardwareModes);
        }

        private void OnEvoFoxStatusChanged(PeripheralStatus st)
        {
            EvoFoxStatusDot.Fill = new SolidColorBrush(st.IsConnected
                ? Color.FromRgb(63, 185, 80)
                : (st.IsSimulated ? Color.FromRgb(210, 153, 34) : Color.FromRgb(110, 118, 129)));
            EvoFoxStatusPillText.Text = st.IsConnected ? "EvoFox Blaze: Connected" : (st.IsSimulated ? "EvoFox Blaze: Simulated" : "EvoFox Blaze: Disconnected");
            OverviewMouseBadge.Text = st.StatusMessage;
            OverviewMouseId.Text = $"VID {st.Identity.VendorId} / PID {st.Identity.ProductId} (VER {st.Identity.FirmwareVersion})";
            MouseDiagSummaryText.Text = $"{st.StatusMessage}\nManufacturer: {st.Identity.Manufacturer} | Product: {st.Identity.ProductName} | {st.Identity.HidInterfaceSummary}";
        }

        // --- Navigation ---
        private void NavRadio_Checked(object sender, RoutedEventArgs e)
        {
            if (OverviewView == null) return;
            if (sender is not RadioButton rb || rb.Tag is not string tag) return;
            OverviewView.Visibility = tag == "Overview" ? Visibility.Visible : Visibility.Collapsed;
            KeyboardView.Visibility = tag == "Keyboard" ? Visibility.Visible : Visibility.Collapsed;
            MouseView.Visibility = tag == "Mouse" ? Visibility.Visible : Visibility.Collapsed;
            ControllerView.Visibility = tag == "Controller" ? Visibility.Visible : Visibility.Collapsed;
            SystemView.Visibility = tag == "System" ? Visibility.Visible : Visibility.Collapsed;
            ProfilesView.Visibility = tag == "Profiles" ? Visibility.Visible : Visibility.Collapsed;
            SettingsView.Visibility = tag == "Settings" ? Visibility.Visible : Visibility.Collapsed;
        }

        private void OpenKeyboardTab_Click(object sender, RoutedEventArgs e) => NavKeyboardBtn.IsChecked = true;
        private void OpenMouseTab_Click(object sender, RoutedEventArgs e) => NavMouseBtn.IsChecked = true;

        // --- Keyboard Workspace ---
        private void PopulateKeyboardPresets(IReadOnlyCollection<byte>? supportedModes)
        {
            _suppressUi = true;
            _presetEntries.Clear();
            foreach (var p in PresetCatalog.AllFactoryPresets)
            {
                if (!p.IsHardwareSupportedOnFirmware(supportedModes)) continue;
                string tag = p.ExecutionMode == EffectExecutionMode.Hardware ? "[HW]" : "[SW]";
                _presetEntries.Add(new PresetEntry
                {
                    Id = p.Id,
                    DisplayName = $"{tag} {p.Name}",
                    Definition = p
                });
            }
            KbdPresetCombo.ItemsSource = null;
            KbdPresetCombo.ItemsSource = _presetEntries;
            var match = _presetEntries.FirstOrDefault(x => x.Id == _kbdConfig.ActivePresetId) ?? _presetEntries.FirstOrDefault();
            if (match != null) KbdPresetCombo.SelectedItem = match;
            _suppressUi = false;
        }

        private void SyncKeyboardUiFromConfig()
        {
            _suppressUi = true;
            KbdBrightnessSlider.Value = _kbdConfig.Brightness;
            KbdBrightnessVal.Text = _kbdConfig.Brightness.ToString();
            KbdSpeedSlider.Value = _kbdConfig.Speed;
            KbdSpeedVal.Text = _kbdConfig.Speed.ToString();
            KbdColorfulCheck.IsChecked = _kbdConfig.Colorful;
            KbdDirectionLeftCheck.IsChecked = _kbdConfig.DirectionLeft;
            KbdSlotCombo.SelectedIndex = Math.Clamp(_kbdConfig.ActiveProfileSlot, 0, 2);
            KbdPollingCombo.SelectedIndex = Math.Clamp(_kbdConfig.UsbReportRateIndex, 0, 3);
            KbdColorPicker.SetColor(_kbdConfig.PrimaryColor, raiseEvent: false);
            KeyboardCanvas.SetDisplayColors(_kbdConfig.PerKeyColors);
            UpdateOverviewSummaries();
            _suppressUi = false;
        }

        private void KbdSubTab_Checked(object sender, RoutedEventArgs e)
        {
            if (KbdStudioPanel == null) return;
            if (sender is RadioButton rb && rb.Tag is string tag)
            {
                KbdStudioPanel.Visibility = tag == "Studio" ? Visibility.Visible : Visibility.Collapsed;
                KbdDiagPanel.Visibility = tag == "Diag" ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void KbdPresetCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressUi || KbdPresetCombo.SelectedItem is not PresetEntry entry) return;
            _kbdConfig.ActivePresetId = entry.Definition.Id;
            _kbdConfig.HardwareModeId = entry.Definition.HardwareModeId;
            KbdPresetModeBadge.Text = entry.Definition.ExecutionMode == EffectExecutionMode.Hardware
                ? "Hardware Mode (Runs on K630 onboard MCU)"
                : "Software Effect (Requires Dragon Hub running)";
            KbdPresetDescText.Text = entry.Definition.Description;
            UpdateOverviewSummaries();
            if (_settings.AutoApplyChanges) _ = ApplyKeyboardConfigAsync(entry.Definition.HardwareModeId == 20);
        }

        private void KbdParam_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_suppressUi) return;
            _kbdConfig.Brightness = (int)KbdBrightnessSlider.Value;
            _kbdConfig.Speed = (int)KbdSpeedSlider.Value;
            KbdBrightnessVal.Text = _kbdConfig.Brightness.ToString();
            KbdSpeedVal.Text = _kbdConfig.Speed.ToString();
            if (_settings.AutoApplyChanges) _ = ApplyKeyboardConfigAsync(false);
        }

        private void KbdCheck_Changed(object sender, RoutedEventArgs e)
        {
            if (_suppressUi) return;
            _kbdConfig.Colorful = KbdColorfulCheck.IsChecked == true;
            _kbdConfig.DirectionLeft = KbdDirectionLeftCheck.IsChecked == true;
            if (_settings.AutoApplyChanges) _ = ApplyKeyboardConfigAsync(false);
        }

        private async void KbdSlotCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressUi || KbdSlotCombo.SelectedIndex < 0) return;
            _kbdConfig.ActiveProfileSlot = KbdSlotCombo.SelectedIndex;
            UpdateOverviewSummaries();
            var hw = await _k630.Coordinator.ReadProfileStateAsync(_kbdConfig.ActiveProfileSlot);
            if (hw != null)
            {
                _kbdConfig.HardwareModeId = hw.ModeId;
                _kbdConfig.Brightness = hw.Brightness;
                _kbdConfig.Speed = hw.SpeedUi;
                _kbdConfig.DirectionLeft = hw.DirectionLeft;
                _kbdConfig.Colorful = hw.Colorful;
                _kbdConfig.PrimaryColor = hw.PrimaryColor;
                _kbdConfig.UsbReportRateIndex = hw.UsbReportRateIndex;
                SyncKeyboardUiFromConfig();
            }
        }

        private async void KbdPollingCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressUi || KbdPollingCombo.SelectedIndex < 0) return;
            _kbdConfig.UsbReportRateIndex = KbdPollingCombo.SelectedIndex;
            UpdateOverviewSummaries();
            await _k630.Coordinator.SetReportRateAsync(_kbdConfig.ActiveProfileSlot, _kbdConfig.UsbReportRateIndex);
        }

        private void OnKeyboardKeyPainted(string keyId, RgbColor newColor)
        {
            _undoRedo.PushSnapshot(_kbdConfig.PerKeyColors);
            _kbdConfig.PerKeyColors[keyId] = newColor;
            KeyboardCanvas.SetDisplayColors(_kbdConfig.PerKeyColors);
        }

        private void OnKeyboardColorChanged(RgbColor color)
        {
            if (_suppressUi) return;
            _kbdConfig.PrimaryColor = color;
            KeyboardCanvas.ActivePaintColor = color;
            if (_settings.AutoApplyChanges) _ = ApplyKeyboardConfigAsync(false);
        }

        private void KbdSelectZone_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not string zone) return;
            if (zone == "All") KeyboardCanvas.SelectAll();
            else if (zone == "Clear") KeyboardCanvas.ClearSelection();
            else KeyboardCanvas.SelectByPredicate(k => string.Equals(k.Zone, zone, StringComparison.OrdinalIgnoreCase));
        }

        private void KbdPaintSelected_Click(object sender, RoutedEventArgs e)
        {
            var sel = KeyboardCanvas.SelectedKeyIds.ToList();
            if (sel.Count == 0) return;
            var color = KbdColorPicker.SelectedColor;
            _undoRedo.PushSnapshot(_kbdConfig.PerKeyColors);
            foreach (var id in sel)
                _kbdConfig.PerKeyColors[id] = color;
            KeyboardCanvas.SetDisplayColors(_kbdConfig.PerKeyColors);
            _kbdConfig.HardwareModeId = 20;
            if (_settings.AutoApplyChanges) _ = ApplyKeyboardConfigAsync(true);
        }

        private async void KbdResetLighting_Click(object sender, RoutedEventArgs e)
        {
            await _k630.Coordinator.RestoreDefaultLightingAsync(_kbdConfig.ActiveProfileSlot);
            _kbdConfig.PerKeyColors = LightingConfiguration.CreateDefaultPerKeyMap();
            SyncKeyboardUiFromConfig();
        }

        private void KbdUndo_Click(object sender, RoutedEventArgs e)
        {
            var prev = _undoRedo.Undo(_kbdConfig.PerKeyColors);
            if (prev == null) return;
            _kbdConfig.PerKeyColors = prev;
            KeyboardCanvas.SetDisplayColors(_kbdConfig.PerKeyColors);
            if (_settings.AutoApplyChanges) _ = ApplyKeyboardConfigAsync(true);
        }

        private void KbdRedo_Click(object sender, RoutedEventArgs e)
        {
            var next = _undoRedo.Redo(_kbdConfig.PerKeyColors);
            if (next == null) return;
            _kbdConfig.PerKeyColors = next;
            KeyboardCanvas.SetDisplayColors(_kbdConfig.PerKeyColors);
            if (_settings.AutoApplyChanges) _ = ApplyKeyboardConfigAsync(true);
        }

        private void UpdateUndoRedoButtons()
        {
            KbdUndoBtn.IsEnabled = _undoRedo.CanUndo;
            KbdRedoBtn.IsEnabled = _undoRedo.CanRedo;
        }

        private async void KbdApply_Click(object sender, RoutedEventArgs e) => await ApplyKeyboardConfigAsync(true);

        private async Task ApplyKeyboardConfigAsync(bool writePerKey)
        {
            bool ok = await _k630.Coordinator.ApplyConfigurationAsync(_kbdConfig, writePerKey);
            SetFooter(ok ? "Applied configuration to Redragon K630." : "Failed to apply configuration to Redragon K630.");
        }

        private int _tickCounter;
        private System.Threading.CancellationTokenSource? _usbDebounceCts;
        private DetectedControllerInfo _cachedControllerInfo = new();
        private readonly HashSet<int> _testedControllerButtons = new();
        private int _ltPeakPct;
        private int _rtPeakPct;

        public sealed class ControllerButtonBadgeVm
        {
            public string Label { get; init; } = string.Empty;
            public Brush BadgeBg { get; init; } = Brushes.Transparent;
            public Brush BadgeFg { get; init; } = Brushes.Gray;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X; public int Y; }

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out POINT lpPoint);

        private void OnAnimTick()
        {
            if (_isClosing) return;
            if (KeyboardCanvas.HasActiveLiveFlashes)
                KeyboardCanvas.InvalidateVisual();
            if (ControllerView.Visibility == Visibility.Visible)
                PollControllerState();
            if (++_tickCounter % 30 == 0)
                UpdateControllerHeaderPillFast();

            var preset = PresetCatalog.AllFactoryPresets.FirstOrDefault(p => p.Id == _kbdConfig.ActivePresetId);
            if (preset == null || preset.ExecutionMode != EffectExecutionMode.Software) return;

            double now = _animClock.Elapsed.TotalSeconds;
            var frame = _effectEngine.RenderFrame(preset, _kbdConfig, now, applyBrightnessScale: true);
            KeyboardCanvas.SetDisplayColors(frame);

            double interval = 1.0 / Math.Clamp(_settings.SoftwareEffectFps, 5, 30);
            if (now - _lastStreamSentSec >= interval && _k630.CurrentStatus.IsConnected)
            {
                _lastStreamSentSec = now;
                _ = _k630.Coordinator.StreamPerKeyFrameAsync(_kbdConfig.ActiveProfileSlot, frame);
            }
        }

        // --- Mouse Workspace (EvoFox Blaze) ---
        private void PopulateMouseControls()
        {
            MouseButtonActionCombo.ItemsSource = EvoFoxCatalog.ButtonActions;
            MouseLedModeCombo.ItemsSource = EvoFoxCatalog.LightingModes;
        }

        private void SyncMouseUiFromConfig()
        {
            _suppressUi = true;
            MouseSlotCombo.SelectedIndex = Math.Clamp(_mouseConfig.ActiveProfileSlot, 0, 3);
            MousePoll125.IsChecked = _mouseConfig.PollingRateIndex == 0;
            MousePoll250.IsChecked = _mouseConfig.PollingRateIndex == 1;
            MousePoll500.IsChecked = _mouseConfig.PollingRateIndex == 2;
            MousePoll1000.IsChecked = _mouseConfig.PollingRateIndex == 3;

            MouseSensSlider.Value = _mouseConfig.MouseSensitivity;
            MouseSensValText.Text = _mouseConfig.MouseSensitivity.ToString();
            MouseScrollSlider.Value = _mouseConfig.ScrollSpeed;
            MouseScrollValText.Text = _mouseConfig.ScrollSpeed.ToString();
            MouseDblClickSlider.Value = _mouseConfig.DoubleClickSpeedMs;
            MouseDblClickValText.Text = $"{_mouseConfig.DoubleClickSpeedMs} ms";
            MouseFireSlider.Value = _mouseConfig.RapidFireIntervalMs;
            MouseFireValText.Text = $"{_mouseConfig.RapidFireIntervalMs} ms";

            MouseLedBrightSlider.Value = _mouseConfig.LedBrightness;
            MouseLedBrightText.Text = _mouseConfig.LedBrightness.ToString();
            MouseLedSpeedSlider.Value = _mouseConfig.LedSpeed;
            MouseLedSpeedText.Text = _mouseConfig.LedSpeed.ToString();
            MouseLedDirectionCombo.SelectedIndex = Math.Clamp(_mouseConfig.LedDirection, 0, 4);

            var modeItem = EvoFoxCatalog.LightingModes.FirstOrDefault(m => m.ModeId == _mouseConfig.LedModeId) ?? EvoFoxCatalog.LightingModes[0];
            MouseLedModeCombo.SelectedItem = modeItem;
            MouseLedModeDesc.Text = modeItem.Description;

            RefreshMouseDpiList();
            RefreshMouseButtonEditor(MouseCanvas.SelectedButtonIndex);
            RefreshMouseMacroList();
            UpdateOverviewSummaries();
            _suppressUi = false;
        }

        private void RefreshMouseDpiList()
        {
            _dpiRows.Clear();
            foreach (var d in _mouseConfig.DpiStages)
            {
                _dpiRows.Add(new DpiStageRowVm
                {
                    StageIndex = d.StageIndex,
                    Enabled = d.Enabled,
                    DpiValue = d.DpiValue,
                    ColorBrush = new SolidColorBrush(Color.FromRgb(d.IndicatorColor.R, d.IndicatorColor.G, d.IndicatorColor.B)),
                    IsActive = d.StageIndex == _mouseConfig.ActiveDpiStage
                });
            }
            MouseDpiStagesList.ItemsSource = _dpiRows;
            if (_mouseConfig.ActiveDpiStage >= 0 && _mouseConfig.ActiveDpiStage < _mouseConfig.DpiStages.Count)
            {
                MouseCanvas.PreviewRgbColor = _mouseConfig.DpiStages[_mouseConfig.ActiveDpiStage].IndicatorColor;
                MouseCanvas.InvalidateVisual();
            }
        }

        private void MouseSubTab_Checked(object sender, RoutedEventArgs e)
        {
            if (MouseDpiPanel == null) return;
            if (sender is not RadioButton rb || rb.Tag is not string tag) return;
            MouseDpiPanel.Visibility = tag == "Dpi" ? Visibility.Visible : Visibility.Collapsed;
            MouseButtonsPanel.Visibility = tag == "Buttons" ? Visibility.Visible : Visibility.Collapsed;
            MouseRgbPanel.Visibility = tag == "Rgb" ? Visibility.Visible : Visibility.Collapsed;
            MouseMacroPanel.Visibility = tag == "Macros" ? Visibility.Visible : Visibility.Collapsed;
            MouseDiagPanel.Visibility = tag == "Diag" ? Visibility.Visible : Visibility.Collapsed;
        }

        private void MouseSlotCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressUi || MouseSlotCombo.SelectedIndex < 0) return;
            _mouseConfig.ActiveProfileSlot = MouseSlotCombo.SelectedIndex;
            _storage.SaveMouseConfig(_mouseConfig);
        }

        private async void MousePolling_Checked(object sender, RoutedEventArgs e)
        {
            if (_suppressUi || sender is not RadioButton rb || !int.TryParse(rb.Tag?.ToString(), out int idx)) return;
            _mouseConfig.PollingRateIndex = idx;
            _storage.SaveMouseConfig(_mouseConfig);
            UpdateOverviewSummaries();
            if (_settings.AutoApplyChanges) await _evofox.ApplyPollingRateAsync(idx);
        }

        private void MouseDpiStage_Changed(object sender, RoutedEventArgs e)
        {
            if (_suppressUi) return;
            foreach (var row in _dpiRows)
            {
                if (row.StageIndex < _mouseConfig.DpiStages.Count)
                    _mouseConfig.DpiStages[row.StageIndex].Enabled = row.Enabled;
            }
            _storage.SaveMouseConfig(_mouseConfig);
        }

        private void MouseDpiValue_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressUi) return;
            foreach (var row in _dpiRows)
            {
                if (row.StageIndex < _mouseConfig.DpiStages.Count)
                    _mouseConfig.DpiStages[row.StageIndex].DpiValue = row.DpiValue;
            }
            _storage.SaveMouseConfig(_mouseConfig);
            UpdateOverviewSummaries();
        }

        private async void MouseSetActiveDpi_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || !int.TryParse(btn.Tag?.ToString(), out int stageIdx)) return;
            _mouseConfig.ActiveDpiStage = Math.Clamp(stageIdx, 0, _mouseConfig.DpiStages.Count - 1);
            _storage.SaveMouseConfig(_mouseConfig);
            RefreshMouseDpiList();
            UpdateOverviewSummaries();
            int enabledCount = Math.Max(1, _mouseConfig.DpiStages.Count(d => d.Enabled));
            int dpi = _mouseConfig.DpiStages[_mouseConfig.ActiveDpiStage].DpiValue;
            if (_settings.AutoApplyChanges) await _evofox.ApplyDpiAsync(_mouseConfig.ActiveDpiStage, enabledCount, dpi);
        }

        private void MousePerfSlider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_suppressUi) return;
            _mouseConfig.MouseSensitivity = (int)MouseSensSlider.Value;
            _mouseConfig.ScrollSpeed = (int)MouseScrollSlider.Value;
            _mouseConfig.DoubleClickSpeedMs = (int)MouseDblClickSlider.Value;
            _mouseConfig.RapidFireIntervalMs = (int)MouseFireSlider.Value;
            MouseSensValText.Text = _mouseConfig.MouseSensitivity.ToString();
            MouseScrollValText.Text = _mouseConfig.ScrollSpeed.ToString();
            MouseDblClickValText.Text = $"{_mouseConfig.DoubleClickSpeedMs} ms";
            MouseFireValText.Text = $"{_mouseConfig.RapidFireIntervalMs} ms";
            _storage.SaveMouseConfig(_mouseConfig);
        }

        private void OnMouseCanvasButtonSelected(int btnIdx)
        {
            RefreshMouseButtonEditor(btnIdx);
        }

        private void RefreshMouseButtonEditor(int btnIdx)
        {
            var btn = _mouseConfig.Buttons.FirstOrDefault(b => b.ButtonIndex == btnIdx) ?? _mouseConfig.Buttons[0];
            MouseSelectedBtnBanner.Text = $"Selected: K{btn.ButtonIndex} — {btn.PhysicalLabel}";
            MouseButtonEditHeader.Text = $"Editing K{btn.ButtonIndex} — {btn.PhysicalLabel}";
            _suppressUi = true;
            MouseButtonActionCombo.SelectedItem = EvoFoxCatalog.ButtonActions.FirstOrDefault(a => a.Code == btn.ActionCode) ?? EvoFoxCatalog.ButtonActions[0];
            MouseButtonReactiveCheck.IsChecked = btn.ReactiveLedEnabled;
            _suppressUi = false;
        }

        private async void MouseButtonActionCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressUi || MouseButtonActionCombo.SelectedItem is not MouseButtonActionDefinition action) return;
            var btn = _mouseConfig.Buttons.FirstOrDefault(b => b.ButtonIndex == MouseCanvas.SelectedButtonIndex);
            if (btn == null) return;

            if (btn.ActionCode == 1 && action.Code != 1 && _mouseConfig.Buttons.Count(b => b.ActionCode == 1) <= 1)
            {
                MessageBox.Show("At least one mouse button must remain assigned to Left Click.", "Dragon Hub", MessageBoxButton.OK, MessageBoxImage.Warning);
                RefreshMouseButtonEditor(btn.ButtonIndex);
                return;
            }

            btn.ActionCode = action.Code;
            _storage.SaveMouseConfig(_mouseConfig);
            if (_settings.AutoApplyChanges) await _evofox.ApplyButtonMappingAsync(btn.ButtonIndex, action.Code);
        }

        private void MouseButtonReactive_Changed(object sender, RoutedEventArgs e)
        {
            if (_suppressUi) return;
            var btn = _mouseConfig.Buttons.FirstOrDefault(b => b.ButtonIndex == MouseCanvas.SelectedButtonIndex);
            if (btn != null)
            {
                btn.ReactiveLedEnabled = MouseButtonReactiveCheck.IsChecked == true;
                _storage.SaveMouseConfig(_mouseConfig);
            }
        }

        private void MouseRestoreButtons_Click(object sender, RoutedEventArgs e)
        {
            _mouseConfig.Buttons = EvoFoxConfiguration.CreateDefaultButtons();
            _storage.SaveMouseConfig(_mouseConfig);
            RefreshMouseButtonEditor(MouseCanvas.SelectedButtonIndex);
        }

        private async void MouseLedModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressUi || MouseLedModeCombo.SelectedItem is not EvoFoxLightingModeInfo mode) return;
            _mouseConfig.LedModeId = mode.ModeId;
            MouseLedModeDesc.Text = mode.Description;
            _storage.SaveMouseConfig(_mouseConfig);
            UpdateOverviewSummaries();
            if (_settings.AutoApplyChanges) await _evofox.ApplyLedModeAsync(mode.ModeId);
        }

        private void MouseLedSlider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_suppressUi) return;
            _mouseConfig.LedBrightness = (int)MouseLedBrightSlider.Value;
            _mouseConfig.LedSpeed = (int)MouseLedSpeedSlider.Value;
            MouseLedBrightText.Text = _mouseConfig.LedBrightness.ToString();
            MouseLedSpeedText.Text = _mouseConfig.LedSpeed.ToString();
            _storage.SaveMouseConfig(_mouseConfig);
        }

        private void MouseLedDirectionCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressUi || MouseLedDirectionCombo.SelectedIndex < 0) return;
            _mouseConfig.LedDirection = MouseLedDirectionCombo.SelectedIndex;
            _storage.SaveMouseConfig(_mouseConfig);
        }

        private void RefreshMouseMacroList()
        {
            MouseMacroListBox.ItemsSource = null;
            MouseMacroListBox.ItemsSource = _mouseConfig.Macros;
            MouseMacroListBox.DisplayMemberPath = "Name";
        }

        private void MouseMacroListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (MouseMacroListBox.SelectedItem is not MouseMacroDefinition m)
            {
                MouseMacroStepsList.ItemsSource = null;
                return;
            }
            MouseMacroStepsList.ItemsSource = m.Steps.Select(s => $"{(s.IsKeyDown ? "DOWN" : "UP")} {s.KeyName} ({s.DelayMs} ms)").ToList();
        }

        private void MouseMacroNew_Click(object sender, RoutedEventArgs e)
        {
            var m = new MouseMacroDefinition { Name = $"Macro {_mouseConfig.Macros.Count + 1}" };
            _mouseConfig.Macros.Add(m);
            _storage.SaveMouseConfig(_mouseConfig);
            RefreshMouseMacroList();
            MouseMacroListBox.SelectedItem = m;
        }

        private void MouseMacroDelete_Click(object sender, RoutedEventArgs e)
        {
            if (MouseMacroListBox.SelectedItem is not MouseMacroDefinition m) return;
            _mouseConfig.Macros.Remove(m);
            _storage.SaveMouseConfig(_mouseConfig);
            RefreshMouseMacroList();
        }

        private void MouseMacroAddStep_Click(object sender, RoutedEventArgs e)
        {
            if (MouseMacroListBox.SelectedItem is not MouseMacroDefinition m) return;
            string key = string.IsNullOrWhiteSpace(MouseMacroKeyBox.Text) ? "A" : MouseMacroKeyBox.Text.Trim().ToUpperInvariant();
            if (!int.TryParse(MouseMacroDelayBox.Text, out int delay)) delay = 25;
            m.Steps.Add(new MouseMacroStep { KeyName = key, IsKeyDown = true, DelayMs = Math.Clamp(delay, 5, 5000) });
            m.Steps.Add(new MouseMacroStep { KeyName = key, IsKeyDown = false, DelayMs = Math.Clamp(delay, 5, 5000) });
            _storage.SaveMouseConfig(_mouseConfig);
            MouseMacroListBox_SelectionChanged(this, null!);
        }

        private async void MouseMacroAssign_Click(object sender, RoutedEventArgs e)
        {
            if (MouseMacroListBox.SelectedItem is not MouseMacroDefinition m) return;
            var btn = _mouseConfig.Buttons.FirstOrDefault(b => b.ButtonIndex == MouseCanvas.SelectedButtonIndex);
            if (btn == null) return;
            btn.ActionCode = 9;
            btn.AssignedMacroId = m.Id;
            _storage.SaveMouseConfig(_mouseConfig);
            RefreshMouseButtonEditor(btn.ButtonIndex);
            if (_settings.AutoApplyChanges) await _evofox.ApplyButtonMappingAsync(btn.ButtonIndex, 9);
        }

        private async void MouseApplyAll_Click(object sender, RoutedEventArgs e)
        {
            bool ok = await _evofox.ApplyConfigurationAsync(_mouseConfig);
            SetFooter(ok ? "Applied configuration to EvoFox Blaze." : "Failed to apply configuration to EvoFox Blaze.");
        }

        // --- Unified Profiles ---
        private void RefreshProfilesUi()
        {
            ProfilesListBox.ItemsSource = null;
            ProfilesListBox.ItemsSource = _profiles;
            ProfilesListBox.DisplayMemberPath = "Name";

            OverviewProfileCombo.ItemsSource = null;
            OverviewProfileCombo.ItemsSource = _profiles;
            OverviewProfileCombo.DisplayMemberPath = "Name";
            if (_profiles.Count > 0 && OverviewProfileCombo.SelectedIndex < 0)
                OverviewProfileCombo.SelectedIndex = 0;

            var active = _profiles.FirstOrDefault(p => p.Id == _settings.ActiveCombinedProfileId);
            RailActiveProfileText.Text = active?.Name ?? "Default (Unsaved)";
        }

        private void ProfilesListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ProfilesListBox.SelectedItem is not CombinedProfileData p) return;
            ProfileDetailTitle.Text = p.Name;
            ProfileDetailScope.Text = $"Scope: {p.Scope} · Modified {p.ModifiedUtc.ToLocalTime():g}";
        }

        private void ProfileNewCombined_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new TextPromptDialog("New Dragon Hub Profile", "Enter a profile name:", $"Profile {_profiles.Count + 1}") { Owner = this };
            if (dlg.ShowDialog() != true || string.IsNullOrWhiteSpace(dlg.InputText)) return;

            var profile = new CombinedProfileData
            {
                Name = dlg.InputText.Trim(),
                Scope = ProfileScope.Combined,
                KeyboardConfig = BuildKeyboardUserProfile(dlg.InputText.Trim()),
                MouseConfig = _mouseConfig.Clone()
            };
            _storage.SaveProfile(profile);
            _profiles = _storage.LoadProfiles().ToList();
            RefreshProfilesUi();
            ProfilesListBox.SelectedItem = _profiles.FirstOrDefault(x => x.Id == profile.Id);
        }

        private void ProfileDuplicate_Click(object sender, RoutedEventArgs e)
        {
            if (ProfilesListBox.SelectedItem is not CombinedProfileData p) return;
            _storage.DuplicateProfile(p, $"{p.Name} (Copy)");
            _profiles = _storage.LoadProfiles().ToList();
            RefreshProfilesUi();
        }

        private void ProfileRename_Click(object sender, RoutedEventArgs e)
        {
            if (ProfilesListBox.SelectedItem is not CombinedProfileData p) return;
            var dlg = new TextPromptDialog("Rename Profile", "Enter new name:", p.Name) { Owner = this };
            if (dlg.ShowDialog() != true || string.IsNullOrWhiteSpace(dlg.InputText)) return;
            p.Name = dlg.InputText.Trim();
            _storage.SaveProfile(p);
            _profiles = _storage.LoadProfiles().ToList();
            RefreshProfilesUi();
        }

        private void ProfileDelete_Click(object sender, RoutedEventArgs e)
        {
            if (ProfilesListBox.SelectedItem is not CombinedProfileData p) return;
            _storage.DeleteProfile(p.Id);
            _profiles = _storage.LoadProfiles().ToList();
            RefreshProfilesUi();
        }

        private void ProfileImport_Click(object sender, RoutedEventArgs e)
        {
            var ofd = new OpenFileDialog { Filter = "Dragon Hub Profile (*.json)|*.json" };
            if (ofd.ShowDialog() == true)
            {
                _storage.ImportProfile(ofd.FileName);
                _profiles = _storage.LoadProfiles().ToList();
                RefreshProfilesUi();
            }
        }

        private void ProfileExport_Click(object sender, RoutedEventArgs e)
        {
            if (ProfilesListBox.SelectedItem is not CombinedProfileData p) return;
            var sfd = new SaveFileDialog { Filter = "Dragon Hub Profile (*.json)|*.json", FileName = $"{p.Name}.json" };
            if (sfd.ShowDialog() == true)
                _storage.ExportProfile(p, sfd.FileName);
        }

        private void ProfileSaveCurrent_Click(object sender, RoutedEventArgs e)
        {
            if (ProfilesListBox.SelectedItem is not CombinedProfileData p) return;
            p.KeyboardConfig = BuildKeyboardUserProfile(p.Name);
            p.MouseConfig = _mouseConfig.Clone();
            _storage.SaveProfile(p);
            ProfilesListBox_SelectionChanged(this, null!);
            SetFooter($"Saved current Keyboard & Mouse state to '{p.Name}'.");
        }

        private async void ProfileActivate_Click(object sender, RoutedEventArgs e)
        {
            if (ProfilesListBox.SelectedItem is CombinedProfileData p)
                await ActivateCombinedProfileAsync(p);
        }

        private async void OverviewApplyProfile_Click(object sender, RoutedEventArgs e)
        {
            if (OverviewProfileCombo.SelectedItem is CombinedProfileData p)
                await ActivateCombinedProfileAsync(p);
        }

        private async Task ActivateCombinedProfileAsync(CombinedProfileData p)
        {
            _settings.ActiveCombinedProfileId = p.Id;
            _storage.SaveSettings(_settings);
            RailActiveProfileText.Text = p.Name;

            if (p.KeyboardConfig != null)
            {
                _kbdConfig.ActivePresetId = p.KeyboardConfig.ActivePresetId;
                _kbdConfig.HardwareModeId = p.KeyboardConfig.HardwareModeId;
                _kbdConfig.Brightness = p.KeyboardConfig.Brightness;
                _kbdConfig.Speed = p.KeyboardConfig.Speed;
                _kbdConfig.DirectionLeft = p.KeyboardConfig.DirectionLeft;
                _kbdConfig.Colorful = p.KeyboardConfig.Colorful;
                _kbdConfig.PrimaryColor = RgbColor.TryParseHex(p.KeyboardConfig.PrimaryColorHex, out var pc) ? pc : RgbColor.RedragonRed;
                _kbdConfig.UsbReportRateIndex = p.KeyboardConfig.UsbReportRateIndex;
                SyncKeyboardUiFromConfig();
                await _k630.Coordinator.ApplyConfigurationAsync(_kbdConfig, _kbdConfig.HardwareModeId == 20);
            }

            if (p.MouseConfig != null)
            {
                _mouseConfig = p.MouseConfig.Clone();
                _storage.SaveMouseConfig(_mouseConfig);
                SyncMouseUiFromConfig();
                await _evofox.ApplyConfigurationAsync(_mouseConfig);
            }
            SetFooter($"Activated profile '{p.Name}'.");
        }

        private UserProfileData BuildKeyboardUserProfile(string name)
        {
            var data = new UserProfileData
            {
                Name = name,
                LinkedHardwareSlot = _kbdConfig.ActiveProfileSlot,
                ActivePresetId = _kbdConfig.ActivePresetId,
                HardwareModeId = _kbdConfig.HardwareModeId,
                Brightness = _kbdConfig.Brightness,
                Speed = _kbdConfig.Speed,
                DirectionLeft = _kbdConfig.DirectionLeft,
                Colorful = _kbdConfig.Colorful,
                PrimaryColorHex = _kbdConfig.PrimaryColor.ToHex(),
                SecondaryColorHex = _kbdConfig.SecondaryColor.ToHex(),
                UsbReportRateIndex = _kbdConfig.UsbReportRateIndex
            };
            foreach (var kv in _kbdConfig.PerKeyColors)
                data.KeyColorsHex[kv.Key] = kv.Value.ToHex();
            return data;
        }

        // --- Settings ---
        private void SettingTheme_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressUi) return;
            if (SetThemeModeCombo.SelectedItem is ComboBoxItem tm && tm.Tag is string mode)
                _settings.ThemeMode = mode;
            if (SetAccentCombo.SelectedItem is ComboBoxItem ac && ac.Tag is string acc)
                _settings.AccentTheme = acc;
            ApplyTheme(_settings.ThemeMode, _settings.AccentTheme);
            _storage.SaveSettings(_settings);
        }

        private void SettingCheck_Changed(object sender, RoutedEventArgs e)
        {
            if (_suppressUi) return;
            _settings.AutoApplyChanges = SetAutoApplyCheck.IsChecked == true;
            _settings.AutoReconnect = SetAutoReconnectCheck.IsChecked == true;
            _settings.UseSimulationWhenDisconnected = SetSimFallbackCheck.IsChecked == true;
            _settings.ForceSimulationMode = SetForceSimCheck.IsChecked == true;
            _settings.ShowFnLegends = SetFnLegendsCheck.IsChecked == true;
            KeyboardCanvas.ShowFnLegends = _settings.ShowFnLegends;

            _k630.ConfigureSimulationPolicy(_settings.ForceSimulationMode, _settings.UseSimulationWhenDisconnected);
            _evofox.ConfigureSimulationPolicy(_settings.ForceSimulationMode, _settings.UseSimulationWhenDisconnected);
            _storage.SaveSettings(_settings);
        }

        private void OpenStorageFolder_Click(object sender, RoutedEventArgs e)
        {
            Process.Start(new ProcessStartInfo("explorer.exe", _storage.BaseDirectory) { UseShellExecute = true });
        }

        private void ResetPreferences_Click(object sender, RoutedEventArgs e)
        {
            _storage.ResetAllPreferences();
            _settings = new DragonHubSettings();
            _mouseConfig = new EvoFoxConfiguration();
            LoadState();
            SetFooter("Dragon Hub preferences reset.");
        }

        private void UpdateOverviewSummaries()
        {
            var preset = PresetCatalog.AllFactoryPresets.FirstOrDefault(p => p.Id == _kbdConfig.ActivePresetId);
            OverviewK630Mode.Text = preset?.Name ?? $"Mode {_kbdConfig.HardwareModeId}";
            int[] rates = { 125, 250, 500, 1000 };
            OverviewK630Rate.Text = $"{rates[Math.Clamp(_kbdConfig.UsbReportRateIndex, 0, 3)]} Hz";
            OverviewK630Slot.Text = $"Profile {_kbdConfig.ActiveProfileSlot + 1}";

            int dpiIdx = Math.Clamp(_mouseConfig.ActiveDpiStage, 0, _mouseConfig.DpiStages.Count - 1);
            OverviewMouseDpi.Text = $"Stage {dpiIdx + 1} · {_mouseConfig.DpiStages[dpiIdx].DpiValue} DPI";
            OverviewMouseRate.Text = $"{EvoFoxCatalog.SupportedPollingRatesHz[Math.Clamp(_mouseConfig.PollingRateIndex, 0, 3)]} Hz";
            var mLed = EvoFoxCatalog.LightingModes.FirstOrDefault(m => m.ModeId == _mouseConfig.LedModeId);
            OverviewMouseLed.Text = mLed?.Name ?? $"Mode {_mouseConfig.LedModeId}";
        }

        private void LoadSystemInputSettings()
        {
            int mSpeed = SystemInputNative.GetMouseSpeed();
            int scroll = SystemInputNative.GetWheelScrollLines();
            int dbl = (int)Math.Clamp((long)SystemInputNative.GetDoubleClickTime(), 150, 900);
            int kSpeed = SystemInputNative.GetKeyboardSpeed();

            SysMouseSpeedSlider.Value = mSpeed;
            SysMouseSpeedVal.Text = mSpeed.ToString();
            SysScrollLinesSlider.Value = scroll;
            SysScrollLinesVal.Text = scroll.ToString();
            SysDblClickSlider.Value = dbl;
            SysDblClickVal.Text = $"{dbl} ms";
            SysKbdSpeedSlider.Value = kSpeed;
            SysKbdSpeedVal.Text = kSpeed.ToString();
        }

        private void SysInputSlider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_suppressUi || SysMouseSpeedVal == null) return;
            SysMouseSpeedVal.Text = ((int)SysMouseSpeedSlider.Value).ToString();
            SysScrollLinesVal.Text = ((int)SysScrollLinesSlider.Value).ToString();
            SysDblClickVal.Text = $"{(int)SysDblClickSlider.Value} ms";
            SysKbdSpeedVal.Text = ((int)SysKbdSpeedSlider.Value).ToString();
        }

        private void SysApplyInput_Click(object sender, RoutedEventArgs e)
        {
            SystemInputNative.SetMouseSpeed((int)SysMouseSpeedSlider.Value);
            SystemInputNative.SetWheelScrollLines((int)SysScrollLinesSlider.Value);
            SystemInputNative.SetDoubleClickTime((uint)SysDblClickSlider.Value);
            SystemInputNative.SetKeyboardSpeed((int)SysKbdSpeedSlider.Value);
            SetFooter("Applied Windows system keyboard & pointer settings.");
        }

        private void ControllerSlotCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressUi || ControllerSlotCombo.SelectedIndex < 0) return;
            _controllerSlot = ControllerSlotCombo.SelectedIndex;
            PollControllerState();
        }

        private void PollControllerState()
        {
            try
            {
                var info = _cachedControllerInfo;
                int res = XInputNative.XInputGetState((uint)_controllerSlot, out var state);
                bool xinputOk = res == XInputNative.ERROR_SUCCESS;
                var gp = xinputOk ? state.Gamepad : default;
                ControllerCanvas.UpdateState(info.IsConnected || xinputOk, gp, info.Family);

                ControllerStatusText.Text = (info.IsConnected || xinputOk)
                    ? $"Detected: {(info.IsConnected ? info.FamilyLabel : "Xbox")} · {(info.IsConnected ? info.DisplayName : $"Controller (P{_controllerSlot + 1})")}" + (xinputOk ? $" · Packet #{state.dwPacketNumber}" : " (HID Mode)")
                    : $"Slot {_controllerSlot + 1}: Not Connected (Plug in an Xbox or PlayStation controller)";

                // Sticks Circularity & Drift
                LeftStickPlot.UpdateStick(gp.sThumbLX, gp.sThumbLY);
                RightStickPlot.UpdateStick(gp.sThumbRX, gp.sThumbRY);
                double lx = gp.sThumbLX / 32767.0, ly = gp.sThumbLY / 32767.0;
                double rx = gp.sThumbRX / 32767.0, ry = gp.sThumbRY / 32767.0;
                double lDrift = Math.Sqrt(lx * lx + ly * ly);
                double rDrift = Math.Sqrt(rx * rx + ry * ry);
                ControllerLeftStickCoords.Text = $"Left: {lx:0.00}, {ly:0.00}";
                ControllerRightStickCoords.Text = $"Right: {rx:0.00}, {ry:0.00}";
                ControllerLeftStickMetrics.Text = $"Err: {LeftStickPlot.GetCircularityErrorPercent():0.0}% · Mag: {lDrift:0.000}";
                ControllerRightStickMetrics.Text = $"Err: {RightStickPlot.GetCircularityErrorPercent():0.0}% · Mag: {rDrift:0.000}";
                ControllerStickHealthText.Text = (lDrift < 0.15 && rDrift < 0.15) ? "Centers normally" : "Active deflection";

                // Triggers Travel
                int ltPct = (int)Math.Round(gp.bLeftTrigger / 255.0 * 100);
                int rtPct = (int)Math.Round(gp.bRightTrigger / 255.0 * 100);
                if (ltPct > _ltPeakPct) _ltPeakPct = ltPct;
                if (rtPct > _rtPeakPct) _rtPeakPct = rtPct;
                ControllerLtBar.Value = ltPct;
                ControllerRtBar.Value = rtPct;
                ControllerLtText.Text = $"LT · Left Trigger: {ltPct}%";
                ControllerRtText.Text = $"RT · Right Trigger: {rtPct}%";
                ControllerLtPeakText.Text = $"Peak: {_ltPeakPct}%";
                ControllerRtPeakText.Text = $"Peak: {_rtPeakPct}%";
                ControllerTriggerBadge.Text = (_ltPeakPct >= 95 && _rtPeakPct >= 95) ? "Full travel" : ((_ltPeakPct > 0 || _rtPeakPct > 0) ? "Partial travel" : "Not tested");

                // Raw Data
                ControllerRawAxesText.Text = $"A0: {lx:0.0000}  A1: {ly:0.0000}  A2: {rx:0.0000}  A3: {ry:0.0000}";
                ControllerRawBtnsText.Text = $"Buttons: 0x{gp.wButtons:X4} | LT: {gp.bLeftTrigger} | RT: {gp.bRightTrigger}";

                // Tested Buttons Checklist (16 inputs: A,B,X,Y,LB,RB,LT,RT,View,Menu,L3,R3,Up,Down,Left,Right)
                var b = (XInputNative.GamepadButtons)gp.wButtons;
                bool[] activeStates =
                {
                    b.HasFlag(XInputNative.GamepadButtons.A),
                    b.HasFlag(XInputNative.GamepadButtons.B),
                    b.HasFlag(XInputNative.GamepadButtons.X),
                    b.HasFlag(XInputNative.GamepadButtons.Y),
                    b.HasFlag(XInputNative.GamepadButtons.LeftShoulder),
                    b.HasFlag(XInputNative.GamepadButtons.RightShoulder),
                    ltPct > 10,
                    rtPct > 10,
                    b.HasFlag(XInputNative.GamepadButtons.Back),
                    b.HasFlag(XInputNative.GamepadButtons.Start),
                    b.HasFlag(XInputNative.GamepadButtons.LeftThumb),
                    b.HasFlag(XInputNative.GamepadButtons.RightThumb),
                    b.HasFlag(XInputNative.GamepadButtons.DPadUp),
                    b.HasFlag(XInputNative.GamepadButtons.DPadDown),
                    b.HasFlag(XInputNative.GamepadButtons.DPadLeft),
                    b.HasFlag(XInputNative.GamepadButtons.DPadRight)
                };
                for (int i = 0; i < activeStates.Length; i++)
                {
                    if (activeStates[i]) _testedControllerButtons.Add(i);
                }

                bool isPs = info.Family == ControllerFamily.PlayStation;
                string[] labels = isPs
                    ? new[] { "✕", "○", "□", "△", "L1", "R1", "L2", "R2", "SH", "OP", "L3", "R3", "↑", "↓", "←", "→" }
                    : new[] { "A", "B", "X", "Y", "LB", "RB", "LT", "RT", "View", "Menu", "L3", "R3", "↑", "↓", "←", "→" };

                var list = new List<ControllerButtonBadgeVm>(16);
                var testedBg = new SolidColorBrush(Color.FromRgb(46, 160, 67));
                var idleBg = TryFindResource("BgElevatedBrush") as Brush ?? Brushes.Transparent;
                var idleFg = TryFindResource("TextSecondaryBrush") as Brush ?? Brushes.Gray;
                for (int i = 0; i < 16; i++)
                {
                    bool tested = _testedControllerButtons.Contains(i);
                    list.Add(new ControllerButtonBadgeVm
                    {
                        Label = labels[i],
                        BadgeBg = tested ? testedBg : idleBg,
                        BadgeFg = tested ? Brushes.White : idleFg
                    });
                }
                ControllerChecklistItems.ItemsSource = list;
                ControllerTestedCountText.Text = $"{_testedControllerButtons.Count} / 16";
            }
            catch
            {
                ControllerStatusText.Text = "Controller detection unavailable on this system.";
            }
        }

        private void ControllerResetTest_Click(object sender, RoutedEventArgs e)
        {
            _testedControllerButtons.Clear();
            _ltPeakPct = 0;
            _rtPeakPct = 0;
            LeftStickPlot.Reset();
            RightStickPlot.Reset();
            PollControllerState();
            SetFooter("Reset controller test telemetry.");
        }

        private async void ControllerBurstRumble_Click(object sender, RoutedEventArgs e)
        {
            var vibOn = new XInputNative.XINPUT_VIBRATION { wLeftMotorSpeed = 52000, wRightMotorSpeed = 52000 };
            var vibOff = new XInputNative.XINPUT_VIBRATION { wLeftMotorSpeed = 0, wRightMotorSpeed = 0 };
            XInputNative.XInputSetState((uint)_controllerSlot, ref vibOn);
            await Task.Delay(280);
            XInputNative.XInputSetState((uint)_controllerSlot, ref vibOff);
        }

        private async void ControllerPulseRumble_Click(object sender, RoutedEventArgs e)
        {
            var vibOn = new XInputNative.XINPUT_VIBRATION { wLeftMotorSpeed = 35000, wRightMotorSpeed = 48000 };
            var vibOff = new XInputNative.XINPUT_VIBRATION { wLeftMotorSpeed = 0, wRightMotorSpeed = 0 };
            for (int i = 0; i < 3; i++)
            {
                XInputNative.XInputSetState((uint)_controllerSlot, ref vibOn);
                await Task.Delay(140);
                XInputNative.XInputSetState((uint)_controllerSlot, ref vibOff);
                await Task.Delay(110);
            }
        }

        private void ControllerRumbleSlider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_suppressUi || ControllerLeftRumbleVal == null || ControllerRightRumbleVal == null) return;
            ControllerLeftRumbleVal.Text = $"{(int)ControllerLeftRumbleSlider.Value}%";
            ControllerRightRumbleVal.Text = $"{(int)ControllerRightRumbleSlider.Value}%";
        }

        private void ControllerTestLeftRumble_Click(object sender, RoutedEventArgs e)
        {
            ushort left = (ushort)Math.Clamp((int)(ControllerLeftRumbleSlider.Value / 100.0 * 65535), 0, 65535);
            var vib = new XInputNative.XINPUT_VIBRATION { wLeftMotorSpeed = left, wRightMotorSpeed = 0 };
            XInputNative.XInputSetState((uint)_controllerSlot, ref vib);
            SetFooter($"Testing Left Motor ({(int)ControllerLeftRumbleSlider.Value}%) on Slot {_controllerSlot + 1}.");
        }

        private void ControllerTestRightRumble_Click(object sender, RoutedEventArgs e)
        {
            ushort right = (ushort)Math.Clamp((int)(ControllerRightRumbleSlider.Value / 100.0 * 65535), 0, 65535);
            var vib = new XInputNative.XINPUT_VIBRATION { wLeftMotorSpeed = 0, wRightMotorSpeed = right };
            XInputNative.XInputSetState((uint)_controllerSlot, ref vib);
            SetFooter($"Testing Right Motor ({(int)ControllerRightRumbleSlider.Value}%) on Slot {_controllerSlot + 1}.");
        }

        private void ControllerTestRumble_Click(object sender, RoutedEventArgs e)
        {
            ushort left = (ushort)Math.Clamp((int)(ControllerLeftRumbleSlider.Value / 100.0 * 65535), 0, 65535);
            ushort right = (ushort)Math.Clamp((int)(ControllerRightRumbleSlider.Value / 100.0 * 65535), 0, 65535);
            var vib = new XInputNative.XINPUT_VIBRATION { wLeftMotorSpeed = left, wRightMotorSpeed = right };
            XInputNative.XInputSetState((uint)_controllerSlot, ref vib);
            SetFooter($"Testing Both Motors (L:{(int)ControllerLeftRumbleSlider.Value}% R:{(int)ControllerRightRumbleSlider.Value}%) on Slot {_controllerSlot + 1}.");
        }

        private void ControllerStopRumble_Click(object sender, RoutedEventArgs e)
        {
            var vib = new XInputNative.XINPUT_VIBRATION { wLeftMotorSpeed = 0, wRightMotorSpeed = 0 };
            XInputNative.XInputSetState((uint)_controllerSlot, ref vib);
            SetFooter($"Stopped rumble on Slot {_controllerSlot + 1}.");
        }

        private void AppendBoxLine(TextBox box, string line)
        {
            box.AppendText(line + Environment.NewLine);
            box.ScrollToEnd();
        }

        private void SetFooter(string msg) => FooterStatusText.Text = msg;
    }
}
