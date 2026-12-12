using System.Globalization;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ExamHelper.Models;
using ExamHelper.Services;

namespace ExamHelper.ViewModels;

public sealed class MainWindowViewModel : ObservableObject, IDisposable
{
    private static readonly CultureInfo ChineseCulture = CultureInfo.GetCultureInfo("zh-CN");

    private readonly AppSettings _settings;
    private readonly SettingsStore _store;
    private readonly DispatcherTimer _timer;
    private readonly ClassIslandBridgeClient _classIslandClient = new();
    private bool _classIslandPolling;
    private DateTimeOffset _nextClassIslandPoll;
    private DateTimeOffset _nextExamStatePublish;

    private bool _isHomeSelected = true;
    private bool _isScheduleSelected;
    private bool _isSettingsSelected;
    private bool _isDebugSelected;
    private bool _isFullscreen;
    private bool _promptVisible;
    private DateOnly _lastToday;
    private string _todayScheduleTitle = "今日考程";
    private string _currentSegmentSummary = "正在读取考程…";
    private string _sidebarDate = string.Empty;

    public MainWindowViewModel(AppSettings settings, SettingsStore store)
    {
        _settings = settings;
        _store = store;

        var timeZone = TimeZoneCatalog.Find(_settings.TimeZoneId);
        var today = ScheduleCycle.GetToday(timeZone);
        if (_settings.CycleAnchorDate is null)
        {
            ScheduleCycle.SetAnchor(_settings, today, 0);
            _store.Save(_settings);
        }

        Settings = new SettingsViewModel(_settings, _store);
        Schedule = new ScheduleViewModel(_settings, _store, RequestTomorrowPrompt);
        Home = new HomeViewModel(_settings, _store, ToggleFullscreen);
        Debug = new DebugConsoleViewModel(_settings, Settings);
        Debug.FullscreenPreviewRequested += OnDebugFullscreenPreview;

        Settings.SettingsChanged += OnSettingsChanged;
        Schedule.ScheduleChanged += OnScheduleChanged;
        Home.ScheduleOverrideChanged += OnHomeScheduleOverrideChanged;

        NavigateCommand = new RelayCommand<string>(Navigate);
        ToggleFullscreenCommand = new RelayCommand(ToggleFullscreen);

        _lastToday = today;
        RefreshAll(DateTimeOffset.UtcNow);
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => Tick();
    }

    public event Action? ToggleFullscreenRequested;
    public event Action? ShowTomorrowPromptRequested;

    public HomeViewModel Home { get; }
    public ScheduleViewModel Schedule { get; }
    public SettingsViewModel Settings { get; }
    public DebugConsoleViewModel Debug { get; }

    public IRelayCommand<string> NavigateCommand { get; }
    public IRelayCommand ToggleFullscreenCommand { get; }

    public bool IsHomeSelected
    {
        get => _isHomeSelected;
        private set => SetProperty(ref _isHomeSelected, value);
    }

    public bool IsScheduleSelected
    {
        get => _isScheduleSelected;
        private set => SetProperty(ref _isScheduleSelected, value);
    }

    public bool IsSettingsSelected
    {
        get => _isSettingsSelected;
        private set => SetProperty(ref _isSettingsSelected, value);
    }

    public bool IsDebugSelected
    {
        get => _isDebugSelected;
        private set => SetProperty(ref _isDebugSelected, value);
    }

    public bool IsFullscreen
    {
        get => _isFullscreen;
        private set
        {
            if (SetProperty(ref _isFullscreen, value))
            {
                OnPropertyChanged(nameof(IsWindowed));
            }
        }
    }

    public bool IsWindowed => !_isFullscreen;

    public string TodayScheduleTitle
    {
        get => _todayScheduleTitle;
        private set => SetProperty(ref _todayScheduleTitle, value);
    }

    public string CurrentSegmentSummary
    {
        get => _currentSegmentSummary;
        private set => SetProperty(ref _currentSegmentSummary, value);
    }

    public string SidebarDate
    {
        get => _sidebarDate;
        private set => SetProperty(ref _sidebarDate, value);
    }

    public string TomorrowPromptTitle => "明天是否为第一考程？";

