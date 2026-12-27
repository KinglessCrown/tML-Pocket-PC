using System.IO.Compression;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace TmlPocketPc.App;

public sealed partial class MainWindow
{
    // ==================================================================
    // MODS / STEAM WORKSHOP PAGE (Matches mobile screenshot 62448.jpg)
    // ==================================================================
    private Control BuildModsPage()
    {
        if (_modsTab == "resources")
        {
            return Card(new StackPanel
            {
                Spacing = 10,
                Children =
                {
                    new TextBlock { Text = "Resource Packs", FontSize = 18, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                    new TextBlock { Text = "Drop Terraria Resource Packs into your profile's ResourcePacks folder to load custom textures and audio.", FontSize = 13, Foreground = _p.Muted },
                    PillButton("Open ResourcePacks Folder", LauncherIcons.Folder, true, () => OpenFolder(Path.Combine(_cfg.DataRoot, "ResourcePacks")))
                }
            }, pad: 18);
        }

        if (_modsTab == "develop")
        {
            return Card(new StackPanel
            {
                Spacing = 10,
                Children =
                {
                    new TextBlock { Text = "Develop Mods", FontSize = 18, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                    new TextBlock { Text = "Mod source projects for this profile live in ModSources. Compile in-game or via dotnet tModLoader.dll.", FontSize = 13, Foreground = _p.Muted },
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 10,
                        Children =
                        {
                            PillButton("Open ModSources Folder", LauncherIcons.Folder, true, () => OpenFolder(Path.Combine(_cfg.DataRoot, "ModSources"))),
                            PillButton("Open Mods Folder", LauncherIcons.Folder, false, () => OpenFolder(ModManager.GetModsDir(_cfg.DataRoot)))
                        }
                    }
                }
            }, pad: 18);
        }

        var dock = new DockPanel { LastChildFill = true };

        // Top Search + Sort/Filters bar (matches screenshot 62448.jpg)
        var searchGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), Margin = new Thickness(0, 0, 0, 10) };

