using System.Runtime.Versioning;
using Avalonia;

namespace ExamHelper;

[SupportedOSPlatform("windows")]
internal static class Program
{
    private const string InstanceMutexName = @"Local\HuanYueExamHelper.SingleInstance";
    private const string FullscreenEventName = @"Local\HuanYueExamHelper.ShowFullscreen";
    private const string ActivateEventName = @"Local\HuanYueExamHelper.Activate";

    private static Mutex? _instanceMutex;
    private static EventWaitHandle? _fullscreenSignal;
    private static EventWaitHandle? _activateSignal;

    [STAThread]
    public static void Main(string[] args)
    {
        _instanceMutex = new Mutex(true, InstanceMutexName, out var isFirstInstance);
        var wantsFullscreen = args.Any(arg =>
            string.Equals(arg, "--fullscreen", StringComparison.OrdinalIgnoreCase));

        if (!isFirstInstance)
        {
            try
            {
                using var signal = EventWaitHandle.OpenExisting(
                    wantsFullscreen ? FullscreenEventName : ActivateEventName);
                signal.Set();
            }
            catch
            {
                // 已有实例尚未完成初始化或事件不存在时直接退出。
            }

            return;
        }

        _fullscreenSignal = new EventWaitHandle(false, EventResetMode.AutoReset, FullscreenEventName);
        _activateSignal = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);
        App.FullscreenSignal = _fullscreenSignal;
        App.ActivateSignal = _activateSignal;

        try
        {
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }
        finally
        {
            App.FullscreenSignal = null;
            App.ActivateSignal = null;
            _fullscreenSignal.Dispose();
            _activateSignal.Dispose();
            _instanceMutex.ReleaseMutex();
            _instanceMutex.Dispose();
        }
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