    public string TomorrowPromptMessage
    {
        get
        {
            var timeZone = TimeZoneCatalog.Find(_settings.TimeZoneId);
            var today = ScheduleCycle.GetToday(timeZone);
            var tomorrow = today.AddDays(1);
            var count = _settings.ScheduleDays.Count;
            if (count == 0)
            {
                return "当前还没有考程日，请先在考程安排中添加。";
            }

            var todayIndex = ScheduleCycle.ResolveDayIndex(_settings, today);
            var yesDay = _settings.ScheduleDays[0].Name;
            var noIndex = todayIndex < 0 ? -1 : ScheduleCycle.NextDayIndex(_settings, todayIndex, false);
            var noDay = noIndex >= 0 && noIndex < count ? _settings.ScheduleDays[noIndex].Name : "非考试日";
            var hasNoNext = todayIndex < 0 ||
                            (!_settings.ScheduleCycleEnabled && todayIndex >= count - 1);
            var todayLine = todayIndex >= 0
                ? $"当前执行「{_settings.ScheduleDays[todayIndex].Name}」。"
                : "今天是非考试日。";
            var noLine = hasNoNext
                ? "选择「否」：明天继续为非考试日。"
                : $"选择「否」：按顺序轮换到「{noDay}」。";

            return $"今天是 {today.ToString("M月d日", ChineseCulture)}，{todayLine}\n" +
                   $"明天是 {tomorrow.ToString("M月d日", ChineseCulture)}。\n\n" +
                   $"选择「是」：明天从「{yesDay}」重新开始。\n" +
                   noLine;
        }
    }

    public string TomorrowFirstButtonText => "是，明天为第一考程";

    public string TomorrowNextButtonText
    {
        get
        {
            var count = _settings.ScheduleDays.Count;
            var timeZone = TimeZoneCatalog.Find(_settings.TimeZoneId);
            var today = ScheduleCycle.GetToday(timeZone);
            var todayIndex = ScheduleCycle.ResolveDayIndex(_settings, today);
            return todayIndex < 0 || (!_settings.ScheduleCycleEnabled && todayIndex >= count - 1)
                ? "否，明天为非考试日"
                : "否，按顺序轮换";
        }
    }

    public void Start()
    {
        RefreshAll(DateTimeOffset.UtcNow);
        CheckAutomaticPrompt(DateTimeOffset.UtcNow);
        _timer.Start();
    }

    public void Stop() => _timer.Stop();

    public void SetFullscreen(bool isFullscreen)
    {
        if (IsFullscreen == isFullscreen)
        {
            return;
        }

        IsFullscreen = isFullscreen;
        Home.IsFullscreen = isFullscreen;
        if (isFullscreen)
        {
            Navigate("home");
        }
    }

    public void RequestTomorrowPrompt()
    {
        if (_promptVisible)
        {
            return;
        }

        _promptVisible = true;
        OnPropertyChanged(nameof(TomorrowPromptMessage));
        OnPropertyChanged(nameof(TomorrowNextButtonText));
        ShowTomorrowPromptRequested?.Invoke();
    }

    public void ApplyTomorrowChoice(bool tomorrowIsFirst)
    {
        var timeZone = TimeZoneCatalog.Find(_settings.TimeZoneId);
        var today = ScheduleCycle.GetToday(timeZone);
        var tomorrow = today.AddDays(1);
        var todayIndex = ScheduleCycle.ResolveDayIndex(_settings, today);
        var count = _settings.ScheduleDays.Count;

        ScheduleCycle.ClearOverride(_settings, tomorrow);
        if (tomorrowIsFirst)
        {
            ScheduleCycle.SetAnchor(_settings, tomorrow, 0);
        }
        else if (todayIndex < 0 || (!_settings.ScheduleCycleEnabled && todayIndex >= count - 1))
        {
            ScheduleCycle.SetManualOverride(_settings, tomorrow, ScheduleCycle.OverrideNone, null);
        }
        else
        {
            var targetIndex = ScheduleCycle.NextDayIndex(_settings, todayIndex, false);
            ScheduleCycle.SetAnchor(_settings, tomorrow, targetIndex);
        }

        _settings.LastTomorrowPromptDate = today;
        _store.Save(_settings);
        Home.RefreshTodayScheduleChoices();
        Schedule.RefreshTomorrowPreview();
        RefreshAll(DateTimeOffset.UtcNow);
    }

    public void CompleteTomorrowPrompt()
    {
        _promptVisible = false;
    }

