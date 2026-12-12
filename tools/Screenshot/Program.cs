using System.Net;
using System.Net.Sockets;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ExamHelper;
using ExamHelper.Models;
using ExamHelper.Services;
using ExamHelper.ViewModels;
using ExamHelper.Views;

var dataDirectory = Path.Combine(Path.GetTempPath(), "ExamHelperScreenshotData");
if (Directory.Exists(dataDirectory))
{
    Directory.Delete(dataDirectory, recursive: true);
}

var store = new SettingsStore(dataDirectory);
var settings = store.Load();
var timeZone = TimeZoneCatalog.Find(settings.TimeZoneId);
var today = ScheduleCycle.GetToday(timeZone);

settings.ExamSubject = "语文";
settings.ExamDate = today;
settings.ExamStartTime = new TimeSpan(14, 0, 0);
settings.ExamEndTime = new TimeSpan(15, 30, 0);
settings.PaperPages = 8;
settings.AnswerSheetPages = 4;
settings.Theme = "Light";
settings.BackgroundMode = "Solid";
settings.BackgroundColorHex = "#081426";
settings.BackgroundDim = 0.35;
settings.LastTomorrowPromptDate = today;
store.Save(settings);

AppBuilder.Configure<App>()
    .UseHeadless(new AvaloniaHeadlessPlatformOptions
    {
        UseHeadlessDrawing = false
    })
    .UseSkia()
    .SetupWithoutStarting();

var viewModel = new MainWindowViewModel(settings, store);
var window = new MainWindow(viewModel)
{
    WindowState = WindowState.Normal,
    Width = 1600,
    Height = 960
};

window.Show();
Dispatcher.UIThread.RunJobs();
AvaloniaHeadlessPlatform.ForceRenderTimerTick();
Dispatcher.UIThread.RunJobs();

var outputDirectory = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "artifacts"));
Directory.CreateDirectory(outputDirectory);

SaveFrame(window, Path.Combine(outputDirectory, "ui-home-light.png"));

window.SelectPage("schedule");
Settle(window);
SaveFrame(window, Path.Combine(outputDirectory, "ui-schedule.png"));

SaveSettingsWindow(viewModel.Settings, Path.Combine(outputDirectory, "ui-settings.png"));
viewModel.Settings.AccentColor = Avalonia.Media.Color.Parse("#7C3AED");
SaveSettingsWindow(viewModel.Settings, Path.Combine(outputDirectory, "ui-settings-accent.png"));
viewModel.Settings.AccentColor = Avalonia.Media.Color.Parse("#0067C0");
viewModel.Settings.BackgroundModeIndex = 1;
SaveSettingsWindow(viewModel.Settings, Path.Combine(outputDirectory, "ui-settings-backgrounds.png"), scrollToEnd: true);
viewModel.Settings.BackgroundModeIndex = 0;
SaveSettingsWindow(viewModel.Settings, Path.Combine(outputDirectory, "ui-settings-cycle.png"), "cycle");
SaveSettingsWindow(viewModel.Settings, Path.Combine(outputDirectory, "ui-settings-classisland.png"), "classisland");
SaveSettingsWindow(viewModel.Settings, Path.Combine(outputDirectory, "ui-settings-about.png"), "about");

window.SelectPage("home");
viewModel.SetFullscreen(true);
Settle(window);
SaveFrame(window, Path.Combine(outputDirectory, "ui-fullscreen.png"));

settings.CompactFullscreen = true;
viewModel.Home.RefreshPreferences();
Settle(window);
SaveFrame(window, Path.Combine(outputDirectory, "ui-fullscreen-compact.png"));

settings.FullscreenControlsPosition = "BottomLeft";
viewModel.Home.RefreshPreferences();
Settle(window);
SaveFrame(window, Path.Combine(outputDirectory, "ui-fullscreen-compact-bottomleft.png"));

settings.FullscreenControlsPosition = "TopLeft";
viewModel.Home.RefreshPreferences();
Settle(window);
SaveFrame(window, Path.Combine(outputDirectory, "ui-fullscreen-compact-topleft.png"));

settings.CompactFullscreen = false;
settings.FullscreenControlsPosition = "TopRight";
viewModel.Home.RefreshPreferences();
Settle(window);

