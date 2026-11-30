using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using RedDragon.App.Controls;
using RedDragon.App.Dialogs;
using RedDragon.App.Services;
using RedDragon.Core.Models;
using RedDragon.Core.Services;
using RedDragon.Hardware;

namespace RedDragon.App
{
    public partial class MainWindow : Window
    {
        private const int WM_DEVICECHANGE = 0x0219;
        private const int DBT_DEVNODES_CHANGED = 0x0007;

        private readonly StorageService _storage = new();
        private readonly DeviceCoordinator _device = new();
        private readonly UndoRedoManager _undoRedo = new();
        private readonly SoftwareEffectEngine _effectEngine = new();
        private readonly KeyboardHookService _keyboardHook = new();

        private readonly Stopwatch _animClock = Stopwatch.StartNew();
        private readonly DispatcherTimer _animTimer = new();
        private readonly DispatcherTimer _autoApplyTimer = new();
        private readonly DispatcherTimer _statusClearTimer = new();

        private AppSettings _settings = new();
        private LightingConfiguration _config = new();
        private List<CustomPresetData> _customPresets = new();
        private List<UserProfileData> _profiles = new();
        private List<ComboPresetEntry> _studioComboEntries = new();

        private string _activePresetFilter = "All";
        private bool _suppressUiEvents;
        private bool _pendingWritePerKey;
        private bool _isSendingToHardware;
        private volatile bool _isClosing;
        private double _lastStreamSentSec;

        private sealed class ComboPresetEntry
        {
            public string Id { get; init; } = string.Empty;
            public string DisplayName { get; init; } = string.Empty;
            public PresetDefinition Definition { get; init; } = null!;
            public CustomPresetData? CustomData { get; init; }
            public override string ToString() => DisplayName;
        }

        public MainWindow()
        {
            InitializeComponent();
            RegisterCommands();
            WireEvents();
            LoadPersistedState();
            SetupTimers();

            Loaded += MainWindow_Loaded;
            Closing += MainWindow_Closing;
        }

        private void RegisterCommands()
        {
            CommandBindings.Add(new CommandBinding(ApplicationCommands.Undo, (_, _) => Undo_Click(this, new RoutedEventArgs())));
            CommandBindings.Add(new CommandBinding(ApplicationCommands.Redo, (_, _) => Redo_Click(this, new RoutedEventArgs())));
            CommandBindings.Add(new CommandBinding(ApplicationCommands.SelectAll, (_, _) => KeyboardCanvas.SelectAll()));
        }

        private void WireEvents()
        {
            _device.DiagnosticsChanged += diag => Dispatcher.InvokeAsync(() => OnDiagnosticsChanged(diag));
            _device.LogAdded += line => Dispatcher.InvokeAsync(() => AppendLogLine(line));

            _undoRedo.StateChanged += () => Dispatcher.InvokeAsync(UpdateUndoRedoButtons);

            KeyboardCanvas.SelectionChanged += OnCanvasSelectionChanged;
            KeyboardCanvas.KeyPainted += OnCanvasKeyPainted;
            KeyboardCanvas.PaintStrokeCompleted += OnCanvasPaintStrokeCompleted;
            KeyboardCanvas.KeyClickedInPreview += keyId => _effectEngine.TriggerKeyImpulseById(keyId, _animClock.Elapsed.TotalSeconds);

            ColorPicker.ColorChanged += OnColorPickerChanged;
            _keyboardHook.KeyPressed += vk => _effectEngine.TriggerKeyImpulse(vk, _animClock.Elapsed.TotalSeconds);
        }

        private void LoadPersistedState()
        {
            _settings = _storage.LoadSettings();
            _customPresets = _storage.LoadCustomPresets();
            _profiles = _storage.LoadProfiles();

            _suppressUiEvents = true;
            PrefAutoApplyCheck.IsChecked = _settings.AutoApplyChanges;
            PrefFnLegendsCheck.IsChecked = _settings.ShowFnLegends;
            PrefSimFallbackCheck.IsChecked = _settings.UseSimulationWhenDisconnected;
            PrefForceSimCheck.IsChecked = _settings.ForceSimulationMode;
            KeyboardCanvas.ShowFnLegends = _settings.ShowFnLegends;

            foreach (ComboBoxItem item in PrefFpsCombo.Items)
            {
                if (item.Tag?.ToString() == _settings.SoftwareEffectFps.ToString())
                {
                    PrefFpsCombo.SelectedItem = item;
                    break;
                }
            }
            if (PrefFpsCombo.SelectedItem == null) PrefFpsCombo.SelectedIndex = 1;
            _suppressUiEvents = false;

            _device.ConfigureSimulationPolicy(_settings.ForceSimulationMode, _settings.UseSimulationWhenDisconnected);
        }

        private void SetupTimers()
        {
            UpdateTimerInterval();
            _animTimer.Tick += AnimTimer_Tick;
            _animTimer.Start();

            _autoApplyTimer.Interval = TimeSpan.FromMilliseconds(95);
            _autoApplyTimer.Tick += async (_, _) =>
            {
                _autoApplyTimer.Stop();
                bool writePerKey = _pendingWritePerKey;
                _pendingWritePerKey = false;
                await RunSafeAsync(() => PushConfigToDeviceAsync(writePerKey), "AutoApplyTimer");
            };

            _statusClearTimer.Interval = TimeSpan.FromSeconds(4);
            _statusClearTimer.Tick += (_, _) =>
            {
                _statusClearTimer.Stop();
                ActionStatusText.Text = string.Empty;
            };
        }

        private void UpdateTimerInterval()
        {
            int fps = Math.Clamp(_settings.SoftwareEffectFps, 5, 30);
            _animTimer.Interval = TimeSpan.FromMilliseconds(1000.0 / fps);
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            await RunSafeAsync(async () =>
            {
                ApplyDarkTitleBar();
                AttachUsbChangeHook();

                RebuildStudioPresetCombo();
                await _device.RefreshConnectionAsync();
                await SyncFromActiveHardwareSlotAsync();
                RebuildPresetsGrid();
                RebuildProfilesList();
            }, "MainWindow_Loaded");
        }

        private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            _isClosing = true;
            _animTimer.Stop();
            _autoApplyTimer.Stop();
            _statusClearTimer.Stop();
            try { _keyboardHook.Dispose(); } catch { }
            try { _storage.SaveSettings(_settings); } catch { }
            try { _device.Dispose(); } catch { }
        }

