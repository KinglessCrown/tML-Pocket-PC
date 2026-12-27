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
    // MODS / STEAM WORKSHOP PAGE (ui_store.rs build_workshop: Filters + Pagination)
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
                    new TextBlock { Text = "Drop Terraria Resource Packs into your instance's ResourcePacks folder to load custom textures and audio.", FontSize = 13, Foreground = _p.Muted },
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
                    new TextBlock { Text = "Mod source projects for this instance live in ModSources.", FontSize = 13, Foreground = _p.Muted },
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

        // Header Panel matching ui_store.rs: Search + Filters button + collapsible filter chips
        var searchGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto") };

        var searchBox = StyledTextBox(_workshopQuery, "Search by name or Workshop item ID (e.g. Calamity, 2824688072)...");
        searchBox.TextChanged += (_, _) => _workshopQuery = searchBox.Text ?? "";
        searchBox.KeyDown += (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Enter)
            {
                _workshopPage = 1;
                _ = SearchOrInstallWorkshopAsync();
            }
        };
        Grid.SetColumn(searchBox, 0);
        searchGrid.Children.Add(searchBox);

        var filterBtn = PillButton("Filters", LauncherIcons.Sliders, _workshopFiltersOpen, () =>
        {
            _workshopFiltersOpen = !_workshopFiltersOpen;
            RebuildShell();
        });
        filterBtn.Margin = new Thickness(8, 0);
        Grid.SetColumn(filterBtn, 1);
        searchGrid.Children.Add(filterBtn);

        var searchBtn = PillButton(_workshopLoading ? "Loading..." : "Search / Install", LauncherIcons.Search, true, () =>
        {
            _workshopPage = 1;
            _ = SearchOrInstallWorkshopAsync();
        });
        Grid.SetColumn(searchBtn, 2);
        searchGrid.Children.Add(searchBtn);

        var hdrStack = new StackPanel { Spacing = 8, Children = { searchGrid } };

        if (_workshopFiltersOpen)
        {
            var filtersWrap = new WrapPanel { Orientation = Orientation.Horizontal };
            void AddChip(string label, bool active, Action onClick)
            {
                var c = FilterChip(label, active, onClick);
                c.Margin = new Thickness(0, 0, 6, 6);
                filtersWrap.Children.Add(c);
            }

            foreach (var (k, lbl) in new[] { ("popular", "Popular"), ("subscriptions", "Most Subscribed"), ("highestRated", "Top Rated"), ("newest", "Newest"), ("updated", "Recently Updated") })
            {
                var sortKey = k;
                AddChip(lbl, _workshopSort == sortKey, () => { _workshopSort = sortKey; _workshopPage = 1; _ = QueryWorkshopAsync(); });
            }
            foreach (var ver in new[] { "1.4.4", "1.4.3", "1.3" })
            {
                var v = ver;
                AddChip($"tML {v}", _workshopVersion == v, () => { _workshopVersion = v; _workshopPage = 1; _ = QueryWorkshopAsync(); });
            }
            foreach (var cat in new[] { "", "New Content", "Utilities", "Quality of Life", "Gameplay Tweaks", "Audio Tweaks", "Visual Tweaks", "Library" })
            {
                var c = cat;
                AddChip(string.IsNullOrEmpty(c) ? "All Categories" : c, _workshopCategory == c, () => { _workshopCategory = c; _workshopPage = 1; _ = QueryWorkshopAsync(); });
            }
            AddChip("Reset", false, () =>
            {
                _workshopSort = "popular";
                _workshopVersion = "1.4.4";
                _workshopCategory = "";
                _workshopQuery = "";
                _workshopPage = 1;
                _ = QueryWorkshopAsync();
            });
            hdrStack.Children.Add(filtersWrap);
        }

        // Status + Pagination row
        var statusRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        statusRow.Children.Add(new TextBlock { Text = _workshopStatus, FontSize = 12, Foreground = _p.Muted, VerticalAlignment = VerticalAlignment.Center });
        var pager = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children =
            {
                FilterChip("Prev", false, () => { if (_workshopPage > 1) { _workshopPage--; _ = QueryWorkshopAsync(); } }),
                BadgePill($"Page {_workshopPage}"),
                FilterChip("Next", false, () => { _workshopPage++; _ = QueryWorkshopAsync(); })
            }
        };
        Grid.SetColumn(pager, 1);
        statusRow.Children.Add(pager);
        hdrStack.Children.Add(statusRow);

        var topBarCard = Card(hdrStack, pad: 12);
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
        var bannerGrid = new Grid { Height = 132, Background = _p.SurfaceAlt };

        var bannerImg = new Image { Stretch = Stretch.UniformToFill, Opacity = 0.55 };
        if (!string.IsNullOrWhiteSpace(item.BannerUrl))
            LoadRemoteBitmapInto(item.BannerUrl, bannerImg);
        bannerGrid.Children.Add(bannerImg);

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

        var topOverlay = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), Margin = new Thickness(10, 8), VerticalAlignment = VerticalAlignment.Top };
        topOverlay.Children.Add(DarkIconPill(LauncherIcons.Star, FormatCount(item.VotesUp), LauncherTheme.Brush("#FFD166")));
        var rightBadges = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children =
            {
                DarkIconPill(LauncherIcons.Comment, item.CommentCount.ToString(), Brushes.White),
                DarkIconPill(LauncherIcons.Image, $"{Math.Max(1, item.PreviewCount)} pics", Brushes.White)
            }
        };
        Grid.SetColumn(rightBadges, 2);
        topOverlay.Children.Add(rightBadges);
        bannerGrid.Children.Add(topOverlay);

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
                new TextBlock { Text = item.Title, FontSize = 15, FontWeight = FontWeight.Bold, Foreground = Brushes.White, MaxWidth = 280, TextTrimming = TextTrimming.CharacterEllipsis },
                new TextBlock { Text = string.IsNullOrWhiteSpace(item.TagsText) ? item.Author : item.TagsText, FontSize = 11, Foreground = LauncherTheme.Brush("#D7E2FF"), MaxWidth = 280, TextTrimming = TextTrimming.CharacterEllipsis }
            }
        });
        bannerGrid.Children.Add(bottomOverlay);

        var footer = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(12, 10) };
        var subText = string.IsNullOrWhiteSpace(item.ModSide)
            ? $"{FormatCount(item.Subscriptions)} subs"
            : $"{FormatCount(item.Subscriptions)} subs · {item.ModSide}";
        footer.Children.Add(new TextBlock { Text = subText, FontSize = 12, Foreground = _p.Muted, VerticalAlignment = VerticalAlignment.Center });

        var dlBtn = PillButton("Download", null, true, () => _ = DownloadWorkshopItemAsync(item.Id, item.Title));
        Grid.SetColumn(dlBtn, 1);
        footer.Children.Add(dlBtn);

        return new Border
        {
            Background = _p.Surface,
            BorderBrush = _p.GlassEdgeGradient,
            BorderThickness = new Thickness(_p.BorderWidth),
            CornerRadius = new CornerRadius(ActiveCardRadius),
            BoxShadow = _p.CardShadow,
            Child = new Border
            {
                CornerRadius = new CornerRadius(ActiveCardRadius),
                ClipToBounds = true,
                Child = new StackPanel { Children = { bannerGrid, footer } }
            }
        };
    }

    private static Border DarkIconPill(string iconKey, string text, IBrush iconBrush) => new()
    {
        Background = LauncherTheme.Brush("#B80B1020"),
        BorderBrush = LauncherTheme.Brush("#33FFFFFF"),
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(10),
        Padding = new Thickness(8, 3),
        Child = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 5,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                LauncherIcons.StrokeIcon(iconKey, iconBrush, 12, 1.8),
                new TextBlock { Text = text, FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center }
            }
        }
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

            var req = new JsonObject
            {
                ["appId"] = 1281930u,
                ["sort"] = _workshopSort,
                ["page"] = _workshopPage,
                ["pageSize"] = 16u,
                ["search"] = _workshopQuery.Trim(),
                ["version"] = _workshopVersion
            };
            if (!string.IsNullOrWhiteSpace(_workshopCategory))
                req["category"] = _workshopCategory;

            var resp = await client.CallAsync("workshop.query", req);
            if (resp["ok"]?.GetValue<bool>() != true)
            {
                _workshopStatus = resp["error"]?.GetValue<string>() ?? "Workshop query failed.";
                return;
            }

            _workshopTotal = resp["data"]?["total"]?.GetValue<uint>() ?? 0;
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
            _workshopStatus = $"Showing {_workshopItems.Count} of {_workshopTotal:N0} mods · tML {_workshopVersion}";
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

        if (magic[0] == (byte)'T' && magic[1] == (byte)'M' && magic[2] == (byte)'O' && magic[3] == (byte)'D')
        {
            var safe = string.Concat(fallbackTitle.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).Trim();
            if (string.IsNullOrWhiteSpace(safe)) safe = "WorkshopMod";
            var dest = Path.Combine(modsDir, safe + ".tmod");
            File.Copy(payloadPath, dest, overwrite: true);
            return Path.GetFileName(dest);
        }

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
    // MANAGE PAGE (ui_library.rs build_mods + build_packs + ModpackShare.kt)
    // ==================================================================
    private Control BuildManagePage()
    {
        if (_manageTab == "characters") return BuildManageSavesTab(isWorlds: false);
        if (_manageTab == "worlds") return BuildManageSavesTab(isWorlds: true);
        if (_manageTab == "packs") return BuildManageModPacksTab();

        var dock = new DockPanel { LastChildFill = true };
        var rows = new StackPanel { Spacing = _cfg.CompactModView ? 6 : 10 };

        void PopulateManageRows()
        {
            rows.Children.Clear();
            var filtered = _mods.Where(m =>
                (_manageFilter == "all" || (_manageFilter == "enabled" && m.Enabled) || (_manageFilter == "disabled" && !m.Enabled)) &&
                (string.IsNullOrWhiteSpace(_manageSearch) ||
                 m.DisplayName.Contains(_manageSearch.Trim(), StringComparison.OrdinalIgnoreCase) ||
                 m.Name.Contains(_manageSearch.Trim(), StringComparison.OrdinalIgnoreCase) ||
                 m.Author.Contains(_manageSearch.Trim(), StringComparison.OrdinalIgnoreCase))
            );

            var sorted = _manageSortMode switch
            {
                "size" => filtered.OrderByDescending(m => m.SizeBytes).ThenBy(m => m.DisplayName, StringComparer.OrdinalIgnoreCase),
                "enabled" => filtered.OrderByDescending(m => m.Enabled).ThenBy(m => m.DisplayName, StringComparer.OrdinalIgnoreCase),
                _ => _manageSortDesc
                    ? filtered.OrderByDescending(m => m.DisplayName, StringComparer.OrdinalIgnoreCase)
                    : filtered.OrderBy(m => m.DisplayName, StringComparer.OrdinalIgnoreCase)
            };
            var list = sorted.ToList();

            if (list.Count == 0)
            {
                rows.Children.Add(Card(new StackPanel
                {
                    Spacing = 10,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Children =
                    {
                        new TextBlock { Text = _mods.Count == 0 ? "No .tmod files installed in this instance yet." : "No installed mods match your filter.", Foreground = _p.Muted },
                        PillButton("Browse Steam Workshop", LauncherIcons.Download, true, () => Navigate("mods", "mods"))
                    }
                }, pad: 24));
                return;
            }

            if (_cfg.CompactModView)
            {
                foreach (var mod in list)
                    rows.Children.Add(BuildInstalledModCard(mod, compact: true));
            }
            else
            {
                for (int i = 0; i < list.Count; i += 2)
                {
                    var rowGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
                    var left = BuildInstalledModCard(list[i], compact: false);
                    left.Margin = new Thickness(0, 0, 6, 0);
                    Grid.SetColumn(left, 0);
                    rowGrid.Children.Add(left);

                    if (i + 1 < list.Count)
                    {
                        var right = BuildInstalledModCard(list[i + 1], compact: false);
                        right.Margin = new Thickness(6, 0, 0, 0);
                        Grid.SetColumn(right, 1);
                        rowGrid.Children.Add(right);
                    }
                    rows.Children.Add(rowGrid);
                }
            }
        }

        // Toolbar matching ui_library.rs build_mods
        var filterSearch = StyledTextBox(_manageSearch, "Search installed mods...", width: 210);
        filterSearch.TextChanged += (_, _) => { _manageSearch = filterSearch.Text ?? ""; PopulateManageRows(); };

        var row1 = new WrapPanel { Orientation = Orientation.Horizontal };
        void AddFilterChip(Control c) { c.Margin = new Thickness(0, 0, 8, 8); row1.Children.Add(c); }

        AddFilterChip(filterSearch);
        AddFilterChip(FilterChip($"All ({_mods.Count})", _manageFilter == "all", () => { _manageFilter = "all"; RebuildShell(); }));
        AddFilterChip(FilterChip($"Enabled ({_mods.Count(m => m.Enabled)})", _manageFilter == "enabled", () => { _manageFilter = "enabled"; RebuildShell(); }));
        AddFilterChip(FilterChip("Disabled", _manageFilter == "disabled", () => { _manageFilter = "disabled"; RebuildShell(); }));

        var sortLabel = _manageSortMode switch { "size" => "Sort: Size", "enabled" => "Sort: Enabled", _ => _manageSortDesc ? "Sort: Name ↓" : "Sort: Name ↑" };
        AddFilterChip(FilterChip(sortLabel, false, () =>
        {
            if (_manageSortMode == "name" && !_manageSortDesc) _manageSortDesc = true;
            else if (_manageSortMode == "name") { _manageSortMode = "size"; _manageSortDesc = false; }
            else if (_manageSortMode == "size") _manageSortMode = "enabled";
            else { _manageSortMode = "name"; _manageSortDesc = false; }
            RebuildShell();
        }));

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
        AddFilterChip(FilterChip(_cfg.CompactModView ? "Card View" : "Compact View", _cfg.CompactModView, () =>
        {
            _cfg.CompactModView = !_cfg.CompactModView;
            _cfg.Save();
            RebuildShell();
        }));
        AddFilterChip(PillButton("Refresh", null, false, () => { _modIconCache.Clear(); ReloadProfileData(); RebuildShell(); }));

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

    private Bitmap? GetModIconBitmap(ModEntry mod)
    {
        if (_modIconCache.TryGetValue(mod.FilePath, out var cached)) return cached;
        if (mod.IconPngBytes is { Length: > 16 })
        {
            try
            {
                using var ms = new MemoryStream(mod.IconPngBytes);
                var bmp = new Bitmap(ms);
                _modIconCache[mod.FilePath] = bmp;
                return bmp;
            }
            catch { }
        }
        return _bmpTml;
    }

    private Border BuildInstalledModCard(ModEntry mod, bool compact)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto") };

        int iconSize = compact ? 32 : 48;
        var bmp = GetModIconBitmap(mod);
        var iconBox = new Border
        {
            Width = iconSize,
            Height = iconSize,
            CornerRadius = new CornerRadius(8),
            ClipToBounds = true,
            Background = _p.SurfaceAlt,
            BorderBrush = _p.Edge,
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 0, 12, 0),
            Child = bmp != null
                ? new Image { Source = bmp, Width = iconSize, Height = iconSize, Stretch = Stretch.UniformToFill }
                : LauncherIcons.StrokeIcon(LauncherIcons.Mod, _p.Muted, 20)
        };
        Grid.SetColumn(iconBox, 0);
        grid.Children.Add(iconBox);

        var sizeText = mod.SizeBytes >= 1024 * 1024
            ? $"{mod.SizeBytes / (1024.0 * 1024.0):F1} MB"
            : $"{mod.SizeBytes / 1024.0:F1} KB";
        var authorVer = string.Join(" · ", new[]
        {
            string.IsNullOrWhiteSpace(mod.Author) ? null : mod.Author,
            string.IsNullOrWhiteSpace(mod.Version) ? null : $"v{mod.Version}",
            mod.Side
        }.Where(s => !string.IsNullOrWhiteSpace(s)));

        var meta = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Spacing = compact ? 1 : 3,
            Children =
            {
                new TextBlock { Text = mod.DisplayName, FontSize = compact ? 13 : 14, FontWeight = FontWeight.Bold, Foreground = _p.Ink, TextTrimming = TextTrimming.CharacterEllipsis },
                new TextBlock
                {
                    Text = compact ? $"{authorVer} · {sizeText}" : (string.IsNullOrEmpty(authorVer) ? sizeText : $"{authorVer}\n{sizeText}"),
                    FontSize = 11,
                    Foreground = _p.Muted,
                    TextTrimming = TextTrimming.CharacterEllipsis
                }
            }
        };
        Grid.SetColumn(meta, 1);
        grid.Children.Add(meta);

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

        return Card(grid, pad: compact ? 8 : 12);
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
                Text = isWorlds ? "No .wld world files found in this instance." : "No .plr character files found in this instance.",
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

    // Port of ui_library.rs build_packs + ModpackShare.kt (Save pack, Apply pack, TMLP1: share code export & import!)
    private Control BuildManageModPacksTab()
    {
        var packs = ModPackManager.LoadAll(_cfg.DataRoot);
        var enabledIds = _mods.Where(m => m.Enabled).Select(m => m.Name).ToList();

        var packNameBox = StyledTextBox(_modPackNameDraft, "Mod pack name (e.g. Calamity + Infernum)", width: 260);
        packNameBox.TextChanged += (_, _) => _modPackNameDraft = packNameBox.Text ?? "";

        var codeBox = StyledTextBox(_modPackCodeDraft, "Paste TMLP1:... share code or JSON mod list", width: 380);
        codeBox.TextChanged += (_, _) => _modPackCodeDraft = codeBox.Text ?? "";

        var headerStack = new StackPanel
        {
            Spacing = 10,
            Children =
            {
                new TextBlock { Text = "Mod Packs & TMLP1: Share Codes", FontSize = 17, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                new TextBlock { Text = $"Currently enabled: {enabledIds.Count} mod(s). Share codes are 100% compatible with mobile tML-Pocket-Launcher.", FontSize = 12, Foreground = _p.Muted },
                new WrapPanel
                {
                    Orientation = Orientation.Horizontal,
                    Children =
                    {
                        MarginWrap(packNameBox),
                        MarginWrap(PillButton("Save Current Mods as Pack", LauncherIcons.Plus, true, () =>
                        {
                            try
                            {
                                var name = string.IsNullOrWhiteSpace(_modPackNameDraft) ? $"{_activeProfile}-Pack" : _modPackNameDraft;
                                ModPackManager.SavePack(_cfg.DataRoot, name, enabledIds);
                                _modPackNameDraft = "";
                                _statusMessage = $"Saved mod pack '{name}' ({enabledIds.Count} mods).";
                            }
                            catch (Exception ex) { _statusMessage = ex.Message; }
                            RebuildShell();
                        })),
                        MarginWrap(PillButton("Share Current (TMLP1:)", LauncherIcons.File, false, async () =>
                        {
                            try
                            {
                                var code = ModPackManager.EncodeShareCode(_activeProfile, enabledIds);
                                _modPackShareOutput = code;
                                var cb = TopLevel.GetTopLevel(this)?.Clipboard;
                                if (cb != null) await cb.SetTextAsync(code);
                                _statusMessage = "Copied TMLP1: share code to clipboard!";
                            }
                            catch (Exception ex) { _statusMessage = ex.Message; }
                            RebuildShell();
                        })),
                        MarginWrap(PillButton("Manage Instances", LauncherIcons.Game, false, () => Navigate("instances")))
                    }
                },
                new WrapPanel
                {
                    Orientation = Orientation.Horizontal,
                    Children =
                    {
                        MarginWrap(codeBox),
                        MarginWrap(PillButton("Import TMLP1: / JSON", LauncherIcons.Download, false, () =>
                        {
                            try
                            {
                                var (name, mods) = ModPackManager.DecodeShareCode(_modPackCodeDraft);
                                ModPackManager.SavePack(_cfg.DataRoot, name, mods);
                                _modPackCodeDraft = "";
                                _statusMessage = $"Imported mod pack '{name}' ({mods.Count} mods).";
                            }
                            catch (Exception ex) { _statusMessage = ex.Message; }
                            RebuildShell();
                        }))
                    }
                }
            }
        };

        if (!string.IsNullOrWhiteSpace(_modPackShareOutput))
        {
            var shareOutBox = StyledTextBox(_modPackShareOutput, "");
            shareOutBox.IsReadOnly = true;
            headerStack.Children.Add(shareOutBox);
        }
        headerStack.Children.Add(new TextBlock { Text = _statusMessage, FontSize = 12, Foreground = _p.Accent });

        var stack = new StackPanel { Spacing = 10, Children = { Card(headerStack, pad: 16) } };

        if (packs.Count == 0)
        {
            stack.Children.Add(Card(new TextBlock { Text = "No saved mod packs yet. Enable your mods and click 'Save Current Mods as Pack' or import a TMLP1: code from mobile.", Foreground = _p.Muted }, pad: 18));
        }
        else
        {
            foreach (var pack in packs)
            {
                var installedSet = _mods.Select(m => m.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
                int missing = pack.Mods.Count(m => !installedSet.Contains(m));
                var pCap = pack;

                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
                row.Children.Add(new StackPanel
                {
                    Spacing = 3,
                    Children =
                    {
                        new TextBlock { Text = pack.Name, FontSize = 15, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                        new TextBlock
                        {
                            Text = missing > 0
                                ? $"{pack.Mods.Count} mods ({missing} not yet installed) · Updated {pack.UpdatedUtc.ToLocalTime():g}"
                                : $"{pack.Mods.Count} mods (all installed) · Updated {pack.UpdatedUtc.ToLocalTime():g}",
                            FontSize = 12,
                            Foreground = _p.Muted
                        }
                    }
                });

                var btns = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Children =
                    {
                        PillButton("Apply", LauncherIcons.Check, true, () =>
                        {
                            ModManager.ApplyEnabledList(_cfg.DataRoot, pCap.Mods);
                            ReloadProfileData();
                            _statusMessage = $"Applied mod pack '{pCap.Name}' ({pCap.Mods.Count} mods).";
                            RebuildShell();
                        }),
                        PillButton("Copy Code", LauncherIcons.File, false, async () =>
                        {
                            try
                            {
                                var code = ModPackManager.EncodeShareCode(pCap.Name, pCap.Mods);
                                _modPackShareOutput = code;
                                var cb = TopLevel.GetTopLevel(this)?.Clipboard;
                                if (cb != null) await cb.SetTextAsync(code);
                                _statusMessage = $"Copied TMLP1: code for '{pCap.Name}'.";
                            }
                            catch (Exception ex) { _statusMessage = ex.Message; }
                            RebuildShell();
                        }),
                        PillButton("Delete", null, false, () =>
                        {
                            ModPackManager.DeletePack(pCap);
                            _statusMessage = $"Deleted pack '{pCap.Name}'.";
                            RebuildShell();
                        })
                    }
                };
                Grid.SetColumn(btns, 1);
                row.Children.Add(btns);
                stack.Children.Add(Card(row, pad: 14));
            }
        }

        return new ScrollViewer { Content = stack };
    }
}