settings.Theme = "Dark";
store.Save(settings);
viewModel.Settings.SelectedTheme = viewModel.Settings.Themes.First(theme => theme.Key == "Dark");
viewModel.SetFullscreen(false);
Settle(window);
SaveFrame(window, Path.Combine(outputDirectory, "ui-home-dark.png"));

viewModel.Home.BeginEditCommand.Execute(null);
Settle(window);
SaveFrame(window, Path.Combine(outputDirectory, "ui-edit-dialog.png"));

viewModel.Home.EditSubject = "地理";
viewModel.Home.SaveEditCommand.Execute(null);
Settle(window);
SaveFrame(window, Path.Combine(outputDirectory, "ui-override-warning.png"));
viewModel.Home.CancelOverrideCommand.Execute(null);
viewModel.Home.CancelEditCommand.Execute(null);
viewModel.Settings.SelectedTheme = viewModel.Settings.Themes.First(theme => theme.Key == "Light");
viewModel.Settings.SetBackgroundImage(Path.Combine(AppContext.BaseDirectory, "Assets", "demo-background.png"));
viewModel.SetFullscreen(true);
Settle(window);
SaveFrame(window, Path.Combine(outputDirectory, "ui-fullscreen-image.png"));

var pageCountBox = window.GetVisualDescendants()
    .OfType<TextBox>()
    .FirstOrDefault(box => box.Classes.Contains("fsNumber") && box.IsEffectivelyVisible);
pageCountBox?.Focus();
Settle(window);
SaveFrame(window, Path.Combine(outputDirectory, "ui-fullscreen-editing-pages.png"));

viewModel.SetFullscreen(false);
SaveSettingsWindow(viewModel.Settings, Path.Combine(outputDirectory, "ui-settings-image.png"));

window.SelectPage("schedule");
viewModel.Schedule.AutoScheduleEnabled = false;
Settle(window);
SaveFrame(window, Path.Combine(outputDirectory, "ui-schedule-auto-off.png"));
viewModel.Schedule.AutoScheduleEnabled = true;
Settle(window);

window.SelectPage("home");
window.Width = 1366;
window.Height = 768;
Settle(window);
SaveFrame(window, Path.Combine(outputDirectory, "ui-home-1366.png"));

window.SelectPage("schedule");
Settle(window);
SaveFrame(window, Path.Combine(outputDirectory, "ui-schedule-1366.png"));

window.Width = 1280;
window.Height = 720;
window.SelectPage("home");
Settle(window);
SaveFrame(window, Path.Combine(outputDirectory, "ui-home-1280.png"));

window.SelectPage("schedule");
Settle(window);
SaveFrame(window, Path.Combine(outputDirectory, "ui-schedule-1280.png"));

// 用固定的“下一场考试”时间展示考前状态、滚动播报与结束倒计时。
window.Width = 1600;
window.Height = 960;
viewModel.Stop();
var manualSubject = settings.ExamSubject;
var manualDate = settings.ExamDate;
var manualStart = settings.ExamStartTime;
var manualEnd = settings.ExamEndTime;
settings.ExamSubject = string.Empty;
settings.ExamDate = null;
settings.ExamStartTime = null;
settings.ExamEndTime = null;
var demoTimeZone = TimeZoneCatalog.Find(settings.TimeZoneId);
var demoDay = new ScheduleDay
{
    Name = "演示考程",
    Segments =
    [
        new ScheduleSegment
        {
            Kind = SegmentKind.Exam,
            Name = "地理",
            StartTime = new TimeSpan(12, 30, 0),
            EndTime = new TimeSpan(13, 50, 0)
        }
    ]
};
var at1155 = LocalToUtc(new DateTime(2026, 11, 28, 11, 55, 0), demoTimeZone);
viewModel.Home.RefreshClock(at1155, demoTimeZone);
viewModel.Home.UpdateFullscreenExamContext(demoDay, at1155, demoTimeZone, autoScheduleEnabled: true);
viewModel.SetFullscreen(true);
Settle(window);
SaveFrame(window, Path.Combine(outputDirectory, "ui-fullscreen-next-exam.png"));

viewModel.Home.PreviewBroadcast(BroadcastDefaults.AnswerSheetText);
Settle(window);
AdvanceMarquee(window);
SaveFrame(window, Path.Combine(outputDirectory, "ui-fullscreen-broadcast.png"));

