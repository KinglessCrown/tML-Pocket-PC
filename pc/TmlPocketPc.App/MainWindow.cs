using System.Diagnostics;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace TmlPocketPc.App;

public sealed class MainWindow : Window
{
    private readonly LauncherConfig _cfg;
    private PerfConfigModel _perf;
    private PatchSettingsModel _patchSettings;

    private readonly ComboBox _profileCombo;
    private readonly TextBox _newProfileBox;
    private readonly TextBox _tmlBox;
    private readonly TextBox _contentBox;
    private readonly TextBox _dataBox;
    private readonly TextBox _argsBox;
    private readonly TextBlock _statusText;
    private readonly Button _launchBtn;
    private readonly Button _stopBtn;
    private readonly TextBox _consoleBox;

    // Perf controls
    private readonly CheckBox _chkMulticore;
    private readonly CheckBox _chkSimd;
    private readonly CheckBox _chkTileBatch;
    private readonly CheckBox _chkSpriteFast;
    private readonly CheckBox _chkHotLoop;
    private readonly CheckBox _chkGcLowLat;
    private readonly CheckBox _chkAssetCache;
    private readonly CheckBox _chkDustCull;
    private readonly CheckBox _chkVisualCull;
    private readonly Slider _dustSlider;
    private readonly TextBlock _dustValue;
    private readonly Slider _lightSlider;
    private readonly TextBlock _lightValue;

    // Mods & Workshop tab controls
    private readonly TextBox _workshopInput;
    private readonly Button _workshopDlBtn;
    private readonly TextBlock _workshopStatus;
    private readonly StackPanel _modsListPanel;
    private readonly TextBlock _modsSummary;
    private List<ModEntry> _mods = new();

    // Patches & ModConfigs tab controls
    private readonly CheckBox _chkLogPlatform;
    private readonly CheckBox _chkEnablePerfPatch;
    private readonly CheckBox _chkLightweightHost;
    private readonly Slider _sampleMsSlider;
    private readonly TextBlock _sampleMsLabel;
    private readonly ComboBox _consoleKeyCombo;
    private readonly ComboBox _modConfigCombo;
    private readonly TextBox _modConfigEditor;
    private readonly TextBlock _modConfigStatus;

    // Benchmarks tab controls
    private readonly TextBlock _liveBenchText;
    private readonly StackPanel _benchHistoryPanel;

    private Process? _runningProcess;
    private BenchmarkLogger? _benchLogger;
    private string _activeProfile = ProfileManager.DefaultProfileName;

