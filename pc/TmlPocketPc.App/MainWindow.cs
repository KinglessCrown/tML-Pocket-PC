using System.Diagnostics;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;

namespace TmlPocketPc.App;

public sealed partial class MainWindow : Window
{
    private readonly LauncherConfig _cfg;
    private PerfConfigModel _perf;
    private PatchSettingsModel _patchSettings;
    private LauncherPalette _p;

    // Navigation state matching mobile app
    private string _navRoute = "home"; // home, games, mods, manage, tools, settings
    private string _homeTab = "dashboard"; // dashboard, overview, updates
    private string _gamesTab = "terraria"; // terraria, tml
    private string _modsTab = "mods"; // mods, resources, develop
    private string _manageTab = "mods"; // mods, characters, worlds, packs
    private string _toolsTab = "benchmarks"; // benchmarks, patches, console
    private string _settingsCategory = "performance"; // performance, rendering, appearance, controls, storage, about
    private string _settingsSearch = "";
    private bool _perfDetailsExpanded = false;
    private bool _perfCustomExpanded = false;
    private bool _effectsCustomExpanded = false;
    private bool _shortcutPickerOpen = false;
    private List<string> _shortcutDraft = new();
    private string _manageSortMode = "name"; // name, size, enabled
    private bool _workshopFiltersOpen = false;
    private string _workshopVersion = "1.4.4";
    private string _workshopCategory = "";
    private uint _workshopPage = 1;
    private uint _workshopTotal = 0;
    private string _modPackNameDraft = "";
    private string _modPackCodeDraft = "";
    private string _modPackShareOutput = "";
    private readonly Dictionary<string, Bitmap> _modIconCache = new(StringComparer.OrdinalIgnoreCase);
    private string _activeInstanceId = ProfileManager.DefaultId;
    private string _renameInstanceId = "";
    private string _renameInstanceDraft = "";

    // v0.8.0: Download Queue, tML Catalog, Workshop Details & Resources, Mod Updates, Cloud Saves, Visual ModConfig, File Browser, Console Filter
    private readonly DownloadQueueManager _downloads = new();
    private List<TmlReleaseInfo> _tmlCatalog = new();
    private bool _tmlCatalogLoading = false;
    private bool _tmlCatalogLoaded = false;

    private WorkshopCardData? _detailItem;
    private string _detailTab = "overview"; // overview, changelog, comments
    private bool _detailLoading = false;
    private string _detailFullDesc = "";
    private string _detailCreatorId = "";
    private long _detailFileSize = 0;
    private List<string> _detailDepIds = new();
    private List<(long Ts, string Desc)> _detailChanges = new();
    private List<(string Author, string Time, string Text, bool IsCreator)> _detailComments = new();

    private string _wsResQuery = "";
    private string _wsResCategory = "@terraria-packs"; // @terraria-packs or @terraria-worlds
    private bool _wsResLoading = false;
    private string _wsResStatus = "Browse Terraria Steam Workshop Resource Packs & Adventure Worlds.";
    private List<WorkshopCardData> _wsResItems = new();
    private bool _wsResLoadedOnce = false;

    private readonly Dictionary<string, (string WorkshopId, string LatestVersion)> _modUpdates = new(StringComparer.OrdinalIgnoreCase);
    private bool _checkingUpdates = false;

    private string _renamingSavePath = "";
    private string _renameSaveDraft = "";
    private bool _cloudLoading = false;
    private string _cloudStatus = "Sign in to Steam in Games to import Cloud Worlds, Characters & Subscribed Mods.";
    private List<CloudItemData> _cloudWorlds = new();
    private List<CloudItemData> _cloudPlayers = new();
    private List<WorkshopCardData> _cloudMods = new();

    private string _inspectedModPath = "";
    private System.Text.Json.Nodes.JsonObject? _inspectedSchema;
    private int _inspectedConfigIndex = 0;
    private bool _inspectedLoading = false;
    private bool _modConfigRawMode = false;

    private string _fileBrowserDir = "";
    private string _consoleFilter = "all"; // all, info, warn, error

    // Manage filters
    private string _manageFilter = "all"; // all, enabled, disabled
    private string _manageSearch = "";
    private bool _manageSortDesc = false;

