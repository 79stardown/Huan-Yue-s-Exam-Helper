namespace ExamHelper.Models;

public sealed class ScheduleSegment
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public SegmentKind Kind { get; set; } = SegmentKind.Exam;

    /// <summary>考试科目；考间/自习环节则是环节名称。</summary>
    public string Name { get; set; } = string.Empty;

    public TimeSpan StartTime { get; set; } = new(8, 0, 0);

    public TimeSpan EndTime { get; set; } = new(9, 30, 0);

    public string Note { get; set; } = string.Empty;

    public TimeSpan Duration => EndTime > StartTime ? EndTime - StartTime : TimeSpan.Zero;
}
