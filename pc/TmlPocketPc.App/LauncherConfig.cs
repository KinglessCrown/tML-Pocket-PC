using System.Text.Json;

namespace TmlPocketPc.App;

public sealed class LauncherConfig
{
    public string TmodLoaderPath { get; set; } = "";
    public string TerrariaContentPath { get; set; } = "";
    public string DataRoot { get; set; } = DefaultDataRoot();
    public string ExtraArgs { get; set; } = "";
    public string PerfProfile { get; set; } = "balanced";
    public string ThemeSkin { get; set; } = "tml";
    public bool DarkMode { get; set; } = true;

    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    public static string DefaultDataRoot()
    {
        if (OperatingSystem.IsWindows())
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "tML-Pocket-PC");
        var xdg = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
        if (!string.IsNullOrWhiteSpace(xdg))
            return Path.Combine(xdg, "tML-Pocket-PC");
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share", "tML-Pocket-PC");
    }

    public static string ConfigFilePath() => Path.Combine(DefaultDataRoot(), "launcher-config.json");

    public static LauncherConfig LoadOrDetect()
    {
        var path = ConfigFilePath();
        LauncherConfig cfg;
        if (File.Exists(path))
        {
            try
            {
                cfg = JsonSerializer.Deserialize<LauncherConfig>(File.ReadAllText(path)) ?? new LauncherConfig();
            }
            catch
            {
                cfg = new LauncherConfig();
            }
        }
        else
        {
            cfg = new LauncherConfig();
        }

        if (string.IsNullOrWhiteSpace(cfg.DataRoot))
            cfg.DataRoot = DefaultDataRoot();
        if (string.IsNullOrWhiteSpace(cfg.ThemeSkin))
            cfg.ThemeSkin = "tml";
        if (string.IsNullOrWhiteSpace(cfg.PerfProfile))
            cfg.PerfProfile = "balanced";
        if (string.IsNullOrWhiteSpace(cfg.TmodLoaderPath))
            cfg.TmodLoaderPath = DetectTmodLoader() ?? "";
        if (string.IsNullOrWhiteSpace(cfg.TerrariaContentPath))
            cfg.TerrariaContentPath = DetectTerrariaContent() ?? "";
        return cfg;
    }

    public void Save()
    {
        var path = ConfigFilePath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(this, JsonOpts));
    }

    public static string? DetectTmodLoader()
    {
        string[] dirs = OperatingSystem.IsWindows()
            ? [
                @"C:\Program Files (x86)\Steam\steamapps\common\tModLoader",
                @"D:\SteamLibrary\steamapps\common\tModLoader",
                @"E:\SteamLibrary\steamapps\common\tModLoader",
                Path.Combine(DefaultDataRoot(), "tModLoader"),
              ]
            : [
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share", "Steam", "steamapps", "common", "tModLoader"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".steam", "steam", "steamapps", "common", "tModLoader"),
                Path.Combine(DefaultDataRoot(), "tModLoader"),
              ];
        foreach (var d in dirs)
        {
            var dll = Path.Combine(d, "tModLoader.dll");
            if (File.Exists(dll)) return dll;
        }
        return null;
    }

    public static string? DetectTerrariaContent()
    {
        string[] dirs = OperatingSystem.IsWindows()
            ? [
                @"C:\Program Files (x86)\Steam\steamapps\common\Terraria",
                @"D:\SteamLibrary\steamapps\common\Terraria",
                @"E:\SteamLibrary\steamapps\common\Terraria",
                @"C:\GOG Games\Terraria",
              ]
            : [
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share", "Steam", "steamapps", "common", "Terraria"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".steam", "steam", "steamapps", "common", "Terraria"),
              ];
        foreach (var d in dirs)
        {
            var content = Path.Combine(d, "Content");
            if (Directory.Exists(Path.Combine(content, "Images"))) return content;
        }
        return null;
    }
}

