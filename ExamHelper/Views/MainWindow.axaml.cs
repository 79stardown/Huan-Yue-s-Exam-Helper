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
        Closed += OnClosed;
        KeyDown += OnKeyDown;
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
