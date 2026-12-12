using Avalonia.Controls;
using FluentAvalonia.UI.Controls;
using ExamHelper.Services;
using ExamHelper.ViewModels;
using ExamHelper.Views.Settings;

namespace ExamHelper.Views;

public partial class SettingsWindow : Window
{
    private readonly AppearanceSettingsView _appearanceView = new();
    private readonly ClockSettingsView _clockView = new();
    private readonly BroadcastSettingsView _broadcastView = new();
    private readonly ScheduleCycleSettingsView _cycleView = new();
    private readonly ClassIslandSettingsView _classIslandView = new();
    private readonly ReminderSettingsView _reminderView = new();
    private readonly AdvancedSettingsView _advancedView = new();
    private readonly AboutSettingsView _aboutView = new();

    public SettingsWindow()
        : this(new SettingsViewModel(DefaultSettings.Create(), new SettingsStore()))
    {
    }

    public SettingsWindow(SettingsViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;

        if (NavView.MenuItems.Count > 0)
        {
            NavView.SelectedItem = NavView.MenuItems[0];
        }

        ContentHost.Content = _appearanceView;
    }

    public void SelectCategory(string tag)
    {
        var item = NavView.MenuItems
            .OfType<NavigationViewItem>()
            .FirstOrDefault(menuItem => string.Equals(menuItem.Tag as string, tag, StringComparison.OrdinalIgnoreCase));
        if (item is not null)
        {
            NavView.SelectedItem = item;
        }
    }

    private void NavView_SelectionChanged(object? sender, NavigationViewSelectionChangedEventArgs e)
    {
        if (e.SelectedItem is not NavigationViewItem item)
        {
            return;
        }

        ContentHost.Content = item.Tag switch
        {
            "clock" => _clockView,
            "broadcast" => _broadcastView,
            "cycle" => _cycleView,
            "classisland" => _classIslandView,
            "reminder" => _reminderView,
            "advanced" => _advancedView,
            "about" => _aboutView,
            _ => _appearanceView
        };
    }
}