public sealed class PerfConfigModel
{
    public bool GcSustainedLowLatency { get; set; } = true;
    public bool OffscreenDustCulling { get; set; } = true;
    public bool OffscreenGoreCulling { get; set; } = true;
    public int MaxActiveDustBudget { get; set; } = 2500;
    public int LightingUpdateBudget { get; set; } = 1;
    public int RenderTargetCadence { get; set; } = 1;
    public bool TileBatching { get; set; } = true;
    public bool SpriteBatchFastPath { get; set; } = true;
    public bool HotLoopPooling { get; set; } = true;
    public bool SimdLightBlur { get; set; } = true;
    public bool BigLittleParallelTuning { get; set; } = true;
    public bool AssetLookupCache { get; set; } = true;
    public bool OffscreenVisualDrawCulling { get; set; } = true;
    public bool LowEndCullMargins { get; set; } = false;
    public bool ThermalAutoStepDown { get; set; } = false;
    public string ThermalStepDownMode { get; set; } = "off";
    public bool CompactMemory { get; set; } = true;
    public bool PoolAssetBuffers { get; set; } = true;
    public bool LazyMusic { get; set; } = true;
    public bool TrimHookMemory { get; set; } = true;
    public bool LazyTextures { get; set; } = false;
    public bool BackgroundXnbPreload { get; set; } = true;
    public bool InterfaceListPerTick { get; set; } = true;
    public bool PreframeSections { get; set; } = true;
    public bool ModPackFixes { get; set; } = true;
    public bool SpreadWorldUpdate { get; set; } = false;
    public bool BlurLightInBackground { get; set; } = true;
    public bool ReplayEntityDraws { get; set; } = false;
    public bool SplitTicks { get; set; } = false;
    public bool BlockClientTileSpawns { get; set; } = false;
    public bool TileStreaming { get; set; } = true;
    public bool SmoothOtherPlayers { get; set; } = true;
    public bool WeakPcMode { get; set; } = false;
    public bool HideOtherPlayersAttacks { get; set; } = false;

    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    public static string GetPath(string dataRoot) => Path.Combine(dataRoot, "userdata", "PerfConfig.json");

    public static PerfConfigModel Load(string dataRoot)
    {
        var p = GetPath(dataRoot);
        if (File.Exists(p))
        {
            try
            {
                return JsonSerializer.Deserialize<PerfConfigModel>(File.ReadAllText(p)) ?? new PerfConfigModel();
            }
            catch { }
        }
        return new PerfConfigModel();
    }

    public void Save(string dataRoot)
    {
        var p = GetPath(dataRoot);
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllText(p, JsonSerializer.Serialize(this, JsonOpts));
    }

    public static PerfConfigModel FromProfile(string profileId) => profileId switch
    {
        "power_saving" => new PerfConfigModel
        {
            MaxActiveDustBudget = 600, LightingUpdateBudget = 2, RenderTargetCadence = 2,
            LowEndCullMargins = true, WeakPcMode = true, LazyTextures = true,
            SpreadWorldUpdate = true, SplitTicks = true, ReplayEntityDraws = true,
            HideOtherPlayersAttacks = true, ThermalAutoStepDown = true, ThermalStepDownMode = "on"
        },
        "balanced" => new PerfConfigModel
        {
            MaxActiveDustBudget = 2500, LightingUpdateBudget = 1, RenderTargetCadence = 1,
            LowEndCullMargins = false, WeakPcMode = false, LazyTextures = true,
            SpreadWorldUpdate = true, SplitTicks = false, ThermalAutoStepDown = false, ThermalStepDownMode = "light"
        },
        "high" => new PerfConfigModel
        {
            MaxActiveDustBudget = 3500, LightingUpdateBudget = 1, RenderTargetCadence = 1,
            LowEndCullMargins = false, WeakPcMode = false, LazyTextures = false,
            SpreadWorldUpdate = false, SplitTicks = false, ThermalAutoStepDown = false, ThermalStepDownMode = "off"
        },
        "max" => new PerfConfigModel
        {
            MaxActiveDustBudget = 5000, LightingUpdateBudget = 1, RenderTargetCadence = 1,
            LowEndCullMargins = false, WeakPcMode = false, LazyTextures = false,
            SpreadWorldUpdate = false, SplitTicks = false, ThermalAutoStepDown = false, ThermalStepDownMode = "off"
        },
        _ => new PerfConfigModel // "ultra"
        {
            MaxActiveDustBudget = 6000, LightingUpdateBudget = 1, RenderTargetCadence = 1,
            GcSustainedLowLatency = true, BigLittleParallelTuning = true, SimdLightBlur = true,
            TileBatching = true, SpriteBatchFastPath = true, HotLoopPooling = true,
            AssetLookupCache = true, ModPackFixes = true, PreframeSections = true,
            BlurLightInBackground = true, BackgroundXnbPreload = true,
            LowEndCullMargins = false, WeakPcMode = false, LazyTextures = false,
            SpreadWorldUpdate = false, SplitTicks = false, ThermalAutoStepDown = false, ThermalStepDownMode = "off"
        }
    };
}
