using Avalonia.Media;

namespace TmlPocketPc.App;

public sealed record LauncherPalette(
    string SkinId,
    string DisplayName,
    bool IsDark,
    IBrush Bg,
    IBrush Surface,
    IBrush SurfaceAlt,
    IBrush Selected,
    IBrush Ink,
    IBrush Muted,
    IBrush Edge,
    IBrush Accent,
    IBrush AccentInk,
    IBrush SteamTint,
    IBrush GogTint,
    IBrush ReadyTint,
    double CardRadius,
    double BorderWidth,
    bool HasTmlRim
);

/// <summary>
/// Ported directly from LauncherColors.kt & LauncherTheme.kt:
/// - "tml": 6dp crisp corners + 2dp outline & rim
/// - "forest" ("default"): 16dp soft corners + 1dp outline
/// - "liquid": 22dp glass squircle corners + translucent dark/light panels
/// </summary>
public static class LauncherTheme
{
    public static readonly (string Id, string Label, string Description)[] Skins =
    [
        ("tml", "tModLoader Blue", "Classic 6px sharp rim panels & sky-blue accents (LauncherTheme.kt tml)"),
        ("forest", "Forest", "16px soft botanical dark & light panels (LauncherTheme.kt default)"),
        ("liquid", "Liquid Glass", "22px translucent glass squircle cards & obsidian glow (LauncherTheme.kt liquid)")
    ];

    public static LauncherPalette Resolve(string? skin, bool dark)
    {
        var s = (skin ?? "tml").ToLowerInvariant();
        return (s, dark) switch
        {
            ("tml", true) => Make("tml", "tModLoader Blue", true,
                "#131B37", "#212B4F", "#1A2342", "#34477E", "#F1F5FF", "#BEC9EE", "#465889", "#A9C6FF", "#131B37", 6, 2, true),
            ("tml", false) => Make("tml", "tModLoader Blue", false,
                "#E4ECF8", "#F6F9FF", "#ECF2FC", "#DDE7F7", "#1D2A47", "#53648A", "#8B9BB6", "#4369A6", "#FFFFFF", 6, 2, true),

            ("liquid", true) => Make("liquid", "Liquid Glass", true,
                "#080B13", "#CC181C28", "#AA121622", "#38223851", "#E8ECF5", "#98A2B8", "#333743", "#3898FF", "#080B13", 22, 1, false),
            ("liquid", false) => Make("liquid", "Liquid Glass", false,
                "#EEF1F8", "#E6F7F8FC", "#D8EDF0F7", "#DBEAFF", "#1C1F26", "#586074", "#D3D7E0", "#007AFF", "#FFFFFF", 22, 1, false),

            (_, true) => Make("forest", "Forest", true,
                "#151C19", "#1D2721", "#18211C", "#2C3C2A", "#EEF3E8", "#A1B09F", "#364337", "#B9D497", "#151C19", 16, 1, false),
            (_, false) => Make("forest", "Forest", false,
                "#F3F5F0", "#FFFFFF", "#EEF2EB", "#E9F0E5", "#1C2D25", "#68766D", "#D6DDD3", "#2E674D", "#FFFFFF", 16, 1, false),
        };
    }

    private static LauncherPalette Make(
        string id, string name, bool dark,
        string bg, string surface, string surfaceAlt, string selected,
        string ink, string muted, string edge, string accent, string accentInk,
        double radius, double borderWidth, bool tmlRim)
    {
        return new LauncherPalette(
            id, name, dark,
            Brush(bg), Brush(surface), Brush(surfaceAlt), Brush(selected),
            Brush(ink), Brush(muted), Brush(edge), Brush(accent), Brush(accentInk),
            Brush(dark ? "#22537A" : "#256699"),
            Brush(dark ? "#663D7D" : "#7B4A99"),
            Brush(dark ? "#25494A" : "#2E7D5B"),
            radius, borderWidth, tmlRim
        );
    }

    public static IBrush Brush(string hex) => new SolidColorBrush(Color.Parse(hex));
}
