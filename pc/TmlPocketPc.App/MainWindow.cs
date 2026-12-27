using System.Diagnostics;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

namespace TmlPocketPc.App;

public sealed class MainWindow : Window
{
    private readonly LauncherConfig _cfg;
    private PerfConfigModel _perf;
    private PatchSettingsModel _patchSettings;
    private LauncherPalette _palette;

    // Root chrome for live theme switching
    private readonly Grid _rootGrid;
    private readonly Border _sidebarBorder;
    private readonly ContentControl _pageHost;
    private readonly List<Border> _themedCards = new();
    private readonly List<Button> _navButtons = new();
    private readonly Dictionary<string, Control> _pages = new();
    private string _activePageKey = "play";

    // Play & Dashboard controls
    private readonly ComboBox _profileCombo;
    private readonly TextBox _newProfileBox;
    private readonly TextBox _tmlBox;
    private readonly TextBox _contentBox;
    private readonly TextBox _dataBox;
    private readonly TextBox _argsBox;
    private readonly TextBlock _statusText;
    private readonly TextBlock _sidebarProfileText;
    private readonly TextBlock _cardTmlStatus;
    private readonly TextBlock _cardContentStatus;
    private readonly TextBlock _cardPerfCoreStatus;
    private readonly TextBlock _cardModsStatus;
    private readonly Button _launchBtn;
    private readonly Button _stopBtn;

    // Mods & Workshop controls
    private readonly TextBox _workshopInput;
    private readonly Button _workshopDlBtn;
    private readonly TextBlock _workshopStatus;
    private readonly TextBox _modSearchBox;
    private readonly StackPanel _modsListPanel;
    private readonly TextBlock _modsSummary;
    private List<ModEntry> _mods = new();

    // All 34 PerfConfig.json controls
    private readonly CheckBox _chkGcLowLat;
    private readonly CheckBox _chkDustCull;
    private readonly CheckBox _chkGoreCull;
    private readonly Slider _dustSlider;
    private readonly TextBlock _dustValue;
    private readonly Slider _lightSlider;
    private readonly TextBlock _lightValue;
    private readonly Slider _rtCadenceSlider;
    private readonly TextBlock _rtCadenceValue;
    private readonly CheckBox _chkTileBatch;
    private readonly CheckBox _chkSpriteFast;
    private readonly CheckBox _chkHotLoop;
    private readonly CheckBox _chkSimd;
    private readonly CheckBox _chkMulticore;
    private readonly CheckBox _chkAssetCache;
    private readonly CheckBox _chkVisualCull;
    private readonly CheckBox _chkLowEndCull;
    private readonly CheckBox _chkThermalAuto;
    private readonly ComboBox _thermalModeCombo;
    private readonly CheckBox _chkCompactMemory;
    private readonly CheckBox _chkPoolAssetBuffers;
    private readonly CheckBox _chkLazyMusic;
    private readonly CheckBox _chkTrimHookMemory;
    private readonly CheckBox _chkLazyTextures;
    private readonly CheckBox _chkBackgroundXnb;
    private readonly CheckBox _chkInterfaceList;
    private readonly CheckBox _chkPreframeSections;
    private readonly CheckBox _chkModPackFixes;
    private readonly CheckBox _chkSpreadWorld;
    private readonly CheckBox _chkBlurLightBg;
    private readonly CheckBox _chkReplayEntity;
    private readonly CheckBox _chkSplitTicks;
    private readonly CheckBox _chkBlockTileSpawns;
    private readonly CheckBox _chkTileStreaming;
    private readonly CheckBox _chkSmoothPlayers;
    private readonly CheckBox _chkWeakPcMode;
    private readonly CheckBox _chkHideOtherAttacks;

    // Patches & ModConfigs controls
    private readonly CheckBox _chkLogPlatform;
    private readonly CheckBox _chkEnablePerfPatch;
    private readonly CheckBox _chkLightweightHost;
    private readonly Slider _sampleMsSlider;
    private readonly TextBlock _sampleMsLabel;
    private readonly ComboBox _consoleKeyCombo;
    private readonly ComboBox _modConfigCombo;
    private readonly TextBox _modConfigEditor;
    private readonly TextBlock _modConfigStatus;

    // Worlds & Players controls
    private readonly StackPanel _worldsListPanel;
    private readonly StackPanel _playersListPanel;
    private readonly TextBlock _libraryStatusText;

    // Benchmarks controls
    private readonly TextBlock _liveBenchText;
    private readonly StackPanel _benchHistoryPanel;

    // Console controls
    private readonly TextBox _consoleBox;

    private Process? _runningProcess;
    private BenchmarkLogger? _benchLogger;
    private string _activeProfile = ProfileManager.DefaultProfileName;

    public MainWindow()
    {
        Title = "tML-Pocket-PC Launcher v0.6.1";
        Width = 1080;
        Height = 720;
        MinWidth = 860;
        MinHeight = 600;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        _cfg = LauncherConfig.LoadOrDetect();
        _perf = PerfConfigModel.Load(_cfg.DataRoot);
        _patchSettings = PatchSettingsModel.Load(_cfg.DataRoot);
        _palette = LauncherTheme.Resolve(_cfg.ThemeSkin);

        TryLoadWindowIcon();

        // --- ROOT LAYOUT: Sidebar (220px) + Page Host ---
        _rootGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("220,*"),
            Background = _palette.Bg
        };

        var sidebarStack = new StackPanel { Spacing = 6, Margin = new Thickness(14) };

