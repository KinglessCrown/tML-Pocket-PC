using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;

namespace TmlPocketPc.App;

public static class LauncherIcons
{
    public const string Home = "home";
    public const string Game = "game";
    public const string Mod = "mod";
    public const string Wrench = "wrench";
    public const string Sliders = "sliders";
    public const string Settings = "settings";
    public const string Download = "download";
    public const string Info = "info";
    public const string Search = "search";
    public const string Folder = "folder";
    public const string Play = "play";
    public const string Stop = "stop";
    public const string Check = "check";
    public const string Chart = "chart";
    public const string User = "user";
    public const string Joystick = "joystick";
    public const string ChevronRight = "chevron";
    public const string Plus = "plus";
    public const string File = "file";
    public const string Star = "star";
    public const string Comment = "comment";
    public const string Image = "image";
    public const string Sun = "sun";
    public const string Moon = "moon";
    public const string Steam = "steam";
    public const string Gog = "gog";
    public const string Cpu = "cpu";
    public const string Sparkle = "sparkle";

    // Official brand vector paths from tML-Pocket-Launcher res/drawable-nodpi/
    private const string SteamFilledPath =
        "M12,2 A10,10 0 0 1 22,12 A10,10 0 0 1 12,22 C7.4,22 3.55,18.92 2.36,14.73 L6.19,16.31 C6.45,17.6 7.6,18.58 8.97,18.58 C10.53,18.58 11.8,17.31 11.8,15.75 V15.62 L15.2,13.19 H15.28 C17.36,13.19 19.05,11.5 19.05,9.42 C19.05,7.34 17.36,5.65 15.28,5.65 C13.2,5.65 11.5,7.34 11.5,9.42 V9.47 L9.13,12.93 L8.97,12.92 C8.38,12.92 7.83,13.1 7.38,13.41 L2,11.2 C2.43,6.05 6.73,2 12,2 Z M8.28,17.17 C9.08,17.5 10,17.13 10.33,16.33 C10.66,15.53 10.28,14.62 9.5,14.29 L8.22,13.76 C8.71,13.58 9.26,13.57 9.78,13.79 C10.31,14 10.72,14.41 10.93,14.94 C11.15,15.46 11.15,16.04 10.93,16.56 C10.5,17.64 9.23,18.16 8.15,17.71 C7.65,17.5 7.27,17.12 7.06,16.67 L8.28,17.17 Z M17.8,9.42 C17.8,10.81 16.67,11.94 15.28,11.94 C13.9,11.94 12.77,10.81 12.77,9.42 A2.5,2.5 0 0 1 15.28,6.91 C16.67,6.91 17.8,8.04 17.8,9.42 Z M13.4,9.42 C13.4,10.46 14.24,11.31 15.29,11.31 C16.33,11.31 17.17,10.46 17.17,9.42 C17.17,8.38 16.33,7.53 15.29,7.53 C14.24,7.53 13.4,8.38 13.4,9.42 Z";

