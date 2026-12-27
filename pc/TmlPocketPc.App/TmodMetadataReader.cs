using System.IO.Compression;
using System.Text;

namespace TmlPocketPc.App;

public sealed class TmodInfo
{
    public string InternalName { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Author { get; set; } = "";
    public string Version { get; set; } = "";
    public string LoaderVersion { get; set; } = "";
    public string Side { get; set; } = "Both";
    public List<string> Dependencies { get; set; } = new();
    public byte[]? IconPngBytes { get; set; }
}

/// <summary>
/// Port of Android TmodMetadata.kt — safely reads public TMOD header, Info entry, and icon.png
/// without ever loading or executing mod assemblies.
/// </summary>
public static class TmodMetadataReader
{
    private const int MaxEntryBytes = 4 * 1024 * 1024;

    public static TmodInfo? TryRead(string tmodPath)
    {
        try
        {
            using var fs = File.OpenRead(tmodPath);
            using var br = new BinaryReader(fs, Encoding.UTF8, leaveOpen: false);

            var magic = br.ReadBytes(4);
            if (magic.Length != 4 || Encoding.ASCII.GetString(magic) != "TMOD")
                return null;

            var loaderVer = br.ReadString();
            fs.Seek(20 + 256, SeekOrigin.Current); // sha1 + sig
            var dataLength = br.ReadInt32();
            if (dataLength < 0) return null;

            var modName = br.ReadString();
            var modVersion = br.ReadString();
            var count = br.ReadInt32();
            if (count is < 1 or > 150_000) return null;

            (int Unpacked, int Packed, long Offset)? infoEntry = null;
            (int Unpacked, int Packed, long Offset)? iconEntry = null;
            long offset = 0;

            for (int i = 0; i < count; i++)
            {
                var name = br.ReadString();
                var unpacked = br.ReadInt32();
                var packed = br.ReadInt32();
                if (name.Equals("Info", StringComparison.OrdinalIgnoreCase))
                    infoEntry = (unpacked, packed, offset);
                else if (name.Equals("icon.png", StringComparison.OrdinalIgnoreCase) ||
                         name.Equals("icon_small.png", StringComparison.OrdinalIgnoreCase))
                {
                    if (iconEntry == null || name.Equals("icon.png", StringComparison.OrdinalIgnoreCase))
                        iconEntry = (unpacked, packed, offset);
                }
                offset += packed;
            }

            long dataStart = fs.Position;
            var info = new TmodInfo
            {
                InternalName = modName,
                DisplayName = modName,
                Version = modVersion,
                LoaderVersion = loaderVer
            };

            if (infoEntry is { Unpacked: > 0 and <= MaxEntryBytes, Packed: > 0 and <= MaxEntryBytes } ie)
            {
                var raw = ExtractEntry(fs, dataStart, ie.Offset, ie.Unpacked, ie.Packed);
                ParseInfoBytes(raw, info);
            }

            if (iconEntry is { Unpacked: > 0 and <= MaxEntryBytes, Packed: > 0 and <= MaxEntryBytes } icon)
            {
                info.IconPngBytes = ExtractEntry(fs, dataStart, icon.Offset, icon.Unpacked, icon.Packed);
            }

            return info;
        }
        catch
        {
            return null;
        }
    }

    private static void ParseInfoBytes(byte[] raw, TmodInfo target)
    {
        try
        {
            using var ms = new MemoryStream(raw, writable: false);
            using var br = new BinaryReader(ms, Encoding.UTF8);

            while (ms.Position < ms.Length)
            {
                var tag = br.ReadString();
                if (string.IsNullOrEmpty(tag)) break;

                switch (tag)
                {
                    case "author":
                        target.Author = br.ReadString();
                        break;
                    case "displayName":
                        var dn = br.ReadString();
                        if (!string.IsNullOrWhiteSpace(dn)) target.DisplayName = StripColorTags(dn);
                        break;
                    case "version":
                        var v = br.ReadString();
                        if (!string.IsNullOrWhiteSpace(v)) target.Version = v;
                        break;
                    case "side":
                        target.Side = br.ReadByte() switch
                        {
                            0 => "Both",
                            1 => "Client",
                            2 => "Server",
                            3 => "NoSync",
                            _ => "Both"
                        };
                        break;
                    case "modReferences":
                    case "weakReferences":
                    case "dllReferences":
                    case "sortAfter":
                    case "sortBefore":
                        while (ms.Position < ms.Length)
                        {
                            var item = br.ReadString();
                            if (string.IsNullOrEmpty(item)) break;
                            if (tag == "modReferences") target.Dependencies.Add(item);
                        }
                        break;
                    case "noCompile":
                    case "hideCode":
                    case "hideResources":
                    case "includeSource":
                    case "playableOnPreview":
                    case "translationMod":
                        // Boolean presence tags have no payload in tML Info binary format
                        break;
                    case "description":
                    case "homepage":
                    case "buildVersion":
                    case "eacPath":
                        _ = br.ReadString();
                        break;
                    default:
                        // Unknown tag — stop safely rather than desyncing the binary stream
                        return;
                }
            }
        }
        catch { }
    }

    private static string StripColorTags(string input) =>
        System.Text.RegularExpressions.Regex.Replace(input, @"\[c/[0-9a-fA-F]{6,8}:([^\]]*)\]", "$1").Trim();

    private static byte[] ExtractEntry(FileStream fs, long dataStart, long offset, int unpacked, int packed)
    {
        fs.Seek(dataStart + offset, SeekOrigin.Begin);
        var raw = new byte[packed];
        fs.ReadExactly(raw, 0, packed);
        if (unpacked == packed) return raw;
        using var ms = new MemoryStream(raw);
        using var deflate = new DeflateStream(ms, CompressionMode.Decompress);
        var output = new byte[unpacked];
        int total = 0;
        while (total < unpacked)
        {
            int n = deflate.Read(output, total, unpacked - total);
            if (n <= 0) break;
            total += n;
        }
        return output;
    }
}
