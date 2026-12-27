using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace TmlPocketPc.App;

public sealed partial class MainWindow
{
    private static readonly (string Id, string Title, string Detail, string Icon)[] AllQuickTools =
    [
        ("mods", "Mod management", "Activation and dependencies", LauncherIcons.Mod),
        ("browse", "Get mods", "Browse and update", LauncherIcons.Download),
        ("packs", "Mod packs", "Save & share TMLP1: mod packs", LauncherIcons.Wrench),
        ("patches", "Game patches", "Compatibility and ModConfigs", LauncherIcons.Sliders),
        ("controls", "Controls & launch", "Input, gamepads & args", LauncherIcons.Joystick),
        ("storage", "Game directory", "Assets and saves", LauncherIcons.Folder),
        ("tasks", "Benchmarks", "Frame-time & telemetry logs", LauncherIcons.Chart),
        ("accounts", "Store accounts", "Steam / GOG", LauncherIcons.User),
        ("logs", "Diagnostic logs", "Launch and troubleshooting", LauncherIcons.File),
        ("activity", "Game instances", "Switch, rename & archive profiles", LauncherIcons.Game)
    ];

    private void TriggerQuickTool(string id)
    {
        switch (id)
        {
            case "mods": Navigate("manage", "mods"); break;
            case "browse": Navigate("mods", "mods"); break;
            case "packs": Navigate("manage", "packs"); break;
            case "patches": Navigate("tools", "patches"); break;
            case "controls": Navigate("settings", "controls"); break;
            case "storage": OpenFolder(_cfg.DataRoot); break;
            case "tasks": Navigate("tools", "benchmarks"); break;
            case "accounts": Navigate("games", "terraria"); break;
            case "logs": Navigate("tools", "console"); break;
            case "activity": Navigate("instances"); break;
            default: Navigate("manage", "mods"); break;
        }
    }

    // ==================================================================
    // HOME PAGE (ui_home.rs + HomeDashboard.kt)
    // ==================================================================
    private Control BuildHomePage()
    {
        var dock = new DockPanel { LastChildFill = true };

        var launchBar = BuildBottomLaunchDock();
        DockPanel.SetDock(launchBar, Dock.Bottom);
        dock.Children.Add(launchBar);

        if (_shortcutPickerOpen)
        {
            dock.Children.Add(BuildShortcutPickerPanel());
            return dock;
        }
        if (_homeTab == "overview")
        {
            dock.Children.Add(BuildProfileOverviewTab());
            return dock;
        }
        if (_homeTab == "updates")
        {
            dock.Children.Add(BuildUpdatesTab());
            return dock;
        }

        // Dashboard: Left "Game setup" card + Right 2x2 customizable "Shortcuts" grid
        var mainGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("1.1*,1*"),
            Margin = new Thickness(0, 0, 0, 12)
        };

