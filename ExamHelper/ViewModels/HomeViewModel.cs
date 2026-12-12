using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia;
using Avalonia.Layout;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ExamHelper.Models;
using ExamHelper.Services;

namespace ExamHelper.ViewModels;

public sealed class HomeViewModel : ObservableObject
{
    private static readonly CultureInfo ChineseCulture = CultureInfo.GetCultureInfo("zh-CN");

    private readonly AppSettings _settings;
    private readonly SettingsStore _store;
    private readonly Action _toggleFullscreen;

    private string _clockTime = "--:--";
    private string _clockSeconds = ":--";
    private string _dateText = string.Empty;
    private string _weekdayText = string.Empty;
    private string _timeZoneName = "北京时间";
    private string _timeZoneOffset = "UTC+08:00";
    private string _countdownText = string.Empty;
    private bool _hasCountdown;
    private bool _isFullscreen;
    private bool _isEditing;
    private string _editSubject = string.Empty;
    private DateTime? _editExamDate;
    private TimeSpan? _editStartTime;
    private TimeSpan? _editEndTime;
    private string _editError = string.Empty;
    private bool _isOverrideWarningVisible;
    private string _resetExamInfoMessage = string.Empty;
    private bool _isManualNonExamDay;
    private bool _showClassIslandSchedule;
    private string _classIslandScheduleLine = string.Empty;
    private string _classIslandNextLine = string.Empty;
    private string _classIslandFullscreenLine = string.Empty;
    private readonly HashSet<string> _firedBroadcastKeys = [];
    private readonly List<PendingBroadcast> _broadcastQueue = [];

    private string _todayScheduleLine = "今日暂无考程";
    private string _currentSegmentLine = string.Empty;
    private TodayScheduleChoice? _selectedTodayScheduleChoice;
    private bool _updatingTodayScheduleChoices;
    private string _fullscreenStatusLine = "尚未设置考试信息";
    private string _fullscreenSubjectText = "未设定";
    private string _fullscreenSessionText = string.Empty;
    private string _fullscreenNextCountdownText = string.Empty;
    private bool _showFullscreenNextCountdown;
    private string _broadcastText = string.Empty;
    private int _broadcastRevision;
    private bool _isBroadcasting;
    private DateTimeOffset _broadcastEndsAt;
    private bool _endCountdownActive;
    private string _endCountdownText = string.Empty;
    private DateOnly _broadcastContextDate;

    public HomeViewModel(AppSettings settings, SettingsStore store, Action toggleFullscreen)
    {
        _settings = settings;
        _store = store;
        _toggleFullscreen = toggleFullscreen;

        BeginEditCommand = new RelayCommand(BeginEdit);
        SaveEditCommand = new RelayCommand(SaveEdit);
        CancelEditCommand = new RelayCommand(CancelEdit);
        ConfirmOverrideCommand = new RelayCommand(ConfirmOverride);
        CancelOverrideCommand = new RelayCommand(CancelOverride);
        FillFromTodayCommand = new RelayCommand(FillFromTodaySchedule);
        ResetExamInfoCommand = new RelayCommand(ResetExamInfoFromSchedule);
        ClearExamTimesCommand = new RelayCommand(ClearExamTimes);
        ToggleFullscreenCommand = new RelayCommand(() => _toggleFullscreen());

        RefreshTodayScheduleChoices();
        RefreshClock(DateTimeOffset.UtcNow, TimeZoneCatalog.Find(_settings.TimeZoneId));
    }

    public event Action? ScheduleOverrideChanged;

    public ObservableCollection<TodayScheduleChoice> TodayScheduleChoices { get; } = [];

    public IRelayCommand BeginEditCommand { get; }
    public IRelayCommand SaveEditCommand { get; }
    public IRelayCommand CancelEditCommand { get; }
    public IRelayCommand ConfirmOverrideCommand { get; }
    public IRelayCommand CancelOverrideCommand { get; }
    public IRelayCommand FillFromTodayCommand { get; }
    public IRelayCommand ResetExamInfoCommand { get; }
    public IRelayCommand ClearExamTimesCommand { get; }
    public IRelayCommand ToggleFullscreenCommand { get; }

    public TodayScheduleChoice? SelectedTodayScheduleChoice
    {
        get => _selectedTodayScheduleChoice;
        set
        {
            if (!SetProperty(ref _selectedTodayScheduleChoice, value) ||
                _updatingTodayScheduleChoices ||
                value is null)
            {
                return;
            }

            var timeZone = TimeZoneCatalog.Find(_settings.TimeZoneId);
            var today = ScheduleCycle.GetToday(timeZone);
            if (string.Equals(value.Mode, ScheduleCycle.OverrideDay, StringComparison.OrdinalIgnoreCase) &&
                value.DayId is { } dayId)
            {
                ScheduleCycle.SetManualOverride(_settings, today, ScheduleCycle.OverrideDay, dayId);
            }
            else if (string.Equals(value.Mode, ScheduleCycle.OverrideNone, StringComparison.OrdinalIgnoreCase))
            {
                ScheduleCycle.SetManualOverride(_settings, today, ScheduleCycle.OverrideNone, null);
            }
            else
            {
                ScheduleCycle.SetManualOverride(_settings, today, ScheduleCycle.OverrideAuto, null);
            }

            _store.Save(_settings);
            ScheduleOverrideChanged?.Invoke();
        }
    }

    public string ClockTime
    {
        get => _clockTime;
        private set => SetProperty(ref _clockTime, value);
    }

    public string ClockSeconds
    {
        get => _clockSeconds;
        private set
        {
            if (SetProperty(ref _clockSeconds, value))
            {
                OnPropertyChanged(nameof(ClockSecondsInline));
            }
        }
    }

    public string ClockSecondsInline => ShowSeconds ? ClockSeconds : string.Empty;

    public string DateText
    {
        get => _dateText;
        private set => SetProperty(ref _dateText, value);
    }

    public string WeekdayText
    {
        get => _weekdayText;
        private set => SetProperty(ref _weekdayText, value);
    }

