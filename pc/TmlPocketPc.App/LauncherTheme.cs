using Avalonia;
using Avalonia.Media;

namespace TmlPocketPc.App;

public sealed record LauncherPalette(
    string SkinId,
    string DisplayName,
    bool IsDark,
    IBrush Bg,
    Color BgTopColor,
    Color BgBottomColor,
    IBrush Surface,
    IBrush SurfaceAlt,
    IBrush Selected,
    IBrush Ink,
    IBrush Muted,
    IBrush Edge,
    IBrush GlassEdgeGradient,
    IBrush GlassSheenGradient,
    IBrush Accent,
    IBrush AccentInk,
    IBrush SteamTint,
    IBrush GogTint,
    IBrush ReadyTint,
    Color AmbientOrbA,
    Color AmbientOrbB,
    BoxShadows CardShadow,
    BoxShadows DockShadow,
    double CardRadius,
    double BorderWidth,
    bool HasTmlRim
);

public static class LauncherTheme
{
    public static readonly (string Id, string Label, string Description)[] Skins =
    [
        ("tml", "tModLoader Blue", "Layered deep navy cards, luminous 2px rims & sky-blue pills"),
        ("liquid", "Liquid Glass", "Animated flowing aurora orbs behind translucent frosted glass panels"),
        ("forest", "Forest", "Botanical Terraria emerald & cedar depth panels")
    ];

    public static LauncherPalette Resolve(string? skin, bool dark)
    {
        var s = (skin ?? "tml").ToLowerInvariant();
        return (s, dark) switch
        {
            ("tml", true) => Make("tml", "tModLoader Blue", true,
                bg: "#101730", bgTop: "#162044", bgBot: "#0C1226",
                surface: "#DE1D274A", surfaceAlt: "#CC151E3B", selected: "#EB32467D",
                ink: "#F1F5FF", muted: "#B6C4EC", edge: "#4A5E94",
                accent: "#9EC2FF", accentInk: "#0E1630",
                orbA: "#304884FF", orbB: "#263B2D7A",
                sheenTop: "#1CFFFFFF", edgeTop: "#669EC2FF", edgeBot: "#24465889",
                shadowHex: "#66040816", radius: 10, borderWidth: 1.5, tmlRim: true),

            ("tml", false) => Make("tml", "tModLoader Blue", false,
                bg: "#E4ECF8", bgTop: "#EDF3FC", bgBot: "#D9E4F5",
                surface: "#F2F7FAFF", surfaceAlt: "#E8ECF3FE", selected: "#D5E3F9",
                ink: "#1A2744", muted: "#4E6085", edge: "#9EB2D1",
                accent: "#3B62A3", accentInk: "#FFFFFF",
                orbA: "#386CA2F0", orbB: "#2891B8F5",
                sheenTop: "#70FFFFFF", edgeTop: "#AAFFFFFF", edgeBot: "#558CA4C7",
                shadowHex: "#24192C52", radius: 10, borderWidth: 1.5, tmlRim: true),

            ("liquid", true) => Make("liquid", "Liquid Glass", true,
                bg: "#090D18", bgTop: "#0F1629", bgBot: "#070A12",
                surface: "#9C171E30", surfaceAlt: "#82111726", selected: "#BA264166",
                ink: "#F0F4FC", muted: "#A3B0C9", edge: "#4DFFFFFF",
                accent: "#4EA4FF", accentInk: "#07101F",
                orbA: "#58368099", orbB: "#5082468F",
                sheenTop: "#2AFFFFFF", edgeTop: "#68FFFFFF", edgeBot: "#1AFFFFFF",
                shadowHex: "#7A00040D", radius: 20, borderWidth: 1.0, tmlRim: false),

            ("liquid", false) => Make("liquid", "Liquid Glass", false,
                bg: "#EDF1FA", bgTop: "#F3F6FD", bgBot: "#E3EAF7",
                surface: "#B8FFFFFF", surfaceAlt: "#99F4F7FC", selected: "#CCDAE9FF",
                ink: "#181C26", muted: "#515C73", edge: "#B8FFFFFF",
                accent: "#007AFF", accentInk: "#FFFFFF",
                orbA: "#6682D8E6", orbB: "#55E5ABDB",
                sheenTop: "#99FFFFFF", edgeTop: "#E6FFFFFF", edgeBot: "#44A8B8D0",
                shadowHex: "#26101C36", radius: 20, borderWidth: 1.0, tmlRim: false),

            (_, true) => Make("forest", "Forest", true,
                bg: "#121916", bgTop: "#19241E", bgBot: "#0E1411",
                surface: "#E01D2822", surfaceAlt: "#CC16201A", selected: "#EC2F4231",
                ink: "#EEF4E9", muted: "#9FB09E", edge: "#3C4E3F",
                accent: "#B8D892", accentInk: "#131C15",
                orbA: "#2E4F8A5B", orbB: "#2434523A",
                sheenTop: "#18FFFFFF", edgeTop: "#50B8D892", edgeBot: "#22364337",
                shadowHex: "#66050A07", radius: 16, borderWidth: 1.0, tmlRim: false),

            (_, false) => Make("forest", "Forest", false,
                bg: "#F1F5EE", bgTop: "#F6FAF3", bgBot: "#E6EDE1",
                surface: "#F2FFFFFF", surfaceAlt: "#E8EDF2EA", selected: "#DCEAD6",
                ink: "#1A2B23", muted: "#5F6E65", edge: "#C7D3C4",
                accent: "#2D6A4F", accentInk: "#FFFFFF",
                orbA: "#367BB889", orbB: "#26A4CF9E",
                sheenTop: "#78FFFFFF", edgeTop: "#CCFFFFFF", edgeBot: "#449DB09A",
                shadowHex: "#2017291E", radius: 16, borderWidth: 1.0, tmlRim: false),
        };
    }

