using System.Text.Json;
using System.Text.RegularExpressions;

namespace TmlPocketPc.App;

public sealed class InstanceEntry
{
    public string Id { get; set; } = "default";
    public string Name { get; set; } = "Default instance";
    public bool Archived { get; set; } = false;
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
}

public sealed class InstancesCatalog
{
    public string ActiveId { get; set; } = "default";
    public List<InstanceEntry> Entries { get; set; } = new();
}

/// <summary>
/// Full desktop port of Android GameInstances.kt (instances.json with Create, Switch, Rename, Archive, Delete).
/// Keeps backward compatibility with legacy profiles/ folders.
/// </summary>
public static class ProfileManager
{
    public const string DefaultId = "default";
    public const string DefaultProfileName = "Default instance";
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    public static string GetProfilesRoot() =>
        Path.Combine(LauncherConfig.DefaultDataRoot(), "profiles");

    private static string CatalogPath() =>
        Path.Combine(LauncherConfig.DefaultDataRoot(), "instances.json");

    public static string SanitizeName(string raw)
    {
        var cleaned = Regex.Replace(raw.Trim(), @"[^a-zA-Z0-9_\-\s]", "");
        cleaned = Regex.Replace(cleaned, @"\s+", "-");
        return string.IsNullOrWhiteSpace(cleaned) ? "CustomInstance" : cleaned;
    }

    public static InstancesCatalog LoadCatalog()
    {
        InstancesCatalog? cat = null;
        var path = CatalogPath();
        if (File.Exists(path))
        {
            try { cat = JsonSerializer.Deserialize<InstancesCatalog>(File.ReadAllText(path)); }
            catch { }
        }
        cat ??= new InstancesCatalog();

        if (!cat.Entries.Any(e => e.Id.Equals(DefaultId, StringComparison.OrdinalIgnoreCase)))
        {
            cat.Entries.Insert(0, new InstanceEntry { Id = DefaultId, Name = DefaultProfileName });
        }

        // Discover any pre-existing folders under profiles/ not yet in instances.json
        var root = GetProfilesRoot();
        if (Directory.Exists(root))
        {
            foreach (var dir in Directory.GetDirectories(root))
            {
                var id = Path.GetFileName(dir);
                if (!string.IsNullOrWhiteSpace(id) &&
                    !cat.Entries.Any(e => e.Id.Equals(id, StringComparison.OrdinalIgnoreCase)))
                {
                    cat.Entries.Add(new InstanceEntry { Id = id, Name = id });
                }
            }
        }

        if (!cat.Entries.Any(e => e.Id.Equals(cat.ActiveId, StringComparison.OrdinalIgnoreCase)))
            cat.ActiveId = DefaultId;

        SaveCatalog(cat);
        return cat;
    }

    public static void SaveCatalog(InstancesCatalog cat)
    {
        var path = CatalogPath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(cat, JsonOpts));
    }

    public static InstanceEntry GetActiveInstance()
    {
        var cat = LoadCatalog();
        return cat.Entries.FirstOrDefault(e => e.Id.Equals(cat.ActiveId, StringComparison.OrdinalIgnoreCase))
            ?? cat.Entries[0];
    }

    public static string GetInstanceDataRoot(string instanceId)
    {
        if (string.IsNullOrWhiteSpace(instanceId) || instanceId.Equals(DefaultId, StringComparison.OrdinalIgnoreCase) || instanceId.Equals("Default", StringComparison.OrdinalIgnoreCase))
            return LauncherConfig.DefaultDataRoot();

        var path = Path.Combine(GetProfilesRoot(), SanitizeName(instanceId));
        Directory.CreateDirectory(path);
        return path;
    }

    public static InstanceEntry CreateInstance(string displayName)
    {
        var cleanDisplay = displayName.Trim();
        if (string.IsNullOrWhiteSpace(cleanDisplay))
            throw new ArgumentException("Enter an instance name.");

        var cat = LoadCatalog();
        var baseId = SanitizeName(cleanDisplay);
        var id = baseId;
        int suffix = 2;
        while (id.Equals(DefaultId, StringComparison.OrdinalIgnoreCase) ||
               cat.Entries.Any(e => e.Id.Equals(id, StringComparison.OrdinalIgnoreCase)))
        {
            id = $"{baseId}-{suffix++}";
        }

        var path = Path.Combine(GetProfilesRoot(), id);
        Directory.CreateDirectory(Path.Combine(path, "Mods"));
        Directory.CreateDirectory(Path.Combine(path, "Worlds"));
        Directory.CreateDirectory(Path.Combine(path, "Players"));
        Directory.CreateDirectory(Path.Combine(path, "userdata"));
        Directory.CreateDirectory(Path.Combine(path, "benchmarks"));

        var entry = new InstanceEntry { Id = id, Name = cleanDisplay, CreatedUtc = DateTime.UtcNow };
        cat.Entries.Add(entry);
        cat.ActiveId = id;
        SaveCatalog(cat);
        return entry;
    }

    public static void SetActive(string id)
    {
        var cat = LoadCatalog();
        var target = cat.Entries.FirstOrDefault(e => e.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
        if (target == null || target.Archived) return;
        cat.ActiveId = target.Id;
        SaveCatalog(cat);
    }

    public static void RenameInstance(string id, string newName)
    {
        var trimmed = newName.Trim();
        if (string.IsNullOrWhiteSpace(trimmed)) return;
        var cat = LoadCatalog();
        var target = cat.Entries.FirstOrDefault(e => e.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
        if (target == null) return;
        target.Name = trimmed;
        SaveCatalog(cat);
    }

    public static void ToggleArchive(string id)
    {
        if (id.Equals(DefaultId, StringComparison.OrdinalIgnoreCase)) return;
        var cat = LoadCatalog();
        var target = cat.Entries.FirstOrDefault(e => e.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
        if (target == null) return;
        target.Archived = !target.Archived;
        if (target.Archived && cat.ActiveId.Equals(target.Id, StringComparison.OrdinalIgnoreCase))
            cat.ActiveId = DefaultId;
        SaveCatalog(cat);
    }

    public static void DeleteInstance(string id)
    {
        if (id.Equals(DefaultId, StringComparison.OrdinalIgnoreCase)) return;
        var cat = LoadCatalog();
        var target = cat.Entries.FirstOrDefault(e => e.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
        if (target == null) return;

        cat.Entries.Remove(target);
        if (cat.ActiveId.Equals(target.Id, StringComparison.OrdinalIgnoreCase))
            cat.ActiveId = DefaultId;
        SaveCatalog(cat);

        var dir = Path.Combine(GetProfilesRoot(), target.Id);
        if (Directory.Exists(dir))
        {
            try { Directory.Delete(dir, recursive: true); } catch { }
        }
    }

    // Legacy compatibility helpers
    public static List<string> ListProfiles() => LoadCatalog().Entries.Where(e => !e.Archived).Select(e => e.Name).ToList();
    public static string GetProfileDataRoot(string nameOrId) => GetInstanceDataRoot(nameOrId);
}