    public string TimeZoneName
    {
        get => _timeZoneName;
        private set => SetProperty(ref _timeZoneName, value);
    }

    public string TimeZoneOffset
    {
        get => _timeZoneOffset;
        private set => SetProperty(ref _timeZoneOffset, value);
    }

    public string CountdownText
    {
        get => _countdownText;
        private set => SetProperty(ref _countdownText, value);
    }

    public bool HasCountdown
    {
        get => _hasCountdown;
        private set => SetProperty(ref _hasCountdown, value);
    }

    public bool ShowSeconds => _settings.ShowSeconds;

    public string ExamSubject
    {
        get => string.IsNullOrWhiteSpace(_settings.ExamSubject) ? "未设置科目" : _settings.ExamSubject;
    }

    public bool HasExamSubject => !string.IsNullOrWhiteSpace(_settings.ExamSubject);

    public string ExamTimeDisplay => BuildExamTimeDisplay();

    public bool IsFullscreen
    {
        get => _isFullscreen;
        set
        {
            if (SetProperty(ref _isFullscreen, value))
            {
                OnPropertyChanged(nameof(IsWindowed));
                OnPropertyChanged(nameof(IsWindowEditing));
            }
        }
    }

    public bool IsWindowed => !_isFullscreen;

    public bool IsEditing
    {
        get => _isEditing;
        private set
        {
            if (SetProperty(ref _isEditing, value))
            {
                OnPropertyChanged(nameof(IsWindowEditing));
            }
        }
    }

    public bool IsOverrideWarningVisible
    {
        get => _isOverrideWarningVisible;
        private set => SetProperty(ref _isOverrideWarningVisible, value);
    }

    public bool IsWindowEditing => _isEditing && !_isFullscreen;

    public string EditSubject
    {
        get => _editSubject;
        set => SetProperty(ref _editSubject, value);
    }

    public DateTime? EditExamDate
    {
        get => _editExamDate;
        set => SetProperty(ref _editExamDate, value);
    }

    public TimeSpan? EditStartTime
    {
        get => _editStartTime;
        set => SetProperty(ref _editStartTime, value);
    }

    public TimeSpan? EditEndTime
    {
        get => _editEndTime;
        set => SetProperty(ref _editEndTime, value);
    }

    public string EditError
    {
        get => _editError;
        private set
        {
            if (SetProperty(ref _editError, value))
            {
                OnPropertyChanged(nameof(HasEditError));
            }
        }
    }

    public bool HasEditError => !string.IsNullOrWhiteSpace(_editError);

    public string ResetExamInfoMessage
    {
        get => _resetExamInfoMessage;
        private set
        {
            if (SetProperty(ref _resetExamInfoMessage, value))
            {
                OnPropertyChanged(nameof(HasResetExamInfoMessage));
            }
        }
    }

    public bool HasResetExamInfoMessage => !string.IsNullOrWhiteSpace(_resetExamInfoMessage);

    public bool ShowPaperCounts => !_isManualNonExamDay && !_showClassIslandSchedule;

    public bool CompactFullscreen => _settings.CompactFullscreen;

    public bool ShowCompactLayout => CompactFullscreen && ShowPaperCounts;

    public bool ShowRegularPaperCards => ShowPaperCounts && !CompactFullscreen;

    public HorizontalAlignment FullscreenControlsHorizontalAlignment =>
        _settings.FullscreenControlsPosition is "TopLeft" or "BottomLeft"
            ? HorizontalAlignment.Left
            : HorizontalAlignment.Right;

    public VerticalAlignment FullscreenControlsVerticalAlignment =>
        _settings.FullscreenControlsPosition is "BottomLeft" or "BottomRight"
            ? VerticalAlignment.Bottom
            : VerticalAlignment.Top;

    public Thickness FullscreenBrandingMargin =>
        _settings.FullscreenControlsPosition == "TopLeft"
            ? new Thickness(230, 0, 0, 0)
            : default;

    public bool ShowClassIslandSchedule
    {
        get => _showClassIslandSchedule;
        private set
        {
            if (SetProperty(ref _showClassIslandSchedule, value))
            {
                OnPropertyChanged(nameof(ShowPaperCounts));
                OnPropertyChanged(nameof(ShowCompactLayout));
                OnPropertyChanged(nameof(ShowRegularPaperCards));
            }
        }
    }

    public string ClassIslandScheduleLine
    {
        get => _classIslandScheduleLine;
        private set => SetProperty(ref _classIslandScheduleLine, value);
    }

    public string ClassIslandNextLine
    {
        get => _classIslandNextLine;
        private set => SetProperty(ref _classIslandNextLine, value);
    }

    public string ClassIslandFullscreenLine
    {
        get => _classIslandFullscreenLine;
        private set => SetProperty(ref _classIslandFullscreenLine, value);
    }

    public void SetClassIslandSchedule(ClassIslandBridgeSnapshot? snapshot)
    {
        var current = snapshot?.Current;
        var timeZone = TimeZoneCatalog.Find(_settings.TimeZoneId);
        if (current is null)
        {
            ShowClassIslandSchedule = false;
            ClassIslandScheduleLine = string.Empty;
            ClassIslandNextLine = string.Empty;
            ClassIslandFullscreenLine = string.Empty;
            UpdateCountdown(DateTimeOffset.UtcNow, timeZone);
            return;
        }

        var stateText = string.IsNullOrWhiteSpace(snapshot!.StateText)
            ? current.Type == "break" ? "课间" : "上课"
            : snapshot.StateText;
        var timeText = $"{current.Start}–{current.End}";
        var remainText = current.RemainingSeconds > 0
            ? (current.Type == "break" ? "距上课 " : "距下课 ") +
              FormatDuration(TimeSpan.FromSeconds(current.RemainingSeconds))
            : string.Empty;
        var nextText = snapshot.Next is null
            ? string.Empty
            : $"下一节 {snapshot.Next.Name}  {snapshot.Next.Start}";

        ClassIslandScheduleLine = $"{stateText} · {current.Name}  {timeText}";
        ClassIslandNextLine = nextText;
        ClassIslandFullscreenLine = $"ClassIsland日程 · {ClassIslandScheduleLine}" +
                                   (string.IsNullOrEmpty(remainText) ? string.Empty : $" · {remainText}") +
                                   (string.IsNullOrEmpty(nextText) ? string.Empty : $" · {nextText}");
        ShowClassIslandSchedule = true;
        SetEndCountdownActive(false);
        ShowFullscreenNextCountdown = false;
        FullscreenNextCountdownText = string.Empty;
        UpdateCountdown(DateTimeOffset.UtcNow, timeZone);
    }