viewModel.Home.UpdateFullscreenExamContext(demoDay, at1155, demoTimeZone, autoScheduleEnabled: false);
var at1338 = LocalToUtc(new DateTime(2026, 11, 28, 13, 38, 0), demoTimeZone);
viewModel.Home.UpdateFullscreenExamContext(demoDay, at1338, demoTimeZone, autoScheduleEnabled: true);
Settle(window);
SaveFrame(window, Path.Combine(outputDirectory, "ui-fullscreen-end-countdown.png"));

viewModel.SetFullscreen(false);
settings.ExamSubject = manualSubject;
settings.ExamDate = manualDate;
settings.ExamStartTime = manualStart;
settings.ExamEndTime = manualEnd;
var todayNow = ScheduleCycle.GetToday(demoTimeZone);
var todayIndexNow = ScheduleCycle.ResolveDayIndex(settings, todayNow);
viewModel.Home.RefreshClock(DateTimeOffset.UtcNow, demoTimeZone);
viewModel.Home.UpdateFullscreenExamContext(settings.ScheduleDays[todayIndexNow], DateTimeOffset.UtcNow, demoTimeZone, true);

window.Width = 1600;
window.Height = 960;
viewModel.Settings.DebugModeEnabled = true;
Settle(window);
window.SelectPage("debug");
Settle(window);
viewModel.Debug.PlayAnswerSheetCommand.Execute(null);
Settle(window);
AdvanceMarquee(window);
SaveFrame(window, Path.Combine(outputDirectory, "ui-debug-console.png"));
viewModel.Debug.StopPreviewCommand.Execute(null);
viewModel.Settings.DebugModeEnabled = false;
Settle(window);
window.SelectPage("home");
Settle(window);
viewModel.Settings.ClearBackgroundImage();
viewModel.SetFullscreen(true);
Settle(window);
SaveFrame(window, Path.Combine(outputDirectory, "ui-fullscreen-default.png"));
viewModel.SetFullscreen(false);
Settle(window);

viewModel.Home.SetClassIslandSchedule(new ClassIslandBridgeSnapshot
{
    Ok = true,
    Plugin = "HWWCIP",
    PluginVersion = "1.0.0",
    ClassPlanName = "周三课表",
    State = "OnClass",
    StateText = "上课",
    Current = new ClassIslandScheduleItem
    {
        Name = "数学",
        Teacher = "张老师",
        Type = "class",
        Start = "08:00",
        End = "08:45",
        RemainingSeconds = 754
    },
    Next = new ClassIslandScheduleItem
    {
        Name = "英语",
        Start = "08:55",
        End = "09:40"
    }
});
window.SelectPage("home");
Settle(window);
SaveFrame(window, Path.Combine(outputDirectory, "ui-home-classisland.png"));
viewModel.SetFullscreen(true);
Settle(window);
SaveFrame(window, Path.Combine(outputDirectory, "ui-fullscreen-classisland.png"));
viewModel.SetFullscreen(false);
viewModel.Home.SetClassIslandSchedule(null);

viewModel.RequestTomorrowPrompt();
Settle(window);
SaveFrame(window, Path.Combine(outputDirectory, "ui-tomorrow-prompt.png"));

TestCoreFlows(settings, viewModel);

Console.WriteLine($"Screenshots written to {outputDirectory}");
window.Close();
Environment.Exit(0);

