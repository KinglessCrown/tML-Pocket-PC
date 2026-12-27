using System.Runtime.InteropServices;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace TmlPocketPc.App;

public sealed partial class MainWindow
{
    private static readonly JsonSerializerOptions PresetJsonOpts = new() { WriteIndented = true };

    // ==================================================================
    // TOOLS PAGE: Benchmarks | Patches & ModConfigs | Console
    // ==================================================================
    private Control BuildToolsPage()
    {
        if (_toolsTab == "patches") return BuildPatchesConfigsTab();
        if (_toolsTab == "downloads") return BuildDownloadsActivityTab();
        if (_toolsTab == "files") return BuildFileBrowserTab();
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

    // ------------------------------------------------------------------
    // VISUAL TYPED MODCONFIG EDITOR (Port of ModConfigEditorUi.kt + TmodConfigInspector) + Raw JSON Mode
    // ------------------------------------------------------------------
    private Control BuildPatchesConfigsTab()
    {
        var dock = new DockPanel { LastChildFill = true };

        // Top selector bar: Pick any installed .tmod for Visual Typed Inspection, or toggle Raw JSON
        var modCombo = new ComboBox
        {
            ItemsSource = _mods.Select(m => m.DisplayName).ToList(),
            SelectedIndex = Math.Max(0, _mods.FindIndex(m => m.FilePath.Equals(_inspectedModPath, StringComparison.OrdinalIgnoreCase))),
            Width = 260,
            Background = _p.SurfaceAlt,
            Foreground = _p.Ink,
            BorderBrush = _p.Edge
        };
        modCombo.SelectionChanged += (_, _) =>
        {
            if (modCombo.SelectedIndex >= 0 && modCombo.SelectedIndex < _mods.Count)
            {
                var chosen = _mods[modCombo.SelectedIndex];
                if (!chosen.FilePath.Equals(_inspectedModPath, StringComparison.OrdinalIgnoreCase))
                {
                    _inspectedModPath = chosen.FilePath;
                    _ = InspectModConfigSchemaAsync(chosen.FilePath);
                }
            }
        };

        var topBar = new WrapPanel { Orientation = Orientation.Horizontal };
        topBar.Children.Add(MarginWrap(modCombo));
        topBar.Children.Add(MarginWrap(PillButton(_inspectedLoading ? "Inspecting..." : "Inspect ModConfig", LauncherIcons.Sliders, !_modConfigRawMode, () =>
        {
            _modConfigRawMode = false;
            if (string.IsNullOrEmpty(_inspectedModPath) && _mods.Count > 0)
                _inspectedModPath = _mods[0].FilePath;
            if (!string.IsNullOrEmpty(_inspectedModPath))
                _ = InspectModConfigSchemaAsync(_inspectedModPath);
            else
                RebuildShell();
        })));
        topBar.Children.Add(MarginWrap(PillButton("Raw JSON Editor", LauncherIcons.File, _modConfigRawMode, () =>
        {
            _modConfigRawMode = true;
            RebuildShell();
        })));
        topBar.Children.Add(MarginWrap(PillButton("Open ModConfigs Folder", LauncherIcons.Folder, false, () => OpenFolder(Path.Combine(_cfg.DataRoot, "ModConfigs")))));
        topBar.Children.Add(MarginWrap(new TextBlock { Text = _modConfigStatus, FontSize = 12, Foreground = _p.Accent, VerticalAlignment = VerticalAlignment.Center }));

        var topCard = Card(topBar, pad: 12);
        topCard.Margin = new Thickness(0, 0, 0, 10);
        DockPanel.SetDock(topCard, Dock.Top);
        dock.Children.Add(topCard);

        if (_modConfigRawMode)
        {
            dock.Children.Add(BuildRawModConfigEditor());
            return dock;
        }

        // Visual Typed ModConfig Schema Renderer
        var visualStack = new StackPanel { Spacing = 12 };

        if (_inspectedLoading)
        {
            visualStack.Children.Add(Card(new TextBlock { Text = "Inspecting .tmod assembly metadata & HJSON localization via TmodConfigInspector...", Foreground = _p.Muted }, pad: 18));
        }
        else if (_inspectedSchema?["configs"] is System.Text.Json.Nodes.JsonArray configs && configs.Count > 0)
        {
            if (_inspectedConfigIndex >= configs.Count) _inspectedConfigIndex = 0;

            // Config class selector chips if mod has multiple ModConfig classes
            if (configs.Count > 1)
            {
                var clsWrap = new WrapPanel { Orientation = Orientation.Horizontal };
                for (int i = 0; i < configs.Count; i++)
                {
                    int idx = i;
                    var dn = configs[i]?["displayName"]?.GetValue<string>() ?? configs[i]?["className"]?.GetValue<string>() ?? $"Config {i + 1}";
                    var chip = FilterChip(dn, idx == _inspectedConfigIndex, () => { _inspectedConfigIndex = idx; RebuildShell(); });
                    chip.Margin = new Thickness(0, 0, 8, 6);
                    clsWrap.Children.Add(chip);
                }
                visualStack.Children.Add(Card(clsWrap, pad: 12));
            }

            if (configs[_inspectedConfigIndex] is System.Text.Json.Nodes.JsonObject activeCfg)
            {
                var fileName = activeCfg["fileName"]?.GetValue<string>() ?? "config.json";
                var displayName = activeCfg["displayName"]?.GetValue<string>() ?? fileName;
                var scope = activeCfg["scope"]?.GetValue<string>() ?? "ClientSide";
                var fields = activeCfg["fields"]?.AsArray();

                var cfgCardStack = new StackPanel { Spacing = 8 };
                var cfgHdr = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
                cfgHdr.Children.Add(new StackPanel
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
                                new TextBlock { Text = displayName, FontSize = 17, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                                BadgePill(scope)
                            }
                        },
                        new TextBlock { Text = $"File: ModConfigs/{fileName}", FontSize = 11, Foreground = _p.Muted }
                    }
                });

                var hdrBtns = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Children =
                    {
                        PillButton("Reset Defaults", null, false, () =>
                        {
                            if (fields == null) return;
                            foreach (var f in fields.OfType<System.Text.Json.Nodes.JsonObject>())
                                f["value"] = f["defaultValue"]?.DeepClone();
                            SaveVisualModConfig(activeCfg);
                            RebuildShell();
                        }),
                        PillButton("Save Config", LauncherIcons.Check, true, () =>
                        {
                            SaveVisualModConfig(activeCfg);
                            RebuildShell();
                        })
                    }
                };
                Grid.SetColumn(hdrBtns, 1);
                cfgHdr.Children.Add(hdrBtns);
                cfgCardStack.Children.Add(cfgHdr);
                cfgCardStack.Children.Add(DividerLine());

