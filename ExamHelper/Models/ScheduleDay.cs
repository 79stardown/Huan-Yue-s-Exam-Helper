namespace ExamHelper.Models;

public sealed class ScheduleDay
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = "第 1 考程";

    public List<ScheduleSegment> Segments { get; set; } = [];
}
