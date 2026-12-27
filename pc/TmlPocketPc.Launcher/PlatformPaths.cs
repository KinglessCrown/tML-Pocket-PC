using System.Runtime.InteropServices;

namespace TmlPocketPc.Launcher;

internal static class PlatformPaths
{
    public static string NativePerfCoreName =>
        OperatingSystem.IsWindows() ? "tml_perf_core.dll"
        : OperatingSystem.IsMacOS() ? "libtml_perf_core.dylib"
        : "libtml_perf_core.so";

    public static string DefaultDataRoot()
    {
        if (OperatingSystem.IsWindows())
        {
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(localAppData, "tML-Pocket-PC");
        }
        var xdg = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
        if (!string.IsNullOrWhiteSpace(xdg))
            return Path.Combine(xdg, "tML-Pocket-PC");
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share", "tML-Pocket-PC");
    }

    public static string? FindTmodLoaderAssembly(string? explicitPath)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath))
        {
            var candidate = Directory.Exists(explicitPath)
                ? Path.Combine(explicitPath, "tModLoader.dll")
                : explicitPath;
            return File.Exists(candidate) ? Path.GetFullPath(candidate) : null;
        }

        foreach (var dir in CandidateTmlDirs())
        {
            var dll = Path.Combine(dir, "tModLoader.dll");
            if (File.Exists(dll)) return Path.GetFullPath(dll);
        }
        return null;
    }

    public static string? FindTerrariaContent(string? explicitPath)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath))
        {
            var candidate = Directory.Exists(Path.Combine(explicitPath, "Content"))
                ? Path.Combine(explicitPath, "Content")
                : explicitPath;
            return Directory.Exists(Path.Combine(candidate, "Images")) ? Path.GetFullPath(candidate) : null;
        }

        foreach (var dir in CandidateTerrariaDirs())
        {
            var content = Path.Combine(dir, "Content");
            if (Directory.Exists(Path.Combine(content, "Images")))
                return Path.GetFullPath(content);
        }
        return null;
    }

    private static IEnumerable<string> CandidateTmlDirs()
    {
        if (OperatingSystem.IsWindows())
        {
            yield return @"C:\Program Files (x86)\Steam\steamapps\common	ModLoader";
            yield return @"D:\SteamLibrary\steamapps\common	ModLoader";
            yield return @"E:\SteamLibrary\steamapps\common	ModLoader";
        }
        else
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            yield return Path.Combine(home, ".local", "share", "Steam", "steamapps", "common", "tModLoader");
            yield return Path.Combine(home, ".steam", "steam", "steamapps", "common", "tModLoader");
        }
    }

    private static IEnumerable<string> CandidateTerrariaDirs()
    {
        if (OperatingSystem.IsWindows())
        {
            yield return @"C:\Program Files (x86)\Steam\steamapps\common\Terraria";
            yield return @"D:\SteamLibrary\steamapps\common\Terraria";
            yield return @"E:\SteamLibrary\steamapps\common\Terraria";
            yield return @"C:\GOG Games\Terraria";
        }
        else
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            yield return Path.Combine(home, ".local", "share", "Steam", "steamapps", "common", "Terraria");
            yield return Path.Combine(home, ".steam", "steam", "steamapps", "common", "Terraria");
        }
    }
}
