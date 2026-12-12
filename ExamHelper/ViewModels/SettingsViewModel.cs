using System.Diagnostics;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ExamHelper.Models;
using ExamHelper.Services;

namespace ExamHelper.ViewModels;

public sealed class ThemeOption
{
    public required string Key { get; init; }
    public required string DisplayName { get; init; }
    public required string Description { get; init; }
}

public sealed record AccentColorPreset(string Name, string Hex, IBrush Brush);

public sealed record FullscreenPositionOption(string DisplayName, string Value);

public sealed class BuiltInBackgroundOption
{
    public BuiltInBackgroundOption(BuiltInBackground model, Bitmap? preview)
    {
        Model = model;
        Preview = preview;
    }

    public BuiltInBackground Model { get; }
    public string Id => Model.Id;
    public string DisplayName => Model.DisplayName;
    public Bitmap? Preview { get; }
}

public sealed class SettingsViewModel : ObservableObject
{
    private readonly AppSettings _settings;
    private readonly SettingsStore _store;
    private readonly IReadOnlyList<TimeZoneOption> _timeZones;
    private readonly IReadOnlyList<ThemeOption> _themes;
    private TimeZoneOption? _selectedTimeZone;
    private ThemeOption? _selectedTheme;
    private Color _accentColor;
    private Color _backgroundColor;
    private Bitmap? _backgroundImage;
    private int _backgroundModeIndex;
    private double _backgroundDim;
    private string _backgroundImageStatus = string.Empty;
    private BuiltInBackgroundOption? _selectedDefaultBackground;
    private FullscreenPositionOption? _selectedFullscreenPosition;
    private bool _suppressDefaultBackgroundSelection;
    private bool _askTomorrowEnabled;
    private TimeSpan? _tomorrowPromptTime;
    private bool _isClassIslandConnected;
    private string _classIslandConnectionText = "未启用";
    private string _classIslandPluginVersion = string.Empty;

    public SettingsViewModel(AppSettings settings, SettingsStore store)
    {
        _settings = settings;
        _store = store;

        _timeZones = TimeZoneCatalog.BuildOptions(DateTimeOffset.UtcNow);
        _themes =
        [
            new ThemeOption { Key = "Default", DisplayName = "跟随系统", Description = "跟随 Windows 的浅色 / 深色设置" },
            new ThemeOption { Key = "Light", DisplayName = "浅色", Description = "明亮、清爽的浅色界面" },
            new ThemeOption { Key = "Dark", DisplayName = "深色", Description = "适合低光环境的深色界面" }
        ];

        DefaultBackgrounds = BuiltInBackgrounds.All
            .Select(model => new BuiltInBackgroundOption(model, LoadBuiltInBackground(model.AssetUri)))
            .ToList();
        _selectedFullscreenPosition = FullscreenPositionOptions.FirstOrDefault(option =>
            string.Equals(option.Value, _settings.FullscreenControlsPosition, StringComparison.OrdinalIgnoreCase))
            ?? FullscreenPositionOptions[1];

        _selectedTimeZone = _timeZones.FirstOrDefault(option => option.Id == _settings.TimeZoneId) ?? _timeZones.FirstOrDefault();
        _selectedTheme = _themes.FirstOrDefault(option => option.Key == _settings.Theme) ?? _themes[0];
        _accentColor = ParseAccentColor(_settings.AccentColorHex);
        AccentPresets =
        [
            CreateAccentPreset("微软蓝", "#0067C0"),
            CreateAccentPreset("湖水青", "#0F7B6C"),
            CreateAccentPreset("星河紫", "#7C3AED"),
            CreateAccentPreset("霓虹粉", "#D946EF"),
            CreateAccentPreset("枫叶红", "#E11D48"),
            CreateAccentPreset("落日橙", "#EA580C"),
            CreateAccentPreset("森林绿", "#16A34A"),
            CreateAccentPreset("琥珀金", "#CA8A04")
        ];
        _backgroundColor = ParseColor(_settings.BackgroundColorHex);
        _backgroundBrush = new SolidColorBrush(_backgroundColor);
        _backgroundModeIndex = _settings.BackgroundMode == "Image" ? 1 : 0;
        _backgroundDim = _settings.BackgroundDim;
        _askTomorrowEnabled = _settings.AskTomorrowEnabled;
        _tomorrowPromptTime = TimeSpan.TryParse(_settings.AskTomorrowTime, out var promptTime)
            ? promptTime
            : new TimeSpan(19, 0, 0);

        ClearBackgroundImageCommand = new RelayCommand(ClearBackgroundImage);
        RequestTomorrowPromptCommand = new RelayCommand(() => RequestTomorrowPrompt?.Invoke());
        OpenDataFolderCommand = new RelayCommand(OpenDataFolder);
        OpenRepositoryCommand = new RelayCommand(() => OpenExternal(RepositoryUrl));
        OpenLicenseCommand = new RelayCommand(() => OpenExternal(LicenseUrl));
        OpenPluginRepositoryCommand = new RelayCommand(() => OpenExternal(PluginRepositoryUrl));

        LoadBackgroundImage();
        ThemeService.Apply(_settings.Theme, _settings.AccentColorHex);
        _classIslandConnectionText = _settings.ClassIslandIntegrationEnabled
            ? "正在检测 HWWCIP 插件…"
            : "未启用";
    }

