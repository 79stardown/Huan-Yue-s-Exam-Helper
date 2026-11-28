using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using ExamHelper.Services;
using ExamHelper.ViewModels;
using ExamHelper.Views;

namespace ExamHelper;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var store = new SettingsStore();
            var settings = store.Load();
            ThemeService.Apply(settings.Theme, settings.AccentColorHex);

            var viewModel = new MainWindowViewModel(settings, store);
            desktop.MainWindow = new MainWindow(viewModel);
            desktop.ShutdownMode = ShutdownMode.OnMainWindowClose;

            ActualThemeVariantChanged += (_, _) =>
                ThemeService.Apply(settings.Theme, settings.AccentColorHex);
        }

        base.OnFrameworkInitializationCompleted();
    }
}