    // Workshop state
    private string _workshopQuery = "";
    private string _workshopSort = "popular";
    private bool _workshopLoading = false;
    private string _workshopStatus = "Browse Steam Workshop or paste a Workshop ID/URL.";
    private List<WorkshopCardData> _workshopItems = new();
    private bool _workshopLoadedOnce = false;
    private readonly Dictionary<string, Bitmap> _remoteImageCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HttpClient ImageHttp = new() { Timeout = TimeSpan.FromSeconds(15) };

    // Installed mods & saves
    private List<ModEntry> _mods = new();
    private string _activeProfile = ProfileManager.DefaultProfileName;
    private string? _selectedModConfigFile;
    private string _modConfigStatus = "Select a ModConfig JSON file to edit.";

    // Game runtime & telemetry
    private Process? _runningProcess;
    private BenchmarkLogger? _benchLogger;
    private string _liveBenchSummary = "Waiting for [MobilePerfStats] telemetry...";
    private string _statusMessage = "Ready";
    private readonly StringBuilder _consoleBuffer = new();
    private TextBox? _activeConsoleBox;

    // Stores daemon (SteamKit2 / GOG)
    private StoresRpcClient? _storesClient;
    private string _steamStatus = "Not signed in";
    private string _steamPhase = "signedOut";
    private string _gogStatus = "Not signed in";
    private bool _steamLoginOpen = false;
    private bool _gogLoginOpen = false;
    private string _steamUserDraft = "";
    private string _steamPassDraft = "";
    private string _steamGuardDraft = "";
    private string _gogCodeDraft = "";

    // Cached local bitmaps
    private readonly Bitmap? _bmpApp;
    private readonly Bitmap? _bmpTerraria;
    private readonly Bitmap? _bmpTml;
    private readonly Bitmap? _bmpForest;
    private Bitmap? _customWallpaperBitmap;
    private string _loadedWallpaperPath = "";

    public MainWindow()
    {
        Title = "tML-Pocket-PC v0.8.0";
        Width = 1140;
        Height = 730;
        MinWidth = 900;
        MinHeight = 600;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        _cfg = LauncherConfig.LoadOrDetect();
        _perf = PerfConfigModel.Load(_cfg.DataRoot);
        _patchSettings = PatchSettingsModel.Load(_cfg.DataRoot);
        _p = LauncherTheme.Resolve(_cfg.ThemeSkin, _cfg.DarkMode);

        _bmpApp = TryLoadAssetBitmap("avares://TmlPocketPc.App/Assets/app.png");
        _bmpTerraria = TryLoadAssetBitmap("avares://TmlPocketPc.App/Assets/terraria.png");
        _bmpTml = TryLoadAssetBitmap("avares://TmlPocketPc.App/Assets/tmodloader.png");
        _bmpForest = TryLoadAssetBitmap("avares://TmlPocketPc.App/Assets/forest.png");

        TryLoadWindowIcon();
        SyncApplicationThemeVariant();
        var activeInst = ProfileManager.GetActiveInstance();
        _activeInstanceId = activeInst.Id;
        _activeProfile = activeInst.Name;
        _cfg.DataRoot = ProfileManager.GetInstanceDataRoot(activeInst.Id);
        ReloadProfileData();
        RebuildShell();

        Closed += async (_, _) =>
        {
            if (_storesClient != null)
            {
                try { await _storesClient.DisposeAsync(); } catch { }
            }
        };
    }

    private FontFamily ActiveFontFamily => _cfg.LauncherFont switch
    {
        "mono" => new FontFamily("Consolas, Courier New, monospace"),
        "serif" => new FontFamily("Georgia, Times New Roman, serif"),
        _ => FontFamily.Default
    };

    private double ActiveCardRadius => _cfg.CornerStyle switch
    {
        "compact" => 6,
        "rounded" => 22,
        _ => _p.CardRadius
    };

    private void TryLoadWindowIcon()
    {
        try
        {
            using var stream = AssetLoader.Open(new Uri("avares://TmlPocketPc.App/Assets/app.png"));
            Icon = new WindowIcon(stream);
        }
        catch { }
    }

    private static Bitmap? TryLoadAssetBitmap(string uri)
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

    private Bitmap? ResolveBackgroundBitmap()
    {
        if (_cfg.BackgroundStyle == "forest")
            return _bmpForest;

        if (_cfg.BackgroundStyle == "custom" && !string.IsNullOrWhiteSpace(_cfg.CustomBackgroundPath) && File.Exists(_cfg.CustomBackgroundPath))
        {
            if (!string.Equals(_loadedWallpaperPath, _cfg.CustomBackgroundPath, StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    _customWallpaperBitmap?.Dispose();
                    _customWallpaperBitmap = new Bitmap(_cfg.CustomBackgroundPath);
                    _loadedWallpaperPath = _cfg.CustomBackgroundPath;
                }
                catch
                {
                    _customWallpaperBitmap = null;
                    _loadedWallpaperPath = "";
                }
            }
            return _customWallpaperBitmap;
        }
        return null;
    }

