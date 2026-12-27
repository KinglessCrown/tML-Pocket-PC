using System.Reflection;
using MobileLauncher.Bootstrap.Compatibility;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MonoMod.RuntimeDetour;

namespace TmlPocketPc.Launcher;

/// <summary>
/// Allows tModLoader 1.4.4 to launch standalone on Windows/Linux without the Steam client running,
/// using the exact same runtime adapter strategy as mobile tML-Pocket-Launcher's ImportedGameCompatibility.
/// </summary>
internal static class StandaloneSteamBypass
{
    private const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

    public static void Install(Assembly game, string contentRoot, List<IDisposable> hooks)
    {
        Console.WriteLine("[TmlPocketPc.NoSteam] Installing standalone no-Steam compatibility hooks...");

        // 1. Force InstallVerifier.Startup to treat installation as GOG with validated local Terraria Content
        TryPatch(game, "Terraria.ModLoader.Engine.InstallVerifier", "Startup", (_, _) =>
        {
            var verifier = game.GetType("Terraria.ModLoader.Engine.InstallVerifier", throwOnError: false);
            if (verifier != null)
            {
                var dist = verifier.GetField("DistributionPlatform", Flags);
                if (dist != null)
                    dist.SetValue(null, Enum.Parse(dist.FieldType, "GoG"));

                var vanillaExe = verifier.GetField("vanillaExePath", Flags);
                if (vanillaExe != null)
                {
                    var parent = Directory.GetParent(contentRoot)?.FullName ?? contentRoot;
                    vanillaExe.SetValue(null, Path.Combine(parent, "Terraria.exe"));
                }
            }
            Console.WriteLine($"[TmlPocketPc.NoSteam] InstallVerifier bypassed (GoG mode, content={contentRoot}).");
            return null;
        }, hooks);

        // 2. Point Main.InitTMLContentManager directly at our validated Terraria/Content folder + local overrides
        TryPatch(game, "Terraria.Main", "InitTMLContentManager", (args, next) =>
        {
            try
            {
                ConfigureContentManager(game, args[0]!, contentRoot);
                return null;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[TmlPocketPc.NoSteam] Custom ContentManager fallback to stock: {ex.Message}");
                return next();
            }
        }, hooks);

        // 3. Force SocialAPI.Initialize(SocialMode.None) so CoreSocialModule / SteamAPI.Init() is NEVER called
        TryPatch(game, "Terraria.Social.SocialAPI", "Initialize", (args, next) =>
        {
            var method = FindMethod(game, "Terraria.Social.SocialAPI", "Initialize");
            if (method != null && args.Length > 0)
            {
                var paramType = method.GetParameters()[0].ParameterType;
                var enumType = Nullable.GetUnderlyingType(paramType) ?? paramType;
                if (enumType.IsEnum)
                    args[0] = Enum.Parse(enumType, "None");
            }
            Console.WriteLine("[TmlPocketPc.NoSteam] SocialAPI forced to SocialMode.None (no Steam client required).");
            return next();
        }, hooks);

        // 4. Patch SteamedWraps.Initialize & TryInitViaGameServer so Workshop tags initialize without Steam
        TryPatch(game, "Terraria.Social.Steam.SteamedWraps", "Initialize", (_, _) =>
        {
            var workshop = game.GetType("Terraria.Social.Steam.SteamedWraps", throwOnError: false);
            if (workshop != null)
            {
                foreach (var propName in new[] { "SteamClient", "SteamAvailable" })
                    workshop.GetProperty(propName, Flags)?.SetValue(null, false);
                workshop.GetMethod("InitializeModTags", Flags, null, Type.EmptyTypes, null)?.Invoke(null, null);
            }
            Console.WriteLine("[TmlPocketPc.NoSteam] SteamedWraps initialized in standalone launcher mode.");
            return null;
        }, hooks);

        TryPatch(game, "Terraria.Social.Steam.SteamedWraps", "TryInitViaGameServer", (_, _) => false, hooks);

        // 5. Prevent ModOrganizer abnormal Steam Workshop check from failing without Steam
        TryPatch(game, "Terraria.ModLoader.Core.ModOrganizer", "DetectAbnormalSteamWorkshopDownloads", (args, _) =>
        {
            if (args.Length >= 3)
            {
                args[0] = null;
                args[1] = string.Empty;
                args[2] = string.Empty;
            }
            return string.Empty;
        }, hooks);

        // 6. Guard Steamworks.NET native probes so no mod can trigger SteamAPI.Init() / IsSteamRunning()
        InstallSteamworksGuards(hooks);
    }