    public void Dispose()
    {
        _timer.Stop();
        Settings.SettingsChanged -= OnSettingsChanged;
        Schedule.ScheduleChanged -= OnScheduleChanged;
        Home.ScheduleOverrideChanged -= OnHomeScheduleOverrideChanged;
        Debug.FullscreenPreviewRequested -= OnDebugFullscreenPreview;
    }

    private void Tick()
    {
        var utcNow = DateTimeOffset.UtcNow;
        var timeZone = TimeZoneCatalog.Find(_settings.TimeZoneId);
        Home.RefreshClock(utcNow, timeZone);

        var today = ScheduleCycle.GetDate(utcNow, timeZone);
        if (today != _lastToday)
        {
            _lastToday = today;
            Home.RefreshTodayScheduleChoices();
            Schedule.RefreshTodayContext(today, ScheduleCycle.ResolveDayIndex(_settings, today), force: true);
        }

        RefreshScheduleContext(utcNow, timeZone);
        CheckAutomaticPrompt(utcNow);
        RefreshClassIslandIntegration(utcNow);

        if (utcNow >= _nextExamStatePublish)
        {
            _nextExamStatePublish = utcNow.AddSeconds(2);
            PublishExamState(utcNow, timeZone);
        }
    }

    private void PublishExamState(DateTimeOffset utcNow, TimeZoneInfo timeZone)
    {
        var local = TimeZoneInfo.ConvertTime(utcNow, timeZone);
        var today = DateOnly.FromDateTime(local.DateTime);
        var nowTime = local.TimeOfDay;
        var dayIndex = ScheduleCycle.ResolveDayIndex(_settings, today);
        var day = dayIndex >= 0 && dayIndex < _settings.ScheduleDays.Count
            ? _settings.ScheduleDays[dayIndex]
            : null;

        var windows = new List<ExamWindow>();
        var manualDate = _settings.ExamDate ?? today;
        if (ScheduleCycle.IsManualNonExamDay(_settings, today))
        {
            // 手动选择非考试日时不发布考试窗口。
        }
        else if (_settings.ExamStartTime is { } manualStart &&
                 _settings.ExamEndTime is { } manualEnd &&
                 manualEnd > manualStart &&
                 manualDate == today)
        {
            windows.Add(new ExamWindow(
                string.IsNullOrWhiteSpace(_settings.ExamSubject) ? "本场考试" : _settings.ExamSubject,
                manualStart,
                manualEnd));
        }
        else if (day is not null)
        {
            windows.AddRange(day.Segments
                .Where(segment => segment.Kind == SegmentKind.Exam && segment.EndTime > segment.StartTime)
                .OrderBy(segment => segment.StartTime)
                .Select(segment => new ExamWindow(segment.Name, segment.StartTime, segment.EndTime)));
        }

        var active = windows
            .Where(exam => exam.Start <= nowTime && nowTime < exam.End)
            .OrderByDescending(exam => exam.Start)
            .FirstOrDefault();
        var next = windows
            .Where(exam => exam.Start > nowTime)
            .OrderBy(exam => exam.Start)
            .FirstOrDefault();
        var last = windows
            .Where(exam => exam.End <= nowTime)
            .OrderByDescending(exam => exam.End)
            .FirstOrDefault();

        var state = new ClassIslandExamState
        {
            Date = today.ToString("yyyy-MM-dd"),
            DayName = day?.Name ?? string.Empty,
            UpdatedAt = DateTimeOffset.Now.ToString("O")
        };

        if (active is not null)
        {
            state.State = "Ongoing";
            state.Subject = active.Subject;
            state.Start = active.Start.ToString(@"hh\:mm");
            state.End = active.End.ToString(@"hh\:mm");
            state.NextSubject = next?.Subject ?? string.Empty;
            state.NextStart = next?.Start.ToString(@"hh\:mm") ?? string.Empty;
            state.NextEnd = next?.End.ToString(@"hh\:mm") ?? string.Empty;
        }
        else if (next is not null)
        {
            // 第一场开考前是 Upcoming；已经考过至少一场、但还没到最后一场结束时是 Between。
            state.State = windows.Any(exam => exam.Start <= nowTime) ? "Between" : "Upcoming";
            state.Subject = next.Subject;
            state.Start = next.Start.ToString(@"hh\:mm");
            state.End = next.End.ToString(@"hh\:mm");
        }
        else if (last is not null)
        {
            state.State = "Ended";
            state.Subject = last.Subject;
            state.Start = last.Start.ToString(@"hh\:mm");
            state.End = last.End.ToString(@"hh\:mm");
        }
        else
        {
            state.State = "None";
        }

        ClassIslandExamStateStore.Write(state);
    }

