using System.Collections.Concurrent;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;
using System.Runtime.Loader;

namespace TmlPocketPc.Launcher;

/// <summary>
/// Process-lifetime OS-aware managed & native library resolver for desktop Windows/Linux tModLoader.
/// Stays registered after Terraria.MonoLaunch.Main spawns its foreground Main Thread and returns.
/// </summary>
internal sealed class DesktopAssemblyResolver
{
    private readonly string _tmlDir;
    private readonly string? _monoModDir;
    private readonly IntPtr _perfCoreHandle;
    private readonly Lazy<Dictionary<string, string[]>> _managedIndex;
    private readonly Lazy<Dictionary<string, string[]>> _nativeIndex;
    private readonly ConcurrentDictionary<string, bool> _refAssemblyCache = new(StringComparer.OrdinalIgnoreCase);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr AddDllDirectory(string newDirectory);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetDefaultDllDirectories(uint directoryFlags);

    private const uint LOAD_LIBRARY_SEARCH_DEFAULT_DIRS = 0x00001000;

    public DesktopAssemblyResolver(string tmlDir, string? monoModDir, IntPtr perfCoreHandle)
    {
        _tmlDir = Path.GetFullPath(tmlDir);
        _monoModDir = string.IsNullOrWhiteSpace(monoModDir) ? null : Path.GetFullPath(monoModDir);
        _perfCoreHandle = perfCoreHandle;

        _managedIndex = new Lazy<Dictionary<string, string[]>>(BuildManagedIndex, LazyThreadSafetyMode.ExecutionAndPublication);
        _nativeIndex = new Lazy<Dictionary<string, string[]>>(BuildNativeIndex, LazyThreadSafetyMode.ExecutionAndPublication);

        RegisterNativeSearchDirectories();

        AssemblyLoadContext.Default.Resolving += OnResolving;
        AssemblyLoadContext.Default.ResolvingUnmanagedDll += OnResolvingUnmanaged;
        AppDomain.CurrentDomain.AssemblyResolve += OnAssemblyResolve;
    }

    private void RegisterNativeSearchDirectories()
    {
        var dirs = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddDir(string d)
        {
            if (Directory.Exists(d) && seen.Add(Path.GetFullPath(d)))
                dirs.Add(Path.GetFullPath(d));
        }

        if (OperatingSystem.IsWindows())
            AddDir(Path.Combine(_tmlDir, "Libraries", "Native", "Windows"));
        else if (OperatingSystem.IsLinux())
            AddDir(Path.Combine(_tmlDir, "Libraries", "Native", "Linux"));
        else if (OperatingSystem.IsMacOS())
            AddDir(Path.Combine(_tmlDir, "Libraries", "Native", "OSX"));

        // Include all OS-matching native folders under Libraries (e.g. Libraries/steamworks.net.anycpu/.../runtimes/win-x64/native)
        foreach (var paths in _nativeIndex.Value.Values)
        {
            foreach (var p in paths)
            {
                var dir = Path.GetDirectoryName(p);
                if (!string.IsNullOrEmpty(dir)) AddDir(dir);
            }
        }
        AddDir(_tmlDir);

        if (dirs.Count == 0) return;

        var pathVar = OperatingSystem.IsWindows() ? "PATH" : "LD_LIBRARY_PATH";
        var existing = Environment.GetEnvironmentVariable(pathVar) ?? "";
        var joined = string.Join(Path.PathSeparator, dirs);
        Environment.SetEnvironmentVariable(pathVar, string.IsNullOrEmpty(existing) ? joined : joined + Path.PathSeparator + existing);

        if (OperatingSystem.IsWindows())
        {
            try
            {
                SetDefaultDllDirectories(LOAD_LIBRARY_SEARCH_DEFAULT_DIRS);
                foreach (var d in dirs)
                    AddDllDirectory(d);
            }
            catch { }
        }
        Console.WriteLine($"[TmlPocketPc.Resolver] Registered {dirs.Count} native library director(y/ies).");
    }