    public string TodayScheduleLine
    {
        get => _todayScheduleLine;
        private set => SetProperty(ref _todayScheduleLine, value);
    }

    public string CurrentSegmentLine
    {
        get => _currentSegmentLine;
        private set => SetProperty(ref _currentSegmentLine, value);
    }

    /// <summary>
    /// 全屏左下角的状态必须来自主页手动填写的考试信息，
    /// 不能再引用考程里的当前环节，避免两处内容互相矛盾。
    /// </summary>
    public string FullscreenStatusLine
    {
        get => _fullscreenStatusLine;
        private set => SetProperty(ref _fullscreenStatusLine, value);
    }

    public string FullscreenSubjectText
    {
        get => _fullscreenSubjectText;
        private set => SetProperty(ref _fullscreenSubjectText, value);
    }

    public string FullscreenSessionText
    {
        get => _fullscreenSessionText;
        private set => SetProperty(ref _fullscreenSessionText, value);
    }

    public string FullscreenNextCountdownText
    {
        get => _fullscreenNextCountdownText;
        private set => SetProperty(ref _fullscreenNextCountdownText, value);
    }

    public bool ShowFullscreenNextCountdown
    {
        get => _showFullscreenNextCountdown;
        private set
        {
            if (SetProperty(ref _showFullscreenNextCountdown, value))
            {
                OnPropertyChanged(nameof(ShowFullscreenCountdown));
            }
        }
    }

    public bool ShowFullscreenCountdown => _showFullscreenNextCountdown && !_endCountdownActive;

    public string BroadcastText
    {
        get => _broadcastText;
        private set => SetProperty(ref _broadcastText, value);
    }

    public int BroadcastRevision
    {
        get => _broadcastRevision;
        private set => SetProperty(ref _broadcastRevision, value);
    }

    public bool IsBroadcasting
    {
        get => _isBroadcasting;
        private set
        {
            if (SetProperty(ref _isBroadcasting, value))
            {
                NotifyFullscreenVisibilityChanged();
            }
        }
    }

    public string EndCountdownText
    {
        get => _endCountdownText;
        private set => SetProperty(ref _endCountdownText, value);
    }

    public bool ShowEndCountdown => _endCountdownActive && !_isBroadcasting;

    public bool IsNormalClockVisible => !_isBroadcasting && !_endCountdownActive;

    public string PaperPagesText
    {
        get => _settings.PaperPages.ToString(ChineseCulture);
        set
        {
            if (int.TryParse(value, NumberStyles.Integer, ChineseCulture, out var pages))
            {
                SetPaperPages(pages);
            }

            // 无论输入是否合法，都从设置重新读取，避免界面保留非法内容。
            OnPropertyChanged();
        }
    }

    public double PaperPages
    {
        get => _settings.PaperPages;
        set
        {
            SetPaperPages((int)Math.Round(value));
            OnPropertyChanged();
        }
    }

    public string AnswerSheetPagesText
    {
        get => _settings.AnswerSheetPages.ToString(ChineseCulture);
        set
        {
            if (int.TryParse(value, NumberStyles.Integer, ChineseCulture, out var pages))
            {
                SetAnswerSheetPages(pages);
            }

            OnPropertyChanged();
        }
    }

    public double AnswerSheetPages
    {
        get => _settings.AnswerSheetPages;
        set
        {
            SetAnswerSheetPages((int)Math.Round(value));
            OnPropertyChanged();
        }
    }

    public void RefreshClock(DateTimeOffset utcNow, TimeZoneInfo timeZone)
    {
        var local = TimeZoneInfo.ConvertTime(utcNow, timeZone);
        ClockTime = local.ToString("HH:mm", ChineseCulture);
        ClockSeconds = local.ToString(":ss", ChineseCulture);
        DateText = local.ToString("yyyy年M月d日", ChineseCulture);
        WeekdayText = local.ToString("dddd", ChineseCulture);
        TimeZoneName = TimeZoneCatalog.GetFriendlyName(timeZone);
        TimeZoneOffset = TimeZoneCatalog.FormatOffset(timeZone.GetUtcOffset(local));
        UpdateCountdown(utcNow, timeZone);
        UpdateFullscreenStatusLine(utcNow, timeZone, local);
        OnPropertyChanged(nameof(ShowSeconds));
    }

    public void RefreshPreferences()
    {
        OnPropertyChanged(nameof(ShowSeconds));
        OnPropertyChanged(nameof(ClockSecondsInline));
        OnPropertyChanged(nameof(CompactFullscreen));
        OnPropertyChanged(nameof(ShowCompactLayout));
        OnPropertyChanged(nameof(ShowRegularPaperCards));
        OnPropertyChanged(nameof(FullscreenControlsHorizontalAlignment));
        OnPropertyChanged(nameof(FullscreenControlsVerticalAlignment));
        OnPropertyChanged(nameof(FullscreenBrandingMargin));
    }

    public void SetManualNonExamDay(bool value)
    {
        if (_isManualNonExamDay == value)
        {
            return;
        }

        _isManualNonExamDay = value;
        OnPropertyChanged(nameof(ShowPaperCounts));
        OnPropertyChanged(nameof(ShowCompactLayout));
        OnPropertyChanged(nameof(ShowRegularPaperCards));
        var timeZone = TimeZoneCatalog.Find(_settings.TimeZoneId);
        var utcNow = DateTimeOffset.UtcNow;
        UpdateCountdown(utcNow, timeZone);

        if (value)
        {
            _broadcastQueue.Clear();
            if (_isBroadcasting)
            {
                IsBroadcasting = false;
            }

            SetEndCountdownActive(false);
            ShowFullscreenNextCountdown = false;
            FullscreenNextCountdownText = string.Empty;
            FullscreenSubjectText = "非考试日";
            FullscreenSessionText = "今日没有考试安排";
            FullscreenStatusLine = "今日非考试日";
            NotifyFullscreenVisibilityChanged();
        }
    }