    private static LauncherPalette Make(
        string id, string name, bool dark,
        string bg, string bgTop, string bgBot,
        string surface, string surfaceAlt, string selected,
        string ink, string muted, string edge,
        string accent, string accentInk,
        string orbA, string orbB,
        string sheenTop, string edgeTop, string edgeBot,
        string shadowHex, double radius, double borderWidth, bool tmlRim)
    {
        var edgeGrad = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(Color.Parse(edgeTop), 0.0),
                new GradientStop(Color.Parse(edgeBot), 1.0)
            }
        };

        var sheenGrad = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(Color.Parse(sheenTop), 0.0),
                new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.42),
                new GradientStop(Color.FromArgb(0, 255, 255, 255), 1.0)
            }
        };

        var shadowColor = Color.Parse(shadowHex);
        var cardShadow = new BoxShadows(new BoxShadow
        {
            OffsetX = 0,
            OffsetY = 8,
            Blur = 24,
            Spread = 0,
            Color = shadowColor
        });
        var dockShadow = new BoxShadows(new BoxShadow
        {
            OffsetX = 0,
            OffsetY = 12,
            Blur = 32,
            Spread = 1,
            Color = shadowColor
        });

        return new LauncherPalette(
            id, name, dark,
            Brush(bg), Color.Parse(bgTop), Color.Parse(bgBot),
            Brush(surface), Brush(surfaceAlt), Brush(selected),
            Brush(ink), Brush(muted), Brush(edge),
            edgeGrad, sheenGrad,
            Brush(accent), Brush(accentInk),
            Brush(dark ? "#1E4F78" : "#226196"),
            Brush(dark ? "#633A7B" : "#784599"),
            Brush(dark ? "#224C49" : "#2C7A59"),
            Color.Parse(orbA), Color.Parse(orbB),
            cardShadow, dockShadow,
            radius, borderWidth, tmlRim
        );
    }

    public static IBrush Brush(string hex) => new SolidColorBrush(Color.Parse(hex));
}