static void TestCoreFlows(ExamHelper.Models.AppSettings settings, MainWindowViewModel viewModel)
{
    viewModel.Settings.AccentColor = Avalonia.Media.Color.Parse("#D946EF");
    if (Application.Current?.Resources["AppAccentBrush"] is not Avalonia.Media.SolidColorBrush accentBrush ||
        accentBrush.Color != Avalonia.Media.Color.Parse("#D946EF"))
    {
        throw new InvalidOperationException("Accent color was not applied to application resources.");
    }

    viewModel.Settings.AccentColor = Avalonia.Media.Color.Parse("#0067C0");

    viewModel.Home.SetClassIslandSchedule(new ClassIslandBridgeSnapshot
    {
        Ok = true,
        Plugin = "HWWCIP",
        PluginVersion = "1.0.0",
        StateText = "上课",
        Current = new ClassIslandScheduleItem
        {
            Name = "数学",
            Type = "class",
            Start = "08:00",
            End = "08:45",
            RemainingSeconds = 600
        },
        Next = new ClassIslandScheduleItem
        {
            Name = "英语",
            Start = "08:55",
            End = "09:40"
        }
    });
    if (!viewModel.Home.ShowClassIslandSchedule ||
        !viewModel.Home.ClassIslandFullscreenLine.Contains("ClassIsland日程") ||
        !viewModel.Home.ClassIslandScheduleLine.Contains("数学") ||
        viewModel.Home.HasCountdown ||
        viewModel.Home.ShowFullscreenNextCountdown ||
        viewModel.Home.ShowEndCountdown ||
        viewModel.Home.ShowPaperCounts)
    {
        throw new InvalidOperationException("ClassIsland schedule display was not applied.");
    }

    viewModel.Home.SetClassIslandSchedule(new ClassIslandBridgeSnapshot
    {
        Ok = true,
        Plugin = "HWWCIP",
        PluginVersion = "1.0.0",
        State = "Breaking",
        StateText = "课间",
        Current = new ClassIslandScheduleItem
        {
            Name = "大课间",
            Type = "break",
            Start = "09:30",
            End = "09:50",
            RemainingSeconds = 300
        },
        Next = new ClassIslandScheduleItem
        {
            Name = "物理",
            Start = "09:50",
            End = "10:35"
        }
    });
    if (!viewModel.Home.ShowClassIslandSchedule ||
        !viewModel.Home.ClassIslandScheduleLine.Contains("大课间") ||
        !viewModel.Home.ClassIslandFullscreenLine.Contains("课间") ||
        viewModel.Home.ShowPaperCounts)
    {
        throw new InvalidOperationException("Renamed ClassIsland break display failed.");
    }

    viewModel.Home.SetClassIslandSchedule(null);
    if (viewModel.Home.ShowClassIslandSchedule)
    {
        throw new InvalidOperationException("ClassIsland schedule display was not cleared.");
    }

    var originalClassIslandIntegration = settings.ClassIslandIntegrationEnabled;
    settings.ClassIslandIntegrationEnabled = true;
    viewModel.Home.RefreshTodayScheduleChoices();
    if (!viewModel.Home.TodayScheduleChoices.Any(choice => choice.IsClassIslandListening))
    {
        throw new InvalidOperationException("ClassIsland listening schedule choice was not added.");
    }

    settings.ClassIslandIntegrationEnabled = originalClassIslandIntegration;
    viewModel.Home.RefreshTodayScheduleChoices();

    TestClassIslandBridgeClient();
    viewModel.Settings.BackgroundModeIndex = 0;
    if (viewModel.Settings.ShowBackgroundImage)
    {
        throw new InvalidOperationException("Solid background should hide the existing background image.");
    }

    viewModel.Settings.BackgroundModeIndex = 1;
    if (!viewModel.Settings.ShowBackgroundImage)
    {
        throw new InvalidOperationException("Image background should show the loaded image.");
    }

    viewModel.Settings.ClearBackgroundImage();
    if (viewModel.Settings.HasCustomBackgroundImage ||
        !viewModel.Settings.HasBackgroundImage ||
        !viewModel.Settings.ShowBackgroundImage)
    {
        throw new InvalidOperationException("Default background was not loaded after clearing the custom image.");
    }

    var bomberBackground = viewModel.Settings.DefaultBackgrounds.First(option => option.Id == "bombers");
    viewModel.Settings.SelectedDefaultBackground = bomberBackground;
    if (settings.DefaultBackgroundId != "bombers" ||
        viewModel.Settings.HasCustomBackgroundImage ||
        viewModel.Settings.BackgroundImage is null)
    {
        throw new InvalidOperationException("Selecting a built-in default background failed.");
    }

    viewModel.Settings.BackgroundModeIndex = 0;
    viewModel.Home.BeginEditCommand.Execute(null);
    viewModel.Home.EditSubject = "数学";
    viewModel.Home.EditExamDate = new DateTime(2026, 12, 1);
    viewModel.Home.EditStartTime = new TimeSpan(9, 0, 0);
    viewModel.Home.EditEndTime = new TimeSpan(11, 0, 0);
    viewModel.Home.SaveEditCommand.Execute(null);
    if (!viewModel.Home.IsOverrideWarningVisible)
    {
        throw new InvalidOperationException("Auto schedule should warn before manual exam override.");
    }

    viewModel.Home.ConfirmOverrideCommand.Execute(null);
    if (settings.ExamSubject != "数学" || settings.ExamDate != new DateOnly(2026, 12, 1))
    {
        throw new InvalidOperationException("Exam information save flow failed.");
    }

    var manualContextTz = TimeZoneCatalog.Find(settings.TimeZoneId);
    var manualContextToday = ScheduleCycle.GetToday(manualContextTz);
    var manualContextDay = settings.ScheduleDays[ScheduleCycle.ResolveDayIndex(settings, manualContextToday)];
    viewModel.Home.UpdateFullscreenExamContext(manualContextDay, DateTimeOffset.UtcNow, manualContextTz, true);
    if (viewModel.Home.FullscreenSubjectText != "数学")
    {
        throw new InvalidOperationException("Manual exam information did not override the auto schedule.");
    }

    viewModel.Home.BeginEditCommand.Execute(null);
    viewModel.Home.ClearExamTimesCommand.Execute(null);
    if (viewModel.Home.EditStartTime is not null || viewModel.Home.EditEndTime is not null)
    {
        throw new InvalidOperationException("Clearing optional exam times failed.");
    }

    viewModel.Home.SaveEditCommand.Execute(null);
    if (!viewModel.Home.IsOverrideWarningVisible)
    {
        throw new InvalidOperationException("Auto schedule should warn before clearing manual times.");
    }

    viewModel.Home.ConfirmOverrideCommand.Execute(null);
    if (settings.ExamStartTime is not null || settings.ExamEndTime is not null)
    {
        throw new InvalidOperationException("Optional exam times were not cleared after save.");
    }

    var beforeMoveActiveDay = settings.ScheduleDays[ScheduleCycle.ResolveDayIndex(settings, ScheduleCycle.GetToday(TimeZoneCatalog.Find(settings.TimeZoneId)))];
    var beforeMoveActiveIndex = settings.ScheduleDays.IndexOf(beforeMoveActiveDay);
    viewModel.Schedule.MoveDayDownCommand.Execute(null);
    var todayAfterMove = ScheduleCycle.GetToday(TimeZoneCatalog.Find(settings.TimeZoneId));
    var activeAfterMove = settings.ScheduleDays[ScheduleCycle.ResolveDayIndex(settings, todayAfterMove)];
    if (!ReferenceEquals(beforeMoveActiveDay, activeAfterMove) ||
        settings.ScheduleDays.IndexOf(activeAfterMove) == beforeMoveActiveIndex)
    {
        throw new InvalidOperationException("Preserving the active schedule day after reordering failed.");
    }

    viewModel.Schedule.MoveDayUpCommand.Execute(null);

    if (!settings.AutoScheduleEnabled)
    {
        throw new InvalidOperationException("Auto schedule was not restored after the toggle test.");
    }

    var cycleTz = TimeZoneCatalog.Find(settings.TimeZoneId);
    var cycleToday = ScheduleCycle.GetToday(cycleTz);
    var cycleCount = settings.ScheduleDays.Count;
    ScheduleCycle.ClearOverride(settings, cycleToday);
    ScheduleCycle.SetAnchor(settings, cycleToday, 0);
    viewModel.Settings.ScheduleCycleEnabled = false;
    var lastGroupDay = cycleToday.AddDays(cycleCount - 1);
    if (ScheduleCycle.ResolveDayIndex(settings, lastGroupDay) != cycleCount - 1 ||
        ScheduleCycle.ResolveDayIndex(settings, lastGroupDay.AddDays(1)) != -1)
    {
        throw new InvalidOperationException("One-shot schedule group should end on a non-exam day.");
    }

    viewModel.Settings.ScheduleCycleEnabled = true;
    if (ScheduleCycle.ResolveDayIndex(settings, lastGroupDay.AddDays(1)) != 0)
    {
        throw new InvalidOperationException("Enabling schedule cycle should loop back to the first day.");
    }

    viewModel.Settings.ScheduleCycleEnabled = false;
    viewModel.Home.RefreshTodayScheduleChoices();
    var secondDay = settings.ScheduleDays[1];
    var secondDayChoice = viewModel.Home.TodayScheduleChoices.First(choice => choice.DayId == secondDay.Id);
    viewModel.Home.SelectedTodayScheduleChoice = secondDayChoice;
    if (ScheduleCycle.ResolveDayIndex(settings, cycleToday) != 1)
    {
        throw new InvalidOperationException("Manual today-schedule choice did not apply.");
    }

    settings.ExamSubject = "测试考试";
    settings.ExamDate = cycleToday;
    settings.ExamStartTime = TimeSpan.Zero;
    settings.ExamEndTime = new TimeSpan(23, 59, 0);
    viewModel.Home.RefreshClock(DateTimeOffset.UtcNow, cycleTz);
    if (!viewModel.Home.HasCountdown || !viewModel.Home.CountdownText.Contains("考试进行中"))
    {
        throw new InvalidOperationException("Manual active exam status was not shown before selecting non-exam day.");
    }

    var nonExamChoice = viewModel.Home.TodayScheduleChoices.First(choice =>
        choice.Mode == ScheduleCycle.OverrideNone);
    viewModel.Home.SelectedTodayScheduleChoice = nonExamChoice;
    if (ScheduleCycle.ResolveDayIndex(settings, cycleToday) != -1)
    {
        throw new InvalidOperationException("Non-exam day choice did not apply.");
    }

    if (viewModel.Home.HasCountdown ||
        viewModel.Home.FullscreenSubjectText != "非考试日" ||
        viewModel.Home.FullscreenStatusLine != "今日非考试日" ||
        viewModel.Home.ShowPaperCounts)
    {
        throw new InvalidOperationException("Selecting non-exam day did not suppress the active exam status.");
    }

    var autoChoice = viewModel.Home.TodayScheduleChoices.First(choice =>
        choice.Mode == ScheduleCycle.OverrideAuto);
    viewModel.Home.SelectedTodayScheduleChoice = autoChoice;
    if (ScheduleCycle.ResolveDayIndex(settings, cycleToday) != 0)
    {
        throw new InvalidOperationException("Auto today-schedule choice did not restore the group day.");
    }

    viewModel.Home.ResetExamInfoCommand.Execute(null);
    if (settings.ExamDate != cycleToday ||
        string.IsNullOrWhiteSpace(settings.ExamSubject) ||
        settings.ExamStartTime is null ||
        settings.ExamEndTime is null)
    {
        throw new InvalidOperationException("Reset exam info from schedule failed.");
    }

    var segmentCount = settings.ScheduleDays[0].Segments.Count;
    viewModel.Schedule.AddSegment(ExamHelper.Models.SegmentKind.Exam);
    if (settings.ScheduleDays[0].Segments.Count != segmentCount + 1)
    {
        throw new InvalidOperationException("Adding a schedule segment failed.");
    }

    viewModel.Schedule.DeleteSegment(viewModel.Schedule.SelectedSegment!);
    if (settings.ScheduleDays[0].Segments.Count != segmentCount)
    {
        throw new InvalidOperationException("Deleting a schedule segment failed.");
    }

    var firstDay = settings.ScheduleDays[0].Name;
    viewModel.ApplyTomorrowChoice(true);
    var timeZone = TimeZoneCatalog.Find(settings.TimeZoneId);
    var tomorrow = ScheduleCycle.GetToday(timeZone).AddDays(1);
    if (settings.CycleAnchorDate != tomorrow || settings.CycleAnchorDayIndex != 0)
    {
        throw new InvalidOperationException($"Tomorrow schedule reset failed for {firstDay}.");
    }

    TestBroadcastFlows(settings, viewModel);
    Console.WriteLine("Core flow checks passed.");
}

