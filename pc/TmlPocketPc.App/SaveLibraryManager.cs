using System.IO.Compression;

namespace TmlPocketPc.App;

public sealed record SaveEntry(string Name, string FilePath, long SizeBytes, DateTime LastWriteLocal);
public sealed record BackupEntry(string FileName, string FilePath, long SizeBytes, DateTime CreatedLocal);
public sealed record ResourcePackEntry(string Name, string Path, bool IsZip, long SizeBytes);

public static class SaveLibraryManager
{
    public static string GetWorldsDir(string dataRoot) => Path.Combine(dataRoot, "Worlds");
    public static string GetPlayersDir(string dataRoot) => Path.Combine(dataRoot, "Players");
    public static string GetBackupsDir(string dataRoot) => Path.Combine(dataRoot, "backups");
    public static string GetResourcePacksDir(string dataRoot) => Path.Combine(dataRoot, "ResourcePacks");

    public static List<SaveEntry> LoadWorlds(string dataRoot) => Scan(GetWorldsDir(dataRoot), "*.wld");
    public static List<SaveEntry> LoadPlayers(string dataRoot) => Scan(GetPlayersDir(dataRoot), "*.plr");

    private static List<SaveEntry> Scan(string dir, string pattern)
    {
        Directory.CreateDirectory(dir);
        var list = new List<SaveEntry>();
        foreach (var file in Directory.GetFiles(dir, pattern).OrderByDescending(f => File.GetLastWriteTimeUtc(f)))
        {
            var info = new FileInfo(file);
            list.Add(new SaveEntry(
                Path.GetFileNameWithoutExtension(file),
                file,
                info.Length,
                info.LastWriteTime));
        }
        return list;
    }

    public static void DeleteSave(SaveEntry entry, bool isWorld)
    {
        var dir = Path.GetDirectoryName(entry.FilePath)!;
        var baseName = Path.GetFileNameWithoutExtension(entry.FilePath);
        string[] exts = isWorld
            ? [".wld", ".twld", ".wld.bak", ".twld.bak", ".wld.bak2"]
            : [".plr", ".tplr", ".plr.bak", ".tplr.bak"];

        foreach (var ext in exts)
        {
            var p = Path.Combine(dir, baseName + ext);
            if (File.Exists(p)) File.Delete(p);
        }

        if (!isWorld)
        {
            var mapDir = Path.Combine(dir, baseName);
            if (Directory.Exists(mapDir)) Directory.Delete(mapDir, recursive: true);
        }
    }

    public static void RenameSave(SaveEntry entry, string newBaseName, bool isWorld)
    {
        var clean = string.Concat(newBaseName.Trim().Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
        if (string.IsNullOrWhiteSpace(clean)) throw new ArgumentException("Invalid name.");

        var dir = Path.GetDirectoryName(entry.FilePath)!;
        var oldBase = Path.GetFileNameWithoutExtension(entry.FilePath);
        if (oldBase.Equals(clean, StringComparison.OrdinalIgnoreCase)) return;

        string[] exts = isWorld
            ? [".wld", ".twld", ".wld.bak", ".twld.bak"]
            : [".plr", ".tplr", ".plr.bak", ".tplr.bak"];

        foreach (var ext in exts)
        {
            var src = Path.Combine(dir, oldBase + ext);
            var dst = Path.Combine(dir, clean + ext);
            if (File.Exists(src) && !File.Exists(dst)) File.Move(src, dst);
        }

        if (!isWorld)
        {
            var srcDir = Path.Combine(dir, oldBase);
            var dstDir = Path.Combine(dir, clean);
            if (Directory.Exists(srcDir) && !Directory.Exists(dstDir)) Directory.Move(srcDir, dstDir);
        }
    }

    public static string BackupSavesToZip(string dataRoot, string profileName)
    {
        var backupsDir = GetBackupsDir(dataRoot);
        Directory.CreateDirectory(backupsDir);
        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        var zipPath = Path.Combine(backupsDir, $"backup-{ProfileManager.SanitizeName(profileName)}-{stamp}.zip");

        using var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create);
        AddFolderIfExists(archive, GetWorldsDir(dataRoot), "Worlds");
        AddFolderIfExists(archive, GetPlayersDir(dataRoot), "Players");
        return zipPath;
    }

    public static List<BackupEntry> ListBackups(string dataRoot)
    {
        var dir = GetBackupsDir(dataRoot);
        Directory.CreateDirectory(dir);
        return Directory.GetFiles(dir, "*.zip")
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .Select(f =>
            {
                var info = new FileInfo(f);
                return new BackupEntry(info.Name, f, info.Length, info.LastWriteTime);
            })
            .ToList();
    }

    public static int RestoreBackupZip(string zipPath, string dataRoot)
    {
        if (!File.Exists(zipPath)) throw new FileNotFoundException("Backup file not found.", zipPath);
        int restored = 0;
        var fullRoot = Path.GetFullPath(dataRoot);

        using var zip = ZipFile.OpenRead(zipPath);
        foreach (var entry in zip.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name)) continue;
            var norm = entry.FullName.Replace('\\', '/').TrimStart('/');
            if (!norm.StartsWith("Worlds/", StringComparison.OrdinalIgnoreCase) &&
                !norm.StartsWith("Players/", StringComparison.OrdinalIgnoreCase))
                continue;

            var target = Path.GetFullPath(Path.Combine(fullRoot, norm));
            if (!target.StartsWith(fullRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                continue;

            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            entry.ExtractToFile(target, overwrite: true);
            restored++;
        }
        return restored;
    }

    public static void DeleteBackup(BackupEntry entry)
    {
        if (File.Exists(entry.FilePath)) File.Delete(entry.FilePath);
    }

    public static List<ResourcePackEntry> ListResourcePacks(string dataRoot)
    {
        var dir = GetResourcePacksDir(dataRoot);
        Directory.CreateDirectory(dir);
        var list = new List<ResourcePackEntry>();
        foreach (var zip in Directory.GetFiles(dir, "*.zip").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            var info = new FileInfo(zip);
            list.Add(new ResourcePackEntry(Path.GetFileNameWithoutExtension(zip), zip, true, info.Length));
        }
        foreach (var sub in Directory.GetDirectories(dir).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
        {
            long sz = 0;
            try { foreach (var f in Directory.EnumerateFiles(sub, "*", SearchOption.AllDirectories)) sz += new FileInfo(f).Length; } catch { }
            list.Add(new ResourcePackEntry(Path.GetFileName(sub), sub, false, sz));
        }
        return list;
    }

    public static void DeleteResourcePack(ResourcePackEntry pack)
    {
        if (pack.IsZip && File.Exists(pack.Path)) File.Delete(pack.Path);
        else if (!pack.IsZip && Directory.Exists(pack.Path)) Directory.Delete(pack.Path, recursive: true);
    }

    private static void AddFolderIfExists(ZipArchive archive, string dir, string prefix)
    {
        if (!Directory.Exists(dir)) return;
        foreach (var file in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(dir, file).Replace('\\', '/');
            archive.CreateEntryFromFile(file, $"{prefix}/{rel}", CompressionLevel.Optimal);
        }
    }
}