    private IntPtr OnResolvingUnmanaged(Assembly requestingAssembly, string unmanagedDllName)
    {
        if (unmanagedDllName == "main" && _perfCoreHandle != IntPtr.Zero)
            return _perfCoreHandle;

        foreach (var candidateName in ExpandNativeNames(unmanagedDllName))
        {
            if (_nativeIndex.Value.TryGetValue(candidateName, out var paths))
            {
                foreach (var path in paths)
                {
                    if (NativeLibrary.TryLoad(path, out var handle))
                    {
                        Console.WriteLine($"[TmlPocketPc.Resolver] Native resolved '{unmanagedDllName}' -> {path}");
                        return handle;
                    }
                }
            }
        }
        return IntPtr.Zero;
    }

    private static IEnumerable<string> ExpandNativeNames(string rawName)
    {
        var fileName = Path.GetFileName(rawName);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        bool Yield(string s) => seen.Add(s);

        if (Yield(fileName)) yield return fileName;

        if (OperatingSystem.IsWindows())
        {
            // Steamworks.NET.AnyCPU P/Invokes "steam_api" and expects steam_api64.dll on 64-bit Windows
            if (fileName.Equals("steam_api", StringComparison.OrdinalIgnoreCase) ||
                fileName.Equals("steam_api.dll", StringComparison.OrdinalIgnoreCase))
            {
                if (Environment.Is64BitProcess && Yield("steam_api64.dll"))
                    yield return "steam_api64.dll";
                if (Yield("steam_api.dll"))
                    yield return "steam_api.dll";
            }

            if (!fileName.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            {
                if (Yield(fileName + ".dll")) yield return fileName + ".dll";
                if (Environment.Is64BitProcess && !fileName.EndsWith("64", StringComparison.OrdinalIgnoreCase) && Yield(fileName + "64.dll"))
                    yield return fileName + "64.dll";
            }
        }
        else if (OperatingSystem.IsLinux())
        {
            if (fileName.Equals("steam_api", StringComparison.OrdinalIgnoreCase) ||
                fileName.Equals("steam_api64", StringComparison.OrdinalIgnoreCase))
            {
                if (Yield("libsteam_api.so")) yield return "libsteam_api.so";
            }
            if (!fileName.EndsWith(".so", StringComparison.OrdinalIgnoreCase))
            {
                if (Yield(fileName + ".so")) yield return fileName + ".so";
                if (!fileName.StartsWith("lib", StringComparison.Ordinal) && Yield("lib" + fileName + ".so"))
                    yield return "lib" + fileName + ".so";
            }
        }
        else if (OperatingSystem.IsMacOS())
        {
            if (!fileName.EndsWith(".dylib", StringComparison.OrdinalIgnoreCase))
            {
                if (Yield(fileName + ".dylib")) yield return fileName + ".dylib";
                if (!fileName.StartsWith("lib", StringComparison.Ordinal) && Yield("lib" + fileName + ".dylib"))
                    yield return "lib" + fileName + ".dylib";
            }
        }
    }

    private Assembly? OnAssemblyResolve(object? sender, ResolveEventArgs args)
    {
        try { return OnResolving(AssemblyLoadContext.Default, new AssemblyName(args.Name)); }
        catch { return null; }
    }

    private Assembly? OnResolving(AssemblyLoadContext context, AssemblyName requested)
    {
        var name = requested.Name;
        if (string.IsNullOrEmpty(name) || name.AsSpan().IndexOfAny('/', '\\', ':') >= 0)
            return null;
        if (name.EndsWith(".resources", StringComparison.OrdinalIgnoreCase))
            return null;

        for (int attempt = 0; attempt < 4; attempt++)
        {
            var path = FindBestManagedPath(requested);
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
                var loaded = AppDomain.CurrentDomain.GetAssemblies()
                    .FirstOrDefault(a => string.Equals(a.GetName().Name, name, StringComparison.OrdinalIgnoreCase));
                if (loaded != null) return loaded;
                _refAssemblyCache[path] = true;
            }
        }
        return null;
    }

