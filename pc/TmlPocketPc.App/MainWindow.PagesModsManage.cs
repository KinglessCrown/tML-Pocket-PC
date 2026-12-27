using System.IO.Compression;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace TmlPocketPc.App;

public sealed partial class MainWindow
{
    private static readonly Regex StripBbCodeRegex = new(@"\[/?[a-zA-Z0-9_=/:.#\- ]+\]", RegexOptions.Compiled);

    // ==================================================================
    // MODS PAGE: Workshop Mods + Mod Detail Sheet + Workshop Resources + Develop
    // ==================================================================
    private Control BuildModsPage()
    {
        if (_modsTab == "resources")
            return BuildWorkshopResourcesTab();

        if (_modsTab == "develop")
        {
            return Card(new StackPanel
            {
                Spacing = 10,
                Children =
                {
                    new TextBlock { Text = "Develop Mods", FontSize = 18, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                    new TextBlock { Text = "Mod source projects for this instance live in ModSources. Compile in-game or via dotnet tModLoader.dll.", FontSize = 13, Foreground = _p.Muted },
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

        if (_detailItem != null)
            return BuildWorkshopDetailPanel(_detailItem);

        var dock = new DockPanel { LastChildFill = true };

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
                var leftCard = BuildWorkshopCard(_workshopItems[i], isResource: false);
                leftCard.Margin = new Thickness(0, 0, 6, 0);
                Grid.SetColumn(leftCard, 0);
                rowGrid.Children.Add(leftCard);

                if (i + 1 < _workshopItems.Count)
                {
                    var rightCard = BuildWorkshopCard(_workshopItems[i + 1], isResource: false);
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

    // Port of ModDetailSheet.kt: Full description, Dependencies, Changelog, Comments, Vote Up/Down
    private Control BuildWorkshopDetailPanel(WorkshopCardData item)
    {
        var topRow = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), Margin = new Thickness(0, 0, 0, 12) };
        var backBtn = PillButton("Back to Workshop", null, false, () => { _detailItem = null; RebuildShell(); });
        Grid.SetColumn(backBtn, 0);
        topRow.Children.Add(backBtn);

        var detailTabs = BuildSegmentedBar(
            [("overview", "Overview"), ("changelog", $"Changelog ({_detailChanges.Count})"), ("comments", $"Comments ({_detailComments.Count})")],
            _detailTab, t => { _detailTab = t; RebuildShell(); });
        detailTabs.HorizontalAlignment = HorizontalAlignment.Center;
        Grid.SetColumn(detailTabs, 1);
        topRow.Children.Add(detailTabs);

        var dlStack = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        dlStack.Children.Add(PillButton("Upvote", LauncherIcons.Star, false, () => _ = VoteWorkshopAsync(item.Id, true)));
        dlStack.Children.Add(PillButton(
            _detailDepIds.Count > 0 ? $"Download + {_detailDepIds.Count} Deps" : "Download",
            LauncherIcons.Download,
            true,
            () => _ = DownloadWorkshopWithDepsAsync(item)));
        Grid.SetColumn(dlStack, 2);
        topRow.Children.Add(dlStack);

        var headerInfo = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 14,
            Children =
            {
                BuildThumbBorder(item.PreviewUrl, 64),
                new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    Spacing = 4,
                    Children =
                    {
                        new TextBlock { Text = item.Title, FontSize = 20, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                        new TextBlock
                        {
                            Text = $"ID {item.Id} · Author: {(string.IsNullOrWhiteSpace(item.Author) ? "Unknown" : item.Author)} · {FormatCount(item.Subscriptions)} subs · {FormatCount(item.VotesUp)} likes" +
                                   (_detailFileSize > 0 ? $" · {_detailFileSize / 1048576.0:F2} MB" : ""),
                            FontSize = 12,
                            Foreground = _p.Muted
                        },
                        new TextBlock { Text = _workshopStatus, FontSize = 12, Foreground = _p.Accent }
                    }
                }
            }
        };

        var bodyStack = new StackPanel { Spacing = 12, Children = { Card(headerInfo, pad: 16) } };

        if (_detailLoading)
        {
            bodyStack.Children.Add(Card(new TextBlock { Text = "Loading Steam Workshop details, changelog, and comments...", Foreground = _p.Muted }, pad: 18));
        }
        else if (_detailTab == "changelog")
        {
            var chStack = new StackPanel { Spacing = 10 };
            chStack.Children.Add(new TextBlock { Text = "Workshop Change History", FontSize = 16, FontWeight = FontWeight.Bold, Foreground = _p.Ink });
            if (_detailChanges.Count == 0)
                chStack.Children.Add(new TextBlock { Text = "No changelog entries published on Steam Workshop.", Foreground = _p.Muted });
            else
                foreach (var (ts, desc) in _detailChanges)
                {
                    var dt = DateTimeOffset.FromUnixTimeSeconds(ts).ToLocalTime();
                    chStack.Children.Add(Card(new StackPanel
                    {
                        Spacing = 4,
                        Children =
                        {
                            new TextBlock { Text = dt.ToString("yyyy-MM-dd HH:mm"), FontSize = 12, FontWeight = FontWeight.Bold, Foreground = _p.Accent },
                            new TextBlock { Text = string.IsNullOrWhiteSpace(desc) ? "(No notes)" : CleanWorkshopText(desc), FontSize = 13, Foreground = _p.Ink, TextWrapping = TextWrapping.Wrap }
                        }
                    }, pad: 12, bg: _p.SurfaceAlt));
                }
            bodyStack.Children.Add(Card(chStack, pad: 16));
        }
        else if (_detailTab == "comments")
        {
            var cmStack = new StackPanel { Spacing = 10 };
            cmStack.Children.Add(new TextBlock { Text = "Steam Community Comments", FontSize = 16, FontWeight = FontWeight.Bold, Foreground = _p.Ink });
            if (_detailComments.Count == 0)
                cmStack.Children.Add(new TextBlock { Text = "No public comments found.", Foreground = _p.Muted });
            else
                foreach (var (author, time, text, isCreator) in _detailComments)
                {
                    cmStack.Children.Add(Card(new StackPanel
                    {
                        Spacing = 4,
                        Children =
                        {
                            new StackPanel
                            {
                                Orientation = Orientation.Horizontal,
                                Spacing = 8,
                                Children =
                                {
                                    new TextBlock { Text = author, FontSize = 13, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                                    isCreator ? BadgePill("Author", accent: true) : new Border { Width = 0 },
                                    new TextBlock { Text = time, FontSize = 11, Foreground = _p.Muted, VerticalAlignment = VerticalAlignment.Center }
                                }
                            },
                            new TextBlock { Text = text, FontSize = 13, Foreground = _p.Ink, TextWrapping = TextWrapping.Wrap }
                        }
                    }, pad: 12, bg: _p.SurfaceAlt));
                }
            bodyStack.Children.Add(Card(cmStack, pad: 16));
        }
        else
        {
            if (_detailDepIds.Count > 0)
            {
                bodyStack.Children.Add(Card(new StackPanel
                {
                    Spacing = 6,
                    Children =
                    {
                        new TextBlock { Text = $"Required Workshop Dependencies ({_detailDepIds.Count})", FontSize = 14, FontWeight = FontWeight.Bold, Foreground = _p.Accent },
                        new TextBlock { Text = "IDs: " + string.Join(", ", _detailDepIds), FontSize = 12, Foreground = _p.Muted, TextWrapping = TextWrapping.Wrap }
                    }
                }, pad: 14));
            }

            bodyStack.Children.Add(Card(new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    new TextBlock { Text = "Description", FontSize = 16, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                    new TextBlock
                    {
                        Text = string.IsNullOrWhiteSpace(_detailFullDesc) ? "No description provided." : CleanWorkshopText(_detailFullDesc),
                        FontSize = 13,
                        Foreground = _p.Ink,
                        TextWrapping = TextWrapping.Wrap
                    }
                }
            }, pad: 16));
        }

        var dock = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(topRow, Dock.Top);
        dock.Children.Add(topRow);
        dock.Children.Add(new ScrollViewer { Content = bodyStack });
        return dock;
    }

    private Border BuildThumbBorder(string url, int size)
    {
        var img = new Image { Width = size, Height = size, Stretch = Stretch.UniformToFill };
        if (!string.IsNullOrWhiteSpace(url)) LoadRemoteBitmapInto(url, img);
        else if (_bmpTml != null) img.Source = _bmpTml;
        return new Border
        {
            Width = size,
            Height = size,
            CornerRadius = new CornerRadius(10),
            ClipToBounds = true,
            BorderBrush = _p.Edge,
            BorderThickness = new Thickness(1),
            Child = img
        };
    }

    private static string CleanWorkshopText(string raw) =>
        StripBbCodeRegex.Replace(raw.Replace("\r\n", "\n"), "").Trim();

    private async Task OpenWorkshopDetailAsync(WorkshopCardData item)
    {
        _detailItem = item;
        _detailTab = "overview";
        _detailLoading = true;
        _detailFullDesc = "";
        _detailDepIds = new();
        _detailChanges = new();
        _detailComments = new();
        RebuildShell();

        try
        {
            var client = await EnsureStoresAsync();
            if (client == null)
            {
                _detailFullDesc = "Start with MobileLauncher.Stores bundled to inspect full Steam Workshop metadata.";
                return;
            }

            var detResp = await client.CallAsync("workshop.details", new JsonObject { ["appId"] = 1281930u, ["id"] = item.Id });
            if (detResp["ok"]?.GetValue<bool>() == true && detResp["data"] is JsonObject d)
            {
                _detailFullDesc = d["fullDescription"]?.GetValue<string>() ?? d["description"]?.GetValue<string>() ?? "";
                _detailCreatorId = d["creator"]?.GetValue<string>() ?? "";
                _detailFileSize = d["fileSize"]?.GetValue<long>() ?? 0;
                _detailDepIds = d["dependencyIds"]?.AsArray()?.Select(x => x?.GetValue<string>() ?? "").Where(s => !string.IsNullOrWhiteSpace(s)).ToList() ?? new();
            }

            // Load changelog
            try
            {
                var chResp = await client.CallAsync("workshop.changeHistory", new JsonObject { ["id"] = item.Id, ["count"] = 12u });
                if (chResp["ok"]?.GetValue<bool>() == true && chResp["data"]?["changes"] is JsonArray arr)
                {
                    _detailChanges = arr.OfType<JsonObject>()
                        .Select(c => (c["timestamp"]?.GetValue<long>() ?? 0L, c["description"]?.GetValue<string>() ?? ""))
                        .ToList();
                }
            }
            catch { }

            // Load comments
            if (!string.IsNullOrWhiteSpace(_detailCreatorId) && _detailCreatorId != "0")
            {
                try
                {
                    var cmResp = await client.CallAsync("workshop.comments.get", new JsonObject
                    {
                        ["creator"] = _detailCreatorId,
                        ["id"] = item.Id,
                        ["start"] = 0u,
                        ["count"] = 15u
                    });
                    if (cmResp["ok"]?.GetValue<bool>() == true && cmResp["data"]?["comments"] is JsonArray arr)
                    {
                        _detailComments = arr.OfType<JsonObject>()
                            .Select(c => (
                                c["author"]?.GetValue<string>() ?? "Steam User",
                                c["timestamp"]?.GetValue<string>() ?? "",
                                c["text"]?.GetValue<string>() ?? "",
                                c["isCreator"]?.GetValue<bool>() == true))
                            .ToList();
                    }
                }
                catch { }
            }
        }
        catch (Exception ex)
        {
            _detailFullDesc = $"Could not load details: {ex.Message}";
        }
        finally
        {
            _detailLoading = false;
            Dispatcher.UIThread.Post(RebuildShell);
        }
    }

    private async Task VoteWorkshopAsync(string id, bool voteUp)
    {
        try
        {
            var client = await EnsureStoresAsync();
            if (client == null) return;
            var resp = await client.CallAsync("workshop.vote", new JsonObject { ["id"] = id, ["voteUp"] = voteUp });
            _workshopStatus = resp["ok"]?.GetValue<bool>() == true
                ? "Vote submitted to Steam Workshop!"
                : (resp["error"]?.GetValue<string>() ?? "Sign in to Steam in Games to vote.");
        }
        catch (Exception ex) { _workshopStatus = ex.Message; }
        Dispatcher.UIThread.Post(RebuildShell);
    }

    private async Task DownloadWorkshopWithDepsAsync(WorkshopCardData item)
    {
        foreach (var depId in _detailDepIds)
            await DownloadWorkshopItemAsync(depId, $"Dependency #{depId}");
        await DownloadWorkshopItemAsync(item.Id, item.Title);
    }

    // ------------------------------------------------------------------
    // WORKSHOP RESOURCES BROWSER (Terraria AppID 105600: Resource Packs & Worlds)
    // ------------------------------------------------------------------
    private Control BuildWorkshopResourcesTab()
    {
        var dock = new DockPanel { LastChildFill = true };

        var searchGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto,Auto") };
        var box = StyledTextBox(_wsResQuery, "Search Terraria Resource Packs or Adventure Worlds...");
        box.TextChanged += (_, _) => _wsResQuery = box.Text ?? "";
        box.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) _ = QueryWorkshopResourcesAsync(); };
        Grid.SetColumn(box, 0);
        searchGrid.Children.Add(box);

        var packsBtn = FilterChip("Resource Packs", _wsResCategory == "@terraria-packs", () => { _wsResCategory = "@terraria-packs"; _ = QueryWorkshopResourcesAsync(); });
        packsBtn.Margin = new Thickness(8, 0, 4, 0);
        Grid.SetColumn(packsBtn, 1);
        searchGrid.Children.Add(packsBtn);

        var worldsBtn = FilterChip("Worlds", _wsResCategory == "@terraria-worlds", () => { _wsResCategory = "@terraria-worlds"; _ = QueryWorkshopResourcesAsync(); });
        worldsBtn.Margin = new Thickness(4, 0, 8, 0);
        Grid.SetColumn(worldsBtn, 2);
        searchGrid.Children.Add(worldsBtn);

        var goBtn = PillButton(_wsResLoading ? "Loading..." : "Search", LauncherIcons.Search, true, () => _ = QueryWorkshopResourcesAsync());
        Grid.SetColumn(goBtn, 3);
        searchGrid.Children.Add(goBtn);

        var hdr = Card(new StackPanel
        {
            Spacing = 6,
            Children =
            {
                searchGrid,
                new TextBlock { Text = _wsResStatus, FontSize = 12, Foreground = _p.Muted }
            }
        }, pad: 12);
        hdr.Margin = new Thickness(0, 0, 0, 12);
        DockPanel.SetDock(hdr, Dock.Top);
        dock.Children.Add(hdr);

        var rows = new StackPanel { Spacing = 12 };
        if (_wsResItems.Count == 0)
        {
            rows.Children.Add(Card(new StackPanel
            {
                Spacing = 10,
                HorizontalAlignment = HorizontalAlignment.Center,
                Children =
                {
                    new TextBlock { Text = _wsResLoading ? "Loading Terraria Workshop..." : "No Workshop resources loaded yet.", Foreground = _p.Muted },
                    PillButton("Browse Terraria Workshop", LauncherIcons.Download, true, () => _ = QueryWorkshopResourcesAsync())
                }
            }, pad: 24));
        }
        else
        {
            for (int i = 0; i < _wsResItems.Count; i += 2)
            {
                var rowGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
                var left = BuildWorkshopCard(_wsResItems[i], isResource: true);
                left.Margin = new Thickness(0, 0, 6, 0);
                Grid.SetColumn(left, 0);
                rowGrid.Children.Add(left);
                if (i + 1 < _wsResItems.Count)
                {
                    var right = BuildWorkshopCard(_wsResItems[i + 1], isResource: true);
                    right.Margin = new Thickness(6, 0, 0, 0);
                    Grid.SetColumn(right, 1);
                    rowGrid.Children.Add(right);
                }
                rows.Children.Add(rowGrid);
            }
        }

        dock.Children.Add(new ScrollViewer { Content = rows });
        return dock;
    }

    private async Task QueryWorkshopResourcesAsync()
    {
        if (_wsResLoading) return;
        _wsResLoading = true;
        _wsResStatus = "Fetching Terraria Workshop (AppID 105600)...";
        Dispatcher.UIThread.Post(RebuildShell);

        try
        {
            var client = await EnsureStoresAsync();
            if (client == null) { _wsResStatus = "MobileLauncher.Stores daemon not found."; return; }

            var resp = await client.CallAsync("workshop.query", new JsonObject
            {
                ["appId"] = 105600u,
                ["sort"] = "popular",
                ["page"] = 1u,
                ["pageSize"] = 16u,
                ["search"] = _wsResQuery.Trim(),
                ["category"] = _wsResCategory
            });

            if (resp["ok"]?.GetValue<bool>() != true)
            {
                _wsResStatus = resp["error"]?.GetValue<string>() ?? "Terraria Workshop query failed.";
                return;
            }

            var list = new List<WorkshopCardData>();
            foreach (var node in resp["data"]?["items"]?.AsArray() ?? new JsonArray())
            {
                if (node is not JsonObject obj) continue;
                var tags = obj["features"]?.AsArray()?.Select(x => x?.GetValue<string>()).Where(x => !string.IsNullOrWhiteSpace(x)).Take(3) ?? Array.Empty<string>();
                list.Add(new WorkshopCardData
                {
                    Id = obj["id"]?.GetValue<string>() ?? "",
                    Title = obj["title"]?.GetValue<string>() ?? "Resource",
                    Author = obj["author"]?.GetValue<string>() ?? "",
                    TagsText = string.Join(" · ", tags),
                    Subscriptions = obj["subscriptions"]?.GetValue<long>() ?? 0,
                    VotesUp = obj["votesUp"]?.GetValue<long>() ?? 0,
                    CommentCount = obj["commentCount"]?.GetValue<long>() ?? 0,
                    PreviewCount = obj["previewCount"]?.GetValue<int>() ?? 1,
                    PreviewUrl = obj["previewUrl"]?.GetValue<string>() ?? "",
                    BannerUrl = obj["bannerUrl"]?.GetValue<string>() ?? ""
                });
            }
            _wsResItems = list;
            _wsResStatus = $"Showing {_wsResItems.Count} Terraria Workshop items ({(_wsResCategory == "@terraria-worlds" ? "Worlds" : "Resource Packs")}).";
        }
        catch (Exception ex) { _wsResStatus = $"Workshop error: {ex.Message}"; }
        finally
        {
            _wsResLoading = false;
            Dispatcher.UIThread.Post(RebuildShell);
        }
    }

    private async Task DownloadWorkshopResourceAsync(WorkshopCardData item)
    {
        var task = _downloads.StartTask(item.Title, _wsResCategory == "@terraria-worlds" ? "World" : "Resource Pack");
        _wsResStatus = $"Downloading {item.Title}...";
        Dispatcher.UIThread.Post(RebuildShell);

        try
        {
            var client = await EnsureStoresAsync() ?? throw new InvalidOperationException("MobileLauncher.Stores daemon not found.");
            var taskId = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var resp = await client.CallStreamingAsync(
                "workshop.download",
                new JsonObject { ["appId"] = 105600u, ["id"] = item.Id, ["taskId"] = taskId },
                transferId: $"wsres-{taskId}",
                onProgress: (msg, pct) =>
                {
                    _downloads.UpdateTask(task, msg, pct);
                    Dispatcher.UIThread.Post(() => _wsResStatus = pct >= 0 ? $"{item.Title}: {msg} ({pct}%)" : $"{item.Title}: {msg}");
                });

            if (resp["ok"]?.GetValue<bool>() != true)
                throw new IOException(resp["error"]?.GetValue<string>() ?? "Download failed.");

            var payloadPath = resp["data"]?["file"]?.GetValue<string>();
            if (string.IsNullOrWhiteSpace(payloadPath) || !File.Exists(payloadPath))
                throw new FileNotFoundException("Downloaded payload missing.");

            var safeTitle = string.Concat(item.Title.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).Trim();
            if (string.IsNullOrWhiteSpace(safeTitle)) safeTitle = $"Workshop_{item.Id}";

            if (_wsResCategory == "@terraria-worlds")
            {
                var worldsDir = SaveLibraryManager.GetWorldsDir(_cfg.DataRoot);
                Directory.CreateDirectory(worldsDir);
                int copied = 0;
                using var zip = ZipFile.OpenRead(payloadPath);
                foreach (var entry in zip.Entries.Where(e => e.Name.EndsWith(".wld", StringComparison.OrdinalIgnoreCase) || e.Name.EndsWith(".twld", StringComparison.OrdinalIgnoreCase)))
                {
                    entry.ExtractToFile(Path.Combine(worldsDir, Path.GetFileName(entry.Name)), overwrite: true);
                    copied++;
                }
                _downloads.CompleteTask(task, $"Installed {copied} world file(s)");
                _wsResStatus = $"Installed {copied} world file(s) from '{item.Title}'.";
            }
            else
            {
                var packsDir = SaveLibraryManager.GetResourcePacksDir(_cfg.DataRoot);
                Directory.CreateDirectory(packsDir);
                var dest = Path.Combine(packsDir, safeTitle + ".zip");
                File.Copy(payloadPath, dest, overwrite: true);
                _downloads.CompleteTask(task, $"Installed {Path.GetFileName(dest)}");
                _wsResStatus = $"Installed Resource Pack: {Path.GetFileName(dest)}";
            }
        }
        catch (Exception ex)
        {
            _downloads.FailTask(task, ex.Message);
            _wsResStatus = $"Resource download failed: {ex.Message}";
        }
        Dispatcher.UIThread.Post(RebuildShell);
    }

    private Border BuildWorkshopCard(WorkshopCardData item, bool isResource)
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
        bottomOverlay.Children.Add(BuildThumbBorder(item.PreviewUrl, 44));
        bottomOverlay.Children.Add(new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Spacing = 2,
            Children =
            {
                new TextBlock { Text = item.Title, FontSize = 15, FontWeight = FontWeight.Bold, Foreground = Brushes.White, MaxWidth = 260, TextTrimming = TextTrimming.CharacterEllipsis },
                new TextBlock { Text = string.IsNullOrWhiteSpace(item.TagsText) ? item.Author : item.TagsText, FontSize = 11, Foreground = LauncherTheme.Brush("#D7E2FF"), MaxWidth = 260, TextTrimming = TextTrimming.CharacterEllipsis }
            }
        });
        bannerGrid.Children.Add(bottomOverlay);

        var footer = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(12, 10) };
        var subText = string.IsNullOrWhiteSpace(item.ModSide)
            ? $"{FormatCount(item.Subscriptions)} subs"
            : $"{FormatCount(item.Subscriptions)} subs · {item.ModSide}";
        footer.Children.Add(new TextBlock { Text = subText, FontSize = 12, Foreground = _p.Muted, VerticalAlignment = VerticalAlignment.Center });

