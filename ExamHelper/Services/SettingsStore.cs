using System.Text.Json;
using System.Text.Json.Serialization;
using Avalonia.Media;
using ExamHelper.Models;

namespace ExamHelper.Services;

public sealed class SettingsStore
{
    private static readonly string[] AllowedImageExtensions = [".png", ".jpg", ".jpeg", ".bmp", ".webp", ".gif"];
    private static readonly string[] ValidThemes = ["Default", "Light", "Dark"];

    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public SettingsStore(string? dataDirectory = null)
    {
        DataDirectory = string.IsNullOrWhiteSpace(dataDirectory)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "HuanYueExamHelper")
            : dataDirectory;
        SettingsPath = Path.Combine(DataDirectory, "settings.json");
        BackgroundDirectory = Path.Combine(DataDirectory, "backgrounds");
    }

    public string DataDirectory { get; }
    public string SettingsPath { get; }
    public string BackgroundDirectory { get; }
    public string? LastError { get; private set; }
    public string? LoadWarning { get; private set; }

    public AppSettings Load()
    {
        Directory.CreateDirectory(DataDirectory);
        LastError = null;
        LoadWarning = null;

        if (!File.Exists(SettingsPath))
        {
            var fresh = DefaultSettings.Create();
            Normalize(fresh);
            Save(fresh);
            return fresh;
        }

        try
        {
            var json = File.ReadAllText(SettingsPath);
            var loaded = JsonSerializer.Deserialize<AppSettings>(json, _jsonOptions);
            if (loaded is null)
            {
                throw new JsonException("配置文件为空。");
            }

            Normalize(loaded);
            return loaded;
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            try
            {
                var backup = Path.Combine(DataDirectory, $"settings.broken-{DateTime.Now:yyyyMMdd-HHmmss}.json");
                File.Copy(SettingsPath, backup, overwrite: true);
                LoadWarning = $"原配置无法读取，已备份为 {Path.GetFileName(backup)}，本次使用默认设置。";
            }
            catch
            {
                LoadWarning = "原配置无法读取，本次使用默认设置。";
            }

            var fallback = DefaultSettings.Create();
            Normalize(fallback);
            Save(fallback);
            return fallback;
        }
    }

    public void Save(AppSettings settings)
    {
        Directory.CreateDirectory(DataDirectory);
        var tempPath = SettingsPath + ".tmp";

        try
        {
            var json = JsonSerializer.Serialize(settings, _jsonOptions);
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, SettingsPath, overwrite: true);
            LastError = null;
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            try
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
            catch
            {
                // 保存失败时保留临时文件也无妨，下次会覆盖。
            }
        }
    }

    public string ImportBackgroundImage(string sourcePath)
    {
        var extension = Path.GetExtension(sourcePath).ToLowerInvariant();
        if (!AllowedImageExtensions.Contains(extension))
        {
            throw new InvalidOperationException("仅支持 PNG、JPG、BMP、WEBP 或 GIF 图片。");
        }

        if (!File.Exists(sourcePath))
        {
            throw new FileNotFoundException("找不到所选图片。", sourcePath);
        }

        Directory.CreateDirectory(BackgroundDirectory);
        var fileName = $"background-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}{extension}";
        var destination = Path.Combine(BackgroundDirectory, fileName);
        File.Copy(sourcePath, destination, overwrite: false);
        return destination;
    }

    public void Normalize(AppSettings settings)
    {
        if (!BuiltInBackgrounds.All.Any(background =>
                string.Equals(background.Id, settings.DefaultBackgroundId, StringComparison.OrdinalIgnoreCase)))
        {
            settings.DefaultBackgroundId = BuiltInBackgrounds.DefaultId;
        }

        if (settings.FullscreenControlsPosition is not ("TopLeft" or "TopRight" or "BottomLeft" or "BottomRight"))
        {
            settings.FullscreenControlsPosition = "TopRight";
        }

        settings.TimeZoneId = string.IsNullOrWhiteSpace(settings.TimeZoneId)
            ? DefaultSettings.Create().TimeZoneId
            : settings.TimeZoneId;

        try
        {
            _ = TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZoneId);
        }
        catch
        {
            settings.TimeZoneId = DefaultSettings.Create().TimeZoneId;
        }

        if (!ValidThemes.Contains(settings.Theme))
        {
            settings.Theme = "Default";
        }

        if (settings.BackgroundMode is not ("Solid" or "Image"))
        {
            settings.BackgroundMode = "Solid";
        }

        if (!IsValidHexColor(settings.BackgroundColorHex))
        {
            settings.BackgroundColorHex = "#0B1730";
        }

        settings.BackgroundDim = Math.Clamp(settings.BackgroundDim, 0, 0.8);

        if (!string.IsNullOrWhiteSpace(settings.BackgroundImagePath) &&
            (!File.Exists(settings.BackgroundImagePath) ||
             !AllowedImageExtensions.Contains(Path.GetExtension(settings.BackgroundImagePath).ToLowerInvariant())))
        {
            settings.BackgroundImagePath = string.Empty;
            if (settings.BackgroundMode == "Image")
            {
                settings.BackgroundMode = "Solid";
            }
        }

        settings.ExamSubject = (settings.ExamSubject ?? string.Empty).Trim();
        settings.PaperPages = Math.Clamp(settings.PaperPages, 1, 999);
        settings.AnswerSheetPages = Math.Clamp(settings.AnswerSheetPages, 1, 999);

        if (settings.ExamStartTime is { } start && start < TimeSpan.Zero)
        {
            settings.ExamStartTime = null;
        }

        if (settings.ExamEndTime is { } end && end < TimeSpan.Zero)
        {
            settings.ExamEndTime = null;
        }

        if (settings.ScheduleDays is null || settings.ScheduleDays.Count == 0)
        {
            settings.ScheduleDays = DefaultSettings.CreateSampleSchedule();
        }

        for (var i = 0; i < settings.ScheduleDays.Count; i++)
        {
            var day = settings.ScheduleDays[i];
            if (day.Id == Guid.Empty)
            {
                day.Id = Guid.NewGuid();
            }

            if (string.IsNullOrWhiteSpace(day.Name))
            {
                day.Name = $"第 {i + 1} 考程";
            }
            else
            {
                day.Name = day.Name.Trim();
            }

            day.Segments ??= [];
            foreach (var segment in day.Segments)
            {
                if (segment.Id == Guid.Empty)
                {
                    segment.Id = Guid.NewGuid();
                }

                if (string.IsNullOrWhiteSpace(segment.Name))
                {
                    segment.Name = segment.Kind switch
                    {
                        SegmentKind.Exam => "未命名考试",
                        SegmentKind.Break => "考间休息",
                        _ => "自习复习"
                    };
                }
                else
                {
                    segment.Name = segment.Name.Trim();
                }

                segment.Note ??= string.Empty;
                segment.StartTime = ClampTime(segment.StartTime);
                segment.EndTime = ClampTime(segment.EndTime);
            }
        }

        settings.CycleAnchorDayIndex = Math.Clamp(settings.CycleAnchorDayIndex, 0, settings.ScheduleDays.Count - 1);

        if (!Color.TryParse(settings.AccentColorHex, out _))
        {
            settings.AccentColorHex = ThemeService.DefaultAccentHex;
        }

        if (settings.SettingsRevision < 1)
        {
            // 旧版本的考程组默认无限循环；新版本改为执行完即进入非考试日。
            settings.ScheduleCycleEnabled = false;
            settings.SettingsRevision = 1;
        }

        if (string.IsNullOrWhiteSpace(settings.DefaultBackgroundId) ||
            BuiltInBackgrounds.All.All(item =>
                !string.Equals(item.Id, settings.DefaultBackgroundId, StringComparison.OrdinalIgnoreCase)))
        {
            settings.DefaultBackgroundId = BuiltInBackgrounds.DefaultId;
        }

        var overrideMode = settings.TodayScheduleOverrideMode;
        if (!string.Equals(overrideMode, "Auto", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(overrideMode, "None", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(overrideMode, "Day", StringComparison.OrdinalIgnoreCase))
        {
            settings.TodayScheduleOverrideMode = "Auto";
        }

        if (string.Equals(settings.TodayScheduleOverrideMode, "Day", StringComparison.OrdinalIgnoreCase) &&
            (settings.TodayScheduleOverrideDayId is not { } dayId ||
             settings.ScheduleDays.All(day => day.Id != dayId)))
        {
            settings.TodayScheduleOverrideMode = "Auto";
            settings.TodayScheduleOverrideDayId = null;
        }

        if (!TimeSpan.TryParse(settings.AskTomorrowTime, out var promptTime) ||
            promptTime < TimeSpan.Zero ||
            promptTime >= TimeSpan.FromDays(1))
        {
            settings.AskTomorrowTime = "19:00";
        }

        settings.BroadcastAnswerSheetMinutes = Math.Clamp(settings.BroadcastAnswerSheetMinutes, 1, 120);
        settings.BroadcastPaperMinutes = Math.Clamp(settings.BroadcastPaperMinutes, 1, 120);
        if (string.IsNullOrWhiteSpace(settings.BroadcastAnswerSheetText))
        {
            settings.BroadcastAnswerSheetText = BroadcastDefaults.AnswerSheetText;
        }

        if (string.IsNullOrWhiteSpace(settings.BroadcastPaperText))
        {
            settings.BroadcastPaperText = BroadcastDefaults.PaperText;
        }
    }

    private static TimeSpan ClampTime(TimeSpan value)
    {
        if (value < TimeSpan.Zero)
        {
            return TimeSpan.Zero;
        }

        if (value >= TimeSpan.FromDays(1))
        {
            return new TimeSpan(23, 59, 0);
        }

        return new TimeSpan(value.Hours, value.Minutes, 0);
    }

    private static bool IsValidHexColor(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value[0] != '#')
        {
            return false;
        }

        var hex = value[1..];
        return (hex.Length == 6 || hex.Length == 8) && hex.All(Uri.IsHexDigit);
    }
}