static void TestBroadcastFlows(ExamHelper.Models.AppSettings settings, MainWindowViewModel viewModel)
{
    // 自动播报测试前清空主页手动信息，并清除可能由真实时间触发的播报状态。
    settings.ExamSubject = string.Empty;
    settings.ExamDate = null;
    settings.ExamStartTime = null;
    settings.ExamEndTime = null;

    var timeZone = TimeZoneCatalog.Find("China Standard Time");
    viewModel.Home.UpdateFullscreenExamContext(null, DateTimeOffset.UtcNow, timeZone, autoScheduleEnabled: false);
    var day = new ExamHelper.Models.ScheduleDay
    {
        Name = "播报测试",
        Segments =
        [
            new ExamHelper.Models.ScheduleSegment
            {
                Kind = ExamHelper.Models.SegmentKind.Exam,
                Name = "地理",
                StartTime = new TimeSpan(8, 20, 0),
                EndTime = new TimeSpan(10, 0, 0)
            }
        ]
    };

    var at0800 = LocalToUtc(new DateTime(2026, 11, 28, 8, 0, 0), timeZone);
    var home = viewModel.Home;
    home.UpdateFullscreenExamContext(day, at0800, timeZone, autoScheduleEnabled: true);

    Assert(home.IsBroadcasting, "08:00 should start the answer-sheet broadcast.");
    Assert(home.BroadcastText.Contains("启封、分发答题卡"), $"Answer-sheet broadcast text is wrong: {home.BroadcastText}");
    Assert(home.FullscreenSubjectText == "下一场为地理", "Next exam subject was not displayed.");

    var at0810 = LocalToUtc(new DateTime(2026, 11, 28, 8, 10, 0), timeZone);
    home.UpdateFullscreenExamContext(day, at0810, timeZone, autoScheduleEnabled: true);
    Assert(home.IsBroadcasting, "08:10 should start the paper-opening broadcast.");
    Assert(home.BroadcastText.Contains("启封试卷"), "Paper broadcast text is wrong.");

    var at0945 = LocalToUtc(new DateTime(2026, 11, 28, 9, 45, 0), timeZone);
    home.UpdateFullscreenExamContext(day, at0945, timeZone, autoScheduleEnabled: true);
    Assert(home.IsBroadcasting, "09:45 should start the 15-minute warning broadcast.");
    Assert(home.BroadcastText.Contains("离考试结束还有15分钟"), "15-minute warning text is wrong.");

    var at0946 = LocalToUtc(new DateTime(2026, 11, 28, 9, 46, 0), timeZone);
    home.UpdateFullscreenExamContext(day, at0946, timeZone, autoScheduleEnabled: true);
    Assert(!home.IsBroadcasting, "Warning broadcast should have ended.");
    Assert(home.ShowEndCountdown, "End countdown should be visible after the warning.");
    Assert(!string.IsNullOrWhiteSpace(home.EndCountdownText), "End countdown text is empty.");

    var at1000 = LocalToUtc(new DateTime(2026, 11, 28, 10, 0, 0), timeZone);
    home.UpdateFullscreenExamContext(day, at1000, timeZone, autoScheduleEnabled: true);
    Assert(home.IsBroadcasting, "10:00 should start the exam-end broadcast.");
    Assert(home.BroadcastText.Contains("本场考试结束"), "Exam-end broadcast text is wrong.");

    home.UpdateFullscreenExamContext(day, at1000, timeZone, autoScheduleEnabled: false);
    Assert(!home.IsBroadcasting, "Disabling auto schedule should stop broadcast.");
    Assert(home.FullscreenSubjectText == "未设定", "Manual mode without an active exam should show 未设定.");

    // 关闭自动考程后，主页填写的考试起止时间也应能触发播报。
    var manualDate = new DateOnly(2026, 11, 29);
    settings.ExamSubject = "历史";
    settings.ExamDate = manualDate;
    settings.ExamStartTime = new TimeSpan(8, 20, 0);
    settings.ExamEndTime = new TimeSpan(10, 0, 0);
    var manualAt0800 = LocalToUtc(new DateTime(2026, 11, 29, 8, 0, 0), timeZone);
    home.UpdateFullscreenExamContext(null, manualAt0800, timeZone, autoScheduleEnabled: false);
    Assert(home.IsBroadcasting, "Manual exam should trigger a broadcast even when auto schedule is off.");
    Assert(home.BroadcastText.Contains("启封、分发答题卡"), "Manual exam broadcast text is wrong.");
    Assert(home.FullscreenSubjectText == "历史", "Manual exam subject should be used for fullscreen.");

    viewModel.Debug.PlayPaperCommand.Execute(null);
    Assert(viewModel.Debug.IsPreviewing, "Debug console paper preview did not start.");
    Assert(viewModel.Debug.PreviewText.Contains("启封试卷"), "Debug console preview text is wrong.");
    viewModel.Debug.StopPreviewCommand.Execute(null);
    Assert(!viewModel.Debug.IsPreviewing, "Debug console preview did not stop.");
}

