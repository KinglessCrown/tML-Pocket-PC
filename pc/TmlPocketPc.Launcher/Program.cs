using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using MobileLauncher.Bootstrap.Compatibility;
using MobileLauncher.Bootstrap.Platform;
using MobileLauncher.Bootstrap.Runtime;
using TmlPocketPc.Launcher;

// Keep resolver and patch hooks rooted for the ENTIRE process lifetime because
// Terraria.MonoLaunch.Main spawns a foreground "Main Thread" and returns immediately!
DesktopAssemblyResolver? activeResolver = null;
IDisposable? activePatches = null;

try
{
    return RunLauncher(args, ref activeResolver, ref activePatches);
}
catch (Exception ex)
{
    Console.Error.WriteLine("[TmlPocketPc] Fatal launch error:");
    Console.Error.WriteLine(ex.ToString());
    return 1;
}

static int RunLauncher(string[] args, ref DesktopAssemblyResolver? activeResolver, ref IDisposable? activePatches)
{
    string? tmlArg = null;
    string? contentArg = null;
    string? dataArg = null;
    var passThroughArgs = new List<string>();

    for (int i = 0; i < args.Length; i++)
    {
        switch (args[i])
        {
            case "--tml" when i + 1 < args.Length:
                tmlArg = args[++i];
                break;
            case "--content" when i + 1 < args.Length:
                contentArg = args[++i];
                break;
            case "--data" when i + 1 < args.Length:
                dataArg = args[++i];
                break;
            case "--help":
            case "-h":
                Console.WriteLine("tML-Pocket-PC — Windows/Linux Port of tML-Pocket-Launcher");
                Console.WriteLine("Usage: TmlPocketPc [--tml <path-to-tModLoader.dll>] [--content <path-to-Terraria/Content>] [--data <save-root>] [-- <tml args>]");
                return 0;
            default:
                passThroughArgs.Add(args[i]);
                break;
        }
    }

    var tmlAssemblyPath = PlatformPaths.FindTmodLoaderAssembly(tmlArg ?? Environment.GetEnvironmentVariable("TML_TMODLOADER_ASSEMBLY"));
    if (tmlAssemblyPath is null)
    {
        Console.Error.WriteLine("[TmlPocketPc] Could not find tModLoader.dll. Pass --tml <path-to-tModLoader.dll> or install tModLoader via Steam.");
        return 1;
    }

    var contentRoot = PlatformPaths.FindTerrariaContent(contentArg ?? Environment.GetEnvironmentVariable("TML_ANDROID_CONTENT"));
    if (contentRoot is null)
    {
        Console.Error.WriteLine("[TmlPocketPc] Could not find Terraria Content/Images. Pass --content <path-to-Terraria/Content>.");
        return 1;
    }

    var tmlDir = Path.GetDirectoryName(Path.GetFullPath(tmlAssemblyPath))!;
    var gameRoot = Path.GetFullPath(dataArg ?? Environment.GetEnvironmentVariable("TML_ANDROID_GAME_ROOT") ?? PlatformPaths.DefaultDataRoot());
    var cacheRoot = Path.Combine(gameRoot, "cache");
    Directory.CreateDirectory(gameRoot);
    Directory.CreateDirectory(cacheRoot);

    Environment.SetEnvironmentVariable("TML_ANDROID_GAME_ROOT", gameRoot);
    Environment.SetEnvironmentVariable("TML_ANDROID_FILES", gameRoot);
    Environment.SetEnvironmentVariable("TML_ANDROID_CACHE", cacheRoot);
    Environment.SetEnvironmentVariable("TML_TMODLOADER_ASSEMBLY", tmlAssemblyPath);
    Environment.SetEnvironmentVariable("TML_ANDROID_CONTENT", contentRoot);
    Environment.SetEnvironmentVariable("TML_PC_PORT", "1");
    if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("TML_PERF_SUITE")))
        Environment.SetEnvironmentVariable("TML_PERF_SUITE", "1");

    // 0. Apply Desktop CPU Priority & Core Affinity requested by Settings -> Performance
    ApplyDesktopCpuSettings();

    // 1. Prepend tModLoader native libs so SDL2 / FNA3D / FAudio / steam_api64 resolve cleanly
    var nativeSubDir = OperatingSystem.IsWindows()
        ? Path.Combine(tmlDir, "Libraries", "Native", "Windows")
        : OperatingSystem.IsMacOS()
            ? Path.Combine(tmlDir, "Libraries", "Native", "OSX")
            : Path.Combine(tmlDir, "Libraries", "Native", "Linux");
    if (Directory.Exists(nativeSubDir))
    {
        var pathVar = OperatingSystem.IsWindows() ? "PATH" : "LD_LIBRARY_PATH";
        var existing = Environment.GetEnvironmentVariable(pathVar) ?? "";
        var sep = Path.PathSeparator;
        Environment.SetEnvironmentVariable(pathVar, string.IsNullOrEmpty(existing) ? nativeSubDir : nativeSubDir + sep + existing);
    }

    // 2. Load native Rust perf-core BEFORE initializing patches
    var appDir = AppContext.BaseDirectory;
    var perfCorePath = Path.Combine(appDir, PlatformPaths.NativePerfCoreName);
    IntPtr perfCoreHandle = IntPtr.Zero;
    if (File.Exists(perfCorePath))
    {
        NativeLibrary.TryLoad(perfCorePath, out perfCoreHandle);
        Console.WriteLine(perfCoreHandle != IntPtr.Zero
            ? $"[TmlPocketPc] Loaded native Rust perf-core: {perfCorePath}"
            : $"[TmlPocketPc] Warning: failed to load {perfCorePath}; running managed-only.");
    }
    else
    {
        Console.WriteLine($"[TmlPocketPc] Note: {PlatformPaths.NativePerfCoreName} not found next to host; running managed-only.");
    }

    // 3. Desktop tModLoader requires CurrentDirectory to be the tModLoader folder
    Directory.SetCurrentDirectory(tmlDir);

    // 4. Pass -savedirectory <gameRoot> so each profile uses isolated Mods/Worlds/Players/ModConfigs
    bool hasSaveDirArg = passThroughArgs.Any(a => a.Equals("-savedirectory", StringComparison.OrdinalIgnoreCase));
    if (!hasSaveDirArg)
    {
        passThroughArgs.Add("-savedirectory");
        passThroughArgs.Add(gameRoot);
    }

    // 4b. Decide Steam vs. Standalone No-Steam mode:
    //     By default, if Steam is not running OR TML_USE_STEAM_CLIENT != 1 (or -nosteam is passed),
    //     we install StandaloneSteamBypass (same runtime patch strategy as mobile tML-Pocket-Launcher)
    //     so you NEVER have to open Steam to play!
    bool explicitNoSteam = passThroughArgs.Any(a => a.Equals("-nosteam", StringComparison.OrdinalIgnoreCase));
    bool wantSteamClient = string.Equals(Environment.GetEnvironmentVariable("TML_USE_STEAM_CLIENT"), "1", StringComparison.Ordinal) && !explicitNoSteam;
    bool useStandaloneBypass = !wantSteamClient || !IsSteamClientRunning();

    if (!useStandaloneBypass)
    {
        Environment.SetEnvironmentVariable("SteamAppId", "1281930");
        Environment.SetEnvironmentVariable("SteamGameId", "1281930");
        Console.WriteLine("[TmlPocketPc] Steam Client mode active (SteamAppId=1281930).");
    }
    else
    {
        if (!explicitNoSteam) passThroughArgs.Add("-nosteam");
        Console.WriteLine("[TmlPocketPc] Standalone mode active — no Steam client required.");
    }

    // 5. Register process-lifetime OS-aware DesktopAssemblyResolver (NOT disposed on Main return!)
    var monoModDir = Path.Combine(appDir, "monomod");
    if (!Directory.Exists(monoModDir))
        monoModDir = GameAssemblyResolver.BundledCompatibilityDirectory;
    if (Directory.Exists(monoModDir))
        Environment.SetEnvironmentVariable("MONOMOD_PATH", monoModDir);

    activeResolver = new DesktopAssemblyResolver(tmlDir, Directory.Exists(monoModDir) ? monoModDir : null, perfCoreHandle);

    Console.WriteLine($"[TmlPocketPc] tModLoader: {tmlAssemblyPath}");
    Console.WriteLine($"[TmlPocketPc] Content:    {contentRoot}");
    Console.WriteLine($"[TmlPocketPc] Data Root:  {gameRoot}");
    Console.WriteLine($"[TmlPocketPc] Work Dir:   {tmlDir}");

    var gameAssembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(tmlAssemblyPath));

    // 6. Initialize PC-safe performance patches & optional StandaloneSteamBypass (kept alive until process exit!)
    IAndroidBridge bridge = new NullAndroidBridge(gameRoot, cacheRoot);
    activePatches = TryInitializePcPatches(appDir, perfCoreHandle, bridge, gameRoot, gameAssembly, contentRoot, useStandaloneBypass);

    var entryPoint = gameAssembly.EntryPoint
        ?? throw new InvalidOperationException("tModLoader.dll has no entry point.");

    Console.WriteLine("[TmlPocketPc] Launching tModLoader entry point...");
    try
    {
        object? result = entryPoint.GetParameters().Length == 0
            ? entryPoint.Invoke(null, null)
            : entryPoint.Invoke(null, new object?[] { passThroughArgs.ToArray() });
        return result is int exitCode ? exitCode : 0;
    }
    catch (TargetInvocationException tie) when (tie.InnerException is not null)
    {
        Console.Error.WriteLine("[TmlPocketPc] tModLoader threw an unhandled exception:");
        Console.Error.WriteLine(tie.InnerException.ToString());
        return 1;
    }
}

