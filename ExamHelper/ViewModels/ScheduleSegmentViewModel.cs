using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ExamHelper.Models;

namespace ExamHelper.ViewModels;

public sealed class ScheduleSegmentViewModel : ObservableObject
{
    private static readonly IBrush ExamBrush = new SolidColorBrush(Color.Parse("#3B82F6"));
    private static readonly IBrush BreakBrush = new SolidColorBrush(Color.Parse("#F59E0B"));
    private static readonly IBrush StudyBrush = new SolidColorBrush(Color.Parse("#10B981"));
    private static readonly IBrush ExamSoftBrush = new SolidColorBrush(Color.Parse("#243B82F6"));
    private static readonly IBrush BreakSoftBrush = new SolidColorBrush(Color.Parse("#26F59E0B"));
    private static readonly IBrush StudySoftBrush = new SolidColorBrush(Color.Parse("#2610B981"));

    private readonly ScheduleViewModel _owner;
    private readonly ScheduleDayViewModel _day;
    private readonly ScheduleSegment _model;
    private bool _isSelected;

    public ScheduleSegmentViewModel(
        ScheduleViewModel owner,
        ScheduleDayViewModel day,
        ScheduleSegment model)
    {
        _owner = owner;
        _day = day;
        _model = model;

        SelectCommand = new RelayCommand(() => _owner.SelectSegment(this));
        MoveUpCommand = new RelayCommand(() => _owner.MoveSegment(this, -1));
        MoveDownCommand = new RelayCommand(() => _owner.MoveSegment(this, 1));
        DeleteCommand = new RelayCommand(() => _owner.DeleteSegment(this));
    }

    public IRelayCommand SelectCommand { get; }
    public IRelayCommand MoveUpCommand { get; }
    public IRelayCommand MoveDownCommand { get; }
    public IRelayCommand DeleteCommand { get; }

    public Guid Id => _model.Id;
    public ScheduleDayViewModel Day => _day;

    public SegmentKind Kind
    {
        get => _model.Kind;
        set
        {
            if (_model.Kind == value)
            {
                return;
            }

            var shouldRename = _model.Name is "未命名考试" or "新考试" or "考间休息" or "自习复习" or "考前复习";
            _model.Kind = value;
            if (shouldRename)
            {
                _model.Name = DefaultName(value);
            }

            OnPropertyChanged();
            OnPropertyChanged(nameof(TypeIndex));
            NotifyAppearance();
            NotifyContent();
            _owner.SegmentChanged();
        }
    }

    public int TypeIndex
    {
        get => _model.Kind switch
        {
            SegmentKind.Break => 1,
            SegmentKind.SelfStudy => 2,
            _ => 0
        };
        set => Kind = value switch
        {
            1 => SegmentKind.Break,
            2 => SegmentKind.SelfStudy,
            _ => SegmentKind.Exam
        };
    }

    public string KindLabel => _model.Kind switch
    {
        SegmentKind.Break => "考间",
        SegmentKind.SelfStudy => "自习复习",
        _ => "考试"
    };

    public IBrush KindBrush => _model.Kind switch
    {
        SegmentKind.Break => BreakBrush,
        SegmentKind.SelfStudy => StudyBrush,
        _ => ExamBrush
    };

    public IBrush KindSoftBrush => _model.Kind switch
    {
        SegmentKind.Break => BreakSoftBrush,
        SegmentKind.SelfStudy => StudySoftBrush,
        _ => ExamSoftBrush
    };

    public bool IsExam => _model.Kind == SegmentKind.Exam;
    public bool IsBreak => _model.Kind == SegmentKind.Break;
    public bool IsSelfStudy => _model.Kind == SegmentKind.SelfStudy;

    public string Name
    {
        get => _model.Name;
        set
        {
            var trimmed = (value ?? string.Empty).Trim();
            if (_model.Name == value)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(trimmed))
            {
                OnPropertyChanged();
                return;
            }

            _model.Name = trimmed;
            OnPropertyChanged();
            OnPropertyChanged(nameof(DisplayName));
            OnPropertyChanged(nameof(NameLabel));
            _owner.SegmentChanged();
        }
    }

    public string DisplayName => string.IsNullOrWhiteSpace(_model.Name)
        ? _model.Kind switch
        {
            SegmentKind.Break => "考间休息",
            SegmentKind.SelfStudy => "自习复习",
            _ => "未命名考试"
        }
        : _model.Name;

    public string NameLabel => _model.Kind == SegmentKind.Exam ? "考试科目" : "环节名称";

    public string Note
    {
        get => _model.Note;
        set
        {
            var normalized = value ?? string.Empty;
            if (_model.Note == normalized)
            {
                return;
            }

            _model.Note = normalized;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasNote));
            _owner.SegmentChanged();
        }
    }

    public bool HasNote => !string.IsNullOrWhiteSpace(_model.Note);

    public TimeSpan? StartTime
    {
        get => _model.StartTime;
        set
        {
            if (value is not { } start || _model.StartTime == start)
            {
                return;
            }

            _model.StartTime = new TimeSpan(start.Hours, start.Minutes, 0);
            NotifyTime();
            _owner.SegmentChanged();
        }
    }

    public TimeSpan? EndTime
    {
        get => _model.EndTime;
        set
        {
            if (value is not { } end || _model.EndTime == end)
            {
                return;
            }

            _model.EndTime = new TimeSpan(end.Hours, end.Minutes, 0);
            NotifyTime();
            _owner.SegmentChanged();
        }
    }

    public string TimeRangeText => $"{_model.StartTime:hh\\:mm} – {_model.EndTime:hh\\:mm}";

    public string DurationText
    {
        get
        {
            if (_model.EndTime <= _model.StartTime)
            {
                return "时间设置有误";
            }

            var duration = _model.EndTime - _model.StartTime;
            return duration.TotalHours >= 1
                ? $"{(int)duration.TotalHours} 小时 {duration.Minutes} 分钟"
                : $"{duration.Minutes} 分钟";
        }
    }

    public bool HasTimeError => _model.EndTime <= _model.StartTime;

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public void RefreshIndexDependentState()
    {
        OnPropertyChanged(nameof(TimeRangeText));
    }

    private static string DefaultName(SegmentKind kind) => kind switch
    {
        SegmentKind.Break => "考间休息",
        SegmentKind.SelfStudy => "自习复习",
        _ => "新考试"
    };

    private void NotifyTime()
    {
        OnPropertyChanged(nameof(StartTime));
        OnPropertyChanged(nameof(EndTime));
        OnPropertyChanged(nameof(TimeRangeText));
        OnPropertyChanged(nameof(DurationText));
        OnPropertyChanged(nameof(HasTimeError));
    }

    private void NotifyAppearance()
    {
        OnPropertyChanged(nameof(KindLabel));
        OnPropertyChanged(nameof(KindBrush));
        OnPropertyChanged(nameof(KindSoftBrush));
        OnPropertyChanged(nameof(IsExam));
        OnPropertyChanged(nameof(IsBreak));
        OnPropertyChanged(nameof(IsSelfStudy));
    }

    private void NotifyContent()
    {
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(DisplayName));
        OnPropertyChanged(nameof(NameLabel));
    }
}
