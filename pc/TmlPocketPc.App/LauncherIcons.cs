using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace TmlPocketPc.App;

public static class LauncherIcons
{
    public const string Home = "M4,6h16M4,12h16M4,18h16";
    public const string Game = "M7 7h10c3 0 5 10 3 12-1 1-4-3-5-3H9c-1 0-4 4-5 3C2 17 4 7 7 7Z M8 10v5m-2.5-2.5h5M16 11h.01M18 14h.01";
    public const string Mod = "M3,3h18v7h-18zM3,14h9v7h-9zM16,14h5v7h-5z";
    public const string Wrench = "M14.5,6.5l3,3l4,-4a6,6 0,0 1,-7.7,7.7l-7.6,7.6a2.5,2.5 0,0 1,-3.5,-3.5l7.6,-7.6A6,6 0,0 1,18.5,2.5z";
    public const string Sliders = "M4 3v18M12 3v18M20 3v18M1 8h6m2 8h6m2-10h6";
    public const string Settings = "M12.22 2h-.44a2 2 0 0 0-2 2v.18a2 2 0 0 1-1 1.73l-.43.25a2 2 0 0 1-2 0l-.15-.08a2 2 0 0 0-2.73.73l-.22.38a2 2 0 0 0 .73 2.73l.15.1a2 2 0 0 1 1 1.72v.51a2 2 0 0 1-1 1.74l-.15.09a2 2 0 0 0-.73 2.73l.22.38a2 2 0 0 0 2.73.73l.15-.08a2 2 0 0 1 2 0l.43.25a2 2 0 0 1 1 1.73V20a2 2 0 0 0 2 2h.44a2 2 0 0 0 2-2v-.18a2 2 0 0 1 1-1.73l.43-.25a2 2 0 0 1 2 0l.15.08a2 2 0 0 0 2.73-.73l.22-.39a2 2 0 0 0-.73-2.73l-.15-.08a2 2 0 0 1-1-1.74v-.5a2 2 0 0 1 1-1.74l.15-.09a2 2 0 0 0 .73-2.73l-.22-.38a2 2 0 0 0-2.73-.73l-.15.08a2 2 0 0 1-2 0l-.43-.25a2 2 0 0 1-1-1.73V4a2 2 0 0 0-2-2z M9,12a3,3 0,1 0,6,0a3,3 0,1 0,-6,0";
    public const string Download = "M12 3v12m-5-5 5 5 5-5M4 16v5h16v-5";
    public const string Info = "M3,12a9,9 0,1 0,18,0a9,9 0,1 0,-18,0 M12 11v6m0-10h.01";
    public const string Search = "M17 17l5 5 M18 10a8 8 0 1 1-16 0a8 8 0 1 1 16 0";
    public const string Folder = "M3 6a2 2 0 0 1 2-2h5l2 3h7a2 2 0 0 1 2 2v11H3Z";
    public const string Play = "M8 4 L20 12 L8 20 Z";
    public const string Stop = "M6 6 H18 V18 H6 Z";
    public const string Check = "M5 12 L9 16 L19 6";
    public const string Chart = "M4 18v-4m5 4v-7m5 7V7m5 11V4";
    public const string User = "M8,8a4,4 0,1 0,8,0a4,4 0,1 0,-8,0 M4 21v-2a8 8 0 0 1 16 0v2";
    public const string Joystick = "M20 17a8 3.5 0 1 0-16 0a8 3.5 0 1 0 16 0 M12 16l2-7 M17.9 6.2a3.2 3.2 0 1 0-6.4 0a3.2 3.2 0 1 0 6.4 0";
    public const string ChevronRight = "M9 6 L15 12 L9 18";
    public const string Plus = "M12 5v14M5 12h14";
    public const string File = "M6 3h8l4 4v14H6Z M14 3v5h4";

    public static Control StrokeIcon(string pathData, IBrush stroke, double size = 20, double strokeWidth = 1.7)
    {
        var canvas = new Canvas { Width = 24, Height = 24 };
        canvas.Children.Add(new Avalonia.Controls.Shapes.Path
        {
            Data = Geometry.Parse(pathData),
            Stroke = stroke,
            StrokeThickness = strokeWidth,
            StrokeLineCap = PenLineCap.Round,
            StrokeJoin = PenLineJoin.Round
        });
        return new Viewbox
        {
            Width = size,
            Height = size,
            Stretch = Stretch.Uniform,
            Child = canvas
        };
    }
}
