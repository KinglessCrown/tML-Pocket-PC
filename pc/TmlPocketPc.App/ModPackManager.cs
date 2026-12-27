using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace TmlPocketPc.App;

public sealed class SavedModPack
{
    public string Name { get; set; } = "";
    public List<string> Mods { get; set; } = new();
    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
    public string FilePath { get; set; } = "";
}

/// <summary>
/// Port of Android ModpackShare.kt (TMLP1: base64url JSON format) + local ModPacks/*.json storage.
/// Share codes are 100% interchangeable between mobile tML-Pocket-Launcher and tML-Pocket-PC.
/// </summary>
public static class ModPackManager
{
    private static readonly Regex ModIdRegex = new(@"^[A-Za-z0-9_]+$", RegexOptions.Compiled);
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    public static string GetPacksDir(string dataRoot) => Path.Combine(dataRoot, "ModPacks");

    public static List<SavedModPack> LoadAll(string dataRoot)
    {
        var dir = GetPacksDir(dataRoot);
        Directory.CreateDirectory(dir);
        var list = new List<SavedModPack>();
        foreach (var file in Directory.GetFiles(dir, "*.json").OrderByDescending(File.GetLastWriteTimeUtc))
        {
            try
            {
                var pack = JsonSerializer.Deserialize<SavedModPack>(File.ReadAllText(file));
                if (pack != null && !string.IsNullOrWhiteSpace(pack.Name))
                {
                    pack.FilePath = file;
                    list.Add(pack);
                }
            }
            catch { }
        }
        return list;
    }

    public static SavedModPack SavePack(string dataRoot, string name, IEnumerable<string> modIds)
    {
        var cleanName = name.Trim();
        if (string.IsNullOrWhiteSpace(cleanName))
            throw new ArgumentException("Enter a mod pack name.");
        var mods = modIds.Select(m => m.Trim()).Where(m => !string.IsNullOrWhiteSpace(m)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (mods.Count == 0)
            throw new ArgumentException("Enable at least one mod before saving a pack.");

        var dir = GetPacksDir(dataRoot);
        Directory.CreateDirectory(dir);
        var safeFile = Regex.Replace(cleanName, @"[^a-zA-Z0-9_\-]", "_") + ".json";
        var path = Path.Combine(dir, safeFile);

        var pack = new SavedModPack
        {
            Name = cleanName.Length > 80 ? cleanName[..80] : cleanName,
            Mods = mods,
            UpdatedUtc = DateTime.UtcNow,
            FilePath = path
        };
        File.WriteAllText(path, JsonSerializer.Serialize(pack, JsonOpts));
        return pack;
    }

    public static void DeletePack(SavedModPack pack)
    {
        if (!string.IsNullOrWhiteSpace(pack.FilePath) && File.Exists(pack.FilePath))
            File.Delete(pack.FilePath);
    }

    /// <summary>Encodes using mobile's exact TMLP1: base64url JSON format.</summary>
    public static string EncodeShareCode(string name, IEnumerable<string> modIds)
    {
        var mods = modIds.Select(m => m.Trim()).Where(m => !string.IsNullOrWhiteSpace(m) && ModIdRegex.IsMatch(m)).Distinct().Take(200).ToList();
        if (string.IsNullOrWhiteSpace(name) || mods.Count == 0)
            throw new ArgumentException("Invalid mod pack name or mod list.");

        var arr = new JsonArray();
        foreach (var m in mods) arr.Add(m);
        var obj = new JsonObject { ["n"] = name.Trim().Length > 80 ? name.Trim()[..80] : name.Trim(), ["m"] = arr };
        var bytes = Encoding.UTF8.GetBytes(obj.ToJsonString());
        var b64 = Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');
        return "TMLP1:" + b64;
    }

    /// <summary>Decodes either a mobile TMLP1: code or a JSON mod list / enabled.json array.</summary>
    public static (string Name, List<string> Mods) DecodeShareCode(string raw)
    {
        var input = raw.Trim();
        string jsonText;
        if (input.StartsWith("TMLP1:", StringComparison.Ordinal))
        {
            var payload = input[6..].Replace('-', '+').Replace('_', '/');
            int pad = (4 - (payload.Length % 4)) % 4;
            payload += new string('=', pad);
            jsonText = Encoding.UTF8.GetString(Convert.FromBase64String(payload));
        }
        else if (input.StartsWith("{") || input.StartsWith("["))
        {
            jsonText = input;
        }
        else
        {
            throw new ArgumentException("Share code must start with TMLP1: or be a JSON mod list.");
        }

        var node = JsonNode.Parse(jsonText) ?? throw new ArgumentException("Invalid or corrupted share code.");
        JsonArray? modsArr = node as JsonArray;
        string name = "Shared Modpack";
        if (node is JsonObject obj)
        {
            modsArr = obj["m"] as JsonArray ?? obj["mods"] as JsonArray ?? obj["Mods"] as JsonArray;
            var n = obj["n"]?.GetValue<string>() ?? obj["name"]?.GetValue<string>() ?? obj["Name"]?.GetValue<string>();
            if (!string.IsNullOrWhiteSpace(n)) name = n.Trim();
        }
        if (modsArr == null || modsArr.Count == 0)
            throw new ArgumentException("Share code is missing its mod list.");

        var mods = modsArr.Select(x => x?.GetValue<string>()?.Trim() ?? "")
            .Where(s => !string.IsNullOrWhiteSpace(s) && ModIdRegex.IsMatch(s))
            .Distinct()
            .Take(200)
            .ToList();
        if (mods.Count == 0)
            throw new ArgumentException("No valid mod IDs found in share code.");

        return (name.Length > 80 ? name[..80] : name, mods);
    }
}