    public bool ClassIslandIntegrationEnabled
    {
        get => _settings.ClassIslandIntegrationEnabled;
        set
        {
            if (_settings.ClassIslandIntegrationEnabled == value)
            {
                return;
            }

            _settings.ClassIslandIntegrationEnabled = value;
            OnPropertyChanged();
            if (!value)
            {
                SetClassIslandStatus(false, "未启用", null);
            }
            else if (!_isClassIslandConnected)
            {
                SetClassIslandStatus(false, "正在检测 HWWCIP 插件…", null);
            }

            _store.Save(_settings);
            SettingsChanged?.Invoke();
        }
    }

    public bool IsClassIslandConnected
    {
        get => _isClassIslandConnected;
        private set => SetProperty(ref _isClassIslandConnected, value);
    }

    public string ClassIslandConnectionText
    {
        get => _classIslandConnectionText;
        private set => SetProperty(ref _classIslandConnectionText, value);
    }

    public string ClassIslandPluginVersion
    {
        get => _classIslandPluginVersion;
        private set => SetProperty(ref _classIslandPluginVersion, value);
    }

    public string ClassIslandEndpointText => "http://127.0.0.1:32188/v1/schedule";

    public void SetClassIslandStatus(bool connected, string text, string? pluginVersion)
    {
        IsClassIslandConnected = connected;
        ClassIslandConnectionText = text;
        ClassIslandPluginVersion = pluginVersion ?? string.Empty;
    }

    private IBrush _backgroundBrush;

    public event Action? SettingsChanged;
    public event Action? RequestTomorrowPrompt;

    public IReadOnlyList<TimeZoneOption> TimeZones => _timeZones;
    public IReadOnlyList<ThemeOption> Themes => _themes;
    public IReadOnlyList<AccentColorPreset> AccentPresets { get; }
    public IReadOnlyList<string> BackgroundModes { get; } = ["纯色背景", "自定义图片"];
    public IReadOnlyList<BuiltInBackgroundOption> DefaultBackgrounds { get; }
    public IReadOnlyList<FullscreenPositionOption> FullscreenPositionOptions { get; } =
    [
        new("左上", "TopLeft"),
        new("右上", "TopRight"),
        new("左下", "BottomLeft"),
        new("右下", "BottomRight")
    ];

    public IRelayCommand ClearBackgroundImageCommand { get; }
    public IRelayCommand RequestTomorrowPromptCommand { get; }
    public IRelayCommand OpenDataFolderCommand { get; }
    public IRelayCommand OpenRepositoryCommand { get; }
    public IRelayCommand OpenLicenseCommand { get; }
    public IRelayCommand OpenPluginRepositoryCommand { get; }

    public TimeZoneOption? SelectedTimeZone
    {
        get => _selectedTimeZone;
        set
        {
            if (value is null || !SetProperty(ref _selectedTimeZone, value))
            {
                return;
            }

            _settings.TimeZoneId = value.Id;
            _store.Save(_settings);
            SettingsChanged?.Invoke();
        }
    }

    public ThemeOption? SelectedTheme
    {
        get => _selectedTheme;
        set
        {
            if (value is null || !SetProperty(ref _selectedTheme, value))
            {
                return;
            }

            _settings.Theme = value.Key;
            ThemeService.Apply(value.Key, _settings.AccentColorHex);
            _store.Save(_settings);
            SettingsChanged?.Invoke();
        }
    }

