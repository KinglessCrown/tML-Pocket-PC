using System.IO.Compression;
using System.Text.Json;

namespace TmlPocketPc.App;

public sealed record TmlReleaseInfo(
    string Tag,
    string Name,
    bool IsPrerelease,
    DateTime PublishedUtc,
    string DownloadUrl,
    long SizeBytes
);

public sealed record InstalledTmlVersion(
    string Tag,
    string DllPath,
    string FolderPath,
    bool IsExternal
);

public static class TmlDownloader
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(10) };

    static TmlDownloader()
    {
        Http.DefaultRequestHeaders.UserAgent.ParseAdd("tML-Pocket-PC/0.8.0");
        Http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
    }

    public static string GetVersionsRoot() =>
        Path.Combine(LauncherConfig.DefaultDataRoot(), "tModLoader-versions");

    public static List<InstalledTmlVersion> ListInstalledVersions(string? currentDllPath = null)
    {
        var list = new List<InstalledTmlVersion>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void TryAdd(string tag, string dllPath, bool isExternal)
        {
            if (!File.Exists(dllPath)) return;
            var full = Path.GetFullPath(dllPath);
            if (!seen.Add(full)) return;
            list.Add(new InstalledTmlVersion(tag, full, Path.GetDirectoryName(full)!, isExternal));
        }

        // Managed downloaded versions
        var root = GetVersionsRoot();
        if (Directory.Exists(root))
        {
            foreach (var dir in Directory.GetDirectories(root).OrderByDescending(d => d, StringComparer.OrdinalIgnoreCase))
            {
                var dll = Path.Combine(dir, "tModLoader.dll");
                if (File.Exists(dll))
                    TryAdd(Path.GetFileName(dir), dll, isExternal: false);
            }
        }

        // Legacy single downloaded folder
        var legacy = Path.Combine(LauncherConfig.DefaultDataRoot(), "tModLoader", "tModLoader.dll");
        if (File.Exists(legacy))
            TryAdd("Downloaded (Legacy)", legacy, isExternal: false);

        // Steam auto-detected
        var steam = LauncherConfig.DetectTmodLoader();
        if (!string.IsNullOrWhiteSpace(steam))
            TryAdd("Steam Installation", steam, isExternal: true);

        if (!string.IsNullOrWhiteSpace(currentDllPath) && File.Exists(currentDllPath))
            TryAdd("Active Custom Path", currentDllPath, isExternal: true);

        return list;
    }

    public static void DeleteInstalledVersion(InstalledTmlVersion version)
    {
        if (version.IsExternal) return;
        if (Directory.Exists(version.FolderPath))
            Directory.Delete(version.FolderPath, recursive: true);
    }

    public static async Task<List<TmlReleaseInfo>> ListReleasesAsync(int count = 15, CancellationToken ct = default)
    {
        var json = await Http.GetStringAsync($"https://api.github.com/repos/tModLoader/tModLoader/releases?per_page={Math.Clamp(count, 1, 30)}", ct);
        using var doc = JsonDocument.Parse(json);
        var list = new List<TmlReleaseInfo>();

        foreach (var rel in doc.RootElement.EnumerateArray())
        {
            var tag = rel.TryGetProperty("tag_name", out var t) ? t.GetString() ?? "" : "";
            var name = rel.TryGetProperty("name", out var n) ? n.GetString() ?? tag : tag;
            var pre = rel.TryGetProperty("prerelease", out var p) && p.GetBoolean();
            var pub = rel.TryGetProperty("published_at", out var d) && DateTime.TryParse(d.GetString(), out var dt)
                ? dt.ToUniversalTime() : DateTime.MinValue;

            if (!rel.TryGetProperty("assets", out var assets)) continue;
            foreach (var asset in assets.EnumerateArray())
            {
                if (asset.TryGetProperty("name", out var an) && an.GetString() == "tModLoader.zip")
                {
                    var url = asset.GetProperty("browser_download_url").GetString() ?? "";
                    var sz = asset.TryGetProperty("size", out var s) ? s.GetInt64() : 0;
                    if (!string.IsNullOrWhiteSpace(url))
                    {
                        list.Add(new TmlReleaseInfo(tag, string.IsNullOrWhiteSpace(name) ? tag : name, pre, pub, url, sz));
                    }
                    break;
                }
            }
        }
        return list;
    }

    public static async Task<string> DownloadReleaseAsync(TmlReleaseInfo release, Action<string, int> onProgress, CancellationToken ct = default)
    {
        var safeTag = string.Concat(release.Tag.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
        if (string.IsNullOrWhiteSpace(safeTag)) safeTag = "latest";

        var installDir = Path.Combine(GetVersionsRoot(), safeTag);
        Directory.CreateDirectory(installDir);
        var zipPath = Path.Combine(installDir, "tModLoader.zip");

        onProgress($"Downloading tModLoader {release.Tag}...", 5);
        using (var resp = await Http.GetAsync(release.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct))
        {
            resp.EnsureSuccessStatusCode();
            var total = resp.Content.Headers.ContentLength ?? release.SizeBytes;
            await using var input = await resp.Content.ReadAsStreamAsync(ct);
            await using var output = File.Create(zipPath);
            var buf = new byte[64 * 1024];
            long received = 0;
            int lastPct = 0;
            while (true)
            {
                int n = await input.ReadAsync(buf, ct);
                if (n == 0) break;
                await output.WriteAsync(buf.AsMemory(0, n), ct);
                received += n;
                if (total > 0)
                {
                    int pct = Math.Clamp((int)(received * 85 / total), 1, 85);
                    if (pct != lastPct)
                    {
                        lastPct = pct;
                        onProgress($"Downloading {release.Tag} ({received / 1048576.0:F1}/{total / 1048576.0:F1} MB)", pct);
                    }
                }
            }
        }

        onProgress($"Extracting tModLoader {release.Tag}...", 90);
        ZipFile.ExtractToDirectory(zipPath, installDir, overwriteFiles: true);
        File.Delete(zipPath);

        var dllPath = Path.Combine(installDir, "tModLoader.dll");
        if (!File.Exists(dllPath))
            throw new FileNotFoundException("tModLoader.dll not found after extraction.", dllPath);

        onProgress($"Installed tModLoader {release.Tag}", 100);
        return dllPath;
    }

    public static async Task<string> DownloadLatestAsync(string dataRoot, Action<string> log)
    {
        log("[tML] Checking latest tModLoader release on GitHub...");
        var releases = await ListReleasesAsync(5);
        var target = releases.FirstOrDefault(r => !r.IsPrerelease) ?? releases.FirstOrDefault()
            ?? throw new InvalidOperationException("No downloadable tModLoader.zip release found on GitHub.");
        return await DownloadReleaseAsync(target, (msg, _) => log("[tML] " + msg));
    }
}