    private string? FindBestManagedPath(AssemblyName requested)
    {
        var name = requested.Name!;
        var version = requested.Version;
        var token = requested.GetPublicKeyToken();
        string? tokenMatchFallback = null;
        string? nameMatchFallback = null;

        foreach (var path in EnumerateManagedCandidates(name + ".dll"))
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

    private IEnumerable<string> EnumerateManagedCandidates(string fileName)
    {
        if (_monoModDir != null)
        {
            var mm = Path.Combine(_monoModDir, fileName);
            if (File.Exists(mm)) yield return mm;
        }

        var local = Path.Combine(_tmlDir, fileName);
        if (File.Exists(local)) yield return local;

        if (_managedIndex.Value.TryGetValue(fileName, out var indexed))
        {
            foreach (var p in indexed)
                yield return p;
        }
    }

    private Dictionary<string, string[]> BuildManagedIndex()
    {
        var libDir = Path.Combine(_tmlDir, "Libraries");
        if (!Directory.Exists(libDir))
            return new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

        return Directory.EnumerateFiles(libDir, "*.dll", SearchOption.AllDirectories)
            .Where(IsCompatibleForCurrentOs)
            .Where(p => !p.Replace('\\', '/').Contains("/native/", StringComparison.OrdinalIgnoreCase))
            .GroupBy(p => Path.GetFileName(p)!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => g.OrderBy(GetManagedPriority).ThenBy(p => p, StringComparer.OrdinalIgnoreCase).ToArray(),
                StringComparer.OrdinalIgnoreCase);
    }

    private Dictionary<string, string[]> BuildNativeIndex()
    {
        var ext = OperatingSystem.IsWindows() ? "*.dll" : OperatingSystem.IsMacOS() ? "*.dylib" : "*.so*";
        var candidates = new List<string>();

        if (Directory.Exists(_tmlDir))
        {
            foreach (var f in Directory.EnumerateFiles(_tmlDir, ext, SearchOption.TopDirectoryOnly))
                candidates.Add(f);
        }

        var libDir = Path.Combine(_tmlDir, "Libraries");
        if (Directory.Exists(libDir))
        {
            foreach (var f in Directory.EnumerateFiles(libDir, ext, SearchOption.AllDirectories))
            {
                var norm = f.Replace('\\', '/');
                if (!norm.Contains("/native/", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!IsNativeCompatibleForCurrentOs(norm))
                    continue;
                candidates.Add(f);
            }
        }

        return candidates
            .GroupBy(p => Path.GetFileName(p)!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => g.OrderBy(GetNativePriority).ThenBy(p => p, StringComparer.OrdinalIgnoreCase).ToArray(),
                StringComparer.OrdinalIgnoreCase);
    }

    private static bool IsNativeCompatibleForCurrentOs(string normPath)
    {
        var lower = normPath.ToLowerInvariant();
        if (OperatingSystem.IsWindows())
        {
            if (lower.Contains("/native/linux") || lower.Contains("/native/osx") || lower.Contains("/runtimes/linux") || lower.Contains("/runtimes/osx"))
                return false;
            if (Environment.Is64BitProcess && (lower.Contains("/win-x86/") || lower.Contains("/win-arm")))
                return false;
            return true;
        }
        if (OperatingSystem.IsLinux())
        {
            if (lower.Contains("/native/windows") || lower.Contains("/native/osx") || lower.Contains("/runtimes/win") || lower.Contains("/runtimes/osx"))
                return false;
            if (Environment.Is64BitProcess && (lower.Contains("/linux-x86/") || lower.Contains("/linux-arm")))
                return false;
            return true;
        }
        return true;
    }

    private static int GetNativePriority(string path)
    {
        var lower = path.Replace('\\', '/').ToLowerInvariant();
        if (OperatingSystem.IsWindows())
        {
            if (lower.Contains("/native/windows/")) return 0;
            if (lower.Contains("/runtimes/win-x64/native/")) return 1;
            if (lower.Contains("/runtimes/win/native/")) return 2;
        }
        else if (OperatingSystem.IsLinux())
        {
            if (lower.Contains("/native/linux/")) return 0;
            if (lower.Contains("/runtimes/linux-x64/native/")) return 1;
            if (lower.Contains("/runtimes/linux/native/")) return 2;
        }
        return 5;
    }

    private static bool IsCompatibleForCurrentOs(string path)
    {
        var norm = path.Replace('\\', '/');
        if (norm.Contains("/ref/", StringComparison.OrdinalIgnoreCase)) return false;
        if (norm.Contains("/analyzers/", StringComparison.OrdinalIgnoreCase)) return false;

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

    private static int GetManagedPriority(string path)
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
