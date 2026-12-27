using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace TmlPocketPc.App;

public static class LauncherIcons
{
    // All SVG paths formatted with explicit spaces/commas for Avalonia 11 PathMarkupParser
    public const string Home = "M 4,6 H 20 M 4,12 H 20 M 4,18 H 20";
    public const string Game = "M 7,7 H 17 C 20,7 22,17 20,19 C 19,20 16,16 15,16 H 9 C 8,16 5,20 4,19 C 2,17 4,7 7,7 Z M 8,10 V 15 M 5.5,12.5 H 10.5 M 16,11 H 16.05 M 18,14 H 18.05";
    public const string Mod = "M 3,3 H 21 V 10 H 3 Z M 3,14 H 12 V 21 H 3 Z M 16,14 H 21 V 21 H 16 Z";
    public const string Wrench = "M 14.5,6.5 L 17.5,9.5 L 21.5,5.5 A 6,6 0 0 1 13.8,13.2 L 6.2,20.8 A 2.5,2.5 0 0 1 2.7,17.3 L 10.3,9.7 A 6,6 0 0 1 18.5,2.5 Z";
    public const string Sliders = "M 4,3 V 21 M 12,3 V 21 M 20,3 V 21 M 1,8 H 7 M 9,16 H 15 M 17,6 H 23";
    public const string Settings = "M 12,8 A 4,4 0 1 0 12,16 A 4,4 0 1 0 12,8 Z M 12,2 V 4.5 M 12,19.5 V 22 M 2,12 H 4.5 M 19.5,12 H 22 M 4.9,4.9 L 6.7,6.7 M 17.3,17.3 L 19.1,19.1 M 19.1,4.9 L 17.3,6.7 M 6.7,17.3 L 4.9,19.1";
    public const string Download = "M 12,3 V 15 M 7,10 L 12,15 L 17,10 M 4,16 V 21 H 20 V 16";
    public const string Info = "M 12,3 A 9,9 0 1 0 12,21 A 9,9 0 1 0 12,3 Z M 12,11 V 17 M 12,7.5 V 8";
    public const string Search = "M 17,17 L 22,22 M 10,2 A 8,8 0 1 0 10,18 A 8,8 0 1 0 10,2 Z";
    public const string Folder = "M 3,6 A 2,2 0 0 1 5,4 H 10 L 12,7 H 19 A 2,2 0 0 1 21,9 V 20 H 3 Z";
    public const string Play = "M 8,4 L 20,12 L 8,20 Z";
    public const string Stop = "M 6,6 H 18 V 18 H 6 Z";
    public const string Check = "M 5,12 L 9,16 L 19,6";
    public const string Chart = "M 4,18 V 14 M 9,18 V 11 M 14,18 V 7 M 19,18 V 4";
    public const string User = "M 12,4 A 4,4 0 1 0 12,12 A 4,4 0 1 0 12,4 Z M 4,21 V 19 A 8,8 0 0 1 20,19 V 21";
    public const string Joystick = "M 4,17 A 8,3.5 0 1 0 20,17 A 8,3.5 0 1 0 4,17 Z M 12,16 L 14,9 M 14.5,3 A 3,3 0 1 0 14.5,9 A 3,3 0 1 0 14.5,3 Z";
    public const string ChevronRight = "M 9,6 L 15,12 L 9,18";
    public const string Plus = "M 12,5 V 19 M 5,12 H 19";
    public const string File = "M 6,3 H 14 L 18,7 V 21 H 6 Z M 14,3 V 8 H 18";

    public static Control StrokeIcon(string pathData, IBrush stroke, double size = 20, double strokeWidth = 1.7)
    {
        var canvas = new Canvas { Width = 24, Height = 24 };
        try
        {
            canvas.Children.Add(new Avalonia.Controls.Shapes.Path
            {
                Data = Geometry.Parse(pathData),
                Stroke = stroke,
                StrokeThickness = strokeWidth,
                StrokeLineCap = PenLineCap.Round,
                StrokeJoin = PenLineJoin.Round
            });
        }
        catch
        {
            // Never allow an icon parse failure to crash a page render
            canvas.Children.Add(new Avalonia.Controls.Shapes.Ellipse
            {
                Width = 14,
                Height = 14,
                Stroke = stroke,
                StrokeThickness = strokeWidth,
                [Canvas.LeftProperty] = 5,
                [Canvas.TopProperty] = 5
            });
        }

        return new Viewbox
        {
            Width = size,
            Height = size,
            Stretch = Stretch.Uniform,
            Child = canvas
        };
    }
}
