namespace ExamHelper.Models;

public sealed class AppSettings
{
    // 时钟
    public string TimeZoneId { get; set; } = "China Standard Time";
    public bool ShowSeconds { get; set; } = true;

    // 外观
    public string Theme { get; set; } = "Default";
    public string AccentColorHex { get; set; } = "#0067C0";
    public string BackgroundMode { get; set; } = "Solid";
    public string DefaultBackgroundId { get; set; } = BuiltInBackgrounds.DefaultId;
    public string BackgroundColorHex { get; set; } = "#0B1730";
    public string BackgroundImagePath { get; set; } = string.Empty;
    public double BackgroundDim { get; set; } = 0.42;
    public bool CompactFullscreen { get; set; }
    public string FullscreenControlsPosition { get; set; } = "TopRight";

    // 首页考试信息
    public string ExamSubject { get; set; } = string.Empty;
    public DateOnly? ExamDate { get; set; }
    public TimeSpan? ExamStartTime { get; set; }
    public TimeSpan? ExamEndTime { get; set; }
    public int PaperPages { get; set; } = 8;
    public int AnswerSheetPages { get; set; } = 4;

    // 考程
    public bool AutoScheduleEnabled { get; set; } = true;
    public bool ScheduleCycleEnabled { get; set; }
    public bool ClassIslandIntegrationEnabled { get; set; }
    public List<ScheduleDay> ScheduleDays { get; set; } = [];
    public DateOnly? CycleAnchorDate { get; set; }
    public int CycleAnchorDayIndex { get; set; }

    // 今日考程的手动调整（仅对指定日期生效）
    public DateOnly? TodayScheduleOverrideDate { get; set; }
    public string TodayScheduleOverrideMode { get; set; } = "Auto";
    public Guid? TodayScheduleOverrideDayId { get; set; }

    public int SettingsRevision { get; set; }

    // 晚间询问
    public bool AskTomorrowEnabled { get; set; } = true;
    public string AskTomorrowTime { get; set; } = "19:00";
    public DateOnly? LastTomorrowPromptDate { get; set; }

    // 全屏考试播报
    public bool BroadcastAnswerSheetEnabled { get; set; } = true;
    public int BroadcastAnswerSheetMinutes { get; set; } = 20;
    public string BroadcastAnswerSheetText { get; set; } = BroadcastDefaults.AnswerSheetText;
    public bool BroadcastPaperEnabled { get; set; } = true;
    public int BroadcastPaperMinutes { get; set; } = 10;
    public string BroadcastPaperText { get; set; } = BroadcastDefaults.PaperText;
    public bool BroadcastEndWarningEnabled { get; set; } = true;
    public bool BroadcastEndCountdownEnabled { get; set; } = true;

    // 调试
    public bool DebugModeEnabled { get; set; }
}
