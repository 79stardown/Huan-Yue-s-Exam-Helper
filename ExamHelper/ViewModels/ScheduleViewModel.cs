using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ExamHelper.Models;
using ExamHelper.Services;

namespace ExamHelper.ViewModels;

public sealed class ScheduleViewModel : ObservableObject
{
    private static readonly CultureInfo ChineseCulture = CultureInfo.GetCultureInfo("zh-CN");

    private readonly AppSettings _settings;
    private readonly SettingsStore _store;
    private readonly Action _requestTomorrowPrompt;

    private ScheduleDayViewModel? _selectedDay;
    private ScheduleSegmentViewModel? _selectedSegment;
    private DateOnly _today;
    private int _todayIndex;
    private string _tomorrowPreviewText = string.Empty;

    public ScheduleViewModel(
        AppSettings settings,
        SettingsStore store,
        Action requestTomorrowPrompt)
    {
        _settings = settings;
        _store = store;
        _requestTomorrowPrompt = requestTomorrowPrompt;

        AddExamCommand = new RelayCommand(() => AddSegment(SegmentKind.Exam));
        AddBreakCommand = new RelayCommand(() => AddSegment(SegmentKind.Break));
        AddStudyCommand = new RelayCommand(() => AddSegment(SegmentKind.SelfStudy));
        AddDayCommand = new RelayCommand(AddDay);
        DeleteDayCommand = new RelayCommand(DeleteSelectedDay);
        MoveDayUpCommand = new RelayCommand(() => MoveSelectedDay(-1));
        MoveDayDownCommand = new RelayCommand(() => MoveSelectedDay(1));
        SortSegmentsCommand = new RelayCommand(SortSegments);
        PromptTomorrowCommand = new RelayCommand(() => _requestTomorrowPrompt());

        foreach (var day in _settings.ScheduleDays)
        {
            Days.Add(new ScheduleDayViewModel(this, day));
        }

        var timeZone = TimeZoneCatalog.Find(_settings.TimeZoneId);
        _today = ScheduleCycle.GetToday(timeZone);
        _todayIndex = ScheduleCycle.ResolveDayIndex(_settings, _today);
        RefreshTodayContext(_today, _todayIndex, force: true);

        if (Days.Count > 0)
        {
            SelectDay(Days[_todayIndex >= 0 && _todayIndex < Days.Count ? _todayIndex : 0]);
        }
    }

    public event Action? ScheduleChanged;

    public ObservableCollection<ScheduleDayViewModel> Days { get; } = [];

    public IRelayCommand AddExamCommand { get; }
    public IRelayCommand AddBreakCommand { get; }
    public IRelayCommand AddStudyCommand { get; }
    public IRelayCommand AddDayCommand { get; }
    public IRelayCommand DeleteDayCommand { get; }
    public IRelayCommand MoveDayUpCommand { get; }
    public IRelayCommand MoveDayDownCommand { get; }
    public IRelayCommand SortSegmentsCommand { get; }
    public IRelayCommand PromptTomorrowCommand { get; }

    public ScheduleDayViewModel? SelectedDay
    {
        get => _selectedDay;
        private set
        {
            if (SetProperty(ref _selectedDay, value))
            {
                NotifySelectedDayChanged();
            }
        }
    }

    public ScheduleSegmentViewModel? SelectedSegment
    {
        get => _selectedSegment;
        private set
        {
            if (SetProperty(ref _selectedSegment, value))
            {
                OnPropertyChanged(nameof(HasSelectedSegment));
                OnPropertyChanged(nameof(HasNoSelectedSegment));
            }
        }
    }

    public bool HasSelectedSegment => _selectedSegment is not null;
    public bool HasNoSelectedSegment => _selectedSegment is null;

    public string SelectedDayName
    {
        get => _selectedDay?.Name ?? string.Empty;
        set
        {
            if (_selectedDay is null)
            {
                return;
            }

            _selectedDay.Name = value;
            OnPropertyChanged();
        }
    }

    public string SelectedDaySummary => _selectedDay?.SummaryText ?? string.Empty;
    public string SelectedDayExamSummary => _selectedDay?.ExamSummary ?? string.Empty;
    public bool IsSelectedDayToday => _selectedDay?.IsToday == true;
    public int DayCount => Days.Count;
    public string DayCountText => $"{Days.Count} 个考程日";
    public bool CanDeleteDay => Days.Count > 1;

