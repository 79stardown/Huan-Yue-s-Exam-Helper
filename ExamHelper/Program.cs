using Avalonia;

namespace ExamHelper;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp()
    {
        var builder = AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();

        // 仅用于在低分辨率测试环境中按 1:1 像素检查界面。
        if (Environment.GetEnvironmentVariable("EXAMHELPER_DPI_UNAWARE") == "1")
        {
            builder.With(new Win32PlatformOptions
            {
                DpiAwareness = Win32DpiAwareness.Unaware
            });
        }

        return builder;
    }
}
