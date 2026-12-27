using System.Collections.Concurrent;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.Loader;

namespace TmlPocketPc.Launcher;

/// <summary>
/// Process-lifetime OS-aware assembly resolver for desktop Windows/Linux tModLoader.
/// Stays registered after Terraria.MonoLaunch.Main spawns its foreground Main Thread and returns.
/// </summary>
internal sealed class DesktopAssemblyResolver
{
    private readonly string _tmlDir;
    private readonly string? _monoModDir;
    private readonly Lazy<Dictionary<string, string[]>> _libraryIndex;
    private readonly ConcurrentDictionary<string, bool> _refAssemblyCache = new(StringComparer.OrdinalIgnoreCase);

    public DesktopAssemblyResolver(string tmlDir, string? monoModDir)
    {
        _tmlDir = Path.GetFullPath(tmlDir);
        _monoModDir = string.IsNullOrWhiteSpace(monoModDir) ? null : Path.GetFullPath(monoModDir);
        _libraryIndex = new Lazy<Dictionary<string, string[]>>(BuildIndex, LazyThreadSafetyMode.ExecutionAndPublication);

        AssemblyLoadContext.Default.Resolving += OnResolving;
        AppDomain.CurrentDomain.AssemblyResolve += OnAssemblyResolve;
    }

    private Assembly? OnAssemblyResolve(object? sender, ResolveEventArgs args)
    {
        try
        {
            return OnResolving(AssemblyLoadContext.Default, new AssemblyName(args.Name));
        }
        catch
        {
            return null;
        }
    }

    private Assembly? OnResolving(AssemblyLoadContext context, AssemblyName requested)
    {
        var name = requested.Name;
        if (string.IsNullOrEmpty(name) || name.AsSpan().IndexOfAny('/', '\\', ':') >= 0)
            return null;

        // Avoid hijacking satellite resource probes when not present
        if (name.EndsWith(".resources", StringComparison.OrdinalIgnoreCase))
            return null;

        for (int attempt = 0; attempt < 4; attempt++)
        {
            var path = FindBestPath(requested);
            if (path is null)
                return null;

            try
            {
                Console.WriteLine($"[TmlPocketPc.Resolver] Resolved {requested.Name} ({requested.Version}) -> {path}");
                return context.LoadFromAssemblyPath(path);
            }
            catch (BadImageFormatException)
            {
                _refAssemblyCache[path] = true;
            }
            catch (FileLoadException)
            {
                // Already loaded under a compatible version
                var loaded = AppDomain.CurrentDomain.GetAssemblies()
                    .FirstOrDefault(a => string.Equals(a.GetName().Name, name, StringComparison.OrdinalIgnoreCase));
                if (loaded != null) return loaded;
                _refAssemblyCache[path] = true;
            }
        }
        return null;
    }

    private string? FindBestPath(AssemblyName requested)
    {
        var name = requested.Name!;
        var version = requested.Version;
        var token = requested.GetPublicKeyToken();
        string? tokenMatchFallback = null;
        string? nameMatchFallback = null;

        foreach (var path in EnumerateCandidates(name + ".dll"))
        {
            if (IsReferenceAssembly(path)) continue;
            var candidate = ReadAssemblyName(path);
            if (candidate is null || !string.Equals(candidate.Name, name, StringComparison.OrdinalIgnoreCase))
                continue;

            bool tokenMatches = token is not { Length: > 0 } ||
                (candidate.GetPublicKeyToken() is { Length: > 0 } cTok && token.AsSpan().SequenceEqual(cTok));

            if (tokenMatches)
            {
                if (version is null or { Major: 0, Minor: 0, Build: 0, Revision: 0 } || candidate.Version == version)
                    return path;
                tokenMatchFallback ??= path;
            }
            else
            {
                nameMatchFallback ??= path;
            }
        }

        return tokenMatchFallback ?? nameMatchFallback;
    }

    private IEnumerable<string> EnumerateCandidates(string fileName)
    {
        if (_monoModDir != null)
        {
            var mm = Path.Combine(_monoModDir, fileName);
            if (File.Exists(mm)) yield return mm;
        }

        var local = Path.Combine(_tmlDir, fileName);
        if (File.Exists(local)) yield return local;

        if (_libraryIndex.Value.TryGetValue(fileName, out var indexed))
        {
            foreach (var p in indexed)
                yield return p;
        }
    }

