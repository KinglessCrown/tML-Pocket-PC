using System.Diagnostics;
using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TmlPocketPc.App;

public sealed class WorkshopItemInfo
{
    public string PublishedFileId { get; set; } = "";
    public string Title { get; set; } = "";
    public long FileSize { get; set; }
    public string FileUrl { get; set; } = "";
}

public static class WorkshopDownloader
{
    private const string TmlAppId = "1281930";
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(5) };

    static WorkshopDownloader()
    {
        Http.DefaultRequestHeaders.UserAgent.ParseAdd("tML-Pocket-PC/0.5.0");
    }

    public static string? ExtractWorkshopId(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;
        var trimmed = input.Trim();
        if (Regex.IsMatch(trimmed, @"^\d{6,15}$"))
            return trimmed;
        var m = Regex.Match(trimmed, @"[?&]id=(\d{6,15})");
        return m.Success ? m.Groups[1].Value : null;
    }

    public static async Task<WorkshopItemInfo?> GetDetailsAsync(string workshopId)
    {
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["itemcount"] = "1",
            ["publishedfileids[0]"] = workshopId
        });
        using var resp = await Http.PostAsync("https://api.steampowered.com/ISteamRemoteStorage/GetPublishedFileDetails/v1/", content);
        resp.EnsureSuccessStatusCode();
        var json = await resp.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        var details = doc.RootElement.GetProperty("response").GetProperty("publishedfiledetails")[0];
        if (details.TryGetProperty("result", out var res) && res.GetInt32() != 1)
            return null;

        return new WorkshopItemInfo
        {
            PublishedFileId = workshopId,
            Title = details.TryGetProperty("title", out var t) ? t.GetString() ?? workshopId : workshopId,
            FileSize = details.TryGetProperty("file_size", out var fs) && long.TryParse(fs.ToString(), out var sz) ? sz : 0,
            FileUrl = details.TryGetProperty("file_url", out var fu) ? fu.GetString() ?? "" : ""
        };
    }

    public static async Task<string> DownloadModAsync(string workshopId, string dataRoot, Action<string> log)
    {
        var info = await GetDetailsAsync(workshopId);
        var title = info?.Title ?? workshopId;
        log($"[Workshop] Found: {title} (ID {workshopId})");

        var modsDir = ModManager.GetModsDir(dataRoot);
        Directory.CreateDirectory(modsDir);

        // 1. Direct file_url fallback if Steam exposes one
        if (!string.IsNullOrWhiteSpace(info?.FileUrl))
        {
            log("[Workshop] Downloading direct archive...");
            var tmp = Path.Combine(Path.GetTempPath(), $"tml-ws-{workshopId}.bin");
            await using (var s = await Http.GetStreamAsync(info.FileUrl))
            await using (var f = File.Create(tmp))
                await s.CopyToAsync(f);

            var dest = Path.Combine(modsDir, SanitizeFileName(title) + ".tmod");
            File.Copy(tmp, dest, overwrite: true);
            File.Delete(tmp);
            log($"[Workshop] Installed {Path.GetFileName(dest)}");
            return dest;
        }

        // 2. Use SteamCMD (auto-bootstrapped into <DataRoot>/tools/steamcmd)
        var steamCmdExe = await EnsureSteamCmdAsync(dataRoot, log);
        var stagingDir = Path.Combine(dataRoot, "tools", "ws-staging");
        Directory.CreateDirectory(stagingDir);

        log($"[Workshop] Running SteamCMD for app {TmlAppId} item {workshopId}...");
        var psi = new ProcessStartInfo
        {
            FileName = steamCmdExe,
            WorkingDirectory = Path.GetDirectoryName(steamCmdExe)!,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        psi.ArgumentList.Add("+force_install_dir");
        psi.ArgumentList.Add(stagingDir);
        psi.ArgumentList.Add("+login");
        psi.ArgumentList.Add("anonymous");
        psi.ArgumentList.Add("+workshop_download_item");
        psi.ArgumentList.Add(TmlAppId);
        psi.ArgumentList.Add(workshopId);
        psi.ArgumentList.Add("+quit");

        using var proc = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start SteamCMD.");
        proc.OutputDataReceived += (_, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) log("[SteamCMD] " + e.Data); };
        proc.ErrorDataReceived += (_, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) log("[SteamCMD ERR] " + e.Data); };
        proc.BeginOutputReadLine();
        proc.BeginErrorReadLine();
        await proc.WaitForExitAsync();

        var itemDir = Path.Combine(stagingDir, "steamapps", "workshop", "content", TmlAppId, workshopId);
        if (!Directory.Exists(itemDir))
        {
            // SteamCMD sometimes places workshop content relative to its own directory
            var altDir = Path.Combine(Path.GetDirectoryName(steamCmdExe)!, "steamapps", "workshop", "content", TmlAppId, workshopId);
            if (Directory.Exists(altDir)) itemDir = altDir;
        }

        if (!Directory.Exists(itemDir))
            throw new InvalidOperationException($"SteamCMD finished (exit {proc.ExitCode}) but no files were downloaded for ID {workshopId}.");

        var tmodFiles = Directory.GetFiles(itemDir, "*.tmod", SearchOption.AllDirectories)
            .OrderByDescending(f => new FileInfo(f).LastWriteTimeUtc)
            .ToList();

        if (tmodFiles.Count == 0)
            throw new InvalidOperationException($"Downloaded item {workshopId}, but no .tmod file was found inside.");

        var latestTmod = tmodFiles[0];
        var targetPath = Path.Combine(modsDir, Path.GetFileName(latestTmod));
        File.Copy(latestTmod, targetPath, overwrite: true);
        log($"[Workshop] Installed {Path.GetFileName(targetPath)} into {modsDir}");
        return targetPath;
    }

    private static async Task<string> EnsureSteamCmdAsync(string dataRoot, Action<string> log)
    {
        var toolDir = Path.Combine(dataRoot, "tools", "steamcmd");
        Directory.CreateDirectory(toolDir);
        var exeName = OperatingSystem.IsWindows() ? "steamcmd.exe" : "steamcmd.sh";
        var exePath = Path.Combine(toolDir, exeName);
        if (File.Exists(exePath))
            return exePath;

        if (OperatingSystem.IsWindows())
        {
            var zipPath = Path.Combine(toolDir, "steamcmd.zip");
            log("[Workshop] Downloading portable SteamCMD for Windows...");
            await using (var s = await Http.GetStreamAsync("https://steamcdn-a.akamaihd.net/client/installer/steamcmd.zip"))
            await using (var f = File.Create(zipPath))
                await s.CopyToAsync(f);
            ZipFile.ExtractToDirectory(zipPath, toolDir, overwriteFiles: true);
            File.Delete(zipPath);
            return exePath;
        }
        else
        {
            var tarPath = Path.Combine(toolDir, "steamcmd_linux.tar.gz");
            log("[Workshop] Downloading portable SteamCMD for Linux...");
            await using (var s = await Http.GetStreamAsync("https://steamcdn-a.akamaihd.net/client/installer/steamcmd_linux.tar.gz"))
            await using (var f = File.Create(tarPath))
                await s.CopyToAsync(f);
            var tar = Process.Start(new ProcessStartInfo("tar", $"-xzf \"{tarPath}\" -C \"{toolDir}\"") { UseShellExecute = false });
            if (tar != null) await tar.WaitForExitAsync();
            File.Delete(tarPath);
            return exePath;
        }
    }

    private static string SanitizeFileName(string name)
    {
        foreach (var c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');
        return string.IsNullOrWhiteSpace(name) ? "WorkshopMod" : name.Trim();
    }
}
