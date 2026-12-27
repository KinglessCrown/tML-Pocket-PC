using System.Runtime.InteropServices;
using Avalonia;

namespace TmlPocketPc.App;

internal static class Program
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);

    [STAThread]
    public static void Main(string[] args)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex)
                ReportFatalCrash(ex);
        };

        try
        {
            AppBuilder.Configure<App>()
                .UsePlatformDetect()
                .WithInterFont()
                .LogToTrace()
                .StartWithClassicDesktopLifetime(args);
        }
        catch (Exception ex)
        {
            ReportFatalCrash(ex);
            throw;
        }
    }

    private static void ReportFatalCrash(Exception ex)
    {
        try
        {
            var root = LauncherConfig.DefaultDataRoot();
            Directory.CreateDirectory(root);
            var logPath = Path.Combine(root, "launcher-crash.log");
            File.WriteAllText(logPath, $"[{DateTime.Now:O}] Fatal startup error:{Environment.NewLine}{ex}{Environment.NewLine}");

            if (OperatingSystem.IsWindows())
            {
                MessageBoxW(
                    IntPtr.Zero,
                    $"tML-Pocket-PC failed to start:\n\n{ex.Message}\n\nFull details saved to:\n{logPath}",
                    "tML-Pocket-PC Startup Error",
                    0x10 // MB_ICONERROR
                );
            }
        }
        catch { }
    }
}
