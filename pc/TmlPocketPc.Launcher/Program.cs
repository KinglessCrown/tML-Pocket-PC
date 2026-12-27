using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using MobileLauncher.Bootstrap;
using MobileLauncher.Bootstrap.Platform;
using MobileLauncher.Bootstrap.Runtime;
using TmlPocketPc.Launcher;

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

var tmlAssembly = PlatformPaths.FindTmodLoaderAssembly(tmlArg ?? Environment.GetEnvironmentVariable("TML_TMODLOADER_ASSEMBLY"));
if (tmlAssembly is null)
{
    Console.Error.WriteLine("[TmlPocketPc] Could not find tModLoader.dll. Pass --tml "C:\path\to\tModLoader.dll" or install tModLoader via Steam.");
    return 1;
}

var contentRoot = PlatformPaths.FindTerrariaContent(contentArg ?? Environment.GetEnvironmentVariable("TML_ANDROID_CONTENT"));
if (contentRoot is null)
{
    Console.Error.WriteLine("[TmlPocketPc] Could not find Terraria Content/Images. Pass --content "C:\path\to\Terraria\Content".");
    return 1;
}

var gameRoot = Path.GetFullPath(dataArg ?? Environment.GetEnvironmentVariable("TML_ANDROID_GAME_ROOT") ?? PlatformPaths.DefaultDataRoot());
var cacheRoot = Path.Combine(gameRoot, "cache");
Directory.CreateDirectory(gameRoot);
Directory.CreateDirectory(cacheRoot);

Environment.SetEnvironmentVariable("TML_ANDROID_GAME_ROOT", gameRoot);
Environment.SetEnvironmentVariable("TML_ANDROID_FILES", gameRoot);
Environment.SetEnvironmentVariable("TML_ANDROID_CACHE", cacheRoot);
Environment.SetEnvironmentVariable("TML_TMODLOADER_ASSEMBLY", tmlAssembly);
Environment.SetEnvironmentVariable("TML_ANDROID_CONTENT", contentRoot);
Environment.SetEnvironmentVariable("TML_PC_PORT", "1");

// Map Android's DllImport("main") in MobileLauncher.Patches to desktop tml_perf_core.dll / libtml_perf_core.so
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

var patchesAssembly = typeof(MobileLauncher.Patches.Runtime.PatchSession).Assembly;
NativeLibrary.SetDllImportResolver(patchesAssembly, (libraryName, _, _) =>
{
    if (libraryName == "main" && perfCoreHandle != IntPtr.Zero)
        return perfCoreHandle;
    return IntPtr.Zero;
});

var compatibilityRoot = GameAssemblyResolver.BundledCompatibilityDirectory;
if (Directory.Exists(compatibilityRoot))
{
    Environment.SetEnvironmentVariable("MONOMOD_PATH", compatibilityRoot);
    AssemblyLoadContext.Default.Resolving += (_, name) =>
    {
        var path = Path.Combine(compatibilityRoot, name.Name + ".dll");
        return File.Exists(path) ? AssemblyLoadContext.Default.LoadFromAssemblyPath(path) : null;
    };
}

Console.WriteLine($"[TmlPocketPc] tModLoader: {tmlAssembly}");
Console.WriteLine($"[TmlPocketPc] Content:    {contentRoot}");
Console.WriteLine($"[TmlPocketPc] Data Root:  {gameRoot}");

IAndroidBridge bridge = new NullAndroidBridge(gameRoot, cacheRoot);
return GameBootstrap.Run(bridge, tmlAssembly, contentRoot, passThroughArgs.ToArray());
