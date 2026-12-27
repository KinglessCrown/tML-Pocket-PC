using System.IO.Compression;
using System.Text.Json;

namespace TmlPocketPc.App;

public static class TmlDownloader
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(10) };

    static TmlDownloader()
    {
        Http.DefaultRequestHeaders.UserAgent.ParseAdd("tML-Pocket-PC/0.5.0");
    }

    public static async Task<string> DownloadLatestAsync(string dataRoot, Action<string> log)
    {
        log("[tML] Checking latest tModLoader release on GitHub...");
        var json = await Http.GetStringAsync("https://api.github.com/repos/tModLoader/tModLoader/releases/latest");
        using var doc = JsonDocument.Parse(json);
        var tag = doc.RootElement.TryGetProperty("tag_name", out var t) ? t.GetString() ?? "latest" : "latest";

        string? zipUrl = null;
        foreach (var asset in doc.RootElement.GetProperty("assets").EnumerateArray())
        {
            if (asset.TryGetProperty("name", out var n) && n.GetString() == "tModLoader.zip")
            {
                zipUrl = asset.GetProperty("browser_download_url").GetString();
                break;
            }
        }
        if (string.IsNullOrWhiteSpace(zipUrl))
            throw new InvalidOperationException("Could not find tModLoader.zip in the latest GitHub release.");

        var installDir = Path.Combine(dataRoot, "tModLoader");
        Directory.CreateDirectory(installDir);
        var zipPath = Path.Combine(installDir, "tModLoader.zip");

        log($"[tML] Downloading tModLoader {tag}...");
        await using (var s = await Http.GetStreamAsync(zipUrl))
        await using (var f = File.Create(zipPath))
            await s.CopyToAsync(f);

        log("[tML] Extracting tModLoader.zip...");
        ZipFile.ExtractToDirectory(zipPath, installDir, overwriteFiles: true);
        File.Delete(zipPath);

        var dllPath = Path.Combine(installDir, "tModLoader.dll");
        if (!File.Exists(dllPath))
            throw new FileNotFoundException("tModLoader.dll not found after extraction.", dllPath);

        log($"[tML] Ready: {dllPath}");
        return dllPath;
    }
}
