using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using FluentAvalonia.UI.Controls;
using ExamHelper.ViewModels;

namespace ExamHelper.Views;

public partial class MainWindow : Window
{
    private readonly MainWindowViewModel _viewModel;
    private WindowState _stateBeforeFullscreen = WindowState.Normal;
    private SettingsWindow? _settingsWindow;
    private NavigationViewItem? _lastNavigationItem;
    private bool _dialogOpen;
    private bool _started;
    private bool _allowClose;
    private bool _resetFullscreenOnActivate;

    public MainWindow(MainWindowViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        _viewModel.ToggleFullscreenRequested += ToggleFullscreen;
        _viewModel.ShowTomorrowPromptRequested += OnShowTomorrowPromptRequested;
        _viewModel.Settings.PropertyChanged += OnSettingsPropertyChanged;

        if (NavView.MenuItems.Count > 0)
        {
            NavView.SelectedItem = NavView.MenuItems[0];
            _lastNavigationItem = NavView.MenuItems[0] as NavigationViewItem;
        }

        Loaded += OnLoaded;
        Closing += OnClosing;
        Closed += OnClosed;
        KeyDown += OnKeyDown;
        Activated += OnActivated;
        PropertyChanged += OnWindowPropertyChanged;
    }

    private void OnWindowPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != WindowStateProperty)
        {
            return;
        }

        if (e.NewValue is WindowState.Minimized && e.OldValue is WindowState.FullScreen)
        {
            // 从全屏最小化后，从任务栏恢复时不应继续保持全屏。
            _resetFullscreenOnActivate = true;
        }
        else if (e.NewValue is WindowState.Normal or WindowState.Maximized)
        {
            _resetFullscreenOnActivate = false;
        }
    }

    private void OnActivated(object? sender, EventArgs e)
    {
        if (_resetFullscreenOnActivate && WindowState == WindowState.FullScreen)
        {
            _resetFullscreenOnActivate = false;
            WindowState = WindowState.Normal;
            _viewModel.SetFullscreen(false);
        }
    }

    private void ExitFullscreen()
    {
        if (WindowState != WindowState.FullScreen)
        {
            return;
        }

        WindowState = _stateBeforeFullscreen == WindowState.FullScreen
            ? WindowState.Normal
            : _stateBeforeFullscreen;
        _viewModel.SetFullscreen(false);
    }

    // 供 XAML 设计器 / 运行时加载器使用，正常启动请使用接收 ViewModel 的构造函数。
    public MainWindow()
        : this(CreateDesignViewModel())
    {
    }

    private static MainWindowViewModel CreateDesignViewModel()
    {
        var store = new Services.SettingsStore();
        return new MainWindowViewModel(store.Load(), store);
    }

    private void OnLoaded(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_started)
        {
            return;
        }

        _started = true;
        _viewModel.Start();
    }

    private void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_allowClose || !CloseToTrayEnabled)
        {
            return;
        }

        e.Cancel = true;
        _settingsWindow?.Close();
        ExitFullscreen();
        _resetFullscreenOnActivate = false;
        Hide();
    }

    public bool CloseToTrayEnabled { get; set; }

    public void CloseForExit()
    {
        _allowClose = true;
        Close();
    }

    public void ShowFromTray()
    {
        Show();
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
    }

    public async void ShowFullscreenFromTray()
    {
        ShowFromTray();
        if (WindowState == WindowState.FullScreen)
        {
            return;
        }

        // 从任务栏最小化/托盘恢复时，先让窗口管理器完成一次状态切换，
        // 否则紧接着设置 FullScreen 可能只得到无边框但不铺满屏幕的窗口。
        await Task.Delay(120);
        if (WindowState == WindowState.FullScreen)
        {
            return;
        }

        _stateBeforeFullscreen = WindowState;
        WindowState = WindowState.FullScreen;
        _viewModel.SetFullscreen(true);
        if (NavView.MenuItems.Count > 0)
        {
            NavView.SelectedItem = NavView.MenuItems[0];
        }
    }

    public void ShowPageFromTray(string page)
    {
        ShowFromTray();
        if (WindowState == WindowState.FullScreen)
        {
            ToggleFullscreen();
        }

        SelectPage(page);
        Activate();
    }

    public void ShowSettingsFromTray()
    {
        ShowFromTray();
        if (WindowState == WindowState.FullScreen)
        {
            ToggleFullscreen();
        }

        OpenSettingsWindow();
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _viewModel.ToggleFullscreenRequested -= ToggleFullscreen;
        _viewModel.ShowTomorrowPromptRequested -= OnShowTomorrowPromptRequested;
        _viewModel.Settings.PropertyChanged -= OnSettingsPropertyChanged;
        _settingsWindow?.Close();
        _viewModel.Stop();
        _viewModel.Dispose();
    }

    private void OnSettingsPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(SettingsViewModel.DebugModeEnabled) ||
            _viewModel.Settings.DebugModeEnabled)
        {
            return;
        }

        if (NavView.SelectedItem is NavigationViewItem item &&
            string.Equals(item.Tag as string, "debug", StringComparison.OrdinalIgnoreCase))
        {
            SelectPage("home");
        }
    }

    private void ToggleFullscreen()
    {
        if (WindowState == WindowState.FullScreen)
        {
            WindowState = _stateBeforeFullscreen == WindowState.FullScreen
                ? WindowState.Normal
                : _stateBeforeFullscreen;
            _viewModel.SetFullscreen(false);
        }
        else
        {
            _stateBeforeFullscreen = WindowState;
            WindowState = WindowState.FullScreen;
            _viewModel.SetFullscreen(true);
            if (NavView.MenuItems.Count > 0)
            {
                NavView.SelectedItem = NavView.MenuItems[0];
            }
        }
    }

    private void NavView_SelectionChanged(object? sender, NavigationViewSelectionChangedEventArgs e)
    {
        if (e.SelectedItem is not NavigationViewItem item || item.Tag is not string page)
        {
            return;
        }

        if (string.Equals(page, "settings", StringComparison.OrdinalIgnoreCase))
        {
            OpenSettingsWindow();
            RestoreLastNavigationItem();
            return;
        }

        _lastNavigationItem = item;
        _viewModel.NavigateCommand.Execute(page);
    }

    private void OpenSettingsWindow()
    {
        if (_settingsWindow is { IsVisible: true })
        {
            _settingsWindow.Activate();
            return;
        }

        var window = new SettingsWindow(_viewModel.Settings);
        window.Closed += (_, _) =>
        {
            if (ReferenceEquals(_settingsWindow, window))
            {
                _settingsWindow = null;
            }
        };
        _settingsWindow = window;
        window.Show(this);
    }

    private void RestoreLastNavigationItem()
    {
        if (_lastNavigationItem is not null)
        {
            NavView.SelectedItem = _lastNavigationItem;
        }
    }

    public void SelectPage(string page)
    {
        var item = NavView.MenuItems
            .OfType<NavigationViewItem>()
            .FirstOrDefault(menuItem => string.Equals(menuItem.Tag as string, page, StringComparison.OrdinalIgnoreCase));

        if (item is null)
        {
            return;
        }

        if (ReferenceEquals(NavView.SelectedItem, item))
        {
            _viewModel.NavigateCommand.Execute(page);
        }
        else
        {
            NavView.SelectedItem = item;
        }
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.F11)
        {
            ToggleFullscreen();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && WindowState == WindowState.FullScreen)
        {
            ToggleFullscreen();
            e.Handled = true;
        }
    }

    private async void OnShowTomorrowPromptRequested()
    {
        if (_dialogOpen)
        {
            _viewModel.CompleteTomorrowPrompt();
            return;
        }

        _dialogOpen = true;
        try
        {
            var isDark = ActualThemeVariant == Avalonia.Styling.ThemeVariant.Dark;
            var content = new StackPanel
            {
                Spacing = 12,
                Width = 500
            };

            var badge = new Border
            {
                Background = Brush.Parse(isDark ? "#263B82F6" : "#1A2563EB"),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(12, 9),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            badge.Child = new TextBlock
            {
                Text = "考程轮换提醒",
                FontSize = 12,
                FontWeight = FontWeight.SemiBold,
                Foreground = Brush.Parse(isDark ? "#A9C8FF" : "#1D4ED8")
            };

            var message = new TextBlock
            {
                Text = _viewModel.TomorrowPromptMessage,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 24,
                FontSize = 13.5,
                Foreground = Brush.Parse(isDark ? "#E6EDF7" : "#334155")
            };

            content.Children.Add(badge);
            content.Children.Add(message);

            var dialog = new ContentDialog
            {
                Title = _viewModel.TomorrowPromptTitle,
                Content = content,
                PrimaryButtonText = _viewModel.TomorrowFirstButtonText,
                SecondaryButtonText = _viewModel.TomorrowNextButtonText,
                CloseButtonText = "稍后再说",
                DefaultButton = ContentDialogButton.Primary
            };

            var result = await dialog.ShowAsync(this);
            if (result == ContentDialogResult.Primary)
            {
                _viewModel.ApplyTomorrowChoice(true);
            }
            else if (result == ContentDialogResult.Secondary)
            {
                _viewModel.ApplyTomorrowChoice(false);
            }
        }
        finally
        {
            _dialogOpen = false;
            _viewModel.CompleteTomorrowPrompt();
        }
    }
}