        int readyCount = (IsContentReady ? 1 : 0) + (IsTmlReady ? 1 : 0) + 1;
        var setupHeader = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 0, 0, 14) };
        setupHeader.Children.Add(new TextBlock { Text = "Game setup", FontSize = 18, FontWeight = FontWeight.Bold, Foreground = _p.Ink });
        var readyBadge = new TextBlock
        {
            Text = $"{readyCount} / 3 ready",
            FontSize = 13,
            Foreground = _p.Muted,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(readyBadge, 1);
        setupHeader.Children.Add(readyBadge);

        var setupList = new StackPanel
        {
            Spacing = 2,
            Children =
            {
                setupHeader,
                SetupRow("Terraria", IsContentReady ? $"PC Content · {_cfg.TerrariaContentPath}" : "Not configured — click to set in Games", IsContentReady, () => Navigate("games", "terraria")),
                DividerLine(),
                SetupRow("tModLoader", IsTmlReady ? Path.GetFileName(_cfg.TmodLoaderPath) + " · Ready" : "Not configured — click to install", IsTmlReady, () => Navigate("games", "tml")),
                DividerLine(),
                SetupRow("Runtime", IsNativePerfReady ? $".NET {Environment.Version.Major} · Native Rust perf-core active" : $".NET {Environment.Version.Major} · Managed fast paths", true, () => Navigate("settings", "performance")),
                new TextBlock
                {
                    Text = _statusMessage,
                    FontSize = 12,
                    Foreground = _p.Accent,
                    Margin = new Thickness(0, 14, 0, 0),
                    TextTrimming = TextTrimming.CharacterEllipsis
                }
            }
        };

        var setupCard = Card(setupList, pad: 18);

        // Second card under Game setup: Engine, Hardware & Steam Launch Mode (fills dashboard cleanly with useful live controls)
        var gcInfo = GC.GetGCMemoryInfo();
        double totalRamGb = gcInfo.TotalAvailableMemoryBytes / (1024.0 * 1024.0 * 1024.0);
        bool steamUp = IsSteamRunningOnPc();
        string steamModeLabel = _cfg.LaunchNoSteam
            ? "Standalone (No Steam Needed)"
            : steamUp ? "Steam Client Active" : "Steam Closed (Auto-Standalone)";

        var engineHeader = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 0, 0, 10) };
        engineHeader.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children =
            {
                LauncherIcons.StrokeIcon(LauncherIcons.Cpu, _p.Accent, 18),
                new TextBlock { Text = "Engine & Session", FontSize = 15, FontWeight = FontWeight.Bold, Foreground = _p.Ink, VerticalAlignment = VerticalAlignment.Center }
            }
        });
        var perfPill = BadgePill($"Profile: {_cfg.PerfProfile}", accent: true);
        Grid.SetColumn(perfPill, 1);
        engineHeader.Children.Add(perfPill);

        var pillsWrap = new WrapPanel { Orientation = Orientation.Horizontal };
        void AddStatChip(Control c) { c.Margin = new Thickness(0, 0, 8, 6); pillsWrap.Children.Add(c); }
        AddStatChip(BadgePill($"{Environment.ProcessorCount} CPU Threads · {totalRamGb:F1} GB RAM"));
        AddStatChip(BadgePill($"{_mods.Count(m => m.Enabled)} / {_mods.Count} Mods Active"));
        AddStatChip(BadgePill(_cfg.EngineEffectsEnabled ? $"PerfSuite: ON (Dust {_perf.MaxActiveDustBudget})" : "PerfSuite: OFF"));

        var steamToggleBtn = PillButton(
            steamModeLabel,
            LauncherIcons.Steam,
            false,
            () =>
            {
                _cfg.LaunchNoSteam = !_cfg.LaunchNoSteam;
                _cfg.Save();
                _statusMessage = _cfg.LaunchNoSteam
                    ? "Forced offline mode (-nosteam) enabled."
                    : "Steam mode enabled (auto-falls back offline if Steam is closed).";
                RebuildShell();
            });
        steamToggleBtn.Margin = new Thickness(0, 4, 0, 0);

        var engineCard = Card(new StackPanel
        {
            Spacing = 6,
            Children = { engineHeader, pillsWrap, steamToggleBtn }
        }, pad: 16);

        var leftColStack = new Grid
        {
            RowDefinitions = new RowDefinitions("*,Auto"),
            Margin = new Thickness(0, 0, 14, 0)
        };
        setupCard.Margin = new Thickness(0, 0, 0, 12);
        Grid.SetRow(setupCard, 0);
        leftColStack.Children.Add(setupCard);
        Grid.SetRow(engineCard, 1);
        leftColStack.Children.Add(engineCard);

        Grid.SetColumn(leftColStack, 0);
        mainGrid.Children.Add(leftColStack);

        // Right column: Shortcuts header with real "Custom" ShortcutPicker button (HomeDashboard.kt)
        var shortcutsHeader = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(2, 0, 2, 10) };
        shortcutsHeader.Children.Add(new TextBlock { Text = "Shortcuts", FontSize = 17, FontWeight = FontWeight.Bold, Foreground = _p.Ink });
        var customBtn = new Button
        {
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                Children =
                {
                    new TextBlock { Text = "Custom", FontSize = 13, Foreground = _p.Accent, VerticalAlignment = VerticalAlignment.Center },
                    LauncherIcons.StrokeIcon(LauncherIcons.Sliders, _p.Accent, 15)
                }
            }
        };
        customBtn.Click += (_, _) =>
        {
            _shortcutDraft = new List<string>(_cfg.QuickTools);
            _shortcutPickerOpen = true;
            RebuildShell();
        };
        Grid.SetColumn(customBtn, 1);
        shortcutsHeader.Children.Add(customBtn);

        var shortcutsGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            RowDefinitions = new RowDefinitions("*,*")
        };

        var selectedIds = _cfg.QuickTools is { Count: 4 } ? _cfg.QuickTools : ["mods", "browse", "packs", "storage"];
        for (int i = 0; i < 4; i++)
        {
            var id = selectedIds[i];
            var tool = AllQuickTools.FirstOrDefault(t => t.Id == id);
            if (string.IsNullOrEmpty(tool.Id)) tool = AllQuickTools[i];
            var capturedId = tool.Id;
            AddShortcutTile(shortcutsGrid, i % 2, i / 2, tool.Icon, tool.Title, tool.Detail, () => TriggerQuickTool(capturedId));
        }

        var rightDock = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(shortcutsHeader, Dock.Top);
        rightDock.Children.Add(shortcutsHeader);
        rightDock.Children.Add(shortcutsGrid);
        Grid.SetColumn(rightDock, 1);
        mainGrid.Children.Add(rightDock);

        dock.Children.Add(mainGrid);
        return dock;
    }

    // Port of HomeDashboard.kt ShortcutPicker — choose 4 shortcuts in order
    private Control BuildShortcutPickerPanel()
    {
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 0, 0, 10) };
        header.Children.Add(new StackPanel
        {
            Spacing = 3,
            Children =
            {
                new TextBlock { Text = "Customize shortcuts", FontSize = 19, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                new TextBlock { Text = $"Choose 4 shortcuts for Home ({_shortcutDraft.Count} / 4 selected). They appear in the order you select them.", FontSize = 12, Foreground = _p.Muted }
            }
        });
        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                PillButton("Cancel", null, false, () => { _shortcutPickerOpen = false; RebuildShell(); }),
                PillButton("Save 4 Shortcuts", LauncherIcons.Check, _shortcutDraft.Count == 4, () =>
                {
                    if (_shortcutDraft.Count != 4) return;
                    _cfg.QuickTools = new List<string>(_shortcutDraft);
                    _cfg.Save();
                    _shortcutPickerOpen = false;
                    _statusMessage = "Home shortcuts saved.";
                    RebuildShell();
                })
            }
        };
        Grid.SetColumn(actions, 1);
        header.Children.Add(actions);

        var rows = new StackPanel { Spacing = 8 };
        for (int i = 0; i < AllQuickTools.Length; i += 2)
        {
            var rowGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
            for (int c = 0; c < 2 && i + c < AllQuickTools.Length; c++)
            {
                var tool = AllQuickTools[i + c];
                int orderIdx = _shortcutDraft.IndexOf(tool.Id);
                bool picked = orderIdx >= 0;

                var tileGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
                var ico = LauncherIcons.StrokeIcon(tool.Icon, picked ? _p.Accent : _p.Muted, 20);
                ico.Margin = new Thickness(0, 0, 12, 0);
                ico.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(ico, 0);
                tileGrid.Children.Add(ico);

                var meta = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    Children =
                    {
                        new TextBlock { Text = tool.Title, FontSize = 14, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                        new TextBlock { Text = tool.Detail, FontSize = 11, Foreground = _p.Muted }
                    }
                };
                Grid.SetColumn(meta, 1);
                tileGrid.Children.Add(meta);

                var badge = BadgePill(picked ? $"#{orderIdx + 1}" : "Add", accent: picked);
                badge.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(badge, 2);
                tileGrid.Children.Add(badge);

                var captured = tool.Id;
                var btn = new Button
                {
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Padding = new Thickness(12),
                    CornerRadius = new CornerRadius(ActiveCardRadius),
                    Background = picked ? _p.Selected : _p.SurfaceAlt,
                    BorderBrush = picked ? _p.Accent : _p.Edge,
                    BorderThickness = new Thickness(picked ? 2 : 1),
                    Margin = new Thickness(c == 0 ? 0 : 6, 0, c == 1 ? 0 : 6, 0),
                    Content = tileGrid
                };
                btn.Click += (_, _) =>
                {
                    if (_shortcutDraft.Contains(captured))
                        _shortcutDraft.Remove(captured);
                    else if (_shortcutDraft.Count < 4)
                        _shortcutDraft.Add(captured);
                    RebuildShell();
                };
                Grid.SetColumn(btn, c);
                rowGrid.Children.Add(btn);
            }
            rows.Children.Add(rowGrid);
        }

        return new ScrollViewer
        {
            Margin = new Thickness(0, 0, 0, 12),
            Content = Card(new StackPanel { Spacing = 10, Children = { header, rows } }, pad: 18)
        };
    }

    // Port of ui_home.rs draw_overview_panel (active instance + tML version + Manage > + 3 stat cards)
    private Control BuildProfileOverviewTab()
    {
        var enabledMods = _mods.Count(m => m.Enabled);
        var benchCount = BenchmarkLogger.LoadHistory(_cfg.DataRoot).Count;

        var topRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 0, 0, 14) };
        topRow.Children.Add(new StackPanel
        {
            Spacing = 3,
            Children =
            {
                new TextBlock { Text = _activeProfile, FontSize = 19, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                new TextBlock { Text = $"tModLoader 1.4.4 · Perf: {_cfg.PerfProfile} · {_cfg.DataRoot}", FontSize = 12, Foreground = _p.Muted }
            }
        });
        var mgBtn = PillButton("Manage Instances", LauncherIcons.ChevronRight, false, () => Navigate("instances"));
        Grid.SetColumn(mgBtn, 1);
        topRow.Children.Add(mgBtn);

        var statsGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*") };

        void AddStatCard(int col, string bigValue, string label, Action onClick)
        {
            var btn = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(18, 20),
                CornerRadius = new CornerRadius(ActiveCardRadius),
                Background = _p.SurfaceAlt,
                BorderBrush = _p.Edge,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(col == 0 ? 0 : 6, 0, col == 2 ? 0 : 6, 0),
                Content = new StackPanel
                {
                    Spacing = 8,
                    Children =
                    {
                        new TextBlock { Text = bigValue, FontSize = 24, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                        new TextBlock { Text = label, FontSize = 13, Foreground = _p.Muted }
                    }
                }
            };
            btn.Click += (_, _) => onClick();
            Grid.SetColumn(btn, col);
            statsGrid.Children.Add(btn);
        }

        AddStatCard(0, $"{enabledMods} / {_mods.Count}", "Enabled mods", () => Navigate("manage", "mods"));
        AddStatCard(1, _cfg.PerfProfile, "Performance & Controls", () => Navigate("settings", "performance"));
        AddStatCard(2, $"{benchCount}", "Recorded benchmarks", () => Navigate("tools", "benchmarks"));

        return new ScrollViewer
        {
            Margin = new Thickness(0, 0, 0, 12),
            Content = Card(new StackPanel
            {
                Spacing = 12,
                Children =
                {
                    topRow,
                    statsGrid,
                    new TextBlock { Text = $"Live Telemetry: {_liveBenchSummary}", FontSize = 12, Foreground = _p.Accent, Margin = new Thickness(0, 6, 0, 0) }
                }
            }, pad: 18)
        };
    }

    // Port of ui_library.rs build_instances + GameInstances.kt (Create, Switch, Rename, Archive, Delete, Save backups)
    private Control BuildInstancesPage()
    {
        var catalog = ProfileManager.LoadCatalog();
        var newNameBox = StyledTextBox("", "New instance name (e.g. Calamity + Infernum)", width: 280);

        var topToolbar = new WrapPanel { Orientation = Orientation.Horizontal };
        void AddTool(Control c) { c.Margin = new Thickness(0, 0, 8, 8); topToolbar.Children.Add(c); }

        AddTool(newNameBox);
        AddTool(PillButton("Create instance", LauncherIcons.Plus, true, () =>
        {
            var raw = newNameBox.Text?.Trim() ?? "";
            if (string.IsNullOrWhiteSpace(raw)) return;
            try
            {
                var created = ProfileManager.CreateInstance(raw);
                SwitchInstance(created.Id);
            }
            catch (Exception ex) { _statusMessage = ex.Message; RebuildShell(); }
        }));
        AddTool(PillButton("Save backups", LauncherIcons.Download, false, () => Navigate("manage", "worlds")));
        AddTool(PillButton("Back to Home", LauncherIcons.Home, false, () => Navigate("home", "dashboard")));

        var stack = new StackPanel
        {
            Spacing = 10,
            Children = { Card(topToolbar, pad: 12) }
        };

        foreach (var item in catalog.Entries)
        {
            bool isDefault = item.Id.Equals(ProfileManager.DefaultId, StringComparison.OrdinalIgnoreCase);
            bool isActive = item.Id.Equals(catalog.ActiveId, StringComparison.OrdinalIgnoreCase);
            var rootDir = ProfileManager.GetInstanceDataRoot(item.Id);
            var modCount = Directory.Exists(ModManager.GetModsDir(rootDir))
                ? Directory.GetFiles(ModManager.GetModsDir(rootDir), "*.tmod").Length
                : 0;

            var cardStack = new StackPanel { Spacing = 8 };
            var titleRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                Children =
                {
                    new TextBlock { Text = item.Name, FontSize = 16, FontWeight = FontWeight.Bold, Foreground = _p.Ink, VerticalAlignment = VerticalAlignment.Center },
                    BadgePill(isActive ? "Active" : item.Archived ? "Archived" : "Ready", accent: isActive)
                }
            };
            cardStack.Children.Add(titleRow);
            cardStack.Children.Add(new TextBlock
            {
                Text = $"{modCount} mod(s) · {rootDir}",
                FontSize = 12,
                Foreground = _p.Muted
            });

            if (_renameInstanceId == item.Id)
            {
                var renBox = StyledTextBox(_renameInstanceDraft, "New display name", width: 240);
                renBox.TextChanged += (_, _) => _renameInstanceDraft = renBox.Text ?? "";
                var idCap = item.Id;
                cardStack.Children.Add(new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Children =
                    {
                        renBox,
                        PillButton("Save Name", LauncherIcons.Check, true, () =>
                        {
                            ProfileManager.RenameInstance(idCap, _renameInstanceDraft);
                            if (idCap == _activeInstanceId)
                                _activeProfile = ProfileManager.GetActiveInstance().Name;
                            _renameInstanceId = "";
                            RebuildShell();
                        }),
                        PillButton("Cancel", null, false, () => { _renameInstanceId = ""; RebuildShell(); })
                    }
                });
            }
            else
            {
                var idCap = item.Id;
                var nameCap = item.Name;
                var btns = new WrapPanel { Orientation = Orientation.Horizontal };
                void AddBtn(Control c) { c.Margin = new Thickness(0, 0, 8, 4); btns.Children.Add(c); }

                if (!isActive && !item.Archived)
                    AddBtn(PillButton("Switch", LauncherIcons.Check, true, () => SwitchInstance(idCap)));

                AddBtn(PillButton("Rename", null, false, () =>
                {
                    _renameInstanceId = idCap;
                    _renameInstanceDraft = nameCap;
                    RebuildShell();
                }));

                AddBtn(PillButton("Open Folder", LauncherIcons.Folder, false, () => OpenFolder(rootDir)));

                if (!isDefault)
                {
                    AddBtn(PillButton(item.Archived ? "Unarchive" : "Archive", null, false, () =>
                    {
                        ProfileManager.ToggleArchive(idCap);
                        var act = ProfileManager.GetActiveInstance();
                        _activeInstanceId = act.Id;
                        _activeProfile = act.Name;
                        _cfg.DataRoot = ProfileManager.GetInstanceDataRoot(act.Id);
                        ReloadProfileData();
                        RebuildShell();
                    }));

                    AddBtn(PillButton("Delete", null, false, () =>
                    {
                        ProfileManager.DeleteInstance(idCap);
                        var act = ProfileManager.GetActiveInstance();
                        _activeInstanceId = act.Id;
                        _activeProfile = act.Name;
                        _cfg.DataRoot = ProfileManager.GetInstanceDataRoot(act.Id);
                        ReloadProfileData();
                        RebuildShell();
                    }));
                }

                cardStack.Children.Add(btns);
            }

            stack.Children.Add(Card(cardStack, pad: 14, border: isActive ? _p.Accent : _p.Edge, borderThickness: isActive ? 2 : -1));
        }

        return new ScrollViewer { Content = stack };
    }

    private Button SetupRow(string title, string subtitle, bool ok, Action onClick)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(2, 10) };
        grid.Children.Add(new StackPanel
        {
            Spacing = 3,
            Children =
            {
                new TextBlock { Text = title, FontSize = 15, FontWeight = FontWeight.SemiBold, Foreground = _p.Ink },
                new TextBlock { Text = subtitle, FontSize = 12, Foreground = _p.Muted, TextTrimming = TextTrimming.CharacterEllipsis }
            }
        });
        var check = LauncherIcons.StrokeIcon(ok ? LauncherIcons.Check : LauncherIcons.ChevronRight, ok ? LauncherTheme.Brush("#86BC75") : _p.Accent, 18);
        check.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(check, 1);
        grid.Children.Add(check);

        var btn = new Button
        {
            Content = grid,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(4)
        };
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private Border DividerLine() => new() { Height = 1, Background = _p.Edge, Opacity = 0.55, Margin = new Thickness(0, 4) };

    private void AddShortcutTile(Grid grid, int col, int row, string iconPath, string title, string subtitle, Action onClick)
    {
        var iconMedallion = new Border
        {
            Width = 42,
            Height = 42,
            CornerRadius = new CornerRadius(12),
            Background = _p.Selected,
            BorderBrush = _p.GlassEdgeGradient,
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = LauncherIcons.StrokeIcon(iconPath, _p.Accent, 21)
        };

        var content = new StackPanel
        {
            Spacing = 10,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                iconMedallion,
                new StackPanel
                {
                    Spacing = 3,
                    Children =
                    {
                        new TextBlock { Text = title, FontSize = 15, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                        new TextBlock { Text = subtitle, FontSize = 12, Foreground = _p.Muted, TextWrapping = TextWrapping.Wrap }
                    }
                }
            }
        };

        var sheenWrapper = new Grid
        {
            Children =
            {
                new Border { Background = _p.GlassSheenGradient, IsHitTestVisible = false, CornerRadius = new CornerRadius(ActiveCardRadius) },
                new Border { Padding = new Thickness(18), Child = content }
            }
        };

        var btn = new Button
        {
            Content = sheenWrapper,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
            Background = _p.Surface,
            BorderBrush = _p.GlassEdgeGradient,
            BorderThickness = new Thickness(_p.BorderWidth),
            CornerRadius = new CornerRadius(ActiveCardRadius),
            Padding = new Thickness(0),
            Margin = new Thickness(col == 0 ? 0 : 6, row == 0 ? 0 : 6, col == 1 ? 0 : 6, row == 1 ? 0 : 6)
        };
        btn.Classes.Add("glass-tile");
        btn.Click += (_, _) => onClick();

        var shadowHost = new Border
        {
            CornerRadius = new CornerRadius(ActiveCardRadius),
            BoxShadow = _p.CardShadow,
            Margin = new Thickness(col == 0 ? 0 : 6, row == 0 ? 0 : 6, col == 1 ? 0 : 6, row == 1 ? 0 : 6),
            Child = btn
        };
        btn.Margin = new Thickness(0);

        Grid.SetColumn(shadowHost, col);
        Grid.SetRow(shadowHost, row);
        grid.Children.Add(shadowHost);
    }

    // Port of ui_home.rs draw_launch_dock: Terraria assets | Log icon | Instance pill (opens Game Instances!) | Play pill
    private Border BuildBottomLaunchDock()
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto,Auto") };

        var leftStack = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, VerticalAlignment = VerticalAlignment.Center };
        if (_bmpTerraria != null)
            leftStack.Children.Add(new Image { Source = _bmpTerraria, Width = 34, Height = 34 });
        leftStack.Children.Add(new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock { Text = "Terraria assets", FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = _p.Ink },
                new TextBlock { Text = IsContentReady ? "PC Edition · Ready" : "Not configured", FontSize = 12, Foreground = _p.Muted }
            }
        });
        leftStack.Children.Add(LauncherIcons.StrokeIcon(LauncherIcons.ChevronRight, _p.Accent, 16));
        var assetsBtn = new Button
        {
            Content = leftStack,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Left
        };
        assetsBtn.Click += (_, _) => Navigate("games", "terraria");
        Grid.SetColumn(assetsBtn, 0);
        grid.Children.Add(assetsBtn);

        var logBtn = CircleIconButton(LauncherIcons.File, "Open Launch Console", () => Navigate("tools", "console"));
        logBtn.Margin = new Thickness(0, 0, 10, 0);
        Grid.SetColumn(logBtn, 1);
        grid.Children.Add(logBtn);

        // Instance pill matching ui_home.rs draw_launch_dock (tML logo + version + active instance name + chevron -> nav:instances)
        var instContent = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
        if (_bmpTml != null)
            instContent.Children.Add(new Image { Source = _bmpTml, Width = 26, Height = 26 });
        instContent.Children.Add(new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock { Text = "tML 1.4.4", FontSize = 10, Foreground = _p.Muted },
                new TextBlock { Text = _activeProfile, FontSize = 13, FontWeight = FontWeight.Bold, Foreground = _p.Ink, MaxWidth = 150, TextTrimming = TextTrimming.CharacterEllipsis }
            }
        });
        instContent.Children.Add(LauncherIcons.StrokeIcon(LauncherIcons.ChevronRight, _p.Accent, 14));

        var instBtn = new Button
        {
            Content = instContent,
            Padding = new Thickness(14, 8),
            CornerRadius = new CornerRadius(_p.SkinId == "liquid" ? 20 : 12),
            Background = _p.SurfaceAlt,
            BorderBrush = _p.Edge,
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 0, 12, 0)
        };
        ToolTip.SetTip(instBtn, "Manage Game Instances (Create, Switch, Rename, Archive)");
        instBtn.Click += (_, _) => Navigate("instances");
        Grid.SetColumn(instBtn, 2);
        grid.Children.Add(instBtn);

        bool running = _runningProcess is { HasExited: false };
        var launchBtn = new Button
        {
            Padding = new Thickness(22, 12),
            CornerRadius = new CornerRadius(_p.SkinId == "liquid" ? 20 : 12),
            Background = running ? LauncherTheme.Brush("#C62828") : _p.Accent,
            BorderThickness = new Thickness(0),
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                Children =
                {
                    LauncherIcons.StrokeIcon(running ? LauncherIcons.Stop : LauncherIcons.Play, running ? Brushes.White : _p.AccentInk, 16, 2.0),
                    new TextBlock
                    {
                        Text = running ? "Stop game" : "Launch game",
                        FontSize = 14,
                        FontWeight = FontWeight.Bold,
                        Foreground = running ? Brushes.White : _p.AccentInk,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                }
            }
        };
        launchBtn.Click += (_, _) => LaunchGame();
        Grid.SetColumn(launchBtn, 3);
        grid.Children.Add(launchBtn);

        return Card(grid, pad: 12, elevatedDock: true);
    }

    private Control BuildUpdatesTab()
    {
        return new ScrollViewer
        {
            Margin = new Thickness(0, 0, 0, 12),
            Content = Card(new StackPanel
            {
                Spacing = 10,
                Children =
                {
                    new TextBlock { Text = "tML-Pocket-PC Releases & tModLoader Updates", FontSize = 18, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                    new TextBlock { Text = "Installed launcher: v0.8.0 (Code-faithful UI, Steam native fix, TMLP1: Mod Packs, Game Instances)", FontSize = 13, Foreground = _p.Muted },
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 10,
                        Margin = new Thickness(0, 8, 0, 0),
                        Children =
                        {
                            PillButton("Check GitHub Releases", LauncherIcons.Info, true, () => OpenUrl("https://github.com/KinglessCrown/tML-Pocket-PC/releases")),
                            PillButton("Download Latest tModLoader", LauncherIcons.Download, false, () => _ = DownloadLatestTmlAsync())
                        }
                    }
                }
            }, pad: 18)
        };
    }

    // ==================================================================
    // GAMES PAGE (ui_library.rs build_games)
    // ==================================================================
    private Control BuildGamesPage()
    {
        if (_gamesTab == "tml")
            return BuildGamesTmlTab();

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*") };

        // Card 1: Steam
        var steamCardContent = new StackPanel
        {
            Spacing = 12,
            Children =
            {
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 10,
                    Children =
                    {
                        LauncherIcons.StrokeIcon(LauncherIcons.Steam, _p.Ink, 28),
                        new TextBlock { Text = "Steam", FontSize = 20, FontWeight = FontWeight.Bold, Foreground = _p.Ink, VerticalAlignment = VerticalAlignment.Center }
                    }
                },
                new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                    Children =
                    {
                        BadgePill(_steamPhase == "ready" ? "Signed in" : "Not installed"),
                        PillButton("Auto-Detect", null, false, () =>
                        {
                            _cfg.TerrariaContentPath = LauncherConfig.DetectTerrariaContent() ?? _cfg.TerrariaContentPath;
                            _cfg.TmodLoaderPath = LauncherConfig.DetectTmodLoader() ?? _cfg.TmodLoaderPath;
                            _cfg.Save();
                            _statusMessage = "Auto-detected Steam paths.";
                            RebuildShell();
                        })
                    }
                },
                ColorActionButton("Sign in to Steam", LauncherIcons.Steam, _p.SteamTint, () =>
                {
                    _steamLoginOpen = !_steamLoginOpen;
                    RebuildShell();
                }),
                ColorActionButton("Local import", LauncherIcons.Folder, _p.SurfaceAlt, () => Navigate("settings", "storage")),
                new TextBlock { Text = _steamStatus, FontSize = 12, Foreground = _p.Muted, TextWrapping = TextWrapping.Wrap }
            }
        };
        if (_steamLoginOpen)
        {
            var userBox = StyledTextBox(_steamUserDraft, "Steam username");
            userBox.TextChanged += (_, _) => _steamUserDraft = userBox.Text ?? "";
            var passBox = StyledTextBox(_steamPassDraft, "Steam password");
            passBox.PasswordChar = '•';
            passBox.TextChanged += (_, _) => _steamPassDraft = passBox.Text ?? "";
            var guardBox = StyledTextBox(_steamGuardDraft, "Steam Guard code (if prompted)");
            guardBox.TextChanged += (_, _) => _steamGuardDraft = guardBox.Text ?? "";

            steamCardContent.Children.Add(userBox);
            steamCardContent.Children.Add(passBox);
            steamCardContent.Children.Add(new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                Children =
                {
                    PillButton("Connect", null, true, () => _ = SignInSteamAsync()),
                    PillButton("Submit Guard", null, false, () => _ = SubmitSteamGuardAsync())
                }
            });
            steamCardContent.Children.Add(guardBox);
        }
        var steamCard = Card(steamCardContent, pad: 18);
        steamCard.Margin = new Thickness(0, 0, 8, 0);
        Grid.SetColumn(steamCard, 0);
        grid.Children.Add(steamCard);

        // Card 2: GOG
        var gogCardContent = new StackPanel
        {
            Spacing = 12,
            Children =
            {
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 10,
                    Children =
                    {
                        LauncherIcons.StrokeIcon(LauncherIcons.Gog, _p.Ink, 28),
                        new TextBlock { Text = "GOG", FontSize = 20, FontWeight = FontWeight.Bold, Foreground = _p.Ink, VerticalAlignment = VerticalAlignment.Center }
                    }
                },
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { BadgePill("DRM-Free") } },
                ColorActionButton("Sign in to GOG", LauncherIcons.Gog, _p.GogTint, () =>
                {
                    _gogLoginOpen = !_gogLoginOpen;
                    RebuildShell();
                }),
                ColorActionButton("Local import", LauncherIcons.Folder, _p.SurfaceAlt, () => Navigate("settings", "storage")),
                new TextBlock { Text = _gogStatus, FontSize = 12, Foreground = _p.Muted, TextWrapping = TextWrapping.Wrap }
            }
        };
        if (_gogLoginOpen)
        {
            var codeBox = StyledTextBox(_gogCodeDraft, "Paste GOG auth code");
            codeBox.TextChanged += (_, _) => _gogCodeDraft = codeBox.Text ?? "";
            gogCardContent.Children.Add(new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                Children =
                {
                    PillButton("Open GOG Auth", null, false, () => _ = OpenGogAuthAsync()),
                    PillButton("Login", null, true, () => _ = SubmitGogCodeAsync())
                }
            });
            gogCardContent.Children.Add(codeBox);
        }
        var gogCard = Card(gogCardContent, pad: 18);
        gogCard.Margin = new Thickness(6, 0, 6, 0);
        Grid.SetColumn(gogCard, 1);
        grid.Children.Add(gogCard);

        // Card 3: PC Edition
        var localHeader = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        if (_bmpTerraria != null)
            localHeader.Children.Add(new Image { Source = _bmpTerraria, Width = 30, Height = 30 });
        localHeader.Children.Add(new TextBlock { Text = "PC Edition", FontSize = 20, FontWeight = FontWeight.Bold, Foreground = _p.Ink, VerticalAlignment = VerticalAlignment.Center });

        var contentPathBox = StyledTextBox(_cfg.TerrariaContentPath, "Path to Terraria/Content");
        contentPathBox.TextChanged += (_, _) => { _cfg.TerrariaContentPath = contentPathBox.Text?.Trim() ?? ""; _cfg.Save(); };

        var localCard = Card(new StackPanel
        {
            Spacing = 12,
            Children =
            {
                localHeader,
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Children =
                    {
                        BadgePill(IsContentReady ? "1.4.4.9" : "Missing"),
                        PillButton("Manage", null, false, () => Navigate("settings", "storage"))
                    }
                },
                ColorActionButton(IsContentReady ? "In use" : "Auto-Detect PC Assets", LauncherIcons.Check, _p.ReadyTint, () =>
                {
                    _cfg.TerrariaContentPath = LauncherConfig.DetectTerrariaContent() ?? _cfg.TerrariaContentPath;
                    _cfg.Save();
                    RebuildShell();
                }),
                contentPathBox,
                new TextBlock
                {
                    Text = IsContentReady ? "PC Terraria assets are ready" : "Point to your Terraria/Content folder",
                    FontSize = 12,
                    Foreground = _p.Muted
                }
            }
        }, pad: 18);
        localCard.Margin = new Thickness(8, 0, 0, 0);
        Grid.SetColumn(localCard, 2);
        grid.Children.Add(localCard);

        return new ScrollViewer { Content = grid };
    }

    private Control BuildGamesTmlTab()
    {
        var tmlPathBox = StyledTextBox(_cfg.TmodLoaderPath, "Path to tModLoader.dll");
        tmlPathBox.TextChanged += (_, _) => { _cfg.TmodLoaderPath = tmlPathBox.Text?.Trim() ?? ""; _cfg.Save(); };

        var header = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        if (_bmpTml != null)
            header.Children.Add(new Image { Source = _bmpTml, Width = 40, Height = 40 });
        header.Children.Add(new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock { Text = "tModLoader Versions & Catalog", FontSize = 18, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                new TextBlock { Text = IsTmlReady ? $"Active: {_cfg.TmodLoaderPath}" : "Download any official tModLoader release or select a local path", FontSize = 12, Foreground = _p.Muted, TextTrimming = TextTrimming.CharacterEllipsis }
            }
        });

        var currentCard = Card(new StackPanel
        {
            Spacing = 10,
            Children =
            {
                header,
                tmlPathBox,
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Children =
                    {
                        PillButton("Download Latest Stable", LauncherIcons.Download, true, () => _ = DownloadLatestTmlAsync()),
                        PillButton("Auto-Detect Steam tML", LauncherIcons.Search, false, () =>
                        {
                            _cfg.TmodLoaderPath = LauncherConfig.DetectTmodLoader() ?? _cfg.TmodLoaderPath;
                            _cfg.Save();
                            RebuildShell();
                        }),
                        PillButton(_tmlCatalogLoading ? "Refreshing..." : "Refresh Catalog", LauncherIcons.Sliders, false, () => _ = LoadTmlCatalogAsync())
                    }
                },
                new TextBlock { Text = _statusMessage, FontSize = 12, Foreground = _p.Accent }
            }
        }, pad: 18);

        // Installed Versions Switcher (ui_library.rs build_installed_versions)
        var installed = TmlDownloader.ListInstalledVersions(_cfg.TmodLoaderPath);
        var instStack = new StackPanel { Spacing = 8 };
        instStack.Children.Add(new TextBlock { Text = $"Installed Versions ({installed.Count})", FontSize = 16, FontWeight = FontWeight.Bold, Foreground = _p.Ink });
        if (installed.Count == 0)
        {
            instStack.Children.Add(new TextBlock { Text = "No local tModLoader installations found yet. Install one from the catalog below.", FontSize = 12, Foreground = _p.Muted });
        }
        else
        {
            foreach (var v in installed)
            {
                bool active = !string.IsNullOrWhiteSpace(_cfg.TmodLoaderPath) &&
                              Path.GetFullPath(_cfg.TmodLoaderPath).Equals(v.DllPath, StringComparison.OrdinalIgnoreCase);
                var captured = v;
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
                row.Children.Add(new StackPanel
                {
                    Spacing = 2,
                    Children =
                    {
                        new StackPanel
                        {
                            Orientation = Orientation.Horizontal,
                            Spacing = 8,
                            Children =
                            {
                                new TextBlock { Text = v.Tag, FontSize = 14, FontWeight = FontWeight.Bold, Foreground = _p.Ink, VerticalAlignment = VerticalAlignment.Center },
                                BadgePill(active ? "Active" : v.IsExternal ? "External" : "Managed", accent: active)
                            }
                        },
                        new TextBlock { Text = v.DllPath, FontSize = 11, Foreground = _p.Muted, TextTrimming = TextTrimming.CharacterEllipsis }
                    }
                });
                var btns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
                if (!active)
                    btns.Children.Add(PillButton("Use", LauncherIcons.Check, true, () => { _cfg.TmodLoaderPath = captured.DllPath; _cfg.Save(); _statusMessage = $"Switched tML to {captured.Tag}."; RebuildShell(); }));
                btns.Children.Add(PillButton("Open", LauncherIcons.Folder, false, () => OpenFolder(captured.FolderPath)));
                if (!v.IsExternal && !active)
                    btns.Children.Add(PillButton("Delete", null, false, () => { TmlDownloader.DeleteInstalledVersion(captured); _statusMessage = $"Deleted {captured.Tag}."; RebuildShell(); }));
                Grid.SetColumn(btns, 1);
                row.Children.Add(btns);
                instStack.Children.Add(Card(row, pad: 10, bg: _p.SurfaceAlt));
            }
        }

        // Official GitHub Releases Catalog (ui_library.rs build_catalog)
        var catStack = new StackPanel { Spacing = 8 };
        catStack.Children.Add(new TextBlock { Text = "Official tModLoader Releases (GitHub)", FontSize = 16, FontWeight = FontWeight.Bold, Foreground = _p.Ink });
        if (_tmlCatalogLoading)
        {
            catStack.Children.Add(new TextBlock { Text = "Loading official tModLoader releases from GitHub...", FontSize = 12, Foreground = _p.Muted });
        }
        else if (_tmlCatalog.Count == 0)
        {
            catStack.Children.Add(PillButton("Load Official Release Catalog", LauncherIcons.Download, false, () => _ = LoadTmlCatalogAsync()));
        }
        else
        {
            foreach (var rel in _tmlCatalog)
            {
                var rCap = rel;
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
                row.Children.Add(new StackPanel
                {
                    Spacing = 2,
                    Children =
                    {
                        new StackPanel
                        {
                            Orientation = Orientation.Horizontal,
                            Spacing = 8,
                            Children =
                            {
                                new TextBlock { Text = rel.Tag, FontSize = 14, FontWeight = FontWeight.Bold, Foreground = _p.Ink, VerticalAlignment = VerticalAlignment.Center },
                                BadgePill(rel.IsPrerelease ? "Preview" : "Stable", accent: !rel.IsPrerelease)
                            }
                        },
                        new TextBlock
                        {
                            Text = $"{rel.Name} · {(rel.SizeBytes > 0 ? $"{rel.SizeBytes / 1048576.0:F1} MB · " : "")}{rel.PublishedUtc:yyyy-MM-dd}",
                            FontSize = 11,
                            Foreground = _p.Muted
                        }
                    }
                });
                var dlBtn = PillButton("Install", LauncherIcons.Download, false, () => _ = DownloadSpecificTmlReleaseAsync(rCap));
                Grid.SetColumn(dlBtn, 1);
                row.Children.Add(dlBtn);
                catStack.Children.Add(Card(row, pad: 10, bg: _p.SurfaceAlt));
            }
        }

        return new ScrollViewer
        {
            Content = new StackPanel
            {
                Spacing = 12,
                Children = { currentCard, Card(instStack, pad: 16), Card(catStack, pad: 16) }
            }
        };
    }

    private async Task LoadTmlCatalogAsync()
    {
        if (_tmlCatalogLoading) return;
        _tmlCatalogLoading = true;
        Dispatcher.UIThread.Post(RebuildShell);
        try
        {
            _tmlCatalog = await TmlDownloader.ListReleasesAsync(15);
            _statusMessage = $"Loaded {_tmlCatalog.Count} official tModLoader releases.";
        }
        catch (Exception ex)
        {
            _statusMessage = $"Catalog fetch failed: {ex.Message}";
            AppendLog("[tML ERR] " + ex);
        }
        finally
        {
            _tmlCatalogLoading = false;
            Dispatcher.UIThread.Post(RebuildShell);
        }
    }

    private async Task DownloadSpecificTmlReleaseAsync(TmlReleaseInfo release)
    {
        var task = _downloads.StartTask($"tModLoader {release.Tag}", "tModLoader");
        try
        {
            _statusMessage = $"Downloading tModLoader {release.Tag}...";
            Dispatcher.UIThread.Post(RebuildShell);
            var dll = await TmlDownloader.DownloadReleaseAsync(release, (msg, pct) =>
            {
                _downloads.UpdateTask(task, msg, pct);
                Dispatcher.UIThread.Post(() => { _statusMessage = msg; AppendLog("[tML] " + msg); });
            });
            _cfg.TmodLoaderPath = dll;
            _cfg.Save();
            _downloads.CompleteTask(task, $"Ready ({release.Tag})");
            _statusMessage = $"Installed and activated tModLoader {release.Tag}!";
        }
        catch (Exception ex)
        {
            _downloads.FailTask(task, ex.Message);
            _statusMessage = $"Download failed: {ex.Message}";
            AppendLog("[tML ERR] " + ex);
        }
        Dispatcher.UIThread.Post(RebuildShell);
    }

    private Button ColorActionButton(string label, string iconPath, IBrush bg, Action onClick)
    {
        var btn = new Button
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(16, 13),
            CornerRadius = new CornerRadius(12),
            Background = bg,
            BorderBrush = _p.Edge,
            BorderThickness = new Thickness(1),
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 10,
                Children =
                {
                    LauncherIcons.StrokeIcon(iconPath, Brushes.White, 17),
                    new TextBlock { Text = label, FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center }
                }
            }
        };
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private async Task DownloadLatestTmlAsync()
    {
        try
        {
            _statusMessage = "Downloading latest tModLoader...";
            RebuildShell();
            var dll = await TmlDownloader.DownloadLatestAsync(_cfg.DataRoot, msg =>
                Dispatcher.UIThread.Post(() => { _statusMessage = msg; AppendLog(msg); }));
            _cfg.TmodLoaderPath = dll;
            _cfg.Save();
            _statusMessage = $"tModLoader installed: {dll}";
        }
        catch (Exception ex)
        {
            _statusMessage = $"tModLoader download failed: {ex.Message}";
            AppendLog("[ERR] " + ex);
        }
        Dispatcher.UIThread.Post(RebuildShell);
    }

    private async Task SignInSteamAsync()
    {
        try
        {
            _steamStatus = "Starting MobileLauncher.Stores...";
            RebuildShell();
            var client = await EnsureStoresAsync();
            if (client == null)
            {
                _steamStatus = "MobileLauncher.Stores daemon not found in stores/ folder.";
                RebuildShell();
                return;
            }
            var resp = await client.CallAsync("steam.login", new JsonObject
            {
                ["username"] = _steamUserDraft.Trim(),
                ["password"] = _steamPassDraft
            });
            var data = resp["data"]?.AsObject();
            _steamPhase = data?["phase"]?.GetValue<string>() ?? "connecting";
            _steamStatus = data?["message"]?.GetValue<string>() ?? resp["error"]?.GetValue<string>() ?? "Sign-in started...";
            RebuildShell();

            for (int i = 0; i < 12; i++)
            {
                await Task.Delay(1200);
                var st = await client.CallAsync("status");
                var sObj = st["data"]?["steam"]?.AsObject();
                if (sObj != null)
                {
                    _steamPhase = sObj["phase"]?.GetValue<string>() ?? _steamPhase;
                    _steamStatus = sObj["message"]?.GetValue<string>() ?? _steamStatus;
                    Dispatcher.UIThread.Post(RebuildShell);
                    if (_steamPhase is "ready" or "error" or "device" or "email" or "confirmation") break;
                }
            }
        }
        catch (Exception ex)
        {
            _steamStatus = $"Steam login error: {ex.Message}";
            Dispatcher.UIThread.Post(RebuildShell);
        }
    }

    private async Task SubmitSteamGuardAsync()
    {
        try
        {
            var client = await EnsureStoresAsync();
            if (client == null) return;
            var resp = await client.CallAsync("steam.guard", new JsonObject { ["code"] = _steamGuardDraft.Trim() });
            _steamStatus = resp["data"]?["message"]?.GetValue<string>() ?? resp["error"]?.GetValue<string>() ?? "Submitted code.";
        }
        catch (Exception ex) { _steamStatus = ex.Message; }
        Dispatcher.UIThread.Post(RebuildShell);
    }

    private async Task OpenGogAuthAsync()
    {
        try
        {
            var client = await EnsureStoresAsync();
            if (client == null) { _gogStatus = "Stores daemon missing."; RebuildShell(); return; }
            var resp = await client.CallAsync("gog.auth", new JsonObject { ["state"] = Guid.NewGuid().ToString("N") });
            var url = resp["data"]?["url"]?.GetValue<string>();
            if (!string.IsNullOrWhiteSpace(url))
            {
                OpenUrl(url);
                _gogStatus = "Opened GOG login in browser. Paste the returned code below.";
            }
        }
        catch (Exception ex) { _gogStatus = ex.Message; }
        Dispatcher.UIThread.Post(RebuildShell);
    }

    private async Task SubmitGogCodeAsync()
    {
        try
        {
            var client = await EnsureStoresAsync();
            if (client == null) return;
            var resp = await client.CallAsync("gog.login", new JsonObject { ["code"] = _gogCodeDraft.Trim() });
            _gogStatus = resp["data"]?["message"]?.GetValue<string>() ?? resp["error"]?.GetValue<string>() ?? "GOG sign-in updated.";
        }
        catch (Exception ex) { _gogStatus = ex.Message; }
        Dispatcher.UIThread.Post(RebuildShell);
    }
}
