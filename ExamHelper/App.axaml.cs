using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;
using Avalonia.Threading;
using ExamHelper.Services;
using ExamHelper.ViewModels;
using ExamHelper.Views;

namespace ExamHelper;

public partial class App : Application
{
    private IClassicDesktopStyleApplicationLifetime? _desktop;
    private MainWindow? _mainWindow;
    private TrayIcon? _trayIcon;
    private bool _isExiting;
    private CancellationTokenSource? _signalLoopCts;

    public static EventWaitHandle? FullscreenSignal { get; set; }
    public static EventWaitHandle? ActivateSignal { get; set; }

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            _desktop = desktop;
            var store = new SettingsStore();
            var settings = store.Load();
            ThemeService.Apply(settings.Theme, settings.AccentColorHex);

            var viewModel = new MainWindowViewModel(settings, store);
            _mainWindow = new MainWindow(viewModel);
            desktop.MainWindow = _mainWindow;
            desktop.ShutdownMode = ShutdownMode.OnMainWindowClose;

            if (Environment.GetCommandLineArgs().Any(arg =>
                    string.Equals(arg, "--fullscreen", StringComparison.OrdinalIgnoreCase)))
            {
                EventHandler? openedHandler = null;
                openedHandler = (_, _) =>
                {
                    _mainWindow.Opened -= openedHandler;
                    Dispatcher.UIThread.Post(
                        () => _mainWindow.ShowFullscreenFromTray(),
                        DispatcherPriority.Background);
                };
                _mainWindow.Opened += openedHandler;
            }

            _trayIcon = TryCreateTrayIcon();
            if (_trayIcon is not null)
            {
                _mainWindow.CloseToTrayEnabled = true;
                desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            }

            StartSignalLoop();

            desktop.Exit += (_, _) =>
            {
                _signalLoopCts?.Cancel();
                _trayIcon?.Dispose();
                _trayIcon = null;
            };

            ActualThemeVariantChanged += (_, _) =>
                ThemeService.Apply(settings.Theme, settings.AccentColorHex);
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void StartSignalLoop()
    {
        if (FullscreenSignal is null || ActivateSignal is null)
        {
            return;
        }

        _signalLoopCts = new CancellationTokenSource();
        var token = _signalLoopCts.Token;
        var handles = new WaitHandle[] { FullscreenSignal, ActivateSignal };
        Task.Run(() =>
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    var index = WaitHandle.WaitAny(handles, 500);
                    if (index == 0)
                    {
                        Dispatcher.UIThread.Post(() => _mainWindow?.ShowFullscreenFromTray());
                    }
                    else if (index == 1)
                    {
                        Dispatcher.UIThread.Post(() => _mainWindow?.ShowFromTray());
                    }
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }, token);
    }

    private TrayIcon? TryCreateTrayIcon()
    {
        try
        {
            var menu = new NativeMenu();
            menu.Items.Add(CreateMenuItem("打开主界面", () => _mainWindow?.ShowFromTray()));
            menu.Items.Add(CreateMenuItem("全屏显示", () => _mainWindow?.ShowFullscreenFromTray()));
            menu.Items.Add(CreateMenuItem("今日考程", () => _mainWindow?.ShowPageFromTray("home")));
            menu.Items.Add(CreateMenuItem("考程安排", () => _mainWindow?.ShowPageFromTray("schedule")));
            menu.Items.Add(CreateMenuItem("设置", () => _mainWindow?.ShowSettingsFromTray()));
            menu.Items.Add(CreateMenuItem("退出程序", ExitApplication));

            var icon = new TrayIcon
            {
                Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://ExamHelper/Assets/app.ico"))),
                ToolTipText = "桓月的考试助手 · 点击打开主界面，右键打开菜单",
                Menu = menu,
                IsVisible = true
            };
            icon.Clicked += (_, _) => Dispatcher.UIThread.Post(() => _mainWindow?.ShowFromTray());
            TrayIcon.SetIcons(this, new TrayIcons { icon });
            return icon;
        }
        catch
        {
            return null;
        }
    }

    private static NativeMenuItem CreateMenuItem(string header, Action action)
    {
        var item = new NativeMenuItem(header);
        item.Click += (_, _) => Dispatcher.UIThread.Post(action);
        return item;
    }

    private void ExitApplication()
    {
        if (_isExiting)
        {
            return;
        }

        _isExiting = true;
        _trayIcon?.Dispose();
        _trayIcon = null;
        _mainWindow?.CloseForExit();
        _desktop?.Shutdown();
    }
}