    public bool CanMoveDayUp => _selectedDay is not null && Days.IndexOf(_selectedDay) > 0;

    public bool CanMoveDayDown =>
        _selectedDay is not null && Days.IndexOf(_selectedDay) < Days.Count - 1;

    public bool HasNoSegmentsInSelectedDay => _selectedDay?.Segments.Count == 0;
    public bool HasSegmentsInSelectedDay => _selectedDay?.Segments.Count > 0;

    public string TodayHint => !_settings.AutoScheduleEnabled
        ? "自动安排已关闭"
        : Days.Count == 0
            ? "暂无考程"
            : _todayIndex < 0
                ? "今日：非考试日"
                : $"今日：{Days[Math.Clamp(_todayIndex, 0, Days.Count - 1)].Name}";

    public bool AutoScheduleEnabled
    {
        get => _settings.AutoScheduleEnabled;
        set
        {
            if (_settings.AutoScheduleEnabled == value)
            {
                return;
            }

            _settings.AutoScheduleEnabled = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(AutoScheduleDescription));
            OnPropertyChanged(nameof(TodayHint));
            OnPropertyChanged(nameof(ShowTomorrowControls));
            RefreshTodayContext(_today, _todayIndex, force: true);
            SaveAndNotify();
        }
    }

    public bool ScheduleCycleEnabled => _settings.ScheduleCycleEnabled;

    public bool ShowTomorrowControls => AutoScheduleEnabled;

    public string AutoScheduleDescription
    {
        get
        {
            if (!_settings.ScheduleCycleEnabled)
            {
                return "考程组按天依次执行，结束后进入非考试日；可在设置中开启结束后循环。";
            }

            return AutoScheduleEnabled
                ? "自动轮换考程日、显示今日环节，并在晚间询问明日考程。"
                : "已暂停自动轮换、今日环节提示与晚间询问，考程仍可正常编辑。";
        }
    }

    public void RefreshCycleState()
    {
        OnPropertyChanged(nameof(ScheduleCycleEnabled));
        OnPropertyChanged(nameof(ShowTomorrowControls));
        OnPropertyChanged(nameof(AutoScheduleDescription));
        OnPropertyChanged(nameof(TodayHint));
        RefreshTomorrowPreview();
    }

    public string TomorrowPreviewText
    {
        get => _tomorrowPreviewText;
        private set => SetProperty(ref _tomorrowPreviewText, value);
    }

    public void SelectDay(ScheduleDayViewModel day)
    {
        foreach (var item in Days)
        {
            item.IsSelected = ReferenceEquals(item, day);
        }

        SelectedDay = day;
        SelectedSegment = day.Segments.FirstOrDefault();
        foreach (var segment in day.Segments)
        {
            segment.IsSelected = ReferenceEquals(segment, SelectedSegment);
        }

        NotifySelectedDayChanged();
    }

    public void SelectSegment(ScheduleSegmentViewModel segment)
    {
        if (_selectedDay is null)
        {
            return;
        }

        foreach (var item in _selectedDay.Segments)
        {
            item.IsSelected = ReferenceEquals(item, segment);
        }

        SelectedSegment = segment;
    }

    public void SegmentChanged()
    {
        _selectedDay?.NotifySummary();
        OnPropertyChanged(nameof(SelectedDaySummary));
        OnPropertyChanged(nameof(SelectedDayExamSummary));
        SaveAndNotify();
    }

    public void ScheduleStructureChanged()
    {
        OnPropertyChanged(nameof(SelectedDayName));
        SaveAndNotify();
    }

    public void RefreshTodayContext(DateOnly today, int todayIndex, bool force = false)
    {
        if (!force && _today == today && _todayIndex == todayIndex)
        {
            return;
        }

        _today = today;
        _todayIndex = todayIndex;
        foreach (var day in Days)
        {
            day.IsToday = _settings.AutoScheduleEnabled && Days.IndexOf(day) == todayIndex;
        }

        OnPropertyChanged(nameof(IsSelectedDayToday));
        OnPropertyChanged(nameof(TodayHint));
        RefreshTomorrowPreview();
    }

    public void RefreshTomorrowPreview()
    {
        if (Days.Count == 0)
        {
            TomorrowPreviewText = "暂无考程";
            return;
        }

        var tomorrow = _today.AddDays(1);
        var index = ScheduleCycle.ResolveDayIndex(_settings, tomorrow);
        TomorrowPreviewText = index >= 0 && index < Days.Count
            ? $"明天（{tomorrow.ToString("M月d日", ChineseCulture)}）· {Days[index].Name}"
            : $"明天（{tomorrow.ToString("M月d日", ChineseCulture)}）· 非考试日";
    }

    public void AddSegment(SegmentKind kind)
    {
        if (_selectedDay is null)
        {
            return;
        }

        var day = _selectedDay;
        var latestEnd = day.Segments
            .Select(segment => segment.EndTime ?? TimeSpan.Zero)
            .DefaultIfEmpty(new TimeSpan(8, 0, 0))
            .Max();
        if (latestEnd >= new TimeSpan(23, 30, 0))
        {
            latestEnd = new TimeSpan(23, 0, 0);
        }

        var duration = kind switch
        {
            SegmentKind.Break => TimeSpan.FromMinutes(10),
            SegmentKind.SelfStudy => TimeSpan.FromMinutes(40),
            _ => TimeSpan.FromMinutes(90)
        };

        var end = latestEnd + duration;
        var endOfDay = new TimeSpan(23, 59, 0);
        if (end > endOfDay)
        {
            end = endOfDay;
        }

        if (end <= latestEnd)
        {
            latestEnd = new TimeSpan(22, 0, 0);
            end = latestEnd + TimeSpan.FromMinutes(30);
        }

        var model = new ScheduleSegment
        {
            Kind = kind,
            Name = kind switch
            {
                SegmentKind.Break => "考间休息",
                SegmentKind.SelfStudy => "自习复习",
                _ => "新考试"
            },
            StartTime = latestEnd,
            EndTime = end
        };

        day.Model.Segments.Add(model);
        var vm = new ScheduleSegmentViewModel(this, day, model);
        day.Segments.Add(vm);
        SelectSegment(vm);
        day.NotifySummary();
        NotifySelectedDayChanged();
        SaveAndNotify();
    }

    public void DeleteSegment(ScheduleSegmentViewModel segment)
    {
        if (_selectedDay is null || !_selectedDay.Segments.Contains(segment))
        {
            return;
        }

        var index = _selectedDay.Segments.IndexOf(segment);
        _selectedDay.Model.Segments.RemoveAll(model => model.Id == segment.Id);
        _selectedDay.Segments.Remove(segment);

        var next = _selectedDay.Segments.Count == 0
            ? null
            : _selectedDay.Segments[Math.Clamp(index, 0, _selectedDay.Segments.Count - 1)];
        SelectSegment(next!);
        _selectedDay.NotifySummary();
        NotifySelectedDayChanged();
        SaveAndNotify();
    }

    public void MoveSegment(ScheduleSegmentViewModel segment, int delta)
    {
        if (_selectedDay is null)
        {
            return;
        }

        var oldIndex = _selectedDay.Segments.IndexOf(segment);
        var newIndex = oldIndex + delta;
        if (oldIndex < 0 || newIndex < 0 || newIndex >= _selectedDay.Segments.Count)
        {
            return;
        }

        _selectedDay.Segments.Move(oldIndex, newIndex);
        var models = _selectedDay.Model.Segments;
        var model = models[oldIndex];
        models.RemoveAt(oldIndex);
        models.Insert(newIndex, model);
        SaveAndNotify();
    }

    public void SortSegments()
    {
        if (_selectedDay is null)
        {
            return;
        }

        var sorted = _selectedDay.Segments
            .OrderBy(segment => segment.StartTime)
            .ThenBy(segment => segment.EndTime)
            .ToList();
        var sortedModels = _selectedDay.Model.Segments
            .OrderBy(segment => segment.StartTime)
            .ThenBy(segment => segment.EndTime)
            .ToList();

        _selectedDay.Segments.Clear();
        foreach (var segment in sorted)
        {
            _selectedDay.Segments.Add(segment);
        }

        _selectedDay.Model.Segments.Clear();
        _selectedDay.Model.Segments.AddRange(sortedModels);
        SaveAndNotify();
    }

    private void AddDay()
    {
        var model = new ScheduleDay
        {
            Name = $"第 {Days.Count + 1} 考程"
        };
        _settings.ScheduleDays.Add(model);
        var day = new ScheduleDayViewModel(this, model);
        Days.Add(day);
        day.IsToday = _todayIndex >= 0 && Days.IndexOf(day) == _todayIndex;
        SelectDay(day);
        NotifyStructureChanged();
        RefreshTomorrowPreview();
        SaveAndNotify();
    }

    private void DeleteSelectedDay()
    {
        if (_selectedDay is null || Days.Count <= 1)
        {
            return;
        }

        var activeDay = _todayIndex >= 0 && _todayIndex < _settings.ScheduleDays.Count
            ? _settings.ScheduleDays[_todayIndex]
            : null;
        var index = Days.IndexOf(_selectedDay);
        var model = _selectedDay.Model;
        Days.Remove(_selectedDay);
        _settings.ScheduleDays.Remove(model);
        foreach (var day in Days)
        {
            day.NotifyOrdinal();
        }

        var nextIndex = Math.Clamp(index, 0, Days.Count - 1);
        if (activeDay is not null && !ReferenceEquals(activeDay, model))
        {
            PreserveActiveDay(activeDay);
        }
        else if (_todayIndex >= 0)
        {
            ScheduleCycle.SetAnchor(_settings, _today, nextIndex);
        }

        SelectDay(Days[nextIndex]);
        _todayIndex = ScheduleCycle.ResolveDayIndex(_settings, _today);
        RefreshTodayContext(_today, _todayIndex, force: true);
        NotifyStructureChanged();
        SaveAndNotify();
    }

    private void MoveSelectedDay(int delta)
    {
        if (_selectedDay is null)
        {
            return;
        }

        var oldIndex = Days.IndexOf(_selectedDay);
        var newIndex = oldIndex + delta;
        if (oldIndex < 0 || newIndex < 0 || newIndex >= Days.Count)
        {
            return;
        }

        var activeDay = _todayIndex >= 0 && _todayIndex < _settings.ScheduleDays.Count
            ? _settings.ScheduleDays[_todayIndex]
            : null;
        Days.Move(oldIndex, newIndex);
        var model = _settings.ScheduleDays[oldIndex];
        _settings.ScheduleDays.RemoveAt(oldIndex);
        _settings.ScheduleDays.Insert(newIndex, model);
        foreach (var day in Days)
        {
            day.NotifyOrdinal();
        }

        if (activeDay is not null)
        {
            PreserveActiveDay(activeDay);
        }
        else
        {
            _todayIndex = ScheduleCycle.ResolveDayIndex(_settings, _today);
        }

        RefreshTodayContext(_today, _todayIndex, force: true);
        NotifyStructureChanged();
        SaveAndNotify();
    }

    private void PreserveActiveDay(ScheduleDay activeDay)
    {
        var index = _settings.ScheduleDays.IndexOf(activeDay);
        if (index >= 0)
        {
            ScheduleCycle.SetAnchor(_settings, _today, index);
            _todayIndex = index;
        }
    }

    private void NotifySelectedDayChanged()
    {
        OnPropertyChanged(nameof(SelectedDayName));
        OnPropertyChanged(nameof(SelectedDaySummary));
        OnPropertyChanged(nameof(SelectedDayExamSummary));
        OnPropertyChanged(nameof(IsSelectedDayToday));
        OnPropertyChanged(nameof(HasNoSegmentsInSelectedDay));
        OnPropertyChanged(nameof(HasSegmentsInSelectedDay));
        OnPropertyChanged(nameof(CanDeleteDay));
        OnPropertyChanged(nameof(CanMoveDayUp));
        OnPropertyChanged(nameof(CanMoveDayDown));
    }

    private void NotifyStructureChanged()
    {
        OnPropertyChanged(nameof(DayCount));
        OnPropertyChanged(nameof(DayCountText));
        OnPropertyChanged(nameof(CanDeleteDay));
        OnPropertyChanged(nameof(CanMoveDayUp));
        OnPropertyChanged(nameof(CanMoveDayDown));
        OnPropertyChanged(nameof(TodayHint));
        NotifySelectedDayChanged();
    }

    private void SaveAndNotify()
    {
        _store.Save(_settings);
        ScheduleChanged?.Invoke();
    }
}
