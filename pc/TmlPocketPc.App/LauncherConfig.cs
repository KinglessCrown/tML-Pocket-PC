using System.Text.Json;

namespace TmlPocketPc.App;

public sealed class LauncherConfig
{
    public string TmodLoaderPath { get; set; } = "";
    public string TerrariaContentPath { get; set; } = "";
    public string DataRoot { get; set; } = DefaultDataRoot();
    public string ExtraArgs { get; set; } = "";
    public string PerfPreset { get; set; } = "flagship";
    public string ThemeSkin { get; set; } = "forest";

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
            cfg.ThemeSkin = "forest";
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
              ]
            : [
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share", "Steam", "steamapps", "common", "tModLoader"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".steam", "steam", "steamapps", "common", "tModLoader"),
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

/// <summary>
/// Full 34-property mirror of MobileLauncher.Patches.Performance.PerfConfig persisted at userdata/PerfConfig.json.
/// </summary>
public sealed class PerfConfigModel
{
    public bool GcSustainedLowLatency { get; set; } = true;
    public bool OffscreenDustCulling { get; set; } = true;
    public bool OffscreenGoreCulling { get; set; } = true;
    public int MaxActiveDustBudget { get; set; } = 6000;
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
}