        // Brand Header (Official App Icon + Wordmark)
        var brandRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Margin = new Thickness(0, 4, 0, 12) };
        var appBmp = TryLoadBitmap("avares://TmlPocketPc.App/Assets/app.png");
        if (appBmp != null)
        {
            brandRow.Children.Add(new Image { Source = appBmp, Width = 36, Height = 36 });
        }
        var brandText = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        brandText.Children.Add(new TextBlock { Text = "tML-Pocket-PC", FontSize = 15, FontWeight = FontWeight.Bold });
        brandText.Children.Add(new TextBlock { Text = "v0.6.1 Desktop", FontSize = 11, Opacity = 0.72 });
        brandRow.Children.Add(brandText);
        sidebarStack.Children.Add(brandRow);

        _sidebarProfileText = new TextBlock
        {
            Text = "Profile: Default",
            FontSize = 11,
            Opacity = 0.8,
            Margin = new Thickness(4, 0, 0, 8)
        };
        sidebarStack.Children.Add(_sidebarProfileText);

        AddNavButton(sidebarStack, "play", "Play & Dashboard");
        AddNavButton(sidebarStack, "mods", "Mods & Workshop");
        AddNavButton(sidebarStack, "perf", "Performance (34)");
        AddNavButton(sidebarStack, "patches", "Patches & Configs");
        AddNavButton(sidebarStack, "library", "Worlds & Players");
        AddNavButton(sidebarStack, "bench", "Benchmarks");
        AddNavButton(sidebarStack, "settings", "Appearance & Console");

        _sidebarBorder = new Border
        {
            Background = _palette.Panel,
            BorderBrush = _palette.Edge,
            BorderThickness = new Thickness(0, 0, 1, 0),
            Child = sidebarStack
        };
        Grid.SetColumn(_sidebarBorder, 0);
        _rootGrid.Children.Add(_sidebarBorder);

        _pageHost = new ContentControl();
        Grid.SetColumn(_pageHost, 1);
        _rootGrid.Children.Add(_pageHost);

        // ============================================================
        // PAGE 1: PLAY & DASHBOARD (with official Forest Hero Banner)
        // ============================================================
        var heroGrid = new Grid { Height = 170 };
        var forestBmp = TryLoadBitmap("avares://TmlPocketPc.App/Assets/forest.png");
        if (forestBmp != null)
        {
            heroGrid.Children.Add(new Image { Source = forestBmp, Stretch = Stretch.UniformToFill, Opacity = 0.55 });
        }
        heroGrid.Children.Add(new Border
        {
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(Color.Parse("#44000000"), 0),
                    new GradientStop(Color.Parse("#CC101512"), 1)
                }
            }
        });

        _launchBtn = new Button
        {
            Content = "Launch tML-Pocket-PC",
            Padding = new Thickness(22, 11),
            FontSize = 14,
            FontWeight = FontWeight.Bold,
            Background = _palette.Accent,
            Foreground = _palette.AccentInk,
            CornerRadius = new CornerRadius(10)
        };
        _launchBtn.Click += (_, _) => LaunchGame();

        _stopBtn = new Button
        {
            Content = "Stop",
            Padding = new Thickness(16, 11),
            IsEnabled = false,
            CornerRadius = new CornerRadius(10)
        };
        _stopBtn.Click += (_, _) => StopGame();

        var heroOverlay = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(20, 16),
            Spacing = 10
        };
        var wordmarkBmp = TryLoadBitmap("avares://TmlPocketPc.App/Assets/wordmark.png");
        if (wordmarkBmp != null)
        {
            heroOverlay.Children.Add(new Image { Source = wordmarkBmp, Height = 34, HorizontalAlignment = HorizontalAlignment.Left });
        }
        else
        {
            heroOverlay.Children.Add(new TextBlock { Text = "tML-Pocket-PC", FontSize = 24, FontWeight = FontWeight.Bold });
        }
        heroOverlay.Children.Add(new TextBlock
        {
            Text = "Multicore tML-Pocket-Patches + Native Rust perf-core Engine",
            FontSize = 12,
            Opacity = 0.88
        });
        heroOverlay.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            Children = { _launchBtn, _stopBtn }
        });
        heroGrid.Children.Add(heroOverlay);

        var heroCard = new Border
        {
            CornerRadius = new CornerRadius(14),
            ClipToBounds = true,
            BorderBrush = _palette.Edge,
            BorderThickness = new Thickness(1),
            Child = heroGrid
        };

        // Status cards row
        _cardTmlStatus = new TextBlock { FontWeight = FontWeight.SemiBold, FontSize = 12 };
        _cardContentStatus = new TextBlock { FontWeight = FontWeight.SemiBold, FontSize = 12 };
        _cardPerfCoreStatus = new TextBlock { FontWeight = FontWeight.SemiBold, FontSize = 12 };
        _cardModsStatus = new TextBlock { FontWeight = FontWeight.SemiBold, FontSize = 12 };

        var statusCardsGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*,*,*")
        };
        AddStatusCard(statusCardsGrid, 0, "tModLoader", _cardTmlStatus, "avares://TmlPocketPc.App/Assets/tmodloader.png");
        AddStatusCard(statusCardsGrid, 1, "Terraria Content", _cardContentStatus, "avares://TmlPocketPc.App/Assets/terraria.png");
        AddStatusCard(statusCardsGrid, 2, "Rust perf-core", _cardPerfCoreStatus, null);
        AddStatusCard(statusCardsGrid, 3, "Mods Enabled", _cardModsStatus, null);

        // Profile & Paths Card
        var profiles = ProfileManager.ListProfiles();
        _profileCombo = new ComboBox
        {
            ItemsSource = profiles,
            SelectedItem = ProfileManager.DefaultProfileName,
            Width = 210
        };
        _profileCombo.SelectionChanged += (_, _) =>
        {
            if (_profileCombo.SelectedItem is string selected)
                SwitchProfile(selected);
        };

        _newProfileBox = new TextBox { Watermark = "New profile (e.g. Calamity-Infernum)", Width = 230 };
        var createProfileBtn = new Button { Content = "+ Create Profile" };
        createProfileBtn.Click += (_, _) =>
        {
            var raw = _newProfileBox.Text?.Trim();
            if (string.IsNullOrWhiteSpace(raw)) return;
            var created = ProfileManager.CreateProfile(raw);
            _newProfileBox.Text = "";
            _profileCombo.ItemsSource = ProfileManager.ListProfiles();
            _profileCombo.SelectedItem = created;
            if (_statusText != null) _statusText.Text = $"Created and switched to profile '{created}'.";
        };

        _tmlBox = new TextBox { Text = _cfg.TmodLoaderPath, Watermark = "Path to tModLoader.dll" };
        _contentBox = new TextBox { Text = _cfg.TerrariaContentPath, Watermark = "Path to Terraria/Content" };
        _dataBox = new TextBox { Text = _cfg.DataRoot, Watermark = "Save & cache directory" };
        _argsBox = new TextBox { Text = _cfg.ExtraArgs, Watermark = "Optional extra tModLoader args (e.g. -skipselect)" };
        _statusText = new TextBlock { Text = "Ready (Self-Contained PC Runtime).", Foreground = Brushes.LightGreen };

        var detectBtn = new Button { Content = "Auto-Detect Steam / GOG" };
        detectBtn.Click += (_, _) =>
        {
            _tmlBox.Text = LauncherConfig.DetectTmodLoader() ?? _tmlBox.Text;
            _contentBox.Text = LauncherConfig.DetectTerrariaContent() ?? _contentBox.Text;
            SaveAllConfig();
            RefreshDashboardStatus();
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
                RefreshDashboardStatus();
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

        var pathsCard = MakeCard(new StackPanel
        {
            Spacing = 8,
            Children =
            {
                new TextBlock { Text = "Instance Profile & Paths", FontSize = 15, FontWeight = FontWeight.Bold },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Children =
                    {
                        new TextBlock { Text = "Profile:", VerticalAlignment = VerticalAlignment.Center },
                        _profileCombo,
                        _newProfileBox,
                        createProfileBtn
                    }
                },
                new TextBlock { Text = "tModLoader.dll Path:", FontSize = 12, Opacity = 0.8 },
                _tmlBox,
                new TextBlock { Text = "Terraria Content Folder:", FontSize = 12, Opacity = 0.8 },
                _contentBox,
                new TextBlock { Text = "Data & Save Root:", FontSize = 12, Opacity = 0.8 },
                _dataBox,
                new TextBlock { Text = "Extra Launch Arguments:", FontSize = 12, Opacity = 0.8 },
                _argsBox,
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Margin = new Thickness(0, 6, 0, 0),
                    Children = { detectBtn, dlTmlBtn, openDataBtn }
                },
                _statusText
            }
        });

        _pages["play"] = new ScrollViewer
        {
            Content = new StackPanel
            {
                Spacing = 14,
                Margin = new Thickness(20),
                Children = { heroCard, statusCardsGrid, pathsCard }
            }
        };

        // ============================================================
        // PAGE 2: MODS & STEAM WORKSHOP DOWNLOADER
        // ============================================================
        _workshopInput = new TextBox
        {
            Watermark = "Steam Workshop ID or URL (e.g. 2824688072 for Calamity Mod)",
            Width = 440
        };
        _workshopDlBtn = new Button
        {
            Content = "Download from Workshop",
            Background = _palette.Accent,
            Foreground = _palette.AccentInk,
            FontWeight = FontWeight.SemiBold
        };
        _workshopStatus = new TextBlock { Text = "Paste a Steam Workshop ID or URL to download .tmod directly into this profile.", FontSize = 12, Opacity = 0.85 };
        _workshopDlBtn.Click += async (_, _) => await DownloadWorkshopModAsync();

        var workshopCard = MakeCard(new StackPanel
        {
            Spacing = 8,
            Children =
            {
                new TextBlock { Text = "Steam Workshop Mod Downloader", FontSize = 15, FontWeight = FontWeight.Bold },
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _workshopInput, _workshopDlBtn } },
                _workshopStatus
            }
        });

        _modSearchBox = new TextBox { Watermark = "Filter installed mods...", Width = 240 };
        _modSearchBox.TextChanged += (_, _) => RedrawModsList();

        var refreshModsBtn = new Button { Content = "Refresh" };
        refreshModsBtn.Click += (_, _) => RefreshMods();

        var enableAllBtn = new Button { Content = "Enable All" };
        enableAllBtn.Click += (_, _) => { foreach (var m in _mods) m.Enabled = true; SaveModsAndRedraw(); };

        var disableAllBtn = new Button { Content = "Disable All" };
        disableAllBtn.Click += (_, _) => { foreach (var m in _mods) m.Enabled = false; SaveModsAndRedraw(); };

        var openModsBtn = new Button { Content = "Open Mods Folder" };
        openModsBtn.Click += (_, _) => OpenFolder(ModManager.GetModsDir(CurrentDataRoot()));

        _modsSummary = new TextBlock { Text = "Scanning Mods folder...", FontWeight = FontWeight.SemiBold };
        _modsListPanel = new StackPanel { Spacing = 6 };

        var modsHeader = new StackPanel
        {
            Spacing = 10,
            Children =
            {
                workshopCard,
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Children = { _modSearchBox, refreshModsBtn, enableAllBtn, disableAllBtn, openModsBtn }
                },
                _modsSummary
            }
        };

        var modsPage = new DockPanel
        {
            Margin = new Thickness(20),
            LastChildFill = true,
            Children =
            {
                modsHeader,
                MakeCard(new ScrollViewer { Content = _modsListPanel })
            }
        };
        DockPanel.SetDock(modsHeader, Dock.Top);
        _pages["mods"] = modsPage;

        // ============================================================
        // PAGE 3: PERFORMANCE — ALL 34 PerfConfig.json SETTINGS
        // ============================================================
        _chkMulticore = new CheckBox { Content = "BigLittleParallelTuning (Multicore Parallel Scheduler)" };
        _chkSimd = new CheckBox { Content = "SimdLightBlur (Rust perf-core SIMD Lighting)" };
        _chkTileBatch = new CheckBox { Content = "TileBatching (Batched Tile Draw Calls)" };
        _chkSpriteFast = new CheckBox { Content = "SpriteBatchFastPath (Fast Sprite Submission)" };
        _chkHotLoop = new CheckBox { Content = "HotLoopPooling (Reduced GC Allocations)" };
        _chkGcLowLat = new CheckBox { Content = "GcSustainedLowLatency (Low-Latency GC)" };
        _chkAssetCache = new CheckBox { Content = "AssetLookupCache (Cached Asset Resolution)" };
        _chkModPackFixes = new CheckBox { Content = "ModPackFixes (Calamity / Infernum / Fargo / InnoVault Fixes)" };
        _chkSpreadWorld = new CheckBox { Content = "SpreadWorldUpdate (Amortize World Tile Updates)" };
        _chkBlurLightBg = new CheckBox { Content = "BlurLightInBackground (Async Background Light Blur)" };
        _chkSplitTicks = new CheckBox { Content = "SplitTicks (Split Heavy Simulation Ticks)" };
        _chkWeakPcMode = new CheckBox { Content = "WeakPcMode (Aggressive Low-End Fast Paths)" };

        _chkDustCull = new CheckBox { Content = "OffscreenDustCulling" };
        _chkGoreCull = new CheckBox { Content = "OffscreenGoreCulling" };
        _chkVisualCull = new CheckBox { Content = "OffscreenVisualDrawCulling" };
        _chkLowEndCull = new CheckBox { Content = "LowEndCullMargins (Tighter Offscreen Margins)" };
        _chkPreframeSections = new CheckBox { Content = "PreframeSections (Pre-frame Map Sections)" };
        _chkReplayEntity = new CheckBox { Content = "ReplayEntityDraws (Entity Draw Replay Cache)" };
        _chkTileStreaming = new CheckBox { Content = "TileStreaming (Streaming Tile Render Chunks)" };
        _chkInterfaceList = new CheckBox { Content = "InterfaceListPerTick (Cache UI Layer List)" };

        _dustValue = new TextBlock();
        _dustSlider = new Slider { Minimum = 100, Maximum = 6000 };
        _dustSlider.PropertyChanged += (_, e) =>
        {
            if (e.Property == Slider.ValueProperty)
                _dustValue.Text = $"MaxActiveDustBudget: {(int)_dustSlider.Value}";
        };

        _lightValue = new TextBlock();
        _lightSlider = new Slider { Minimum = 1, Maximum = 4, IsSnapToTickEnabled = true, TickFrequency = 1 };
        _lightSlider.PropertyChanged += (_, e) =>
        {
            if (e.Property == Slider.ValueProperty)
                _lightValue.Text = $"LightingUpdateBudget (1 = every frame): {(int)_lightSlider.Value}";
        };

        _rtCadenceValue = new TextBlock();
        _rtCadenceSlider = new Slider { Minimum = 1, Maximum = 4, IsSnapToTickEnabled = true, TickFrequency = 1 };
        _rtCadenceSlider.PropertyChanged += (_, e) =>
        {
            if (e.Property == Slider.ValueProperty)
                _rtCadenceValue.Text = $"RenderTargetCadence (1 = every frame): {(int)_rtCadenceSlider.Value}";
        };

        _chkCompactMemory = new CheckBox { Content = "CompactMemory (LOH / Working Set Compaction)" };
        _chkPoolAssetBuffers = new CheckBox { Content = "PoolAssetBuffers (ArrayPool Asset Buffers)" };
        _chkLazyMusic = new CheckBox { Content = "LazyMusic (On-Demand Music Decode)" };
        _chkTrimHookMemory = new CheckBox { Content = "TrimHookMemory (Release Unused MonoMod Metadata)" };
        _chkLazyTextures = new CheckBox { Content = "LazyTextures (Demand-Load Textures)" };
        _chkBackgroundXnb = new CheckBox { Content = "BackgroundXnbPreload (Async XNB Preload)" };

        _chkSmoothPlayers = new CheckBox { Content = "SmoothOtherPlayers (Multiplayer Position Smoothing)" };
        _chkHideOtherAttacks = new CheckBox { Content = "HideOtherPlayersAttacks (Reduce Coop Projectile Overdraw)" };
        _chkBlockTileSpawns = new CheckBox { Content = "BlockClientTileSpawns (Skip Client-Side Tile Spawns)" };
        _chkThermalAuto = new CheckBox { Content = "ThermalAutoStepDown (Automatic Budget Step-Down)" };
        _thermalModeCombo = new ComboBox { ItemsSource = new[] { "off", "light", "on" }, Width = 140 };

        SyncPerfControlsFromModel();

        var presetFlagship = new Button { Content = "Flagship PC" };
        presetFlagship.Click += (_, _) => ApplyPerfPreset("flagship");
        var presetBalanced = new Button { Content = "Balanced" };
        presetBalanced.Click += (_, _) => ApplyPerfPreset("balanced");
        var presetLowEnd = new Button { Content = "Low-End / Potato" };
        presetLowEnd.Click += (_, _) => ApplyPerfPreset("low");
        var savePerfBtn = new Button
        {
            Content = "Save PerfConfig.json",
            Background = _palette.Accent,
            Foreground = _palette.AccentInk,
            FontWeight = FontWeight.SemiBold,
            Padding = new Thickness(16, 8)
        };
        savePerfBtn.Click += (_, _) =>
        {
            SaveAllConfig();
            _statusText.Text = "Saved all 34 PerfConfig.json settings.";
        };

        _pages["perf"] = new ScrollViewer
        {
            Content = new StackPanel
            {
                Spacing = 12,
                Margin = new Thickness(20),
                Children =
                {
                    MakeCard(new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 8,
                        Children =
                        {
                            new TextBlock { Text = "Presets:", FontWeight = FontWeight.Bold, VerticalAlignment = VerticalAlignment.Center },
                            presetFlagship, presetBalanced, presetLowEnd, savePerfBtn
                        }
                    }),
                    MakeCard(new StackPanel
                    {
                        Spacing = 6,
                        Children =
                        {
                            new TextBlock { Text = "1. Multicore & Engine Fast Paths", FontSize = 15, FontWeight = FontWeight.Bold },
                            _chkMulticore, _chkSimd, _chkTileBatch, _chkSpriteFast,
                            _chkHotLoop, _chkGcLowLat, _chkAssetCache, _chkModPackFixes,
                            _chkSpreadWorld, _chkBlurLightBg, _chkSplitTicks, _chkWeakPcMode
                        }
                    }),
                    MakeCard(new StackPanel
                    {
                        Spacing = 6,
                        Children =
                        {
                            new TextBlock { Text = "2. Rendering, Culling & Budgets", FontSize = 15, FontWeight = FontWeight.Bold },
                            _chkDustCull, _chkGoreCull, _chkVisualCull, _chkLowEndCull,
                            _chkPreframeSections, _chkReplayEntity, _chkTileStreaming, _chkInterfaceList,
                            _dustValue, _dustSlider,
                            _lightValue, _lightSlider,
                            _rtCadenceValue, _rtCadenceSlider
                        }
                    }),
                    MakeCard(new StackPanel
                    {
                        Spacing = 6,
                        Children =
                        {
                            new TextBlock { Text = "3. Memory & Asset Loading", FontSize = 15, FontWeight = FontWeight.Bold },
                            _chkCompactMemory, _chkPoolAssetBuffers, _chkLazyMusic,
                            _chkTrimHookMemory, _chkLazyTextures, _chkBackgroundXnb
                        }
                    }),
                    MakeCard(new StackPanel
                    {
                        Spacing = 6,
                        Children =
                        {
                            new TextBlock { Text = "4. Multiplayer & Thermal Step-Down", FontSize = 15, FontWeight = FontWeight.Bold },
                            _chkSmoothPlayers, _chkHideOtherAttacks, _chkBlockTileSpawns, _chkThermalAuto,
                            new StackPanel
                            {
                                Orientation = Orientation.Horizontal,
                                Spacing = 8,
                                Children = { new TextBlock { Text = "ThermalStepDownMode:", VerticalAlignment = VerticalAlignment.Center }, _thermalModeCombo }
                            }
                        }
                    })
                }
            }
        };

        // ============================================================
        // PAGE 4: PATCH SETTINGS & MODCONFIG EDITOR
        // ============================================================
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
            if (_modConfigStatus != null) _modConfigStatus.Text = "Saved userdata/PatchSettings.json.";
        };

        _modConfigCombo = new ComboBox { Width = 320 };
        _modConfigCombo.SelectionChanged += (_, _) => LoadSelectedModConfig();

        var refreshCfgBtn = new Button { Content = "Refresh" };
        refreshCfgBtn.Click += (_, _) => RefreshModConfigs();
        var saveModCfgBtn = new Button { Content = "Save JSON" };
        saveModCfgBtn.Click += (_, _) => SaveSelectedModConfig();
        var openModCfgBtn = new Button { Content = "Open ModConfigs Folder" };
        openModCfgBtn.Click += (_, _) => OpenFolder(Path.Combine(CurrentDataRoot(), "ModConfigs"));

        _modConfigStatus = new TextBlock { Text = "Select a ModConfig JSON file to edit.", FontSize = 12, Opacity = 0.85 };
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
            Spacing = 10,
            Margin = new Thickness(0, 0, 0, 10),
            Children =
            {
                MakeCard(new StackPanel
                {
                    Spacing = 6,
                    Children =
                    {
                        new TextBlock { Text = "Built-in Patch Settings (TML_BUILTIN_PATCH_SETTINGS)", FontSize = 15, FontWeight = FontWeight.Bold },
                        _chkLogPlatform, _chkEnablePerfPatch, _chkLightweightHost,
                        _sampleMsLabel, _sampleMsSlider,
                        new StackPanel
                        {
                            Orientation = Orientation.Horizontal,
                            Spacing = 8,
                            Children = { new TextBlock { Text = "mobile-console readKey:", VerticalAlignment = VerticalAlignment.Center }, _consoleKeyCombo, savePatchBtn }
                        }
                    }
                }),
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Children = { _modConfigCombo, refreshCfgBtn, saveModCfgBtn, openModCfgBtn }
                },
                _modConfigStatus
            }
        };

        var patchesPage = new DockPanel
        {
            Margin = new Thickness(20),
            LastChildFill = true,
            Children = { patchesHeader, _modConfigEditor }
        };
        DockPanel.SetDock(patchesHeader, Dock.Top);
        _pages["patches"] = patchesPage;

        // ============================================================
        // PAGE 5: WORLDS & PLAYERS LIBRARY + BACKUP
        // ============================================================
        _worldsListPanel = new StackPanel { Spacing = 6 };
        _playersListPanel = new StackPanel { Spacing = 6 };
        _libraryStatusText = new TextBlock { Text = "Saves in active profile.", FontSize = 12, Opacity = 0.85 };

        var refreshLibBtn = new Button { Content = "Refresh Saves" };
        refreshLibBtn.Click += (_, _) => RefreshLibrary();
        var openWorldsBtn = new Button { Content = "Open Worlds Folder" };
        openWorldsBtn.Click += (_, _) => OpenFolder(SaveLibraryManager.GetWorldsDir(CurrentDataRoot()));
        var openPlayersBtn = new Button { Content = "Open Players Folder" };
        openPlayersBtn.Click += (_, _) => OpenFolder(SaveLibraryManager.GetPlayersDir(CurrentDataRoot()));
        var backupSavesBtn = new Button
        {
            Content = "Backup Saves (.zip)",
            Background = _palette.Accent,
            Foreground = _palette.AccentInk,
            FontWeight = FontWeight.SemiBold
        };
        backupSavesBtn.Click += (_, _) =>
        {
            try
            {
                var zip = SaveLibraryManager.BackupSavesToZip(CurrentDataRoot(), _activeProfile);
                _libraryStatusText.Text = $"Backup created: {zip}";
            }
            catch (Exception ex)
            {
                _libraryStatusText.Text = $"Backup failed: {ex.Message}";
            }
        };

        var libGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*")
        };
        var worldsCard = MakeCard(new StackPanel
        {
            Spacing = 8,
            Children =
            {
                new TextBlock { Text = "Worlds (.wld)", FontSize = 15, FontWeight = FontWeight.Bold },
                new ScrollViewer { Content = _worldsListPanel, MaxHeight = 420 }
            }
        });
        worldsCard.Margin = new Thickness(0, 0, 6, 0);
        Grid.SetColumn(worldsCard, 0);
        libGrid.Children.Add(worldsCard);

        var playersCard = MakeCard(new StackPanel
        {
            Spacing = 8,
            Children =
            {
                new TextBlock { Text = "Players (.plr)", FontSize = 15, FontWeight = FontWeight.Bold },
                new ScrollViewer { Content = _playersListPanel, MaxHeight = 420 }
            }
        });
        playersCard.Margin = new Thickness(6, 0, 0, 0);
        Grid.SetColumn(playersCard, 1);
        libGrid.Children.Add(playersCard);

        _pages["library"] = new StackPanel
        {
            Spacing = 12,
            Margin = new Thickness(20),
            Children =
            {
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Children = { refreshLibBtn, openWorldsBtn, openPlayersBtn, backupSavesBtn }
                },
                _libraryStatusText,
                libGrid
            }
        };

        // ============================================================
        // PAGE 6: BENCHMARKS
        // ============================================================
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

        var benchHeader = new StackPanel
        {
            Spacing = 10,
            Margin = new Thickness(0, 0, 0, 10),
            Children =
            {
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { refreshBenchBtn, openBenchBtn } },
                MakeCard(_liveBenchText)
            }
        };
        var benchPage = new DockPanel
        {
            Margin = new Thickness(20),
            LastChildFill = true,
            Children = { benchHeader, MakeCard(new ScrollViewer { Content = _benchHistoryPanel }) }
        };
        DockPanel.SetDock(benchHeader, Dock.Top);
        _pages["bench"] = benchPage;

        // ============================================================
        // PAGE 7: APPEARANCE (3 Official Skins) & LIVE CONSOLE
        // ============================================================
        var skinButtons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        foreach (var skin in LauncherTheme.All)
        {
            var btn = new Button { Content = skin.DisplayName, Padding = new Thickness(14, 8) };
            var capturedSkin = skin;
            btn.Click += (_, _) =>
            {
                _cfg.ThemeSkin = capturedSkin.Id;
                _cfg.Save();
                ApplyTheme(capturedSkin);
            };
            skinButtons.Children.Add(btn);
        }

        _consoleBox = new TextBox
        {
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            FontFamily = new FontFamily("Consolas, monospace"),
            FontSize = 12,
            MinHeight = 360
        };
        var clearLogBtn = new Button { Content = "Clear Log" };
        clearLogBtn.Click += (_, _) => _consoleBox.Text = "";
        var exportLogBtn = new Button { Content = "Save Log to File" };
        exportLogBtn.Click += (_, _) =>
        {
            var logPath = Path.Combine(CurrentDataRoot(), $"launcher-log-{DateTime.Now:yyyyMMdd-HHmmss}.txt");
            Directory.CreateDirectory(CurrentDataRoot());
            File.WriteAllText(logPath, _consoleBox.Text ?? "");
            _statusText.Text = $"Log saved to {logPath}";
        };

        var settingsHeader = new StackPanel
        {
            Spacing = 10,
            Margin = new Thickness(0, 0, 0, 10),
            Children =
            {
                MakeCard(new StackPanel
                {
                    Spacing = 8,
                    Children =
                    {
                        new TextBlock { Text = "Launcher Skin (from tML-Pocket-Launcher)", FontSize = 15, FontWeight = FontWeight.Bold },
                        skinButtons
                    }
                }),
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { clearLogBtn, exportLogBtn } }
            }
        };

        var settingsPage = new DockPanel
        {
            Margin = new Thickness(20),
            LastChildFill = true,
            Children = { settingsHeader, _consoleBox }
        };
        DockPanel.SetDock(settingsHeader, Dock.Top);
        _pages["settings"] = settingsPage;

        Content = _rootGrid;

        SwitchPage("play");
        RefreshMods();
        RefreshModConfigs();
        RefreshLibrary();
        RefreshBenchmarks();
        RefreshDashboardStatus();
    }

    private void TryLoadWindowIcon()
    {
        try
        {
            using var stream = AssetLoader.Open(new Uri("avares://TmlPocketPc.App/Assets/app.png"));
            Icon = new WindowIcon(stream);
        }
        catch { }
    }

    private static Bitmap? TryLoadBitmap(string uri)
    {
        try
        {
            using var stream = AssetLoader.Open(new Uri(uri));
            return new Bitmap(stream);
        }
        catch
        {
            return null;
        }
    }

    private Border MakeCard(Control child)
    {
        var card = new Border
        {
            Background = _palette.Panel,
            BorderBrush = _palette.Edge,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(14),
            Child = child
        };
        _themedCards.Add(card);
        return card;
    }

    private void AddStatusCard(Grid grid, int col, string title, TextBlock valueBlock, string? iconUri)
    {
        var header = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        if (iconUri != null)
        {
            var bmp = TryLoadBitmap(iconUri);
            if (bmp != null)
                header.Children.Add(new Image { Source = bmp, Width = 18, Height = 18 });
        }
        header.Children.Add(new TextBlock { Text = title, FontSize = 11, Opacity = 0.75, VerticalAlignment = VerticalAlignment.Center });

        var card = MakeCard(new StackPanel
        {
            Spacing = 6,
            Children = { header, valueBlock }
        });
        card.Margin = new Thickness(col == 0 ? 0 : 5, 0, col == 3 ? 0 : 5, 0);
        Grid.SetColumn(card, col);
        grid.Children.Add(card);
    }

    private void AddNavButton(StackPanel sidebar, string key, string label)
    {
        var btn = new Button
        {
            Content = label,
            Tag = key,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(12, 9),
            CornerRadius = new CornerRadius(8),
            Background = Brushes.Transparent
        };
        btn.Click += (_, _) => SwitchPage(key);
        _navButtons.Add(btn);
        sidebar.Children.Add(btn);
    }

    private void SwitchPage(string key)
    {
        _activePageKey = key;
        if (_pages.TryGetValue(key, out var page))
            _pageHost.Content = page;

        foreach (var btn in _navButtons)
        {
            var isSelected = (btn.Tag as string) == key;
            btn.Background = isSelected ? _palette.Selected : Brushes.Transparent;
            btn.FontWeight = isSelected ? FontWeight.Bold : FontWeight.Normal;
        }
    }

    private void ApplyTheme(LauncherPalette palette)
    {
        _palette = palette;
        _rootGrid.Background = palette.Bg;
        _sidebarBorder.Background = palette.Panel;
        _sidebarBorder.BorderBrush = palette.Edge;
        _launchBtn.Background = palette.Accent;
        _launchBtn.Foreground = palette.AccentInk;
        _workshopDlBtn.Background = palette.Accent;
        _workshopDlBtn.Foreground = palette.AccentInk;

        foreach (var card in _themedCards)
        {
            card.Background = palette.Panel;
            card.BorderBrush = palette.Edge;
        }
        SwitchPage(_activePageKey);
    }

    private string CurrentDataRoot() =>
        string.IsNullOrWhiteSpace(_dataBox.Text) ? LauncherConfig.DefaultDataRoot() : _dataBox.Text.Trim();

    private void RefreshDashboardStatus()
    {
        var tmlOk = !string.IsNullOrWhiteSpace(_tmlBox.Text) && File.Exists(_tmlBox.Text.Trim());
        _cardTmlStatus.Text = tmlOk ? "Ready" : "Not Found";
        _cardTmlStatus.Foreground = tmlOk ? Brushes.LightGreen : Brushes.Orange;

        var contentOk = !string.IsNullOrWhiteSpace(_contentBox.Text) && Directory.Exists(Path.Combine(_contentBox.Text.Trim(), "Images"));
        _cardContentStatus.Text = contentOk ? "Ready" : "Not Found";
        _cardContentStatus.Foreground = contentOk ? Brushes.LightGreen : Brushes.Orange;

        var nativeName = OperatingSystem.IsWindows() ? "tml_perf_core.dll" : "libtml_perf_core.so";
        var nativeOk = File.Exists(Path.Combine(AppContext.BaseDirectory, "runtime", nativeName))
                    || File.Exists(Path.Combine(AppContext.BaseDirectory, nativeName));
        _cardPerfCoreStatus.Text = nativeOk ? "Loaded (Native)" : "Managed Fallback";
        _cardPerfCoreStatus.Foreground = nativeOk ? Brushes.LightGreen : Brushes.Gold;

        _cardModsStatus.Text = $"{_mods.Count(m => m.Enabled)} / {_mods.Count} Active";
    }

    private void SwitchProfile(string profileName)
    {
        _activeProfile = profileName;
        _sidebarProfileText.Text = $"Profile: {profileName}";
        var root = ProfileManager.GetProfileDataRoot(profileName);
        _dataBox.Text = root;
        _perf = PerfConfigModel.Load(root);
        _patchSettings = PatchSettingsModel.Load(root);
        SyncPerfControlsFromModel();
        SyncPatchControlsFromModel();
        RefreshMods();
        RefreshModConfigs();
        RefreshLibrary();
        RefreshBenchmarks();
        RefreshDashboardStatus();
        _statusText.Text = $"Switched to profile '{profileName}' ({root}).";
    }

    private void SyncPerfControlsFromModel()
    {
        _chkGcLowLat.IsChecked = _perf.GcSustainedLowLatency;
        _chkDustCull.IsChecked = _perf.OffscreenDustCulling;
        _chkGoreCull.IsChecked = _perf.OffscreenGoreCulling;
        _dustSlider.Value = Math.Clamp(_perf.MaxActiveDustBudget, 100, 6000);
        _dustValue.Text = $"MaxActiveDustBudget: {(int)_dustSlider.Value}";
        _lightSlider.Value = Math.Clamp(_perf.LightingUpdateBudget, 1, 4);
        _lightValue.Text = $"LightingUpdateBudget (1 = every frame): {(int)_lightSlider.Value}";
        _rtCadenceSlider.Value = Math.Clamp(_perf.RenderTargetCadence, 1, 4);
        _rtCadenceValue.Text = $"RenderTargetCadence (1 = every frame): {(int)_rtCadenceSlider.Value}";
        _chkTileBatch.IsChecked = _perf.TileBatching;
        _chkSpriteFast.IsChecked = _perf.SpriteBatchFastPath;
        _chkHotLoop.IsChecked = _perf.HotLoopPooling;
        _chkSimd.IsChecked = _perf.SimdLightBlur;
        _chkMulticore.IsChecked = _perf.BigLittleParallelTuning;
        _chkAssetCache.IsChecked = _perf.AssetLookupCache;
        _chkVisualCull.IsChecked = _perf.OffscreenVisualDrawCulling;
        _chkLowEndCull.IsChecked = _perf.LowEndCullMargins;
        _chkThermalAuto.IsChecked = _perf.ThermalAutoStepDown;
        _thermalModeCombo.SelectedItem = _perf.ThermalStepDownMode;
        _chkCompactMemory.IsChecked = _perf.CompactMemory;
        _chkPoolAssetBuffers.IsChecked = _perf.PoolAssetBuffers;
        _chkLazyMusic.IsChecked = _perf.LazyMusic;
        _chkTrimHookMemory.IsChecked = _perf.TrimHookMemory;
        _chkLazyTextures.IsChecked = _perf.LazyTextures;
        _chkBackgroundXnb.IsChecked = _perf.BackgroundXnbPreload;
        _chkInterfaceList.IsChecked = _perf.InterfaceListPerTick;
        _chkPreframeSections.IsChecked = _perf.PreframeSections;
        _chkModPackFixes.IsChecked = _perf.ModPackFixes;
        _chkSpreadWorld.IsChecked = _perf.SpreadWorldUpdate;
        _chkBlurLightBg.IsChecked = _perf.BlurLightInBackground;
        _chkReplayEntity.IsChecked = _perf.ReplayEntityDraws;
        _chkSplitTicks.IsChecked = _perf.SplitTicks;
        _chkBlockTileSpawns.IsChecked = _perf.BlockClientTileSpawns;
        _chkTileStreaming.IsChecked = _perf.TileStreaming;
        _chkSmoothPlayers.IsChecked = _perf.SmoothOtherPlayers;
        _chkWeakPcMode.IsChecked = _perf.WeakPcMode;
        _chkHideOtherAttacks.IsChecked = _perf.HideOtherPlayersAttacks;
    }

    private void ApplyPerfPreset(string tier)
    {
        if (tier == "flagship")
        {
            _perf = new PerfConfigModel
            {
                MaxActiveDustBudget = 6000, LightingUpdateBudget = 1, RenderTargetCadence = 1,
                LowEndCullMargins = false, WeakPcMode = false, LazyTextures = false,
                SpreadWorldUpdate = false, SplitTicks = false, HideOtherPlayersAttacks = false
            };
        }
        else if (tier == "balanced")
        {
            _perf = new PerfConfigModel
            {
                MaxActiveDustBudget = 2500, LightingUpdateBudget = 1, RenderTargetCadence = 1,
                LowEndCullMargins = false, WeakPcMode = false, LazyTextures = true,
                SpreadWorldUpdate = true, SplitTicks = false, HideOtherPlayersAttacks = false
            };
        }
        else
        {
            _perf = new PerfConfigModel
            {
                MaxActiveDustBudget = 600, LightingUpdateBudget = 2, RenderTargetCadence = 2,
                LowEndCullMargins = true, WeakPcMode = true, LazyTextures = true,
                SpreadWorldUpdate = true, SplitTicks = true, ReplayEntityDraws = true,
                HideOtherPlayersAttacks = true, ThermalAutoStepDown = true, ThermalStepDownMode = "light"
            };
        }
        SyncPerfControlsFromModel();
        SaveAllConfig();
        _statusText.Text = $"Applied '{tier}' performance preset.";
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

    private void RefreshMods()
    {
        _mods = ModManager.LoadMods(CurrentDataRoot());
        RedrawModsList();
        RefreshDashboardStatus();
    }

    private void SaveModsAndRedraw()
    {
        ModManager.SaveEnabled(CurrentDataRoot(), _mods);
        RedrawModsList();
        RefreshDashboardStatus();
    }

    private void RedrawModsList()
    {
        _modsListPanel.Children.Clear();
        var filter = _modSearchBox.Text?.Trim() ?? "";
        var visible = string.IsNullOrWhiteSpace(filter)
            ? _mods
            : _mods.Where(m => m.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)).ToList();

        int enabledCount = _mods.Count(m => m.Enabled);
        _modsSummary.Text = $"{_mods.Count} mod(s) installed ({enabledCount} enabled) — showing {visible.Count}";

        if (visible.Count == 0)
        {
            _modsListPanel.Children.Add(new TextBlock
            {
                Text = _mods.Count == 0
                    ? "No .tmod files found yet. Use the Workshop downloader above or drop .tmod files into the Mods folder."
                    : "No mods match your filter.",
                Opacity = 0.65
            });
            return;
        }

        foreach (var mod in visible)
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
                _modsSummary.Text = $"{_mods.Count} mod(s) installed ({_mods.Count(m => m.Enabled)} enabled) — showing {visible.Count}";
                RefreshDashboardStatus();
            };
            _modsListPanel.Children.Add(cb);
        }
    }

    private void RefreshModConfigs()
    {
        var dir = Path.Combine(CurrentDataRoot(), "ModConfigs");
        Directory.CreateDirectory(dir);
        var files = Directory.GetFiles(dir, "*.json").Select(Path.GetFileName).OrderBy(n => n).ToList();
        _modConfigCombo.ItemsSource = files;
        if (files.Count > 0) _modConfigCombo.SelectedIndex = 0;
        else _modConfigEditor.Text = "";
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
            File.WriteAllText(Path.Combine(CurrentDataRoot(), "ModConfigs", name), text);
            _modConfigStatus.Text = $"Saved valid JSON to {name}.";
        }
        catch (Exception ex)
        {
            _modConfigStatus.Text = $"Invalid JSON: {ex.Message}";
        }
    }

    private void RefreshLibrary()
    {
        var worlds = SaveLibraryManager.LoadWorlds(CurrentDataRoot());
        var players = SaveLibraryManager.LoadPlayers(CurrentDataRoot());

        _worldsListPanel.Children.Clear();
        if (worlds.Count == 0)
            _worldsListPanel.Children.Add(new TextBlock { Text = "No .wld files yet.", Opacity = 0.65 });
        else
            foreach (var w in worlds)
                _worldsListPanel.Children.Add(new TextBlock { Text = $"{w.Name}  ({w.SizeBytes / 1024.0:F0} KB)  •  {w.LastWriteLocal:g}", FontSize = 12 });

        _playersListPanel.Children.Clear();
        if (players.Count == 0)
            _playersListPanel.Children.Add(new TextBlock { Text = "No .plr files yet.", Opacity = 0.65 });
        else
            foreach (var p in players)
                _playersListPanel.Children.Add(new TextBlock { Text = $"{p.Name}  ({p.SizeBytes / 1024.0:F1} KB)  •  {p.LastWriteLocal:g}", FontSize = 12 });

        _libraryStatusText.Text = $"{worlds.Count} world(s) and {players.Count} player(s) in profile '{_activeProfile}'.";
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
                Opacity = 0.65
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

        _perf.GcSustainedLowLatency = _chkGcLowLat.IsChecked == true;
        _perf.OffscreenDustCulling = _chkDustCull.IsChecked == true;
        _perf.OffscreenGoreCulling = _chkGoreCull.IsChecked == true;
        _perf.MaxActiveDustBudget = (int)_dustSlider.Value;
        _perf.LightingUpdateBudget = (int)_lightSlider.Value;
        _perf.RenderTargetCadence = (int)_rtCadenceSlider.Value;
        _perf.TileBatching = _chkTileBatch.IsChecked == true;
        _perf.SpriteBatchFastPath = _chkSpriteFast.IsChecked == true;
        _perf.HotLoopPooling = _chkHotLoop.IsChecked == true;
        _perf.SimdLightBlur = _chkSimd.IsChecked == true;
        _perf.BigLittleParallelTuning = _chkMulticore.IsChecked == true;
        _perf.AssetLookupCache = _chkAssetCache.IsChecked == true;
        _perf.OffscreenVisualDrawCulling = _chkVisualCull.IsChecked == true;
        _perf.LowEndCullMargins = _chkLowEndCull.IsChecked == true;
        _perf.ThermalAutoStepDown = _chkThermalAuto.IsChecked == true;
        _perf.ThermalStepDownMode = _thermalModeCombo.SelectedItem?.ToString() ?? "off";
        _perf.CompactMemory = _chkCompactMemory.IsChecked == true;
        _perf.PoolAssetBuffers = _chkPoolAssetBuffers.IsChecked == true;
        _perf.LazyMusic = _chkLazyMusic.IsChecked == true;
        _perf.TrimHookMemory = _chkTrimHookMemory.IsChecked == true;
        _perf.LazyTextures = _chkLazyTextures.IsChecked == true;
        _perf.BackgroundXnbPreload = _chkBackgroundXnb.IsChecked == true;
        _perf.InterfaceListPerTick = _chkInterfaceList.IsChecked == true;
        _perf.PreframeSections = _chkPreframeSections.IsChecked == true;
        _perf.ModPackFixes = _chkModPackFixes.IsChecked == true;
        _perf.SpreadWorldUpdate = _chkSpreadWorld.IsChecked == true;
        _perf.BlurLightInBackground = _chkBlurLightBg.IsChecked == true;
        _perf.ReplayEntityDraws = _chkReplayEntity.IsChecked == true;
        _perf.SplitTicks = _chkSplitTicks.IsChecked == true;
        _perf.BlockClientTileSpawns = _chkBlockTileSpawns.IsChecked == true;
        _perf.TileStreaming = _chkTileStreaming.IsChecked == true;
        _perf.SmoothOtherPlayers = _chkSmoothPlayers.IsChecked == true;
        _perf.WeakPcMode = _chkWeakPcMode.IsChecked == true;
        _perf.HideOtherPlayersAttacks = _chkHideOtherAttacks.IsChecked == true;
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

        var hostName = OperatingSystem.IsWindows() ? "TmlPocketPc.exe" : "TmlPocketPc";
        var runtimeCandidate = Path.Combine(AppContext.BaseDirectory, "runtime", hostName);
        var hostExe = File.Exists(runtimeCandidate) ? runtimeCandidate : Path.Combine(AppContext.BaseDirectory, hostName);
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
            WorkingDirectory = Path.GetDirectoryName(hostExe) ?? AppContext.BaseDirectory,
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
            RefreshLibrary();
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
