using System.IO.Compression;

namespace TmlPocketPc.App;

public sealed record SaveEntry(string Name, string FilePath, long SizeBytes, DateTime LastWriteLocal);

public static class SaveLibraryManager
{
    public static string GetWorldsDir(string dataRoot) => Path.Combine(dataRoot, "Worlds");
    public static string GetPlayersDir(string dataRoot) => Path.Combine(dataRoot, "Players");
    public static string GetBackupsDir(string dataRoot) => Path.Combine(dataRoot, "backups");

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
