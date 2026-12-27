using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace TmlPocketPc.App;

public sealed partial class MainWindow
{
    // ==================================================================
    // TOOLS PAGE: Benchmarks | Patches & ModConfigs | Console
    // ==================================================================
    private Control BuildToolsPage()
    {
        if (_toolsTab == "patches") return BuildPatchesConfigsTab();
        if (_toolsTab == "console") return BuildConsoleTab();
        return BuildBenchmarksTab();
    }

    private Control BuildBenchmarksTab()
    {
        var history = BenchmarkLogger.LoadHistory(_cfg.DataRoot);
        var stack = new StackPanel
        {
            Spacing = 12,
            Children =
            {
                Card(new StackPanel
                {
                    Spacing = 8,
                    Children =
                    {
                        new TextBlock { Text = "Live Frame-Time & RAM Telemetry", FontSize = 16, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                        new TextBlock { Text = _liveBenchSummary, FontFamily = new FontFamily("Consolas, monospace"), FontSize = 13, Foreground = _p.Accent },
                        new StackPanel
                        {
                            Orientation = Orientation.Horizontal,
                            Spacing = 8,
                            Children =
                            {
                                PillButton("Refresh", null, false, RebuildShell),
                                PillButton("Open Benchmarks Folder", LauncherIcons.Folder, false, () => OpenFolder(BenchmarkLogger.GetBenchmarksDir(_cfg.DataRoot)))
                            }
                        }
                    }
                }, pad: 16)
            }
        };

        var histStack = new StackPanel { Spacing = 8 };
        histStack.Children.Add(new TextBlock { Text = "Recorded Sessions", FontSize = 15, FontWeight = FontWeight.Bold, Foreground = _p.Ink });
        if (history.Count == 0)
        {
            histStack.Children.Add(new TextBlock
            {
                Text = "No benchmark sessions saved yet. Play for 10+ seconds to capture [MobilePerfStats] logs.",
                FontSize = 12,
                Foreground = _p.Muted
            });
        }
        else
        {
            foreach (var run in history)
            {
                histStack.Children.Add(new TextBlock
                {
                    Text = $"[{run.SessionId}] ({run.Profile})  avg_fps={run.AvgFps:F1} | 1%low={run.Low1Fps:F1} | p95={run.P95Ms:F2}ms | slowest={run.SlowestMs:F2}ms | peak_ram={run.PeakRamMiB:F0}MiB ({run.SampleCount} samples)",
                    FontFamily = new FontFamily("Consolas, monospace"),
                    FontSize = 12,
                    Foreground = _p.Ink,
                    TextWrapping = TextWrapping.Wrap
                });
            }
        }
        stack.Children.Add(Card(histStack, pad: 16));
        return new ScrollViewer { Content = stack };
    }

    private Control BuildPatchesConfigsTab()
    {
        var dock = new DockPanel { LastChildFill = true };

        var patchStack = new StackPanel { Spacing = 8 };
        patchStack.Children.Add(new TextBlock { Text = "Built-in Patch Settings (TML_BUILTIN_PATCH_SETTINGS)", FontSize = 16, FontWeight = FontWeight.Bold, Foreground = _p.Ink });
        patchStack.Children.Add(SettingToggleRow("mobile-base: Log platform and paths at startup", _patchSettings.LogPlatform, v => { _patchSettings.LogPlatform = v; _patchSettings.Save(_cfg.DataRoot); }));
        patchStack.Children.Add(SettingToggleRow("mobile-perf: Enable Performance Optimization Suite", _patchSettings.EnableMobilePerf, v => { _patchSettings.EnableMobilePerf = v; _patchSettings.Save(_cfg.DataRoot); }));
        patchStack.Children.Add(SettingToggleRow("mobile-hosting: Lightweight Hosting (experimental)", _patchSettings.EnableLightweightHosting, v => { _patchSettings.EnableLightweightHosting = v; _patchSettings.Save(_cfg.DataRoot); }));

        var sampleLabel = new TextBlock { Text = $"Frame stats sample interval: {_patchSettings.FrameStatsSampleMs} ms", FontSize = 12, Foreground = _p.Muted };
        var sampleSlider = new Slider { Minimum = 250, Maximum = 2000, TickFrequency = 250, IsSnapToTickEnabled = true, Value = Math.Clamp(_patchSettings.FrameStatsSampleMs, 250, 2000) };
        sampleSlider.PropertyChanged += (_, e) =>
        {
            if (e.Property == Slider.ValueProperty)
            {
                _patchSettings.FrameStatsSampleMs = (int)sampleSlider.Value;
                sampleLabel.Text = $"Frame stats sample interval: {_patchSettings.FrameStatsSampleMs} ms";
                _patchSettings.Save(_cfg.DataRoot);
            }
        };
        patchStack.Children.Add(sampleLabel);
        patchStack.Children.Add(sampleSlider);

        var topCard = Card(patchStack, pad: 14);
        topCard.Margin = new Thickness(0, 0, 0, 12);
        DockPanel.SetDock(topCard, Dock.Top);
        dock.Children.Add(topCard);

        // ModConfig JSON Editor
        var cfgDir = Path.Combine(_cfg.DataRoot, "ModConfigs");
        Directory.CreateDirectory(cfgDir);
        var files = Directory.GetFiles(cfgDir, "*.json").Select(Path.GetFileName).Where(n => n != null).Select(n => n!).OrderBy(n => n).ToList();
        if (files.Count > 0 && (string.IsNullOrEmpty(_selectedModConfigFile) || !files.Contains(_selectedModConfigFile)))
            _selectedModConfigFile = files[0];

        var combo = new ComboBox
        {
            ItemsSource = files,
            SelectedItem = _selectedModConfigFile,
            Width = 320,
            Background = _p.SurfaceAlt,
            Foreground = _p.Ink,
            BorderBrush = _p.Edge
        };

        var editor = new TextBox
        {
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            FontFamily = new FontFamily("Consolas, monospace"),
            FontSize = 12,
            Background = _p.SurfaceAlt,
            Foreground = _p.Ink,
            BorderBrush = _p.Edge,
            Text = (!string.IsNullOrEmpty(_selectedModConfigFile) && File.Exists(Path.Combine(cfgDir, _selectedModConfigFile)))
                ? File.ReadAllText(Path.Combine(cfgDir, _selectedModConfigFile))
                : ""
        };

        combo.SelectionChanged += (_, _) =>
        {
            if (combo.SelectedItem is string s)
            {
                _selectedModConfigFile = s;
                var path = Path.Combine(cfgDir, s);
                if (File.Exists(path)) editor.Text = File.ReadAllText(path);
            }
        };

        var cfgStatus = new TextBlock { Text = _modConfigStatus, FontSize = 12, Foreground = _p.Accent, VerticalAlignment = VerticalAlignment.Center };
        var cfgHeader = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(0, 0, 0, 8),
            Children =
            {
                combo,
                PillButton("Save JSON", LauncherIcons.Check, true, () =>
                {
                    if (string.IsNullOrEmpty(_selectedModConfigFile)) return;
                    try
                    {
                        using var _ = JsonDocument.Parse(editor.Text ?? "");
                        File.WriteAllText(Path.Combine(cfgDir, _selectedModConfigFile), editor.Text ?? "");
                        _modConfigStatus = $"Saved {_selectedModConfigFile}";
                        cfgStatus.Text = _modConfigStatus;
                    }
                    catch (Exception ex) { cfgStatus.Text = $"Invalid JSON: {ex.Message}"; }
                }),
                PillButton("Open Folder", LauncherIcons.Folder, false, () => OpenFolder(cfgDir)),
                cfgStatus
            }
        };

        var editorDock = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(cfgHeader, Dock.Top);
        editorDock.Children.Add(cfgHeader);
        editorDock.Children.Add(editor);

        dock.Children.Add(Card(editorDock, pad: 14));
        return dock;
    }

