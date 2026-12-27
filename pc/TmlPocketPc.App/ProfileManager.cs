using System.Text.RegularExpressions;

namespace TmlPocketPc.App;

public static class ProfileManager
{
    public const string DefaultProfileName = "Default";

    public static string GetProfilesRoot() =>
        Path.Combine(LauncherConfig.DefaultDataRoot(), "profiles");

    public static string SanitizeName(string raw)
    {
        var cleaned = Regex.Replace(raw.Trim(), @"[^a-zA-Z0-9_\-\s]", "");
        cleaned = Regex.Replace(cleaned, @"\s+", "-");
        return string.IsNullOrWhiteSpace(cleaned) ? "CustomProfile" : cleaned;
    }

    public static List<string> ListProfiles()
    {
        var list = new List<string> { DefaultProfileName };
        var root = GetProfilesRoot();
        if (Directory.Exists(root))
        {
            foreach (var dir in Directory.GetDirectories(root).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
            {
                var name = Path.GetFileName(dir);
                if (!string.IsNullOrWhiteSpace(name) && !name.Equals(DefaultProfileName, StringComparison.OrdinalIgnoreCase))
                    list.Add(name);
            }
        }
        return list;
    }

    public static string GetProfileDataRoot(string profileName)
    {
        if (string.IsNullOrWhiteSpace(profileName) || profileName.Equals(DefaultProfileName, StringComparison.OrdinalIgnoreCase))
            return LauncherConfig.DefaultDataRoot();

        var safe = SanitizeName(profileName);
        var path = Path.Combine(GetProfilesRoot(), safe);
        Directory.CreateDirectory(path);
        return path;
    }

    public static string CreateProfile(string rawName)
    {
        var safe = SanitizeName(rawName);
        if (safe.Equals(DefaultProfileName, StringComparison.OrdinalIgnoreCase))
            return DefaultProfileName;

        var path = Path.Combine(GetProfilesRoot(), safe);
        Directory.CreateDirectory(Path.Combine(path, "Mods"));
        Directory.CreateDirectory(Path.Combine(path, "userdata"));
        Directory.CreateDirectory(Path.Combine(path, "benchmarks"));
        return safe;
    }
}
