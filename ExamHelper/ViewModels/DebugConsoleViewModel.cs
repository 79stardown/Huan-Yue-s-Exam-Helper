using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ExamHelper.Models;

namespace ExamHelper.ViewModels;

public sealed class DebugConsoleViewModel : ObservableObject
{
    private readonly AppSettings _settings;
    private bool _isPreviewing;
    private string _previewText = string.Empty;
    private string _previewTitle = "尚未播放";
    private int _previewRevision;

    public DebugConsoleViewModel(AppSettings settings, SettingsViewModel settingsViewModel)
    {
        _settings = settings;
        Settings = settingsViewModel;

        PlayAnswerSheetCommand = new RelayCommand(() =>
            StartPreview(_settings.BroadcastAnswerSheetText, "考前答题卡指令"));
        PlayPaperCommand = new RelayCommand(() =>
            StartPreview(_settings.BroadcastPaperText, "考前试卷指令"));
        PlayEndWarningCommand = new RelayCommand(() =>
            StartPreview(BroadcastDefaults.EndWarning15Text, "结束前 15 分钟提醒"));
        PlayExamEndCommand = new RelayCommand(() =>
            StartPreview(BroadcastDefaults.ExamEndText, "考试结束指令"));
        StopPreviewCommand = new RelayCommand(StopPreview);
        PlayOnFullscreenCommand = new RelayCommand(() =>
        {
            if (IsPreviewing)
            {
                FullscreenPreviewRequested?.Invoke(PreviewText);
            }
        });
    }

    public event Action<string>? FullscreenPreviewRequested;

    public SettingsViewModel Settings { get; }

    public IRelayCommand PlayAnswerSheetCommand { get; }
    public IRelayCommand PlayPaperCommand { get; }
    public IRelayCommand PlayEndWarningCommand { get; }
    public IRelayCommand PlayExamEndCommand { get; }
    public IRelayCommand StopPreviewCommand { get; }
    public IRelayCommand PlayOnFullscreenCommand { get; }

    public bool IsPreviewing
    {
        get => _isPreviewing;
        private set
        {
            if (SetProperty(ref _isPreviewing, value))
            {
                OnPropertyChanged(nameof(IsPreviewIdle));
            }
        }
    }

    public bool IsPreviewIdle => !_isPreviewing;

    public string PreviewText
    {
        get => _previewText;
        private set => SetProperty(ref _previewText, value);
    }

    public string PreviewTitle
    {
        get => _previewTitle;
        private set => SetProperty(ref _previewTitle, value);
    }

    public int PreviewRevision
    {
        get => _previewRevision;
        private set => SetProperty(ref _previewRevision, value);
    }

    private void StartPreview(string text, string title)
    {
        var normalized = NormalizeBroadcastText(text);
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return;
        }

        PreviewTitle = title;
        PreviewText = normalized;
        PreviewRevision++;
        IsPreviewing = true;
    }

    private void StopPreview()
    {
        IsPreviewing = false;
    }

    private static string NormalizeBroadcastText(string text) =>
        string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