    private Dictionary<string, string[]> BuildIndex()
    {
        var libDir = Path.Combine(_tmlDir, "Libraries");
        if (!Directory.Exists(libDir))
            return new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

        return Directory.EnumerateFiles(libDir, "*.dll", SearchOption.AllDirectories)
            .Where(IsCompatibleForCurrentOs)
            .GroupBy(p => Path.GetFileName(p)!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => g.OrderBy(GetPriority).ThenBy(p => p, StringComparer.OrdinalIgnoreCase).ToArray(),
                StringComparer.OrdinalIgnoreCase);
    }

    private static bool IsCompatibleForCurrentOs(string path)
    {
        var norm = path.Replace('\\', '/');
        if (norm.Contains("/ref/", StringComparison.OrdinalIgnoreCase))
            return false;
        if (norm.Contains("/analyzers/", StringComparison.OrdinalIgnoreCase))
            return false;

        int rtIdx = norm.IndexOf("/runtimes/", StringComparison.OrdinalIgnoreCase);
        if (rtIdx >= 0)
        {
            var after = norm[(rtIdx + "/runtimes/".Length)..];
            var slash = after.IndexOf('/');
            var rid = (slash >= 0 ? after[..slash] : after).ToLowerInvariant();

            if (OperatingSystem.IsWindows())
                return rid is "win" or "win-x64" or "win10-x64" or "win8-x64" or "win7-x64";
            if (OperatingSystem.IsLinux())
                return rid is "linux" or "linux-x64" or "unix";
            if (OperatingSystem.IsMacOS())
                return rid is "osx" or "osx-x64" or "osx-arm64" or "unix";
        }
        return true;
    }

    private static int GetPriority(string path)
    {
        var norm = path.Replace('\\', '/').ToLowerInvariant();

        if (OperatingSystem.IsWindows())
        {
            if (norm.Contains("/runtimes/win-x64/")) return 0;
            if (norm.Contains("/runtimes/win/")) return 1;
        }
        else if (OperatingSystem.IsLinux())
        {
            if (norm.Contains("/runtimes/linux-x64/")) return 0;
            if (norm.Contains("/runtimes/linux/")) return 1;
            if (norm.Contains("/runtimes/unix/")) return 2;
        }

        if (norm.Contains("/lib/net10.0/")) return 10;
        if (norm.Contains("/lib/net9.0/")) return 11;
        if (norm.Contains("/lib/net8.0/")) return 12;
        if (norm.Contains("/lib/net7.0/")) return 13;
        if (norm.Contains("/lib/net6.0/")) return 14;
        if (norm.Contains("/lib/netcoreapp")) return 15;
        if (norm.Contains("/lib/netstandard2.1/")) return 16;
        if (norm.Contains("/lib/netstandard2.0/")) return 17;
        return 20;
    }

    private bool IsReferenceAssembly(string path) =>
        _refAssemblyCache.GetOrAdd(path, static p => ProbeIsReferenceAssembly(p));

    private static bool ProbeIsReferenceAssembly(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            using var pe = new PEReader(stream);
            if (!pe.HasMetadata) return true;
            var reader = pe.GetMetadataReader();
            if (!reader.IsAssembly) return true;

            foreach (var handle in reader.GetAssemblyDefinition().GetCustomAttributes())
            {
                var attr = reader.GetCustomAttribute(handle);
                StringHandle attrName = default;
                StringHandle attrNs = default;
                if (attr.Constructor.Kind == HandleKind.MemberReference)
                {
                    var mr = reader.GetMemberReference((MemberReferenceHandle)attr.Constructor);
                    if (mr.Parent.Kind == HandleKind.TypeReference)
                    {
                        var tr = reader.GetTypeReference((TypeReferenceHandle)mr.Parent);
                        attrName = tr.Name;
                        attrNs = tr.Namespace;
                    }
                }
                else if (attr.Constructor.Kind == HandleKind.MethodDefinition)
                {
                    var md = reader.GetMethodDefinition((MethodDefinitionHandle)attr.Constructor);
                    var td = reader.GetTypeDefinition(md.GetDeclaringType());
                    attrName = td.Name;
                    attrNs = td.Namespace;
                }

                if (!attrName.IsNil &&
                    reader.StringComparer.Equals(attrName, "ReferenceAssemblyAttribute") &&
                    reader.StringComparer.Equals(attrNs, "System.Runtime.CompilerServices"))
                {
                    return true;
                }
            }
            return false;
        }
        catch
        {
            return true;
        }
    }

    private static AssemblyName? ReadAssemblyName(string path)
    {
        try { return AssemblyName.GetAssemblyName(path); }
        catch { return null; }
    }
}