    public Color AccentColor
    {
        get => _accentColor;
        set
        {
            if (!SetProperty(ref _accentColor, value))
            {
                return;
            }

            _settings.AccentColorHex = value.ToString();
            OnPropertyChanged(nameof(AccentColorHex));
            ThemeService.Apply(_settings.Theme, _settings.AccentColorHex);
            _store.Save(_settings);
            SettingsChanged?.Invoke();
        }
    }

    public string AccentColorHex => _settings.AccentColorHex.ToUpperInvariant();

    public bool ShowSeconds
    {
        get => _settings.ShowSeconds;
        set
        {
            if (_settings.ShowSeconds == value)
            {
                return;
            }

            _settings.ShowSeconds = value;
            OnPropertyChanged();
            _store.Save(_settings);
            SettingsChanged?.Invoke();
        }
    }

    public int BackgroundModeIndex
    {
        get => _backgroundModeIndex;
        set
        {
            if (!SetProperty(ref _backgroundModeIndex, value))
            {
                return;
            }

            _settings.BackgroundMode = value == 1 ? "Image" : "Solid";
            _store.Save(_settings);
            OnPropertyChanged(nameof(IsSolidBackground));
            OnPropertyChanged(nameof(IsImageBackground));
            OnPropertyChanged(nameof(ShowBackgroundImage));
            SettingsChanged?.Invoke();
        }
    }

    public bool IsSolidBackground => _backgroundModeIndex == 0;
    public bool IsImageBackground => _backgroundModeIndex == 1;

    public BuiltInBackgroundOption? SelectedDefaultBackground
    {
        get => _selectedDefaultBackground;
        set
        {
            if (!SetProperty(ref _selectedDefaultBackground, value) ||
                _suppressDefaultBackgroundSelection ||
                value is null)
            {
                return;
            }

            ApplyBuiltInBackground(value);
        }
    }

    public Color BackgroundColor
    {
        get => _backgroundColor;
        set
        {
            if (!SetProperty(ref _backgroundColor, value))
            {
                return;
            }

            _settings.BackgroundColorHex = value.ToString();
            _backgroundBrush = new SolidColorBrush(value);
            OnPropertyChanged(nameof(BackgroundBrush));
            OnPropertyChanged(nameof(BackgroundColorHex));
            _store.Save(_settings);
            SettingsChanged?.Invoke();
        }
    }

    public string BackgroundColorHex => _settings.BackgroundColorHex.ToUpperInvariant();

    public IBrush BackgroundBrush
    {
        get => _backgroundBrush;
        private set => SetProperty(ref _backgroundBrush, value);
    }

    public double BackgroundDim
    {
        get => _backgroundDim;
        set
        {
            var clamped = Math.Clamp(value, 0, 0.8);
            if (!SetProperty(ref _backgroundDim, clamped))
            {
                return;
            }

            _settings.BackgroundDim = clamped;
            OnPropertyChanged(nameof(BackgroundDimPercent));
            _store.Save(_settings);
            SettingsChanged?.Invoke();
        }
    }

    public bool CompactFullscreen
    {
        get => _settings.CompactFullscreen;
        set
        {
            if (_settings.CompactFullscreen == value)
            {
                return;
            }

            _settings.CompactFullscreen = value;
            OnPropertyChanged();
            _store.Save(_settings);
            SettingsChanged?.Invoke();
        }
    }

    public FullscreenPositionOption? SelectedFullscreenPosition
    {
        get => _selectedFullscreenPosition;
        set
        {
            if (value is null || !SetProperty(ref _selectedFullscreenPosition, value))
            {
                return;
            }

            _settings.FullscreenControlsPosition = value.Value;
            _store.Save(_settings);
            SettingsChanged?.Invoke();
        }
    }

    public string BackgroundDimPercent => $"{Math.Round(_backgroundDim * 100):0}%";

    public Bitmap? BackgroundImage
    {
        get => _backgroundImage;
        private set
        {
            if (SetProperty(ref _backgroundImage, value))
            {
                OnPropertyChanged(nameof(HasBackgroundImage));
                OnPropertyChanged(nameof(HasNoBackgroundImage));
                OnPropertyChanged(nameof(ShowBackgroundImage));
                OnPropertyChanged(nameof(BackgroundImageName));
                OnPropertyChanged(nameof(HasCustomBackgroundImage));
            }
        }
    }