    private void SyncApplicationThemeVariant()
    {
        if (Application.Current != null)
            Application.Current.RequestedThemeVariant = _p.IsDark ? ThemeVariant.Dark : ThemeVariant.Light;
    }

    private void ApplyTheme(string skinId, bool darkMode)
    {
        _cfg.ThemeSkin = skinId;
        _cfg.DarkMode = darkMode;
        _cfg.Save();
        _p = LauncherTheme.Resolve(skinId, darkMode);
        SyncApplicationThemeVariant();
        RebuildShell();
    }

    private void ReloadProfileData()
    {
        _perf = PerfConfigModel.Load(_cfg.DataRoot);
        _patchSettings = PatchSettingsModel.Load(_cfg.DataRoot);
        _mods = ModManager.LoadMods(_cfg.DataRoot);
    }

    private void SwitchInstance(string instanceId)
    {
        ProfileManager.SetActive(instanceId);
        var active = ProfileManager.GetActiveInstance();
        _activeInstanceId = active.Id;
        _activeProfile = active.Name;
        _cfg.DataRoot = ProfileManager.GetInstanceDataRoot(active.Id);
        _cfg.Save();
        ReloadProfileData();
        _statusMessage = $"Switched to instance '{active.Name}'";
        RebuildShell();
    }

    private void Navigate(string route, string? subTab = null)
    {
        _navRoute = route;
        if (!string.IsNullOrEmpty(subTab))
        {
            switch (route)
            {
                case "home": _homeTab = subTab; break;
                case "games": _gamesTab = subTab; break;
                case "mods": _modsTab = subTab; break;
                case "manage": _manageTab = subTab; break;
                case "tools": _toolsTab = subTab; break;
                case "settings": _settingsCategory = subTab; break;
            }
        }
        RebuildShell();

        if (route == "mods" && _modsTab == "mods" && !_workshopLoadedOnce && !_workshopLoading)
        {
            _workshopLoadedOnce = true;
            _ = QueryWorkshopAsync();
        }
        else if (route == "mods" && _modsTab == "resources" && !_wsResLoadedOnce && !_wsResLoading)
        {
            _wsResLoadedOnce = true;
            _ = QueryWorkshopResourcesAsync();
        }
        else if (route == "games" && _gamesTab == "tml" && !_tmlCatalogLoaded && !_tmlCatalogLoading)
        {
            _tmlCatalogLoaded = true;
            _ = LoadTmlCatalogAsync();
        }
    }

    private void RebuildShell()
    {
        _activeConsoleBox = null;
        FontFamily = ActiveFontFamily;

        TransparencyLevelHint = _p.SkinId == "liquid"
            ? new[] { WindowTransparencyLevel.AcrylicBlur, WindowTransparencyLevel.Mica, WindowTransparencyLevel.Blur, WindowTransparencyLevel.None }
            : new[] { WindowTransparencyLevel.None };

        var host = new Grid { Background = _p.Bg };

        // Real Flowing Glass & Atmospheric Depth Backdrop (ported from FlowingGlassBackdrop.kt)
        host.Children.Add(new FlowingGlassBackdropControl(_p));

        // Optional background wallpaper (Forest or Custom Image)
        var bgBmp = ResolveBackgroundBitmap();
        if (bgBmp != null)
        {
            host.Children.Add(new Image
            {
                Source = bgBmp,
                Stretch = Stretch.UniformToFill,
                Opacity = Math.Clamp(_cfg.BackgroundOpacity, 5, 70) / 100.0,
                IsHitTestVisible = false
            });
        }

        var root = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("84,*")
        };

