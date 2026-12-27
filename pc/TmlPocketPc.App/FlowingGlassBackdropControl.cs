using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace TmlPocketPc.App;

/// <summary>
/// Port of Android FlowingGlassBackdrop.kt — renders soft orbiting luminous radial-gradient orbs
/// behind frosted glass panels in Liquid Glass, and atmospheric ambient depth lighting for tML Blue & Forest.
/// </summary>
public sealed class FlowingGlassBackdropControl : Control
{
    private const double PeriodSeconds = 28.0;
    private readonly LauncherPalette _palette;
    private readonly DispatcherTimer? _timer;
    private double _elapsedSeconds;

    public FlowingGlassBackdropControl(LauncherPalette palette)
    {
        _palette = palette;
        IsHitTestVisible = false;

        if (palette.SkinId == "liquid")
        {
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(45) };
            _timer.Tick += (_, _) =>
            {
                _elapsedSeconds = (_elapsedSeconds + 0.045) % PeriodSeconds;
                InvalidateVisual();
            };
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _timer?.Start();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _timer?.Stop();
        base.OnDetachedFromVisualTree(e);
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var bounds = Bounds;
        if (bounds.Width <= 1 || bounds.Height <= 1) return;

        // Base vertical atmospheric gradient
        var baseGrad = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(_palette.BgTopColor, 0.0),
                new GradientStop(_palette.BgBottomColor, 1.0)
            }
        };
        context.FillRectangle(baseGrad, new Rect(0, 0, bounds.Width, bounds.Height));

        if (_palette.SkinId == "liquid")
        {
            // Exact 4 orbiting harmonic blobs from FlowingGlassBackdrop.kt
            Color[] orbs = _palette.IsDark
                ? [Color.Parse("#66368099"), Color.Parse("#5E82468F"), Color.Parse("#52695792"), Color.Parse("#4A8C6659")]
                : [Color.Parse("#8882D8E6"), Color.Parse("#80E5ABDB"), Color.Parse("#7AB4A9ED"), Color.Parse("#84FFD39F")];

            double a = 2.0 * Math.PI * _elapsedSeconds / PeriodSeconds;
            double radius = Math.Max(bounds.Width, bounds.Height) * 0.44;

            for (int i = 0; i < 4; i++)
            {
                double phase = i * Math.PI / 2.0;
                double nx = 0.5 + 0.34 * Math.Cos(a + phase) + 0.08 * Math.Sin(2.0 * a - phase);
                double ny = 0.5 + 0.36 * Math.Sin(a + phase) + 0.06 * Math.Cos(2.0 * a + phase);
                DrawOrb(context, bounds.Width * nx, bounds.Height * ny, radius, orbs[i]);
            }
        }
        else
        {
            // Subtle static atmospheric depth glows for tML Blue & Forest so the canvas feels dimensional
            double r1 = Math.Max(bounds.Width, bounds.Height) * 0.55;
            DrawOrb(context, bounds.Width * 0.14, bounds.Height * 0.16, r1, _palette.AmbientOrbA);
            DrawOrb(context, bounds.Width * 0.88, bounds.Height * 0.82, r1 * 0.9, _palette.AmbientOrbB);
        }
    }

    private static void DrawOrb(DrawingContext ctx, double cx, double cy, double radius, Color color)
    {
        var rect = new Rect(cx - radius, cy - radius, radius * 2, radius * 2);
        var brush = new RadialGradientBrush
        {
            Center = new RelativePoint(0.5, 0.5, RelativeUnit.Relative),
            GradientOrigin = new RelativePoint(0.5, 0.5, RelativeUnit.Relative),
            RadiusX = new RelativeScalar(0.5, RelativeUnit.Relative),
            RadiusY = new RelativeScalar(0.5, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(color, 0.0),
                new GradientStop(Color.FromArgb((byte)(color.A / 3), color.R, color.G, color.B), 0.52),
                new GradientStop(Color.FromArgb(0, color.R, color.G, color.B), 1.0)
            }
        };
        ctx.FillRectangle(brush, rect);
    }
}
