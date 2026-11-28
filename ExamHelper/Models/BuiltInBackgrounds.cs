namespace ExamHelper.Models;

public sealed record BuiltInBackground(string Id, string DisplayName, string AssetUri);

public static class BuiltInBackgrounds
{
    public const string DefaultId = "sunset-soldiers";

    public static IReadOnlyList<BuiltInBackground> All { get; } =
    [
        new(DefaultId, "溃军", "avares://ExamHelper/Assets/default-sunset.jpg"),
        new("bombers", "空中堡垒", "avares://ExamHelper/Assets/default-bombers.jpg"),
        new("snow", "白色死神", "avares://ExamHelper/Assets/default-snow.jpg"),
        new("battleship", "俾斯麦号", "avares://ExamHelper/Assets/default-battleship.jpg"),
        new("cyrene", "崩铁·昔涟", "avares://ExamHelper/Assets/default-cyrene.jpg")
    ];

    public static BuiltInBackground Resolve(string? id) =>
        All.FirstOrDefault(item => string.Equals(item.Id, id, StringComparison.OrdinalIgnoreCase)) ?? All[0];
}
