using System.Text.Json;

namespace TmlPocketPc.App;

public sealed class ModEntry
{
    public string Name { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Author { get; set; } = "";
    public string Version { get; set; } = "";
    public string Side { get; set; } = "Both";
    public List<string> Dependencies { get; set; } = new();
    public byte[]? IconPngBytes { get; set; }
    public string FilePath { get; set; } = "";
    public long SizeBytes { get; set; }
    public bool Enabled { get; set; }
}

public static class ModManager
{
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    public static string GetModsDir(string dataRoot) => Path.Combine(dataRoot, "Mods");

    public static string GetEnabledJsonPath(string dataRoot) => Path.Combine(GetModsDir(dataRoot), "enabled.json");

    public static List<ModEntry> LoadMods(string dataRoot)
    {
        var modsDir = GetModsDir(dataRoot);
        Directory.CreateDirectory(modsDir);

        var enabledSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var enabledPath = GetEnabledJsonPath(dataRoot);
        if (File.Exists(enabledPath))
        {
            try
            {
                var list = JsonSerializer.Deserialize<List<string>>(File.ReadAllText(enabledPath));
                if (list != null)
                {
                    foreach (var m in list)
                        enabledSet.Add(m);
                }
            }
            catch { }
        }

        var result = new List<ModEntry>();
        foreach (var file in Directory.GetFiles(modsDir, "*.tmod").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            var fallbackName = Path.GetFileNameWithoutExtension(file);
            var fileInfo = new FileInfo(file);
            var meta = TmodMetadataReader.TryRead(file);
            var internalName = !string.IsNullOrWhiteSpace(meta?.InternalName) ? meta!.InternalName : fallbackName;

            result.Add(new ModEntry
            {
                Name = internalName,
                DisplayName = !string.IsNullOrWhiteSpace(meta?.DisplayName) ? meta!.DisplayName : internalName,
                Author = meta?.Author ?? "",
                Version = meta?.Version ?? "",
                Side = meta?.Side ?? "Both",
                Dependencies = meta?.Dependencies ?? new List<string>(),
                IconPngBytes = meta?.IconPngBytes,
                FilePath = file,
                SizeBytes = fileInfo.Length,
                Enabled = enabledSet.Contains(internalName) || enabledSet.Contains(fallbackName)
            });
        }
        return result;
    }

    public static void SaveEnabled(string dataRoot, IEnumerable<ModEntry> mods)
    {
        var modsDir = GetModsDir(dataRoot);
        Directory.CreateDirectory(modsDir);
        var enabled = mods.Where(m => m.Enabled).Select(m => m.Name).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
        File.WriteAllText(GetEnabledJsonPath(dataRoot), JsonSerializer.Serialize(enabled, JsonOpts));
    }

    public static void ApplyEnabledList(string dataRoot, IEnumerable<string> modIds)
    {
        var modsDir = GetModsDir(dataRoot);
        Directory.CreateDirectory(modsDir);
        var enabled = modIds.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
        File.WriteAllText(GetEnabledJsonPath(dataRoot), JsonSerializer.Serialize(enabled, JsonOpts));
    }
}
