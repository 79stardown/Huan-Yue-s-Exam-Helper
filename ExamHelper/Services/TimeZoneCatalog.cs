namespace ExamHelper.Services;

public sealed class TimeZoneOption
{
    public required string Id { get; init; }
    public required string CityName { get; init; }
    public required string OffsetText { get; init; }

    public string DisplayName => $"{CityName}  ·  {OffsetText}";

    public override string ToString() => DisplayName;
}

public static class TimeZoneCatalog
{
    private static readonly Dictionary<string, string> FriendlyNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["China Standard Time"] = "北京时间",
        ["Asia/Shanghai"] = "北京时间",
        ["Tokyo Standard Time"] = "东京时间",
        ["Asia/Tokyo"] = "东京时间",
        ["Korea Standard Time"] = "首尔时间",
        ["Asia/Seoul"] = "首尔时间",
        ["Singapore Standard Time"] = "新加坡时间",
        ["Asia/Singapore"] = "新加坡时间",
        ["Taipei Standard Time"] = "台北时间",
        ["Asia/Taipei"] = "台北时间",
        ["Hong Kong Standard Time"] = "香港时间",
        ["Asia/Hong_Kong"] = "香港时间",
        ["UTC"] = "协调世界时",
        ["Etc/UTC"] = "协调世界时",
        ["GMT Standard Time"] = "伦敦时间",
        ["Europe/London"] = "伦敦时间",
        ["W. Europe Standard Time"] = "巴黎时间",
        ["Europe/Paris"] = "巴黎时间",
        ["Russian Standard Time"] = "莫斯科时间",
        ["Europe/Moscow"] = "莫斯科时间",
        ["Eastern Standard Time"] = "纽约时间",
        ["America/New_York"] = "纽约时间",
        ["Pacific Standard Time"] = "洛杉矶时间",
        ["America/Los_Angeles"] = "洛杉矶时间",
        ["AUS Eastern Standard Time"] = "悉尼时间",
        ["Australia/Sydney"] = "悉尼时间"
    };

    public static string GetFriendlyName(TimeZoneInfo zone)
    {
        if (FriendlyNames.TryGetValue(zone.Id, out var name))
        {
            return name;
        }

        return zone.StandardName;
    }

    public static string FormatOffset(TimeSpan offset)
    {
        var sign = offset < TimeSpan.Zero ? "-" : "+";
        var absolute = offset.Duration();
        return absolute.Minutes == 0
            ? $"UTC{sign}{absolute.Hours:00}"
            : $"UTC{sign}{absolute.Hours:00}:{absolute.Minutes:00}";
    }

    public static IReadOnlyList<TimeZoneOption> BuildOptions(DateTimeOffset now)
    {
        return TimeZoneInfo.GetSystemTimeZones()
            .OrderBy(zone => zone.BaseUtcOffset)
            .ThenBy(zone => GetFriendlyName(zone), StringComparer.CurrentCulture)
            .Select(zone =>
            {
                var offset = zone.GetUtcOffset(now);
                return new TimeZoneOption
                {
                    Id = zone.Id,
                    CityName = GetFriendlyName(zone),
                    OffsetText = FormatOffset(offset)
                };
            })
            .ToList();
    }

    public static TimeZoneInfo Find(string id)
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(id);
        }
        catch (TimeZoneNotFoundException)
        {
        }
        catch (InvalidTimeZoneException)
        {
        }

        return TimeZoneInfo.FindSystemTimeZoneById(DefaultSettings.Create().TimeZoneId);
    }
}