    private Control BuildConsoleTab()
    {
        var dock = new DockPanel { LastChildFill = true };

        var toolbar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(0, 0, 0, 10),
            Children =
            {
                PillButton("Clear Log", null, false, () =>
                {
                    _consoleBuffer.Clear();
                    if (_activeConsoleBox != null) _activeConsoleBox.Text = "";
                }),
                PillButton("Save Log to File", LauncherIcons.Download, true, () =>
                {
                    var p = Path.Combine(_cfg.DataRoot, $"launcher-log-{DateTime.Now:yyyyMMdd-HHmmss}.txt");
                    Directory.CreateDirectory(_cfg.DataRoot);
                    File.WriteAllText(p, _consoleBuffer.ToString());
                    _statusMessage = $"Saved {Path.GetFileName(p)}";
                    RebuildShell();
                }),
                new TextBlock { Text = _statusMessage, VerticalAlignment = VerticalAlignment.Center, FontSize = 12, Foreground = _p.Accent }
            }
        };
        DockPanel.SetDock(toolbar, Dock.Top);
        dock.Children.Add(toolbar);

        _activeConsoleBox = new TextBox
        {
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            FontFamily = new FontFamily("Consolas, monospace"),
            FontSize = 12,
            Background = _p.SurfaceAlt,
            Foreground = _p.Ink,
            BorderBrush = _p.Edge,
            Text = _consoleBuffer.ToString()
        };
        dock.Children.Add(Card(_activeConsoleBox, pad: 10));
        return dock;
    }

    // ==================================================================
    // SETTINGS PAGE (Matches mobile screenshot 62449.jpg!)
    // ==================================================================
    private Control BuildSettingsPage()
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("225,*") };

        // Left category column: Search box + Category pill list
        var leftDock = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 0, 14, 0) };

        var searchBox = StyledTextBox(_settingsSearch, "Search settings...");
        searchBox.Margin = new Thickness(0, 0, 0, 10);
        searchBox.TextChanged += (_, _) => { _settingsSearch = searchBox.Text ?? ""; RebuildShell(); };
        DockPanel.SetDock(searchBox, Dock.Top);
        leftDock.Children.Add(searchBox);

        var cats = new (string Key, string Label, string Icon)[]
        {
            ("performance", "Performance", LauncherIcons.Chart),
            ("rendering", "Game Rendering", LauncherIcons.Game),
            ("appearance", "Appearance", LauncherIcons.Sliders),
            ("controls", "Launch & Args", LauncherIcons.Joystick),
            ("storage", "Storage", LauncherIcons.Folder),
            ("about", "About", LauncherIcons.Info)
        };

        var catStack = new StackPanel { Spacing = 4 };
        foreach (var (key, label, icon) in cats)
        {
            if (!string.IsNullOrWhiteSpace(_settingsSearch) &&
                !label.Contains(_settingsSearch.Trim(), StringComparison.OrdinalIgnoreCase))
                continue;

            bool selected = _settingsCategory == key;
            var btn = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(14, 11),
                CornerRadius = new CornerRadius(12),
                Background = selected ? _p.Selected : Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Content = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 10,
                    Children =
                    {
                        LauncherIcons.StrokeIcon(icon, selected ? _p.Accent : _p.Muted, 18),
                        new TextBlock
                        {
                            Text = label,
                            FontSize = 14,
                            FontWeight = selected ? FontWeight.SemiBold : FontWeight.Normal,
                            Foreground = selected ? _p.Ink : _p.Muted,
                            VerticalAlignment = VerticalAlignment.Center
                        }
                    }
                }
            };
            var k = key;
            btn.Click += (_, _) => { _settingsCategory = k; RebuildShell(); };
            catStack.Children.Add(btn);
        }

        leftDock.Children.Add(Card(new ScrollViewer { Content = catStack }, pad: 10));
        Grid.SetColumn(leftDock, 0);
        grid.Children.Add(leftDock);

        // Right category detail panel
        var rightContent = _settingsCategory switch
        {
            "rendering" => BuildSettingsRenderingPanel(),
            "appearance" => BuildSettingsAppearancePanel(),
            "controls" => BuildSettingsLaunchPanel(),
            "storage" => BuildSettingsStoragePanel(),
            "about" => BuildSettingsAboutPanel(),
            _ => BuildSettingsPerformancePanel()
        };

        var rightScroll = new ScrollViewer { Content = rightContent };
        Grid.SetColumn(rightScroll, 1);
        grid.Children.Add(rightScroll);

        return grid;
    }

    private Control BuildSettingsPerformancePanel()
    {
        var profiles = new (string Id, string Title, string Tag, string Desc, int FpsDots, int EffDots, int HeatDots, string Summary)[]
        {
            ("power_saving", "Power Saving", "Cool", "Lowest CPU load, weak PC fast paths, 600 dust cap", 2, 4, 1, "WeakPcMode · Dust 600 · Light Cadence 2 · Lazy Textures"),
            ("balanced", "Balanced", "Default", "Smooth play & steady frame pacing", 3, 3, 2, "Multicore + SIMD · Dust 2500 · Light Cadence 1 · Spread World"),
            ("high", "High", "Fast", "Full multicore tuning for boss fights & heavy mods", 4, 2, 2, "Multicore + SIMD · Dust 3500 · TileBatch · ModPackFixes"),
            ("max", "Max", "Peak", "High FPS and full visual dust cap for Calamity / Fargo", 4, 1, 3, "Multicore + SIMD · Dust 5000 · Low-Latency GC · Preframe"),
            ("ultra", "Ultra Performance", "Extreme", "Max 6000 dust cap + full Rust perf-core + GC low-latency", 4, 1, 4, "CPU All Cores + Ultra · Rust SIMD · GC Sustained Low Latency · Dust 6000")
        };

        var activeMeta = profiles.FirstOrDefault(x => x.Id == _cfg.PerfProfile);
        if (string.IsNullOrEmpty(activeMeta.Id)) activeMeta = profiles[1];

        var headerGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 0, 0, 12) };
        headerGrid.Children.Add(new StackPanel
        {
            Spacing = 4,
            Children =
            {
                new TextBlock { Text = "Performance Profile", FontSize = 18, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                new TextBlock { Text = "Recommended: Balanced (or Ultra Performance on Desktop)", FontSize = 13, Foreground = _p.Muted }
            }
        });
        var autoBtn = PillButton("Auto", null, false, () => ApplyPerformanceProfile("balanced"));
        autoBtn.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(autoBtn, 1);
        headerGrid.Children.Add(autoBtn);

        // 4 cards on row 1 + Ultra Performance on row 2 (exact match to screenshot 62449.jpg!)
        var row1 = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*"), Margin = new Thickness(0, 0, 0, 10) };
        for (int i = 0; i < 4; i++)
        {
            var card = BuildProfileChoiceCard(profiles[i].Id, profiles[i].Title, profiles[i].Tag, profiles[i].Desc);
            card.Margin = new Thickness(i == 0 ? 0 : 5, 0, i == 3 ? 0 : 5, 0);
            Grid.SetColumn(card, i);
            row1.Children.Add(card);
        }

        var row2 = new Grid { ColumnDefinitions = new ColumnDefinitions("*,3*"), Margin = new Thickness(0, 0, 0, 14) };
        var ultraCard = BuildProfileChoiceCard(profiles[4].Id, profiles[4].Title, profiles[4].Tag, profiles[4].Desc);
        ultraCard.Margin = new Thickness(0, 0, 5, 0);
        Grid.SetColumn(ultraCard, 0);
        row2.Children.Add(ultraCard);

        // Dot meters bar (FPS ····  Efficiency ····  Heat ····  |  Engine details)
        var meterGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        meterGrid.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 18,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                DotMeter("FPS", activeMeta.FpsDots, _p.Accent),
                DotMeter("Efficiency", activeMeta.EffDots, _p.Accent),
                DotMeter("Heat", activeMeta.HeatDots, LauncherTheme.Brush("#F25C66"))
            }
        });
        var detailBtn = PillButton(_showCustomPerf ? "Hide 34 Flags" : "Engine details", null, false, () =>
        {
            _showCustomPerf = !_showCustomPerf;
            RebuildShell();
        });
        Grid.SetColumn(detailBtn, 1);
        meterGrid.Children.Add(detailBtn);
        var meterCard = Card(meterGrid, pad: 12, bg: _p.SurfaceAlt);

        // Footer summary + Custom Performance button
        var footerGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 14, 0, 0) };
        footerGrid.Children.Add(new TextBlock
        {
            Text = activeMeta.Summary,
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            Foreground = _p.Ink,
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap
        });
        var customBtn = PillButton(_showCustomPerf ? "Close Custom Performance" : "Custom Performance", null, false, () =>
        {
            _showCustomPerf = !_showCustomPerf;
            RebuildShell();
        });
        Grid.SetColumn(customBtn, 1);
        footerGrid.Children.Add(customBtn);

        var mainStack = new StackPanel
        {
            Spacing = 12,
            Children =
            {
                Card(new StackPanel
                {
                    Children = { headerGrid, row1, row2, meterCard, footerGrid }
                }, pad: 18)
            }
        };

        if (_showCustomPerf)
            mainStack.Children.Add(BuildAll34PerfFlagsCard());

        return mainStack;
    }

    private Button BuildProfileChoiceCard(string id, string title, string tag, string desc)
    {
        bool selected = _cfg.PerfProfile == id;
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 0, 0, 6) };
        header.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 14,
            FontWeight = FontWeight.Bold,
            Foreground = _p.Ink,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        var badge = BadgePill(tag, accent: selected);
        Grid.SetColumn(badge, 1);
        header.Children.Add(badge);

        var btn = new Button
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Top,
            Padding = new Thickness(12),
            CornerRadius = new CornerRadius(12),
            Background = selected ? _p.Selected : _p.SurfaceAlt,
            BorderBrush = selected ? _p.Accent : _p.Edge,
            BorderThickness = new Thickness(selected ? 2 : 1),
            Content = new StackPanel
            {
                Spacing = 4,
                Children =
                {
                    header,
                    new TextBlock { Text = desc, FontSize = 11, Foreground = _p.Muted, TextWrapping = TextWrapping.Wrap }
                }
            }
        };
        btn.Click += (_, _) => ApplyPerformanceProfile(id);
        return btn;
    }

    private StackPanel DotMeter(string label, int filled, IBrush activeBrush)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(new TextBlock { Text = label, FontSize = 12, Foreground = _p.Muted, VerticalAlignment = VerticalAlignment.Center });
        for (int i = 0; i < 4; i++)
        {
            row.Children.Add(new Border
            {
                Width = 10,
                Height = 6,
                CornerRadius = new CornerRadius(3),
                Background = i < filled ? activeBrush : _p.Edge,
                Opacity = i < filled ? 1.0 : 0.45,
                VerticalAlignment = VerticalAlignment.Center
            });
        }
        return row;
    }

    private void ApplyPerformanceProfile(string profileId)
    {
        _cfg.PerfProfile = profileId;
        _cfg.Save();
        _perf = PerfConfigModel.FromProfile(profileId);
        _perf.Save(_cfg.DataRoot);
        _statusMessage = $"Applied '{profileId}' performance profile.";
        RebuildShell();
    }

    private Border BuildAll34PerfFlagsCard()
    {
        var stack = new StackPanel { Spacing = 6 };
        stack.Children.Add(new TextBlock { Text = "Custom Performance — All 34 PerfConfig.json Flags", FontSize = 16, FontWeight = FontWeight.Bold, Foreground = _p.Ink, Margin = new Thickness(0, 0, 0, 6) });

        void AddFlag(string label, bool val, Action<bool> setter) =>
            stack.Children.Add(SettingToggleRow(label, val, v => { setter(v); _perf.Save(_cfg.DataRoot); }));

        AddFlag("BigLittleParallelTuning (Multicore Scheduler)", _perf.BigLittleParallelTuning, v => _perf.BigLittleParallelTuning = v);
        AddFlag("SimdLightBlur (Native Rust perf-core SIMD)", _perf.SimdLightBlur, v => _perf.SimdLightBlur = v);
        AddFlag("TileBatching", _perf.TileBatching, v => _perf.TileBatching = v);
        AddFlag("SpriteBatchFastPath", _perf.SpriteBatchFastPath, v => _perf.SpriteBatchFastPath = v);
        AddFlag("HotLoopPooling", _perf.HotLoopPooling, v => _perf.HotLoopPooling = v);
        AddFlag("GcSustainedLowLatency", _perf.GcSustainedLowLatency, v => _perf.GcSustainedLowLatency = v);
        AddFlag("AssetLookupCache", _perf.AssetLookupCache, v => _perf.AssetLookupCache = v);
        AddFlag("ModPackFixes (Calamity / Infernum / Fargo / InnoVault)", _perf.ModPackFixes, v => _perf.ModPackFixes = v);
        AddFlag("OffscreenDustCulling", _perf.OffscreenDustCulling, v => _perf.OffscreenDustCulling = v);
        AddFlag("OffscreenGoreCulling", _perf.OffscreenGoreCulling, v => _perf.OffscreenGoreCulling = v);
        AddFlag("OffscreenVisualDrawCulling", _perf.OffscreenVisualDrawCulling, v => _perf.OffscreenVisualDrawCulling = v);
        AddFlag("LowEndCullMargins", _perf.LowEndCullMargins, v => _perf.LowEndCullMargins = v);
        AddFlag("CompactMemory", _perf.CompactMemory, v => _perf.CompactMemory = v);
        AddFlag("PoolAssetBuffers", _perf.PoolAssetBuffers, v => _perf.PoolAssetBuffers = v);
        AddFlag("LazyMusic", _perf.LazyMusic, v => _perf.LazyMusic = v);
        AddFlag("TrimHookMemory", _perf.TrimHookMemory, v => _perf.TrimHookMemory = v);
        AddFlag("LazyTextures", _perf.LazyTextures, v => _perf.LazyTextures = v);
        AddFlag("BackgroundXnbPreload", _perf.BackgroundXnbPreload, v => _perf.BackgroundXnbPreload = v);
        AddFlag("InterfaceListPerTick", _perf.InterfaceListPerTick, v => _perf.InterfaceListPerTick = v);
        AddFlag("PreframeSections", _perf.PreframeSections, v => _perf.PreframeSections = v);
        AddFlag("SpreadWorldUpdate", _perf.SpreadWorldUpdate, v => _perf.SpreadWorldUpdate = v);
        AddFlag("BlurLightInBackground", _perf.BlurLightInBackground, v => _perf.BlurLightInBackground = v);
        AddFlag("ReplayEntityDraws", _perf.ReplayEntityDraws, v => _perf.ReplayEntityDraws = v);
        AddFlag("SplitTicks", _perf.SplitTicks, v => _perf.SplitTicks = v);
        AddFlag("BlockClientTileSpawns", _perf.BlockClientTileSpawns, v => _perf.BlockClientTileSpawns = v);
        AddFlag("TileStreaming", _perf.TileStreaming, v => _perf.TileStreaming = v);
        AddFlag("SmoothOtherPlayers", _perf.SmoothOtherPlayers, v => _perf.SmoothOtherPlayers = v);
        AddFlag("WeakPcMode", _perf.WeakPcMode, v => _perf.WeakPcMode = v);
        AddFlag("HideOtherPlayersAttacks", _perf.HideOtherPlayersAttacks, v => _perf.HideOtherPlayersAttacks = v);
        AddFlag("ThermalAutoStepDown", _perf.ThermalAutoStepDown, v => _perf.ThermalAutoStepDown = v);

        // Sliders for Dust, LightingUpdateBudget, RenderTargetCadence
        var dustLbl = new TextBlock { Text = $"MaxActiveDustBudget: {_perf.MaxActiveDustBudget}", FontSize = 12, Foreground = _p.Muted, Margin = new Thickness(0, 8, 0, 0) };
        var dustSl = new Slider { Minimum = 100, Maximum = 6000, Value = Math.Clamp(_perf.MaxActiveDustBudget, 100, 6000) };
        dustSl.PropertyChanged += (_, e) => { if (e.Property == Slider.ValueProperty) { _perf.MaxActiveDustBudget = (int)dustSl.Value; dustLbl.Text = $"MaxActiveDustBudget: {_perf.MaxActiveDustBudget}"; _perf.Save(_cfg.DataRoot); } };

        var lightLbl = new TextBlock { Text = $"LightingUpdateBudget (1 = every frame): {_perf.LightingUpdateBudget}", FontSize = 12, Foreground = _p.Muted };
        var lightSl = new Slider { Minimum = 1, Maximum = 4, TickFrequency = 1, IsSnapToTickEnabled = true, Value = Math.Clamp(_perf.LightingUpdateBudget, 1, 4) };
        lightSl.PropertyChanged += (_, e) => { if (e.Property == Slider.ValueProperty) { _perf.LightingUpdateBudget = (int)lightSl.Value; lightLbl.Text = $"LightingUpdateBudget (1 = every frame): {_perf.LightingUpdateBudget}"; _perf.Save(_cfg.DataRoot); } };

        var rtLbl = new TextBlock { Text = $"RenderTargetCadence (1 = every frame): {_perf.RenderTargetCadence}", FontSize = 12, Foreground = _p.Muted };
        var rtSl = new Slider { Minimum = 1, Maximum = 4, TickFrequency = 1, IsSnapToTickEnabled = true, Value = Math.Clamp(_perf.RenderTargetCadence, 1, 4) };
        rtSl.PropertyChanged += (_, e) => { if (e.Property == Slider.ValueProperty) { _perf.RenderTargetCadence = (int)rtSl.Value; rtLbl.Text = $"RenderTargetCadence (1 = every frame): {_perf.RenderTargetCadence}"; _perf.Save(_cfg.DataRoot); } };

        stack.Children.Add(dustLbl); stack.Children.Add(dustSl);
        stack.Children.Add(lightLbl); stack.Children.Add(lightSl);
        stack.Children.Add(rtLbl); stack.Children.Add(rtSl);

        return Card(stack, pad: 18);
    }

    private Control BuildSettingsRenderingPanel()
    {
        return Card(new StackPanel
        {
            Spacing = 10,
            Children =
            {
                new TextBlock { Text = "Game Rendering", FontSize = 18, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                new TextBlock { Text = "Desktop FNA3D uses your native GPU (D3D11 / OpenGL / Vulkan) alongside Rust perf-core tile & lighting kernels.", FontSize = 13, Foreground = _p.Muted, TextWrapping = TextWrapping.Wrap },
                SettingToggleRow("TileBatching (Batched Tile Draw Calls)", _perf.TileBatching, v => { _perf.TileBatching = v; _perf.Save(_cfg.DataRoot); }),
                SettingToggleRow("SpriteBatchFastPath", _perf.SpriteBatchFastPath, v => { _perf.SpriteBatchFastPath = v; _perf.Save(_cfg.DataRoot); }),
                SettingToggleRow("SimdLightBlur (Native Rust perf-core)", _perf.SimdLightBlur, v => { _perf.SimdLightBlur = v; _perf.Save(_cfg.DataRoot); }),
                SettingToggleRow("OffscreenVisualDrawCulling", _perf.OffscreenVisualDrawCulling, v => { _perf.OffscreenVisualDrawCulling = v; _perf.Save(_cfg.DataRoot); }),
                SettingToggleRow("PreframeSections", _perf.PreframeSections, v => { _perf.PreframeSections = v; _perf.Save(_cfg.DataRoot); })
            }
        }, pad: 18);
    }

    private Control BuildSettingsAppearancePanel()
    {
        var stack = new StackPanel { Spacing = 14 };
        stack.Children.Add(new TextBlock { Text = "Appearance & Themes", FontSize = 18, FontWeight = FontWeight.Bold, Foreground = _p.Ink });
        stack.Children.Add(new TextBlock { Text = "Official skins ported from tML-Pocket-Launcher's LauncherColors.kt with Dark & Light mode support.", FontSize = 13, Foreground = _p.Muted });

        // Dark / Light mode toggle
        var modeRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            Children =
            {
                PillButton("Dark Mode", null, _cfg.DarkMode, () => ApplyTheme(_cfg.ThemeSkin, true)),
                PillButton("Light Mode", null, !_cfg.DarkMode, () => ApplyTheme(_cfg.ThemeSkin, false))
            }
        };
        stack.Children.Add(modeRow);

        // 3 Skin Cards with live color swatches
        var skinGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*") };
        for (int i = 0; i < LauncherTheme.Skins.Length; i++)
        {
            var (id, label, desc) = LauncherTheme.Skins[i];
            var preview = LauncherTheme.Resolve(id, _cfg.DarkMode);
            bool selected = _cfg.ThemeSkin.Equals(id, StringComparison.OrdinalIgnoreCase);

            var swatches = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                Children =
                {
                    Swatch(preview.Bg),
                    Swatch(preview.Surface),
                    Swatch(preview.Selected),
                    Swatch(preview.Accent)
                }
            };

            var capturedId = id;
            var btn = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Padding = new Thickness(14),
                CornerRadius = new CornerRadius(14),
                Background = selected ? _p.Selected : _p.SurfaceAlt,
                BorderBrush = selected ? _p.Accent : _p.Edge,
                BorderThickness = new Thickness(selected ? 2 : 1),
                Margin = new Thickness(i == 0 ? 0 : 6, 0, i == 2 ? 0 : 6, 0),
                Content = new StackPanel
                {
                    Spacing = 8,
                    Children =
                    {
                        swatches,
                        new TextBlock { Text = label, FontSize = 15, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                        new TextBlock { Text = desc, FontSize = 12, Foreground = _p.Muted, TextWrapping = TextWrapping.Wrap }
                    }
                }
            };
            btn.Click += (_, _) => ApplyTheme(capturedId, _cfg.DarkMode);
            Grid.SetColumn(btn, i);
            skinGrid.Children.Add(btn);
        }
        stack.Children.Add(skinGrid);

        return Card(stack, pad: 18);
    }

    private static Border Swatch(IBrush brush) => new()
    {
        Width = 22,
        Height = 22,
        CornerRadius = new CornerRadius(11),
        Background = brush,
        BorderBrush = Brushes.White,
        BorderThickness = new Thickness(1)
    };

    private Control BuildSettingsLaunchPanel()
    {
        var argsBox = StyledTextBox(_cfg.ExtraArgs, "Extra tModLoader launch arguments (e.g. -skipselect -nosteam)");
        argsBox.TextChanged += (_, _) => { _cfg.ExtraArgs = argsBox.Text?.Trim() ?? ""; _cfg.Save(); };

        return Card(new StackPanel
        {
            Spacing = 10,
            Children =
            {
                new TextBlock { Text = "Launch & Input Arguments", FontSize = 18, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                new TextBlock { Text = "Desktop PC uses native keyboard, mouse, and controller input directly via SDL2/FNA.", FontSize = 13, Foreground = _p.Muted },
                new TextBlock { Text = "Extra Launch Arguments:", FontSize = 12, Foreground = _p.Muted },
                argsBox
            }
        }, pad: 18);
    }

    private Control BuildSettingsStoragePanel()
    {
        var tmlBox = StyledTextBox(_cfg.TmodLoaderPath, "Path to tModLoader.dll");
        var contentBox = StyledTextBox(_cfg.TerrariaContentPath, "Path to Terraria/Content");
        var dataBox = StyledTextBox(_cfg.DataRoot, "Profile DataRoot directory");

        return Card(new StackPanel
        {
            Spacing = 10,
            Children =
            {
                new TextBlock { Text = "Storage & Directories", FontSize = 18, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                new TextBlock { Text = "tModLoader.dll:", FontSize = 12, Foreground = _p.Muted },
                tmlBox,
                new TextBlock { Text = "Terraria/Content:", FontSize = 12, Foreground = _p.Muted },
                contentBox,
                new TextBlock { Text = "Active DataRoot:", FontSize = 12, Foreground = _p.Muted },
                dataBox,
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Margin = new Thickness(0, 6, 0, 0),
                    Children =
                    {
                        PillButton("Save Paths", LauncherIcons.Check, true, () =>
                        {
                            _cfg.TmodLoaderPath = tmlBox.Text?.Trim() ?? "";
                            _cfg.TerrariaContentPath = contentBox.Text?.Trim() ?? "";
                            _cfg.DataRoot = string.IsNullOrWhiteSpace(dataBox.Text) ? LauncherConfig.DefaultDataRoot() : dataBox.Text.Trim();
                            _cfg.Save();
                            ReloadProfileData();
                            _statusMessage = "Paths saved.";
                            RebuildShell();
                        }),
                        PillButton("Open Data Folder", LauncherIcons.Folder, false, () => OpenFolder(_cfg.DataRoot))
                    }
                }
            }
        }, pad: 18);
    }

    private Control BuildSettingsAboutPanel()
    {
        var header = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14 };
        if (_bmpApp != null)
            header.Children.Add(new Image { Source = _bmpApp, Width = 54, Height = 54 });
        header.Children.Add(new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock { Text = "tML-Pocket-PC", FontSize = 20, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                new TextBlock { Text = "Version 0.7.0 · Desktop Port of tML-Pocket-Launcher", FontSize = 13, Foreground = _p.Muted }
            }
        });

        return Card(new StackPanel
        {
            Spacing = 12,
            Children =
            {
                header,
                DividerLine(),
                new TextBlock { Text = $"Runtime: .NET {Environment.Version} ({System.Runtime.InteropServices.RuntimeInformation.OSDescription})", FontSize = 13, Foreground = _p.Ink },
                new TextBlock { Text = $"Rust perf-core: {(IsNativePerfReady ? "Available (Native)" : "Managed Fallback")}", FontSize = 13, Foreground = _p.Ink },
                new TextBlock { Text = $"Stores Daemon: {(File.Exists(FindStoresExe()) ? "Bundled (SteamKit2 / GOG)" : "Not found")}", FontSize = 13, Foreground = _p.Ink },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Children =
                    {
                        PillButton("GitHub Repository", LauncherIcons.Info, true, () => OpenUrl("https://github.com/KinglessCrown/tML-Pocket-PC")),
                        PillButton("Open Console", LauncherIcons.File, false, () => Navigate("tools", "console"))
                    }
                }
            }
        }, pad: 18);
    }

    private Grid SettingToggleRow(string label, bool value, Action<bool> onChanged)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 2) };
        row.Children.Add(new TextBlock { Text = label, FontSize = 13, Foreground = _p.Ink, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
        var sw = new ToggleSwitch { IsChecked = value, OnContent = "", OffContent = "", VerticalAlignment = VerticalAlignment.Center };
        sw.IsCheckedChanged += (_, _) => onChanged(sw.IsChecked == true);
        Grid.SetColumn(sw, 1);
        row.Children.Add(sw);
        return row;
    }
}