    public bool HasBackgroundImage => _backgroundImage is not null;
    public bool HasNoBackgroundImage => _backgroundImage is null;
    public bool ShowBackgroundImage => IsImageBackground && HasBackgroundImage;

    public bool HasCustomBackgroundImage => !string.IsNullOrWhiteSpace(_settings.BackgroundImagePath);

    public string BackgroundImageName => HasCustomBackgroundImage
        ? Path.GetFileName(_settings.BackgroundImagePath)
        : $"默认背景 · {BuiltInBackgrounds.Resolve(_settings.DefaultBackgroundId).DisplayName}";

    public string BackgroundImageStatus
    {
        get => _backgroundImageStatus;
        private set
        {
            if (SetProperty(ref _backgroundImageStatus, value))
            {
                OnPropertyChanged(nameof(HasImageStatus));
                OnPropertyChanged(nameof(HasImageError));
            }
        }
    }

    public bool HasImageStatus => !string.IsNullOrWhiteSpace(_backgroundImageStatus);
    public bool HasImageError { get; private set; }

    public bool AskTomorrowEnabled
    {
        get => _askTomorrowEnabled;
        set
        {
            if (!SetProperty(ref _askTomorrowEnabled, value))
            {
                return;
            }

            _settings.AskTomorrowEnabled = value;
            _store.Save(_settings);
            SettingsChanged?.Invoke();
        }
    }

    public TimeSpan? TomorrowPromptTime
    {
        get => _tomorrowPromptTime;
        set
        {
            if (value is not { } promptTime || !SetProperty(ref _tomorrowPromptTime, promptTime))
            {
                return;
            }

            _settings.AskTomorrowTime = $"{promptTime.Hours:00}:{promptTime.Minutes:00}";
            OnPropertyChanged(nameof(TomorrowPromptTimeText));
            _store.Save(_settings);
            SettingsChanged?.Invoke();
        }
    }

    public string TomorrowPromptTimeText => $"每天 {_settings.AskTomorrowTime} 后询问明天的考程";

    public bool BroadcastAnswerSheetEnabled
    {
        get => _settings.BroadcastAnswerSheetEnabled;
        set
        {
            if (_settings.BroadcastAnswerSheetEnabled == value)
            {
                return;
            }

            _settings.BroadcastAnswerSheetEnabled = value;
            OnPropertyChanged();
            _store.Save(_settings);
            SettingsChanged?.Invoke();
        }
    }

    public double BroadcastAnswerSheetMinutes
    {
        get => _settings.BroadcastAnswerSheetMinutes;
        set
        {
            var minutes = Math.Clamp((int)Math.Round(value), 1, 120);
            if (_settings.BroadcastAnswerSheetMinutes == minutes)
            {
                return;
            }

            _settings.BroadcastAnswerSheetMinutes = minutes;
            OnPropertyChanged();
            _store.Save(_settings);
            SettingsChanged?.Invoke();
        }
    }

    public string BroadcastAnswerSheetText
    {
        get => _settings.BroadcastAnswerSheetText;
        set
        {
            if (_settings.BroadcastAnswerSheetText == value)
            {
                return;
            }

            _settings.BroadcastAnswerSheetText = value ?? string.Empty;
            OnPropertyChanged();
            _store.Save(_settings);
            SettingsChanged?.Invoke();
        }
    }

    public bool BroadcastPaperEnabled
    {
        get => _settings.BroadcastPaperEnabled;
        set
        {
            if (_settings.BroadcastPaperEnabled == value)
            {
                return;
            }

            _settings.BroadcastPaperEnabled = value;
            OnPropertyChanged();
            _store.Save(_settings);
            SettingsChanged?.Invoke();
        }
    }

    public double BroadcastPaperMinutes
    {
        get => _settings.BroadcastPaperMinutes;
        set
        {
            var minutes = Math.Clamp((int)Math.Round(value), 1, 120);
            if (_settings.BroadcastPaperMinutes == minutes)
            {
                return;
            }

            _settings.BroadcastPaperMinutes = minutes;
            OnPropertyChanged();
            _store.Save(_settings);
            SettingsChanged?.Invoke();
        }
    }