    private static void ConfigureContentManager(Assembly gameAssembly, object game, string contentDirectory)
    {
        if (gameAssembly.GetType("Terraria.Main", throwOnError: true)!
                .GetField("dedServ", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                ?.GetValue(null) is true)
        {
            return;
        }

        const BindingFlags instFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var contentProperty = game.GetType().GetProperty("Content", instFlags)
            ?? throw new NotSupportedException("Game has no Content property.");
        var previous = contentProperty.GetValue(game)
            ?? throw new NotSupportedException("Game Content manager is null.");
        var provider = previous.GetType().GetProperty("ServiceProvider", instFlags)!.GetValue(previous);
        var managerType = gameAssembly.GetType("Terraria.ModLoader.Engine.TMLContentManager", throwOnError: true)!;
        var localContent = Path.GetFullPath("Content");
        object? overrides = null;
        if (Directory.Exists(Path.Combine(localContent, "Images")))
        {
            overrides = Activator.CreateInstance(managerType, instFlags, null, [provider, localContent, null], null);
        }

        var manager = Activator.CreateInstance(managerType, instFlags, null,
            [provider, Path.GetFullPath(contentDirectory), overrides], null);
        contentProperty.SetValue(game, manager);
    }

    private static void InstallSteamworksGuards(List<IDisposable> hooks)
    {
        Assembly? steamworks = null;
        try
        {
            steamworks = AppDomain.CurrentDomain.GetAssemblies()
                .FirstOrDefault(a => string.Equals(a.GetName().Name, "Steamworks.NET", StringComparison.OrdinalIgnoreCase))
                ?? Assembly.Load("Steamworks.NET");
        }
        catch { return; }

        if (steamworks == null) return;

        var targets = new (string TypeName, string MethodName)[]
        {
            ("Steamworks.SteamAPI", "IsSteamRunning"),
            ("Steamworks.SteamAPI", "Init"),
            ("Steamworks.SteamAPI", "InitSafe"),
            ("Steamworks.SteamAPI", "GetHSteamUser"),
            ("Steamworks.SteamAPI", "GetHSteamPipe"),
            ("Steamworks.SteamGameServer", "GetHSteamUser"),
            ("Steamworks.SteamGameServer", "GetHSteamPipe"),
        };

        int guarded = 0;
        foreach (var (typeName, methodName) in targets)
        {
            var method = steamworks.GetType(typeName)?.GetMethod(methodName, Flags, null, Type.EmptyTypes, null);
            if (method == null || method.ReturnType == typeof(void)) continue;
            try
            {
                hooks.Add(new ILHook(method, il =>
                {
                    var cursor = new ILCursor(il);
                    if (method.ReturnType == typeof(bool))
                    {
                        cursor.Emit(OpCodes.Ldc_I4_0);
                        cursor.Emit(OpCodes.Ret);
                        return;
                    }
                    if (method.ReturnType.IsValueType)
                    {
                        var local = new VariableDefinition(il.Import(method.ReturnType));
                        il.Body.Variables.Add(local);
                        il.Body.InitLocals = true;
                        cursor.Emit(OpCodes.Ldloca, local);
                        cursor.Emit(OpCodes.Initobj, il.Import(method.ReturnType));
                        cursor.Emit(OpCodes.Ldloc, local);
                        cursor.Emit(OpCodes.Ret);
                    }
                }));
                guarded++;
            }
            catch { }
        }
        if (guarded > 0)
            Console.WriteLine($"[TmlPocketPc.NoSteam] Guarded {guarded} Steamworks.NET probe(s).");
    }

    private static MethodInfo? FindMethod(Assembly game, string typeName, string methodName) =>
        game.GetType(typeName, throwOnError: false)?.GetMethod(methodName, Flags);

    private static void TryPatch(Assembly game, string typeName, string methodName, Func<object?[], Func<object?>, object?> handler, List<IDisposable> hooks)
    {
        try
        {
            var method = FindMethod(game, typeName, methodName);
            if (method == null) return;
            hooks.Add(new RuntimeMethodHook(method, handler));
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[TmlPocketPc.NoSteam] Hook {typeName}.{methodName} skipped: {ex.Message}");
        }
    }
}