        var btns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        if (!isResource)
            btns.Children.Add(PillButton("Details", null, false, () => _ = OpenWorkshopDetailAsync(item)));
        btns.Children.Add(PillButton("Download", null, true, () =>
        {
            if (isResource) _ = DownloadWorkshopResourceAsync(item);
            else _ = DownloadWorkshopItemAsync(item.Id, item.Title);
        }));
        Grid.SetColumn(btns, 1);
        footer.Children.Add(btns);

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
            foreach (var node in resp["data"]?["items"]?.AsArray() ?? new JsonArray())
            {
                if (node is not JsonObject obj) continue;
                var tags = obj["features"]?.AsArray()?.Select(x => x?.GetValue<string>()).Where(x => !string.IsNullOrWhiteSpace(x)).Take(3) ?? Array.Empty<string>();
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

    private async Task DownloadWorkshopItemAsync(string workshopId, string title, string? expectedModName = null)
    {
        var task = _downloads.StartTask(title, "Workshop Mod");
        _workshopStatus = $"Downloading {title}...";
        Dispatcher.UIThread.Post(RebuildShell);

        try
        {
            var client = await EnsureStoresAsync();
            if (client != null)
            {
                var taskId = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                var reqParams = new JsonObject { ["appId"] = 1281930u, ["taskId"] = taskId };
                if (!string.IsNullOrWhiteSpace(workshopId)) reqParams["id"] = workshopId;
                if (!string.IsNullOrWhiteSpace(expectedModName)) reqParams["expectedMod"] = expectedModName;

                var resp = await client.CallStreamingAsync(
                    "workshop.download",
                    reqParams,
                    transferId: $"ws-{taskId}",
                    onProgress: (msg, pct) =>
                    {
                        _downloads.UpdateTask(task, msg, pct);
                        Dispatcher.UIThread.Post(() =>
                        {
                            _workshopStatus = pct >= 0 ? $"{title}: {msg} ({pct}%)" : $"{title}: {msg}";
                            AppendLog($"[Workshop] {_workshopStatus}");
                        });
                    });

                if (resp["ok"]?.GetValue<bool>() == true)
                {
                    var file = resp["data"]?["file"]?.GetValue<string>();
                    if (!string.IsNullOrWhiteSpace(file) && File.Exists(file))
                    {
                        var installedName = InstallDownloadedPayload(file, title);
                        _downloads.CompleteTask(task, $"Installed {installedName}");
                        _workshopStatus = $"Installed {installedName} into {_activeProfile}!";
                        ReloadProfileData();
                        Dispatcher.UIThread.Post(RebuildShell);
                        return;
                    }
                }
                if (string.IsNullOrWhiteSpace(workshopId))
                    throw new IOException(resp["error"]?.GetValue<string>() ?? "Could not find dependency on Workshop.");
                AppendLog("[Workshop] Stores RPC download fell back to SteamCMD: " + (resp["error"]?.GetValue<string>() ?? "unknown"));
            }

            var dest = await WorkshopDownloader.DownloadModAsync(workshopId, _cfg.DataRoot, msg =>
                Dispatcher.UIThread.Post(() => { _workshopStatus = msg; AppendLog(msg); }));
            _downloads.CompleteTask(task, $"Installed {Path.GetFileName(dest)}");
            _workshopStatus = $"Installed {Path.GetFileName(dest)}!";
            ReloadProfileData();
        }
        catch (Exception ex)
        {
            _downloads.FailTask(task, ex.Message);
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
            fs.ReadExactly(magic, 0, 4);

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
    // MANAGE PAGE: Mod Management (+ Updates + Missing Deps) | Resources | Characters | Worlds (+ Backups & Cloud) | Mod Packs
    // ==================================================================
    private Control BuildManagePage()
    {
        if (_manageTab == "resources") return BuildManageResourcesTab();
        if (_manageTab == "characters") return BuildManageSavesTab(isWorlds: false);
        if (_manageTab == "worlds") return BuildManageSavesTab(isWorlds: true);
        if (_manageTab == "packs") return BuildManageModPacksTab();

        var dock = new DockPanel { LastChildFill = true };
        var rows = new StackPanel { Spacing = _cfg.CompactModView ? 6 : 10 };

        // Detect missing dependencies across enabled mods
        var installedSet = _mods.Select(m => m.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missingDeps = _mods
            .Where(m => m.Enabled)
            .SelectMany(m => m.Dependencies)
            .Select(d => d.Split('@')[0].Trim())
            .Where(d => !string.IsNullOrWhiteSpace(d) && !installedSet.Contains(d))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        void PopulateManageRows()
        {
            rows.Children.Clear();
            var filtered = _mods.Where(m =>
                (_manageFilter == "all"
                 || (_manageFilter == "enabled" && m.Enabled)
                 || (_manageFilter == "disabled" && !m.Enabled)
                 || (_manageFilter == "updates" && _modUpdates.ContainsKey(m.Name))) &&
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

        var filterSearch = StyledTextBox(_manageSearch, "Search installed mods...", width: 200);
        filterSearch.TextChanged += (_, _) => { _manageSearch = filterSearch.Text ?? ""; PopulateManageRows(); };

        var row1 = new WrapPanel { Orientation = Orientation.Horizontal };
        void AddFilterChip(Control c) { c.Margin = new Thickness(0, 0, 8, 8); row1.Children.Add(c); }

        AddFilterChip(filterSearch);
        AddFilterChip(FilterChip($"All ({_mods.Count})", _manageFilter == "all", () => { _manageFilter = "all"; RebuildShell(); }));
        AddFilterChip(FilterChip($"Enabled ({_mods.Count(m => m.Enabled)})", _manageFilter == "enabled", () => { _manageFilter = "enabled"; RebuildShell(); }));
        AddFilterChip(FilterChip("Disabled", _manageFilter == "disabled", () => { _manageFilter = "disabled"; RebuildShell(); }));
        AddFilterChip(FilterChip($"Updates ({_modUpdates.Count})", _manageFilter == "updates", () => { _manageFilter = "updates"; RebuildShell(); }));

        var sortLabel = _manageSortMode switch { "size" => "Sort: Size", "enabled" => "Sort: Enabled", _ => _manageSortDesc ? "Sort: Name (Z-A)" : "Sort: Name (A-Z)" };
        AddFilterChip(FilterChip(sortLabel, false, () =>
        {
            if (_manageSortMode == "name" && !_manageSortDesc) _manageSortDesc = true;
            else if (_manageSortMode == "name") { _manageSortMode = "size"; _manageSortDesc = false; }
            else if (_manageSortMode == "size") _manageSortMode = "enabled";
            else { _manageSortMode = "name"; _manageSortDesc = false; }
            RebuildShell();
        }));

        AddFilterChip(PillButton(_checkingUpdates ? "Checking..." : "Check Updates", LauncherIcons.Download, false, () => _ = CheckInstalledModUpdatesAsync()));
        if (_modUpdates.Count > 0)
            AddFilterChip(PillButton($"Update all ({_modUpdates.Count})", LauncherIcons.Download, true, () => _ = UpdateAllModsAsync()));
        AddFilterChip(PillButton("Enable all", null, false, () => { foreach (var m in _mods) m.Enabled = true; ModManager.SaveEnabled(_cfg.DataRoot, _mods); RebuildShell(); }));
        AddFilterChip(PillButton("Disable All", null, false, () => { foreach (var m in _mods) m.Enabled = false; ModManager.SaveEnabled(_cfg.DataRoot, _mods); RebuildShell(); }));
        AddFilterChip(FilterChip(_cfg.CompactModView ? "Card View" : "Compact View", _cfg.CompactModView, () => { _cfg.CompactModView = !_cfg.CompactModView; _cfg.Save(); RebuildShell(); }));

        var topStack = new StackPanel { Spacing = 8, Children = { Card(row1, pad: 12) } };

        if (missingDeps.Count > 0)
        {
            var depRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            depRow.Children.Add(new TextBlock
            {
                Text = $"Missing dependencies for enabled mods: {string.Join(", ", missingDeps)}",
                FontSize = 12,
                Foreground = LauncherTheme.Brush("#FFD166"),
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap
            });
            var depsCopy = missingDeps.ToList();
            var fixDepsBtn = PillButton($"Install Missing ({depsCopy.Count})", LauncherIcons.Download, true, () => _ = InstallMissingDependenciesAsync(depsCopy));
            Grid.SetColumn(fixDepsBtn, 1);
            depRow.Children.Add(fixDepsBtn);
            topStack.Children.Add(Card(depRow, pad: 12, border: LauncherTheme.Brush("#FFD166")));
        }

        topStack.Margin = new Thickness(0, 0, 0, 10);
        DockPanel.SetDock(topStack, Dock.Top);
        dock.Children.Add(topStack);

        PopulateManageRows();
        dock.Children.Add(new ScrollViewer { Content = rows });
        return dock;
    }

    private async Task CheckInstalledModUpdatesAsync()
    {
        if (_checkingUpdates || _mods.Count == 0) return;
        _checkingUpdates = true;
        _statusMessage = $"Checking {_mods.Count} mod(s) for Steam Workshop updates...";
        Dispatcher.UIThread.Post(RebuildShell);

        try
        {
            var client = await EnsureStoresAsync();
            if (client == null) { _statusMessage = "MobileLauncher.Stores daemon not found."; return; }

            _modUpdates.Clear();
            // WorkshopService.CheckModsAsync accepts batches of 1..8 mods
            for (int i = 0; i < _mods.Count; i += 8)
            {
                var batch = new JsonArray();
                foreach (var mod in _mods.Skip(i).Take(8))
                {
                    batch.Add(new JsonObject
                    {
                        ["id"] = mod.Name,
                        ["version"] = string.IsNullOrWhiteSpace(mod.Version) ? "0.1" : mod.Version,
                        ["loader"] = "2026.10.3.1",
                        ["size"] = mod.SizeBytes
                    });
                }
                var resp = await client.CallAsync("workshop.checkMods", new JsonObject { ["mods"] = batch });
                if (resp["ok"]?.GetValue<bool>() == true && resp["data"] is JsonObject results)
                {
                    foreach (var kv in results)
                    {
                        if (kv.Value is JsonObject info && info["update"]?.GetValue<bool>() == true)
                        {
                            var wsId = info["id"]?.GetValue<string>() ?? "";
                            var ver = info["version"]?.GetValue<string>() ?? "";
                            if (!string.IsNullOrWhiteSpace(wsId))
                                _modUpdates[kv.Key] = (wsId, ver);
                        }
                    }
                }
            }
            _statusMessage = _modUpdates.Count > 0
                ? $"Found {_modUpdates.Count} mod update(s) available!"
                : "All checked mods are up to date.";
        }
        catch (Exception ex) { _statusMessage = $"Update check failed: {ex.Message}"; }
        finally
        {
            _checkingUpdates = false;
            Dispatcher.UIThread.Post(RebuildShell);
        }
    }

    private async Task UpdateAllModsAsync()
    {
        var items = _modUpdates.ToList();
        foreach (var (name, (wsId, ver)) in items)
        {
            await DownloadWorkshopItemAsync(wsId, $"{name} v{ver}");
            _modUpdates.Remove(name);
        }
        _statusMessage = $"Updated {items.Count} mod(s).";
        Dispatcher.UIThread.Post(RebuildShell);
    }

    private async Task InstallMissingDependenciesAsync(List<string> depNames)
    {
        foreach (var dep in depNames)
            await DownloadWorkshopItemAsync("", dep, expectedModName: dep);
        ReloadProfileData();
        Dispatcher.UIThread.Post(RebuildShell);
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
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto,Auto") };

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

        bool hasUpdate = _modUpdates.TryGetValue(mod.Name, out var updInfo);
        var titleRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children =
            {
                new TextBlock { Text = mod.DisplayName, FontSize = compact ? 13 : 14, FontWeight = FontWeight.Bold, Foreground = _p.Ink, TextTrimming = TextTrimming.CharacterEllipsis }
            }
        };
        if (hasUpdate) titleRow.Children.Add(BadgePill($"Update v{updInfo.LatestVersion}", accent: true));

        var meta = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Spacing = compact ? 1 : 3,
            Children =
            {
                titleRow,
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

        // Gear button -> open Typed Visual ModConfig Editor for this .tmod!
        var modCap = mod;
        var gearBtn = CircleIconButton(LauncherIcons.Settings, "Open Visual ModConfig Editor", () =>
        {
            _inspectedModPath = modCap.FilePath;
            _modConfigRawMode = false;
            Navigate("tools", "patches");
            _ = InspectModConfigSchemaAsync(modCap.FilePath);
        });
        gearBtn.Margin = new Thickness(4, 0);
        Grid.SetColumn(gearBtn, 2);
        grid.Children.Add(gearBtn);

        // Delete mod button
        var delBtn = PillButton("Del", null, false, () =>
        {
            try
            {
                if (File.Exists(modCap.FilePath)) File.Delete(modCap.FilePath);
                _modIconCache.Remove(modCap.FilePath);
                ReloadProfileData();
                _statusMessage = $"Deleted {modCap.DisplayName}.";
                RebuildShell();
            }
            catch (Exception ex) { _statusMessage = ex.Message; RebuildShell(); }
        });
        delBtn.Margin = new Thickness(2, 0, 6, 0);
        Grid.SetColumn(delBtn, 3);
        grid.Children.Add(delBtn);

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
        Grid.SetColumn(toggle, 4);
        grid.Children.Add(toggle);

        return Card(grid, pad: compact ? 8 : 12);
    }

    // ------------------------------------------------------------------
    // MANAGE -> INSTALLED RESOURCE PACKS TAB
    // ------------------------------------------------------------------
    private Control BuildManageResourcesTab()
    {
        var packs = SaveLibraryManager.ListResourcePacks(_cfg.DataRoot);
        var stack = new StackPanel { Spacing = 10 };
        stack.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children =
            {
                PillButton("Browse Workshop Packs", LauncherIcons.Download, true, () => Navigate("mods", "resources")),
                PillButton("Open ResourcePacks Folder", LauncherIcons.Folder, false, () => OpenFolder(SaveLibraryManager.GetResourcePacksDir(_cfg.DataRoot))),
                PillButton("Refresh", null, false, RebuildShell)
            }
        });

        if (packs.Count == 0)
        {
            stack.Children.Add(Card(new TextBlock { Text = "No Resource Packs installed yet. Download from Mods → Resources or drop .zip packs in ResourcePacks/.", Foreground = _p.Muted }, pad: 20));
        }
        else
        {
            foreach (var p in packs)
            {
                var cap = p;
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
                row.Children.Add(new StackPanel
                {
                    Spacing = 2,
                    Children =
                    {
                        new TextBlock { Text = p.Name, FontSize = 15, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                        new TextBlock { Text = $"{(p.IsZip ? "ZIP Archive" : "Folder")} · {p.SizeBytes / 1048576.0:F2} MB", FontSize = 12, Foreground = _p.Muted }
                    }
                });
                var delBtn = PillButton("Delete", null, false, () => { SaveLibraryManager.DeleteResourcePack(cap); RebuildShell(); });
                Grid.SetColumn(delBtn, 1);
                row.Children.Add(delBtn);
                stack.Children.Add(Card(row, pad: 12));
            }
        }
        return new ScrollViewer { Content = stack };
    }

    // ------------------------------------------------------------------
    // MANAGE -> CHARACTERS / WORLDS + RENAME + DELETE + BACKUPS RESTORE + STEAM CLOUD IMPORT
    // ------------------------------------------------------------------
    private Control BuildManageSavesTab(bool isWorlds)
    {
        var items = isWorlds
            ? SaveLibraryManager.LoadWorlds(_cfg.DataRoot)
            : SaveLibraryManager.LoadPlayers(_cfg.DataRoot);
        var backups = SaveLibraryManager.ListBackups(_cfg.DataRoot);

        var stack = new StackPanel { Spacing = 12 };
        stack.Children.Add(new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            Children =
            {
                MarginWrap(PillButton(isWorlds ? "Open Worlds Folder" : "Open Players Folder", LauncherIcons.Folder, false, () =>
                    OpenFolder(isWorlds ? SaveLibraryManager.GetWorldsDir(_cfg.DataRoot) : SaveLibraryManager.GetPlayersDir(_cfg.DataRoot)))),
                MarginWrap(PillButton("Backup All Saves (.zip)", LauncherIcons.Download, true, () =>
                {
                    try
                    {
                        var zip = SaveLibraryManager.BackupSavesToZip(_cfg.DataRoot, _activeProfile);
                        _statusMessage = $"Backup created: {Path.GetFileName(zip)}";
                    }
                    catch (Exception ex) { _statusMessage = $"Backup failed: {ex.Message}"; }
                    RebuildShell();
                })),
                MarginWrap(PillButton(_cloudLoading ? "Loading Steam Cloud..." : "Import from Steam Cloud", LauncherIcons.Steam, false, () => _ = LoadSteamCloudAsync())),
                MarginWrap(new TextBlock { Text = _statusMessage, VerticalAlignment = VerticalAlignment.Center, FontSize = 12, Foreground = _p.Accent })
            }
        });

        // Local saves list with Rename & Delete
        var savesCardStack = new StackPanel { Spacing = 8 };
        savesCardStack.Children.Add(new TextBlock { Text = isWorlds ? $"Local Worlds ({items.Count})" : $"Local Characters ({items.Count})", FontSize = 16, FontWeight = FontWeight.Bold, Foreground = _p.Ink });

        if (items.Count == 0)
        {
            savesCardStack.Children.Add(new TextBlock
            {
                Text = isWorlds ? "No .wld world files found in this instance." : "No .plr character files found in this instance.",
                Foreground = _p.Muted
            });
        }
        else
        {
            foreach (var entry in items)
            {
                var eCap = entry;
                if (_renamingSavePath == entry.FilePath)
                {
                    var renBox = StyledTextBox(_renameSaveDraft, "New name", width: 220);
                    renBox.TextChanged += (_, _) => _renameSaveDraft = renBox.Text ?? "";
                    savesCardStack.Children.Add(Card(new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 8,
                        Children =
                        {
                            renBox,
                            PillButton("Save", LauncherIcons.Check, true, () =>
                            {
                                try { SaveLibraryManager.RenameSave(eCap, _renameSaveDraft, isWorlds); _statusMessage = $"Renamed to {_renameSaveDraft}."; }
                                catch (Exception ex) { _statusMessage = ex.Message; }
                                _renamingSavePath = "";
                                RebuildShell();
                            }),
                            PillButton("Cancel", null, false, () => { _renamingSavePath = ""; RebuildShell(); })
                        }
                    }, pad: 10, bg: _p.SurfaceAlt));
                    continue;
                }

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
                var btns = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 6,
                    Children =
                    {
                        PillButton("Rename", null, false, () => { _renamingSavePath = eCap.FilePath; _renameSaveDraft = eCap.Name; RebuildShell(); }),
                        PillButton("Delete", null, false, () => { SaveLibraryManager.DeleteSave(eCap, isWorlds); _statusMessage = $"Deleted {eCap.Name}."; RebuildShell(); })
                    }
                };
                Grid.SetColumn(btns, 1);
                row.Children.Add(btns);
                savesCardStack.Children.Add(Card(row, pad: 10, bg: _p.SurfaceAlt));
            }
        }
        stack.Children.Add(Card(savesCardStack, pad: 16));

        // Steam Cloud Import section (populated when user clicks Import from Steam Cloud)
        if (_cloudWorlds.Count > 0 || _cloudPlayers.Count > 0 || _cloudMods.Count > 0 || _cloudLoading)
        {
            var cloudStack = new StackPanel { Spacing = 8 };
            cloudStack.Children.Add(new TextBlock { Text = "Steam Cloud Import", FontSize = 16, FontWeight = FontWeight.Bold, Foreground = _p.Ink });
            cloudStack.Children.Add(new TextBlock { Text = _cloudStatus, FontSize = 12, Foreground = _p.Muted });

            var relevant = isWorlds ? _cloudWorlds : _cloudPlayers;
            foreach (var c in relevant)
            {
                var cCap = c;
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
                row.Children.Add(new StackPanel
                {
                    Spacing = 2,
                    Children =
                    {
                        new TextBlock { Text = Path.GetFileName(c.Filename), FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = _p.Ink },
                        new TextBlock { Text = $"{c.AppName} Cloud · {c.FileSize / 1024.0:F1} KB · {c.Filename}", FontSize = 11, Foreground = _p.Muted }
                    }
                });
                var impBtn = PillButton("Download Save", LauncherIcons.Download, true, () => _ = DownloadSteamCloudFileAsync(cCap, isWorlds));
                Grid.SetColumn(impBtn, 1);
                row.Children.Add(impBtn);
                cloudStack.Children.Add(Card(row, pad: 10, bg: _p.SurfaceAlt));
            }
            stack.Children.Add(Card(cloudStack, pad: 16));
        }

        // Save Backups Manager with Restore & Delete
        var bkStack = new StackPanel { Spacing = 8 };
        bkStack.Children.Add(new TextBlock { Text = $"Save Backups ({backups.Count})", FontSize = 16, FontWeight = FontWeight.Bold, Foreground = _p.Ink });
        if (backups.Count == 0)
        {
            bkStack.Children.Add(new TextBlock { Text = "No .zip backups created yet.", FontSize = 12, Foreground = _p.Muted });
        }
        else
        {
            foreach (var bk in backups)
            {
                var bkCap = bk;
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
                row.Children.Add(new StackPanel
                {
                    Spacing = 2,
                    Children =
                    {
                        new TextBlock { Text = bk.FileName, FontSize = 13, FontWeight = FontWeight.SemiBold, Foreground = _p.Ink },
                        new TextBlock { Text = $"{bk.SizeBytes / 1024.0:F1} KB · {bk.CreatedLocal:g}", FontSize = 11, Foreground = _p.Muted }
                    }
                });
                var btns = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 6,
                    Children =
                    {
                        PillButton("Restore", LauncherIcons.Check, true, () =>
                        {
                            try
                            {
                                int count = SaveLibraryManager.RestoreBackupZip(bkCap.FilePath, _cfg.DataRoot);
                                _statusMessage = $"Restored {count} save file(s) from {bkCap.FileName}.";
                            }
                            catch (Exception ex) { _statusMessage = $"Restore failed: {ex.Message}"; }
                            RebuildShell();
                        }),
                        PillButton("Delete", null, false, () => { SaveLibraryManager.DeleteBackup(bkCap); RebuildShell(); })
                    }
                };
                Grid.SetColumn(btns, 1);
                row.Children.Add(btns);
                bkStack.Children.Add(Card(row, pad: 10, bg: _p.SurfaceAlt));
            }
        }
        stack.Children.Add(Card(bkStack, pad: 16));

        return new ScrollViewer { Content = stack };
    }

    private async Task LoadSteamCloudAsync()
    {
        if (_cloudLoading) return;
        _cloudLoading = true;
        _cloudStatus = "Querying Steam Cloud saves...";
        Dispatcher.UIThread.Post(RebuildShell);

        try
        {
            var client = await EnsureStoresAsync();
            if (client == null) { _cloudStatus = "MobileLauncher.Stores daemon not found."; return; }
            var resp = await client.CallAsync("steam.cloud.list");
            if (resp["ok"]?.GetValue<bool>() != true)
            {
                _cloudStatus = resp["error"]?.GetValue<string>() ?? "Sign in to Steam in Games first to access Steam Cloud.";
                _statusMessage = _cloudStatus;
                return;
            }

            List<CloudItemData> Parse(JsonArray? arr) =>
                (arr ?? new JsonArray()).OfType<JsonObject>().Select(o => new CloudItemData
                {
                    AppId = o["appId"]?.GetValue<uint>() ?? 1281930u,
                    AppName = o["appName"]?.GetValue<string>() ?? "tModLoader",
                    Filename = o["filename"]?.GetValue<string>() ?? "",
                    FileSize = o["fileSize"]?.GetValue<long>() ?? 0,
                    Sha = o["sha"]?.GetValue<string>() ?? "",
                    Url = o["url"]?.GetValue<string>() ?? "",
                    Kind = o["kind"]?.GetValue<string>() ?? ""
                }).ToList();

            _cloudWorlds = Parse(resp["data"]?["worlds"]?.AsArray());
            _cloudPlayers = Parse(resp["data"]?["players"]?.AsArray());
            _cloudStatus = $"Found {_cloudWorlds.Count} cloud world file(s) and {_cloudPlayers.Count} cloud character file(s).";
            _statusMessage = _cloudStatus;
        }
        catch (Exception ex) { _cloudStatus = ex.Message; _statusMessage = ex.Message; }
        finally
        {
            _cloudLoading = false;
            Dispatcher.UIThread.Post(RebuildShell);
        }
    }

    private async Task DownloadSteamCloudFileAsync(CloudItemData item, bool isWorld)
    {
        var task = _downloads.StartTask(Path.GetFileName(item.Filename), "Steam Cloud");
        try
        {
            var client = await EnsureStoresAsync() ?? throw new InvalidOperationException("Stores daemon missing.");
            var destDir = isWorld ? SaveLibraryManager.GetWorldsDir(_cfg.DataRoot) : SaveLibraryManager.GetPlayersDir(_cfg.DataRoot);
            Directory.CreateDirectory(destDir);
            var destPath = Path.Combine(destDir, Path.GetFileName(item.Filename));

            var resp = await client.CallAsync("steam.cloud.download", new JsonObject
            {
                ["appId"] = item.AppId,
                ["filename"] = item.Filename,
                ["destination"] = destPath,
                ["url"] = item.Url,
                ["sha"] = item.Sha
            });
            if (resp["ok"]?.GetValue<bool>() != true)
                throw new IOException(resp["error"]?.GetValue<string>() ?? "Cloud download failed.");

            _downloads.CompleteTask(task, $"Saved to {Path.GetFileName(destPath)}");
            _statusMessage = $"Imported Steam Cloud save: {Path.GetFileName(destPath)}";
        }
        catch (Exception ex)
        {
            _downloads.FailTask(task, ex.Message);
            _statusMessage = $"Cloud import failed: {ex.Message}";
        }
        Dispatcher.UIThread.Post(RebuildShell);
    }

    // ------------------------------------------------------------------
    // MANAGE -> MOD PACKS & TMLP1: SHARE CODES
    // ------------------------------------------------------------------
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