    public string BroadcastPaperText
    {
        get => _settings.BroadcastPaperText;
        set
        {
            if (_settings.BroadcastPaperText == value)
            {
                return;
            }

            _settings.BroadcastPaperText = value ?? string.Empty;
            OnPropertyChanged();
            _store.Save(_settings);
            SettingsChanged?.Invoke();
        }
    }

    public bool BroadcastEndWarningEnabled
    {
        get => _settings.BroadcastEndWarningEnabled;
        set
        {
            if (_settings.BroadcastEndWarningEnabled == value)
            {
                return;
            }

            _settings.BroadcastEndWarningEnabled = value;
            OnPropertyChanged();
            _store.Save(_settings);
            SettingsChanged?.Invoke();
        }
    }

    public bool BroadcastEndCountdownEnabled
    {
        get => _settings.BroadcastEndCountdownEnabled;
        set
        {
            if (_settings.BroadcastEndCountdownEnabled == value)
            {
                return;
            }

            _settings.BroadcastEndCountdownEnabled = value;
            OnPropertyChanged();
            _store.Save(_settings);
            SettingsChanged?.Invoke();
        }
    }

    public string EndWarningFixedText => BroadcastDefaults.EndWarning15Text;

    public bool ScheduleCycleEnabled
    {
        get => _settings.ScheduleCycleEnabled;
        set
        {
            if (_settings.ScheduleCycleEnabled == value)
            {
                return;
            }

            _settings.ScheduleCycleEnabled = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ScheduleCycleDescription));
            _store.Save(_settings);
            SettingsChanged?.Invoke();
        }
    }

    public string ScheduleCycleDescription => ScheduleCycleEnabled
        ? "开启：最后一个考程日结束后，自动回到第一考程继续循环。"
        : "关闭：考程组按天依次执行，最后一个考程日结束后进入非考试日，不自动回到第一考程。";

    public bool DebugModeEnabled
    {
        get => _settings.DebugModeEnabled;
        set
        {
            if (_settings.DebugModeEnabled == value)
            {
                return;
            }

            _settings.DebugModeEnabled = value;
            OnPropertyChanged();
            _store.Save(_settings);
            SettingsChanged?.Invoke();
        }
    }

    public string DataDirectory => _store.DataDirectory;

    public const string RepositoryUrl = "https://github.com/79stardown/Huan-Yue-s-Exam-Helper";
    public const string LicenseUrl = "https://github.com/79stardown/Huan-Yue-s-Exam-Helper/blob/main/LICENSE";
    public const string PluginRepositoryUrl = "https://github.com/79stardown/HEH-Working-With-ClassIsland-Plugin";

    public string AppVersion =>
        typeof(SettingsViewModel).Assembly.GetName().Version?.ToString(3) ?? "1.2.1";

    public string CodenameDisplay => "Leona（蕾欧娜）";
    public string RepositoryDisplay => "github.com/79stardown/Huan-Yue-s-Exam-Helper";
    public string PluginRepositoryDisplay => "github.com/79stardown/HEH-Working-With-ClassIsland-Plugin";
    public string LicenseName => "MIT License";
    public string CopyrightText => "© 2026 79stardown · 以 MIT License 开源";
    public string RuntimeDescription => $".NET {Environment.Version.Major} · Avalonia 11.3.22 · FluentAvalonia 2.4.1";

    public bool HasImageLoadWarning => _store.LoadWarning is not null;

    public string? ImageLoadWarning => _store.LoadWarning;

    public void SetBackgroundImage(string sourcePath)
    {
        try
        {
            var imported = _store.ImportBackgroundImage(sourcePath);
            Bitmap bitmap;
            using (var stream = File.OpenRead(imported))
            {
                bitmap = new Bitmap(stream);
            }

            _settings.BackgroundImagePath = imported;
            _settings.BackgroundMode = "Image";
            _backgroundModeIndex = 1;
            OnPropertyChanged(nameof(BackgroundModeIndex));
            OnPropertyChanged(nameof(IsSolidBackground));
            OnPropertyChanged(nameof(IsImageBackground));
            OnPropertyChanged(nameof(ShowBackgroundImage));
            OnPropertyChanged(nameof(HasCustomBackgroundImage));
            SetSelectedDefaultBackground(null);
            HasImageError = false;
            BackgroundImageStatus = "图片已保存到本机配置目录。";
            BackgroundImage = bitmap;
            _store.Save(_settings);
            SettingsChanged?.Invoke();
        }
        catch (Exception ex)
        {
            HasImageError = true;
            BackgroundImageStatus = $"无法使用这张图片：{ex.Message}";
        }
    }

    public void ClearBackgroundImage()
    {
        _settings.BackgroundImagePath = string.Empty;
        _settings.BackgroundMode = "Image";
        _backgroundModeIndex = 1;
        OnPropertyChanged(nameof(BackgroundModeIndex));
        OnPropertyChanged(nameof(IsSolidBackground));
        OnPropertyChanged(nameof(IsImageBackground));
        OnPropertyChanged(nameof(ShowBackgroundImage));
        OnPropertyChanged(nameof(HasCustomBackgroundImage));
        OnPropertyChanged(nameof(BackgroundImageName));
        LoadBackgroundImage();
        HasImageError = false;
        BackgroundImageStatus = "已恢复默认背景库中的所选背景。";
        _store.Save(_settings);
        SettingsChanged?.Invoke();
    }

    private void ApplyBuiltInBackground(BuiltInBackgroundOption option)
    {
        _settings.DefaultBackgroundId = option.Id;
        _settings.BackgroundImagePath = string.Empty;
        _settings.BackgroundMode = "Image";
        _backgroundModeIndex = 1;
        OnPropertyChanged(nameof(BackgroundModeIndex));
        OnPropertyChanged(nameof(IsSolidBackground));
        OnPropertyChanged(nameof(IsImageBackground));
        OnPropertyChanged(nameof(ShowBackgroundImage));
        OnPropertyChanged(nameof(HasCustomBackgroundImage));
        OnPropertyChanged(nameof(BackgroundImageName));
        BackgroundImage = option.Preview;
        BackgroundImageStatus = $"已选择默认背景「{option.DisplayName}」。";
        HasImageError = false;
        _store.Save(_settings);
        SettingsChanged?.Invoke();
    }

    private void LoadBackgroundImage()
    {
        if (HasCustomBackgroundImage && File.Exists(_settings.BackgroundImagePath))
        {
            try
            {
                using var stream = File.OpenRead(_settings.BackgroundImagePath);
                BackgroundImage = new Bitmap(stream);
                SetSelectedDefaultBackground(null);
                return;
            }
            catch (Exception ex)
            {
                HasImageError = true;
                BackgroundImageStatus = $"自定义背景加载失败，已使用默认背景：{ex.Message}";
            }
        }
        else if (HasCustomBackgroundImage)
        {
            HasImageError = false;
            BackgroundImageStatus = "自定义背景文件不存在，已使用默认背景。";
        }

        var background = BuiltInBackgrounds.Resolve(_settings.DefaultBackgroundId);
        var option = DefaultBackgrounds.FirstOrDefault(item => item.Id == background.Id) ??
                     DefaultBackgrounds.FirstOrDefault();
        if (option is null)
        {
            BackgroundImage = null;
            return;
        }

        SetSelectedDefaultBackground(option);
        BackgroundImage = option.Preview;
    }

    private void SetSelectedDefaultBackground(BuiltInBackgroundOption? option)
    {
        _suppressDefaultBackgroundSelection = true;
        SelectedDefaultBackground = option;
        _suppressDefaultBackgroundSelection = false;
    }

    private static Bitmap? LoadBuiltInBackground(string assetUri)
    {
        try
        {
            using var stream = AssetLoader.Open(new Uri(assetUri));
            return new Bitmap(stream);
        }
        catch
        {
            return null;
        }
    }

    private static Color ParseColor(string value)
    {
        return Color.TryParse(value, out var color) ? color : Color.Parse("#0B1730");
    }

    private static Color ParseAccentColor(string value)
    {
        return Color.TryParse(value, out var color)
            ? color
            : Color.Parse(ThemeService.DefaultAccentHex);
    }

    private static AccentColorPreset CreateAccentPreset(string name, string hex) =>
        new(name, hex, new SolidColorBrush(Color.Parse(hex)));

    private void OpenDataFolder()
    {
        try
        {
            Directory.CreateDirectory(_store.DataDirectory);
            Process.Start(new ProcessStartInfo
            {
                FileName = _store.DataDirectory,
                UseShellExecute = true
            });
        }
        catch
        {
            // 打开资源管理器失败并不影响应用本身。
        }
    }

    private static void OpenExternal(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true
            });
        }
        catch
        {
            // 浏览器启动失败不影响应用本身。
        }
    }
}