    private sealed record ExamWindow(string Subject, TimeSpan Start, TimeSpan End);

    private void RefreshAll(DateTimeOffset utcNow)
    {
        var timeZone = TimeZoneCatalog.Find(_settings.TimeZoneId);
        Home.RefreshClock(utcNow, timeZone);
        RefreshScheduleContext(utcNow, timeZone);
    }

    private void RefreshScheduleContext(DateTimeOffset utcNow, TimeZoneInfo timeZone)
    {
        var local = TimeZoneInfo.ConvertTime(utcNow, timeZone);
        var today = DateOnly.FromDateTime(local.DateTime);
        var todayIndex = ScheduleCycle.ResolveDayIndex(_settings, today);
        Home.SetManualNonExamDay(ScheduleCycle.IsManualNonExamDay(_settings, today));
        Schedule.RefreshTodayContext(today, todayIndex);

        SidebarDate = local.ToString("M月d日 dddd", ChineseCulture);

        if (_settings.ScheduleDays.Count == 0)
        {
            TodayScheduleTitle = "今日考程";
            CurrentSegmentSummary = "暂无考程";
            Home.SetScheduleContext(TodayScheduleTitle, CurrentSegmentSummary);
            Home.UpdateFullscreenExamContext(null, utcNow, timeZone, _settings.AutoScheduleEnabled);
            return;
        }

        if (todayIndex < 0 || todayIndex >= _settings.ScheduleDays.Count)
        {
            TodayScheduleTitle = "今日非考试日";
            CurrentSegmentSummary = _settings.ScheduleCycleEnabled
                ? "今天没有对应考程，可在首页手动选择今日考程"
                : "考程组已执行完毕，可在首页手动选择今日考程";
            Home.SetScheduleContext(TodayScheduleTitle, CurrentSegmentSummary);
            Home.UpdateFullscreenExamContext(null, utcNow, timeZone, _settings.AutoScheduleEnabled);
            return;
        }

        if (!_settings.AutoScheduleEnabled)
        {
            TodayScheduleTitle = "自动考程安排已关闭";
            CurrentSegmentSummary = "考程仍可编辑，开启后会自动显示今日环节";
            Home.SetScheduleContext(TodayScheduleTitle, CurrentSegmentSummary);
            Home.UpdateFullscreenExamContext(null, utcNow, timeZone, false);
            return;
        }

        var day = _settings.ScheduleDays[todayIndex];
        TodayScheduleTitle = $"今日 · {day.Name}";

        var nowTime = local.TimeOfDay;
        var active = day.Segments.FirstOrDefault(segment => segment.StartTime <= nowTime && nowTime < segment.EndTime);
        if (active is not null)
        {
            CurrentSegmentSummary = active.Kind switch
            {
                SegmentKind.Exam => $"正在考试 · {active.Name}  {active.StartTime:hh\\:mm}–{active.EndTime:hh\\:mm}",
                SegmentKind.Break => $"考间休息 · {active.Name}  {active.StartTime:hh\\:mm}–{active.EndTime:hh\\:mm}",
                _ => $"自习复习 · {active.Name}  {active.StartTime:hh\\:mm}–{active.EndTime:hh\\:mm}"
            };
        }
        else
        {
            var next = day.Segments
                .Where(segment => segment.StartTime > nowTime)
                .OrderBy(segment => segment.StartTime)
                .FirstOrDefault();
            CurrentSegmentSummary = next is not null
                ? $"下一环节 · {next.Name}  {next.StartTime:hh\\:mm} 开始"
                : day.Segments.Count == 0
                    ? "今天还没有安排环节"
                    : "今日考程已结束";
        }

        Home.SetScheduleContext(day.Name, CurrentSegmentSummary);
        Home.UpdateFullscreenExamContext(day, utcNow, timeZone, true);
    }

