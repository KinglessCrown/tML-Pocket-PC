using System.Text.Json;

namespace TmlPocketPc.App;

public sealed class PatchSettingsModel
{
    public bool LogPlatform { get; set; } = true;
    public int FrameStatsSampleMs { get; set; } = 1000;
    public string ConsoleReadKey { get; set; } = "Enter";
    public bool EnableMobilePerf { get; set; } = true;
    public bool EnableLightweightHosting { get; set; } = false;

    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    public static string GetPath(string dataRoot) => Path.Combine(dataRoot, "userdata", "PatchSettings.json");

    public static PatchSettingsModel Load(string dataRoot)
    {
        var p = GetPath(dataRoot);
        if (File.Exists(p))
        {
            try
            {
                return JsonSerializer.Deserialize<PatchSettingsModel>(File.ReadAllText(p)) ?? new PatchSettingsModel();
            }
            catch { }
        }
        return new PatchSettingsModel();
    }

    public void Save(string dataRoot)
    {
        var p = GetPath(dataRoot);
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllText(p, JsonSerializer.Serialize(this, JsonOpts));
    }

    public string ToBuiltinEnvJson()
    {
        var payload = new Dictionary<string, Dictionary<string, object>>
        {
            ["mobile-base"] = new() { ["logPlatform"] = LogPlatform },
            ["mobile-fullscreen"] = new() { ["sampleMs"] = Math.Clamp(FrameStatsSampleMs, 250, 2000) },
            ["mobile-console"] = new() { ["readKey"] = ConsoleReadKey },
            ["mobile-perf"] = new() { ["enabled"] = EnableMobilePerf },
            ["mobile-hosting"] = new() { ["enabled"] = EnableLightweightHosting }
        };
        return JsonSerializer.Serialize(payload);
    }
}
