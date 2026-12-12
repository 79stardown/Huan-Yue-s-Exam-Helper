using System.Text.Json;

namespace ExamHelper.Services;

public sealed class ClassIslandExamState
{
    public string State { get; set; } = "None";
    public string Subject { get; set; } = string.Empty;
    public string Start { get; set; } = string.Empty;
    public string End { get; set; } = string.Empty;
    public string NextSubject { get; set; } = string.Empty;
    public string NextStart { get; set; } = string.Empty;
    public string NextEnd { get; set; } = string.Empty;
    public string Date { get; set; } = string.Empty;
    public string DayName { get; set; } = string.Empty;
    public string UpdatedAt { get; set; } = string.Empty;
}

public static class ClassIslandExamStateStore
{
    public static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "HuanYueExamHelper",
        "classisland-exam-state.json");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public static void Write(ClassIslandExamState state)
    {
        try
        {
            var directory = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var tempPath = FilePath + ".tmp";
            File.WriteAllText(tempPath, JsonSerializer.Serialize(state, JsonOptions));
            File.Move(tempPath, FilePath, overwrite: true);
        }
        catch
        {
            // 联动状态写入失败不应影响考试助手本身。
        }
    }
}