    public MainWindow()
    {
        Title = "tML-Pocket-PC Launcher v0.5.0";
        Width = 960;
        Height = 700;
        MinWidth = 780;
        MinHeight = 580;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        _cfg = LauncherConfig.LoadOrDetect();
        _perf = PerfConfigModel.Load(_cfg.DataRoot);
        _patchSettings = PatchSettingsModel.Load(_cfg.DataRoot);

        // --- TAB 1: PLAY & PROFILES ---
        var profiles = ProfileManager.ListProfiles();
        _profileCombo = new ComboBox
        {
            ItemsSource = profiles,
            SelectedItem = ProfileManager.DefaultProfileName,
            Width = 220
        };
        _profileCombo.SelectionChanged += (_, _) =>
        {
            if (_profileCombo.SelectedItem is string selected)
                SwitchProfile(selected);
        };

        _newProfileBox = new TextBox { Watermark = "New profile name (e.g. Calamity-Infernum)", Width = 240 };
        var createProfileBtn = new Button { Content = "+ Create Profile" };
        createProfileBtn.Click += (_, _) =>
        {
            var raw = _newProfileBox.Text?.Trim();
            if (string.IsNullOrWhiteSpace(raw)) return;
            var created = ProfileManager.CreateProfile(raw);
            _newProfileBox.Text = "";
            var updated = ProfileManager.ListProfiles();
            _profileCombo.ItemsSource = updated;
            _profileCombo.SelectedItem = created;
            _statusText.Text = $"Created and switched to profile '{created}'.";
        };

        _tmlBox = new TextBox { Text = _cfg.TmodLoaderPath, Watermark = "Path to tModLoader.dll" };
        _contentBox = new TextBox { Text = _cfg.TerrariaContentPath, Watermark = "Path to Terraria/Content" };
        _dataBox = new TextBox { Text = _cfg.DataRoot, Watermark = "Save & cache directory" };
        _argsBox = new TextBox { Text = _cfg.ExtraArgs, Watermark = "Optional extra tModLoader args (e.g. -skipselect)" };
        _statusText = new TextBlock { Text = "Ready (Self-Contained PC Runtime).", Foreground = Brushes.LightGreen, Margin = new Thickness(0, 6, 0, 0) };

        var detectBtn = new Button { Content = "Auto-Detect Steam / GOG" };
        detectBtn.Click += (_, _) =>
        {
            _tmlBox.Text = LauncherConfig.DetectTmodLoader() ?? _tmlBox.Text;
            _contentBox.Text = LauncherConfig.DetectTerrariaContent() ?? _contentBox.Text;
            _statusText.Text = "Auto-detection complete.";
        };

        var dlTmlBtn = new Button { Content = "Download Latest tModLoader" };
        dlTmlBtn.Click += async (_, _) =>
        {
            dlTmlBtn.IsEnabled = false;
            try
            {
                var dll = await TmlDownloader.DownloadLatestAsync(CurrentDataRoot(), msg =>
                    Dispatcher.UIThread.Post(() => { _statusText.Text = msg; AppendLog(msg); }));
                _tmlBox.Text = dll;
                SaveAllConfig();
                _statusText.Text = $"tModLoader ready at {dll}";
            }
            catch (Exception ex)
            {
                _statusText.Text = $"tML download failed: {ex.Message}";
                AppendLog("[ERR] " + ex);
            }
            finally
            {
                dlTmlBtn.IsEnabled = true;
            }
        };

        var openDataBtn = new Button { Content = "Open Data Folder" };
        openDataBtn.Click += (_, _) => OpenFolder(CurrentDataRoot());

        _launchBtn = new Button
        {
            Content = "Launch tML-Pocket-PC",
            Padding = new Thickness(20, 10),
            FontWeight = FontWeight.Bold,
            Background = new SolidColorBrush(Color.Parse("#2E7D32")),
            Foreground = Brushes.White
        };
        _launchBtn.Click += (_, _) => LaunchGame();

        _stopBtn = new Button
        {
            Content = "Stop",
            Padding = new Thickness(16, 10),
            IsEnabled = false
        };
        _stopBtn.Click += (_, _) => StopGame();

        var playPanel = new ScrollViewer
        {
            Content = new StackPanel
            {
                Spacing = 10,
                Margin = new Thickness(16),
                Children =
                {
                    new TextBlock { Text = "tML-Pocket-PC — Multicore & Rust Perf-Core Desktop Launcher", FontSize = 18, FontWeight = FontWeight.Bold },
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 8,
                        Children =
                        {
                            new TextBlock { Text = "Instance Profile:", VerticalAlignment = VerticalAlignment.Center },
                            _profileCombo,
                            _newProfileBox,
                            createProfileBtn
                        }
                    },
                    new TextBlock { Text = "tModLoader.dll Path:" },
                    _tmlBox,
                    new TextBlock { Text = "Terraria Content Folder:" },
                    _contentBox,
                    new TextBlock { Text = "Data & Save Root:" },
                    _dataBox,
                    new TextBlock { Text = "Extra Launch Arguments:" },
                    _argsBox,
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 10,
                        Margin = new Thickness(0, 8, 0, 0),
                        Children = { _launchBtn, _stopBtn, detectBtn, dlTmlBtn, openDataBtn }
                    },
                    _statusText
                }
            }
        };

        // --- TAB 2: MODS & STEAM WORKSHOP DOWNLOADER ---
        _workshopInput = new TextBox
        {
            Watermark = "Steam Workshop ID or URL (e.g. 2824688072 for Calamity Mod)",
            Width = 460
        };
        _workshopDlBtn = new Button
        {
            Content = "Download from Workshop",
            Background = new SolidColorBrush(Color.Parse("#1565C0")),
            Foreground = Brushes.White
        };
        _workshopStatus = new TextBlock { Text = "Enter a Steam Workshop ID or URL to download .tmod directly into this profile.", Foreground = Brushes.LightSkyBlue };
        _workshopDlBtn.Click += async (_, _) => await DownloadWorkshopModAsync();

        var workshopBar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(0, 0, 0, 6),
            Children = { _workshopInput, _workshopDlBtn }
        };

        _modsSummary = new TextBlock { Text = "Scanning Mods folder...", FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 8, 0, 4) };
        _modsListPanel = new StackPanel { Spacing = 6 };

        var refreshModsBtn = new Button { Content = "Refresh Mods" };
        refreshModsBtn.Click += (_, _) => RefreshMods();

        var enableAllBtn = new Button { Content = "Enable All" };
        enableAllBtn.Click += (_, _) => { foreach (var m in _mods) m.Enabled = true; SaveModsAndRedraw(); };

        var disableAllBtn = new Button { Content = "Disable All" };
        disableAllBtn.Click += (_, _) => { foreach (var m in _mods) m.Enabled = false; SaveModsAndRedraw(); };

        var openModsBtn = new Button { Content = "Open Mods Folder" };
        openModsBtn.Click += (_, _) => OpenFolder(ModManager.GetModsDir(CurrentDataRoot()));

        var modsToolbar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(0, 6, 0, 6),
            Children = { refreshModsBtn, enableAllBtn, disableAllBtn, openModsBtn }
        };

        var modsTabPanel = new DockPanel
        {
            Margin = new Thickness(16),
            LastChildFill = true,
            Children =
            {
                workshopBar,
                _workshopStatus,
                modsToolbar,
                _modsSummary,
                new ScrollViewer { Content = _modsListPanel, Margin = new Thickness(0, 6, 0, 0) }
            }
        };
        DockPanel.SetDock(workshopBar, Dock.Top);
        DockPanel.SetDock(_workshopStatus, Dock.Top);
        DockPanel.SetDock(modsToolbar, Dock.Top);
        DockPanel.SetDock(_modsSummary, Dock.Top);

        // --- TAB 3: PERFORMANCE & MULTICORE ---
        _chkMulticore = new CheckBox { Content = "Multicore Parallel Tuning (BigLittleParallelTuning)" };
        _chkSimd = new CheckBox { Content = "SIMD Light Blur (Rust perf-core)" };
        _chkTileBatch = new CheckBox { Content = "Tile Draw Batching" };
        _chkSpriteFast = new CheckBox { Content = "SpriteBatch Fast Path" };
        _chkHotLoop = new CheckBox { Content = "Hot Loop Pooling (Reduced GC)" };
        _chkGcLowLat = new CheckBox { Content = "GC Sustained Low Latency" };
        _chkAssetCache = new CheckBox { Content = "Asset Lookup Cache" };
        _chkDustCull = new CheckBox { Content = "Offscreen Dust & Gore Culling" };
        _chkVisualCull = new CheckBox { Content = "Offscreen Visual Draw Culling" };

        _dustValue = new TextBlock();
        _dustSlider = new Slider { Minimum = 100, Maximum = 6000 };
        _dustSlider.PropertyChanged += (_, e) =>
        {
            if (e.Property == Slider.ValueProperty)
                _dustValue.Text = $"Max Active Dust Budget: {(int)_dustSlider.Value}";
        };

        _lightValue = new TextBlock();
        _lightSlider = new Slider { Minimum = 1, Maximum = 4, IsSnapToTickEnabled = true, TickFrequency = 1 };
        _lightSlider.PropertyChanged += (_, e) =>
        {
            if (e.Property == Slider.ValueProperty)
                _lightValue.Text = $"Lighting Update Cadence (1 = every frame): {(int)_lightSlider.Value}";
        };

        SyncPerfControlsFromModel();

        var presetFlagship = new Button { Content = "Flagship PC" };
        presetFlagship.Click += (_, _) => ApplyPerfPreset(6000, 1, true, true);

        var presetBalanced = new Button { Content = "Balanced" };
        presetBalanced.Click += (_, _) => ApplyPerfPreset(2500, 1, true, true);

        var presetLowEnd = new Button { Content = "Low-End / Potato" };
        presetLowEnd.Click += (_, _) => ApplyPerfPreset(600, 2, true, true);

        var savePerfBtn = new Button { Content = "Save PerfConfig.json", Padding = new Thickness(16, 8) };
        savePerfBtn.Click += (_, _) =>
        {
            SaveAllConfig();
            _statusText.Text = "Saved PerfConfig.json.";
        };

        var perfPanel = new ScrollViewer
        {
            Content = new StackPanel
            {
                Spacing = 8,
                Margin = new Thickness(16),
                Children =
                {
                    new TextBlock { Text = "tML-Pocket-Patches & Multicore Settings", FontSize = 16, FontWeight = FontWeight.Bold },
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 8,
                        Children = { new TextBlock { Text = "Presets:", VerticalAlignment = VerticalAlignment.Center }, presetFlagship, presetBalanced, presetLowEnd }
                    },
                    _chkMulticore, _chkSimd, _chkTileBatch, _chkSpriteFast,
                    _chkHotLoop, _chkGcLowLat, _chkAssetCache, _chkDustCull, _chkVisualCull,
                    _dustValue, _dustSlider,
                    _lightValue, _lightSlider,
                    savePerfBtn
                }
            }
        };

        // --- TAB 4: PATCH SETTINGS & MODCONFIG EDITOR ---
        _chkLogPlatform = new CheckBox { Content = "mobile-base: Log platform and paths at startup" };
        _chkEnablePerfPatch = new CheckBox { Content = "mobile-perf: Enable Performance Optimization Suite" };
        _chkLightweightHost = new CheckBox { Content = "mobile-hosting: Lightweight Hosting (experimental)" };

        _sampleMsLabel = new TextBlock();
        _sampleMsSlider = new Slider { Minimum = 250, Maximum = 2000, TickFrequency = 250, IsSnapToTickEnabled = true };
        _sampleMsSlider.PropertyChanged += (_, e) =>
        {
            if (e.Property == Slider.ValueProperty)
                _sampleMsLabel.Text = $"mobile-fullscreen: Frame statistics sampling interval ({(int)_sampleMsSlider.Value} ms)";
        };

        _consoleKeyCombo = new ComboBox { ItemsSource = new[] { "Enter", "Space", "Escape" }, Width = 140 };
        SyncPatchControlsFromModel();

        var savePatchBtn = new Button { Content = "Save Patch Settings" };
        savePatchBtn.Click += (_, _) =>
        {
            SaveAllConfig();
            _modConfigStatus.Text = "Saved userdata/PatchSettings.json.";
        };

        _modConfigCombo = new ComboBox { Width = 340 };
        _modConfigCombo.SelectionChanged += (_, _) => LoadSelectedModConfig();

        var refreshCfgBtn = new Button { Content = "Refresh ModConfigs" };
        refreshCfgBtn.Click += (_, _) => RefreshModConfigs();

        var saveModCfgBtn = new Button { Content = "Save JSON" };
        saveModCfgBtn.Click += (_, _) => SaveSelectedModConfig();

        var openModCfgBtn = new Button { Content = "Open ModConfigs Folder" };
        openModCfgBtn.Click += (_, _) => OpenFolder(Path.Combine(CurrentDataRoot(), "ModConfigs"));

        _modConfigStatus = new TextBlock { Text = "Select a ModConfig JSON file to edit.", Foreground = Brushes.LightSkyBlue };
        _modConfigEditor = new TextBox
        {
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            FontFamily = new FontFamily("Consolas, monospace"),
            FontSize = 12,
            MinHeight = 240
        };

        var patchesHeader = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                new TextBlock { Text = "Built-in Patch Settings (TML_BUILTIN_PATCH_SETTINGS)", FontSize = 15, FontWeight = FontWeight.Bold },
                _chkLogPlatform,
                _chkEnablePerfPatch,
                _chkLightweightHost,
                _sampleMsLabel,
                _sampleMsSlider,
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Children = { new TextBlock { Text = "mobile-console readKey:", VerticalAlignment = VerticalAlignment.Center }, _consoleKeyCombo, savePatchBtn }
                },
                new TextBlock { Text = "ModConfig JSON Editor", FontSize = 15, FontWeight = FontWeight.Bold, Margin = new Thickness(0, 10, 0, 0) },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Children = { _modConfigCombo, refreshCfgBtn, saveModCfgBtn, openModCfgBtn }
                },
                _modConfigStatus
            }
        };

        var patchesTabPanel = new DockPanel
        {
            Margin = new Thickness(16),
            LastChildFill = true,
            Children =
            {
                patchesHeader,
                _modConfigEditor
            }
        };
        DockPanel.SetDock(patchesHeader, Dock.Top);

        // --- TAB 5: BENCHMARKS ---
        _liveBenchText = new TextBlock
        {
            Text = "Live Telemetry: Waiting for [MobilePerfStats] samples...",
            FontFamily = new FontFamily("Consolas, monospace"),
            Foreground = Brushes.LightSkyBlue
        };
        _benchHistoryPanel = new StackPanel { Spacing = 6 };

        var refreshBenchBtn = new Button { Content = "Refresh History" };
        refreshBenchBtn.Click += (_, _) => RefreshBenchmarks();

        var openBenchBtn = new Button { Content = "Open Benchmarks Folder" };
        openBenchBtn.Click += (_, _) => OpenFolder(BenchmarkLogger.GetBenchmarksDir(CurrentDataRoot()));

        var benchToolbar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(0, 0, 0, 8),
            Children = { refreshBenchBtn, openBenchBtn }
        };

        var benchTabPanel = new DockPanel
        {
            Margin = new Thickness(16),
            LastChildFill = true,
            Children =
            {
                benchToolbar,
                _liveBenchText,
                new ScrollViewer { Content = _benchHistoryPanel, Margin = new Thickness(0, 10, 0, 0) }
            }
        };
        DockPanel.SetDock(benchToolbar, Dock.Top);
        DockPanel.SetDock(_liveBenchText, Dock.Top);

        // --- TAB 6: LIVE CONSOLE ---
        _consoleBox = new TextBox
        {
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            FontFamily = new FontFamily("Consolas, monospace"),
            FontSize = 12,
            MinHeight = 440
        };
        var clearBtn = new Button { Content = "Clear Log", HorizontalAlignment = HorizontalAlignment.Left };
        clearBtn.Click += (_, _) => _consoleBox.Text = "";

        var consolePanel = new DockPanel
        {
            Margin = new Thickness(12),
            LastChildFill = true,
            Children =
            {
                clearBtn,
                _consoleBox
            }
        };
        DockPanel.SetDock(clearBtn, Dock.Top);

        Content = new TabControl
        {
            Items =
            {
                new TabItem { Header = "Play", Content = playPanel },
                new TabItem { Header = "Mods & Workshop", Content = modsTabPanel },
                new TabItem { Header = "Performance", Content = perfPanel },
                new TabItem { Header = "Patches & Configs", Content = patchesTabPanel },
                new TabItem { Header = "Benchmarks", Content = benchTabPanel },
                new TabItem { Header = "Console", Content = consolePanel }
            }
        };

        RefreshMods();
        RefreshModConfigs();
        RefreshBenchmarks();
    }

    private string CurrentDataRoot() =>
        string.IsNullOrWhiteSpace(_dataBox.Text) ? LauncherConfig.DefaultDataRoot() : _dataBox.Text.Trim();

    private void SwitchProfile(string profileName)
    {
        _activeProfile = profileName;
        var root = ProfileManager.GetProfileDataRoot(profileName);
        _dataBox.Text = root;
        _perf = PerfConfigModel.Load(root);
        _patchSettings = PatchSettingsModel.Load(root);
        SyncPerfControlsFromModel();
        SyncPatchControlsFromModel();
        RefreshMods();
        RefreshModConfigs();
        RefreshBenchmarks();
        _statusText.Text = $"Switched to profile '{profileName}' ({root}).";
    }

    private void SyncPerfControlsFromModel()
    {
        _chkMulticore.IsChecked = _perf.BigLittleParallelTuning;
        _chkSimd.IsChecked = _perf.SimdLightBlur;
        _chkTileBatch.IsChecked = _perf.TileBatching;
        _chkSpriteFast.IsChecked = _perf.SpriteBatchFastPath;
        _chkHotLoop.IsChecked = _perf.HotLoopPooling;
        _chkGcLowLat.IsChecked = _perf.GcSustainedLowLatency;
        _chkAssetCache.IsChecked = _perf.AssetLookupCache;
        _chkDustCull.IsChecked = _perf.OffscreenDustCulling;
        _chkVisualCull.IsChecked = _perf.OffscreenVisualDrawCulling;
        _dustSlider.Value = _perf.MaxActiveDustBudget;
        _dustValue.Text = $"Max Active Dust Budget: {_perf.MaxActiveDustBudget}";
        _lightSlider.Value = _perf.LightingUpdateBudget;
        _lightValue.Text = $"Lighting Update Cadence (1 = every frame): {_perf.LightingUpdateBudget}";
    }

    private void SyncPatchControlsFromModel()
    {
        _chkLogPlatform.IsChecked = _patchSettings.LogPlatform;
        _chkEnablePerfPatch.IsChecked = _patchSettings.EnableMobilePerf;
        _chkLightweightHost.IsChecked = _patchSettings.EnableLightweightHosting;
        _sampleMsSlider.Value = Math.Clamp(_patchSettings.FrameStatsSampleMs, 250, 2000);
        _sampleMsLabel.Text = $"mobile-fullscreen: Frame statistics sampling interval ({(int)_sampleMsSlider.Value} ms)";
        _consoleKeyCombo.SelectedItem = _patchSettings.ConsoleReadKey;
    }

    private async Task DownloadWorkshopModAsync()
    {
        var id = WorkshopDownloader.ExtractWorkshopId(_workshopInput.Text ?? "");
        if (id == null)
        {
            _workshopStatus.Text = "Invalid Workshop ID or URL. Example: 2824688072";
            return;
        }

        _workshopDlBtn.IsEnabled = false;
        _workshopStatus.Text = $"Downloading Workshop item {id}...";
        try
        {
            var installed = await WorkshopDownloader.DownloadModAsync(id, CurrentDataRoot(), msg =>
                Dispatcher.UIThread.Post(() => { _workshopStatus.Text = msg; AppendLog(msg); }));
            _workshopStatus.Text = $"Installed: {Path.GetFileName(installed)}";
            RefreshMods();
        }
        catch (Exception ex)
        {
            _workshopStatus.Text = $"Workshop download failed: {ex.Message}";
            AppendLog("[ERR] " + ex);
        }
        finally
        {
            _workshopDlBtn.IsEnabled = true;
        }
    }

    private void RefreshModConfigs()
    {
        var dir = Path.Combine(CurrentDataRoot(), "ModConfigs");
        Directory.CreateDirectory(dir);
        var files = Directory.GetFiles(dir, "*.json").Select(Path.GetFileName).OrderBy(n => n).ToList();
        _modConfigCombo.ItemsSource = files;
        if (files.Count > 0)
            _modConfigCombo.SelectedIndex = 0;
        else
            _modConfigEditor.Text = "";
    }

    private void LoadSelectedModConfig()
    {
        if (_modConfigCombo.SelectedItem is not string name) return;
        var path = Path.Combine(CurrentDataRoot(), "ModConfigs", name);
        if (File.Exists(path))
        {
            _modConfigEditor.Text = File.ReadAllText(path);
            _modConfigStatus.Text = $"Loaded {name}";
        }
    }

    private void SaveSelectedModConfig()
    {
        if (_modConfigCombo.SelectedItem is not string name) return;
        var text = _modConfigEditor.Text ?? "";
        try
        {
            using var _ = JsonDocument.Parse(text);
            var path = Path.Combine(CurrentDataRoot(), "ModConfigs", name);
            File.WriteAllText(path, text);
            _modConfigStatus.Text = $"Saved valid JSON to {name}.";
        }
        catch (Exception ex)
        {
            _modConfigStatus.Text = $"Invalid JSON: {ex.Message}";
        }
    }

    private void ApplyPerfPreset(int dustBudget, int lightCadence, bool multicore, bool fastPaths)
    {
        _chkMulticore.IsChecked = multicore;
        _chkSimd.IsChecked = fastPaths;
        _chkTileBatch.IsChecked = fastPaths;
        _chkSpriteFast.IsChecked = fastPaths;
        _chkHotLoop.IsChecked = fastPaths;
        _chkGcLowLat.IsChecked = fastPaths;
        _chkAssetCache.IsChecked = fastPaths;
        _chkDustCull.IsChecked = fastPaths;
        _chkVisualCull.IsChecked = fastPaths;
        _dustSlider.Value = dustBudget;
        _lightSlider.Value = lightCadence;
        SaveAllConfig();
        _statusText.Text = $"Applied preset (Dust={dustBudget}, LightCadence={lightCadence}).";
    }

    private void RefreshMods()
    {
        _mods = ModManager.LoadMods(CurrentDataRoot());
        RedrawModsList();
    }

    private void SaveModsAndRedraw()
    {
        ModManager.SaveEnabled(CurrentDataRoot(), _mods);
        RedrawModsList();
    }

    private void RedrawModsList()
    {
        _modsListPanel.Children.Clear();
        int enabledCount = _mods.Count(m => m.Enabled);
        _modsSummary.Text = $"{_mods.Count} mod(s) found ({enabledCount} enabled) in {ModManager.GetModsDir(CurrentDataRoot())}";

        if (_mods.Count == 0)
        {
            _modsListPanel.Children.Add(new TextBlock
            {
                Text = "No .tmod files found yet. Use the Workshop downloader above or drop .tmod files into the Mods folder.",
                Foreground = Brushes.Gray
            });
            return;
        }

        foreach (var mod in _mods)
        {
            var sizeMb = mod.SizeBytes / (1024.0 * 1024.0);
            var cb = new CheckBox
            {
                Content = $"{mod.Name}  ({sizeMb:F2} MB)",
                IsChecked = mod.Enabled
            };
            cb.IsCheckedChanged += (_, _) =>
            {
                mod.Enabled = cb.IsChecked == true;
                ModManager.SaveEnabled(CurrentDataRoot(), _mods);
                _modsSummary.Text = $"{_mods.Count} mod(s) found ({_mods.Count(m => m.Enabled)} enabled) in {ModManager.GetModsDir(CurrentDataRoot())}";
            };
            _modsListPanel.Children.Add(cb);
        }
    }

    private void RefreshBenchmarks()
    {
        _benchHistoryPanel.Children.Clear();
        var history = BenchmarkLogger.LoadHistory(CurrentDataRoot());
        if (history.Count == 0)
        {
            _benchHistoryPanel.Children.Add(new TextBlock
            {
                Text = "No benchmark sessions recorded yet. Launch the game and play for 10+ seconds to capture [MobilePerfStats] telemetry.",
                Foreground = Brushes.Gray
            });
            return;
        }

        foreach (var run in history)
        {
            var text = $"[{run.SessionId}] ({run.Profile})  avg_fps={run.AvgFps:F1} | 1%low={run.Low1Fps:F1} | p95={run.P95Ms:F2}ms | slowest={run.SlowestMs:F2}ms | peak_ram={run.PeakRamMiB:F0}MiB ({run.SampleCount} samples)";
            _benchHistoryPanel.Children.Add(new TextBlock
            {
                Text = text,
                FontFamily = new FontFamily("Consolas, monospace"),
                FontSize = 12
            });
        }
    }

    private void SaveAllConfig()
    {
        _cfg.TmodLoaderPath = _tmlBox.Text?.Trim() ?? "";
        _cfg.TerrariaContentPath = _contentBox.Text?.Trim() ?? "";
        _cfg.DataRoot = CurrentDataRoot();
        _cfg.ExtraArgs = _argsBox.Text?.Trim() ?? "";
        _cfg.Save();

        _perf.BigLittleParallelTuning = _chkMulticore.IsChecked == true;
        _perf.SimdLightBlur = _chkSimd.IsChecked == true;
        _perf.TileBatching = _chkTileBatch.IsChecked == true;
        _perf.SpriteBatchFastPath = _chkSpriteFast.IsChecked == true;
        _perf.HotLoopPooling = _chkHotLoop.IsChecked == true;
        _perf.GcSustainedLowLatency = _chkGcLowLat.IsChecked == true;
        _perf.AssetLookupCache = _chkAssetCache.IsChecked == true;
        _perf.OffscreenDustCulling = _chkDustCull.IsChecked == true;
        _perf.OffscreenGoreCulling = _chkDustCull.IsChecked == true;
        _perf.OffscreenVisualDrawCulling = _chkVisualCull.IsChecked == true;
        _perf.MaxActiveDustBudget = (int)_dustSlider.Value;
        _perf.LightingUpdateBudget = (int)_lightSlider.Value;
        _perf.Save(_cfg.DataRoot);

        _patchSettings.LogPlatform = _chkLogPlatform.IsChecked == true;
        _patchSettings.EnableMobilePerf = _chkEnablePerfPatch.IsChecked == true;
        _patchSettings.EnableLightweightHosting = _chkLightweightHost.IsChecked == true;
        _patchSettings.FrameStatsSampleMs = (int)_sampleMsSlider.Value;
        _patchSettings.ConsoleReadKey = _consoleKeyCombo.SelectedItem?.ToString() ?? "Enter";
        _patchSettings.Save(_cfg.DataRoot);
    }

    private void LaunchGame()
    {
        if (_runningProcess is { HasExited: false }) return;
        SaveAllConfig();

        var hostExe = Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "TmlPocketPc.exe" : "TmlPocketPc");
        if (!File.Exists(hostExe))
        {
            _statusText.Text = $"Missing runtime host: {hostExe}";
            return;
        }

        _benchLogger = new BenchmarkLogger(_cfg.DataRoot, _activeProfile);
        _liveBenchText.Text = "Live Telemetry: Session active, awaiting [MobilePerfStats]...";

        var psi = new ProcessStartInfo
        {
            FileName = hostExe,
            WorkingDirectory = AppContext.BaseDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        psi.Environment["TML_BUILTIN_PATCH_SETTINGS"] = _patchSettings.ToBuiltinEnvJson();
        psi.ArgumentList.Add("--tml");
        psi.ArgumentList.Add(_cfg.TmodLoaderPath);
        psi.ArgumentList.Add("--content");
        psi.ArgumentList.Add(_cfg.TerrariaContentPath);
        psi.ArgumentList.Add("--data");
        psi.ArgumentList.Add(_cfg.DataRoot);
        if (!string.IsNullOrWhiteSpace(_cfg.ExtraArgs))
        {
            foreach (var part in _cfg.ExtraArgs.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                psi.ArgumentList.Add(part);
        }

        _consoleBox.Text = $"[Launcher] Starting {hostExe} (Profile: {_activeProfile})..." + Environment.NewLine;
        _runningProcess = new Process { StartInfo = psi, EnableRaisingEvents = true };
        _runningProcess.OutputDataReceived += (_, e) =>
        {
            if (e.Data == null) return;
            AppendLog(e.Data);
            TryIngestBenchmark(e.Data);
        };
        _runningProcess.ErrorDataReceived += (_, e) => { if (e.Data != null) AppendLog("[ERR] " + e.Data); };
        _runningProcess.Exited += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            var saved = _benchLogger?.FinalizeAndSave();
            _benchLogger = null;
            _launchBtn.IsEnabled = true;
            _stopBtn.IsEnabled = false;
            _statusText.Text = saved != null
                ? $"Exited (code {_runningProcess?.ExitCode}). Benchmark saved ({saved.AvgFps:F1} avg FPS)."
                : $"Exited (code {_runningProcess?.ExitCode}).";
            RefreshBenchmarks();
        });

        _runningProcess.Start();
        _runningProcess.BeginOutputReadLine();
        _runningProcess.BeginErrorReadLine();

        _launchBtn.IsEnabled = false;
        _stopBtn.IsEnabled = true;
        _statusText.Text = $"Running tML-Pocket-PC ({_activeProfile})...";
    }

    private void TryIngestBenchmark(string line)
    {
        if (_benchLogger == null) return;
        double ramMiB = 0;
        try
        {
            if (_runningProcess is { HasExited: false })
            {
                _runningProcess.Refresh();
                ramMiB = _runningProcess.WorkingSet64 / (1024.0 * 1024.0);
            }
        }
        catch { }

        var sample = _benchLogger.TryIngestLine(line, ramMiB);
        if (sample != null)
        {
            Dispatcher.UIThread.Post(() =>
            {
                _liveBenchText.Text = $"Live: fps={sample.Fps:F1} | 1%low={sample.Low1Fps:F1} | p95={sample.P95Ms:F2}ms | max={sample.MaxMs:F2}ms | ram={sample.RamMiB:F0}MiB";
            });
        }
    }

    private void StopGame()
    {
        try
        {
            if (_runningProcess is { HasExited: false })
                _runningProcess.Kill(entireProcessTree: true);
        }
        catch { }
    }

    private void AppendLog(string line)
    {
        Dispatcher.UIThread.Post(() =>
        {
            _consoleBox.Text += line + Environment.NewLine;
            _consoleBox.CaretIndex = _consoleBox.Text.Length;
        });
    }

    private static void OpenFolder(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            if (OperatingSystem.IsWindows())
                Process.Start(new ProcessStartInfo("explorer.exe", path) { UseShellExecute = true });
            else if (OperatingSystem.IsLinux())
                Process.Start(new ProcessStartInfo("xdg-open", path) { UseShellExecute = true });
        }
        catch { }
    }
}