    public static Control StrokeIcon(string iconKey, IBrush brush, double size = 20, double strokeWidth = 1.8)
    {
        var canvas = new Canvas { Width = 24, Height = 24, ClipToBounds = false };

        void AddLine(double x1, double y1, double x2, double y2) =>
            canvas.Children.Add(new Line
            {
                StartPoint = new Point(x1, y1),
                EndPoint = new Point(x2, y2),
                Stroke = brush,
                StrokeThickness = strokeWidth,
                StrokeLineCap = PenLineCap.Round
            });

        void AddCircle(double cx, double cy, double r, bool filled = false)
        {
            var e = new Ellipse
            {
                Width = r * 2,
                Height = r * 2,
                Stroke = filled ? null : brush,
                StrokeThickness = filled ? 0 : strokeWidth,
                Fill = filled ? brush : null
            };
            Canvas.SetLeft(e, cx - r);
            Canvas.SetTop(e, cy - r);
            canvas.Children.Add(e);
        }

        void AddRect(double x, double y, double w, double h, double rx = 1.5, bool filled = false)
        {
            var r = new Rectangle
            {
                Width = w,
                Height = h,
                RadiusX = rx,
                RadiusY = rx,
                Stroke = filled ? null : brush,
                StrokeThickness = filled ? 0 : strokeWidth,
                Fill = filled ? brush : null
            };
            Canvas.SetLeft(r, x);
            Canvas.SetTop(r, y);
            canvas.Children.Add(r);
        }

        void AddPath(string data, bool filled = false)
        {
            try
            {
                canvas.Children.Add(new Avalonia.Controls.Shapes.Path
                {
                    Data = Geometry.Parse(data),
                    Stroke = filled ? null : brush,
                    StrokeThickness = filled ? 0 : strokeWidth,
                    Fill = filled ? brush : null,
                    StrokeLineCap = PenLineCap.Round,
                    StrokeJoin = PenLineJoin.Round
                });
            }
            catch
            {
                AddCircle(12, 12, 6);
            }
        }

        switch (iconKey)
        {
            case Home:
                AddLine(4, 6.5, 20, 6.5);
                AddLine(4, 12, 20, 12);
                AddLine(4, 17.5, 20, 17.5);
                break;

            case Game:
                AddPath("M 6.5,7 H 17.5 C 20,7 21.8,14 20.5,17.8 C 19.6,19.8 17.2,17.2 15.2,16 H 8.8 C 6.8,17.2 4.4,19.8 3.5,17.8 C 2.2,14 4,7 6.5,7 Z");
                AddLine(8, 9.8, 8, 14.2);
                AddLine(5.8, 12, 10.2, 12);
                AddCircle(15.5, 11, 0.9, filled: true);
                AddCircle(17.7, 13.3, 0.9, filled: true);
                break;

            case Mod:
                AddRect(3, 3, 18, 7, 1.8);
                AddRect(3, 13.5, 9, 7.5, 1.8);
                AddRect(15, 13.5, 6, 7.5, 1.8);
                break;

            case Wrench:
                AddPath("M 14.5,6.5 L 17.5,9.5 L 21,6 C 21.8,9 20.5,12.2 17.8,13.5 C 16.3,14.2 14.5,14.1 13.2,13.4 L 6.3,20.3 C 5.3,21.3 3.7,21.3 2.7,20.3 C 1.7,19.3 1.7,17.7 2.7,16.7 L 9.6,9.8 C 8.9,8.5 8.8,6.7 9.5,5.2 C 10.8,2.5 14,1.2 17,2 Z");
                break;

            case Sliders:
                AddLine(4.5, 3.5, 4.5, 20.5);
                AddLine(12, 3.5, 12, 20.5);
                AddLine(19.5, 3.5, 19.5, 20.5);
                AddLine(2, 8.5, 7, 8.5);
                AddLine(9.5, 15.5, 14.5, 15.5);
                AddLine(17, 7, 22, 7);
                break;

            case Settings:
                AddCircle(12, 12, 3.4);
                AddCircle(12, 12, 7.1);
                AddLine(12, 2.2, 12, 4.8);
                AddLine(12, 19.2, 12, 21.8);
                AddLine(2.2, 12, 4.8, 12);
                AddLine(19.2, 12, 21.8, 12);
                AddLine(5.1, 5.1, 7.0, 7.0);
                AddLine(17.0, 17.0, 18.9, 18.9);
                AddLine(18.9, 5.1, 17.0, 7.0);
                AddLine(7.0, 17.0, 5.1, 18.9);
                break;

            case Download:
                AddLine(12, 3.5, 12, 15);
                AddPath("M 7.5,10.5 L 12,15 L 16.5,10.5");
                AddPath("M 4,16.5 V 20 H 20 V 16.5");
                break;

            case Info:
                AddCircle(12, 12, 9);
                AddLine(12, 11, 12, 16.5);
                AddCircle(12, 7.6, 0.95, filled: true);
                break;

            case Search:
                AddCircle(10.5, 10.5, 6.8);
                AddLine(15.6, 15.6, 20.8, 20.8);
                break;

            case Folder:
                AddPath("M 3,6.5 C 3,5.2 4,4.2 5.3,4.2 H 9.5 L 11.6,7 H 18.7 C 20,7 21,8 21,9.3 V 18.5 C 21,19.4 20.2,20 19.3,20 H 4.7 C 3.8,20 3,19.4 3,18.5 Z");
                break;

            case Play:
                AddPath("M 7.5,4.5 L 19.5,12 L 7.5,19.5 Z");
                break;

            case Stop:
                AddRect(6, 6, 12, 12, 2, filled: true);
                break;

            case Check:
                AddPath("M 4.5,12.5 L 9.5,17.5 L 19.5,6.5");
                break;

            case Chart:
                AddLine(4.5, 19, 4.5, 14);
                AddLine(9.5, 19, 9.5, 10.5);
                AddLine(14.5, 19, 14.5, 7);
                AddLine(19.5, 19, 19.5, 4);
                break;

            case User:
                AddCircle(12, 8, 3.8);
                AddPath("M 4.5,20.5 C 4.5,16.2 7.8,14 12,14 C 16.2,14 19.5,16.2 19.5,20.5");
                break;

            case Joystick:
                var baseOval = new Ellipse { Width = 16, Height = 6.5, Stroke = brush, StrokeThickness = strokeWidth };
                Canvas.SetLeft(baseOval, 4);
                Canvas.SetTop(baseOval, 14.5);
                canvas.Children.Add(baseOval);
                AddLine(12, 16, 14.2, 8.8);
                AddCircle(15, 6, 3.0);
                break;

            case ChevronRight:
                AddPath("M 9,6 L 15,12 L 9,18");
                break;

            case Plus:
                AddLine(12, 5, 12, 19);
                AddLine(5, 12, 19, 12);
                break;

            case File:
                AddPath("M 6,3 H 14 L 18.5,7.5 V 20.5 H 6 Z");
                AddPath("M 14,3 V 7.5 H 18.5");
                AddLine(9, 12.5, 15.5, 12.5);
                AddLine(9, 16, 13.5, 16);
                break;

            case Star:
                AddPath("M 12,2.5 L 14.9,8.4 L 21.4,9.3 L 16.7,13.9 L 17.8,20.4 L 12,17.3 L 6.2,20.4 L 7.3,13.9 L 2.6,9.3 L 9.1,8.4 Z", filled: true);
                break;

            case Comment:
                AddPath("M 4,5.5 C 4,4.4 4.9,3.5 6,3.5 H 18 C 19.1,3.5 20,4.4 20,5.5 V 14.5 C 20,15.6 19.1,16.5 18,16.5 H 9.5 L 5,20.5 V 16.5 H 6 C 4.9,16.5 4,15.6 4,14.5 Z");
                break;

            case Image:
                AddRect(3.5, 4.5, 17, 15, 2.2);
                AddCircle(8.5, 9.2, 1.4, filled: true);
                AddPath("M 4.5,17 L 9.5,12 L 13,15.2 L 16,12.5 L 19.5,16.5");
                break;

            case Sun:
                AddCircle(12, 12, 4.2);
                AddLine(12, 2.5, 12, 5);
                AddLine(12, 19, 12, 21.5);
                AddLine(2.5, 12, 5, 12);
                AddLine(19, 12, 21.5, 12);
                AddLine(5.3, 5.3, 7.1, 7.1);
                AddLine(16.9, 16.9, 18.7, 18.7);
                AddLine(18.7, 5.3, 16.9, 7.1);
                AddLine(7.1, 16.9, 5.3, 18.7);
                break;

            case Moon:
                AddPath("M 19.5,14.8 C 18.2,15.4 16.8,15.7 15.3,15.7 C 10.7,15.7 7,12 7,7.4 C 7,5.8 7.4,4.3 8.2,3 C 4.9,4.3 2.7,7.5 2.7,11.3 C 2.7,16.3 6.8,20.4 11.8,20.4 C 15.3,20.4 18.3,18.2 19.5,14.8 Z");
                break;

            case Steam:
                AddPath(SteamFilledPath, filled: true);
                break;

            case Gog:
                AddRect(2.5, 2.5, 19, 19, 3.5);
                AddCircle(12, 12, 4.2);
                AddCircle(12, 12, 1.6, filled: true);
                break;

            case Cpu:
                AddRect(6.5, 6.5, 11, 11, 2);
                AddRect(9.5, 9.5, 5, 5, 1, filled: true);
                AddLine(9.5, 3, 9.5, 6.5); AddLine(14.5, 3, 14.5, 6.5);
                AddLine(9.5, 17.5, 9.5, 21); AddLine(14.5, 17.5, 14.5, 21);
                AddLine(3, 9.5, 6.5, 9.5); AddLine(3, 14.5, 6.5, 14.5);
                AddLine(17.5, 9.5, 21, 9.5); AddLine(17.5, 14.5, 21, 14.5);
                break;

            case Sparkle:
                AddPath("M 12,2 L 14.4,9.6 L 22,12 L 14.4,14.4 L 12,22 L 9.6,14.4 L 2,12 L 9.6,9.6 Z");
                break;

            default:
                AddPath(iconKey);
                break;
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