        var searchBox = StyledTextBox(_workshopQuery, "Search by name or Workshop item ID (e.g. Calamity, 2824688072)...");
        searchBox.TextChanged += (_, _) => _workshopQuery = searchBox.Text ?? "";
        searchBox.KeyDown += (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Enter)
                _ = SearchOrInstallWorkshopAsync();
        };
        Grid.SetColumn(searchBox, 0);
        searchGrid.Children.Add(searchBox);

        var sortCombo = new ComboBox
        {
            ItemsSource = new[] { "popular", "subscriptions", "highestRated", "newest", "updated" },
            SelectedItem = _workshopSort,
            Width = 140,
            Background = _p.SurfaceAlt,
            Foreground = _p.Ink,
            BorderBrush = _p.Edge,
            CornerRadius = new CornerRadius(12),
            Margin = new Thickness(8, 0, 8, 0)
        };
        sortCombo.SelectionChanged += (_, _) =>
        {
            if (sortCombo.SelectedItem is string s && s != _workshopSort)
            {
                _workshopSort = s;
                _ = QueryWorkshopAsync();
            }
        };
        Grid.SetColumn(sortCombo, 1);
        searchGrid.Children.Add(sortCombo);

        var searchBtn = PillButton(_workshopLoading ? "Loading..." : "Search / Install", LauncherIcons.Search, true, () => _ = SearchOrInstallWorkshopAsync());
        Grid.SetColumn(searchBtn, 2);
        searchGrid.Children.Add(searchBtn);

        var topBarCard = Card(new StackPanel
        {
            Spacing = 6,
            Children =
            {
                searchGrid,
                new TextBlock { Text = _workshopStatus, FontSize = 12, Foreground = _p.Muted }
            }
        }, pad: 12);
        topBarCard.Margin = new Thickness(0, 0, 0, 12);
        DockPanel.SetDock(topBarCard, Dock.Top);
        dock.Children.Add(topBarCard);

        // 2-Column Workshop Banner Cards
        var rows = new StackPanel { Spacing = 12 };
        if (_workshopItems.Count == 0)
        {
            rows.Children.Add(Card(new StackPanel
            {
                Spacing = 10,
                HorizontalAlignment = HorizontalAlignment.Center,
                Children =
                {
                    new TextBlock
                    {
                        Text = _workshopLoading ? "Querying Steam Workshop via MobileLauncher.Stores..." : "No Workshop results loaded yet.",
                        FontSize = 14,
                        Foreground = _p.Muted,
                        HorizontalAlignment = HorizontalAlignment.Center
                    },
                    PillButton("Browse Popular Mods", LauncherIcons.Download, true, () => _ = QueryWorkshopAsync())
                }
            }, pad: 28));
        }
        else
        {
            for (int i = 0; i < _workshopItems.Count; i += 2)
            {
                var rowGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
                var leftCard = BuildWorkshopCard(_workshopItems[i]);
                leftCard.Margin = new Thickness(0, 0, 6, 0);
                Grid.SetColumn(leftCard, 0);
                rowGrid.Children.Add(leftCard);

                if (i + 1 < _workshopItems.Count)
                {
                    var rightCard = BuildWorkshopCard(_workshopItems[i + 1]);
                    rightCard.Margin = new Thickness(6, 0, 0, 0);
                    Grid.SetColumn(rightCard, 1);
                    rowGrid.Children.Add(rightCard);
                }
                rows.Children.Add(rowGrid);
            }
        }

        dock.Children.Add(new ScrollViewer { Content = rows });
        return dock;
    }

    private Border BuildWorkshopCard(WorkshopCardData item)
    {
        // Top banner area (132px height) with darkened gradient overlay, stars, comments/pics pills, and mod icon + title
        var bannerGrid = new Grid { Height = 132, Background = _p.SurfaceAlt };

        var bannerImg = new Image { Stretch = Stretch.UniformToFill, Opacity = 0.55 };
        if (!string.IsNullOrWhiteSpace(item.BannerUrl))
            LoadRemoteBitmapInto(item.BannerUrl, bannerImg);
        bannerGrid.Children.Add(bannerImg);

        // Gradient scrim for legible text over any mod banner
        bannerGrid.Children.Add(new Border
        {
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(Color.Parse("#66090D1C"), 0),
                    new GradientStop(Color.Parse("#DD0D1326"), 1)
                }
            }
        });

        // Top badges row: ★ votes on left, comments + pics on right
        var topOverlay = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), Margin = new Thickness(10, 8), VerticalAlignment = VerticalAlignment.Top };
        topOverlay.Children.Add(DarkPill($"★ {FormatCount(item.VotesUp)}"));
        var rightBadges = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children =
            {
                DarkPill($"💬 {item.CommentCount}"),
                DarkPill($"{Math.Max(1, item.PreviewCount)} pics")
            }
        };
        Grid.SetColumn(rightBadges, 2);
        topOverlay.Children.Add(rightBadges);
        bannerGrid.Children.Add(topOverlay);

        // Bottom overlay: square mod preview icon + Title + tags
        var bottomOverlay = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            Margin = new Thickness(12, 10),
            VerticalAlignment = VerticalAlignment.Bottom
        };
        var thumbImg = new Image { Width = 44, Height = 44, Stretch = Stretch.UniformToFill };
        if (!string.IsNullOrWhiteSpace(item.PreviewUrl))
            LoadRemoteBitmapInto(item.PreviewUrl, thumbImg);
        else if (_bmpTml != null)
            thumbImg.Source = _bmpTml;

        bottomOverlay.Children.Add(new Border
        {
            Width = 44,
            Height = 44,
            CornerRadius = new CornerRadius(8),
            ClipToBounds = true,
            BorderBrush = _p.Edge,
            BorderThickness = new Thickness(1),
            Child = thumbImg
        });
        bottomOverlay.Children.Add(new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Spacing = 2,
            Children =
            {
                new TextBlock
                {
                    Text = item.Title,
                    FontSize = 15,
                    FontWeight = FontWeight.Bold,
                    Foreground = Brushes.White,
                    MaxWidth = 280,
                    TextTrimming = TextTrimming.CharacterEllipsis
                },
                new TextBlock
                {
                    Text = string.IsNullOrWhiteSpace(item.TagsText) ? item.Author : item.TagsText,
                    FontSize = 11,
                    Foreground = LauncherTheme.Brush("#D7E2FF"),
                    MaxWidth = 280,
                    TextTrimming = TextTrimming.CharacterEllipsis
                }
            }
        });
        bannerGrid.Children.Add(bottomOverlay);

        // Footer bar: "40.5k subs · Client" + bright Download pill button
        var footer = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(12, 10) };
        var subText = string.IsNullOrWhiteSpace(item.ModSide)
            ? $"{FormatCount(item.Subscriptions)} subs"
            : $"{FormatCount(item.Subscriptions)} subs · {item.ModSide}";
        footer.Children.Add(new TextBlock
        {
            Text = subText,
            FontSize = 12,
            Foreground = _p.Muted,
            VerticalAlignment = VerticalAlignment.Center
        });

        var dlBtn = PillButton("Download", null, true, () => _ = DownloadWorkshopItemAsync(item.Id, item.Title));
        Grid.SetColumn(dlBtn, 1);
        footer.Children.Add(dlBtn);

        var cardStack = new StackPanel { Children = { bannerGrid, footer } };
        return new Border
        {
            Background = _p.Surface,
            BorderBrush = _p.Edge,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(_p.CardRadius),
            ClipToBounds = true,
            Child = cardStack
        };
    }

    private static Border DarkPill(string text) => new()
    {
        Background = LauncherTheme.Brush("#AA0B1020"),
        CornerRadius = new CornerRadius(10),
        Padding = new Thickness(8, 3),
        Child = new TextBlock { Text = text, FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White }
    };

    private static string FormatCount(long n) =>
        n >= 1_000_000 ? $"{n / 1_000_000.0:0.0}m"
        : n >= 1_000 ? $"{n / 1_000.0:0.0}k"
        : n.ToString();

    private void LoadRemoteBitmapInto(string url, Image target)
    {
        if (_remoteImageCache.TryGetValue(url, out var cached))
        {
            target.Source = cached;
            return;
        }
        _ = Task.Run(async () =>
        {
            try
            {
                var bytes = await ImageHttp.GetByteArrayAsync(url);
                using var ms = new MemoryStream(bytes);
                var bmp = new Bitmap(ms);
                Dispatcher.UIThread.Post(() =>
                {
                    _remoteImageCache[url] = bmp;
                    target.Source = bmp;
                });
            }
            catch { }
        });
    }

    private async Task SearchOrInstallWorkshopAsync()
    {
        var maybeId = WorkshopDownloader.ExtractWorkshopId(_workshopQuery);
        if (maybeId != null)
        {
            await DownloadWorkshopItemAsync(maybeId, $"Workshop #{maybeId}");
            return;
        }
        await QueryWorkshopAsync();
    }

    private async Task QueryWorkshopAsync()
    {
        if (_workshopLoading) return;
        _workshopLoading = true;
        _workshopStatus = "Fetching Steam Workshop catalog...";
        Dispatcher.UIThread.Post(RebuildShell);

        try
        {
            var client = await EnsureStoresAsync();
            if (client == null)
            {
                _workshopStatus = "MobileLauncher.Stores daemon not found. Paste a Workshop ID or URL to download via SteamCMD.";
                return;
            }

            var resp = await client.CallAsync("workshop.query", new JsonObject
            {
                ["appId"] = 1281930u,
                ["sort"] = _workshopSort,
                ["page"] = 1u,
                ["pageSize"] = 16u,
                ["search"] = _workshopQuery.Trim(),
                ["version"] = "1.4.4"
            });

            if (resp["ok"]?.GetValue<bool>() != true)
            {
                _workshopStatus = resp["error"]?.GetValue<string>() ?? "Workshop query failed.";
                return;
            }

            var list = new List<WorkshopCardData>();
            var arr = resp["data"]?["items"]?.AsArray();
            if (arr != null)
            {
                foreach (var node in arr)
                {
                    if (node is not JsonObject obj) continue;
                    var tags = obj["features"]?.AsArray()?.Select(x => x?.GetValue<string>()).Where(x => !string.IsNullOrWhiteSpace(x)).Take(3) ?? [];
                    list.Add(new WorkshopCardData
                    {
                        Id = obj["id"]?.GetValue<string>() ?? "",
                        Title = obj["title"]?.GetValue<string>() ?? "Unknown Mod",
                        Author = obj["author"]?.GetValue<string>() ?? "",
                        TagsText = string.Join(" · ", tags),
                        ModSide = obj["modSide"]?.GetValue<string>() ?? "",
                        Subscriptions = obj["subscriptions"]?.GetValue<long>() ?? 0,
                        VotesUp = obj["votesUp"]?.GetValue<long>() ?? 0,
                        CommentCount = obj["commentCount"]?.GetValue<long>() ?? 0,
                        PreviewCount = obj["previewCount"]?.GetValue<int>() ?? 1,
                        PreviewUrl = obj["previewUrl"]?.GetValue<string>() ?? "",
                        BannerUrl = obj["bannerUrl"]?.GetValue<string>() ?? ""
                    });
                }
            }
            _workshopItems = list;
            _workshopStatus = $"Showing {_workshopItems.Count} mods from Steam Workshop.";
        }
        catch (Exception ex)
        {
            _workshopStatus = $"Workshop error: {ex.Message}";
            AppendLog("[Workshop ERR] " + ex);
        }
        finally
        {
            _workshopLoading = false;
            Dispatcher.UIThread.Post(RebuildShell);
        }
    }

    private async Task DownloadWorkshopItemAsync(string workshopId, string title)
    {
        _workshopStatus = $"Downloading {title} ({workshopId})...";
        Dispatcher.UIThread.Post(RebuildShell);

        try
        {
            var client = await EnsureStoresAsync();
            if (client != null)
            {
                var taskId = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                var resp = await client.CallStreamingAsync(
                    "workshop.download",
                    new JsonObject { ["appId"] = 1281930u, ["id"] = workshopId, ["taskId"] = taskId },
                    transferId: $"ws-{taskId}",
                    onProgress: (msg, pct) => Dispatcher.UIThread.Post(() =>
                    {
                        _workshopStatus = pct >= 0 ? $"{title}: {msg} ({pct}%)" : $"{title}: {msg}";
                        AppendLog($"[Workshop] {_workshopStatus}");
                    }));

                if (resp["ok"]?.GetValue<bool>() == true)
                {
                    var file = resp["data"]?["file"]?.GetValue<string>();
                    if (!string.IsNullOrWhiteSpace(file) && File.Exists(file))
                    {
                        var installedName = InstallDownloadedPayload(file, title);
                        _workshopStatus = $"Installed {installedName} into {_activeProfile}!";
                        ReloadProfileData();
                        Dispatcher.UIThread.Post(RebuildShell);
                        return;
                    }
                }
                AppendLog("[Workshop] Stores RPC download fell back to SteamCMD: " + (resp["error"]?.GetValue<string>() ?? "unknown"));
            }

            // Fallback to WorkshopDownloader (SteamCMD / direct URL)
            var dest = await WorkshopDownloader.DownloadModAsync(workshopId, _cfg.DataRoot, msg =>
                Dispatcher.UIThread.Post(() => { _workshopStatus = msg; AppendLog(msg); }));
            _workshopStatus = $"Installed {Path.GetFileName(dest)}!";
            ReloadProfileData();
        }
        catch (Exception ex)
        {
            _workshopStatus = $"Download failed: {ex.Message}";
            AppendLog("[Workshop ERR] " + ex);
        }
        Dispatcher.UIThread.Post(RebuildShell);
    }

    private string InstallDownloadedPayload(string payloadPath, string fallbackTitle)
    {
        var modsDir = ModManager.GetModsDir(_cfg.DataRoot);
        Directory.CreateDirectory(modsDir);

        byte[] magic = new byte[4];
        using (var fs = File.OpenRead(payloadPath))
            fs.Read(magic, 0, 4);

        // Direct TMOD binary
        if (magic[0] == (byte)'T' && magic[1] == (byte)'M' && magic[2] == (byte)'O' && magic[3] == (byte)'D')
        {
            var safe = string.Concat(fallbackTitle.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).Trim();
            if (string.IsNullOrWhiteSpace(safe)) safe = "WorkshopMod";
            var dest = Path.Combine(modsDir, safe + ".tmod");
            File.Copy(payloadPath, dest, overwrite: true);
            return Path.GetFileName(dest);
        }

        // ZIP archive produced by WorkshopService.Downloads
        using var zip = ZipFile.OpenRead(payloadPath);
        var tmodEntries = zip.Entries
            .Where(e => e.Name.EndsWith(".tmod", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(e => e.LastWriteTime)
            .ToList();
        if (tmodEntries.Count == 0)
            throw new InvalidDataException("Downloaded Workshop archive did not contain a .tmod file.");

        var entry = tmodEntries[0];
        var target = Path.Combine(modsDir, Path.GetFileName(entry.Name));
        entry.ExtractToFile(target, overwrite: true);
        return Path.GetFileName(target);
    }

    // ==================================================================
    // MANAGE PAGE (Matches mobile screenshot 62445.jpg)
    // ==================================================================
    private Control BuildManagePage()
    {
        if (_manageTab == "characters") return BuildManageSavesTab(isWorlds: false);
        if (_manageTab == "worlds") return BuildManageSavesTab(isWorlds: true);
        if (_manageTab == "packs") return BuildManageModPacksTab();

        var dock = new DockPanel { LastChildFill = true };

        var rows = new StackPanel { Spacing = 10 };
        void PopulateManageRows()
        {
            rows.Children.Clear();
            var filtered = _mods.Where(m =>
                (_manageFilter == "all" || (_manageFilter == "enabled" && m.Enabled) || (_manageFilter == "disabled" && !m.Enabled)) &&
                (string.IsNullOrWhiteSpace(_manageSearch) || m.Name.Contains(_manageSearch.Trim(), StringComparison.OrdinalIgnoreCase))
            );
            var list = (_manageSortDesc
                ? filtered.OrderByDescending(m => m.Name, StringComparer.OrdinalIgnoreCase)
                : filtered.OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase)).ToList();

            if (list.Count == 0)
            {
                rows.Children.Add(Card(new StackPanel
                {
                    Spacing = 10,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Children =
                    {
                        new TextBlock { Text = _mods.Count == 0 ? "No .tmod files installed in this profile yet." : "No installed mods match your filter.", Foreground = _p.Muted },
                        PillButton("Browse Steam Workshop", LauncherIcons.Download, true, () => Navigate("mods", "mods"))
                    }
                }, pad: 24));
                return;
            }

            for (int i = 0; i < list.Count; i += 2)
            {
                var rowGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
                var left = BuildInstalledModCard(list[i]);
                left.Margin = new Thickness(0, 0, 6, 0);
                Grid.SetColumn(left, 0);
                rowGrid.Children.Add(left);

                if (i + 1 < list.Count)
                {
                    var right = BuildInstalledModCard(list[i + 1]);
                    right.Margin = new Thickness(6, 0, 0, 0);
                    Grid.SetColumn(right, 1);
                    rowGrid.Children.Add(right);
                }
                rows.Children.Add(rowGrid);
            }
        }

        // Top Filter Toolbar Card (matches screenshot 62445.jpg)
        var filterSearch = StyledTextBox(_manageSearch, "Search installed mods...", width: 220);
        filterSearch.TextChanged += (_, _) => { _manageSearch = filterSearch.Text ?? ""; PopulateManageRows(); };

        var row1 = new WrapPanel { Orientation = Orientation.Horizontal };
        void AddFilterChip(Control c) { c.Margin = new Thickness(0, 0, 8, 8); row1.Children.Add(c); }

        AddFilterChip(filterSearch);
        AddFilterChip(FilterChip("All", _manageFilter == "all", () => { _manageFilter = "all"; RebuildShell(); }));
        AddFilterChip(FilterChip("Enabled", _manageFilter == "enabled", () => { _manageFilter = "enabled"; RebuildShell(); }));
        AddFilterChip(FilterChip("Disabled", _manageFilter == "disabled", () => { _manageFilter = "disabled"; RebuildShell(); }));
        AddFilterChip(FilterChip(_manageSortDesc ? "Sort: Z-A" : "Sort: A-Z", false, () => { _manageSortDesc = !_manageSortDesc; RebuildShell(); }));
        AddFilterChip(PillButton("Enable all", null, false, () =>
        {
            foreach (var m in _mods) m.Enabled = true;
            ModManager.SaveEnabled(_cfg.DataRoot, _mods);
            RebuildShell();
        }));
        AddFilterChip(PillButton("Disable All", null, false, () =>
        {
            foreach (var m in _mods) m.Enabled = false;
            ModManager.SaveEnabled(_cfg.DataRoot, _mods);
            RebuildShell();
        }));
        AddFilterChip(PillButton("Refresh", null, false, () => { ReloadProfileData(); RebuildShell(); }));

        var toolbarCard = Card(row1, pad: 12);
        toolbarCard.Margin = new Thickness(0, 0, 0, 12);
        DockPanel.SetDock(toolbarCard, Dock.Top);
        dock.Children.Add(toolbarCard);

        PopulateManageRows();
        dock.Children.Add(new ScrollViewer { Content = rows });
        return dock;
    }

    private Button FilterChip(string label, bool selected, Action onClick)
    {
        var btn = new Button
        {
            Content = label,
            Padding = new Thickness(14, 7),
            CornerRadius = new CornerRadius(14),
            FontSize = 13,
            FontWeight = selected ? FontWeight.SemiBold : FontWeight.Normal,
            Background = selected ? _p.Selected : _p.SurfaceAlt,
            Foreground = _p.Ink,
            BorderBrush = selected ? _p.Accent : _p.Edge,
            BorderThickness = new Thickness(1)
        };
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private Border BuildInstalledModCard(ModEntry mod)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto") };

        // Left mod icon box
        var iconBox = new Border
        {
            Width = 48,
            Height = 48,
            CornerRadius = new CornerRadius(10),
            Background = _p.SurfaceAlt,
            BorderBrush = _p.Edge,
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 0, 12, 0),
            Child = _bmpTml != null
                ? new Image { Source = _bmpTml, Width = 34, Height = 34 }
                : LauncherIcons.StrokeIcon(LauncherIcons.Mod, _p.Muted, 24)
        };
        Grid.SetColumn(iconBox, 0);
        grid.Children.Add(iconBox);

        // Middle metadata
        var sizeText = mod.SizeBytes >= 1024 * 1024
            ? $"{mod.SizeBytes / (1024.0 * 1024.0):F1} MB"
            : $"{mod.SizeBytes / 1024.0:F1} KB";
        var meta = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Spacing = 3,
            Children =
            {
                new TextBlock { Text = mod.Name, FontSize = 14, FontWeight = FontWeight.Bold, Foreground = _p.Ink, TextTrimming = TextTrimming.CharacterEllipsis },
                new TextBlock { Text = $"{sizeText} · {(mod.Enabled ? "Enabled" : "Disabled")}", FontSize = 12, Foreground = _p.Muted }
            }
        };
        Grid.SetColumn(meta, 1);
        grid.Children.Add(meta);

        // Gear button -> jump to ModConfig editor
        var gearBtn = CircleIconButton(LauncherIcons.Settings, "Edit ModConfig JSON", () =>
        {
            var cfgDir = Path.Combine(_cfg.DataRoot, "ModConfigs");
            if (Directory.Exists(cfgDir))
            {
                var match = Directory.GetFiles(cfgDir, "*.json")
                    .Select(Path.GetFileName)
                    .FirstOrDefault(f => f != null && f.StartsWith(mod.Name, StringComparison.OrdinalIgnoreCase));
                if (match != null) _selectedModConfigFile = match;
            }
            Navigate("tools", "patches");
        });
        gearBtn.Margin = new Thickness(6, 0);
        Grid.SetColumn(gearBtn, 2);
        grid.Children.Add(gearBtn);

        // ToggleSwitch matching screenshot 62445.jpg
        var toggle = new ToggleSwitch
        {
            IsChecked = mod.Enabled,
            OnContent = "",
            OffContent = "",
            VerticalAlignment = VerticalAlignment.Center
        };
        toggle.IsCheckedChanged += (_, _) =>
        {
            mod.Enabled = toggle.IsChecked == true;
            ModManager.SaveEnabled(_cfg.DataRoot, _mods);
        };
        Grid.SetColumn(toggle, 3);
        grid.Children.Add(toggle);

        return Card(grid, pad: 12);
    }

    private Control BuildManageSavesTab(bool isWorlds)
    {
        var items = isWorlds
            ? SaveLibraryManager.LoadWorlds(_cfg.DataRoot)
            : SaveLibraryManager.LoadPlayers(_cfg.DataRoot);

        var stack = new StackPanel { Spacing = 10 };
        stack.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children =
            {
                PillButton(isWorlds ? "Open Worlds Folder" : "Open Players Folder", LauncherIcons.Folder, false, () =>
                    OpenFolder(isWorlds ? SaveLibraryManager.GetWorldsDir(_cfg.DataRoot) : SaveLibraryManager.GetPlayersDir(_cfg.DataRoot))),
                PillButton("Backup All Saves (.zip)", LauncherIcons.Download, true, () =>
                {
                    try
                    {
                        var zip = SaveLibraryManager.BackupSavesToZip(_cfg.DataRoot, _activeProfile);
                        _statusMessage = $"Backup created: {Path.GetFileName(zip)}";
                    }
                    catch (Exception ex) { _statusMessage = $"Backup failed: {ex.Message}"; }
                    RebuildShell();
                }),
                new TextBlock { Text = _statusMessage, VerticalAlignment = VerticalAlignment.Center, FontSize = 12, Foreground = _p.Accent }
            }
        });

        if (items.Count == 0)
        {
            stack.Children.Add(Card(new TextBlock
            {
                Text = isWorlds ? "No .wld world files found in this profile." : "No .plr character files found in this profile.",
                Foreground = _p.Muted
            }, pad: 20));
        }
        else
        {
            foreach (var entry in items)
            {
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
                row.Children.Add(new StackPanel
                {
                    Spacing = 2,
                    Children =
                    {
                        new TextBlock { Text = entry.Name, FontSize = 15, FontWeight = FontWeight.SemiBold, Foreground = _p.Ink },
                        new TextBlock { Text = $"{entry.SizeBytes / 1024.0:F1} KB · Modified {entry.LastWriteLocal:g}", FontSize = 12, Foreground = _p.Muted }
                    }
                });
                var badge = BadgePill(isWorlds ? "World" : "Character");
                badge.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(badge, 1);
                row.Children.Add(badge);
                stack.Children.Add(Card(row, pad: 12));
            }
        }

        return new ScrollViewer { Content = stack };
    }

    private Control BuildManageModPacksTab()
    {
        var profiles = ProfileManager.ListProfiles();
        var newNameBox = StyledTextBox("", "New instance / modpack name (e.g. Calamity-Infernum)", width: 280);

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
                        new TextBlock { Text = "Instance & Mod Pack Profiles", FontSize = 17, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                        new TextBlock { Text = "Each profile isolates its own Mods/, Worlds/, Players/, ModConfigs/, benchmarks/, and PerfConfig.json.", FontSize = 12, Foreground = _p.Muted },
                        new StackPanel
                        {
                            Orientation = Orientation.Horizontal,
                            Spacing = 8,
                            Children =
                            {
                                newNameBox,
                                PillButton("Create Profile", LauncherIcons.Plus, true, () =>
                                {
                                    var raw = newNameBox.Text?.Trim();
                                    if (string.IsNullOrWhiteSpace(raw)) return;
                                    var created = ProfileManager.CreateProfile(raw);
                                    SwitchProfile(created);
                                })
                            }
                        }
                    }
                }, pad: 16)
            }
        };

        foreach (var prof in profiles)
        {
            bool active = prof.Equals(_activeProfile, StringComparison.OrdinalIgnoreCase);
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            row.Children.Add(new StackPanel
            {
                Spacing = 2,
                Children =
                {
                    new TextBlock { Text = prof, FontSize = 15, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                    new TextBlock { Text = ProfileManager.GetProfileDataRoot(prof), FontSize = 12, Foreground = _p.Muted }
                }
            });
            var captured = prof;
            var btn = PillButton(active ? "Active" : "Switch", active ? LauncherIcons.Check : null, active, () => SwitchProfile(captured));
            Grid.SetColumn(btn, 1);
            row.Children.Add(btn);
            stack.Children.Add(Card(row, pad: 14, border: active ? _p.Accent : _p.Edge, borderThickness: active ? 2 : 1));
        }

        return new ScrollViewer { Content = stack };
    }
}