    public void RefreshTodayScheduleChoices()
    {
        var timeZone = TimeZoneCatalog.Find(_settings.TimeZoneId);
        var today = ScheduleCycle.GetToday(timeZone);

        _updatingTodayScheduleChoices = true;
        try
        {
            TodayScheduleChoices.Clear();
            var autoChoice = new TodayScheduleChoice("自动（按考程组）", ScheduleCycle.OverrideAuto, null);
            var noneChoice = new TodayScheduleChoice("非考试日", ScheduleCycle.OverrideNone, null);
            TodayScheduleChoices.Add(autoChoice);
            TodayScheduleChoices.Add(noneChoice);
            if (_settings.ClassIslandIntegrationEnabled)
            {
                TodayScheduleChoices.Add(new TodayScheduleChoice(
                    "非考试日—ClassIsland监听",
                    ScheduleCycle.OverrideNone,
                    null,
                    true));
            }

            foreach (var day in _settings.ScheduleDays)
            {
                TodayScheduleChoices.Add(new TodayScheduleChoice(day.Name, ScheduleCycle.OverrideDay, day.Id));
            }

            var selected = autoChoice;
            if (_settings.TodayScheduleOverrideDate == today)
            {
                if (string.Equals(_settings.TodayScheduleOverrideMode, ScheduleCycle.OverrideNone,
                        StringComparison.OrdinalIgnoreCase))
                {
                    selected = _settings.ClassIslandIntegrationEnabled
                        ? TodayScheduleChoices.FirstOrDefault(choice => choice.IsClassIslandListening) ?? noneChoice
                        : noneChoice;
                }
                else if (string.Equals(_settings.TodayScheduleOverrideMode, ScheduleCycle.OverrideDay,
                             StringComparison.OrdinalIgnoreCase) &&
                         _settings.TodayScheduleOverrideDayId is { } dayId)
                {
                    selected = TodayScheduleChoices.FirstOrDefault(choice =>
                        string.Equals(choice.Mode, ScheduleCycle.OverrideDay, StringComparison.OrdinalIgnoreCase) &&
                        choice.DayId == dayId) ?? autoChoice;
                }
            }

            SelectedTodayScheduleChoice = selected;
        }
        finally
        {
            _updatingTodayScheduleChoices = false;
        }
    }

    public void SetScheduleContext(string todayScheduleLine, string currentSegmentLine)
    {
        TodayScheduleLine = todayScheduleLine;
        CurrentSegmentLine = currentSegmentLine;
    }

    private void BeginEdit()
    {
        EditSubject = _settings.ExamSubject;
        EditExamDate = _settings.ExamDate?.ToDateTime(TimeOnly.MinValue);
        EditStartTime = _settings.ExamStartTime;
        EditEndTime = _settings.ExamEndTime;
        EditError = string.Empty;
        IsOverrideWarningVisible = false;
        ResetExamInfoMessage = string.Empty;
        IsEditing = true;
    }

    private void CancelEdit()
    {
        IsEditing = false;
        IsOverrideWarningVisible = false;
        EditError = string.Empty;
    }

    private void SaveEdit()
    {
        if (EditStartTime is null && EditEndTime is not null)
        {
            EditError = "请先设置考试开始时间。";
            return;
        }

        if (EditStartTime is { } start && EditEndTime is { } end && end <= start)
        {
            EditError = "结束时间必须晚于开始时间。";
            return;
        }

        var newSubject = EditSubject.Trim();
        var newDate = EditExamDate is { } date ? DateOnly.FromDateTime(date) : (DateOnly?)null;
        var hasChanges = newSubject != _settings.ExamSubject ||
                         newDate != _settings.ExamDate ||
                         EditStartTime != _settings.ExamStartTime ||
                         EditEndTime != _settings.ExamEndTime;

        if (!hasChanges)
        {
            IsEditing = false;
            IsOverrideWarningVisible = false;
            EditError = string.Empty;
            return;
        }

        if (_settings.AutoScheduleEnabled)
        {
            IsOverrideWarningVisible = true;
            return;
        }

        ApplyExamEdit(newSubject, newDate);
    }

    private void ConfirmOverride()
    {
        IsOverrideWarningVisible = false;
        var newSubject = EditSubject.Trim();
        var newDate = EditExamDate is { } date ? DateOnly.FromDateTime(date) : (DateOnly?)null;
        ApplyExamEdit(newSubject, newDate);
    }

    private void CancelOverride()
    {
        IsOverrideWarningVisible = false;
    }

    private void ApplyExamEdit(string subject, DateOnly? date)
    {
        _settings.ExamSubject = subject;
        _settings.ExamDate = date;
        _settings.ExamStartTime = EditStartTime;
        _settings.ExamEndTime = EditEndTime;
        _store.Save(_settings);

        EditError = string.Empty;
        IsOverrideWarningVisible = false;
        IsEditing = false;
        NotifyExamInfoChanged();
        var timeZone = TimeZoneCatalog.Find(_settings.TimeZoneId);
        var utcNow = DateTimeOffset.UtcNow;
        var local = TimeZoneInfo.ConvertTime(utcNow, timeZone);
        UpdateCountdown(utcNow, timeZone);
        UpdateFullscreenStatusLine(utcNow, timeZone, local);
    }

    private void ClearExamTimes()
    {
        EditStartTime = null;
        EditEndTime = null;
        EditError = string.Empty;
    }

    private void ResetExamInfoFromSchedule()
    {
        var timeZone = TimeZoneCatalog.Find(_settings.TimeZoneId);
        var today = ScheduleCycle.GetToday(timeZone);
        var localNow = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, timeZone);
        var dayIndex = ScheduleCycle.ResolveDayIndex(_settings, today);

