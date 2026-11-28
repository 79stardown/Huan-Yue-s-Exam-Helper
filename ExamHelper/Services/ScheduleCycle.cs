using ExamHelper.Models;

namespace ExamHelper.Services;

public static class ScheduleCycle
{
    public const string OverrideAuto = "Auto";
    public const string OverrideNone = "None";
    public const string OverrideDay = "Day";

    public static DateOnly GetToday(TimeZoneInfo timeZone) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, timeZone).DateTime);

    public static DateOnly GetDate(DateTimeOffset instant, TimeZoneInfo timeZone) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, timeZone).DateTime);

    /// <summary>
    /// 返回当天使用的考程日索引；-1 表示今天没有考程（非考试日）。
    /// 考程组按锚点逐日执行；未开启循环时，最后一个考程日之后返回 -1。
    /// </summary>
    public static int ResolveDayIndex(AppSettings settings, DateOnly date)
    {
        var count = settings.ScheduleDays.Count;
        if (count == 0)
        {
            return -1;
        }

        if (settings.TodayScheduleOverrideDate == date)
        {
            var mode = settings.TodayScheduleOverrideMode;
            if (string.Equals(mode, OverrideNone, StringComparison.OrdinalIgnoreCase))
            {
                return -1;
            }

            if (string.Equals(mode, OverrideDay, StringComparison.OrdinalIgnoreCase) &&
                settings.TodayScheduleOverrideDayId is { } overrideId)
            {
                var overrideIndex = settings.ScheduleDays.FindIndex(day => day.Id == overrideId);
                if (overrideIndex >= 0)
                {
                    return overrideIndex;
                }
            }
        }

        if (settings.CycleAnchorDate is not { } anchor)
        {
            return -1;
        }

        var daysSinceAnchor = date.DayNumber - anchor.DayNumber;
        if (daysSinceAnchor < 0)
        {
            return -1;
        }

        var index = settings.CycleAnchorDayIndex + daysSinceAnchor;
        if (index < count)
        {
            return index;
        }

        return settings.ScheduleCycleEnabled ? Mod(index, count) : -1;
    }

    public static int NextDayIndex(AppSettings settings, int currentIndex, bool tomorrowIsFirst)
    {
        var count = settings.ScheduleDays.Count;
        if (count == 0)
        {
            return 0;
        }

        return tomorrowIsFirst ? 0 : Mod(Math.Max(0, currentIndex) + 1, count);
    }

    public static void SetAnchor(AppSettings settings, DateOnly date, int dayIndex)
    {
        settings.CycleAnchorDate = date;
        settings.CycleAnchorDayIndex = Mod(dayIndex, Math.Max(1, settings.ScheduleDays.Count));
    }

    public static void ClearOverride(AppSettings settings, DateOnly date)
    {
        if (settings.TodayScheduleOverrideDate == date)
        {
            settings.TodayScheduleOverrideDate = null;
            settings.TodayScheduleOverrideMode = OverrideAuto;
            settings.TodayScheduleOverrideDayId = null;
        }
    }

    public static void SetManualOverride(AppSettings settings, DateOnly date, string mode, Guid? dayId)
    {
        settings.TodayScheduleOverrideDate = date;
        settings.TodayScheduleOverrideMode = mode;
        settings.TodayScheduleOverrideDayId = string.Equals(mode, OverrideDay, StringComparison.OrdinalIgnoreCase)
            ? dayId
            : null;
    }

    public static bool IsManualNonExamDay(AppSettings settings, DateOnly date) =>
        settings.TodayScheduleOverrideDate == date &&
        string.Equals(settings.TodayScheduleOverrideMode, OverrideNone, StringComparison.OrdinalIgnoreCase);

    private static int Mod(int value, int modulus)
    {
        if (modulus <= 0)
        {
            return 0;
        }

        var result = value % modulus;
        return result < 0 ? result + modulus : result;
    }
}
