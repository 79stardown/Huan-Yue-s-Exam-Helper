using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ExamHelper.Models;

namespace ExamHelper.ViewModels;

public sealed class ScheduleDayViewModel : ObservableObject
{
    private readonly ScheduleViewModel _owner;
    private readonly ScheduleDay _model;
    private bool _isSelected;
    private bool _isToday;

    public ScheduleDayViewModel(ScheduleViewModel owner, ScheduleDay model)
    {
        _owner = owner;
        _model = model;
        Segments = new ObservableCollection<ScheduleSegmentViewModel>(
            model.Segments.Select(segment => new ScheduleSegmentViewModel(owner, this, segment)));

        SelectCommand = new RelayCommand(() => _owner.SelectDay(this));
    }

    public IRelayCommand SelectCommand { get; }
    public ObservableCollection<ScheduleSegmentViewModel> Segments { get; }
    public ScheduleDay Model => _model;

    public string Name
    {
        get => _model.Name;
        set
        {
            var trimmed = (value ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(trimmed))
            {
                OnPropertyChanged();
                return;
            }

            if (_model.Name == trimmed)
            {
                return;
            }

            _model.Name = trimmed;
            OnPropertyChanged();
            _owner.ScheduleStructureChanged();
        }
    }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public bool IsToday
    {
        get => _isToday;
        set => SetProperty(ref _isToday, value);
    }

    public string OrdinalText => $"考程日 {(_owner.Days.IndexOf(this) + 1):00}";

    public string CountText => Segments.Count == 0 ? "暂无环节" : $"{Segments.Count} 个环节";

    public string SummaryText
    {
        get
        {
            if (Segments.Count == 0)
            {
                return "尚未安排考试与自习";
            }

            var start = Segments.Min(segment => segment.StartTime) ?? TimeSpan.Zero;
            var end = Segments.Max(segment => segment.EndTime) ?? TimeSpan.Zero;
            var examCount = Segments.Count(segment => segment.IsExam);
            return $"{start:hh\\:mm} – {end:hh\\:mm}  ·  {examCount} 场考试";
        }
    }

    public string ExamSummary
    {
        get
        {
            var exams = Segments.Where(segment => segment.IsExam).Select(segment => segment.DisplayName).ToList();
            return exams.Count == 0 ? "还没有考试科目" : string.Join("、", exams);
        }
    }

    public void NotifySummary()
    {
        OnPropertyChanged(nameof(CountText));
        OnPropertyChanged(nameof(SummaryText));
        OnPropertyChanged(nameof(ExamSummary));
    }

    public void NotifyOrdinal()
    {
        OnPropertyChanged(nameof(OrdinalText));
    }
}