static bool IsSteamClientRunning()
{
    try
    {
        if (OperatingSystem.IsWindows())
            return Process.GetProcessesByName("steam").Length > 0;
        if (OperatingSystem.IsLinux())
            return Process.GetProcessesByName("steam").Length > 0 || Process.GetProcessesByName("steamwebhelper").Length > 0;
        if (OperatingSystem.IsMacOS())
            return Process.GetProcessesByName("steam_osx").Length > 0;
    }
    catch { }
    return false;
}

static void ApplyDesktopCpuSettings()
{
    try
    {
        var proc = Process.GetCurrentProcess();
        var cpuProfile = Environment.GetEnvironmentVariable("TML_CPU_PROFILE") ?? "balanced";
        var priority = cpuProfile switch
        {
            "power-saving" => ProcessPriorityClass.BelowNormal,
            "high" => ProcessPriorityClass.AboveNormal,
            "max" or "ultra" => ProcessPriorityClass.High,
            _ => ProcessPriorityClass.Normal
        };
        try
        {
            proc.PriorityClass = priority;
            Console.WriteLine($"[TmlPocketPc] CPU priority set to {priority} (profile={cpuProfile}).");
        }
        catch { }

        var coresEnv = Environment.GetEnvironmentVariable("TML_GAME_CORES");
        if (!string.IsNullOrWhiteSpace(coresEnv) &&
            !coresEnv.Equals("profile", StringComparison.OrdinalIgnoreCase) &&
            !coresEnv.Equals("system", StringComparison.OrdinalIgnoreCase))
        {
            long mask = 0;
            int maxBits = Math.Min(Environment.ProcessorCount, 63);
            foreach (var tok in coresEnv.Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                if (int.TryParse(tok.Trim(), out int cpu) && cpu >= 0 && cpu < maxBits)
                    mask |= (1L << cpu);
            }
            if (mask != 0 && (OperatingSystem.IsWindows() || OperatingSystem.IsLinux()))
            {
                proc.ProcessorAffinity = (IntPtr)mask;
                Console.WriteLine($"[TmlPocketPc] CPU core affinity mask set: 0x{mask:X} (cores={coresEnv}).");
            }
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[TmlPocketPc] CPU priority/affinity skipped: {ex.Message}");
    }
}

static IEnumerable<string> EnumerateNativeCandidates(string dir, string name)
{
    yield return Path.Combine(dir, name);
    if (OperatingSystem.IsWindows())
    {
        if (!name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            yield return Path.Combine(dir, name + ".dll");
    }
    else if (OperatingSystem.IsLinux())
    {
        if (!name.EndsWith(".so", StringComparison.OrdinalIgnoreCase))
            yield return Path.Combine(dir, name + ".so");
        if (!name.StartsWith("lib", StringComparison.Ordinal))
            yield return Path.Combine(dir, "lib" + name + ".so");
    }
}

[MethodImpl(MethodImplOptions.NoInlining)]
static IDisposable? TryInitializePcPatches(string appDir, IntPtr perfCoreHandle, IAndroidBridge bridge, string gameRoot, Assembly gameAssembly, string contentRoot, bool useStandaloneBypass)
{
    var disposables = new List<IDisposable>();
    if (useStandaloneBypass)
    {
        try
        {
            StandaloneSteamBypass.Install(gameAssembly, contentRoot, disposables);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[TmlPocketPc.NoSteam] Warning: standalone bypass partially skipped: {ex.Message}");
        }
    }
    try
    {
        var absPath = Path.Combine(appDir, "Pocket.Patches.Abstractions.dll");
        if (File.Exists(absPath))
            AssemblyLoadContext.Default.LoadFromAssemblyPath(absPath);

        var patchesPath = Path.Combine(appDir, "MobileLauncher.Patches.dll");
        if (!File.Exists(patchesPath))
        {
            Console.WriteLine("[TmlPocketPc] MobileLauncher.Patches.dll not found; launching stock tModLoader.");
            return null;
        }

        var patchesAsm = AssemblyLoadContext.Default.LoadFromAssemblyPath(patchesPath);
        if (perfCoreHandle != IntPtr.Zero)
        {
            NativeLibrary.SetDllImportResolver(patchesAsm, (libraryName, _, _) =>
                libraryName == "main" ? perfCoreHandle : IntPtr.Zero);
        }

        const BindingFlags staticFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;

        if (!string.Equals(Environment.GetEnvironmentVariable("TML_PERF_MOD_LOAD"), "0", StringComparison.Ordinal))
            TryInvoke(patchesAsm, "MobileLauncher.Patches.Performance.ModLoadFastPathPatch", "Initialize", staticFlags, Array.Empty<object?>(), "ModLoadFastPathPatch");

        var perfConfigPath = Path.Combine(gameRoot, "userdata", "PerfConfig.json");
        bool enableSuite = !string.Equals(Environment.GetEnvironmentVariable("TML_PERF_SUITE"), "0", StringComparison.Ordinal);
        TryInvoke(patchesAsm, "MobileLauncher.Patches.Performance.PerfPatchManager", "Initialize", staticFlags,
            new object?[] { bridge, enableSuite, perfConfigPath }, "PerfPatchManager");

        if (!string.Equals(Environment.GetEnvironmentVariable("TML_PERF_GC_TUNING"), "0", StringComparison.Ordinal))
        {
            TryInvoke(patchesAsm, "MobileLauncher.Patches.Performance.GcTuningPatch", "Initialize", staticFlags,
                new object?[] { bridge }, "GcTuningPatch");
        }

        // Frame rate cap patch if user selected 120 or Unlimited
        var capEnv = Environment.GetEnvironmentVariable("TML_GAME_FRAME_RATE_CAP");
        if (capEnv is "120" or "0")
        {
            TryInvoke(patchesAsm, "MobileLauncher.Patches.FrameRate.Patcher", "AttachBridge", staticFlags,
                new object?[] { bridge, int.Parse(capEnv) }, "FrameRate.AttachBridge");
            TryInvoke(patchesAsm, "MobileLauncher.Patches.FrameRate.Patcher", "Initialize", staticFlags,
                new object?[] { IntPtr.Zero, 0 }, "FrameRate.Initialize");
        }

        // FrameStatistics + GraphicsDevice.Present telemetry hook (for Benchmarks tab [MobilePerfStats])
        TryInvoke(patchesAsm, "MobileLauncher.Patches.Rendering.FrameStatistics", "Publish", staticFlags, Array.Empty<object?>(), "FrameStatistics.Publish");
        TryInvoke(patchesAsm, "MobileLauncher.Patches.Rendering.FrameStatistics", "InstallPhaseHooks", staticFlags, new object?[] { disposables }, "FrameStatistics.InstallPhaseHooks");
        TryHookDesktopPresentTelemetry(patchesAsm, disposables);

        Console.WriteLine($"[TmlPocketPc] PC performance patches initialized (config={perfConfigPath}).");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[TmlPocketPc] Warning: PC patch initialization partially skipped: {ex.Message}");
    }

    return new DisposableBag(disposables);
}

static void TryHookDesktopPresentTelemetry(Assembly patchesAsm, List<IDisposable> disposables)
{
    try
    {
        var fsType = patchesAsm.GetType("MobileLauncher.Patches.Rendering.FrameStatistics", throwOnError: false);
        var afterPresent = fsType?.GetMethod("AfterPresent", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        var fnaAsm = AppDomain.CurrentDomain.GetAssemblies()
            .FirstOrDefault(a => string.Equals(a.GetName().Name, "FNA", StringComparison.OrdinalIgnoreCase));
        var gdType = fnaAsm?.GetType("Microsoft.Xna.Framework.Graphics.GraphicsDevice", throwOnError: false);
        var presentMethod = gdType?.GetMethod("Present", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);

        if (afterPresent == null || presentMethod == null) return;

        var reportDelegate = afterPresent.CreateDelegate<Action<Action<int>, long>>();
        Action<int> noopFps = static _ => { };
        disposables.Add(new RuntimeMethodHook(presentMethod, (_, next) =>
        {
            long t0 = Stopwatch.GetTimestamp();
            var r = next();
            long elapsed = Stopwatch.GetTimestamp() - t0;
            reportDelegate(noopFps, elapsed);
            return r;
        }));
        Console.WriteLine("[TmlPocketPc] Desktop Present telemetry hook active ([MobilePerfStats] enabled).");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[TmlPocketPc] Present telemetry hook skipped: {ex.Message}");
    }
}

static void TryInvoke(Assembly asm, string typeName, string methodName, BindingFlags flags, object?[] args, string label)
{
    try
    {
        var type = asm.GetType(typeName, throwOnError: false);
        if (type == null) return;
        var methods = type.GetMethods(flags).Where(m => m.Name == methodName && m.GetParameters().Length == args.Length).ToList();
        if (methods.Count == 0) return;
        methods[0].Invoke(null, args);
    }
    catch (Exception ex)
    {
        var inner = ex is TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : ex;
        Console.WriteLine($"[TmlPocketPc] {label} skipped: {inner.Message}");
    }
}

sealed class DisposableBag(List<IDisposable> items) : IDisposable
{
    public void Dispose()
    {
        for (int i = items.Count - 1; i >= 0; i--)
        {
            try { items[i].Dispose(); } catch { }
        }
    }
}