static void AdvanceMarquee(Window window)
{
    for (var i = 0; i < 300; i++)
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Thread.Sleep(16);
    }

    Dispatcher.UIThread.RunJobs();
    window.InvalidateVisual();
    Dispatcher.UIThread.RunJobs();
}

static DateTimeOffset LocalToUtc(DateTime local, TimeZoneInfo timeZone) =>
    new DateTimeOffset(local, timeZone.GetUtcOffset(local)).ToUniversalTime();

static void Assert(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}

static void Settle(Window window)
{
    // NavigationView / ContentDialog 都有打开与选中动画；多推进几帧，截图才是稳定状态。
    for (var i = 0; i < 24; i++)
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Thread.Sleep(16);
    }

    Dispatcher.UIThread.RunJobs();
    window.InvalidateVisual();
    Dispatcher.UIThread.RunJobs();
}

static void TestClassIslandBridgeClient()
{
    TcpListener listener;
    try
    {
        listener = new TcpListener(IPAddress.Loopback, 32188);
        listener.Start();
    }
    catch (SocketException)
    {
        // 端口被真实插件占用时跳过本地伪桥接测试。
        return;
    }

    try
    {
        var serverTask = Task.Run(async () =>
        {
            using var client = await listener.AcceptTcpClientAsync();
            using var stream = client.GetStream();
            using var reader = new StreamReader(stream, Encoding.UTF8, false, 1024, leaveOpen: true);
            string? requestLine;
            do
            {
                requestLine = await reader.ReadLineAsync();
            } while (!string.IsNullOrEmpty(requestLine));

            var json = """
                       {"schemaVersion":1,"ok":true,"plugin":"HWWCIP","pluginVersion":"1.0.0","serverTime":"2026-12-12T20:00:00+08:00","classPlanName":"周三课表","isClassPlanEnabled":true,"isLessonConfirmed":true,"state":"OnClass","stateText":"上课","current":{"name":"数学","teacher":"张老师","type":"class","start":"08:00","end":"08:45","remainingSeconds":600},"next":{"name":"英语","teacher":"李老师","type":"class","start":"08:55","end":"09:40"},"today":[]}
                       """;
            var body = Encoding.UTF8.GetBytes(json);
            var header = $"HTTP/1.1 200 OK\r\nContent-Type: application/json; charset=utf-8\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n";
            await stream.WriteAsync(Encoding.ASCII.GetBytes(header));
            await stream.WriteAsync(body);
        });

        var snapshot = Task.Run(() => new ClassIslandBridgeClient().FetchAsync()).GetAwaiter().GetResult();
        serverTask.GetAwaiter().GetResult();
        if (snapshot is null ||
            snapshot.Plugin != "HWWCIP" ||
            snapshot.Current?.Name != "数学" ||
            snapshot.Next?.Name != "英语")
        {
            throw new InvalidOperationException("ClassIsland bridge client HTTP test failed.");
        }
    }
    finally
    {
        listener.Stop();
    }
}

static void SaveFrame(Window window, string path)
{
    var frame = window.CaptureRenderedFrame();
    if (frame is null)
    {
        throw new InvalidOperationException("Headless renderer did not produce a frame.");
    }

    frame.Save(path);
    Console.WriteLine(path);
}

static void SaveSettingsWindow(SettingsViewModel viewModel, string path, string? category = null, bool scrollToEnd = false)
{
    var settingsWindow = new SettingsWindow(viewModel)
    {
        Width = 1120,
        Height = 780
    };
    settingsWindow.Show();
    if (category is not null)
    {
        settingsWindow.SelectCategory(category);
    }

    Settle(settingsWindow);
    if (scrollToEnd)
    {
        var scrollViewer = settingsWindow.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();
        if (scrollViewer is not null)
        {
            scrollViewer.Offset = new Vector(0, scrollViewer.Extent.Height);
            Settle(settingsWindow);
        }
    }

    SaveFrame(settingsWindow, path);
    settingsWindow.Close();
}