    private void CheckAutomaticPrompt(DateTimeOffset utcNow)
    {
        if (_promptVisible ||
            !_settings.AskTomorrowEnabled ||
            !_settings.AutoScheduleEnabled)
        {
            return;
        }

        var timeZone = TimeZoneCatalog.Find(_settings.TimeZoneId);
        var local = TimeZoneInfo.ConvertTime(utcNow, timeZone);
        var today = DateOnly.FromDateTime(local.DateTime);
        if (ScheduleCycle.ResolveDayIndex(_settings, today) < 0)
        {
            return;
        }

        if (_settings.LastTomorrowPromptDate == today)
        {
            return;
        }

        if (!TimeSpan.TryParse(_settings.AskTomorrowTime, out var promptTime) ||
            local.TimeOfDay < promptTime)
        {
            return;
        }

        _settings.LastTomorrowPromptDate = today;
        _store.Save(_settings);
        RequestTomorrowPrompt();
    }

    private void OnSettingsChanged()
    {
        var timeZone = TimeZoneCatalog.Find(_settings.TimeZoneId);
        var today = ScheduleCycle.GetToday(timeZone);
        Schedule.RefreshTodayContext(today, ScheduleCycle.ResolveDayIndex(_settings, today), force: true);
        Schedule.RefreshCycleState();
        Home.RefreshPreferences();
        Home.RefreshTodayScheduleChoices();
        RefreshAll(DateTimeOffset.UtcNow);

        if (!_settings.ClassIslandIntegrationEnabled)
        {
            Home.SetClassIslandSchedule(null);
            Settings.SetClassIslandStatus(false, "未启用", null);
        }
        else
        {
            _nextClassIslandPoll = DateTimeOffset.MinValue;
        }

        if (!_settings.DebugModeEnabled && IsDebugSelected)
        {
            Navigate("home");
        }
    }

    private void RefreshClassIslandIntegration(DateTimeOffset utcNow)
    {
        if (!_settings.ClassIslandIntegrationEnabled)
        {
            return;
        }

        if (_classIslandPolling || utcNow < _nextClassIslandPoll)
        {
            return;
        }

        _nextClassIslandPoll = utcNow.AddSeconds(3);
        _classIslandPolling = true;
        _ = PollClassIslandAsync();
    }

    private async Task PollClassIslandAsync()
    {
        var snapshot = await _classIslandClient.FetchAsync();
        _classIslandPolling = false;

        Dispatcher.UIThread.Post(() =>
        {
            if (!_settings.ClassIslandIntegrationEnabled)
            {
                Home.SetClassIslandSchedule(null);
                Settings.SetClassIslandStatus(false, "未启用", null);
                return;
            }

            if (snapshot is null)
            {
                Home.SetClassIslandSchedule(null);
                Settings.SetClassIslandStatus(
                    false,
                    "未检测到 HWWCIP 插件，或 ClassIsland 未运行。",
                    null);
                return;
            }

            Home.SetClassIslandSchedule(snapshot);
            Settings.SetClassIslandStatus(
                true,
                $"已连接 HWWCIP v{snapshot.PluginVersion}",
                snapshot.PluginVersion);
        });
    }

    private void OnScheduleChanged()
    {
        var timeZone = TimeZoneCatalog.Find(_settings.TimeZoneId);
        var today = ScheduleCycle.GetToday(timeZone);
        Schedule.RefreshTodayContext(today, ScheduleCycle.ResolveDayIndex(_settings, today), force: true);
        Home.RefreshTodayScheduleChoices();
        RefreshAll(DateTimeOffset.UtcNow);
    }

    private void OnHomeScheduleOverrideChanged()
    {
        var timeZone = TimeZoneCatalog.Find(_settings.TimeZoneId);
        var today = ScheduleCycle.GetToday(timeZone);
        Schedule.RefreshTodayContext(today, ScheduleCycle.ResolveDayIndex(_settings, today), force: true);
        Schedule.RefreshCycleState();
        RefreshAll(DateTimeOffset.UtcNow);
    }

    private void Navigate(string? page)
    {
        IsHomeSelected = string.Equals(page, "home", StringComparison.OrdinalIgnoreCase);
        IsScheduleSelected = string.Equals(page, "schedule", StringComparison.OrdinalIgnoreCase);
        IsSettingsSelected = string.Equals(page, "settings", StringComparison.OrdinalIgnoreCase);
        IsDebugSelected = string.Equals(page, "debug", StringComparison.OrdinalIgnoreCase);
    }

    private void ToggleFullscreen()
    {
        ToggleFullscreenRequested?.Invoke();
    }

    private void OnDebugFullscreenPreview(string text)
    {
        Home.PreviewBroadcast(text);
        if (!IsFullscreen)
        {
            ToggleFullscreenRequested?.Invoke();
        }
    }
}
