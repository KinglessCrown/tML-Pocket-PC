using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace TmlPocketPc.App;

public sealed class MainWindow : Window
{
    private readonly LauncherConfig _cfg;
    private readonly PerfConfigModel _perf;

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

    // Mods tab controls
    private readonly StackPanel _modsListPanel;
    private readonly TextBlock _modsSummary;
    private List<ModEntry> _mods = new();

    private Process? _runningProcess;

    public MainWindow()
    {
        Title = "tML-Pocket-PC Launcher v0.3.0";
        Width = 900;
        Height = 650;
        MinWidth = 740;
        MinHeight = 540;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        _cfg = LauncherConfig.LoadOrDetect();
        _perf = PerfConfigModel.Load(_cfg.DataRoot);

        // --- TAB 1: PLAY & PATHS ---
        _tmlBox = new TextBox { Text = _cfg.TmodLoaderPath, Watermark = "Path to tModLoader.dll" };
        _contentBox = new TextBox { Text = _cfg.TerrariaContentPath, Watermark = "Path to Terraria/Content" };
        _dataBox = new TextBox { Text = _cfg.DataRoot, Watermark = "Save & cache directory" };
        _argsBox = new TextBox { Text = _cfg.ExtraArgs, Watermark = "Optional extra tModLoader args (e.g. -skipselect)" };
        _statusText = new TextBlock { Text = "Ready.", Foreground = Brushes.LightGreen, Margin = new Thickness(0, 6, 0, 0) };

        var detectBtn = new Button { Content = "Auto-Detect Steam / GOG" };
        detectBtn.Click += (_, _) =>
        {
            _tmlBox.Text = LauncherConfig.DetectTmodLoader() ?? _tmlBox.Text;
            _contentBox.Text = LauncherConfig.DetectTerrariaContent() ?? _contentBox.Text;
            _statusText.Text = "Auto-detection complete.";
        };

        var openDataBtn = new Button { Content = "Open Data Folder" };
        openDataBtn.Click += (_, _) => OpenFolder(_dataBox.Text?.Trim() ?? _cfg.DataRoot);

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

        var playPanel = new StackPanel
        {
            Spacing = 10,
            Margin = new Thickness(16),
            Children =
            {
                new TextBlock { Text = "tML-Pocket-PC — Multicore & Rust Perf-Core Desktop Launcher", FontSize = 18, FontWeight = FontWeight.Bold },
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
                    Children = { _launchBtn, _stopBtn, detectBtn, openDataBtn }
                },
                _statusText
            }
        };

        // --- TAB 2: MOD MANAGER ---
        _modsSummary = new TextBlock { Text = "Scanning Mods folder...", FontWeight = FontWeight.SemiBold };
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
            Margin = new Thickness(0, 0, 0, 8),
            Children = { refreshModsBtn, enableAllBtn, disableAllBtn, openModsBtn }
        };

        var modsTabPanel = new DockPanel
        {
            Margin = new Thickness(16),
            LastChildFill = true,
            Children =
            {
                modsToolbar,
                _modsSummary,
                new ScrollViewer { Content = _modsListPanel, Margin = new Thickness(0, 8, 0, 0) }
            }
        };
        DockPanel.SetDock(modsToolbar, Dock.Top);
        DockPanel.SetDock(_modsSummary, Dock.Top);

        // --- TAB 3: PERFORMANCE & MULTICORE ---
        _chkMulticore = new CheckBox { Content = "Multicore Parallel Tuning (BigLittleParallelTuning)", IsChecked = _perf.BigLittleParallelTuning };
        _chkSimd = new CheckBox { Content = "SIMD Light Blur (Rust perf-core)", IsChecked = _perf.SimdLightBlur };
        _chkTileBatch = new CheckBox { Content = "Tile Draw Batching", IsChecked = _perf.TileBatching };
        _chkSpriteFast = new CheckBox { Content = "SpriteBatch Fast Path", IsChecked = _perf.SpriteBatchFastPath };
        _chkHotLoop = new CheckBox { Content = "Hot Loop Pooling (Reduced GC)", IsChecked = _perf.HotLoopPooling };
        _chkGcLowLat = new CheckBox { Content = "GC Sustained Low Latency", IsChecked = _perf.GcSustainedLowLatency };
        _chkAssetCache = new CheckBox { Content = "Asset Lookup Cache", IsChecked = _perf.AssetLookupCache };
        _chkDustCull = new CheckBox { Content = "Offscreen Dust & Gore Culling", IsChecked = _perf.OffscreenDustCulling };
        _chkVisualCull = new CheckBox { Content = "Offscreen Visual Draw Culling", IsChecked = _perf.OffscreenVisualDrawCulling };

        _dustValue = new TextBlock { Text = $"Max Active Dust Budget: {_perf.MaxActiveDustBudget}" };
        _dustSlider = new Slider { Minimum = 100, Maximum = 6000, Value = _perf.MaxActiveDustBudget };
        _dustSlider.PropertyChanged += (_, e) =>
        {
            if (e.Property == Slider.ValueProperty)
                _dustValue.Text = $"Max Active Dust Budget: {(int)_dustSlider.Value}";
        };

        _lightValue = new TextBlock { Text = $"Lighting Update Cadence (1 = every frame): {_perf.LightingUpdateBudget}" };
        _lightSlider = new Slider { Minimum = 1, Maximum = 4, Value = _perf.LightingUpdateBudget, IsSnapToTickEnabled = true, TickFrequency = 1 };
        _lightSlider.PropertyChanged += (_, e) =>
        {
            if (e.Property == Slider.ValueProperty)
                _lightValue.Text = $"Lighting Update Cadence (1 = every frame): {(int)_lightSlider.Value}";
        };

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

        // --- TAB 4: LIVE CONSOLE ---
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
                new TabItem { Header = "Mods", Content = modsTabPanel },
                new TabItem { Header = "Performance & Multicore", Content = perfPanel },
                new TabItem { Header = "Console", Content = consolePanel }
            }
        };

        RefreshMods();
    }

    private string CurrentDataRoot() =>
        string.IsNullOrWhiteSpace(_dataBox.Text) ? LauncherConfig.DefaultDataRoot() : _dataBox.Text.Trim();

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
                Text = "No .tmod files found yet. Drop .tmod files into the Mods folder and click Refresh Mods.",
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

        var psi = new ProcessStartInfo
        {
            FileName = hostExe,
            WorkingDirectory = AppContext.BaseDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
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

        _consoleBox.Text = $"[Launcher] Starting {hostExe}..." + Environment.NewLine;
        _runningProcess = new Process { StartInfo = psi, EnableRaisingEvents = true };
        _runningProcess.OutputDataReceived += (_, e) => { if (e.Data != null) AppendLog(e.Data); };
        _runningProcess.ErrorDataReceived += (_, e) => { if (e.Data != null) AppendLog("[ERR] " + e.Data); };
        _runningProcess.Exited += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            _launchBtn.IsEnabled = true;
            _stopBtn.IsEnabled = false;
            _statusText.Text = $"Exited (code {_runningProcess?.ExitCode}).";
        });

        _runningProcess.Start();
        _runningProcess.BeginOutputReadLine();
        _runningProcess.BeginErrorReadLine();

        _launchBtn.IsEnabled = false;
        _stopBtn.IsEnabled = true;
        _statusText.Text = "Running tML-Pocket-PC...";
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
