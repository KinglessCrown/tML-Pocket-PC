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
    double CardRadius
);

public static class LauncherTheme
{
    public static readonly (string Id, string Label, string Description)[] Skins =
    [
        ("tml", "tModLoader Blue", "Deep navy panels & sky-blue pill buttons (mobile default)"),
        ("forest", "Forest", "Terraria forest dark & light botanical palette"),
        ("liquid", "Liquid Glass", "Ultra-dark obsidian with luminous blue accents")
    ];

    public static LauncherPalette Resolve(string? skin, bool dark)
    {
        var s = (skin ?? "tml").ToLowerInvariant();
        return (s, dark) switch
        {
            ("tml", true) => Make("tml", "tModLoader Blue", true,
                "#131B37", "#1D2647", "#17203D", "#34477E", "#F1F5FF", "#BEC9EE", "#465889", "#A9C6FF", "#131B37", 14),
            ("tml", false) => Make("tml", "tModLoader Blue", false,
                "#E4ECF8", "#F6F9FF", "#ECF2FC", "#DDE7F7", "#1D2A47", "#53648A", "#B7C5DF", "#4369A6", "#FFFFFF", 14),

            ("liquid", true) => Make("liquid", "Liquid Glass", true,
                "#080B13", "#141824", "#101420", "#223851", "#E8ECF5", "#98A2B8", "#2F3545", "#3898FF", "#080B13", 18),
            ("liquid", false) => Make("liquid", "Liquid Glass", false,
                "#EEF1F8", "#F7F8FC", "#EDF0F7", "#DBEAFF", "#1C1F26", "#586074", "#D3D7E0", "#007AFF", "#FFFFFF", 18),

            (_, true) => Make("forest", "Forest", true,
                "#151C19", "#1D2721", "#18211C", "#2C3C2A", "#EEF3E8", "#A1B09F", "#364337", "#B9D497", "#151C19", 16),
            (_, false) => Make("forest", "Forest", false,
                "#F3F5F0", "#FFFFFF", "#EEF2EB", "#E9F0E5", "#1C2D25", "#68766D", "#D6DDD3", "#2E674D", "#FFFFFF", 16),
        };
    }

    private static LauncherPalette Make(
        string id, string name, bool dark,
        string bg, string surface, string surfaceAlt, string selected,
        string ink, string muted, string edge, string accent, string accentInk, double radius)
    {
        return new LauncherPalette(
            id, name, dark,
            Brush(bg), Brush(surface), Brush(surfaceAlt), Brush(selected),
            Brush(ink), Brush(muted), Brush(edge), Brush(accent), Brush(accentInk),
            Brush(dark ? "#22537A" : "#256699"),
            Brush(dark ? "#663D7D" : "#7B4A99"),
            Brush(dark ? "#25494A" : "#2E7D5B"),
            radius
        );
    }

    public static IBrush Brush(string hex) => new SolidColorBrush(Color.Parse(hex));
}