        // 1. Left Vertical Rail (from ui_home.rs draw_rail: 6 centered slots, skin-accurate radius)
        var railStack = new StackPanel
        {
            Spacing = 14,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                RailButton("home", LauncherIcons.Home, "Home"),
                RailButton("games", LauncherIcons.Game, "Games"),
                RailButton("mods", LauncherIcons.Mod, "Mods & Workshop"),
                RailButton("manage", LauncherIcons.Wrench, "Manage"),
                RailButton("tools", LauncherIcons.Sliders, "Benchmarks, Patches & Console"),
                RailButton("settings", LauncherIcons.Settings, "Settings")
            }
        };

        var railRadius = new CornerRadius(_p.SkinId == "liquid" ? 26 : _p.SkinId == "tml" ? 10 : 18);
        var railInnerGrid = new Grid
        {
            Children =
            {
                new Border { Background = _p.GlassSheenGradient, IsHitTestVisible = false },
                railStack
            }
        };
        var railCard = new Border
        {
            Background = _p.Surface,
            BorderBrush = _p.GlassEdgeGradient,
            BorderThickness = new Thickness(_p.BorderWidth),
            CornerRadius = railRadius,
            BoxShadow = _p.DockShadow,
            ClipToBounds = false,
            Margin = new Thickness(12, 12, 4, 12),
            Child = new Border
            {
                CornerRadius = railRadius,
                ClipToBounds = true,
                Child = railInnerGrid
            }
        };
        Grid.SetColumn(railCard, 0);
        root.Children.Add(railCard);

        // 2. Right Side: Top Bar + Page Body (with error boundary so a bug never blocks navigation)
        var mainDock = new DockPanel
        {
            Margin = new Thickness(14, 12, 18, 14),
            LastChildFill = true
        };

        var topBar = BuildTopBar();
        DockPanel.SetDock(topBar, Dock.Top);
        mainDock.Children.Add(topBar);

        Control body;
        try
        {
            body = _navRoute switch
            {
                "home" => BuildHomePage(),
                "instances" => BuildInstancesPage(),
                "games" => BuildGamesPage(),
                "mods" => BuildModsPage(),
                "manage" => BuildManagePage(),
                "tools" => BuildToolsPage(),
                _ => BuildSettingsPage()
            };
        }
        catch (Exception ex)
        {
            AppendLog($"[UI ERR] Failed to render '{_navRoute}': {ex}");
            body = Card(new StackPanel
            {
                Spacing = 10,
                Children =
                {
                    new TextBlock { Text = $"UI Error rendering '{_navRoute}'", FontSize = 18, FontWeight = FontWeight.Bold, Foreground = Brushes.OrangeRed },
                    new TextBlock { Text = ex.ToString(), FontFamily = new FontFamily("Consolas, monospace"), FontSize = 12, Foreground = _p.Ink, TextWrapping = TextWrapping.Wrap }
                }
            }, pad: 18);
        }

        mainDock.Children.Add(body);
        Grid.SetColumn(mainDock, 1);
        root.Children.Add(mainDock);

        host.Children.Add(root);
        Content = host;
    }

    private Button RailButton(string route, string iconPath, string tooltip)
    {
        bool active = _navRoute == route;
        var btn = new Button
        {
            Width = 50,
            Height = 50,
            CornerRadius = new CornerRadius(14),
            Background = active ? _p.Selected : Brushes.Transparent,
            BorderThickness = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Content = LauncherIcons.StrokeIcon(iconPath, active ? _p.Ink : _p.Muted, 22, active ? 2.0 : 1.7)
        };
        ToolTip.SetTip(btn, tooltip);
        btn.Click += (_, _) => Navigate(route);
        return btn;
    }

    private Control BuildTopBar()
    {
        var bar = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
            Margin = new Thickness(4, 2, 4, 14)
        };

        var titleText = _navRoute switch
        {
            "home" => "Home",
            "instances" => "Game instances",
            "games" => "Games",
            "mods" => "Mods",
            "manage" => "Manage",
            "tools" => "Tools",
            _ => "Settings"
        };

        var title = new TextBlock
        {
            Text = titleText,
            FontSize = 22,
            FontWeight = FontWeight.Bold,
            Foreground = _p.Ink,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(title, 0);
        bar.Children.Add(title);

        var centerTabs = _navRoute switch
        {
            "home" => BuildSegmentedBar(
                [("dashboard", "Dashboard"), ("overview", "Profile overview"), ("updates", "Updates")],
                _homeTab, t => { _homeTab = t; RebuildShell(); }),
            "games" => BuildSegmentedBar(
                [("terraria", "Terraria"), ("tml", "tModLoader")],
                _gamesTab, t => { _gamesTab = t; RebuildShell(); }),
            "mods" => BuildSegmentedBar(
                [("mods", "Mods"), ("resources", "Resources"), ("develop", "Develop mods")],
                _modsTab, t => { _modsTab = t; RebuildShell(); }),
            "manage" => BuildSegmentedBar(
                [("mods", "Mod management"), ("resources", "Resources"), ("characters", "Characters"), ("worlds", "Worlds"), ("packs", "Mod packs")],
                _manageTab, t => { _manageTab = t; RebuildShell(); }),
            "tools" => BuildSegmentedBar(
                [("benchmarks", "Benchmarks"), ("patches", "ModConfigs & Patches"), ("downloads", "Downloads"), ("files", "Files"), ("console", "Console")],
                _toolsTab, t => { _toolsTab = t; RebuildShell(); }),
            _ => null
        };

        if (centerTabs != null)
        {
            centerTabs.HorizontalAlignment = HorizontalAlignment.Center;
            Grid.SetColumn(centerTabs, 1);
            bar.Children.Add(centerTabs);
        }

        var rightStack = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center
        };

        if (_navRoute == "manage")
        {
            rightStack.Children.Add(PillButton("Import", LauncherIcons.Download, false, () =>
                OpenFolder(ModManager.GetModsDir(_cfg.DataRoot))));
        }

        rightStack.Children.Add(CircleIconButton(LauncherIcons.Info, "About & Diagnostics", () => Navigate("settings", "about")));
        var activeDl = _downloads.ActiveCount;
        if (activeDl > 0)
            rightStack.Children.Add(PillButton($"{activeDl} active", LauncherIcons.Download, true, () => Navigate("tools", "downloads")));
        else
            rightStack.Children.Add(CircleIconButton(LauncherIcons.Download, "Download Tasks & Activity", () => Navigate("tools", "downloads")));

        Grid.SetColumn(rightStack, 2);
        bar.Children.Add(rightStack);

        return bar;
    }

    private Border BuildSegmentedBar((string Key, string Label)[] items, string activeKey, Action<string> onSelect)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        foreach (var (key, label) in items)
        {
            bool active = key == activeKey;
            var btn = new Button
            {
                Content = label,
                Padding = new Thickness(16, 7),
                CornerRadius = new CornerRadius(18),
                FontSize = 13,
                FontWeight = active ? FontWeight.SemiBold : FontWeight.Normal,
                Background = active ? _p.Accent : Brushes.Transparent,
                Foreground = active ? _p.AccentInk : _p.Muted,
                BorderThickness = new Thickness(0)
            };
            var k = key;
            btn.Click += (_, _) => onSelect(k);
            panel.Children.Add(btn);
        }

        return new Border
        {
            Background = _p.Surface,
            BorderBrush = _p.GlassEdgeGradient,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(22),
            BoxShadow = _p.CardShadow,
            Padding = new Thickness(4),
            Child = panel
        };
    }

    private Border Card(Control child, double? pad = null, IBrush? bg = null, IBrush? border = null, double borderThickness = -1, bool elevatedDock = false)
    {
        double bw = borderThickness > 0 ? borderThickness : _p.BorderWidth;
        var radius = new CornerRadius(ActiveCardRadius);
        var padThickness = new Thickness(pad ?? 16);

        var bodyGrid = new Grid
        {
            Children =
            {
                new Border
                {
                    Background = _p.GlassSheenGradient,
                    IsHitTestVisible = false
                },
                new Border
                {
                    Padding = padThickness,
                    Child = child
                }
            }
        };

        var glassSurface = new Border
        {
            Background = bg ?? _p.Surface,
            BorderBrush = border ?? _p.GlassEdgeGradient,
            BorderThickness = new Thickness(bw),
            CornerRadius = radius,
            BoxShadow = elevatedDock ? _p.DockShadow : _p.CardShadow,
            Child = new Border
            {
                CornerRadius = radius,
                ClipToBounds = true,
                Child = bodyGrid
            }
        };

        if (!_p.HasTmlRim) return glassSurface;

        // HomeDashboard.kt Modifier.tmlRim: subtle bottom depth rim for classic tModLoader Blue skin
        return new Border
        {
            Background = LauncherTheme.Brush(_p.IsDark ? "#70060B1E" : "#2624365C"),
            CornerRadius = radius,
            Padding = new Thickness(0, 0, 0, 2),
            Child = glassSurface
        };
    }

    private Button PillButton(string text, string? iconPath, bool primary, Action onClick)
    {
        var inner = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7, VerticalAlignment = VerticalAlignment.Center };
        if (iconPath != null)
            inner.Children.Add(LauncherIcons.StrokeIcon(iconPath, primary ? _p.AccentInk : _p.Ink, 15));
        inner.Children.Add(new TextBlock
        {
            Text = text,
            FontSize = 13,
            FontWeight = primary ? FontWeight.SemiBold : FontWeight.Medium,
            Foreground = primary ? _p.AccentInk : _p.Ink,
            VerticalAlignment = VerticalAlignment.Center
        });

        var btn = new Button
        {
            Content = inner,
            Padding = new Thickness(15, 8),
            CornerRadius = new CornerRadius(18),
            Background = primary ? _p.Accent : _p.SurfaceAlt,
            BorderBrush = primary ? _p.Accent : _p.Edge,
            BorderThickness = new Thickness(1)
        };
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private Button CircleIconButton(string iconPath, string tip, Action onClick)
    {
        var btn = new Button
        {
            Width = 36,
            Height = 36,
            CornerRadius = new CornerRadius(18),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Content = LauncherIcons.StrokeIcon(iconPath, _p.Ink, 19)
        };
        ToolTip.SetTip(btn, tip);
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private Border BadgePill(string text, bool accent = false)
    {
        return new Border
        {
            Background = accent ? _p.Accent : _p.Selected,
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(9, 3),
            Child = new TextBlock
            {
                Text = text,
                FontSize = 11,
                FontWeight = FontWeight.SemiBold,
                Foreground = accent ? _p.AccentInk : _p.Ink
            }
        };
    }

    private TextBox StyledTextBox(string text, string watermark, double? width = null)
    {
        var tb = new TextBox
        {
            Text = text,
            Watermark = watermark,
            Background = _p.SurfaceAlt,
            Foreground = _p.Ink,
            BorderBrush = _p.Edge,
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(12, 8)
        };
        if (width.HasValue) tb.Width = width.Value;
        return tb;
    }

    private bool IsTmlReady => !string.IsNullOrWhiteSpace(_cfg.TmodLoaderPath) && File.Exists(_cfg.TmodLoaderPath);
    private bool IsContentReady => !string.IsNullOrWhiteSpace(_cfg.TerrariaContentPath) && Directory.Exists(Path.Combine(_cfg.TerrariaContentPath, "Images"));
    private static bool IsSteamRunningOnPc()
    {
        try
        {
            if (OperatingSystem.IsWindows()) return Process.GetProcessesByName("steam").Length > 0;
            if (OperatingSystem.IsLinux()) return Process.GetProcessesByName("steam").Length > 0 || Process.GetProcessesByName("steamwebhelper").Length > 0;
        }
        catch { }
        return false;
    }

    private bool IsNativePerfReady
    {
        get
        {
            var nativeName = OperatingSystem.IsWindows() ? "tml_perf_core.dll" : "libtml_perf_core.so";
            return File.Exists(Path.Combine(AppContext.BaseDirectory, "runtime", nativeName))
                || File.Exists(Path.Combine(AppContext.BaseDirectory, nativeName));
        }
    }

    private string FindStoresExe()
    {
        var exeName = OperatingSystem.IsWindows() ? "MobileLauncher.Stores.exe" : "MobileLauncher.Stores";
        var sub = Path.Combine(AppContext.BaseDirectory, "stores", exeName);
        return File.Exists(sub) ? sub : Path.Combine(AppContext.BaseDirectory, exeName);
    }

    private async Task<StoresRpcClient?> EnsureStoresAsync()
    {
        var exe = FindStoresExe();
        if (!File.Exists(exe)) return null;
        _storesClient ??= new StoresRpcClient(exe, Path.Combine(LauncherConfig.DefaultDataRoot(), "stores-state"));
        await _storesClient.EnsureStartedAsync(AppendLog);
        return _storesClient;
    }

    private void LaunchGame()
    {
        if (_runningProcess is { HasExited: false })
        {
            StopGame();
            return;
        }

        _cfg.Save();
        _perf.Save(_cfg.DataRoot);
        _patchSettings.Save(_cfg.DataRoot);

        var hostName = OperatingSystem.IsWindows() ? "TmlPocketPc.exe" : "TmlPocketPc";
        var runtimeCandidate = Path.Combine(AppContext.BaseDirectory, "runtime", hostName);
        var hostExe = File.Exists(runtimeCandidate) ? runtimeCandidate : Path.Combine(AppContext.BaseDirectory, hostName);
        if (!File.Exists(hostExe))
        {
            _statusMessage = $"Missing runtime host: {hostExe}";
            AppendLog("[ERR] " + _statusMessage);
            RebuildShell();
            return;
        }

        if (!IsTmlReady || !IsContentReady)
        {
            _statusMessage = "Configure tModLoader.dll and Terraria/Content in Games first.";
            Navigate("games");
            return;
        }

        if (_cfg.AutoBackupBeforeLaunch)
        {
            try
            {
                var backupZip = SaveLibraryManager.BackupSavesToZip(_cfg.DataRoot, _activeProfile);
                AppendLog($"[Launcher] Auto-backup created: {backupZip}");
            }
            catch (Exception ex)
            {
                AppendLog($"[Launcher] Auto-backup skipped: {ex.Message}");
            }
        }

        _benchLogger = new BenchmarkLogger(_cfg.DataRoot, _activeProfile);
        _liveBenchSummary = "Session running — awaiting [MobilePerfStats]...";

        var psi = new ProcessStartInfo
        {
            FileName = hostExe,
            WorkingDirectory = Path.GetDirectoryName(hostExe) ?? AppContext.BaseDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        // Wire ALL desktop-applicable settings from LauncherSettings / PerfCustomConfig / GameRuntime
        psi.Environment["TML_BUILTIN_PATCH_SETTINGS"] = _patchSettings.ToBuiltinEnvJson();
        psi.Environment["TML_PERF_SUITE"] = (_cfg.EngineEffectsEnabled && _patchSettings.EnableMobilePerf) ? "1" : "0";
        psi.Environment["TML_PERF_GC_TUNING"] = _perf.GcSustainedLowLatency ? "1" : "0";
        psi.Environment["TML_PERFORMANCE_PROFILE"] = _cfg.PerfProfile;
        psi.Environment["TML_CPU_PROFILE"] = _cfg.EffectiveCpu();
        psi.Environment["TML_PERF_MOD_LOAD"] = _cfg.ModLoadFastPath ? "1" : "0";
        psi.Environment["TML_FAST_MOD_LOAD"] = _cfg.SkipEagerModJit ? "1" : "0";
        psi.Environment["TML_GAME_FRAME_RATE_CAP"] = _cfg.GameFrameRateCap.ToString();
        psi.Environment["TML_USE_STEAM_CLIENT"] = _cfg.LaunchNoSteam ? "0" : "1";

        if (_cfg.GameCoresMode == "custom" && !string.IsNullOrWhiteSpace(_cfg.CustomCoresCsv))
            psi.Environment["TML_GAME_CORES"] = _cfg.CustomCoresCsv;
        else
            psi.Environment["TML_GAME_CORES"] = _cfg.GameCoresMode;

        // .NET Heap Limit & Memory Reclamation Mode
        if (_cfg.ManagedHeapLimitMiB >= 1024)
        {
            long bytes = (long)_cfg.ManagedHeapLimitMiB * 1024L * 1024L;
            psi.Environment["DOTNET_GCHeapHardLimit"] = bytes.ToString("X");
        }
        if (_cfg.ManagedMemoryMode == "aggressive")
            psi.Environment["DOTNET_GCConserveMemory"] = "9";
        else if (_cfg.ManagedMemoryMode == "balanced")
            psi.Environment["DOTNET_GCConserveMemory"] = "5";

        // FNA3D & SDL2 Rendering Settings
        if (!string.IsNullOrWhiteSpace(_cfg.Fna3dDriver) && !_cfg.Fna3dDriver.Equals("auto", StringComparison.OrdinalIgnoreCase))
            psi.Environment["FNA3D_FORCE_DRIVER"] = _cfg.Fna3dDriver;
        if (_cfg.WorldUpscaleFilter == "crisp")
            psi.Environment["FNA3D_BACKBUFFER_SCALE_NEAREST"] = "1";
        else if (_cfg.WorldUpscaleFilter == "cas")
            psi.Environment["FNA3D_BACKBUFFER_CAS"] = "1";
        if (_cfg.EnableHighDpi)
            psi.Environment["FNA_GRAPHICS_ENABLE_HIGHDPI"] = "1";
        if (_cfg.EnableLateSwapTear)
            psi.Environment["FNA3D_ENABLE_LATESWAPTEAR"] = "1";
        if (_cfg.LowPrecisionShaders)
            psi.Environment["FNA3D_SHADER_LOW_PRECISION"] = "1";
        if (_cfg.OpenGlCoreProfile)
            psi.Environment["FNA3D_OPENGL_FORCE_CORE_PROFILE"] = "1";
        if (_cfg.RenderDiagnostics)
        {
            psi.Environment["TML_RENDER_DIAGNOSTICS"] = "1";
            psi.Environment["TML_PERF_PHASE_STATS"] = "1";
        }
        if (_cfg.KeyboardUseScancodes)
            psi.Environment["FNA_KEYBOARD_USE_SCANCODES"] = "1";
        if (_cfg.MaxGamepads > 4)
            psi.Environment["FNA_GAMEPAD_NUM_GAMEPADS"] = _cfg.MaxGamepads.ToString();

        psi.ArgumentList.Add("--tml");
        psi.ArgumentList.Add(_cfg.TmodLoaderPath);
        psi.ArgumentList.Add("--content");
        psi.ArgumentList.Add(_cfg.TerrariaContentPath);
        psi.ArgumentList.Add("--data");
        psi.ArgumentList.Add(_cfg.DataRoot);

        if (_cfg.CustomResolutionEnabled && _cfg.CustomResolutionWidth >= 640 && _cfg.CustomResolutionHeight >= 480)
        {
            psi.ArgumentList.Add("-width");
            psi.ArgumentList.Add(_cfg.CustomResolutionWidth.ToString());
            psi.ArgumentList.Add("-height");
            psi.ArgumentList.Add(_cfg.CustomResolutionHeight.ToString());
        }
        if (_cfg.LaunchNoSteam) psi.ArgumentList.Add("-nosteam");
        if (_cfg.LaunchSkipSelect) psi.ArgumentList.Add("-skipselect");

        if (!string.IsNullOrWhiteSpace(_cfg.ExtraArgs))
        {
            foreach (var part in _cfg.ExtraArgs.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                psi.ArgumentList.Add(part);
        }

        _consoleBuffer.Clear();
        var steamTag = _cfg.LaunchNoSteam ? "Standalone (No Steam)" : "Steam Client";
        _downloads.LogActivity("Launch", $"Launching {_activeProfile} ({steamTag}, Perf: {_cfg.PerfProfile})");
        AppendLog($"[Launcher] Starting {hostExe} (Profile: {_activeProfile}, Mode: {steamTag}, Perf: {_cfg.PerfProfile}, FNA3D: {_cfg.Fna3dDriver})...");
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
            var code = _runningProcess?.ExitCode ?? 0;
            var saved = _benchLogger?.FinalizeAndSave();
            _benchLogger = null;
            _statusMessage = saved != null
                ? $"Exited (code {code}) · {saved.AvgFps:F1} avg FPS saved"
                : $"Exited (code {code})";
            if (code != 0)
            {
                _navRoute = "tools";
                _toolsTab = "console";
            }
            RebuildShell();
        });

        _runningProcess.Start();
        _runningProcess.BeginOutputReadLine();
        _runningProcess.BeginErrorReadLine();
        _statusMessage = $"Running ({_activeProfile})...";
        RebuildShell();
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
            _liveBenchSummary = $"fps={sample.Fps:F1}  |  1%low={sample.Low1Fps:F1}  |  p95={sample.P95Ms:F2}ms  |  max={sample.MaxMs:F2}ms  |  ram={sample.RamMiB:F0}MiB";
        }
    }

    private void AppendLog(string line)
    {
        Dispatcher.UIThread.Post(() =>
        {
            _consoleBuffer.AppendLine(line);
            if (_consoleBuffer.Length > 200_000)
                _consoleBuffer.Remove(0, 50_000);
            if (_activeConsoleBox != null)
            {
                _activeConsoleBox.Text = _consoleBuffer.ToString();
                _activeConsoleBox.CaretIndex = _activeConsoleBox.Text.Length;
            }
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

    private static void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch { }
    }
}

public sealed class WorkshopCardData
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Author { get; set; } = "";
    public string TagsText { get; set; } = "";
    public string ModSide { get; set; } = "";
    public long Subscriptions { get; set; }
    public long VotesUp { get; set; }
    public long CommentCount { get; set; }
    public int PreviewCount { get; set; }
    public string PreviewUrl { get; set; } = "";
    public string BannerUrl { get; set; } = "";
}

public sealed class CloudItemData
{
    public uint AppId { get; set; }
    public string AppName { get; set; } = "";
    public string Filename { get; set; } = "";
    public long FileSize { get; set; }
    public string Sha { get; set; } = "";
    public string Url { get; set; } = "";
    public string Kind { get; set; } = "";
}
