using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using ExamHelper.ViewModels;

namespace ExamHelper.Views.Settings;

public partial class AppearanceSettingsView : UserControl
{
    public AppearanceSettingsView()
    {
        InitializeComponent();
    }

    private void OnAccentPresetClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string hex } &&
            DataContext is SettingsViewModel viewModel &&
            Color.TryParse(hex, out var color))
        {
            viewModel.AccentColor = color;
        }
    }

    private async void OnPickBackgroundImageClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not SettingsViewModel viewModel)
        {
            return;
        }

        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null)
        {
            return;
        }

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "选择全屏背景图片",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("图片文件")
                {
                    Patterns = ["*.png", "*.jpg", "*.jpeg", "*.bmp", "*.webp", "*.gif"],
                    MimeTypes = ["image/png", "image/jpeg", "image/bmp", "image/webp", "image/gif"]
                }
            ]
        });

        if (files.Count == 0)
        {
            return;
        }

        var localPath = files[0].TryGetLocalPath();
        if (!string.IsNullOrWhiteSpace(localPath))
        {
            viewModel.SetBackgroundImage(localPath);
        }
    }
}
