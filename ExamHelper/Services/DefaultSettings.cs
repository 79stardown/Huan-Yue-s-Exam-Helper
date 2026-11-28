using ExamHelper.Models;

namespace ExamHelper.Services;

public static class DefaultSettings
{
    public static AppSettings Create()
    {
        var settings = new AppSettings
        {
            TimeZoneId = ResolveDefaultTimeZoneId(),
            ScheduleDays = CreateSampleSchedule()
        };

        return settings;
    }

    private static string ResolveDefaultTimeZoneId()
    {
        foreach (var id in new[] { "China Standard Time", "Asia/Shanghai" })
        {
            try
            {
                _ = TimeZoneInfo.FindSystemTimeZoneById(id);
                return id;
            }
            catch (TimeZoneNotFoundException)
            {
            }
            catch (InvalidTimeZoneException)
            {
            }
        }

        return TimeZoneInfo.Local.Id;
    }

    public static List<ScheduleDay> CreateSampleSchedule() =>
    [
        new ScheduleDay
        {
            Name = "第 1 考程",
            Segments =
            [
                SelfStudy("考前复习", new TimeSpan(7, 40, 0), new TimeSpan(8, 0, 0)),
                Exam("语文", new TimeSpan(8, 0, 0), new TimeSpan(9, 30, 0)),
                Break("考间休息", new TimeSpan(9, 30, 0), new TimeSpan(9, 50, 0)),
                Exam("数学", new TimeSpan(9, 50, 0), new TimeSpan(11, 20, 0)),
                SelfStudy("午间自习", new TimeSpan(11, 20, 0), new TimeSpan(13, 30, 0)),
                Exam("英语", new TimeSpan(13, 30, 0), new TimeSpan(15, 0, 0))
            ]
        },
        new ScheduleDay
        {
            Name = "第 2 考程",
            Segments =
            [
                SelfStudy("考前复习", new TimeSpan(7, 40, 0), new TimeSpan(8, 0, 0)),
                Exam("物理", new TimeSpan(8, 0, 0), new TimeSpan(9, 15, 0)),
                Break("考间休息", new TimeSpan(9, 15, 0), new TimeSpan(9, 35, 0)),
                Exam("化学", new TimeSpan(9, 35, 0), new TimeSpan(10, 50, 0)),
                SelfStudy("午间自习", new TimeSpan(10, 50, 0), new TimeSpan(14, 0, 0)),
                Exam("生物", new TimeSpan(14, 0, 0), new TimeSpan(15, 30, 0))
            ]
        }
    ];

    private static ScheduleSegment Exam(string name, TimeSpan start, TimeSpan end) => new()
    {
        Kind = SegmentKind.Exam,
        Name = name,
        StartTime = start,
        EndTime = end
    };

    private static ScheduleSegment Break(string name, TimeSpan start, TimeSpan end) => new()
    {
        Kind = SegmentKind.Break,
        Name = name,
        StartTime = start,
        EndTime = end
    };

    private static ScheduleSegment SelfStudy(string name, TimeSpan start, TimeSpan end) => new()
    {
        Kind = SegmentKind.SelfStudy,
        Name = name,
        StartTime = start,
        EndTime = end
    };
}
