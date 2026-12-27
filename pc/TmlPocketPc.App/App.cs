using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace TmlPocketPc.App;

public sealed class App : Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        RequestedThemeVariant = ThemeVariant.Dark;

        // Global pointer cursor & subtle hover/pressed polish for all interactive buttons
        var btnBase = new Style(x => x.OfType<Button>());
        btnBase.Setters.Add(new Setter(InputElement.CursorProperty, new Cursor(StandardCursorType.Hand)));
        Styles.Add(btnBase);

        var btnHover = new Style(x => x.OfType<Button>().Class(":pointerover"));
        btnHover.Setters.Add(new Setter(Visual.OpacityProperty, 0.92));
        Styles.Add(btnHover);

        var btnPressed = new Style(x => x.OfType<Button>().Class(":pressed"));
        btnPressed.Setters.Add(new Setter(Visual.OpacityProperty, 0.80));
        Styles.Add(btnPressed);

        // Give elevated tile buttons a crisp luminous lift on hover
        var tileHover = new Style(x => x.OfType<Button>().Class("glass-tile").Class(":pointerover"));
        tileHover.Setters.Add(new Setter(Visual.OpacityProperty, 1.0));
        tileHover.Setters.Add(new Setter(Border.BorderBrushProperty, new SolidColorBrush(Color.Parse("#88FFFFFF"))));
        Styles.Add(tileHover);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow();
        base.OnFrameworkInitializationCompleted();
    }
}
