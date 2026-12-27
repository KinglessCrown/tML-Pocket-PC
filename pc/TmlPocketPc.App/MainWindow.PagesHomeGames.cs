using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace TmlPocketPc.App;

public sealed partial class MainWindow
{
    // ==================================================================
    // HOME PAGE (Matches mobile screenshot 62442.jpg)
    // ==================================================================
    private Control BuildHomePage()
    {
        var dock = new DockPanel { LastChildFill = true };

        // Bottom Launch Dock Bar (Terraria assets | Instance picker | Launch game)
        var launchBar = BuildBottomLaunchDock();
        DockPanel.SetDock(launchBar, Dock.Bottom);
        dock.Children.Add(launchBar);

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

        // Dashboard: Left "Game setup" card + Right 2x2 "Shortcuts" grid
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
                SetupRow("Runtime", IsNativePerfReady ? ".NET 10 · Native Rust perf-core active" : ".NET 10 · Managed fast paths", true, () => Navigate("settings", "performance")),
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
        setupCard.Margin = new Thickness(0, 0, 12, 0);
        Grid.SetColumn(setupCard, 0);
        mainGrid.Children.Add(setupCard);

        // Right column: Shortcuts header + 2x2 cards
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
                    new TextBlock { Text = "Custom", FontSize = 13, Foreground = _p.Muted, VerticalAlignment = VerticalAlignment.Center },
                    LauncherIcons.StrokeIcon(LauncherIcons.Sliders, _p.Muted, 15)
                }
            }
        };
        customBtn.Click += (_, _) => Navigate("settings", "appearance");
        Grid.SetColumn(customBtn, 1);
        shortcutsHeader.Children.Add(customBtn);

        var shortcutsGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            RowDefinitions = new RowDefinitions("*,*")
        };

        AddShortcutTile(shortcutsGrid, 0, 0, LauncherIcons.Mod, "Mod management", "Activation and dependencies", () => Navigate("manage", "mods"));
        AddShortcutTile(shortcutsGrid, 1, 0, LauncherIcons.Download, "Get mods", "Browse and update", () => Navigate("mods", "mods"));
        AddShortcutTile(shortcutsGrid, 0, 1, LauncherIcons.Chart, "Benchmarks", "Frame-time & telemetry logs", () => Navigate("tools", "benchmarks"));
        AddShortcutTile(shortcutsGrid, 1, 1, LauncherIcons.Folder, "Game directory", "Assets and saves", () => OpenFolder(_cfg.DataRoot));

        var rightDock = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(shortcutsHeader, Dock.Top);
        rightDock.Children.Add(shortcutsHeader);
        rightDock.Children.Add(shortcutsGrid);
        Grid.SetColumn(rightDock, 1);
        mainGrid.Children.Add(rightDock);

        dock.Children.Add(mainGrid);
        return dock;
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
        var check = LauncherIcons.StrokeIcon(ok ? LauncherIcons.Check : LauncherIcons.ChevronRight, ok ? LauncherTheme.Brush("#6FE3A2") : _p.Muted, 18);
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
        var content = new StackPanel
        {
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                LauncherIcons.StrokeIcon(iconPath, _p.Muted, 22),
                new TextBlock { Text = title, FontSize = 15, FontWeight = FontWeight.SemiBold, Foreground = _p.Ink },
                new TextBlock { Text = subtitle, FontSize = 12, Foreground = _p.Muted }
            }
        };

        var btn = new Button
        {
            Content = content,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            VerticalContentAlignment = VerticalAlignment.Center,
            Background = _p.Surface,
            BorderBrush = _p.Edge,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(_p.CardRadius),
            Padding = new Thickness(16),
            Margin = new Thickness(col == 0 ? 0 : 6, row == 0 ? 0 : 6, col == 1 ? 0 : 6, row == 1 ? 0 : 6)
        };
        btn.Click += (_, _) => onClick();
        Grid.SetColumn(btn, col);
        Grid.SetRow(btn, row);
        grid.Children.Add(btn);
    }

    private Border BuildBottomLaunchDock()
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto,Auto") };

        // Left: Terraria assets button
        var leftStack = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, VerticalAlignment = VerticalAlignment.Center };
        if (_bmpTerraria != null)
            leftStack.Children.Add(new Image { Source = _bmpTerraria, Width = 34, Height = 34 });
        leftStack.Children.Add(new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock { Text = "Terraria assets", FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = _p.Ink },
                new TextBlock
                {
                    Text = IsContentReady ? "PC Edition · Ready" : "Not configured",
                    FontSize = 12,
                    Foreground = _p.Muted
                }
            }
        });
        leftStack.Children.Add(LauncherIcons.StrokeIcon(LauncherIcons.ChevronRight, _p.Muted, 16));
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

        // Quick log button
        var logBtn = CircleIconButton(LauncherIcons.File, "Open Launch Console", () => Navigate("tools", "console"));
        logBtn.Margin = new Thickness(0, 0, 10, 0);
        Grid.SetColumn(logBtn, 1);
        grid.Children.Add(logBtn);

        // Instance selector pill
        var profiles = ProfileManager.ListProfiles();
        var profileCombo = new ComboBox
        {
            ItemsSource = profiles,
            SelectedItem = _activeProfile,
            MinWidth = 175,
            VerticalAlignment = VerticalAlignment.Center,
            Background = _p.SurfaceAlt,
            Foreground = _p.Ink,
            BorderBrush = _p.Edge,
            CornerRadius = new CornerRadius(14),
            Margin = new Thickness(0, 0, 12, 0)
        };
        profileCombo.SelectionChanged += (_, _) =>
        {
            if (profileCombo.SelectedItem is string s && s != _activeProfile)
                SwitchProfile(s);
        };
        Grid.SetColumn(profileCombo, 2);
        grid.Children.Add(profileCombo);

        // Bright Launch / Stop game pill
        bool running = _runningProcess is { HasExited: false };
        var launchBtn = new Button
        {
            Padding = new Thickness(22, 12),
            CornerRadius = new CornerRadius(18),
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

        return Card(grid, pad: 12);
    }

    private Control BuildProfileOverviewTab()
    {
        var worlds = SaveLibraryManager.LoadWorlds(_cfg.DataRoot);
        var players = SaveLibraryManager.LoadPlayers(_cfg.DataRoot);
        var enabledMods = _mods.Count(m => m.Enabled);

        return new ScrollViewer
        {
            Margin = new Thickness(0, 0, 0, 12),
            Content = Card(new StackPanel
            {
                Spacing = 10,
                Children =
                {
                    new TextBlock { Text = $"Profile Overview · {_activeProfile}", FontSize = 18, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                    new TextBlock { Text = $"Data directory: {_cfg.DataRoot}", FontSize = 12, Foreground = _p.Muted },
                    DividerLine(),
                    new TextBlock { Text = $"Active Mods: {enabledMods} / {_mods.Count}", FontSize = 14, Foreground = _p.Ink },
                    new TextBlock { Text = $"Worlds: {worlds.Count}   ·   Characters: {players.Count}", FontSize = 14, Foreground = _p.Ink },
                    new TextBlock { Text = $"Performance Profile: {_cfg.PerfProfile}   ·   Dust Cap: {_perf.MaxActiveDustBudget}", FontSize = 14, Foreground = _p.Ink },
                    new TextBlock { Text = $"Live Telemetry: {_liveBenchSummary}", FontSize = 13, Foreground = _p.Accent },
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 10,
                        Margin = new Thickness(0, 8, 0, 0),
                        Children =
                        {
                            PillButton("Manage Mod Packs & Profiles", LauncherIcons.Wrench, true, () => Navigate("manage", "packs")),
                            PillButton("Open Data Folder", LauncherIcons.Folder, false, () => OpenFolder(_cfg.DataRoot))
                        }
                    }
                }
            }, pad: 18)
        };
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
                    new TextBlock { Text = "Installed launcher: v0.7.1 (Mobile-to-PC UI + Native Rust perf-core + Stores Daemon)", FontSize = 13, Foreground = _p.Muted },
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
    // GAMES PAGE (Matches mobile screenshot 62443.jpg)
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
                        LauncherIcons.StrokeIcon(LauncherIcons.User, _p.Ink, 26),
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
                ColorActionButton("Sign in to Steam", LauncherIcons.User, _p.SteamTint, () =>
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
                        BadgePill("GOG"),
                        new TextBlock { Text = "GOG", FontSize = 20, FontWeight = FontWeight.Bold, Foreground = _p.Ink, VerticalAlignment = VerticalAlignment.Center }
                    }
                },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Children = { BadgePill("DRM-Free") }
                },
                ColorActionButton("Sign in to GOG", LauncherIcons.User, _p.GogTint, () =>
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

        // Card 3: PC / Local Edition (replaces Android edition card from screenshot)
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
            header.Children.Add(new Image { Source = _bmpTml, Width = 38, Height = 38 });
        header.Children.Add(new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock { Text = "tModLoader Runtime", FontSize = 18, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                new TextBlock { Text = IsTmlReady ? "Installed and ready for multicore launch" : "Download or locate tModLoader.dll", FontSize = 12, Foreground = _p.Muted }
            }
        });

        return new ScrollViewer
        {
            Content = Card(new StackPanel
            {
                Spacing = 12,
                Children =
                {
                    header,
                    new TextBlock { Text = "tModLoader.dll Path:", FontSize = 12, Foreground = _p.Muted },
                    tmlPathBox,
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 10,
                        Children =
                        {
                            PillButton("Download Latest tModLoader", LauncherIcons.Download, true, () => _ = DownloadLatestTmlAsync()),
                            PillButton("Auto-Detect Steam tModLoader", LauncherIcons.Search, false, () =>
                            {
                                _cfg.TmodLoaderPath = LauncherConfig.DetectTmodLoader() ?? _cfg.TmodLoaderPath;
                                _cfg.Save();
                                RebuildShell();
                            })
                        }
                    },
                    new TextBlock { Text = _statusMessage, FontSize = 12, Foreground = _p.Accent }
                }
            }, pad: 18)
        };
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

            // Poll status briefly so user sees Steam Guard / ready state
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
        catch (Exception ex)
        {
            _steamStatus = ex.Message;
        }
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
