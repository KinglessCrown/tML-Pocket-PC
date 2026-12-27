using System.Text.Json;

namespace TmlPocketPc.App;

public sealed class ModEntry
{
    public string Name { get; set; } = "";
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
            var name = Path.GetFileNameWithoutExtension(file);
            var info = new FileInfo(file);
            result.Add(new ModEntry
            {
                Name = name,
                FilePath = file,
                SizeBytes = info.Length,
                Enabled = enabledSet.Contains(name)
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
}
