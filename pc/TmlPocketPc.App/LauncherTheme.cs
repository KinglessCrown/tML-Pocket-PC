using Avalonia.Media;

namespace TmlPocketPc.App;

public sealed record LauncherPalette(
    string Id,
    string DisplayName,
    IBrush Bg,
    IBrush Panel,
    IBrush Selected,
    IBrush Ink,
    IBrush Muted,
    IBrush Edge,
    IBrush Accent,
    IBrush AccentInk
);

public static class LauncherTheme
{
    public static readonly LauncherPalette Forest = new(
        "forest", "Forest (Default)",
        new SolidColorBrush(Color.Parse("#151C19")),
        new SolidColorBrush(Color.Parse("#1D2721")),
        new SolidColorBrush(Color.Parse("#2C3C2A")),
        new SolidColorBrush(Color.Parse("#EEF3E8")),
        new SolidColorBrush(Color.Parse("#A1B09F")),
        new SolidColorBrush(Color.Parse("#364337")),
        new SolidColorBrush(Color.Parse("#B9D497")),
        new SolidColorBrush(Color.Parse("#151C19"))
    );

    public static readonly LauncherPalette TmlBlue = new(
        "tml", "tModLoader Blue",
        new SolidColorBrush(Color.Parse("#131B37")),
        new SolidColorBrush(Color.Parse("#212B4F")),
        new SolidColorBrush(Color.Parse("#34477E")),
        new SolidColorBrush(Color.Parse("#F1F5FF")),
        new SolidColorBrush(Color.Parse("#BEC9EE")),
        new SolidColorBrush(Color.Parse("#465889")),
        new SolidColorBrush(Color.Parse("#A9C6FF")),
        new SolidColorBrush(Color.Parse("#131B37"))
    );

    public static readonly LauncherPalette LiquidGlass = new(
        "liquid", "Liquid Glass",
        new SolidColorBrush(Color.Parse("#080B13")),
        new SolidColorBrush(Color.Parse("#181C28")),
        new SolidColorBrush(Color.Parse("#223851")),
        new SolidColorBrush(Color.Parse("#E8ECF5")),
        new SolidColorBrush(Color.Parse("#98A2B8")),
        new SolidColorBrush(Color.Parse("#333743")),
        new SolidColorBrush(Color.Parse("#3898FF")),
        new SolidColorBrush(Color.Parse("#080B13"))
    );

    public static readonly LauncherPalette[] All = [Forest, TmlBlue, LiquidGlass];

    public static LauncherPalette Resolve(string? skin) => skin?.ToLowerInvariant() switch
    {
        "tml" => TmlBlue,
        "liquid" => LiquidGlass,
        _ => Forest
    };
}