                if (fields == null || fields.Count == 0)
                {
                    cfgCardStack.Children.Add(new TextBlock { Text = "No editable fields found in this ModConfig class.", Foreground = _p.Muted });
                }
                else
                {
                    foreach (var field in fields.OfType<System.Text.Json.Nodes.JsonObject>())
                    {
                        var header = field["header"]?.GetValue<string>() ?? "";
                        if (!string.IsNullOrWhiteSpace(header))
                            cfgCardStack.Children.Add(new TextBlock { Text = header, FontSize = 14, FontWeight = FontWeight.Bold, Foreground = _p.Accent, Margin = new Thickness(0, 8, 0, 2) });

                        var fLabel = field["label"]?.GetValue<string>() ?? field["key"]?.GetValue<string>() ?? "";
                        var fTip = field["tooltip"]?.GetValue<string>() ?? "";
                        var fKind = field["kind"]?.GetValue<string>() ?? "string";
                        var fCap = field;

                        if (fKind == "bool")
                        {
                            bool cur = fCap["value"]?.GetValue<bool>() == true;
                            cfgCardStack.Children.Add(SettingToggleRow(fLabel, fTip, cur, v =>
                            {
                                fCap["value"] = System.Text.Json.Nodes.JsonValue.Create(v);
                            }));
                        }
                        else if (fKind == "enum" && fCap["enumValues"] is System.Text.Json.Nodes.JsonArray enumVals && enumVals.Count > 0)
                        {
                            var vals = enumVals.Select(x => x?.GetValue<string>() ?? "").ToList();
                            var curVal = fCap["value"]?.GetValue<string>() ?? vals[0];
                            var cb = new ComboBox
                            {
                                ItemsSource = vals,
                                SelectedItem = vals.Contains(curVal) ? curVal : vals[0],
                                Width = 200,
                                Background = _p.SurfaceAlt,
                                Foreground = _p.Ink,
                                BorderBrush = _p.Edge
                            };
                            cb.SelectionChanged += (_, _) =>
                            {
                                if (cb.SelectedItem is string s)
                                    fCap["value"] = System.Text.Json.Nodes.JsonValue.Create(s);
                            };
                            cfgCardStack.Children.Add(LabeledControlRow(fLabel, fTip, cb));
                        }
                        else if ((fKind == "int" || fKind == "float") && fCap["min"] != null && fCap["max"] != null)
                        {
                            double min = fCap["min"]!.GetValue<double>();
                            double max = fCap["max"]!.GetValue<double>();
                            double cur = 0;
                            try { cur = fCap["value"]?.GetValue<double>() ?? min; } catch { }
                            var valText = new TextBlock { Text = fKind == "int" ? $"{(long)Math.Round(cur)}" : $"{cur:F2}", FontSize = 12, Foreground = _p.Accent, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
                            var sl = new Slider { Minimum = min, Maximum = Math.Max(min + 0.01, max), Value = Math.Clamp(cur, min, Math.Max(min + 0.01, max)), Width = 210 };
                            sl.PropertyChanged += (_, e) =>
                            {
                                if (e.Property == Slider.ValueProperty)
                                {
                                    if (fKind == "int")
                                    {
                                        long iv = (long)Math.Round(sl.Value);
                                        fCap["value"] = System.Text.Json.Nodes.JsonValue.Create(iv);
                                        valText.Text = iv.ToString();
                                    }
                                    else
                                    {
                                        double dv = Math.Round(sl.Value, 3);
                                        fCap["value"] = System.Text.Json.Nodes.JsonValue.Create(dv);
                                        valText.Text = $"{dv:F2}";
                                    }
                                }
                            };
                            cfgCardStack.Children.Add(LabeledControlRow(fLabel, fTip, new StackPanel { Orientation = Orientation.Horizontal, Children = { sl, valText } }));
                        }
                        else
                        {
                            var curStr = fCap["value"] is System.Text.Json.Nodes.JsonValue jv ? jv.ToString() : (fCap["value"]?.ToJsonString() ?? "");
                            var tb = StyledTextBox(curStr, fKind, width: 220);
                            tb.TextChanged += (_, _) =>
                            {
                                var t = tb.Text ?? "";
                                if (fKind == "int" && long.TryParse(t, out long li)) fCap["value"] = System.Text.Json.Nodes.JsonValue.Create(li);
                                else if (fKind == "float" && double.TryParse(t, out double dv)) fCap["value"] = System.Text.Json.Nodes.JsonValue.Create(dv);
                                else if (fKind == "string") fCap["value"] = System.Text.Json.Nodes.JsonValue.Create(t);
                                else
                                {
                                    try { fCap["value"] = System.Text.Json.Nodes.JsonNode.Parse(t); } catch { }
                                }
                            };
                            cfgCardStack.Children.Add(LabeledControlRow(fLabel, fTip, tb));
                        }
                    }
                }
                visualStack.Children.Add(Card(cfgCardStack, pad: 16));
            }
        }
        else
        {
            visualStack.Children.Add(Card(new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    new TextBlock { Text = "Visual ModConfig Inspector", FontSize = 16, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                    new TextBlock { Text = "Pick any installed .tmod above and click 'Inspect ModConfig' (or click the gear icon on a mod in Manage) to edit its typed sliders, toggles, and dropdowns before launching.", FontSize = 13, Foreground = _p.Muted, TextWrapping = TextWrapping.Wrap }
                }
            }, pad: 18));
        }

        dock.Children.Add(new ScrollViewer { Content = visualStack });
        return dock;
    }

    private Grid LabeledControlRow(string label, string detail, Control rightControl)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 3) };
        var textStack = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        textStack.Children.Add(new TextBlock { Text = label, FontSize = 13, FontWeight = FontWeight.Medium, Foreground = _p.Ink, TextWrapping = TextWrapping.Wrap });
        if (!string.IsNullOrWhiteSpace(detail))
            textStack.Children.Add(new TextBlock { Text = detail, FontSize = 11, Foreground = _p.Muted, TextWrapping = TextWrapping.Wrap });
        row.Children.Add(textStack);
        rightControl.VerticalAlignment = VerticalAlignment.Center;
        rightControl.Margin = new Thickness(12, 0, 0, 0);
        Grid.SetColumn(rightControl, 1);
        row.Children.Add(rightControl);
        return row;
    }

    private async Task InspectModConfigSchemaAsync(string tmodPath)
    {
        if (_inspectedLoading) return;
        _inspectedLoading = true;
        _inspectedConfigIndex = 0;
        _modConfigStatus = $"Inspecting {Path.GetFileName(tmodPath)}...";
        Dispatcher.UIThread.Post(RebuildShell);

        try
        {
            var client = await EnsureStoresAsync();
            if (client == null)
            {
                _modConfigStatus = "MobileLauncher.Stores daemon not found; switched to Raw JSON mode.";
                _modConfigRawMode = true;
                return;
            }
            var resp = await client.CallAsync("mods.configSchema", new System.Text.Json.Nodes.JsonObject
            {
                ["tmodPath"] = tmodPath,
                ["modConfigsDir"] = Path.Combine(_cfg.DataRoot, "ModConfigs"),
                ["language"] = "en-US"
            });
            if (resp["ok"]?.GetValue<bool>() != true)
            {
                _modConfigStatus = resp["error"]?.GetValue<string>() ?? "Inspection failed.";
                _inspectedSchema = null;
                return;
            }
            _inspectedSchema = resp["data"]?.AsObject();
            int count = _inspectedSchema?["configs"]?.AsArray()?.Count ?? 0;
            _modConfigStatus = count > 0
                ? $"Loaded {count} ModConfig schema(s) from {Path.GetFileName(tmodPath)}."
                : $"{Path.GetFileName(tmodPath)} has no ModConfig classes.";
        }
        catch (Exception ex) { _modConfigStatus = $"Inspect error: {ex.Message}"; }
        finally
        {
            _inspectedLoading = false;
            Dispatcher.UIThread.Post(RebuildShell);
        }
    }

    private void SaveVisualModConfig(System.Text.Json.Nodes.JsonObject activeCfg)
    {
        try
        {
            var fileName = activeCfg["fileName"]?.GetValue<string>();
            if (string.IsNullOrWhiteSpace(fileName)) return;
            var dir = Path.Combine(_cfg.DataRoot, "ModConfigs");
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, fileName);

            var obj = new System.Text.Json.Nodes.JsonObject();
            if (File.Exists(path))
            {
                try
                {
                    if (System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path)) is System.Text.Json.Nodes.JsonObject existing)
                        obj = existing;
                }
                catch { }
            }

            foreach (var field in (activeCfg["fields"]?.AsArray() ?? new System.Text.Json.Nodes.JsonArray()).OfType<System.Text.Json.Nodes.JsonObject>())
            {
                var key = field["key"]?.GetValue<string>();
                if (!string.IsNullOrWhiteSpace(key))
                    obj[key] = field["value"]?.DeepClone();
            }

            File.WriteAllText(path, obj.ToJsonString(PresetJsonOpts));
            _modConfigStatus = $"Saved ModConfigs/{fileName}!";
            _downloads.LogActivity("ModConfig", $"Saved {fileName}");
        }
        catch (Exception ex) { _modConfigStatus = $"Save failed: {ex.Message}"; }
    }

    private Control BuildRawModConfigEditor()
    {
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
                cfgStatus
            }
        };

        var editorDock = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(cfgHeader, Dock.Top);
        editorDock.Children.Add(cfgHeader);
        editorDock.Children.Add(editor);

        return Card(editorDock, pad: 14);
    }

    // ------------------------------------------------------------------
    // TOOLS -> DOWNLOAD TASKS & SESSION ACTIVITY (Port of ui_store.rs build_downloads + ui_settings.rs build_activity)
    // ------------------------------------------------------------------
    private Control BuildDownloadsActivityTab()
    {
        var tasks = _downloads.SnapshotTasks();
        var acts = _downloads.SnapshotActivity();

        var dlStack = new StackPanel { Spacing = 8 };
        var dlHdr = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        dlHdr.Children.Add(new TextBlock { Text = $"Download Tasks ({tasks.Count})", FontSize = 16, FontWeight = FontWeight.Bold, Foreground = _p.Ink });
        var hdrBtns = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children =
            {
                PillButton("Refresh", null, false, RebuildShell),
                PillButton("Clear Finished", null, false, () => { _downloads.ClearCompleted(); RebuildShell(); })
            }
        };
        Grid.SetColumn(hdrBtns, 1);
        dlHdr.Children.Add(hdrBtns);
        dlStack.Children.Add(dlHdr);

        if (tasks.Count == 0)
        {
            dlStack.Children.Add(new TextBlock { Text = "No downloads yet. Download mods from Workshop or tModLoader releases from Games.", FontSize = 12, Foreground = _p.Muted });
        }
        else
        {
            foreach (var t in tasks)
            {
                dlStack.Children.Add(Card(new StackPanel
                {
                    Spacing = 6,
                    Children =
                    {
                        new Grid
                        {
                            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                            Children =
                            {
                                new TextBlock { Text = $"{t.Title}  ({t.Kind})", FontSize = 14, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                                new TextBlock
                                {
                                    Text = t.IsError ? "Failed" : t.IsActive ? $"{t.ProgressPercent}%" : "Done",
                                    FontSize = 12,
                                    FontWeight = FontWeight.SemiBold,
                                    Foreground = t.IsError ? Brushes.OrangeRed : _p.Accent,
                                    [Grid.ColumnProperty] = 1
                                }
                            }
                        },
                        new ProgressBar { Minimum = 0, Maximum = 100, Value = t.ProgressPercent, Height = 6, Foreground = t.IsError ? Brushes.OrangeRed : _p.Accent },
                        new TextBlock { Text = $"{t.StartedLocal:T} · {t.Status}", FontSize = 11, Foreground = _p.Muted }
                    }
                }, pad: 10, bg: _p.SurfaceAlt));
            }
        }

        var actStack = new StackPanel { Spacing = 6 };
        actStack.Children.Add(new TextBlock { Text = $"Session Activity ({acts.Count})", FontSize = 16, FontWeight = FontWeight.Bold, Foreground = _p.Ink });
        if (acts.Count == 0)
        {
            actStack.Children.Add(new TextBlock { Text = "No session events recorded yet.", FontSize = 12, Foreground = _p.Muted });
        }
        else
        {
            foreach (var a in acts.Take(30))
            {
                actStack.Children.Add(new TextBlock
                {
                    Text = $"[{a.TimeLocal:HH:mm:ss}] [{a.Kind}] {a.Message}",
                    FontFamily = new FontFamily("Consolas, monospace"),
                    FontSize = 12,
                    Foreground = _p.Ink,
                    TextWrapping = TextWrapping.Wrap
                });
            }
        }

        return new ScrollViewer
        {
            Content = new StackPanel
            {
                Spacing = 12,
                Children = { Card(dlStack, pad: 16), Card(actStack, pad: 16) }
            }
        };
    }

    // ------------------------------------------------------------------
    // TOOLS -> BUILT-IN FILE BROWSER (Port of ui_library.rs build_files)
    // ------------------------------------------------------------------
    private Control BuildFileBrowserTab()
    {
        var rootFull = Path.GetFullPath(_cfg.DataRoot);
        Directory.CreateDirectory(rootFull);
        if (string.IsNullOrWhiteSpace(_fileBrowserDir) || !Directory.Exists(_fileBrowserDir) ||
            !Path.GetFullPath(_fileBrowserDir).StartsWith(rootFull, StringComparison.OrdinalIgnoreCase))
        {
            _fileBrowserDir = rootFull;
        }

        var curFull = Path.GetFullPath(_fileBrowserDir);
        bool canGoUp = !curFull.Equals(rootFull, StringComparison.OrdinalIgnoreCase);

        var navRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children =
            {
                PillButton("Root", LauncherIcons.Home, false, () => { _fileBrowserDir = rootFull; RebuildShell(); }),
                PillButton("Up", null, false, () =>
                {
                    if (canGoUp)
                    {
                        var p = Directory.GetParent(curFull)?.FullName;
                        if (p != null) { _fileBrowserDir = p; RebuildShell(); }
                    }
                }),
                PillButton("Open in Explorer", LauncherIcons.Folder, true, () => OpenFolder(curFull)),
                new TextBlock { Text = curFull, FontSize = 12, Foreground = _p.Muted, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }
            }
        };

        var itemsStack = new StackPanel { Spacing = 6 };
        try
        {
            foreach (var dir in Directory.GetDirectories(curFull).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
            {
                var dCap = dir;
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
                var ico = LauncherIcons.StrokeIcon(LauncherIcons.Folder, _p.Accent, 18);
                ico.Margin = new Thickness(0, 0, 10, 0);
                Grid.SetColumn(ico, 0);
                row.Children.Add(ico);

                var nameTxt = new TextBlock { Text = Path.GetFileName(dir), FontSize = 13, FontWeight = FontWeight.SemiBold, Foreground = _p.Ink, VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(nameTxt, 1);
                row.Children.Add(nameTxt);

                var openBtn = PillButton("Open", LauncherIcons.ChevronRight, false, () => { _fileBrowserDir = dCap; RebuildShell(); });
                Grid.SetColumn(openBtn, 2);
                row.Children.Add(openBtn);
                itemsStack.Children.Add(Card(row, pad: 8, bg: _p.SurfaceAlt));
            }

            foreach (var file in Directory.GetFiles(curFull).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                var fCap = file;
                var info = new FileInfo(file);
                var sz = info.Length >= 1048576 ? $"{info.Length / 1048576.0:F2} MB" : $"{info.Length / 1024.0:F1} KB";
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto") };
                var ico = LauncherIcons.StrokeIcon(LauncherIcons.File, _p.Muted, 16);
                ico.Margin = new Thickness(0, 0, 10, 0);
                Grid.SetColumn(ico, 0);
                row.Children.Add(ico);

                var nameTxt = new TextBlock { Text = info.Name, FontSize = 13, Foreground = _p.Ink, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
                Grid.SetColumn(nameTxt, 1);
                row.Children.Add(nameTxt);

                var szTxt = new TextBlock { Text = sz, FontSize = 11, Foreground = _p.Muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0) };
                Grid.SetColumn(szTxt, 2);
                row.Children.Add(szTxt);

                var delBtn = PillButton("Delete", null, false, () =>
                {
                    try { File.Delete(fCap); } catch { }
                    RebuildShell();
                });
                Grid.SetColumn(delBtn, 3);
                row.Children.Add(delBtn);
                itemsStack.Children.Add(Card(row, pad: 8, bg: _p.SurfaceAlt));
            }
        }
        catch (Exception ex)
        {
            itemsStack.Children.Add(new TextBlock { Text = $"Error reading directory: {ex.Message}", Foreground = Brushes.OrangeRed });
        }

        var dock = new DockPanel { LastChildFill = true };
        var hdrCard = Card(navRow, pad: 12);
        hdrCard.Margin = new Thickness(0, 0, 0, 10);
        DockPanel.SetDock(hdrCard, Dock.Top);
        dock.Children.Add(hdrCard);
        dock.Children.Add(new ScrollViewer { Content = Card(itemsStack, pad: 12) });
        return dock;
    }

    // ------------------------------------------------------------------
    // TOOLS -> CONSOLE & DIAGNOSTIC LOGS (Severity Filter + Copy + Open tModLoader-Logs)
    // ------------------------------------------------------------------
    private Control BuildConsoleTab()
    {
        var dock = new DockPanel { LastChildFill = true };

        var toolbar = new WrapPanel { Orientation = Orientation.Horizontal };
        void AddT(Control c) { c.Margin = new Thickness(0, 0, 8, 6); toolbar.Children.Add(c); }

        AddT(FilterChip("All", _consoleFilter == "all", () => { _consoleFilter = "all"; RebuildShell(); }));
        AddT(FilterChip("Info", _consoleFilter == "info", () => { _consoleFilter = "info"; RebuildShell(); }));
        AddT(FilterChip("Warn", _consoleFilter == "warn", () => { _consoleFilter = "warn"; RebuildShell(); }));
        AddT(FilterChip("Error", _consoleFilter == "error", () => { _consoleFilter = "error"; RebuildShell(); }));

        AddT(PillButton("Copy Log", LauncherIcons.File, false, async () =>
        {
            try
            {
                var cb = TopLevel.GetTopLevel(this)?.Clipboard;
                if (cb != null) await cb.SetTextAsync(_consoleBuffer.ToString());
                _statusMessage = "Copied console log to clipboard.";
                RebuildShell();
            }
            catch { }
        }));
        AddT(PillButton("Save Log", LauncherIcons.Download, true, () =>
        {
            var p = Path.Combine(_cfg.DataRoot, $"launcher-log-{DateTime.Now:yyyyMMdd-HHmmss}.txt");
            Directory.CreateDirectory(_cfg.DataRoot);
            File.WriteAllText(p, _consoleBuffer.ToString());
            _statusMessage = $"Saved {Path.GetFileName(p)}";
            RebuildShell();
        }));
        AddT(PillButton("tModLoader-Logs", LauncherIcons.Folder, false, () =>
        {
            var tmlLogs = Path.Combine(Path.GetDirectoryName(_cfg.TmodLoaderPath) ?? _cfg.DataRoot, "tModLoader-Logs");
            OpenFolder(Directory.Exists(tmlLogs) ? tmlLogs : _cfg.DataRoot);
        }));
        AddT(PillButton("Clear", null, false, () =>
        {
            _consoleBuffer.Clear();
            if (_activeConsoleBox != null) _activeConsoleBox.Text = "";
        }));

        var hdr = Card(toolbar, pad: 10);
        hdr.Margin = new Thickness(0, 0, 0, 10);
        DockPanel.SetDock(hdr, Dock.Top);
        dock.Children.Add(hdr);

        string displayLog = _consoleBuffer.ToString();
        if (_consoleFilter != "all")
        {
            var filteredLines = displayLog.Split('\n').Where(l => _consoleFilter switch
            {
                "error" => l.Contains("[ERR]", StringComparison.OrdinalIgnoreCase) || l.Contains("ERROR", StringComparison.OrdinalIgnoreCase) || l.Contains("FATAL", StringComparison.OrdinalIgnoreCase) || l.Contains("Exception", StringComparison.OrdinalIgnoreCase),
                "warn" => l.Contains("WARN", StringComparison.OrdinalIgnoreCase) || l.Contains("Warning", StringComparison.OrdinalIgnoreCase),
                "info" => l.Contains("INFO", StringComparison.OrdinalIgnoreCase) || l.Contains("[TmlPocketPc]", StringComparison.OrdinalIgnoreCase) || l.Contains("[MobilePerf", StringComparison.OrdinalIgnoreCase),
                _ => true
            });
            displayLog = string.Join('\n', filteredLines);
        }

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
            Text = displayLog
        };
        dock.Children.Add(Card(_activeConsoleBox, pad: 10));
        return dock;
    }

    // ==================================================================
    // SETTINGS PAGE (Full Mobile-to-PC Parity · Matches 62454.jpg)
    // ==================================================================
    private Control BuildSettingsPage()
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("230,*") };

        var cats = new (string Key, string Label, string Icon)[]
        {
            ("performance", "Performance", LauncherIcons.Chart),
            ("rendering", "Game Rendering", LauncherIcons.Game),
            ("appearance", "Appearance", LauncherIcons.Sliders),
            ("controls", "Controls", LauncherIcons.Joystick),
            ("storage", "Storage", LauncherIcons.Folder),
            ("about", "About", LauncherIcons.Info)
        };

        var catStack = new StackPanel { Spacing = 4 };
        var rightHost = new ContentControl();

        void RenderRightPanel()
        {
            var q = _settingsSearch.Trim();
            if (!string.IsNullOrEmpty(q))
            {
                rightHost.Content = new ScrollViewer { Content = BuildSettingsSearchResults(q) };
                return;
            }

            var panel = _settingsCategory switch
            {
                "rendering" => BuildSettingsRenderingPanel(),
                "appearance" => BuildSettingsAppearancePanel(),
                "controls" => BuildSettingsControlsPanel(),
                "storage" => BuildSettingsStoragePanel(),
                "about" => BuildSettingsAboutPanel(),
                _ => BuildSettingsPerformancePanel()
            };
            rightHost.Content = new ScrollViewer { Content = panel };
        }

        void RenderCategoryRail()
        {
            catStack.Children.Clear();
            foreach (var (key, label, icon) in cats)
            {
                bool selected = string.IsNullOrWhiteSpace(_settingsSearch) && _settingsCategory == key;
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
                btn.Click += (_, _) =>
                {
                    _settingsSearch = "";
                    _settingsCategory = k;
                    RebuildShell();
                };
                catStack.Children.Add(btn);
            }
        }

        // Left column: Search box (never calls RebuildShell on TextChanged -> keeps focus!) + Category list
        var leftDock = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 0, 14, 0) };

        var searchBox = StyledTextBox(_settingsSearch, "Search settings...");
        searchBox.Margin = new Thickness(0, 0, 0, 10);
        searchBox.TextChanged += (_, _) =>
        {
            _settingsSearch = searchBox.Text ?? "";
            RenderCategoryRail();
            RenderRightPanel();
        };
        DockPanel.SetDock(searchBox, Dock.Top);
        leftDock.Children.Add(searchBox);

        RenderCategoryRail();
        RenderRightPanel();

        leftDock.Children.Add(Card(new ScrollViewer { Content = catStack }, pad: 10));
        Grid.SetColumn(leftDock, 0);
        grid.Children.Add(leftDock);

        Grid.SetColumn(rightHost, 1);
        grid.Children.Add(rightHost);

        return grid;
    }

    private Control BuildSettingsSearchResults(string query)
    {
        var entries = new (string Title, string Detail, string Category, string CategoryLabel)[]
        {
            ("Performance Profile", "Power Saving, Balanced, High, Max, Ultra Performance, Custom CPU/GC/Cores", "performance", "Performance"),
            ("Game Effects & Speed (PerfConfig.json)", "Particle Limit, Lighting Smoothness, World Layer Cache, all 34 engine flags", "performance", "Performance"),
            (".NET Heap Limit & Memory Reclamation", "Configure DOTNET_GCHeapHardLimit and GC memory conservation", "performance", "Performance"),
            ("CPU Core Affinity & Process Priority", "Pin game threads to specific CPU cores and set process priority", "performance", "Performance"),
            ("Faster Mod Loading & Skip Eager JIT", "Speed up mod compilation and startup time", "performance", "Performance"),
            ("Export / Import Settings Preset", "Save or restore launcher and performance settings as JSON", "performance", "Performance"),
            ("Game Frame Rate Cap", "60 FPS, 120 FPS, or Unlimited frame cap", "rendering", "Game Rendering"),
            ("FNA3D Graphics Driver", "Auto, D3D11, OpenGL, or Vulkan (SDL_GPU) backend", "rendering", "Game Rendering"),
            ("Display Upscale Filter & Custom Resolution", "Smooth, Crisp Nearest, CAS Sharpen, High-DPI, custom window width/height", "rendering", "Game Rendering"),
            ("Rendering Diagnostics & Low-Precision Shaders", "Enable phase frame-time diagnostics and shader options", "rendering", "Game Rendering"),
            ("Theme Mode & Skin Style", "Dark / Light mode · tModLoader Blue, Forest, Liquid Glass", "appearance", "Appearance"),
            ("Custom Background Wallpaper & Font", "Solid color, Forest backdrop, custom wallpaper image, font & corner radius", "appearance", "Appearance"),
            ("Keyboard Scancodes, Gamepads & Launch Arguments", "FNA keyboard scancodes, gamepad count, -nosteam, -skipselect, extra args", "controls", "Controls"),
            ("Built-in Compatibility Patches", "Toggle mobile-base, mobile-perf, mobile-hosting, sampleMs, console key", "controls", "Controls"),
            ("Paths, Cache Cleanup & Safe Settings Reset", "Open folders, clear download cache, backup saves, reset config.json", "storage", "Storage"),
            ("About tML-Pocket-PC & Diagnostics", "Version info, runtime status, GitHub releases, Discord community", "about", "About")
        };

        var matches = entries.Where(e =>
            e.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            e.Detail.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            e.CategoryLabel.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();

        var stack = new StackPanel { Spacing = 10 };
        stack.Children.Add(new TextBlock { Text = $"Search results for \"{query}\" ({matches.Count})", FontSize = 16, FontWeight = FontWeight.Bold, Foreground = _p.Ink });

        if (matches.Count == 0)
        {
            stack.Children.Add(Card(new TextBlock { Text = "No matching settings found.", Foreground = _p.Muted }, pad: 18));
            return stack;
        }

        foreach (var item in matches)
        {
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            row.Children.Add(new StackPanel
            {
                Spacing = 3,
                Children =
                {
                    new TextBlock { Text = item.Title, FontSize = 14, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                    new TextBlock { Text = item.Detail, FontSize = 12, Foreground = _p.Muted, TextWrapping = TextWrapping.Wrap }
                }
            });
            var catKey = item.Category;
            var openBtn = PillButton($"Open {item.CategoryLabel}", LauncherIcons.ChevronRight, false, () =>
            {
                _settingsSearch = "";
                _settingsCategory = catKey;
                RebuildShell();
            });
            Grid.SetColumn(openBtn, 1);
            row.Children.Add(openBtn);
            stack.Children.Add(Card(row, pad: 14));
        }
        return stack;
    }

    // ------------------------------------------------------------------
    // 1. PERFORMANCE (Profile + Engine Effects & Speed + RAM/GC + Presets + Device Specs)
    // ------------------------------------------------------------------
    private Control BuildSettingsPerformancePanel()
    {
        var profiles = new (string Id, string Title, string Tag, string Desc, int FpsDots, int EffDots, int HeatDots)[]
        {
            ("power-saving", "Power Saving", "Cool", "Lowest CPU load, weak-PC fast paths, gentle GC compaction", 2, 4, 1),
            ("balanced", "Balanced", "Default", "Smooth play, steady frame pacing & low-latency GC", 3, 3, 2),
            ("high", "High", "Fast", "Above-Normal priority & large Gen0 for heavy modpacks", 4, 2, 2),
            ("max", "Max", "Peak", "High CPU priority & maximum Gen0 for boss fights", 4, 1, 3),
            ("ultra", "Ultra Performance", "Extreme", "High priority + max Gen0 + full Rust perf-core SIMD", 4, 1, 4)
        };

        bool isCustom = _cfg.PerfProfile == "custom";
        var activeMeta = profiles.FirstOrDefault(x => x.Id == _cfg.PerfProfile);
        if (string.IsNullOrEmpty(activeMeta.Id)) activeMeta = profiles[1];

        string effCpu = _cfg.EffectiveCpu();
        string effGc = _cfg.EffectiveGc();
        string effThermal = _cfg.EffectiveThermal();

        var headerGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 0, 0, 12) };
        headerGrid.Children.Add(new StackPanel
        {
            Spacing = 4,
            Children =
            {
                new TextBlock { Text = "Performance Profile", FontSize = 18, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                new TextBlock { Text = isCustom ? "Active: Custom Performance" : "Recommended: Balanced (or Ultra on Desktop PC)", FontSize = 13, Foreground = _p.Muted }
            }
        });
        var autoBtn = PillButton("Auto", null, false, () => ApplyPerformanceProfile("balanced"));
        autoBtn.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(autoBtn, 1);
        headerGrid.Children.Add(autoBtn);

        // 4 cards on row 1 + Ultra Performance on row 2 (exact match to 62454.jpg)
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

        // Dot meters bar + Engine details toggle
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
        var detailBtn = PillButton(_perfDetailsExpanded ? "Hide policy details" : "Engine details", null, false, () =>
        {
            _perfDetailsExpanded = !_perfDetailsExpanded;
            RebuildShell();
        });
        Grid.SetColumn(detailBtn, 1);
        meterGrid.Children.Add(detailBtn);
        var meterCard = Card(meterGrid, pad: 12, bg: _p.SurfaceAlt);

        var perfCardStack = new StackPanel
        {
            Spacing = 10,
            Children = { headerGrid, row1, row2, meterCard }
        };

        if (_perfDetailsExpanded)
        {
            perfCardStack.Children.Add(Card(new StackPanel
            {
                Spacing = 5,
                Children =
                {
                    new TextBlock { Text = $"• CPU Priority & Scheduling: {effCpu} ({(_cfg.GameCoresMode == "custom" ? $"Pinned cores: {_cfg.CustomCoresCsv}" : _cfg.GameCoresMode)})", FontSize = 12, Foreground = _p.Ink },
                    new TextBlock { Text = $"• .NET GC Budget: {effGc} (Memory Mode: {_cfg.ManagedMemoryMode}, Heap Limit: {(_cfg.ManagedHeapLimitMiB > 0 ? $"{_cfg.ManagedHeapLimitMiB / 1024} GB" : "Auto")})", FontSize = 12, Foreground = _p.Ink },
                    new TextBlock { Text = $"• Thermal / Step-Down Policy: {effThermal} (PerfConfig ThermalStepDownMode={_perf.ThermalStepDownMode})", FontSize = 12, Foreground = _p.Ink },
                    new TextBlock { Text = $"• Native Rust perf-core: {(IsNativePerfReady ? "Active (SIMD light blur + world kernels)" : "Managed fallback")}", FontSize = 12, Foreground = _p.Ink }
                }
            }, pad: 12, bg: _p.SurfaceAlt));
        }

        // Summary line + Custom Performance button
        var footerGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 4, 0, 0) };
        footerGrid.Children.Add(new TextBlock
        {
            Text = $"CPU {effCpu} · Cores {_cfg.GameCoresMode} · GC {effGc} · Dust {_perf.MaxActiveDustBudget}",
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            Foreground = _p.Ink,
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap
        });
        var customBtn = PillButton(_perfCustomExpanded ? "Hide Custom" : "Custom Performance", null, false, () =>
        {
            _perfCustomExpanded = !_perfCustomExpanded;
            RebuildShell();
        });
        Grid.SetColumn(customBtn, 1);
        footerGrid.Children.Add(customBtn);
        perfCardStack.Children.Add(footerGrid);

        if (_perfCustomExpanded)
        {
            perfCardStack.Children.Add(DividerLine());
            perfCardStack.Children.Add(ChipsGroup("CPU Scheduling & Priority", "Controls Windows/Linux process priority class for the game host.",
                [("balanced", "System default"), ("high", "Above Normal"), ("max", "High Priority"), ("ultra", "Extreme Boost")],
                effCpu, v => { _cfg.ApplyCustomDimension("cpu", v); _cfg.Save(); RebuildShell(); }));

            perfCardStack.Children.Add(ChipsGroup(".NET GC Budget", "Adjusts CoreCLR managed-heap low-latency and Gen0 policy.",
                [("power-saving", "Gentle compaction"), ("balanced", "Low latency"), ("high", "Large Gen0"), ("max", "Maximum Gen0"), ("ultra", "Extreme Gen0")],
                effGc, v =>
                {
                    _cfg.ApplyCustomDimension("gc", v);
                    _perf.GcSustainedLowLatency = v != "power-saving";
                    _cfg.Save(); _perf.Save(_cfg.DataRoot);
                    RebuildShell();
                }));

            perfCardStack.Children.Add(ChipsGroup("Game Thread CPU Cores", "Pin tModLoader to specific physical/logical CPU cores.",
                [("profile", "Follow profile"), ("system", "System scheduling"), ("custom", "Custom cores")],
                _cfg.GameCoresMode, v =>
                {
                    _cfg.GameCoresMode = v;
                    if (v == "custom" && string.IsNullOrWhiteSpace(_cfg.CustomCoresCsv))
                        _cfg.CustomCoresCsv = string.Join(",", Enumerable.Range(0, Math.Min(Environment.ProcessorCount, 16)));
                    _cfg.Save(); RebuildShell();
                }));

            if (_cfg.GameCoresMode == "custom")
            {
                int cpuCount = Math.Min(Environment.ProcessorCount, 32);
                var selectedSet = (_cfg.CustomCoresCsv ?? "")
                    .Split(',', StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => int.TryParse(s.Trim(), out int n) ? n : -1)
                    .Where(n => n >= 0 && n < cpuCount)
                    .ToHashSet();
                if (selectedSet.Count == 0)
                    for (int i = 0; i < cpuCount; i++) selectedSet.Add(i);

                var coreWrap = new WrapPanel { Orientation = Orientation.Horizontal };
                for (int c = 0; c < cpuCount; c++)
                {
                    int coreId = c;
                    bool on = selectedSet.Contains(coreId);
                    var chip = FilterChip($"CPU {coreId}", on, () =>
                    {
                        if (selectedSet.Contains(coreId) && selectedSet.Count > 1) selectedSet.Remove(coreId);
                        else selectedSet.Add(coreId);
                        _cfg.CustomCoresCsv = string.Join(",", selectedSet.OrderBy(x => x));
                        _cfg.Save(); RebuildShell();
                    });
                    chip.Margin = new Thickness(0, 0, 6, 6);
                    coreWrap.Children.Add(chip);
                }
                perfCardStack.Children.Add(coreWrap);
            }
        }

        // Card 2: Game Effects & Speed (PerfConfig.json — exact match to buildEngineEffectsPanel)
        var effectsCard = BuildEngineEffectsCard();

        // Card 3: Game & Runtime (RAM, Heap Limit, Mod Loading, Presets, Device Specs)
        var runtimeCard = BuildRuntimeMemoryCard();

        return new StackPanel
        {
            Spacing = 12,
            Children =
            {
                Card(perfCardStack, pad: 18),
                effectsCard,
                runtimeCard
            }
        };
    }

    private Border BuildEngineEffectsCard()
    {
        var stack = new StackPanel { Spacing = 10 };

        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        header.Children.Add(new StackPanel
        {
            Spacing = 3,
            Children =
            {
                new TextBlock { Text = "Game Effects & Speed (PerfConfig.json)", FontSize = 17, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                new TextBlock
                {
                    Text = $"Particles {_perf.MaxActiveDustBudget} · Lighting {LightLabel(_perf.LightingUpdateBudget)} · World Cache {RtLabel(_perf.RenderTargetCadence)} · Cooling {_perf.ThermalStepDownMode}",
                    FontSize = 12,
                    Foreground = _p.Muted
                }
            }
        });
        var masterSw = new ToggleSwitch { IsChecked = _cfg.EngineEffectsEnabled, OnContent = "On", OffContent = "Off", VerticalAlignment = VerticalAlignment.Center };
        masterSw.IsCheckedChanged += (_, _) =>
        {
            _cfg.EngineEffectsEnabled = masterSw.IsChecked == true;
            _patchSettings.EnableMobilePerf = _cfg.EngineEffectsEnabled;
            _cfg.Save(); _patchSettings.Save(_cfg.DataRoot);
            RebuildShell();
        };
        Grid.SetColumn(masterSw, 1);
        header.Children.Add(masterSw);
        stack.Children.Add(header);

        // 5 Tier Preset Chips
        stack.Children.Add(ChipsGroup("Engine Effects Preset", "Tunes in-game particles, lighting cadence, culling, memory pools, and modpack hot-path fixes.",
            [("low", "Low-End"), ("mid", "Mid-End"), ("high", "High-End"), ("flagship", "Flagship"), ("ultra", "Ultra")],
            _cfg.EngineEffectsTier, tier =>
            {
                _cfg.EngineEffectsEnabled = true;
                _cfg.EngineEffectsTier = tier;
                _perf = PerfConfigModel.FromEffectsTier(tier);
                _cfg.Save(); _perf.Save(_cfg.DataRoot);
                RebuildShell();
            }));

        var toggleRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children =
            {
                PillButton(_effectsCustomExpanded ? "Hide 34 Custom Settings" : "Customize All 34 Settings", LauncherIcons.Sliders, false, () =>
                {
                    _effectsCustomExpanded = !_effectsCustomExpanded;
                    RebuildShell();
                }),
                PillButton("Restore Recommended", null, false, () =>
                {
                    _cfg.EngineEffectsTier = "high";
                    _perf = PerfConfigModel.FromEffectsTier("high");
                    _cfg.Save(); _perf.Save(_cfg.DataRoot);
                    RebuildShell();
                })
            }
        };
        stack.Children.Add(toggleRow);

        if (_effectsCustomExpanded)
        {
            stack.Children.Add(DividerLine());

            // Particle Limit chips + slider
            stack.Children.Add(ChipsGroup("Particle Limit (MaxActiveDustBudget)", "How many sparks, dust, and spell effects stay active at once.",
                [("250", "250"), ("600", "Low · 600"), ("1500", "1500"), ("2000", "Med · 2000"), ("3500", "High · 3500"), ("6000", "Max · 6000")],
                _perf.MaxActiveDustBudget.ToString(), v =>
                {
                    _perf.MaxActiveDustBudget = int.Parse(v);
                    _cfg.EngineEffectsTier = "custom";
                    _cfg.Save(); _perf.Save(_cfg.DataRoot);
                    RebuildShell();
                }));

            var dustLbl = new TextBlock { Text = $"Fine-tune Dust Cap: {_perf.MaxActiveDustBudget}", FontSize = 12, Foreground = _p.Muted };
            var dustSl = new Slider { Minimum = 100, Maximum = 6000, Value = Math.Clamp(_perf.MaxActiveDustBudget, 100, 6000) };
            dustSl.PropertyChanged += (_, e) =>
            {
                if (e.Property == Slider.ValueProperty)
                {
                    _perf.MaxActiveDustBudget = (int)dustSl.Value;
                    dustLbl.Text = $"Fine-tune Dust Cap: {_perf.MaxActiveDustBudget}";
                    _perf.Save(_cfg.DataRoot);
                }
            };
            stack.Children.Add(dustLbl);
            stack.Children.Add(dustSl);

            stack.Children.Add(ChipsGroup("Lighting Smoothness (LightingUpdateBudget)", "How often torches and glow update. Higher numbers give better FPS.",
                [("1", "1 · Smooth"), ("2", "2 · Fast"), ("3", "3 · Faster"), ("4", "4 · Fastest")],
                _perf.LightingUpdateBudget.ToString(), v =>
                {
                    _perf.LightingUpdateBudget = int.Parse(v);
                    _perf.Save(_cfg.DataRoot); RebuildShell();
                }));

            stack.Children.Add(ChipsGroup("Smart World Layer Cache (RenderTargetCadence)", "Skips rebuilding empty or unchanged tile, wall, and water layers.",
                [("0", "Off"), ("1", "Empty Skip"), ("2", "2x Balanced"), ("3", "3x Faster"), ("4", "4x Max")],
                _perf.RenderTargetCadence.ToString(), v =>
                {
                    _perf.RenderTargetCadence = int.Parse(v);
                    _perf.Save(_cfg.DataRoot); RebuildShell();
                }));

            stack.Children.Add(ChipsGroup("Cool Down When Hot (ThermalStepDownMode)", "Automatically trims dust/effects under heavy thermal pressure.",
                [("off", "Off"), ("light", "Mild"), ("on", "On")],
                _perf.ThermalStepDownMode, v =>
                {
                    _perf.ThermalStepDownMode = v;
                    _perf.ThermalAutoStepDown = v != "off";
                    _perf.Save(_cfg.DataRoot); RebuildShell();
                }));

            void AddHeader(string title) => stack.Children.Add(new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeight.Bold, Foreground = _p.Accent, Margin = new Thickness(0, 8, 0, 2) });
            void AddFlag(string title, string desc, bool val, Action<bool> set) =>
                stack.Children.Add(SettingToggleRow(title, desc, val, v => { set(v); _cfg.EngineEffectsTier = "custom"; _perf.Save(_cfg.DataRoot); }));

            AddHeader("Core Speed Boosts");
            AddFlag("Skip Off-Screen Dust", "Stops updating sparks and dust outside the viewport.", _perf.OffscreenDustCulling, v => _perf.OffscreenDustCulling = v);
            AddFlag("Skip Off-Screen Gore", "Skips gore physics outside the viewport.", _perf.OffscreenGoreCulling, v => _perf.OffscreenGoreCulling = v);
            AddFlag("Skip Off-Screen Visuals", "Skips drawing visual-only effects outside the screen.", _perf.OffscreenVisualDrawCulling, v => _perf.OffscreenVisualDrawCulling = v);
            AddFlag("Close Off-Screen Range (LowEndCullMargins)", "Tighter offscreen culling margins for less lag.", _perf.LowEndCullMargins, v => _perf.LowEndCullMargins = v);
            AddFlag("Faster Block Drawing (TileBatching)", "Batches tile & wall draw calls with no visual change.", _perf.TileBatching, v => _perf.TileBatching = v);
            AddFlag("SpriteBatch Fast Path", "Reduces per-sprite submission overhead.", _perf.SpriteBatchFastPath, v => _perf.SpriteBatchFastPath = v);
            AddFlag("Reduce Mini-Freezes (HotLoopPooling + Low-Latency GC)", "Pools hot-loop allocations to eliminate GC stutter spikes.", _perf.HotLoopPooling, v => { _perf.HotLoopPooling = v; _perf.GcSustainedLowLatency = v; });
            AddFlag("Faster Glow & Lighting (SimdLightBlur)", "Uses native Rust perf-core SIMD kernels for lighting.", _perf.SimdLightBlur, v => _perf.SimdLightBlur = v);
            AddFlag("Asset Lookup Cache", "Caches frequent mod & vanilla asset lookups.", _perf.AssetLookupCache, v => _perf.AssetLookupCache = v);
            AddFlag("Multi-Core Boost (BigLittleParallelTuning)", "Balances parallel world & lighting threads across CPU cores.", _perf.BigLittleParallelTuning, v => _perf.BigLittleParallelTuning = v);

            AddHeader("Memory & Asset Loading");
            AddFlag("Compact Memory & Pool Trimming", "Deduplicates bestiary entries and trims shared array pools.", _perf.CompactMemory, v => _perf.CompactMemory = v);
            AddFlag("Pool Asset Buffers", "Reuses large image/XNB decompression buffers to cut RAM spikes.", _perf.PoolAssetBuffers, v => _perf.PoolAssetBuffers = v);
            AddFlag("Lazy Music Decoding", "Streams modded music only when played to save RAM.", _perf.LazyMusic, v => _perf.LazyMusic = v);
            AddFlag("Trim Hook IL Memory", "Releases redundant MonoMod IL clone caches after mod load.", _perf.TrimHookMemory, v => _perf.TrimHookMemory = v);
            AddFlag("Lazy Texture Loading (Experimental)", "Defers loading mod textures until first drawn to save RAM/VRAM.", _perf.LazyTextures, v => _perf.LazyTextures = v);
            AddFlag("Background Vanilla Texture Preload", "Pre-decompresses nearby vanilla XNB textures in background.", _perf.BackgroundXnbPreload, v => _perf.BackgroundXnbPreload = v);

            AddHeader("Rendering, UI & Modpack Fixes");
            AddFlag("Heavy Modpack Optimizations (ModPackFixes)", "Targeted fixes for Calamity, Luminance, Calamity Overhaul, Fargo's Souls, and InnoVault.", _perf.ModPackFixes, v => _perf.ModPackFixes = v);
            AddFlag("Reuse & Cache UI Layer List", "Caches per-frame interface layer edits per tick.", _perf.InterfaceListPerTick, v => _perf.InterfaceListPerTick = v);
            AddFlag("Pre-frame World Sections", "Pre-frames nearby tile sections along camera movement.", _perf.PreframeSections, v => _perf.PreframeSections = v);

            AddHeader("High-FPS Optimizations (>60 FPS)");
            AddFlag("Spread Singleplayer World Update", "Amortizes world tile updates into half-tick intervals.", _perf.SpreadWorldUpdate, v => _perf.SpreadWorldUpdate = v);
            AddFlag("Background Light Blur", "Runs lighting blur passes on a background thread.", _perf.BlurLightInBackground, v => _perf.BlurLightInBackground = v);
            AddFlag("Replay Entity Draws Between Ticks", "Reuses unchanged entity vertices between simulation ticks.", _perf.ReplayEntityDraws, v => _perf.ReplayEntityDraws = v);
            AddFlag("Split Tick Updates (HighFPSSupport)", "Splits world updates into 4 sub-stages for smoother >60 FPS.", _perf.SplitTicks, v => _perf.SplitTicks = v);

            AddHeader("Multiplayer Optimizations");
            AddFlag("Block Client Ghost Spawns", "Blocks stray client-side NPC spawns when mining modded tiles.", _perf.BlockClientTileSpawns, v => _perf.BlockClientTileSpawns = v);
            AddFlag("Multiplayer Tile Streaming", "Streams upcoming map sections smoothly on clients.", _perf.TileStreaming, v => _perf.TileStreaming = v);
            AddFlag("Smooth Remote Players", "Blends server position corrections for other players.", _perf.SmoothOtherPlayers, v => _perf.SmoothOtherPlayers = v);
            AddFlag("Multiplayer Low-End Throttle (WeakPcMode)", "Throttles distant non-boss entity updates in multiplayer.", _perf.WeakPcMode, v => _perf.WeakPcMode = v);
            AddFlag("Hide Other Players' Attacks", "Skips drawing other players' friendly projectiles in coop.", _perf.HideOtherPlayersAttacks, v => _perf.HideOtherPlayersAttacks = v);
        }

        return Card(stack, pad: 18);
    }

    private Border BuildRuntimeMemoryCard()
    {
        var gcInfo = GC.GetGCMemoryInfo();
        long totalRamMiB = gcInfo.TotalAvailableMemoryBytes / (1024L * 1024L);
        int enabledMods = _mods.Count(m => m.Enabled);
        var specsLine = $"{RuntimeInformation.OSDescription} · {Environment.ProcessorCount} CPU threads · {totalRamMiB} MiB RAM · .NET {Environment.Version} · {enabledMods} active mods";

        var stack = new StackPanel
        {
            Spacing = 12,
            Children =
            {
                new TextBlock { Text = "Game, RAM & Runtime", FontSize = 17, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                ChipsGroup(".NET Memory Reclamation", "Controls how aggressively CoreCLR reclaims unused managed memory.",
                    [("default", "Default"), ("balanced", "Balanced"), ("aggressive", "Aggressive (Save RAM)")],
                    _cfg.ManagedMemoryMode, v => { _cfg.ManagedMemoryMode = v; _cfg.Save(); RebuildShell(); }),
                ChipsGroup(".NET Heap Limit (DOTNET_GCHeapHardLimit)", "Caps managed RAM usage for the game process (64-bit).",
                    [("0", "Auto"), ("2048", "2 GB"), ("3072", "3 GB"), ("4096", "4 GB"), ("6144", "6 GB"), ("8192", "8 GB"), ("12288", "12 GB"), ("16384", "16 GB")],
                    _cfg.ManagedHeapLimitMiB.ToString(), v => { _cfg.ManagedHeapLimitMiB = int.Parse(v); _cfg.Save(); RebuildShell(); }),
                SettingToggleRow("Faster Mod Loading (ModLoadFastPath)", "Accelerates mod compilation, parallel JIT, and asset loading to cut startup time.", _cfg.ModLoadFastPath, v => { _cfg.ModLoadFastPath = v; _cfg.Save(); }),
                SettingToggleRow("Skip Eager Mod JIT (Experimental)", "Defers full mod JIT compilation until methods run; reduces startup time & RAM.", _cfg.SkipEagerModJit, v => { _cfg.SkipEagerModJit = v; _cfg.Save(); }),
                DividerLine(),
                new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                    Children =
                    {
                        new StackPanel
                        {
                            Spacing = 2,
                            Children =
                            {
                                new TextBlock { Text = "Settings Preset", FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = _p.Ink },
                                new TextBlock { Text = "Export or import all performance, rendering, and launcher settings.", FontSize = 12, Foreground = _p.Muted }
                            }
                        },
                        new StackPanel
                        {
                            Orientation = Orientation.Horizontal,
                            Spacing = 8,
                            [Grid.ColumnProperty] = 1,
                            Children =
                            {
                                PillButton("Export Preset", LauncherIcons.Download, false, ExportSettingsPreset),
                                PillButton("Import Latest", LauncherIcons.Folder, false, ImportLatestSettingsPreset)
                            }
                        }
                    }
                },
                DividerLine(),
                new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                    Children =
                    {
                        new StackPanel
                        {
                            Spacing = 2,
                            Children =
                            {
                                new TextBlock { Text = "Device & Memory Info", FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = _p.Ink },
                                new TextBlock { Text = specsLine, FontSize = 12, Foreground = _p.Muted, TextWrapping = TextWrapping.Wrap }
                            }
                        },
                        new StackPanel
                        {
                            Orientation = Orientation.Horizontal,
                            Spacing = 8,
                            [Grid.ColumnProperty] = 1,
                            Children =
                            {
                                PillButton("Copy Specs", LauncherIcons.File, false, async () =>
                                {
                                    try
                                    {
                                        var cb = TopLevel.GetTopLevel(this)?.Clipboard;
                                        if (cb != null) await cb.SetTextAsync(specsLine);
                                        _statusMessage = "Copied PC specs to clipboard.";
                                        RebuildShell();
                                    }
                                    catch { }
                                })
                            }
                        }
                    }
                }
            }
        };
        return Card(stack, pad: 18);
    }

    private void ExportSettingsPreset()
    {
        try
        {
            var dir = Path.Combine(_cfg.DataRoot, "presets");
            Directory.CreateDirectory(dir);
            var file = Path.Combine(dir, $"preset-{DateTime.Now:yyyyMMdd-HHmmss}.json");
            var bundle = new SettingsPresetBundle
            {
                ExportedUtc = DateTime.UtcNow,
                Launcher = _cfg,
                PerfConfig = _perf,
                PatchSettings = _patchSettings
            };
            File.WriteAllText(file, JsonSerializer.Serialize(bundle, PresetJsonOpts));
            _statusMessage = $"Exported preset: {Path.GetFileName(file)}";
            OpenFolder(dir);
        }
        catch (Exception ex) { _statusMessage = $"Export failed: {ex.Message}"; }
        RebuildShell();
    }

    private void ImportLatestSettingsPreset()
    {
        try
        {
            var dir = Path.Combine(_cfg.DataRoot, "presets");
            if (!Directory.Exists(dir))
            {
                _statusMessage = "No presets folder found yet. Export a preset first.";
                RebuildShell();
                return;
            }
            var latest = Directory.GetFiles(dir, "*.json").OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
            if (latest == null)
            {
                _statusMessage = "No .json preset files found in presets/.";
                RebuildShell();
                return;
            }
            var bundle = JsonSerializer.Deserialize<SettingsPresetBundle>(File.ReadAllText(latest));
            if (bundle != null)
            {
                _perf = bundle.PerfConfig ?? _perf;
                _patchSettings = bundle.PatchSettings ?? _patchSettings;
                _cfg.PerfProfile = bundle.Launcher.PerfProfile;
                _cfg.EngineEffectsEnabled = bundle.Launcher.EngineEffectsEnabled;
                _cfg.EngineEffectsTier = bundle.Launcher.EngineEffectsTier;
                _cfg.Fna3dDriver = bundle.Launcher.Fna3dDriver;
                _cfg.GameFrameRateCap = bundle.Launcher.GameFrameRateCap;
                _cfg.WorldUpscaleFilter = bundle.Launcher.WorldUpscaleFilter;
                _cfg.ManagedMemoryMode = bundle.Launcher.ManagedMemoryMode;
                _cfg.ManagedHeapLimitMiB = bundle.Launcher.ManagedHeapLimitMiB;
                _cfg.Save();
                _perf.Save(_cfg.DataRoot);
                _patchSettings.Save(_cfg.DataRoot);
                _statusMessage = $"Imported preset: {Path.GetFileName(latest)}";
            }
        }
        catch (Exception ex) { _statusMessage = $"Import failed: {ex.Message}"; }
        RebuildShell();
    }

    private static string LightLabel(int v) => v switch { 1 => "Smooth", 2 => "Fast", 3 => "Faster", _ => "Fastest" };
    private static string RtLabel(int v) => v switch { 0 => "Off", 1 => "Empty Skip", 2 => "2x", 3 => "3x", _ => "4x Max" };

    // ------------------------------------------------------------------
    // 2. GAME RENDERING (Matches buildRendering in RustSettingsPacker.kt for Desktop FNA3D)
    // ------------------------------------------------------------------
    private Control BuildSettingsRenderingPanel()
    {
        var wBox = StyledTextBox(_cfg.CustomResolutionWidth.ToString(), "Width (e.g. 1920)", width: 120);
        var hBox = StyledTextBox(_cfg.CustomResolutionHeight.ToString(), "Height (e.g. 1080)", width: 120);

        var displayCard = Card(new StackPanel
        {
            Spacing = 12,
            Children =
            {
                new TextBlock { Text = "Display & Resolution", FontSize = 18, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                ChipsGroup("Game Frame Rate Cap (TML_GAME_FRAME_RATE_CAP)", "Raises rendering cap while keeping game logic synchronized.",
                    [("60", "60 FPS"), ("120", "120 FPS"), ("0", "Unlimited")],
                    _cfg.GameFrameRateCap.ToString(), v => { _cfg.GameFrameRateCap = int.Parse(v); _cfg.Save(); RebuildShell(); }),
                ChipsGroup("Display Upscale Filter", "Backbuffer scaling filter when window size differs from internal resolution.",
                    [("smooth", "Smooth (Linear)"), ("crisp", "Crisp (Nearest)"), ("cas", "CAS Sharpen")],
                    _cfg.WorldUpscaleFilter, v => { _cfg.WorldUpscaleFilter = v; _cfg.Save(); RebuildShell(); }),
                SettingToggleRow("Custom Startup Window Resolution", "Passes -width and -height to tModLoader on launch.", _cfg.CustomResolutionEnabled, v => { _cfg.CustomResolutionEnabled = v; _cfg.Save(); RebuildShell(); }),
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Children =
                    {
                        FilterChip("1280×720", _cfg.CustomResolutionEnabled && _cfg.CustomResolutionWidth == 1280 && _cfg.CustomResolutionHeight == 720, () => SetRes(1280, 720)),
                        FilterChip("1600×900", _cfg.CustomResolutionEnabled && _cfg.CustomResolutionWidth == 1600 && _cfg.CustomResolutionHeight == 900, () => SetRes(1600, 900)),
                        FilterChip("1920×1080", _cfg.CustomResolutionEnabled && _cfg.CustomResolutionWidth == 1920 && _cfg.CustomResolutionHeight == 1080, () => SetRes(1920, 1080)),
                        FilterChip("2560×1440", _cfg.CustomResolutionEnabled && _cfg.CustomResolutionWidth == 2560 && _cfg.CustomResolutionHeight == 1440, () => SetRes(2560, 1440))
                    }
                },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Children =
                    {
                        wBox,
                        new TextBlock { Text = "×", VerticalAlignment = VerticalAlignment.Center, Foreground = _p.Muted },
                        hBox,
                        PillButton("Apply Size", LauncherIcons.Check, false, () =>
                        {
                            if (int.TryParse(wBox.Text, out int w) && int.TryParse(hBox.Text, out int h) && w >= 640 && h >= 480)
                                SetRes(w, h);
                        })
                    }
                },
                SettingToggleRow("Enable High-DPI Rendering (FNA_GRAPHICS_ENABLE_HIGHDPI)", "Uses native display DPI scaling on 1440p / 4K monitors.", _cfg.EnableHighDpi, v => { _cfg.EnableHighDpi = v; _cfg.Save(); }),
                SettingToggleRow("Adaptive VSync / Late Swap Tear", "Sets FNA3D_ENABLE_LATESWAPTEAR=1 to reduce VSync frame-drop judder.", _cfg.EnableLateSwapTear, v => { _cfg.EnableLateSwapTear = v; _cfg.Save(); })
            }
        }, pad: 18);

        var driverCard = Card(new StackPanel
        {
            Spacing = 12,
            Children =
            {
                new TextBlock { Text = "FNA3D Graphics Driver & Engine", FontSize = 18, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                ChipsGroup("Rendering Mode (FNA3D_FORCE_DRIVER)", "Choose which desktop graphics API FNA3D uses. Leave on Auto if unsure.",
                    [("auto", "Auto (Default)"), ("D3D11", "Direct3D 11"), ("OpenGL", "OpenGL"), ("Vulkan", "Vulkan")],
                    _cfg.Fna3dDriver, v => { _cfg.Fna3dDriver = v; _cfg.Save(); RebuildShell(); }),
                SettingToggleRow("Low-Precision Shaders (Experimental)", "Sets FNA3D_SHADER_LOW_PRECISION=1 for lower GPU shader load.", _cfg.LowPrecisionShaders, v => { _cfg.LowPrecisionShaders = v; _cfg.Save(); }),
                SettingToggleRow("Force OpenGL Core Profile", "Sets FNA3D_OPENGL_FORCE_CORE_PROFILE=1 when using OpenGL.", _cfg.OpenGlCoreProfile, v => { _cfg.OpenGlCoreProfile = v; _cfg.Save(); }),
                SettingToggleRow("Rendering & Phase Frame-Time Diagnostics", "Logs detailed update/light/draw/fx/present phase timings in [MobilePerfStats].", _cfg.RenderDiagnostics, v => { _cfg.RenderDiagnostics = v; _cfg.Save(); }),
                DividerLine(),
                SettingToggleRow("TileBatching (Batched Tile Draw Calls)", "Groups adjacent tiles to reduce draw calls.", _perf.TileBatching, v => { _perf.TileBatching = v; _perf.Save(_cfg.DataRoot); }),
                SettingToggleRow("SpriteBatchFastPath", "Streamlines sprite vertex submission.", _perf.SpriteBatchFastPath, v => { _perf.SpriteBatchFastPath = v; _perf.Save(_cfg.DataRoot); }),
                SettingToggleRow("SimdLightBlur (Native Rust perf-core)", "Accelerates Terraria lighting blur with native SIMD.", _perf.SimdLightBlur, v => { _perf.SimdLightBlur = v; _perf.Save(_cfg.DataRoot); }),
                SettingToggleRow("OffscreenVisualDrawCulling", "Skips drawing purely visual effects outside the viewport.", _perf.OffscreenVisualDrawCulling, v => { _perf.OffscreenVisualDrawCulling = v; _perf.Save(_cfg.DataRoot); })
            }
        }, pad: 18);

        return new StackPanel { Spacing = 12, Children = { displayCard, driverCard } };
    }

    private void SetRes(int w, int h)
    {
        _cfg.CustomResolutionEnabled = true;
        _cfg.CustomResolutionWidth = w;
        _cfg.CustomResolutionHeight = h;
        _cfg.Save();
        RebuildShell();
    }

    // ------------------------------------------------------------------
    // 3. APPEARANCE (6 Skins, Font, Corner Radius, Custom Background Wallpaper)
    // ------------------------------------------------------------------
    private Control BuildSettingsAppearancePanel()
    {
        // Skin cards with color swatches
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
                Children = { Swatch(preview.Bg), Swatch(preview.Surface), Swatch(preview.Selected), Swatch(preview.Accent) }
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

        var appearanceCard = Card(new StackPanel
        {
            Spacing = 12,
            Children =
            {
                new TextBlock { Text = "Interface Appearance", FontSize = 18, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                new StackPanel
                {
                    Spacing = 6,
                    Children =
                    {
                        new TextBlock { Text = "Theme Mode", FontSize = 13, FontWeight = FontWeight.SemiBold, Foreground = _p.Ink },
                        new TextBlock { Text = "Switch between Dark and Light palettes across all skins.", FontSize = 11, Foreground = _p.Muted },
                        new StackPanel
                        {
                            Orientation = Orientation.Horizontal,
                            Spacing = 8,
                            Children =
                            {
                                PillButton("Dark", LauncherIcons.Moon, _cfg.DarkMode, () => ApplyTheme(_cfg.ThemeSkin, true)),
                                PillButton("Light", LauncherIcons.Sun, !_cfg.DarkMode, () => ApplyTheme(_cfg.ThemeSkin, false))
                            }
                        }
                    }
                },
                skinGrid,
                ChipsGroup("Launcher Font", "Select the typography used across the launcher.",
                    [("system", "System / Inter"), ("mono", "Monospace (Consolas)"), ("serif", "Serif")],
                    _cfg.LauncherFont, v => { _cfg.LauncherFont = v; _cfg.Save(); RebuildShell(); }),
                ChipsGroup("Card Corner Style", "Choose panel rounding style.",
                    [("compact", "Compact (8px)"), ("standard", "Standard"), ("rounded", "Rounded (20px)")],
                    _cfg.CornerStyle, v => { _cfg.CornerStyle = v; _cfg.Save(); RebuildShell(); })
            }
        }, pad: 18);

        // Custom Background Wallpaper card
        var bgPathBox = StyledTextBox(_cfg.CustomBackgroundPath, @"Path to PNG/JPG wallpaper (e.g. C:\Users\...\wall.png)");
        var opLbl = new TextBlock { Text = $"Background Opacity: {_cfg.BackgroundOpacity}%", FontSize = 12, Foreground = _p.Muted };
        var opSl = new Slider { Minimum = 5, Maximum = 70, Value = Math.Clamp(_cfg.BackgroundOpacity, 5, 70) };
        opSl.PropertyChanged += (_, e) =>
        {
            if (e.Property == Slider.ValueProperty)
            {
                _cfg.BackgroundOpacity = (int)opSl.Value;
                opLbl.Text = $"Background Opacity: {_cfg.BackgroundOpacity}%";
                _cfg.Save();
            }
        };

        var bgCard = Card(new StackPanel
        {
            Spacing = 10,
            Children =
            {
                new TextBlock { Text = "Custom Background", FontSize = 17, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                ChipsGroup("Background Style", "Use solid theme colors, the official Terraria Forest backdrop, or your own image.",
                    [("solid", "Solid Color"), ("forest", "Forest Backdrop"), ("custom", "Custom Image")],
                    _cfg.BackgroundStyle, v => { _cfg.BackgroundStyle = v; _cfg.Save(); RebuildShell(); }),
                bgPathBox,
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Children =
                    {
                        PillButton("Apply Wallpaper", LauncherIcons.Check, true, () =>
                        {
                            _cfg.CustomBackgroundPath = bgPathBox.Text?.Trim() ?? "";
                            if (!string.IsNullOrWhiteSpace(_cfg.CustomBackgroundPath))
                                _cfg.BackgroundStyle = "custom";
                            _cfg.Save();
                            RebuildShell();
                        }),
                        PillButton("Clear Wallpaper", null, false, () =>
                        {
                            _cfg.BackgroundStyle = "solid";
                            _cfg.CustomBackgroundPath = "";
                            _cfg.Save();
                            RebuildShell();
                        })
                    }
                },
                opLbl,
                opSl
            }
        }, pad: 18);

        return new StackPanel { Spacing = 12, Children = { appearanceCard, bgCard } };
    }

    // ------------------------------------------------------------------
    // 4. CONTROLS & BUILT-IN PATCHES (Matches buildControlsAndPatches for Desktop)
    // ------------------------------------------------------------------
    private Control BuildSettingsControlsPanel()
    {
        var argsBox = StyledTextBox(_cfg.ExtraArgs, "Extra tModLoader arguments (e.g. -gldevice:OpenGL -server)");
        argsBox.TextChanged += (_, _) => { _cfg.ExtraArgs = argsBox.Text?.Trim() ?? ""; _cfg.Save(); };

        var inputCard = Card(new StackPanel
        {
            Spacing = 10,
            Children =
            {
                new TextBlock { Text = "Input & Launch Options", FontSize = 18, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                new TextBlock { Text = "Desktop PC uses native keyboard, mouse, and SDL2 gamepad input directly.", FontSize = 12, Foreground = _p.Muted },
                SettingToggleRow("Keyboard Scancodes Mode (FNA_KEYBOARD_USE_SCANCODES)", "Maps physical key positions regardless of OS keyboard layout.", _cfg.KeyboardUseScancodes, v => { _cfg.KeyboardUseScancodes = v; _cfg.Save(); }),
                ChipsGroup("Max Gamepad Slots (FNA_GAMEPAD_NUM_GAMEPADS)", "Allow more than 4 simultaneous controllers via SDL2.",
                    [("4", "4 Controllers (Default)"), ("8", "8 Controllers")],
                    _cfg.MaxGamepads.ToString(), v => { _cfg.MaxGamepads = int.Parse(v); _cfg.Save(); RebuildShell(); }),
                SettingToggleRow("Standalone Launch (No Steam Client Required)", "Bypasses Steam InstallVerifier & SocialAPI just like mobile tML-Pocket-Launcher so you never have to open Steam.", _cfg.LaunchNoSteam, v => { _cfg.LaunchNoSteam = v; _cfg.Save(); }),
                SettingToggleRow("Skip Menu Selection (-skipselect)", "Skips character/world selection when combined with world args.", _cfg.LaunchSkipSelect, v => { _cfg.LaunchSkipSelect = v; _cfg.Save(); }),
                SettingToggleRow("Auto-Backup Saves Before Launch", "Creates a timestamped .zip backup of Worlds & Players every time you launch.", _cfg.AutoBackupBeforeLaunch, v => { _cfg.AutoBackupBeforeLaunch = v; _cfg.Save(); }),
                new TextBlock { Text = "Extra Launch Arguments:", FontSize = 12, Foreground = _p.Muted },
                argsBox
            }
        }, pad: 18);

        var patchesCard = Card(new StackPanel
        {
            Spacing = 10,
            Children =
            {
                new TextBlock { Text = "Built-in Game Patches", FontSize = 17, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                SettingToggleRow("mobile-base: Startup Platform & Path Logging", "Logs resolved assembly and save paths on startup.", _patchSettings.LogPlatform, v => { _patchSettings.LogPlatform = v; _patchSettings.Save(_cfg.DataRoot); }),
                SettingToggleRow("mobile-perf: Performance Optimization Suite", "Loads PerfPatchManager + Rust perf-core kernels.", _patchSettings.EnableMobilePerf, v => { _patchSettings.EnableMobilePerf = v; _cfg.EngineEffectsEnabled = v; _patchSettings.Save(_cfg.DataRoot); _cfg.Save(); }),
                SettingToggleRow("mobile-hosting: Lightweight Hosting (Experimental)", "Saves memory when hosting multiplayer rooms.", _patchSettings.EnableLightweightHosting, v => { _patchSettings.EnableLightweightHosting = v; _patchSettings.Save(_cfg.DataRoot); }),
                ChipsGroup("mobile-console: Simulated ReadKey", "Default key returned if a console prompt is hit.",
                    [("Enter", "Enter"), ("Space", "Space"), ("Escape", "Escape")],
                    _patchSettings.ConsoleReadKey, v => { _patchSettings.ConsoleReadKey = v; _patchSettings.Save(_cfg.DataRoot); RebuildShell(); }),
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Children =
                    {
                        PillButton("Open ModConfig JSON Editor", LauncherIcons.Wrench, true, () => Navigate("tools", "patches"))
                    }
                }
            }
        }, pad: 18);

        return new StackPanel { Spacing = 12, Children = { inputCard, patchesCard } };
    }

    // ------------------------------------------------------------------
    // 5. STORAGE (Paths, Quick Folders, Cache Cleanup, Safe Config Reset)
    // ------------------------------------------------------------------
    private Control BuildSettingsStoragePanel()
    {
        var tmlBox = StyledTextBox(_cfg.TmodLoaderPath, "Path to tModLoader.dll");
        var contentBox = StyledTextBox(_cfg.TerrariaContentPath, "Path to Terraria/Content");
        var dataBox = StyledTextBox(_cfg.DataRoot, "Profile DataRoot directory");

        long cacheBytes = ComputeDirectorySize(Path.Combine(_cfg.DataRoot, "cache"))
                        + ComputeDirectorySize(Path.Combine(_cfg.DataRoot, "tools", "ws-staging"));
        string cacheSizeText = $"{cacheBytes / (1024.0 * 1024.0):F1} MB";

        var pathsCard = Card(new StackPanel
        {
            Spacing = 10,
            Children =
            {
                new TextBlock { Text = "Game & User Data Directories", FontSize = 18, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                new TextBlock { Text = "tModLoader.dll:", FontSize = 12, Foreground = _p.Muted },
                tmlBox,
                new TextBlock { Text = "Terraria/Content:", FontSize = 12, Foreground = _p.Muted },
                contentBox,
                new TextBlock { Text = "Active Profile DataRoot:", FontSize = 12, Foreground = _p.Muted },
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
                        PillButton("Auto-Detect Steam / GOG", LauncherIcons.Search, false, () =>
                        {
                            _cfg.TmodLoaderPath = LauncherConfig.DetectTmodLoader() ?? _cfg.TmodLoaderPath;
                            _cfg.TerrariaContentPath = LauncherConfig.DetectTerrariaContent() ?? _cfg.TerrariaContentPath;
                            _cfg.Save();
                            _statusMessage = "Auto-detection complete.";
                            RebuildShell();
                        })
                    }
                }
            }
        }, pad: 18);

        var foldersWrap = new WrapPanel { Orientation = Orientation.Horizontal };
        void AddFolderBtn(string label, string path)
        {
            var b = PillButton(label, LauncherIcons.Folder, false, () => OpenFolder(path));
            b.Margin = new Thickness(0, 0, 8, 8);
            foldersWrap.Children.Add(b);
        }
        AddFolderBtn("Data Root", _cfg.DataRoot);
        AddFolderBtn("Mods", ModManager.GetModsDir(_cfg.DataRoot));
        AddFolderBtn("Worlds", SaveLibraryManager.GetWorldsDir(_cfg.DataRoot));
        AddFolderBtn("Players", SaveLibraryManager.GetPlayersDir(_cfg.DataRoot));
        AddFolderBtn("ModConfigs", Path.Combine(_cfg.DataRoot, "ModConfigs"));
        AddFolderBtn("Benchmarks", BenchmarkLogger.GetBenchmarksDir(_cfg.DataRoot));
        AddFolderBtn("Backups", SaveLibraryManager.GetBackupsDir(_cfg.DataRoot));

        var maintenanceCard = Card(new StackPanel
        {
            Spacing = 12,
            Children =
            {
                new TextBlock { Text = "Quick Folders & Maintenance", FontSize = 17, FontWeight = FontWeight.Bold, Foreground = _p.Ink },
                foldersWrap,
                DividerLine(),
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Children =
                    {
                        PillButton("Backup Saves (.zip)", LauncherIcons.Download, true, () =>
                        {
                            try
                            {
                                var zip = SaveLibraryManager.BackupSavesToZip(_cfg.DataRoot, _activeProfile);
                                _statusMessage = $"Backup created: {Path.GetFileName(zip)}";
                            }
                            catch (Exception ex) { _statusMessage = $"Backup failed: {ex.Message}"; }
                            RebuildShell();
                        }),
                        PillButton($"Clear Cache ({cacheSizeText})", null, false, ClearLauncherCache),
                        PillButton("Reset Game Configs", null, false, ResetGameSettingsSafely),
                        PillButton("Reset PerfConfig", null, false, () =>
                        {
                            _perf = PerfConfigModel.FromEffectsTier("high");
                            _perf.Save(_cfg.DataRoot);
                            _statusMessage = "Reset PerfConfig.json to recommended defaults.";
                            RebuildShell();
                        })
                    }
                },
                new TextBlock { Text = _statusMessage, FontSize = 12, Foreground = _p.Accent }
            }
        }, pad: 18);

        return new StackPanel { Spacing = 12, Children = { pathsCard, maintenanceCard } };
    }

    private void ClearLauncherCache()
    {
        try
        {
            foreach (var dir in new[] { Path.Combine(_cfg.DataRoot, "cache"), Path.Combine(_cfg.DataRoot, "tools", "ws-staging") })
            {
                if (Directory.Exists(dir))
                {
                    Directory.Delete(dir, recursive: true);
                    Directory.CreateDirectory(dir);
                }
            }
            _statusMessage = "Cleared temporary download and staging cache.";
        }
        catch (Exception ex) { _statusMessage = $"Cache clear warning: {ex.Message}"; }
        RebuildShell();
    }

    private void ResetGameSettingsSafely()
    {
        try
        {
            var backupDir = Path.Combine(_cfg.DataRoot, "userdata", "ConfigBackups", DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            int moved = 0;
            foreach (var name in new[] { "config.json", "input profiles.json", "favorites.json" })
            {
                var src = Path.Combine(_cfg.DataRoot, name);
                if (File.Exists(src))
                {
                    Directory.CreateDirectory(backupDir);
                    File.Move(src, Path.Combine(backupDir, name), overwrite: true);
                    moved++;
                }
            }
            _statusMessage = moved > 0
                ? $"Moved {moved} game config file(s) to userdata/ConfigBackups."
                : "No game config files found to reset.";
        }
        catch (Exception ex) { _statusMessage = $"Reset failed: {ex.Message}"; }
        RebuildShell();
    }

    private static long ComputeDirectorySize(string dir)
    {
        if (!Directory.Exists(dir)) return 0;
        long total = 0;
        try
        {
            foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
                try { total += new FileInfo(f).Length; } catch { }
        }
        catch { }
        return total;
    }

    // ------------------------------------------------------------------
    // 6. ABOUT
    // ------------------------------------------------------------------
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
                new TextBlock { Text = "Version 0.8.0 · Desktop Port of tML-Pocket-Launcher", FontSize = 13, Foreground = _p.Muted }
            }
        });

        return Card(new StackPanel
        {
            Spacing = 12,
            Children =
            {
                header,
                DividerLine(),
                new TextBlock { Text = $"Runtime: .NET {Environment.Version} ({RuntimeInformation.OSDescription})", FontSize = 13, Foreground = _p.Ink },
                new TextBlock { Text = $"CPU Threads: {Environment.ProcessorCount}", FontSize = 13, Foreground = _p.Ink },
                new TextBlock { Text = $"Rust perf-core: {(IsNativePerfReady ? "Available (Native SIMD)" : "Managed Fallback")}", FontSize = 13, Foreground = _p.Ink },
                new TextBlock { Text = $"Stores Daemon: {(File.Exists(FindStoresExe()) ? "Bundled (SteamKit2 / GOG)" : "Not found")}", FontSize = 13, Foreground = _p.Ink },
                DividerLine(),
                new WrapPanel
                {
                    Orientation = Orientation.Horizontal,
                    Children =
                    {
                        MarginWrap(PillButton("Check Releases", LauncherIcons.Download, true, () => OpenUrl("https://github.com/KinglessCrown/tML-Pocket-PC/releases"))),
                        MarginWrap(PillButton("PC Port GitHub", LauncherIcons.Info, false, () => OpenUrl("https://github.com/KinglessCrown/tML-Pocket-PC"))),
                        MarginWrap(PillButton("Upstream tML-Pocket", LauncherIcons.Info, false, () => OpenUrl("https://github.com/FireworkSky/tML-Pocket-Launcher"))),
                        MarginWrap(PillButton("Open Console", LauncherIcons.File, false, () => Navigate("tools", "console")))
                    }
                }
            }
        }, pad: 18);
    }

    private static Control MarginWrap(Control c)
    {
        c.Margin = new Thickness(0, 0, 8, 8);
        return c;
    }

    // ------------------------------------------------------------------
    // SHARED SETTINGS WIDGETS
    // ------------------------------------------------------------------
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
        _cfg.PerfCustomCpu = profileId is "high" or "max" or "ultra" ? profileId : "balanced";
        _cfg.PerfCustomGc = profileId;
        _cfg.PerfCustomThermal = profileId;
        _cfg.EngineEffectsTier = profileId switch
        {
            "power-saving" => "low",
            "balanced" => "mid",
            "high" => "high",
            "max" => "flagship",
            _ => "ultra"
        };
        _cfg.EngineEffectsEnabled = true;
        _patchSettings.EnableMobilePerf = true;
        _cfg.Save();
        _patchSettings.Save(_cfg.DataRoot);
        _perf = PerfConfigModel.FromEffectsTier(_cfg.EngineEffectsTier);
        _perf.Save(_cfg.DataRoot);
        _statusMessage = $"Applied '{profileId}' performance profile.";
        RebuildShell();
    }

    private StackPanel ChipsGroup(string title, string detail, (string Key, string Label)[] options, string currentKey, Action<string> onSelect)
    {
        var wrap = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var (key, label) in options)
        {
            var k = key;
            var chip = FilterChip(label, string.Equals(key, currentKey, StringComparison.OrdinalIgnoreCase), () => onSelect(k));
            chip.Margin = new Thickness(0, 0, 8, 6);
            wrap.Children.Add(chip);
        }
        return new StackPanel
        {
            Spacing = 6,
            Children =
            {
                new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeight.SemiBold, Foreground = _p.Ink },
                new TextBlock { Text = detail, FontSize = 11, Foreground = _p.Muted, TextWrapping = TextWrapping.Wrap },
                wrap
            }
        };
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

    private Grid SettingToggleRow(string label, string detail, bool value, Action<bool> onChanged)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 3) };
        var textStack = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        textStack.Children.Add(new TextBlock { Text = label, FontSize = 13, FontWeight = FontWeight.Medium, Foreground = _p.Ink, TextWrapping = TextWrapping.Wrap });
        if (!string.IsNullOrWhiteSpace(detail))
            textStack.Children.Add(new TextBlock { Text = detail, FontSize = 11, Foreground = _p.Muted, TextWrapping = TextWrapping.Wrap });
        row.Children.Add(textStack);

        var sw = new ToggleSwitch { IsChecked = value, OnContent = "", OffContent = "", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
        sw.IsCheckedChanged += (_, _) => onChanged(sw.IsChecked == true);
        Grid.SetColumn(sw, 1);
        row.Children.Add(sw);
        return row;
    }
}