        private void ApplyDarkTitleBar()
        {
            try
            {
                var hwnd = new WindowInteropHelper(this).Handle;
                int dark = 1;
                DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int));
                int caption = 0x0014110F; // BGR for #0F1114
                DwmSetWindowAttribute(hwnd, 35, ref caption, sizeof(int));
            }
            catch { }
        }

        private void AttachUsbChangeHook()
        {
            var src = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
            src?.AddHook(WndProc);
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (!_isClosing && msg == WM_DEVICECHANGE && wParam.ToInt32() == DBT_DEVNODES_CHANGED && _settings.AutoReconnect)
            {
                _ = Task.Run(async () =>
                {
                    try
                    {
                        if (_isClosing) return;
                        bool wasConnected = _device.IsUsingRealHardware;
                        await _device.OnUsbTopologyChangedAsync();
                        if (!_isClosing && !wasConnected && _device.IsUsingRealHardware && !Dispatcher.HasShutdownStarted)
                        {
                            await Dispatcher.InvokeAsync(() => RunSafeAsync(SyncFromActiveHardwareSlotAsync, "UsbReconnectSync"));
                        }
                    }
                    catch (OperationCanceledException) { }
                    catch (ObjectDisposedException) { }
                    catch (Exception ex)
                    {
                        AppendSafeLog($"[WARN] USB change handler error: {ex.Message}");
                    }
                });
            }
            return IntPtr.Zero;
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        // ==================== DEVICE SYNC & DIAGNOSTICS ====================

        private async Task SyncFromActiveHardwareSlotAsync()
        {
            var hwState = await _device.ReadProfileStateAsync(_config.ActiveProfileSlot);
            if (hwState != null)
            {
                _config.HardwareModeId = hwState.ModeId;
                _config.Brightness = hwState.Brightness;
                _config.Speed = hwState.SpeedUi;
                _config.DirectionLeft = hwState.DirectionLeft;
                _config.Colorful = hwState.Colorful;
                _config.PrimaryColor = hwState.PrimaryColor;
                _config.UsbReportRateIndex = hwState.UsbReportRateIndex;

                foreach (var k in K630Layout.Keys)
                {
                    if (hwState.MatrixRgb.TryGetValue(k.LedIndex, out var c))
                        _config.PerKeyColors[k.Id] = c;
                }

                // Match preset ID to hardware mode
                var match = PresetCatalog.OfficialPresets.FirstOrDefault(p => p.HardwareModeId == hwState.ModeId);
                if (match != null) _config.ActivePresetId = match.Id;
            }
            SyncUiFromConfig();
        }

        private void OnDiagnosticsChanged(DeviceDiagnostics diag)
        {
            if (diag.IsConnected && !diag.IsSimulated)
            {
                RailStatusDot.Fill = (Brush)FindResource("StatusConnectedBrush");
                RailDeviceTitle.Text = diag.ProductName;
                RailDeviceSub.Text = $"USB {diag.VendorId:X4}:{diag.ProductId:X4} · FW {diag.FirmwareVersion:X4}";
                RailReconnectBtn.Visibility = Visibility.Collapsed;
                DisconnectedBanner.Visibility = Visibility.Collapsed;
                ApplyHardwareBtn.IsEnabled = true;

                DiagStateText.Text = "Connected (Hardware Active)";
                DiagStateText.Foreground = (Brush)FindResource("StatusConnectedBrush");
            }
            else if (diag.IsSimulated)
            {
                RailStatusDot.Fill = (Brush)FindResource("StatusSimulatedBrush");
                RailDeviceTitle.Text = "K630 Simulation";
                RailDeviceSub.Text = "Offline Preview Mode";
                RailReconnectBtn.Visibility = _settings.ForceSimulationMode ? Visibility.Collapsed : Visibility.Visible;
                DisconnectedBanner.Visibility = Visibility.Collapsed;
                ApplyHardwareBtn.IsEnabled = true;

                DiagStateText.Text = _settings.ForceSimulationMode ? "Simulation Mode (Forced)" : "Disconnected · Simulation Fallback";
                DiagStateText.Foreground = (Brush)FindResource("StatusSimulatedBrush");
            }
            else
            {
                RailStatusDot.Fill = (Brush)FindResource("StatusDisconnectedBrush");
                RailDeviceTitle.Text = "Redragon K630 RGB";
                RailDeviceSub.Text = "Disconnected";
                RailReconnectBtn.Visibility = Visibility.Visible;
                DisconnectedBanner.Visibility = Visibility.Visible;
                ApplyHardwareBtn.IsEnabled = false;

                DiagStateText.Text = diag.StatusMessage;
                DiagStateText.Foreground = (Brush)FindResource("StatusDisconnectedBrush");
            }

            DiagModelText.Text = string.IsNullOrWhiteSpace(diag.ProductName) ? "Redragon K630 RGB (61-Key)" : $"{diag.ProductName} ({diag.Manufacturer})";
            DiagVidPidText.Text = diag.VendorId > 0 ? $"0x{diag.VendorId:X4} / 0x{diag.ProductId:X4}" : "—";
            DiagFwText.Text = diag.FirmwareVersion > 0 ? $"0x{diag.FirmwareVersion:X4}" : "—";
            DiagUsageText.Text = diag.UsagePage > 0 ? $"UsagePage 0x{diag.UsagePage:X4} / Usage 0x{diag.Usage:X4}" : "—";
            DiagModesText.Text = diag.SupportedFirmwareModes.Count > 0
                ? string.Join(", ", diag.SupportedFirmwareModes)
                : "Unavailable";

            RebuildStudioPresetCombo();
            RebuildPresetsGrid();
            UpdateModeCapabilitiesUi();
        }

        private void AppendLogLine(string line)
        {
            HardwareLogBox.AppendText(line + Environment.NewLine);
            if (HardwareLogBox.Text.Length > 24000)
                HardwareLogBox.Text = HardwareLogBox.Text[^18000..];
            HardwareLogBox.ScrollToEnd();
        }

        // ==================== PRESET RESOLUTION & UI SYNC ====================

        private PresetDefinition GetActivePresetDefinition()
        {
            var custom = _customPresets.FirstOrDefault(p => p.Id == _config.ActivePresetId);
            if (custom != null)
            {
                var baseDef = PresetCatalog.AllFactoryPresets.FirstOrDefault(p => p.Id == custom.BasePresetId)
                              ?? PresetCatalog.OfficialPresets.Last();
                return new PresetDefinition
                {
                    Id = custom.Id,
                    Name = custom.Name,
                    Description = string.IsNullOrWhiteSpace(custom.Description) ? "User custom lighting preset." : custom.Description,
                    Category = PresetCategory.Custom,
                    ExecutionMode = custom.SoftwareKind == SoftwareAnimationKind.None ? EffectExecutionMode.Hardware : EffectExecutionMode.Software,
                    HardwareModeId = custom.HardwareModeId,
                    SoftwareKind = custom.SoftwareKind,
                    SupportsBrightness = baseDef.SupportsBrightness,
                    SupportsSpeed = baseDef.SupportsSpeed,
                    SupportsPrimaryColor = baseDef.SupportsPrimaryColor,
                    SupportsColorfulToggle = baseDef.SupportsColorfulToggle,
                    SupportsDirection = baseDef.SupportsDirection,
                    SupportsPerKeyEditing = custom.HardwareModeId == 20 && custom.SoftwareKind == SoftwareAnimationKind.None,
                    IsReactive = baseDef.IsReactive,
                    DefaultColor = RgbColor.TryParseHex(custom.PrimaryColorHex, out var pc) ? pc : RgbColor.RedragonRed,
                    SecondaryColor = RgbColor.TryParseHex(custom.SecondaryColorHex, out var sc) ? sc : new(0, 180, 255)
                };
            }

            return PresetCatalog.AllFactoryPresets.FirstOrDefault(p => p.Id == _config.ActivePresetId)
                   ?? PresetCatalog.OfficialPresets.Last();
        }

        private void RebuildStudioPresetCombo()
        {
            _suppressUiEvents = true;
            var entries = new List<ComboPresetEntry>();
            var fwModes = _device.CurrentDiagnostics.SupportedFirmwareModes;

            foreach (var p in PresetCatalog.OfficialPresets)
            {
                bool fwOk = p.IsHardwareSupportedOnFirmware(fwModes);
                string tag = p.OfficialOrder == 20 ? "HW · Per-Key" : (fwOk ? $"HW #{p.OfficialOrder}" : $"FW N/A #{p.OfficialOrder}");
                entries.Add(new ComboPresetEntry { Id = p.Id, DisplayName = $"{p.Name} [{tag}]", Definition = p });
            }
            foreach (var p in PresetCatalog.AdditionalPresets)
            {
                string tag = p.ExecutionMode == EffectExecutionMode.Hardware ? "HW" : "Software";
                entries.Add(new ComboPresetEntry { Id = p.Id, DisplayName = $"{p.Name} [{tag}]", Definition = p });
            }
            foreach (var cp in _customPresets)
            {
                entries.Add(new ComboPresetEntry
                {
                    Id = cp.Id,
                    DisplayName = $"{cp.Name} [Custom]",
                    CustomData = cp,
                    Definition = new PresetDefinition { Id = cp.Id, Name = cp.Name, HardwareModeId = cp.HardwareModeId, SoftwareKind = cp.SoftwareKind }
                });
            }

            _studioComboEntries = entries;
            StudioPresetCombo.ItemsSource = _studioComboEntries;
            StudioPresetCombo.SelectedItem = _studioComboEntries.FirstOrDefault(e => e.Id == _config.ActivePresetId)
                                             ?? _studioComboEntries.FirstOrDefault();
            _suppressUiEvents = false;
        }

        private void SyncUiFromConfig()
        {
            _suppressUiEvents = true;

            SlotP1Btn.IsChecked = _config.ActiveProfileSlot == 0;
            SlotP2Btn.IsChecked = _config.ActiveProfileSlot == 1;
            SlotP3Btn.IsChecked = _config.ActiveProfileSlot == 2;
            OnboardSlotSummary.Text = $"Active hardware slot: Profile {_config.ActiveProfileSlot + 1}. Switch slots or read the stored lighting config directly from the K630.";

            Rate125Btn.IsChecked = _config.UsbReportRateIndex == 0;
            Rate250Btn.IsChecked = _config.UsbReportRateIndex == 1;
            Rate500Btn.IsChecked = _config.UsbReportRateIndex == 2;
            Rate1000Btn.IsChecked = _config.UsbReportRateIndex == 3;

            BrightnessSlider.Value = Math.Clamp(_config.Brightness, 0, 4);
            SpeedSlider.Value = Math.Clamp(_config.Speed, 0, 4);
            UpdateSliderLabels();

            DirLeftBtn.IsChecked = _config.DirectionLeft;
            DirRightBtn.IsChecked = !_config.DirectionLeft;
            ColorfulCheck.IsChecked = _config.Colorful;

            ColorPicker.SetColor(_config.PrimaryColor, raiseEvent: false);
            KeyboardCanvas.ActivePaintColor = _config.PrimaryColor;
            KeyboardCanvas.SetDisplayColors(_config.PerKeyColors);

            StudioPresetCombo.SelectedItem = _studioComboEntries.FirstOrDefault(e => e.Id == _config.ActivePresetId);
            _suppressUiEvents = false;

            UpdateModeCapabilitiesUi();
        }

        private void UpdateSliderLabels()
        {
            if (BrightnessSlider == null || SpeedSlider == null || BrightnessValueText == null || SpeedValueText == null)
                return;

            int b = (int)Math.Round(BrightnessSlider.Value);
            string[] bLabels = { "Off (0/4)", "25% (1/4)", "50% (2/4)", "75% (3/4)", "100% (4/4)" };
            BrightnessValueText.Text = bLabels[Math.Clamp(b, 0, 4)];

            int s = (int)Math.Round(SpeedSlider.Value);
            string[] sLabels = { "Slowest (0/4)", "Slow (1/4)", "Normal (2/4)", "Fast (3/4)", "Fastest (4/4)" };
            SpeedValueText.Text = sLabels[Math.Clamp(s, 0, 4)];
        }

        private void UpdateModeCapabilitiesUi()
        {
            var preset = GetActivePresetDefinition();
            var fwModes = _device.CurrentDiagnostics.SupportedFirmwareModes;
            bool fwSupported = preset.IsHardwareSupportedOnFirmware(fwModes);

            StudioPresetDesc.Text = preset.Description;

            SpeedControlGroup.IsEnabled = preset.SupportsSpeed;
            SpeedControlGroup.Opacity = preset.SupportsSpeed ? 1.0 : 0.45;

            DirectionControlGroup.IsEnabled = preset.SupportsDirection;
            DirectionControlGroup.Opacity = preset.SupportsDirection ? 1.0 : 0.45;

            ColorfulCheck.IsEnabled = preset.SupportsColorfulToggle;
            ColorfulCheck.Opacity = preset.SupportsColorfulToggle ? 1.0 : 0.45;

            bool perKeyMode = preset.SupportsPerKeyEditing || (preset.ExecutionMode == EffectExecutionMode.Hardware && preset.HardwareModeId == 20);
            KeyboardCanvas.AllowPerKeyEditing = true; // Clicking in non-per-key mode can edit or switch when applied

            if (!fwSupported)
            {
                ExecutionBadgeText.Text = "Unsupported on FW 0105";
                ExecutionBadge.Background = new SolidColorBrush(Color.FromRgb(48, 24, 24));
                ExecutionBadge.BorderBrush = new SolidColorBrush(Color.FromRgb(140, 50, 50));
                ModeInfoBanner.Visibility = Visibility.Visible;
                ModeInfoBannerText.Text = $"Mode #{preset.HardwareModeId} ({preset.Name}) is listed in the official software strings but was not advertised by your keyboard's firmware in CMD 03.";
            }
            else if (preset.ExecutionMode == EffectExecutionMode.Software)
            {
                ExecutionBadgeText.Text = "Software-Driven · Keep App Running";
                ExecutionBadge.Background = new SolidColorBrush(Color.FromRgb(38, 30, 18));
                ExecutionBadge.BorderBrush = new SolidColorBrush(Color.FromRgb(130, 95, 35));
                ModeInfoBanner.Visibility = Visibility.Visible;
                ModeInfoBannerText.Text = preset.IsReactive
                    ? $"Software-driven reactive effect ({preset.Name}): listens for keypresses to animate ripples/sparks over Mode 20 while Red Dragon Command Center stays open."
                    : $"Software-driven animation ({preset.Name}): streams smooth per-key frames via Mode 20 while Red Dragon Command Center is running.";
            }
            else if (perKeyMode)
            {
                ExecutionBadgeText.Text = "Hardware · Per-Key RGB (Mode 20)";
                ExecutionBadge.Background = (Brush)FindResource("AccentRedSubtleBrush");
                ExecutionBadge.BorderBrush = (Brush)FindResource("AccentRedBrush");
                ModeInfoBanner.Visibility = Visibility.Collapsed;
            }
            else
            {
                ExecutionBadgeText.Text = $"Hardware-Driven (Mode #{preset.HardwareModeId})";
                ExecutionBadge.Background = (Brush)FindResource("BgElevatedBrush");
                ExecutionBadge.BorderBrush = (Brush)FindResource("BorderStrongBrush");
                ModeInfoBanner.Visibility = Visibility.Collapsed;
            }

            // Enable low-level key hook ONLY when a reactive software preset is active
            _keyboardHook.SetEnabled(preset.ExecutionMode == EffectExecutionMode.Software && preset.IsReactive);
        }

        // ==================== ANIMATION & STREAMING LOOP ====================

        private async void AnimTimer_Tick(object? sender, EventArgs e)
        {
            if (_isClosing) return;
            try
            {
                var preset = GetActivePresetDefinition();
                double elapsed = _animClock.Elapsed.TotalSeconds;

                bool isPerKeyStatic = preset.ExecutionMode == EffectExecutionMode.Hardware && preset.HardwareModeId == 20;

                if (isPerKeyStatic)
                {
                    // Keep canvas crisp with scaled brightness
                    double bf = Math.Clamp(_config.Brightness, 0, 4) / 4.0;
                    var scaled = new Dictionary<string, RgbColor>(K630Layout.Keys.Count);
                    foreach (var k in K630Layout.Keys)
                    {
                        var raw = _config.PerKeyColors.TryGetValue(k.Id, out var c) ? c : RgbColor.Black;
                        scaled[k.Id] = raw.Scale(bf);
                    }
                    KeyboardCanvas.SetDisplayColors(scaled);
                    return;
                }

                // Render animation frame (for both software effects & hardware preset preview)
                var frame = _effectEngine.RenderFrame(preset, _config, elapsed, applyBrightnessScale: true);
                KeyboardCanvas.SetDisplayColors(frame);

                // If Software-Driven and using real hardware, stream unscaled colors (MCU handles brightness!)
                if (preset.ExecutionMode == EffectExecutionMode.Software && _device.IsUsingRealHardware && !_isSendingToHardware)
                {
                    double minInterval = 1.0 / Math.Clamp(_settings.SoftwareEffectFps, 5, 25);
                    if (elapsed - _lastStreamSentSec >= minInterval)
                    {
                        _lastStreamSentSec = elapsed;
                        var hwFrame = _effectEngine.RenderFrame(preset, _config, elapsed, applyBrightnessScale: false);
                        _isSendingToHardware = true;
                        try
                        {
                            await _device.StreamPerKeyFrameAsync(_config.ActiveProfileSlot, hwFrame);
                        }
                        finally
                        {
                            _isSendingToHardware = false;
                        }
                    }
                }
            }
            catch (OperationCanceledException) { }
            catch (ObjectDisposedException) { }
            catch (Exception ex)
            {
                AppendSafeLog($"[WARN] Animation loop error: {ex.Message}");
            }
        }

        // ==================== STUDIO INTERACTION HANDLERS ====================

        private void OnCanvasSelectionChanged(IReadOnlyCollection<string> selectedIds)
        {
            int count = selectedIds.Count;
            PaintSelectedBtn.IsEnabled = count > 0;
            ClearSelectedKeysBtn.IsEnabled = count > 0;

            if (count == 0)
            {
                SelectionSummaryText.Text = "0 keys selected · Click or drag on the keyboard to edit per-key RGB";
            }
            else if (count == 1)
            {
                var id = selectedIds.First();
                var def = K630Layout.Keys.FirstOrDefault(k => k.Id == id);
                var col = _config.PerKeyColors.TryGetValue(id, out var c) ? c : RgbColor.Black;
                SelectionSummaryText.Text = $"Selected: {def?.Label ?? id} (LED #{def?.LedIndex}) · {col.ToHex()}";
                _suppressUiEvents = true;
                ColorPicker.SetColor(col, raiseEvent: false);
                KeyboardCanvas.ActivePaintColor = col;
                _suppressUiEvents = false;
            }
            else
            {
                SelectionSummaryText.Text = $"{count} keys selected · Assign color or turn off selected keys";
            }
        }

        private void OnCanvasKeyPainted(string keyId, RgbColor newColor)
        {
            if (!_paintStrokeSnapshotTaken)
            {
                _undoRedo.PushSnapshot(_config.PerKeyColors);
                _paintStrokeSnapshotTaken = true;
            }
            EnsurePerKeyCustomMode();
            _config.PerKeyColors[keyId] = newColor;
        }
        private bool _paintStrokeSnapshotTaken;

        private void OnCanvasPaintStrokeCompleted()
        {
            _paintStrokeSnapshotTaken = false;
            if (_settings.AutoApplyChanges)
                ScheduleAutoApply(writePerKey: true);
        }

        private void OnColorPickerChanged(RgbColor color)
        {
            if (_suppressUiEvents) return;
            KeyboardCanvas.ActivePaintColor = color;
            _config.PrimaryColor = color;

            var preset = GetActivePresetDefinition();
            if (preset.ExecutionMode == EffectExecutionMode.Hardware && preset.HardwareModeId == 20 && KeyboardCanvas.SelectedKeyIds.Count > 0)
            {
                // Preview selected keys live? Wait until user clicks Assign or auto-apply?
                // Assigning color live when keys are selected in Per-Key mode feels super responsive!
                _undoRedo.PushSnapshot(_config.PerKeyColors);
                foreach (var id in KeyboardCanvas.SelectedKeyIds)
                    _config.PerKeyColors[id] = color;
                if (_settings.AutoApplyChanges)
                    ScheduleAutoApply(writePerKey: true);
            }
            else if (_settings.AutoApplyChanges && preset.SupportsPrimaryColor && preset.ExecutionMode == EffectExecutionMode.Hardware)
            {
                _config.Colorful = false;
                _suppressUiEvents = true;
                ColorfulCheck.IsChecked = false;
                _suppressUiEvents = false;
                ScheduleAutoApply(writePerKey: false);
            }
        }

        private void EnsurePerKeyCustomMode()
        {
            var preset = GetActivePresetDefinition();
            if (preset.HardwareModeId == 20 && preset.ExecutionMode == EffectExecutionMode.Hardware)
                return;

            _config.ActivePresetId = "hw_20";
            _config.HardwareModeId = 20;
            _suppressUiEvents = true;
            StudioPresetCombo.SelectedItem = _studioComboEntries.FirstOrDefault(e => e.Id == "hw_20");
            _suppressUiEvents = false;
            UpdateModeCapabilitiesUi();
        }

        private void AssignColorToSelected_Click(object sender, RoutedEventArgs e)
        {
            if (KeyboardCanvas.SelectedKeyIds.Count == 0) return;
            _undoRedo.PushSnapshot(_config.PerKeyColors);
            EnsurePerKeyCustomMode();
            var c = ColorPicker.SelectedColor;
            foreach (var id in KeyboardCanvas.SelectedKeyIds)
                _config.PerKeyColors[id] = c;

            if (_settings.AutoApplyChanges)
                ScheduleAutoApply(writePerKey: true);
            SetTransientStatus($"Assigned {c.ToHex()} to {KeyboardCanvas.SelectedKeyIds.Count} key(s).");
        }

        private void TurnOffSelectedKeys_Click(object sender, RoutedEventArgs e)
        {
            if (KeyboardCanvas.SelectedKeyIds.Count == 0) return;
            _undoRedo.PushSnapshot(_config.PerKeyColors);
            EnsurePerKeyCustomMode();
            foreach (var id in KeyboardCanvas.SelectedKeyIds)
                _config.PerKeyColors[id] = RgbColor.Black;

            if (_settings.AutoApplyChanges)
                ScheduleAutoApply(writePerKey: true);
            SetTransientStatus($"Turned off {KeyboardCanvas.SelectedKeyIds.Count} key(s).");
        }

        private void FillAllKeys_Click(object sender, RoutedEventArgs e)
        {
            _undoRedo.PushSnapshot(_config.PerKeyColors);
            EnsurePerKeyCustomMode();
            var c = ColorPicker.SelectedColor;
            foreach (var k in K630Layout.Keys)
                _config.PerKeyColors[k.Id] = c;

            if (_settings.AutoApplyChanges)
                ScheduleAutoApply(writePerKey: true);
            SetTransientStatus($"Filled all 61 keys with {c.ToHex()}.");
        }

        private void ToolBtn_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not ToggleButton btn) return;
            string tag = btn.Tag?.ToString() ?? "Select";
            ToolSelectBtn.IsChecked = tag == "Select";
            ToolPaintBtn.IsChecked = tag == "PaintBrush";
            ToolEraserBtn.IsChecked = tag == "Eraser";

            KeyboardCanvas.ActiveTool = tag switch
            {
                "PaintBrush" => StudioInteractionTool.PaintBrush,
                "Eraser" => StudioInteractionTool.Eraser,
                _ => StudioInteractionTool.Select
            };
        }

        private void SelectAllKeys_Click(object sender, RoutedEventArgs e) => KeyboardCanvas.SelectAll();
        private void ClearSelection_Click(object sender, RoutedEventArgs e) => KeyboardCanvas.ClearSelection();

        private void SelectZone_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button b && b.Tag is string zone)
                KeyboardCanvas.SelectByPredicate(k => k.Zone == zone);
        }

        private void Undo_Click(object sender, RoutedEventArgs e)
        {
            var prev = _undoRedo.Undo(_config.PerKeyColors);
            if (prev == null) return;
            _config.PerKeyColors = prev;
            EnsurePerKeyCustomMode();
            if (_settings.AutoApplyChanges) ScheduleAutoApply(writePerKey: true);
            SetTransientStatus("Undid last per-key edit.");
        }

        private void Redo_Click(object sender, RoutedEventArgs e)
        {
            var next = _undoRedo.Redo(_config.PerKeyColors);
            if (next == null) return;
            _config.PerKeyColors = next;
            EnsurePerKeyCustomMode();
            if (_settings.AutoApplyChanges) ScheduleAutoApply(writePerKey: true);
            SetTransientStatus("Redid per-key edit.");
        }

        private void UpdateUndoRedoButtons()
        {
            UndoBtn.IsEnabled = _undoRedo.CanUndo;
            RedoBtn.IsEnabled = _undoRedo.CanRedo;
        }

        private async void ResetStudio_Click(object sender, RoutedEventArgs e)
        {
            await RunSafeAsync(async () =>
            {
                var dlg = new ConfirmDialog(
                    "Reset Lighting",
                    "Reset studio lighting to defaults?",
                    "This restores the default per-key color map and switches to Per-Key Custom (Mode 20) at maximum brightness.",
                    "Reset") { Owner = this };
                if (dlg.ShowDialog() != true) return;

                _undoRedo.PushSnapshot(_config.PerKeyColors);
                _config.ActivePresetId = "hw_20";
                _config.HardwareModeId = 20;
                _config.Brightness = 4;
                _config.Speed = 2;
                _config.DirectionLeft = false;
                _config.Colorful = false;
                _config.PrimaryColor = RgbColor.RedragonRed;
                _config.PerKeyColors = LightingConfiguration.CreateDefaultPerKeyMap();
                SyncUiFromConfig();
                await PushConfigToDeviceAsync(writePerKey: true);
                SetTransientStatus("Reset studio lighting to default.");
            }, "ResetStudio");
        }

        private async void ApplyToHardware_Click(object sender, RoutedEventArgs e)
        {
            await RunSafeAsync(async () =>
            {
                var preset = GetActivePresetDefinition();
                bool writePerKey = preset.HardwareModeId == 20;
                await PushConfigToDeviceAsync(writePerKey);
            }, "ApplyToHardware");
        }

        private void ScheduleAutoApply(bool writePerKey)
        {
            _pendingWritePerKey |= writePerKey;
            _autoApplyTimer.Stop();
            _autoApplyTimer.Start();
        }

        private async Task PushConfigToDeviceAsync(bool writePerKey)
        {
            var preset = GetActivePresetDefinition();
            if (!preset.IsHardwareSupportedOnFirmware(_device.CurrentDiagnostics.SupportedFirmwareModes))
            {
                SetTransientStatus($"Mode #{preset.HardwareModeId} is unsupported by FW {_device.CurrentDiagnostics.FirmwareVersion:X4}.");
                return;
            }

            if (preset.ExecutionMode == EffectExecutionMode.Hardware && preset.HardwareModeId == 6 && !preset.SupportsPrimaryColor)
            {
                // White/Red/Blue Backlight presets pass their fixed DefaultColor
                _config.PrimaryColor = preset.DefaultColor;
                _config.Colorful = false;
            }

            bool ok = await _device.ApplyConfigurationAsync(_config, writePerKey);
            SetTransientStatus(ok
                ? (_device.IsSimulated ? "Applied in Simulation Mode." : "Applied to Redragon K630.")
                : "Failed to write to keyboard.");
        }

        private void SetTransientStatus(string message)
        {
            ActionStatusText.Text = message;
            _statusClearTimer.Stop();
            _statusClearTimer.Start();
        }

        // ==================== MODE / BRIGHTNESS / SPEED / DIRECTION ====================

        private async void StudioPresetCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressUiEvents) return;
            if (StudioPresetCombo.SelectedItem is ComboPresetEntry entry)
            {
                await RunSafeAsync(() => ActivatePresetByIdAsync(entry.Id), "StudioPresetSelect");
            }
        }

        private async Task ActivatePresetByIdAsync(string presetId)
        {
            var custom = _customPresets.FirstOrDefault(p => p.Id == presetId);
            if (custom != null)
            {
                _config.ActivePresetId = custom.Id;
                _config.HardwareModeId = custom.HardwareModeId;
                _config.Brightness = custom.Brightness;
                _config.Speed = custom.Speed;
                _config.DirectionLeft = custom.DirectionLeft;
                _config.Colorful = custom.Colorful;
                if (RgbColor.TryParseHex(custom.PrimaryColorHex, out var pc)) _config.PrimaryColor = pc;
                if (RgbColor.TryParseHex(custom.SecondaryColorHex, out var sc)) _config.SecondaryColor = sc;
                if (custom.KeyColorsHex.Count > 0)
                {
                    foreach (var kv in custom.KeyColorsHex)
                    {
                        if (RgbColor.TryParseHex(kv.Value, out var kc))
                            _config.PerKeyColors[kv.Key] = kc;
                    }
                }
                SyncUiFromConfig();
                if (_settings.AutoApplyChanges) await PushConfigToDeviceAsync(custom.HardwareModeId == 20 && custom.SoftwareKind == SoftwareAnimationKind.None);
                return;
            }

            var preset = PresetCatalog.AllFactoryPresets.FirstOrDefault(p => p.Id == presetId);
            if (preset == null) return;

            _config.ActivePresetId = preset.Id;
            _config.HardwareModeId = preset.HardwareModeId;
            _config.Colorful = preset.DefaultColorful;
            _config.DirectionLeft = preset.DefaultDirectionLeft;

            if (preset.ExecutionMode == EffectExecutionMode.Hardware && preset.HardwareModeId == 6)
                _config.PrimaryColor = preset.DefaultColor;
            else if (preset.SupportsPrimaryColor)
                _config.PrimaryColor = preset.DefaultColor;

            _config.SecondaryColor = preset.SecondaryColor;

            if (preset.StaticKeyMap != null)
            {
                _undoRedo.PushSnapshot(_config.PerKeyColors);
                _config.PerKeyColors = new Dictionary<string, RgbColor>(preset.StaticKeyMap);
            }

            SyncUiFromConfig();
            if (_settings.AutoApplyChanges)
                await PushConfigToDeviceAsync(preset.StaticKeyMap != null || preset.HardwareModeId == 20);
        }

        private async void BrightnessSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_suppressUiEvents || !IsLoaded) return;
            _config.Brightness = (int)Math.Round(BrightnessSlider.Value);
            UpdateSliderLabels();
            if (_settings.AutoApplyChanges)
                await RunSafeAsync(() => _device.SetBrightnessAsync(_config.ActiveProfileSlot, _config.Brightness), "SetBrightness");
        }

        private void BrightnessStep_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button b && int.TryParse(b.Tag?.ToString(), out int delta))
                BrightnessSlider.Value = Math.Clamp(BrightnessSlider.Value + delta, 0, 4);
        }

        private async void SpeedSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_suppressUiEvents || !IsLoaded) return;
            _config.Speed = (int)Math.Round(SpeedSlider.Value);
            UpdateSliderLabels();
            if (_settings.AutoApplyChanges && GetActivePresetDefinition().ExecutionMode == EffectExecutionMode.Hardware)
                await RunSafeAsync(() => _device.SetSpeedAsync(_config.ActiveProfileSlot, _config.Speed), "SetSpeed");
        }

        private void SpeedStep_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button b && int.TryParse(b.Tag?.ToString(), out int delta))
                SpeedSlider.Value = Math.Clamp(SpeedSlider.Value + delta, 0, 4);
        }

        private void DirectionBtn_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not ToggleButton btn) return;
            bool left = btn.Tag?.ToString() == "Left";
            _config.DirectionLeft = left;
            DirLeftBtn.IsChecked = left;
            DirRightBtn.IsChecked = !left;
            if (_settings.AutoApplyChanges && GetActivePresetDefinition().ExecutionMode == EffectExecutionMode.Hardware)
                ScheduleAutoApply(writePerKey: false);
        }

        private void ColorfulCheck_Changed(object sender, RoutedEventArgs e)
        {
            if (_suppressUiEvents) return;
            _config.Colorful = ColorfulCheck.IsChecked == true;
            if (_settings.AutoApplyChanges && GetActivePresetDefinition().ExecutionMode == EffectExecutionMode.Hardware)
                ScheduleAutoApply(writePerKey: false);
        }

        private async void SlotButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is ToggleButton btn && int.TryParse(btn.Tag?.ToString(), out int slot))
            {
                await RunSafeAsync(async () =>
                {
                    _config.ActiveProfileSlot = Math.Clamp(slot, 0, 2);
                    _device.ResetFrameCache();
                    await SyncFromActiveHardwareSlotAsync();
                    SetTransientStatus($"Switched to onboard slot P{slot + 1}.");
                }, "SlotSwitch");
            }
        }

        // ==================== PRESETS VIEW ====================

        private void OpenPresetsTab_Click(object sender, RoutedEventArgs e) => NavPresets.IsChecked = true;

        private void PresetFilter_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not ToggleButton btn) return;
            _activePresetFilter = btn.Tag?.ToString() ?? "All";
            foreach (var child in PresetCategoryPanel.Children)
            {
                if (child is ToggleButton tb) tb.IsChecked = (tb == btn);
            }
            RebuildPresetsGrid();
        }

        private void PresetSearchBox_TextChanged(object sender, TextChangedEventArgs e) => RebuildPresetsGrid();

        private void RebuildPresetsGrid()
        {
            PresetsGridPanel.Children.Clear();
            string query = PresetSearchBox.Text.Trim();
            var fwModes = _device.CurrentDiagnostics.SupportedFirmwareModes;

            IEnumerable<PresetDefinition> items = PresetCatalog.AllFactoryPresets;
            var customAsDefs = _customPresets.Select(cp => new PresetDefinition
            {
                Id = cp.Id,
                Name = cp.Name,
                Description = string.IsNullOrWhiteSpace(cp.Description) ? "Saved user preset." : cp.Description,
                Category = PresetCategory.Custom,
                ExecutionMode = cp.SoftwareKind == SoftwareAnimationKind.None ? EffectExecutionMode.Hardware : EffectExecutionMode.Software,
                HardwareModeId = cp.HardwareModeId,
                SoftwareKind = cp.SoftwareKind,
                DefaultColor = RgbColor.TryParseHex(cp.PrimaryColorHex, out var c) ? c : RgbColor.RedragonRed,
                SecondaryColor = RgbColor.TryParseHex(cp.SecondaryColorHex, out var s) ? s : new(0, 180, 255)
            });

            var combined = items.Concat(customAsDefs).Where(p =>
            {
                if (!string.IsNullOrEmpty(query) &&
                    !p.Name.Contains(query, StringComparison.OrdinalIgnoreCase) &&
                    !p.Description.Contains(query, StringComparison.OrdinalIgnoreCase))
                    return false;

                return _activePresetFilter switch
                {
                    "All" => true,
                    "Favorites" => _settings.FavoritePresetIds.Contains(p.Id) || (_customPresets.FirstOrDefault(c => c.Id == p.Id)?.IsFavorite == true),
                    _ => p.Category.ToString().Equals(_activePresetFilter, StringComparison.OrdinalIgnoreCase)
                };
            });

            foreach (var p in combined)
            {
                PresetsGridPanel.Children.Add(BuildPresetTile(p, fwModes));
            }
        }

        private Border BuildPresetTile(PresetDefinition p, IReadOnlyCollection<byte> fwModes)
        {
            bool isActive = _config.ActivePresetId == p.Id;
            bool isCustom = p.Category == PresetCategory.Custom;
            bool fwSupported = p.IsHardwareSupportedOnFirmware(fwModes);
            bool isFav = _settings.FavoritePresetIds.Contains(p.Id) || (_customPresets.FirstOrDefault(c => c.Id == p.Id)?.IsFavorite == true);

            var card = new Border
            {
                Width = 264,
                Margin = new Thickness(0, 0, 12, 12),
                Padding = new Thickness(14),
                CornerRadius = new CornerRadius(6),
                Background = (Brush)FindResource("BgSurfaceBrush"),
                BorderBrush = isActive ? (Brush)FindResource("AccentRedBrush") : (Brush)FindResource("BorderSubtleBrush"),
                BorderThickness = new Thickness(isActive ? 1.5 : 1)
            };

            var root = new StackPanel();

            // Visual color preview bar
            var previewBar = new Border
            {
                Height = 6,
                CornerRadius = new CornerRadius(3),
                Margin = new Thickness(0, 0, 0, 10),
                Background = BuildPresetPreviewBrush(p)
            };
            root.Children.Add(previewBar);

            // Header row: Name + Favorite Star
            var head = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var title = new TextBlock
            {
                Text = p.OfficialOrder.HasValue ? $"{p.OfficialOrder}. {p.Name}" : p.Name,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            head.Children.Add(title);

            var favBtn = new Button
            {
                Content = isFav ? "★" : "☆",
                FontSize = 14,
                Padding = new Thickness(6, 0, 6, 0),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = isFav ? (Brush)FindResource("AccentRedBrush") : (Brush)FindResource("TextMutedBrush"),
                Cursor = Cursors.Hand,
                ToolTip = "Toggle Favorite"
            };
            favBtn.Click += (_, _) =>
            {
                if (isCustom)
                {
                    var cp = _customPresets.FirstOrDefault(x => x.Id == p.Id);
                    if (cp != null) { cp.IsFavorite = !cp.IsFavorite; _storage.SaveCustomPreset(cp); }
                }
                else
                {
                    if (!_settings.FavoritePresetIds.Add(p.Id))
                        _settings.FavoritePresetIds.Remove(p.Id);
                    _storage.SaveSettings(_settings);
                }
                RebuildPresetsGrid();
            };
            Grid.SetColumn(favBtn, 1);
            head.Children.Add(favBtn);
            root.Children.Add(head);

            // Badges row
            var badges = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            badges.Children.Add(MakeBadge(p.Category.ToString(), Color.FromRgb(27, 31, 37), Color.FromRgb(150, 159, 173)));
            if (!fwSupported)
                badges.Children.Add(MakeBadge("FW Unsupported", Color.FromRgb(48, 22, 22), Color.FromRgb(230, 120, 120)));
            else if (p.ExecutionMode == EffectExecutionMode.Software)
                badges.Children.Add(MakeBadge("Software", Color.FromRgb(38, 30, 18), Color.FromRgb(215, 165, 65)));
            else
                badges.Children.Add(MakeBadge($"Hardware #{p.HardwareModeId}", Color.FromRgb(22, 34, 28), Color.FromRgb(88, 185, 110)));
            root.Children.Add(badges);

            // Description
            var desc = new TextBlock
            {
                Text = p.Description,
                FontSize = 11.5,
                Foreground = (Brush)FindResource("TextSecondaryBrush"),
                TextWrapping = TextWrapping.Wrap,
                Height = 34,
                Margin = new Thickness(0, 0, 0, 10)
            };
            root.Children.Add(desc);

            // Action row
            var actions = new WrapPanel();
            var applyBtn = new Button
            {
                Content = isActive ? "Active" : "Apply",
                Style = isActive ? (Style)FindResource("PrimaryButtonStyle") : (Style)FindResource("SecondaryButtonStyle"),
                Padding = new Thickness(12, 4, 12, 4),
                Margin = new Thickness(0, 0, 6, 0),
                IsEnabled = fwSupported
            };
            applyBtn.Click += async (_, _) =>
            {
                await RunSafeAsync(async () =>
                {
                    await ActivatePresetByIdAsync(p.Id);
                    RebuildPresetsGrid();
                }, "PresetApply");
            };
            actions.Children.Add(applyBtn);

            if (isCustom)
            {
                var cp = _customPresets.First(x => x.Id == p.Id);
                actions.Children.Add(MakeSmallActionBtn("Rename", () => RenameCustomPreset(cp)));
                actions.Children.Add(MakeSmallActionBtn("Duplicate", () => DuplicateCustomPreset(cp)));
                actions.Children.Add(MakeSmallActionBtn("Export", () => ExportCustomPreset(cp)));
                actions.Children.Add(MakeSmallActionBtn("Delete", () => DeleteCustomPreset(cp)));
            }
            root.Children.Add(actions);

            card.Child = root;
            return card;
        }

        private Button MakeSmallActionBtn(string label, Action onClick)
        {
            var b = new Button
            {
                Content = label,
                Style = (Style)FindResource("SecondaryButtonStyle"),
                Padding = new Thickness(7, 4, 7, 4),
                FontSize = 11,
                Margin = new Thickness(0, 0, 4, 4)
            };
            b.Click += (_, _) => onClick();
            return b;
        }

        private static Border MakeBadge(string text, Color bg, Color fg)
        {
            return new Border
            {
                Background = new SolidColorBrush(bg),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(6, 2, 6, 2),
                Margin = new Thickness(0, 0, 6, 0),
                Child = new TextBlock { Text = text, FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(fg) }
            };
        }

        private Brush BuildPresetPreviewBrush(PresetDefinition p)
        {
            if (p.Id is "hw_1" or "hw_4" or "sw_rainbow_wave" or "sw_breathing_rainbow" or "sw_spectrum_cycle" or "sw_color_flow")
            {
                return new LinearGradientBrush
                {
                    StartPoint = new Point(0, 0.5),
                    EndPoint = new Point(1, 0.5),
                    GradientStops =
                    {
                        new GradientStop(Color.FromRgb(235, 50, 50), 0.0),
                        new GradientStop(Color.FromRgb(245, 195, 35), 0.25),
                        new GradientStop(Color.FromRgb(45, 220, 120), 0.5),
                        new GradientStop(Color.FromRgb(35, 165, 245), 0.75),
                        new GradientStop(Color.FromRgb(185, 65, 245), 1.0)
                    }
                };
            }

            if (p.Id == "hw_20")
            {
                return new LinearGradientBrush(
                    Color.FromRgb(217, 56, 58),
                    Color.FromRgb(235, 238, 244),
                    0.0);
            }

            var c1 = Color.FromRgb(p.DefaultColor.R, p.DefaultColor.G, p.DefaultColor.B);
            var c2 = Color.FromRgb(p.SecondaryColor.R, p.SecondaryColor.G, p.SecondaryColor.B);
            return new LinearGradientBrush(c1, p.ExecutionMode == EffectExecutionMode.Software ? c2 : c1, 0.0);
        }

        private void SaveAsCustomPreset_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new TextPromptDialog("Save Custom Preset", "Enter a name for this lighting preset:", $"Custom {GetActivePresetDefinition().Name}") { Owner = this };
            if (dlg.ShowDialog() != true) return;

            var activeDef = GetActivePresetDefinition();
            var custom = new CustomPresetData
            {
                Name = dlg.InputText,
                Description = $"Saved from {activeDef.Name}",
                BasePresetId = activeDef.Id,
                HardwareModeId = _config.HardwareModeId,
                SoftwareKind = activeDef.SoftwareKind,
                Brightness = _config.Brightness,
                Speed = _config.Speed,
                DirectionLeft = _config.DirectionLeft,
                Colorful = _config.Colorful,
                PrimaryColorHex = _config.PrimaryColor.ToHex(),
                SecondaryColorHex = _config.SecondaryColor.ToHex(),
                KeyColorsHex = _config.PerKeyColors.ToDictionary(kv => kv.Key, kv => kv.Value.ToHex())
            };

            _storage.SaveCustomPreset(custom);
            _customPresets.Add(custom);
            _config.ActivePresetId = custom.Id;
            RebuildStudioPresetCombo();
            RebuildPresetsGrid();
            SetTransientStatus($"Saved custom preset \"{custom.Name}\".");
        }

        private void RenameCustomPreset(CustomPresetData cp)
        {
            var dlg = new TextPromptDialog("Rename Preset", "Enter new preset name:", cp.Name, "Rename") { Owner = this };
            if (dlg.ShowDialog() != true) return;
            cp.Name = dlg.InputText;
            _storage.SaveCustomPreset(cp);
            RebuildStudioPresetCombo();
            RebuildPresetsGrid();
        }

        private void DuplicateCustomPreset(CustomPresetData cp)
        {
            var copy = new CustomPresetData
            {
                Name = $"{cp.Name} (Copy)",
                Description = cp.Description,
                BasePresetId = cp.BasePresetId,
                HardwareModeId = cp.HardwareModeId,
                SoftwareKind = cp.SoftwareKind,
                Brightness = cp.Brightness,
                Speed = cp.Speed,
                DirectionLeft = cp.DirectionLeft,
                Colorful = cp.Colorful,
                PrimaryColorHex = cp.PrimaryColorHex,
                SecondaryColorHex = cp.SecondaryColorHex,
                KeyColorsHex = new Dictionary<string, string>(cp.KeyColorsHex)
            };
            _storage.SaveCustomPreset(copy);
            _customPresets.Add(copy);
            RebuildStudioPresetCombo();
            RebuildPresetsGrid();
        }

        private void ExportCustomPreset(CustomPresetData cp)
        {
            var sfd = new SaveFileDialog { Filter = "Preset JSON (*.json)|*.json", FileName = $"{cp.Name}.json" };
            if (sfd.ShowDialog() == true)
            {
                _storage.ExportPresetToFile(cp, sfd.FileName);
                SetTransientStatus($"Exported \"{cp.Name}\".");
            }
        }

        private void DeleteCustomPreset(CustomPresetData cp)
        {
            var dlg = new ConfirmDialog("Delete Preset", $"Delete \"{cp.Name}\"?", "This permanently removes the custom preset file from local storage.", "Delete") { Owner = this };
            if (dlg.ShowDialog() != true) return;
            _storage.DeleteCustomPreset(cp.Id);
            _customPresets.Remove(cp);
            if (_config.ActivePresetId == cp.Id) _config.ActivePresetId = "hw_20";
            RebuildStudioPresetCombo();
            RebuildPresetsGrid();
        }

        private void ImportPreset_Click(object sender, RoutedEventArgs e)
        {
            var ofd = new OpenFileDialog { Filter = "Preset JSON (*.json)|*.json" };
            if (ofd.ShowDialog() != true) return;
            try
            {
                var imported = _storage.ImportPresetFromFile(ofd.FileName);
                if (imported == null)
                {
                    MessageBox.Show(this, "Invalid preset JSON format.", "Import Failed", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                _customPresets.Add(imported);
                RebuildStudioPresetCombo();
                RebuildPresetsGrid();
                SetTransientStatus($"Imported preset \"{imported.Name}\".");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Could not import preset: {ex.Message}", "Import Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void RestoreOriginalPresets_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new ConfirmDialog(
                "Restore Original Presets",
                "Clear all custom presets and reset favorites?",
                "Factory official and extended presets will remain intact. All user-created custom presets will be removed.",
                "Restore") { Owner = this };
            if (dlg.ShowDialog() != true) return;

            foreach (var cp in _customPresets.ToList())
                _storage.DeleteCustomPreset(cp.Id);
            _customPresets.Clear();
            _settings.FavoritePresetIds.Clear();
            _storage.SaveSettings(_settings);

            _config.ActivePresetId = "hw_1";
            _config.HardwareModeId = 1;
            RebuildStudioPresetCombo();
            RebuildPresetsGrid();
            SyncUiFromConfig();
        }

        // ==================== PROFILES VIEW ====================

        private void RebuildProfilesList()
        {
            ProfilesListPanel.Children.Clear();
            if (_profiles.Count == 0)
            {
                ProfilesListPanel.Children.Add(new Border
                {
                    Background = (Brush)FindResource("BgSurfaceBrush"),
                    BorderBrush = (Brush)FindResource("BorderSubtleBrush"),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(20),
                    Child = new TextBlock
                    {
                        Text = "No saved user profiles yet. Click '+ Create Profile from Studio' to save your current keyboard configuration.",
                        FontSize = 12.5,
                        Foreground = (Brush)FindResource("TextSecondaryBrush")
                    }
                });
                return;
            }

            foreach (var prof in _profiles)
            {
                bool isActive = _settings.ActiveProfileId == prof.Id;
                var row = new Border
                {
                    Background = (Brush)FindResource("BgSurfaceBrush"),
                    BorderBrush = isActive ? (Brush)FindResource("AccentRedBrush") : (Brush)FindResource("BorderSubtleBrush"),
                    BorderThickness = new Thickness(isActive ? 1.5 : 1),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(16),
                    Margin = new Thickness(0, 0, 0, 10)
                };

                var grid = new Grid();
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var info = new StackPanel();
                info.Children.Add(new TextBlock
                {
                    Text = isActive ? $"{prof.Name}  (Active)" : prof.Name,
                    FontSize = 14,
                    FontWeight = FontWeights.SemiBold
                });
                info.Children.Add(new TextBlock
                {
                    Text = $"Slot P{prof.LinkedHardwareSlot + 1} · Mode #{prof.HardwareModeId} · Brightness {prof.Brightness}/4 · Speed {prof.Speed}/4 · Updated {prof.ModifiedUtc.ToLocalTime():g}",
                    FontSize = 11.5,
                    Foreground = (Brush)FindResource("TextSecondaryBrush"),
                    Margin = new Thickness(0, 4, 0, 0)
                });
                grid.Children.Add(info);

                var btns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                var loadBtn = new Button
                {
                    Content = "Load & Apply",
                    Style = (Style)FindResource("PrimaryButtonStyle"),
                    Padding = new Thickness(12, 5, 12, 5),
                    Margin = new Thickness(0, 0, 6, 0)
                };
                loadBtn.Click += async (_, _) => await RunSafeAsync(() => LoadProfileAsync(prof), "ProfileLoad");
                btns.Children.Add(loadBtn);

                btns.Children.Add(MakeSmallActionBtn("Update", () => UpdateProfileFromStudio(prof)));
                btns.Children.Add(MakeSmallActionBtn("Rename", () => RenameProfile(prof)));
                btns.Children.Add(MakeSmallActionBtn("Duplicate", () => DuplicateProfile(prof)));
                btns.Children.Add(MakeSmallActionBtn("Export", () => ExportProfile(prof)));
                btns.Children.Add(MakeSmallActionBtn("Delete", () => DeleteProfile(prof)));

                Grid.SetColumn(btns, 1);
                grid.Children.Add(btns);
                row.Child = grid;
                ProfilesListPanel.Children.Add(row);
            }
        }

        private UserProfileData BuildProfileSnapshot(string name, string? existingId = null)
        {
            return new UserProfileData
            {
                Id = existingId ?? Guid.NewGuid().ToString("N"),
                Name = name,
                LinkedHardwareSlot = _config.ActiveProfileSlot,
                ActivePresetId = _config.ActivePresetId,
                HardwareModeId = _config.HardwareModeId,
                Brightness = _config.Brightness,
                Speed = _config.Speed,
                DirectionLeft = _config.DirectionLeft,
                Colorful = _config.Colorful,
                PrimaryColorHex = _config.PrimaryColor.ToHex(),
                SecondaryColorHex = _config.SecondaryColor.ToHex(),
                UsbReportRateIndex = _config.UsbReportRateIndex,
                KeyColorsHex = _config.PerKeyColors.ToDictionary(kv => kv.Key, kv => kv.Value.ToHex())
            };
        }

        private void CreateProfile_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new TextPromptDialog("Create Profile", "Profile name:", $"Profile {_profiles.Count + 1}", "Create") { Owner = this };
            if (dlg.ShowDialog() != true) return;
            var prof = BuildProfileSnapshot(dlg.InputText);
            _storage.SaveProfile(prof);
            _profiles.Add(prof);
            _settings.ActiveProfileId = prof.Id;
            _storage.SaveSettings(_settings);
            RebuildProfilesList();
            SetTransientStatus($"Created profile \"{prof.Name}\".");
        }

        private async Task LoadProfileAsync(UserProfileData prof)
        {
            _undoRedo.PushSnapshot(_config.PerKeyColors);
            _config.ActiveProfileSlot = Math.Clamp(prof.LinkedHardwareSlot, 0, 2);
            _config.ActivePresetId = prof.ActivePresetId;
            _config.HardwareModeId = prof.HardwareModeId;
            _config.Brightness = prof.Brightness;
            _config.Speed = prof.Speed;
            _config.DirectionLeft = prof.DirectionLeft;
            _config.Colorful = prof.Colorful;
            _config.UsbReportRateIndex = prof.UsbReportRateIndex;
            if (RgbColor.TryParseHex(prof.PrimaryColorHex, out var pc)) _config.PrimaryColor = pc;
            if (RgbColor.TryParseHex(prof.SecondaryColorHex, out var sc)) _config.SecondaryColor = sc;

            foreach (var kv in prof.KeyColorsHex)
            {
                if (RgbColor.TryParseHex(kv.Value, out var kc))
                    _config.PerKeyColors[kv.Key] = kc;
            }

            _settings.ActiveProfileId = prof.Id;
            _storage.SaveSettings(_settings);
            SyncUiFromConfig();
            RebuildProfilesList();
            await PushConfigToDeviceAsync(writePerKey: prof.HardwareModeId == 20);
            SetTransientStatus($"Loaded profile \"{prof.Name}\".");
        }

        private void UpdateProfileFromStudio(UserProfileData prof)
        {
            var updated = BuildProfileSnapshot(prof.Name, prof.Id);
            _storage.SaveProfile(updated);
            int idx = _profiles.IndexOf(prof);
            if (idx >= 0) _profiles[idx] = updated;
            RebuildProfilesList();
            SetTransientStatus($"Saved studio state into \"{prof.Name}\".");
        }

        private void RenameProfile(UserProfileData prof)
        {
            var dlg = new TextPromptDialog("Rename Profile", "Enter new profile name:", prof.Name, "Rename") { Owner = this };
            if (dlg.ShowDialog() != true) return;
            prof.Name = dlg.InputText;
            _storage.SaveProfile(prof);
            RebuildProfilesList();
        }

        private void DuplicateProfile(UserProfileData prof)
        {
            var copy = new UserProfileData
            {
                Name = $"{prof.Name} (Copy)",
                LinkedHardwareSlot = prof.LinkedHardwareSlot,
                ActivePresetId = prof.ActivePresetId,
                HardwareModeId = prof.HardwareModeId,
                Brightness = prof.Brightness,
                Speed = prof.Speed,
                DirectionLeft = prof.DirectionLeft,
                Colorful = prof.Colorful,
                PrimaryColorHex = prof.PrimaryColorHex,
                SecondaryColorHex = prof.SecondaryColorHex,
                UsbReportRateIndex = prof.UsbReportRateIndex,
                KeyColorsHex = new Dictionary<string, string>(prof.KeyColorsHex)
            };
            _storage.SaveProfile(copy);
            _profiles.Add(copy);
            RebuildProfilesList();
        }

        private void ExportProfile(UserProfileData prof)
        {
            var sfd = new SaveFileDialog { Filter = "Profile JSON (*.json)|*.json", FileName = $"{prof.Name}.json" };
            if (sfd.ShowDialog() == true)
            {
                _storage.ExportProfileToFile(prof, sfd.FileName);
                SetTransientStatus($"Exported profile \"{prof.Name}\".");
            }
        }

        private void DeleteProfile(UserProfileData prof)
        {
            var dlg = new ConfirmDialog("Delete Profile", $"Delete profile \"{prof.Name}\"?", "This permanently deletes the saved profile file.", "Delete") { Owner = this };
            if (dlg.ShowDialog() != true) return;
            _storage.DeleteProfile(prof.Id);
            _profiles.Remove(prof);
            if (_settings.ActiveProfileId == prof.Id) _settings.ActiveProfileId = string.Empty;
            _storage.SaveSettings(_settings);
            RebuildProfilesList();
        }

        private void ImportProfile_Click(object sender, RoutedEventArgs e)
        {
            var ofd = new OpenFileDialog { Filter = "Profile JSON (*.json)|*.json" };
            if (ofd.ShowDialog() != true) return;
            try
            {
                var imported = _storage.ImportProfileFromFile(ofd.FileName);
                if (imported == null)
                {
                    MessageBox.Show(this, "Invalid profile JSON file.", "Import Failed", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                _profiles.Add(imported);
                RebuildProfilesList();
                SetTransientStatus($"Imported profile \"{imported.Name}\".");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Could not import profile: {ex.Message}", "Import Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ==================== DEVICE & SETTINGS VIEW ====================

        private async void Reconnect_Click(object sender, RoutedEventArgs e)
        {
            await RunSafeAsync(async () =>
            {
                if (_settings.ForceSimulationMode)
                {
                    _settings.ForceSimulationMode = false;
                    _suppressUiEvents = true;
                    PrefForceSimCheck.IsChecked = false;
                    _suppressUiEvents = false;
                    _device.ConfigureSimulationPolicy(false, _settings.UseSimulationWhenDisconnected);
                }
                bool ok = await _device.RefreshConnectionAsync();
                if (ok && _device.IsUsingRealHardware)
                    await SyncFromActiveHardwareSlotAsync();
            }, "Reconnect");
        }

        private async void EnableSimulation_Click(object sender, RoutedEventArgs e)
        {
            await RunSafeAsync(async () =>
            {
                _settings.ForceSimulationMode = true;
                _suppressUiEvents = true;
                PrefForceSimCheck.IsChecked = true;
                _suppressUiEvents = false;
                _storage.SaveSettings(_settings);
                _device.ConfigureSimulationPolicy(true, _settings.UseSimulationWhenDisconnected);
                await _device.RefreshConnectionAsync();
            }, "EnableSimulation");
        }

        private async void ReadHardwareProfile_Click(object sender, RoutedEventArgs e)
        {
            await RunSafeAsync(async () =>
            {
                await SyncFromActiveHardwareSlotAsync();
                SetTransientStatus($"Read slot P{_config.ActiveProfileSlot + 1} from keyboard.");
            }, "ReadHardwareProfile");
        }

        private async void RestoreFactoryHardware_Click(object sender, RoutedEventArgs e)
        {
            await RunSafeAsync(async () =>
            {
                var dlg = new ConfirmDialog(
                    "Restore Factory Lighting",
                    $"Restore factory lighting on Slot P{_config.ActiveProfileSlot + 1}?",
                    "This resets the active keyboard memory slot back to default hardware rainbow stream (Mode 1, Brightness 4).",
                    "Restore") { Owner = this };
                if (dlg.ShowDialog() != true) return;

                await _device.RestoreDefaultLightingAsync(_config.ActiveProfileSlot);
                await SyncFromActiveHardwareSlotAsync();
                SetTransientStatus("Factory lighting restored.");
            }, "RestoreFactoryHardware");
        }

        private async void ReportRate_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not ToggleButton btn || !int.TryParse(btn.Tag?.ToString(), out int rate)) return;
            await RunSafeAsync(async () =>
            {
                _config.UsbReportRateIndex = rate;
                Rate125Btn.IsChecked = rate == 0;
                Rate250Btn.IsChecked = rate == 1;
                Rate500Btn.IsChecked = rate == 2;
                Rate1000Btn.IsChecked = rate == 3;
                await _device.SetReportRateAsync(_config.ActiveProfileSlot, rate);
                SetTransientStatus($"USB polling rate updated.");
            }, "SetReportRate");
        }

        private async void Pref_Changed(object sender, RoutedEventArgs e)
        {
            if (_suppressUiEvents) return;
            await RunSafeAsync(async () =>
            {
                _settings.AutoApplyChanges = PrefAutoApplyCheck.IsChecked == true;
                _settings.ShowFnLegends = PrefFnLegendsCheck.IsChecked == true;
                _settings.UseSimulationWhenDisconnected = PrefSimFallbackCheck.IsChecked == true;
                _settings.ForceSimulationMode = PrefForceSimCheck.IsChecked == true;

                KeyboardCanvas.ShowFnLegends = _settings.ShowFnLegends;
                KeyboardCanvas.InvalidateVisual();

                _storage.SaveSettings(_settings);
                _device.ConfigureSimulationPolicy(_settings.ForceSimulationMode, _settings.UseSimulationWhenDisconnected);
                await _device.RefreshConnectionAsync();
            }, "UpdatePreferences");
        }

        private void PrefFpsCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressUiEvents || !IsLoaded) return;
            if (PrefFpsCombo.SelectedItem is ComboBoxItem item && int.TryParse(item.Tag?.ToString(), out int fps))
            {
                _settings.SoftwareEffectFps = fps;
                UpdateTimerInterval();
                _storage.SaveSettings(_settings);
            }
        }

        private void ClearLogs_Click(object sender, RoutedEventArgs e) => HardwareLogBox.Clear();

        // ==================== NAVIGATION ====================

        private void Nav_Checked(object sender, RoutedEventArgs e)
        {
            if (ViewStudio == null) return;
            ViewStudio.Visibility = NavStudio.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            ViewPresets.Visibility = NavPresets.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            ViewProfiles.Visibility = NavProfiles.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            ViewDevice.Visibility = NavDevice.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;

            bool isStudio = NavStudio.IsChecked == true;
            UndoBtn.Visibility = isStudio ? Visibility.Visible : Visibility.Collapsed;
            RedoBtn.Visibility = isStudio ? Visibility.Visible : Visibility.Collapsed;
            ResetDefaultBtn.Visibility = isStudio ? Visibility.Visible : Visibility.Collapsed;

            HeaderTitle.Text = NavStudio.IsChecked == true ? "Lighting Studio"
                             : NavPresets.IsChecked == true ? "Presets"
                             : NavProfiles.IsChecked == true ? "Profiles"
                             : "Device & Settings";
        }

        private async Task RunSafeAsync(Func<Task> action, string context)
        {
            if (_isClosing) return;
            try
            {
                await action();
            }
            catch (OperationCanceledException) { }
            catch (ObjectDisposedException) { }
            catch (Exception ex)
            {
                AppendSafeLog($"[ERROR] {context}: {ex.Message}");
                if (!_isClosing && !Dispatcher.HasShutdownStarted)
                    SetTransientStatus($"Operation failed ({context}): {ex.Message}");
            }
        }

        private void AppendSafeLog(string line)
        {
            try
            {
                if (_isClosing || Dispatcher.HasShutdownStarted) return;
                if (Dispatcher.CheckAccess())
                {
                    HardwareLogBox.AppendText(line + Environment.NewLine);
                }
                else
                {
                    Dispatcher.BeginInvoke(() =>
                    {
                        if (!_isClosing)
                            HardwareLogBox.AppendText(line + Environment.NewLine);
                    });
                }
            }
            catch { }
        }
    }
}