        if (_settings.ScheduleDays.Count == 0 || dayIndex < 0 || dayIndex >= _settings.ScheduleDays.Count)
        {
            ResetExamInfoMessage = "今日为非考试日，没有可回填的考程。";
            return;
        }

        var day = _settings.ScheduleDays[dayIndex];
        var nowTime = localNow.TimeOfDay;
        var exams = day.Segments
            .Where(segment => segment.Kind == SegmentKind.Exam)
            .OrderBy(segment => segment.StartTime)
            .ToList();

        var target = exams.FirstOrDefault(segment =>
                         segment.StartTime <= nowTime && nowTime < segment.EndTime)
                     ?? exams.FirstOrDefault(segment => segment.StartTime > nowTime)
                     ?? exams.LastOrDefault();

        if (target is null)
        {
            ResetExamInfoMessage = "今日考程中还没有考试安排。";
            return;
        }

        _settings.ExamSubject = target.Name;
        _settings.ExamDate = today;
        _settings.ExamStartTime = target.StartTime;
        _settings.ExamEndTime = target.EndTime;
        _store.Save(_settings);

        NotifyExamInfoChanged();
        UpdateCountdown(DateTimeOffset.UtcNow, timeZone);
        UpdateFullscreenStatusLine(DateTimeOffset.UtcNow, timeZone, localNow);
        UpdateFullscreenExamContext(day, DateTimeOffset.UtcNow, timeZone, _settings.AutoScheduleEnabled);
        ResetExamInfoMessage = $"已重置为考程中的「{target.Name}」";
    }

    private void FillFromTodaySchedule()
    {
        var timeZone = TimeZoneCatalog.Find(_settings.TimeZoneId);
        var today = ScheduleCycle.GetToday(timeZone);
        var dayIndex = ScheduleCycle.ResolveDayIndex(_settings, today);
        if (dayIndex < 0 || dayIndex >= _settings.ScheduleDays.Count)
        {
            EditError = "今日没有可用的考程。";
            return;
        }

        var day = _settings.ScheduleDays[dayIndex];
        var nowTime = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, timeZone).TimeOfDay;
        var exam = day.Segments
                       .Where(segment => segment.Kind == SegmentKind.Exam)
                       .OrderBy(segment => segment.StartTime)
                       .FirstOrDefault(segment => segment.EndTime >= nowTime)
                   ?? day.Segments
                       .Where(segment => segment.Kind == SegmentKind.Exam)
                       .OrderBy(segment => segment.StartTime)
                       .FirstOrDefault();

        if (exam is null)
        {
            EditError = "今日考程中还没有考试环节。";
            return;
        }

        EditSubject = exam.Name;
        EditExamDate = today.ToDateTime(TimeOnly.MinValue);
        EditStartTime = exam.StartTime;
        EditEndTime = exam.EndTime;
        EditError = string.Empty;
    }

    private void SetPaperPages(int value)
    {
        var clamped = Math.Clamp(value, 1, 999);
        if (_settings.PaperPages == clamped)
        {
            return;
        }

        _settings.PaperPages = clamped;
        _store.Save(_settings);
        OnPropertyChanged(nameof(PaperPagesText));
        OnPropertyChanged(nameof(PaperPages));
    }

    private void SetAnswerSheetPages(int value)
    {
        var clamped = Math.Clamp(value, 1, 999);
        if (_settings.AnswerSheetPages == clamped)
        {
            return;
        }

        _settings.AnswerSheetPages = clamped;
        _store.Save(_settings);
        OnPropertyChanged(nameof(AnswerSheetPagesText));
        OnPropertyChanged(nameof(AnswerSheetPages));
    }

    private void NotifyExamInfoChanged()
    {
        OnPropertyChanged(nameof(ExamSubject));
        OnPropertyChanged(nameof(HasExamSubject));
        OnPropertyChanged(nameof(ExamTimeDisplay));
    }

    private string BuildExamTimeDisplay()
    {
        var datePart = _settings.ExamDate?.ToString("yyyy年M月d日", ChineseCulture);
        var start = _settings.ExamStartTime;
        var end = _settings.ExamEndTime;

        if (start is null && end is null)
        {
            return datePart is null ? "未设置考试时间" : datePart;
        }

        var timePart = (start, end) switch
        {
            ({ } s, { } e) => $"{s:hh\\:mm} – {e:hh\\:mm}",
            ({ } s, null) => $"{s:hh\\:mm} 起",
            (null, { } e) => $"至 {e:hh\\:mm}",
            _ => string.Empty
        };

        return string.IsNullOrEmpty(datePart) ? timePart : $"{datePart}  {timePart}";
    }

    private void UpdateCountdown(DateTimeOffset utcNow, TimeZoneInfo timeZone)
    {
        if (_isManualNonExamDay || _showClassIslandSchedule)
        {
            HasCountdown = false;
            CountdownText = string.Empty;
            return;
        }

        if (_settings.ExamDate is not { } examDate || _settings.ExamStartTime is not { } start)
        {
            HasCountdown = false;
            CountdownText = string.Empty;
            return;
        }

        var startLocal = examDate.ToDateTime(TimeOnly.FromTimeSpan(start));
        var startOffset = new DateTimeOffset(startLocal, timeZone.GetUtcOffset(startLocal));

        DateTimeOffset? endOffset = null;
        if (_settings.ExamEndTime is { } end && end > start)
        {
            var endLocal = examDate.ToDateTime(TimeOnly.FromTimeSpan(end));
            endOffset = new DateTimeOffset(endLocal, timeZone.GetUtcOffset(endLocal));
        }

        HasCountdown = true;
        if (utcNow < startOffset)
        {
            CountdownText = $"距开考 · {FormatDuration(startOffset - utcNow)}";
        }
        else if (endOffset is { } examEnd && utcNow < examEnd)
        {
            CountdownText = $"考试进行中 · 距结束 {FormatDuration(examEnd - utcNow)}";
        }
        else if (endOffset is { } finished)
        {
            CountdownText = "本场考试已结束";
        }
        else
        {
            CountdownText = "考试已开始";
        }
    }

    public void UpdateFullscreenExamContext(
        ScheduleDay? day,
        DateTimeOffset utcNow,
        TimeZoneInfo timeZone,
        bool autoScheduleEnabled)
    {
        var localNow = TimeZoneInfo.ConvertTime(utcNow, timeZone);
        var today = DateOnly.FromDateTime(localNow.DateTime);
        if (_broadcastContextDate != today)
        {
            _broadcastContextDate = today;
            _firedBroadcastKeys.Clear();
            _broadcastQueue.Clear();
            if (_isBroadcasting)
            {
                IsBroadcasting = false;
            }
        }

        var manualExam = _isManualNonExamDay ? null : BuildManualExamOccurrence(today, timeZone);
        if (!autoScheduleEnabled && manualExam is null)
        {
            _broadcastQueue.Clear();
            if (_isBroadcasting)
            {
                IsBroadcasting = false;
            }

            SetEndCountdownActive(false);
            ShowFullscreenNextCountdown = false;
            FullscreenNextCountdownText = string.Empty;
            if (_isManualNonExamDay)
            {
                FullscreenSubjectText = "非考试日";
                FullscreenSessionText = "今日没有考试安排";
                FullscreenStatusLine = "今日非考试日";
            }
            else
            {
                ApplyManualFullscreenContext(utcNow, timeZone);
            }

            NotifyFullscreenVisibilityChanged();
            return;
        }

        // 主页填写的考试（今天）优先级最高，连播报触发也使用它；
        // 只有主页没有完整起止时间时才回退到自动考程。
        var exams = manualExam is not null
            ? new List<ExamOccurrence> { manualExam }
            : autoScheduleEnabled
                ? BuildExamOccurrences(day, today, timeZone)
                : [];

        var activeExam = exams
            .Where(exam => exam.Start <= utcNow && utcNow < exam.End)
            .OrderByDescending(exam => exam.Start)
            .FirstOrDefault();
        var nextExam = exams
            .Where(exam => exam.Start > utcNow)
            .OrderBy(exam => exam.Start)
            .FirstOrDefault();

        if (_isBroadcasting && utcNow >= _broadcastEndsAt)
        {
            IsBroadcasting = false;
        }

        if (activeExam is not null)
        {
            var subject = string.IsNullOrWhiteSpace(activeExam.Name) ? "考试" : activeExam.Name;
            FullscreenSubjectText = subject;
            FullscreenSessionText = $"{activeExam.Start:HH:mm} – {activeExam.End:HH:mm}";
            FullscreenStatusLine = $"正在考试 · {subject}  {activeExam.Start:HH:mm}–{activeExam.End:HH:mm}";
        }
        else if (nextExam is not null)
        {
            var subject = string.IsNullOrWhiteSpace(nextExam.Name) ? "考试" : nextExam.Name;
            FullscreenSubjectText = $"下一场为{subject}";
            FullscreenSessionText = $"预计 {nextExam.Start:HH:mm} 开考";
            FullscreenStatusLine = $"下一场 · {subject}  {nextExam.Start:HH:mm} 开考";
        }
        else if (exams.Count == 0)
        {
            FullscreenSubjectText = "未设定";
            FullscreenSessionText = "今日暂无考试";
            FullscreenStatusLine = "今日暂无考试";
        }
        else
        {
            FullscreenSubjectText = "今日考试已结束";
            FullscreenSessionText = "请留意后续考程安排";
            FullscreenStatusLine = "今日考试已结束";
        }

        var inEndCountdownWindow = activeExam is not null &&
                                   _settings.BroadcastEndCountdownEnabled &&
                                   utcNow >= activeExam.End.AddMinutes(-15) &&
                                   utcNow < activeExam.End;
        SetEndCountdownActive(inEndCountdownWindow);
        if (inEndCountdownWindow && activeExam is not null)
        {
            EndCountdownText = FormatCountdown(activeExam.End - utcNow);
        }

        ShowFullscreenNextCountdown = activeExam is null && nextExam is not null;
        if (ShowFullscreenNextCountdown && nextExam is not null)
        {
            FullscreenNextCountdownText = $"距离开考 · {FormatDuration(nextExam.Start - utcNow)}";
        }
        else
        {
            FullscreenNextCountdownText = string.Empty;
        }

        if (_isManualNonExamDay)
        {
            _broadcastQueue.Clear();
            if (_isBroadcasting)
            {
                IsBroadcasting = false;
            }

            SetEndCountdownActive(false);
            ShowFullscreenNextCountdown = false;
            FullscreenNextCountdownText = string.Empty;
            FullscreenSubjectText = "非考试日";
            FullscreenSessionText = "今日没有考试安排";
            FullscreenStatusLine = "今日非考试日";
        }
        else
        {
            EnqueueDueBroadcasts(exams, utcNow);
            PumpBroadcastQueue(utcNow);
            ApplyManualDisplayOverride(utcNow, timeZone, localNow);
        }

        NotifyFullscreenVisibilityChanged();
    }

    /// <summary>仅用于预览/截图验证滚动播报，不会写入已触发记录。</summary>
    public void PreviewBroadcast(string text)
    {
        var normalized = NormalizeBroadcastText(text);
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return;
        }

        StartBroadcast(normalized, DateTimeOffset.UtcNow);
    }

    private ExamOccurrence? BuildManualExamOccurrence(DateOnly today, TimeZoneInfo timeZone)
    {
        if (_settings.ExamStartTime is not { } start ||
            _settings.ExamEndTime is not { } end ||
            end <= start)
        {
            return null;
        }

        var examDate = _settings.ExamDate ?? today;
        if (examDate != today)
        {
            return null;
        }

        var startLocal = examDate.ToDateTime(TimeOnly.FromTimeSpan(start));
        var endLocal = examDate.ToDateTime(TimeOnly.FromTimeSpan(end));
        return new ExamOccurrence(
            Guid.Empty,
            string.IsNullOrWhiteSpace(_settings.ExamSubject) ? "本场考试" : _settings.ExamSubject,
            new DateTimeOffset(startLocal, timeZone.GetUtcOffset(startLocal)),
            new DateTimeOffset(endLocal, timeZone.GetUtcOffset(endLocal)));
    }

    private void ApplyManualFullscreenContext(DateTimeOffset utcNow, TimeZoneInfo timeZone)
    {
        if (!HasManualExamConfiguration())
        {
            FullscreenSubjectText = "未设定";
            FullscreenSessionText = "自动考程安排已关闭";
            FullscreenStatusLine = "自动考程安排已关闭";
            return;
        }

        var localNow = TimeZoneInfo.ConvertTime(utcNow, timeZone);
        ApplyManualDisplayOverride(utcNow, timeZone, localNow);
    }

    private bool HasManualExamConfiguration() =>
        !string.IsNullOrWhiteSpace(_settings.ExamSubject) ||
        _settings.ExamDate is not null ||
        _settings.ExamStartTime is not null ||
        _settings.ExamEndTime is not null;

    private void ApplyManualDisplayOverride(
        DateTimeOffset utcNow,
        TimeZoneInfo timeZone,
        DateTimeOffset localNow)
    {
        if (_isManualNonExamDay || !HasManualExamConfiguration())
        {
            return;
        }

        FullscreenSubjectText = string.IsNullOrWhiteSpace(_settings.ExamSubject)
            ? "本场考试"
            : _settings.ExamSubject;
        FullscreenSessionText = ExamTimeDisplay;
        UpdateFullscreenStatusLine(utcNow, timeZone, localNow);

        if (HasCountdown && !_showClassIslandSchedule)
        {
            FullscreenNextCountdownText = CountdownText;
            ShowFullscreenNextCountdown = true;
        }
        else
        {
            FullscreenNextCountdownText = string.Empty;
            ShowFullscreenNextCountdown = false;
        }
    }

    private void EnqueueDueBroadcasts(IReadOnlyList<ExamOccurrence> exams, DateTimeOffset now)
    {
        var due = new List<PendingBroadcast>();
        var triggerWindow = TimeSpan.FromSeconds(90);

        foreach (var exam in exams)
        {
            AddAnswerSheetTrigger(exam, now, triggerWindow, due);
            AddPaperTrigger(exam, now, triggerWindow, due);
            AddEndWarningTrigger(exam, now, triggerWindow, due);
            AddExamEndTrigger(exam, now, triggerWindow, due);
        }

        foreach (var item in due.OrderBy(item => item.TriggerTime).ThenBy(item => item.Priority))
        {
            _broadcastQueue.Add(item);
        }
    }

    private void AddAnswerSheetTrigger(
        ExamOccurrence exam,
        DateTimeOffset now,
        TimeSpan window,
        ICollection<PendingBroadcast> due)
    {
        if (!_settings.BroadcastAnswerSheetEnabled ||
            string.IsNullOrWhiteSpace(_settings.BroadcastAnswerSheetText))
        {
            return;
        }

        var trigger = exam.Start.AddMinutes(-_settings.BroadcastAnswerSheetMinutes);
        var key = BuildTriggerKey(exam, "answer", trigger);
        if (_firedBroadcastKeys.Contains(key) || now < trigger || now >= trigger + window)
        {
            return;
        }

        _firedBroadcastKeys.Add(key);
        due.Add(new PendingBroadcast(
            NormalizeBroadcastText(_settings.BroadcastAnswerSheetText),
            trigger,
            2));
    }

    private void AddPaperTrigger(
        ExamOccurrence exam,
        DateTimeOffset now,
        TimeSpan window,
        ICollection<PendingBroadcast> due)
    {
        if (!_settings.BroadcastPaperEnabled ||
            string.IsNullOrWhiteSpace(_settings.BroadcastPaperText))
        {
            return;
        }

        var trigger = exam.Start.AddMinutes(-_settings.BroadcastPaperMinutes);
        var key = BuildTriggerKey(exam, "paper", trigger);
        if (_firedBroadcastKeys.Contains(key) || now < trigger || now >= trigger + window)
        {
            return;
        }

        _firedBroadcastKeys.Add(key);
        due.Add(new PendingBroadcast(
            NormalizeBroadcastText(_settings.BroadcastPaperText),
            trigger,
            3));
    }

    private void AddEndWarningTrigger(
        ExamOccurrence exam,
        DateTimeOffset now,
        TimeSpan window,
        ICollection<PendingBroadcast> due)
    {
        if (!_settings.BroadcastEndWarningEnabled)
        {
            return;
        }

        var trigger = exam.End.AddMinutes(-15);
        var key = BuildTriggerKey(exam, "end-warning", trigger);
        if (_firedBroadcastKeys.Contains(key) || now < trigger || now >= trigger + window)
        {
            return;
        }

        _firedBroadcastKeys.Add(key);
        due.Add(new PendingBroadcast(BroadcastDefaults.EndWarning15Text, trigger, 1));
    }

    private void AddExamEndTrigger(
        ExamOccurrence exam,
        DateTimeOffset now,
        TimeSpan window,
        ICollection<PendingBroadcast> due)
    {
        var trigger = exam.End;
        var key = BuildTriggerKey(exam, "exam-end", trigger);
        if (_firedBroadcastKeys.Contains(key) || now < trigger || now >= trigger + window)
        {
            return;
        }

        _firedBroadcastKeys.Add(key);
        due.Add(new PendingBroadcast(BroadcastDefaults.ExamEndText, trigger, 0));
    }

    private void PumpBroadcastQueue(DateTimeOffset now)
    {
        if (_isBroadcasting)
        {
            return;
        }

        while (_broadcastQueue.Count > 0)
        {
            var next = _broadcastQueue
                .OrderBy(item => item.TriggerTime)
                .ThenBy(item => item.Priority)
                .First();
            _broadcastQueue.Remove(next);
            if (string.IsNullOrWhiteSpace(next.Text))
            {
                continue;
            }

            StartBroadcast(next.Text, now);
            return;
        }
    }

    private void StartBroadcast(string text, DateTimeOffset now)
    {
        BroadcastText = text;
        BroadcastRevision++;
        var seconds = Math.Clamp((text.Length * 34.0 + 1800) / 150.0 + 2, 12, 75);
        _broadcastEndsAt = now.AddSeconds(seconds);
        IsBroadcasting = true;
    }

    private void SetEndCountdownActive(bool active)
    {
        if (_endCountdownActive == active)
        {
            if (!active)
            {
                EndCountdownText = string.Empty;
            }

            return;
        }

        _endCountdownActive = active;
        if (!active)
        {
            EndCountdownText = string.Empty;
        }

        OnPropertyChanged(nameof(ShowEndCountdown));
        NotifyFullscreenVisibilityChanged();
    }

    private void NotifyFullscreenVisibilityChanged()
    {
        OnPropertyChanged(nameof(IsNormalClockVisible));
        OnPropertyChanged(nameof(ShowEndCountdown));
        OnPropertyChanged(nameof(ShowFullscreenCountdown));
    }

    private static List<ExamOccurrence> BuildExamOccurrences(
        ScheduleDay? day,
        DateOnly today,
        TimeZoneInfo timeZone)
    {
        if (day is null)
        {
            return [];
        }

        var result = new List<ExamOccurrence>();
        foreach (var segment in day.Segments.Where(segment => segment.Kind == SegmentKind.Exam))
        {
            if (segment.EndTime <= segment.StartTime)
            {
                continue;
            }

            var startLocal = today.ToDateTime(TimeOnly.FromTimeSpan(segment.StartTime));
            var endLocal = today.ToDateTime(TimeOnly.FromTimeSpan(segment.EndTime));
            result.Add(new ExamOccurrence(
                segment.Id,
                segment.Name,
                new DateTimeOffset(startLocal, timeZone.GetUtcOffset(startLocal)),
                new DateTimeOffset(endLocal, timeZone.GetUtcOffset(endLocal))));
        }

        return result;
    }

    private static string BuildTriggerKey(ExamOccurrence exam, string kind, DateTimeOffset trigger) =>
        $"{exam.Id:N}|{kind}|{trigger:O}";

    private static string NormalizeBroadcastText(string text) =>
        string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static string FormatCountdown(TimeSpan span)
    {
        if (span < TimeSpan.Zero)
        {
            span = TimeSpan.Zero;
        }

        return span.TotalHours >= 1
            ? $"{(int)span.TotalHours:00}:{span.Minutes:00}:{span.Seconds:00}"
            : $"{(int)span.TotalMinutes:00}:{span.Seconds:00}";
    }

    private sealed record ExamOccurrence(
        Guid Id,
        string Name,
        DateTimeOffset Start,
        DateTimeOffset End);

    private sealed record PendingBroadcast(string Text, DateTimeOffset TriggerTime, int Priority);

    private void UpdateFullscreenStatusLine(
        DateTimeOffset utcNow,
        TimeZoneInfo timeZone,
        DateTimeOffset localNow)
    {
        if (_isManualNonExamDay)
        {
            FullscreenSubjectText = "非考试日";
            FullscreenSessionText = "今日没有考试安排";
            FullscreenStatusLine = "今日非考试日";
            return;
        }

        var subject = string.IsNullOrWhiteSpace(_settings.ExamSubject) ? "本场考试" : _settings.ExamSubject;

        if (_settings.ExamDate is not { } examDate)
        {
            if (_settings.ExamStartTime is { } timeOnlyStart)
            {
                var timeText = _settings.ExamEndTime is { } timeOnlyEnd && timeOnlyEnd > timeOnlyStart
                    ? $"{timeOnlyStart:hh\\:mm}–{timeOnlyEnd:hh\\:mm}"
                    : $"{timeOnlyStart:hh\\:mm} 起";
                FullscreenStatusLine = $"{subject}  ·  {timeText}";
            }
            else
            {
                FullscreenStatusLine = string.IsNullOrWhiteSpace(_settings.ExamSubject)
                    ? "尚未设置考试信息"
                    : subject;
            }

            return;
        }

        var dateText = examDate.ToString("M月d日", ChineseCulture);
        if (_settings.ExamStartTime is not { } start)
        {
            FullscreenStatusLine = $"{subject}  ·  {dateText}";
            return;
        }

        var startLocal = examDate.ToDateTime(TimeOnly.FromTimeSpan(start));
        var startOffset = new DateTimeOffset(startLocal, timeZone.GetUtcOffset(startLocal));
        DateTimeOffset? endOffset = null;
        if (_settings.ExamEndTime is { } end && end > start)
        {
            var endLocal = examDate.ToDateTime(TimeOnly.FromTimeSpan(end));
            endOffset = new DateTimeOffset(endLocal, timeZone.GetUtcOffset(endLocal));
        }

        var timeRange = _settings.ExamEndTime is { } displayEnd && displayEnd > start
            ? $"{start:hh\\:mm}–{displayEnd:hh\\:mm}"
            : $"{start:hh\\:mm} 起";

        var localDate = DateOnly.FromDateTime(localNow.DateTime);
        string status;
        if (localDate < examDate)
        {
            status = "待开考";
        }
        else if (localDate > examDate)
        {
            status = "考试已结束";
        }
        else if (utcNow < startOffset)
        {
            status = "待开考";
        }
        else if (endOffset is { } finish && utcNow >= finish)
        {
            status = "考试已结束";
        }
        else
        {
            status = "正在考试";
        }

        FullscreenStatusLine = $"{status}  ·  {subject}  {timeRange}";
    }

    private static string FormatDuration(TimeSpan span)
    {
        if (span < TimeSpan.Zero)
        {
            span = TimeSpan.Zero;
        }

        return span.TotalDays >= 1
            ? $"{(int)span.TotalDays} 天 {span.Hours:00}:{span.Minutes:00}:{span.Seconds:00}"
            : $"{(int)span.TotalHours:00}:{span.Minutes:00}:{span.Seconds:00}";
    }
}

public sealed record TodayScheduleChoice(
    string DisplayName,
    string Mode,
    Guid? DayId,
    bool IsClassIslandListening = false);
