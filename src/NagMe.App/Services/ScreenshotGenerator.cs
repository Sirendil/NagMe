using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using NagMe.App.ViewModels;
using NagMe.App.Views;
using NagMe.Core.Models;
using NagMe.Core.Services;
using MediaBrush = System.Windows.Media.Brush;
using MediaBrushes = System.Windows.Media.Brushes;
using MediaColor = System.Windows.Media.Color;
using MediaColors = System.Windows.Media.Colors;
using MediaFontFamily = System.Windows.Media.FontFamily;
using MediaPoint = System.Windows.Point;
using MediaSize = System.Windows.Size;
using AppThemeMode = NagMe.Core.Models.ThemeMode;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using VerticalAlignment = System.Windows.VerticalAlignment;
using Orientation = System.Windows.Controls.Orientation;

namespace NagMe.App.Services;

internal static class ScreenshotGenerator
{
    private const double Dpi = 144.0;
    private const double Scale = Dpi / 96.0;

    private sealed record RenderedCard(BitmapSource Bitmap, double LogicalWidth, double LogicalHeight, string? Caption = null);

    public static void Run(StorageService storage, string outputDir)
    {
        Directory.CreateDirectory(outputDir);
        var today = DateOnly.FromDateTime(DateTime.Now);

        // 1. Seed English showcase data
        var enData = BuildEnglishData(today, out var expandNoteTaskId, out var inlineSubParentId);
        var settings = new AppSettings
        {
            Language = AppLanguage.English,
            Theme = AppThemeMode.Dark,
            UseSystemAccentColor = false,
            AccentColorHex = "#3B9EFF",
            ActiveSkinId = SkinService.DefaultSkinId,
            BackgroundOpacity = 0.94,
            DisableTransparency = false,
            MaxVisibleTasks = 10,
            WindowWidth = 392,
            WindowHeight = 620
        };

        LocalizationManager.Apply(AppLanguage.English);
        var skinService = new SkinService(storage);
        using var themeManager = new ThemeManager();
        using var soundPlayer = new SoundPlayerService();
        themeManager.Apply(settings, skinService.ResolveSkin(settings.ActiveSkinId));
        using var trayService = new TrayIconService(themeManager.CurrentAccentColor);

        var mainWin = new MainWindow(storage, skinService, themeManager, soundPlayer, trayService, settings, enData, isSmokeTest: true);
        mainWin.Left = -3200;
        mainWin.Top = -3200;
        mainWin.Show();
        PumpLayout();

        void ApplySkinAndRefresh(string skinId, AppThemeMode theme = AppThemeMode.Dark, bool useCustomAccent = false, string accentHex = "#3B9EFF", double bgOpacity = 0.94)
        {
            settings.ActiveSkinId = skinId;
            settings.Theme = theme;
            settings.UseSystemAccentColor = !useCustomAccent;
            settings.AccentColorHex = accentHex;
            settings.BackgroundOpacity = bgOpacity;
            var skin = skinService.ResolveSkin(skinId);
            themeManager.Apply(settings, skin);
            mainWin.RefreshForCapture();
            PumpLayout();
            mainWin.FitHeightNowForCapture();
            PumpLayout();
        }

        // Capture 1: hero-skins.png (Fluent 2 Dark, Parchment Craftbook Light, Starlight Night)
        mainWin.SelectTabForCapture(0);
        mainWin.SetCompactForCapture(false);
        ApplySkinAndRefresh(SkinService.DefaultSkinId, AppThemeMode.Dark, useCustomAccent: true, "#3B9EFF", 0.94);
        var fluentHero = CaptureWindow(mainWin, "Fluent 2 · Dark");

        ApplySkinAndRefresh(SkinService.ParchmentCraftbookSkinId, AppThemeMode.Light, useCustomAccent: true, "#43BFB5", 0.96);
        var parchmentHero = CaptureWindow(mainWin, "Parchment Craftbook · Light");

        ApplySkinAndRefresh(SkinService.StarlightNightSkinId, AppThemeMode.Dark, useCustomAccent: true, "#FFC824", 0.92);
        var starlightHero = CaptureWindow(mainWin, "Starlight Night · Midnight");

        SaveComposite(
            Path.Combine(outputDir, "hero-skins.png"),
            new[] { fluentHero, parchmentHero, starlightHero },
            columns: 3,
            isDarkBackdrop: true,
            title: "NagMe — Windows 11 Desktop To-Do & Nagging Reminders",
            subtitle: "Native Fluent 2 aesthetic + built-in, custom & URL-loaded interface skins",
            gap: 32,
            padX: 44,
            padY: 36);

        // Capture 2: main-fluent-dark.png (Expanded multi-line note card + inline subtask bar)
        ApplySkinAndRefresh(SkinService.DefaultSkinId, AppThemeMode.Dark, useCustomAccent: true, "#3B9EFF", 0.94);
        mainWin.ExpandTaskForCapture(expandNoteTaskId);
        PumpLayout();
        mainWin.FitHeightNowForCapture();
        PumpLayout();
        var mainExpanded = CaptureWindow(mainWin, "In-place note expansion & 2-level hierarchy");

        mainWin.CollapseExpandedForCapture();
        mainWin.OpenInlineSubtaskForCapture(inlineSubParentId);
        PumpLayout();
        mainWin.FitHeightNowForCapture();
        PumpLayout();
        var mainInlineSub = CaptureWindow(mainWin, "Inline quick subtask bar & progress tracking");

        SaveComposite(
            Path.Combine(outputDir, "main-fluent-dark.png"),
            new[] { mainExpanded, mainInlineSub },
            columns: 2,
            isDarkBackdrop: true,
            title: "Today View — Hierarchy, Notes & Progress",
            subtitle: "Up to 2 subtask levels, color-coded cards, nagging alarms, and daily rollover",
            gap: 36,
            padX: 50,
            padY: 36);

        // Close inline bar for subsequent captures
        mainWin.CloseInlineSubtaskForCapture();
        mainWin.SelectTabForCapture(0);
        PumpLayout();

        // Capture 3: skins-craftbook-variants.png (Sakura, Mint Breeze, Lavender Cloud)
        ApplySkinAndRefresh(SkinService.SakuraCraftbookSkinId, AppThemeMode.Light, useCustomAccent: true, "#E86F92", 0.96);
        var sakuraCard = CaptureWindow(mainWin, "Sakura Craftbook");

        ApplySkinAndRefresh(SkinService.MintCraftbookSkinId, AppThemeMode.Light, useCustomAccent: true, "#2FA89B", 0.96);
        var mintCard = CaptureWindow(mainWin, "Mint Breeze Craftbook");

        ApplySkinAndRefresh(SkinService.LavenderCraftbookSkinId, AppThemeMode.Light, useCustomAccent: true, "#6E63D6", 0.96);
        var lavenderCard = CaptureWindow(mainWin, "Lavender Cloud Craftbook");

        SaveComposite(
            Path.Combine(outputDir, "skins-craftbook-variants.png"),
            new[] { sakuraCard, mintCard, lavenderCard },
            columns: 3,
            isDarkBackdrop: false,
            title: "Craftbook Skin Variants",
            subtitle: "Soft pastel themes inspired by cozy notebook UI palettes",
            gap: 32,
            padX: 44,
            padY: 36);

        // Capture 4: compact-and-popups.png (Compact Mode, Fluent 2 Calendar, Quick 10-Color Picker)
        ApplySkinAndRefresh(SkinService.DefaultSkinId, AppThemeMode.Dark, useCustomAccent: true, "#3B9EFF", 0.94);
        mainWin.SetCompactForCapture(true);
        PumpLayout();
        mainWin.FitHeightNowForCapture();
        PumpLayout();
        var compactCard = CaptureWindow(mainWin, "Compact mode (tasks only + toolbar)");
        mainWin.SetCompactForCapture(false);
        PumpLayout();

        var calendarCard = RenderCalendarPreview(today, "Header Fluent 2 Calendar");
        var colorPickerCard = RenderQuickColorPickerPreview("Quick 10-color card picker");

        SaveComposite(
            Path.Combine(outputDir, "compact-and-popups.png"),
            new[] { compactCard, calendarCard, colorPickerCard },
            columns: 3,
            isDarkBackdrop: true,
            title: "Compact Mode & Quick Popups",
            subtitle: "Tight bottom-hugged layout, date scheduling calendar, and instant color tags",
            gap: 34,
            padX: 44,
            padY: 36);

        // Capture 5: tabs-overview.png (Plan, Deferred, Archive)
        ApplySkinAndRefresh(SkinService.DefaultSkinId, AppThemeMode.Dark, useCustomAccent: true, "#3B9EFF", 0.94);
        mainWin.Height = 560;
        mainWin.SelectTabForCapture(1);
        PumpLayout();
        var planCard = CaptureWindow(mainWin, "Plan · Upcoming & Recurring Rules");

        mainWin.SelectTabForCapture(2);
        PumpLayout();
        var deferredCard = CaptureWindow(mainWin, "Deferred · Searchable Backlog");

        mainWin.SelectTabForCapture(3);
        PumpLayout();
        var archiveCard = CaptureWindow(mainWin, "Archive · Completed History");

        SaveComposite(
            Path.Combine(outputDir, "tabs-overview.png"),
            new[] { planCard, deferredCard, archiveCard },
            columns: 3,
            isDarkBackdrop: true,
            title: "Full Workflow Across Tabs",
            subtitle: "Schedule future dates, automate recurring checklists, defer tasks, and review history",
            gap: 30,
            padX: 44,
            padY: 36);

        // Capture 6: editor-and-alarm.png (Task Editor + Persistent Alarm Popup)
        ApplySkinAndRefresh(SkinService.DefaultSkinId, AppThemeMode.Dark, useCustomAccent: true, "#3B9EFF", 0.94);
        var sampleRecurringRule = enData.RecurrenceRules.First();
        var editorWin = new TaskEditorWindow(today, existingRule: sampleRecurringRule, focusReminder: true);
        editorWin.Left = -3200;
        editorWin.Top = -3200;
        editorWin.Show();
        PumpLayout();
        var editorCard = CaptureWindow(editorWin, "Task Editor · Recurrence & Nagging Alarm");
        editorWin.Close();

        var sampleReminder = new FiredReminder(
            Guid.NewGuid(),
            "Drink a glass of water & stretch shoulders",
            "Daily Health Routine",
            DateTime.UtcNow,
            MissedCount: 3,
            Mode: ReminderMode.Interval,
            IntervalMinutes: 15,
            SoundOverride: null,
            CustomSoundPathOverride: null,
            ColorHex: "#FB8C00");
        var alarmWin = new AlarmPopupWindow(sampleReminder, 0);
        alarmWin.Left = -3200;
        alarmWin.Top = -3200;
        alarmWin.Show();
        PumpLayout();
        var alarmCard = CaptureWindow(alarmWin, "Persistent Alarm Popup · Missed Alert Coalescing");
        alarmWin.Close();

        SaveComposite(
            Path.Combine(outputDir, "editor-and-alarm.png"),
            new[] { editorCard, alarmCard },
            columns: 2,
            isDarkBackdrop: true,
            title: "Task Editor & Persistent Alarm",
            subtitle: "Repeat every N minutes, pick custom sounds & colors, snooze or mark done right from the alert",
            gap: 40,
            padX: 52,
            padY: 36);

        // Capture 7: settings-all-tabs.png (2x2 of all 4 Settings tabs)
        ApplySkinAndRefresh(SkinService.DefaultSkinId, AppThemeMode.Dark, useCustomAccent: true, "#3B9EFF", 0.94);
        var settingsWin = new SettingsWindow(settings, storage, skinService, themeManager, soundPlayer, () => { }, _ => { });
        settingsWin.Left = -3200;
        settingsWin.Top = -3200;
        settingsWin.Show();
        PumpLayout();

        settingsWin.SelectTabForCapture(0);
        PumpLayout();
        var sSkins = CaptureWindow(settingsWin, "Skins & Background Image");

        settingsWin.SelectTabForCapture(1);
        PumpLayout();
        var sAppearance = CaptureWindow(settingsWin, "Appearance · Theme, Accent, Font & Ghost Mode");

        settingsWin.SelectTabForCapture(2);
        PumpLayout();
        var sWidget = CaptureWindow(settingsWin, "Widget · Language, Mode, Hotkey & Day Start");

        settingsWin.SelectTabForCapture(3);
        settingsWin.SetDataDirTextForCapture(@"C:\Users\Alex\AppData\Roaming\NagMe");
        PumpLayout();
        var sSound = CaptureWindow(settingsWin, "Sound & Data · Storage Folder & Backups");

        settingsWin.Close();

        SaveComposite(
            Path.Combine(outputDir, "settings-all-tabs.png"),
            new[] { sSkins, sAppearance, sWidget, sSound },
            columns: 2,
            isDarkBackdrop: true,
            title: "Settings — Full Customization",
            subtitle: "Skins, background images, custom fonts, 0% hover-reveal ghost mode, language selector & backups",
            gap: 28,
            padX: 44,
            padY: 34);

        // Capture 8: menus-fluent2.png (Task Context Menu + Color Submenu & Fluent 2 System Tray Menu + Window Mode / Quiet Mode)
        ApplySkinAndRefresh(SkinService.DefaultSkinId, AppThemeMode.Dark, useCustomAccent: true, "#3B9EFF", 0.94);
        var taskCtxCard = RenderTaskContextMenuPreview("Task Context Menu + Color Submenu");
        var trayMenuCard = RenderTrayMenuPreview("Fluent 2 System Tray Menu + Submenus");

        SaveComposite(
            Path.Combine(outputDir, "menus-fluent2.png"),
            new[] { taskCtxCard, trayMenuCard },
            columns: 2,
            isDarkBackdrop: true,
            title: "Fluent 2 Context & System Tray Menus",
            subtitle: "Consistent rounded menus, icons, checkmarks, and submenus across the entire app",
            gap: 44,
            padX: 52,
            padY: 36);

        // Capture 9: main-russian.png (Russian UI showcase for README.ru.md)
        var ruData = BuildRussianData(today);
        settings.Language = AppLanguage.Russian;
        LocalizationManager.Apply(AppLanguage.Russian);
        themeManager.Apply(settings, skinService.ResolveSkin(SkinService.DefaultSkinId));

        var ruMainWin = new MainWindow(storage, skinService, themeManager, soundPlayer, trayService, settings, ruData, isSmokeTest: true);
        ruMainWin.Left = -3200;
        ruMainWin.Top = -3200;
        ruMainWin.Show();
        PumpLayout();
        ruMainWin.FitHeightNowForCapture();
        PumpLayout();
        var ruFluent = CaptureWindow(ruMainWin, "Fluent 2 · Русский");

        settings.ActiveSkinId = SkinService.ParchmentCraftbookSkinId;
        settings.Theme = AppThemeMode.Light;
        settings.BackgroundOpacity = 0.96;
        themeManager.Apply(settings, skinService.ResolveSkin(SkinService.ParchmentCraftbookSkinId));
        ruMainWin.RefreshForCapture();
        PumpLayout();
        ruMainWin.FitHeightNowForCapture();
        PumpLayout();
        var ruParchment = CaptureWindow(ruMainWin, "Parchment Craftbook · Русский");

        SaveComposite(
            Path.Combine(outputDir, "main-russian.png"),
            new[] { ruFluent, ruParchment },
            columns: 2,
            isDarkBackdrop: true,
            title: "NagMe — Полная поддержка русского языка",
            subtitle: "Автоматическое определение региона или переключение языка прямо в настройках",
            gap: 36,
            padX: 52,
            padY: 36);

        ruMainWin.PrepareExit();
        mainWin.PrepareExit();
        LocalizationManager.Apply(AppLanguage.English);
    }

    private static AppDataStore BuildEnglishData(DateOnly today, out Guid expandNoteTaskId, out Guid inlineSubParentId)
    {
        var launchTask = new TaskItem
        {
            Title = "Ship NagMe v1.0 release on GitHub",
            Notes = "Double-check English/Russian localization, upload portable ZIP package, attach showcase screenshots, and verify unit tests pass on CI.",
            ColorTag = "#2962FF",
            IsPriority = true,
            IsExpanded = true,
            Status = TaskStatusKind.Active,
            CreatedLogicalDate = today,
            ScheduledDate = today,
            SortOrder = 0,
            Reminder = new ReminderConfig { IsEnabled = true, Mode = ReminderMode.AtTime, TimeOfDay = new(16, 0) },
            Subtasks = new()
            {
                new TaskItem
                {
                    Title = "Run full test suite & smoke test",
                    IsCompleted = true,
                    CompletedAtUtc = DateTime.UtcNow.AddMinutes(-25),
                    ScheduledDate = today,
                    SortOrder = 0
                },
                new TaskItem
                {
                    Title = "Polish bilingual README & gallery",
                    IsExpanded = true,
                    ScheduledDate = today,
                    SortOrder = 1,
                    Subtasks = new()
                    {
                        new TaskItem { Title = "Update feature highlights", IsCompleted = true, ScheduledDate = today, SortOrder = 0 },
                        new TaskItem { Title = "Attach hero skins screenshot", IsCompleted = false, ScheduledDate = today, SortOrder = 1 }
                    }
                }
            }
        };
        expandNoteTaskId = launchTask.Id;

        var healthTask = new TaskItem
        {
            Title = "Hydration & posture break",
            ColorTag = "#00C853",
            IsExpanded = false,
            Status = TaskStatusKind.Active,
            CreatedLogicalDate = today,
            ScheduledDate = today,
            SortOrder = 1,
            RecurrenceRuleId = Guid.NewGuid(),
            Reminder = new ReminderConfig { IsEnabled = true, Mode = ReminderMode.Interval, IntervalMinutes = 45 }
        };
        inlineSubParentId = healthTask.Id;

        var reviewTask = new TaskItem
        {
            Title = "Review pull requests & triage inbox",
            Notes = "Prioritize accessibility fixes and skin import PRs first. Reply to contributors with feedback before end of day.",
            ColorTag = "#FB8C00",
            Status = TaskStatusKind.Active,
            CreatedLogicalDate = today.AddDays(-2),
            ScheduledDate = today,
            SortOrder = 2,
            Reminder = new ReminderConfig { IsEnabled = true, Mode = ReminderMode.AtTimeThenInterval, TimeOfDay = new(14, 30), IntervalMinutes = 10 }
        };

        var doneTask = new TaskItem
        {
            Title = "Morning backup check",
            ColorTag = "#AA00FF",
            IsCompleted = true,
            CompletedAtUtc = DateTime.UtcNow.AddHours(-2),
            Status = TaskStatusKind.Active,
            CreatedLogicalDate = today,
            ScheduledDate = today,
            SortOrder = 3
        };

        var store = new AppDataStore
        {
            LastProcessedLogicalDate = today,
            Tasks = new()
            {
                launchTask,
                healthTask,
                reviewTask,
                doneTask,
                // Future scheduled tasks
                new TaskItem
                {
                    Title = "Dentist appointment",
                    Notes = "Downtown clinic, Suite 402 — bring insurance card.",
                    Status = TaskStatusKind.Active,
                    CreatedLogicalDate = today,
                    ScheduledDate = today.AddDays(1),
                    SortOrder = 0,
                    Reminder = new ReminderConfig { IsEnabled = true, Mode = ReminderMode.AtTime, TimeOfDay = new(10, 30) }
                },
                new TaskItem
                {
                    Title = "Renew domain & SSL certificate",
                    Status = TaskStatusKind.Active,
                    CreatedLogicalDate = today,
                    ScheduledDate = today.AddDays(1),
                    SortOrder = 1
                },
                new TaskItem
                {
                    Title = "Plan Q1 roadmap & milestones",
                    Status = TaskStatusKind.Active,
                    CreatedLogicalDate = today,
                    ScheduledDate = today.AddDays(5),
                    SortOrder = 0,
                    Reminder = new ReminderConfig { IsEnabled = true, Mode = ReminderMode.AtTime, TimeOfDay = new(9, 0) }
                },
                // Deferred tasks
                new TaskItem
                {
                    Title = "Organize mechanical keyboard keycaps",
                    Notes = "Sort PBT sets and label spare switches.",
                    Status = TaskStatusKind.Deferred,
                    CreatedLogicalDate = today.AddDays(-6),
                    ScheduledDate = today.AddDays(-6)
                },
                new TaskItem
                {
                    Title = "Design a custom retro-terminal JSON skin",
                    Status = TaskStatusKind.Deferred,
                    CreatedLogicalDate = today.AddDays(-3),
                    ScheduledDate = today.AddDays(-3)
                },
                new TaskItem
                {
                    Title = "Read Designing Data-Intensive Applications Ch. 7",
                    Status = TaskStatusKind.Deferred,
                    CreatedLogicalDate = today.AddDays(-10),
                    ScheduledDate = today.AddDays(-10)
                },
                // Archive tasks
                new TaskItem
                {
                    Title = "Update Windows 11 SDK & build tools",
                    Status = TaskStatusKind.Archived,
                    IsCompleted = true,
                    ArchivedLogicalDate = today.AddDays(-1),
                    CreatedLogicalDate = today.AddDays(-1),
                    ScheduledDate = today.AddDays(-1)
                },
                new TaskItem
                {
                    Title = "Replace custom bell app icon (7 DPI frames)",
                    Status = TaskStatusKind.Archived,
                    IsCompleted = true,
                    ArchivedLogicalDate = today.AddDays(-1),
                    CreatedLogicalDate = today.AddDays(-1),
                    ScheduledDate = today.AddDays(-1)
                },
                new TaskItem
                {
                    Title = "Export quarterly finance spreadsheet",
                    Status = TaskStatusKind.Archived,
                    IsCompleted = true,
                    ArchivedLogicalDate = today.AddDays(-3),
                    CreatedLogicalDate = today.AddDays(-3),
                    ScheduledDate = today.AddDays(-3)
                }
            },
            RecurrenceRules = new()
            {
                new RecurrenceRule
                {
                    Title = "Evening desk reset & inbox zero",
                    Notes = "Close open tabs, clear downloads, and pick top 3 priorities for tomorrow.",
                    ColorTag = "#2962FF",
                    IsPriority = true,
                    Pattern = RecurrencePattern.Weekly,
                    StartDate = today,
                    DaysOfWeek = new() { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday },
                    ReminderTemplate = new ReminderConfig { IsEnabled = true, Mode = ReminderMode.AtTimeThenInterval, TimeOfDay = new(18, 0), IntervalMinutes = 15, ColorHex = "#2962FF" },
                    Subtasks = new()
                    {
                        new SubtaskTemplate { Title = "Clear browser tabs & notes" },
                        new SubtaskTemplate
                        {
                            Title = "Plan tomorrow",
                            Subtasks = new() { new SubtaskTemplate { Title = "Mark top 3 priorities" } }
                        }
                    }
                },
                new RecurrenceRule
                {
                    Title = "Take vitamins & drink water",
                    Pattern = RecurrencePattern.Daily,
                    Interval = 1,
                    StartDate = today,
                    ReminderTemplate = new ReminderConfig { IsEnabled = true, Mode = ReminderMode.AtTime, TimeOfDay = new(9, 0) }
                },
                new RecurrenceRule
                {
                    Title = "Pay monthly cloud hosting invoice",
                    Pattern = RecurrencePattern.Monthly,
                    DayOfMonth = 15,
                    StartDate = today,
                    IsEnabled = true
                }
            }
        };

        return store;
    }

    private static AppDataStore BuildRussianData(DateOnly today)
    {
        var projectTask = new TaskItem
        {
            Title = "Опубликовать релиз NagMe v1.0",
            Notes = "Проверить оба языка, собрать архив и приложить свежие скриншоты.",
            ColorTag = "#2962FF",
            IsPriority = true,
            IsExpanded = true,
            Status = TaskStatusKind.Active,
            CreatedLogicalDate = today,
            ScheduledDate = today,
            SortOrder = 0,
            Reminder = new ReminderConfig { IsEnabled = true, Mode = ReminderMode.AtTime, TimeOfDay = new(16, 0) },
            Subtasks = new()
            {
                new TaskItem { Title = "Прогнать тесты и smoke-test", IsCompleted = true, ScheduledDate = today, SortOrder = 0 },
                new TaskItem
                {
                    Title = "Обновить README и галерею",
                    IsExpanded = true,
                    ScheduledDate = today,
                    SortOrder = 1,
                    Subtasks = new()
                    {
                        new TaskItem { Title = "Добавить скриншоты скинов", IsCompleted = false, ScheduledDate = today, SortOrder = 0 }
                    }
                }
            }
        };

        var healthTask = new TaskItem
        {
            Title = "Сделать перерыв и выпить воды",
            ColorTag = "#00C853",
            Status = TaskStatusKind.Active,
            CreatedLogicalDate = today,
            ScheduledDate = today,
            SortOrder = 1,
            RecurrenceRuleId = Guid.NewGuid(),
            Reminder = new ReminderConfig { IsEnabled = true, Mode = ReminderMode.Interval, IntervalMinutes = 45 }
        };

        var callTask = new TaskItem
        {
            Title = "Ответить на письма и проверить PR",
            ColorTag = "#FB8C00",
            Status = TaskStatusKind.Active,
            CreatedLogicalDate = today.AddDays(-1),
            ScheduledDate = today,
            SortOrder = 2,
            Reminder = new ReminderConfig { IsEnabled = true, Mode = ReminderMode.AtTimeThenInterval, TimeOfDay = new(14, 30), IntervalMinutes = 10 }
        };

        var doneTask = new TaskItem
        {
            Title = "Утренний бэкап проектов",
            ColorTag = "#AA00FF",
            IsCompleted = true,
            Status = TaskStatusKind.Active,
            CreatedLogicalDate = today,
            ScheduledDate = today,
            SortOrder = 3
        };

        return new AppDataStore
        {
            LastProcessedLogicalDate = today,
            Tasks = new() { projectTask, healthTask, callTask, doneTask }
        };
    }

    private static RenderedCard CaptureWindow(Window win, string? caption)
    {
        win.UpdateLayout();
        PumpLayout();

        var root = win.Content as FrameworkElement ?? win;
        var savedEffect = root.Effect;
        root.Effect = null;
        root.UpdateLayout();
        PumpLayout();

        try
        {
            double w = Math.Ceiling(root.ActualWidth > 0 ? root.ActualWidth : win.ActualWidth);
            double h = Math.Ceiling(root.ActualHeight > 0 ? root.ActualHeight : win.ActualHeight);
            if (w <= 0) w = win.Width;
            if (h <= 0) h = win.Height;

            var rtb = new RenderTargetBitmap(
                Math.Max(1, (int)Math.Ceiling(w * Scale)),
                Math.Max(1, (int)Math.Ceiling(h * Scale)),
                Dpi,
                Dpi,
                PixelFormats.Pbgra32);

            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                var vb = new VisualBrush(root)
                {
                    Stretch = Stretch.Fill,
                    Viewbox = new Rect(0, 0, w, h),
                    ViewboxUnits = BrushMappingMode.Absolute
                };
                dc.DrawRectangle(vb, null, new Rect(0, 0, w, h));
            }
            rtb.Render(dv);
            rtb.Freeze();

            return new RenderedCard(rtb, w, h, caption);
        }
        finally
        {
            root.Effect = savedEffect;
            root.UpdateLayout();
        }
    }

    private static RenderedCard CaptureElement(FrameworkElement element, string? caption)
    {
        var host = new Border
        {
            Background = MediaBrushes.Transparent,
            Padding = new Thickness(18),
            Child = element
        };
        TextOptions.SetTextRenderingMode(host, TextRenderingMode.Grayscale);
        host.Measure(new MediaSize(double.PositiveInfinity, double.PositiveInfinity));
        host.Arrange(new Rect(0, 0, host.DesiredSize.Width, host.DesiredSize.Height));
        host.UpdateLayout();

        double w = Math.Ceiling(host.DesiredSize.Width);
        double h = Math.Ceiling(host.DesiredSize.Height);

        var rtb = new RenderTargetBitmap(
            Math.Max(1, (int)Math.Ceiling(w * Scale)),
            Math.Max(1, (int)Math.Ceiling(h * Scale)),
            Dpi,
            Dpi,
            PixelFormats.Pbgra32);

        rtb.Render(host);
        rtb.Freeze();
        return new RenderedCard(rtb, w, h, caption);
    }

    private static RenderedCard RenderCalendarPreview(DateOnly today, string caption)
    {
        var cal = new System.Windows.Controls.Calendar
        {
            Language = XmlLanguage.GetLanguage(LocalizationCore.CurrentLanguageTag),
            DisplayDateStart = today.ToDateTime(TimeOnly.MinValue),
            DisplayDate = today.ToDateTime(TimeOnly.MinValue),
            SelectedDate = today.AddDays(3).ToDateTime(TimeOnly.MinValue)
        };
        cal.Resources = System.Windows.Application.Current.Resources;
        var host = new Border
        {
            Background = MediaBrushes.Transparent,
            Padding = new Thickness(4),
            Child = cal
        };
        return CaptureElement(host, caption);
    }

    private static RenderedCard RenderQuickColorPickerPreview(string caption)
    {
        var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 6 };
        string selectedHex = "#2962FF";
        foreach (var hex in MainWindow.InlineQuickColorsForCapture)
        {
            var c = ThemeManager.ParseHexColor(hex, MediaColors.Gray);
            bool selected = string.Equals(hex, selectedHex, StringComparison.OrdinalIgnoreCase);
            grid.Children.Add(new Border
            {
                Width = 28,
                Height = 28,
                Margin = new Thickness(4),
                CornerRadius = new CornerRadius(14),
                Background = new SolidColorBrush(c),
                BorderThickness = new Thickness(selected ? 2.5 : 1),
                BorderBrush = selected
                    ? (MediaBrush)System.Windows.Application.Current.FindResource("TextPrimaryBrush")
                    : (MediaBrush)System.Windows.Application.Current.FindResource("BorderSubtleBrush")
            });
        }

        grid.Children.Add(new Border
        {
            Width = 28,
            Height = 28,
            Margin = new Thickness(4),
            CornerRadius = new CornerRadius(14),
            Background = MediaBrushes.Transparent,
            BorderThickness = new Thickness(1),
            BorderBrush = (MediaBrush)System.Windows.Application.Current.FindResource("BorderStrongBrush"),
            Child = new TextBlock
            {
                Text = "×",
                FontSize = 15,
                Foreground = (MediaBrush)System.Windows.Application.Current.FindResource("TextSecondaryBrush"),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, -1, 0, 0)
            }
        });

        var border = new Border
        {
            Background = (MediaBrush)System.Windows.Application.Current.FindResource("DialogBgBrush"),
            BorderBrush = (MediaBrush)System.Windows.Application.Current.FindResource("BorderStrongBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(10, 9, 10, 9),
            Child = grid
        };
        return CaptureElement(border, caption);
    }

    private static RenderedCard RenderTaskContextMenuPreview(string caption)
    {
        var mainMenu = BuildFluentMenuPanel(new (string Label, string? Glyph, bool IsChecked, bool HasSubmenu, bool IsDanger, bool IsSeparator, string? SwatchHex, bool IsHighlighted)[]
        {
            (LocalizationManager.Get("Str_Ctx_AddSubtask"), null, false, false, false, false, null, false),
            (LocalizationManager.Get("Str_Ctx_Reminder"), null, false, false, false, false, null, false),
            (LocalizationManager.Get("Str_Ctx_Edit"), null, false, false, false, false, null, false),
            (LocalizationManager.Get("Str_Ctx_ColorMenu"), null, false, true, false, false, null, true),
            ("", null, false, false, false, true, null, false),
            (LocalizationManager.Get("Str_Ctx_Tomorrow"), null, false, false, false, false, null, false),
            (LocalizationManager.Get("Str_Ctx_Defer"), null, false, false, false, false, null, false),
            (LocalizationManager.Get("Str_Ctx_Priority"), null, false, false, false, false, null, false),
            ("", null, false, false, false, true, null, false),
            (LocalizationManager.Get("Str_Ctx_Delete"), null, false, false, true, false, null, false)
        });

        var colorRows = new List<(string, string?, bool, bool, bool, bool, string?, bool)>();
        foreach (var (nameKey, hex) in MainWindow.QuickColorOptionsForCapture)
        {
            colorRows.Add((MainWindow.GetQuickColorNameForCapture(nameKey), null, false, false, false, false, hex, hex == "#2962FF"));
        }
        colorRows.Add(("", null, false, false, false, true, null, false));
        colorRows.Add((LocalizationManager.Get("Str_Ctx_CustomColor"), null, false, false, false, false, null, false));

        var subMenu = BuildFluentMenuPanel(colorRows);

        var canvas = new Canvas { Width = 385, Height = 445 };
        Canvas.SetLeft(mainMenu, 4);
        Canvas.SetTop(mainMenu, 14);
        Canvas.SetLeft(subMenu, 190);
        Canvas.SetTop(subMenu, 14);
        canvas.Children.Add(mainMenu);
        canvas.Children.Add(subMenu);

        return CaptureElement(canvas, caption);
    }

    private static RenderedCard RenderTrayMenuPreview(string caption)
    {
        var mainMenu = BuildFluentMenuPanel(new (string Label, string? Glyph, bool IsChecked, bool HasSubmenu, bool IsDanger, bool IsSeparator, string? SwatchHex, bool IsHighlighted)[]
        {
            (LocalizationManager.Get("Str_Tray_ShowHide"), "\uE8A7", false, false, false, false, null, false),
            (LocalizationManager.Get("Str_Tray_Compact"), "\uE921", false, false, false, false, null, false),
            (LocalizationManager.Get("Str_Tray_Ghost"), "\uED1A", false, false, false, false, null, false),
            ("", null, false, false, false, true, null, false),
            (LocalizationManager.Get("Str_Tray_WindowMode"), "\uE7F4", false, true, false, false, null, false),
            (LocalizationManager.Get("Str_Tray_AlwaysOnTop"), "\uE718", true, false, false, false, null, false),
            (LocalizationManager.Get("Str_Tray_LockPosition"), "\uE72E", false, false, false, false, null, false),
            ("", null, false, false, false, true, null, false),
            (LocalizationManager.Get("Str_Tray_QuietMode"), "\uEA8F", false, true, false, false, null, true),
            (LocalizationManager.Get("Str_Tray_Settings"), "\uE713", false, false, false, false, null, false),
            ("", null, false, false, false, true, null, false),
            (LocalizationManager.Get("Str_Tray_Exit"), "\uE7E8", false, false, true, false, null, false)
        });

        var quietSub = BuildFluentMenuPanel(new (string Label, string? Glyph, bool IsChecked, bool HasSubmenu, bool IsDanger, bool IsSeparator, string? SwatchHex, bool IsHighlighted)[]
        {
            (LocalizationManager.Get("Str_Tray_QuietOff"), null, true, false, false, false, null, false),
            ("", null, false, false, false, true, null, false),
            (LocalizationManager.Get("Str_Quiet_30m"), null, false, false, false, false, null, false),
            (LocalizationManager.Get("Str_Quiet_1h"), null, false, false, false, false, null, true),
            (LocalizationManager.Get("Str_Quiet_2h"), null, false, false, false, false, null, false),
            (LocalizationManager.Get("Str_Quiet_UntilOff"), null, false, false, false, false, null, false)
        });

        var canvas = new Canvas { Width = 445, Height = 445 };
        Canvas.SetLeft(mainMenu, 4);
        Canvas.SetTop(mainMenu, 14);
        Canvas.SetLeft(quietSub, 266);
        Canvas.SetTop(quietSub, 178);
        canvas.Children.Add(mainMenu);
        canvas.Children.Add(quietSub);

        return CaptureElement(canvas, caption);
    }

    private static Border BuildFluentMenuPanel(
        IReadOnlyList<(string Label, string? Glyph, bool IsChecked, bool HasSubmenu, bool IsDanger, bool IsSeparator, string? SwatchHex, bool IsHighlighted)> rows)
    {
        var app = System.Windows.Application.Current;
        var appFont = (MediaFontFamily)app.FindResource("AppFont");
        var iconFont = (MediaFontFamily)app.FindResource("IconFont");
        var textPrimary = (MediaBrush)app.FindResource("TextPrimaryBrush");
        var textSecondary = (MediaBrush)app.FindResource("TextSecondaryBrush");
        var accent = (MediaBrush)app.FindResource("AccentBrush");
        var danger = (MediaBrush)app.FindResource("DangerBrush");
        var hover = (MediaBrush)app.FindResource("CardHoverBrush");
        var subtleBorder = (MediaBrush)app.FindResource("BorderSubtleBrush");

        var stack = new StackPanel { MinWidth = 158 };
        foreach (var row in rows)
        {
            if (row.IsSeparator)
            {
                stack.Children.Add(new Border
                {
                    Height = 1,
                    Margin = new Thickness(8, 4, 8, 4),
                    Background = subtleBorder
                });
                continue;
            }

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            if (row.IsChecked)
            {
                var check = new TextBlock
                {
                    Text = "\uE73E",
                    FontFamily = iconFont,
                    FontSize = 11,
                    FontWeight = FontWeights.Bold,
                    Foreground = accent,
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                Grid.SetColumn(check, 0);
                grid.Children.Add(check);
            }
            else if (!string.IsNullOrEmpty(row.SwatchHex))
            {
                var swatch = new Border
                {
                    Width = 12,
                    Height = 12,
                    CornerRadius = new CornerRadius(6),
                    Background = new SolidColorBrush(ThemeManager.ParseHexColor(row.SwatchHex, MediaColors.Gray)),
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                Grid.SetColumn(swatch, 0);
                grid.Children.Add(swatch);
            }
            else if (!string.IsNullOrEmpty(row.Glyph))
            {
                var glyph = new TextBlock
                {
                    Text = row.Glyph,
                    FontFamily = iconFont,
                    FontSize = 12.5,
                    Foreground = row.IsDanger ? danger : textSecondary,
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                Grid.SetColumn(glyph, 0);
                grid.Children.Add(glyph);
            }

            var text = new TextBlock
            {
                Text = row.Label,
                FontFamily = appFont,
                FontSize = 12.2,
                Foreground = textPrimary,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(2, 0, 12, 0)
            };
            Grid.SetColumn(text, 1);
            grid.Children.Add(text);

            if (row.HasSubmenu)
            {
                var arrow = new TextBlock
                {
                    Text = "\uE76C",
                    FontFamily = iconFont,
                    FontSize = 9.5,
                    Foreground = textSecondary,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(arrow, 2);
                grid.Children.Add(arrow);
            }

            stack.Children.Add(new Border
            {
                Background = row.IsHighlighted ? hover : MediaBrushes.Transparent,
                CornerRadius = new CornerRadius(6),
                Margin = new Thickness(2, 1, 2, 1),
                Padding = new Thickness(8, 5, 8, 5),
                Child = grid
            });
        }

        return new Border
        {
            Background = (MediaBrush)app.FindResource("DialogBgBrush"),
            BorderBrush = (MediaBrush)app.FindResource("BorderStrongBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(4),
            Margin = new Thickness(8),
            Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 4, Opacity = 0.42, Color = MediaColors.Black },
            Child = stack
        };
    }

    private static void SaveComposite(
        string filePath,
        IReadOnlyList<RenderedCard> cards,
        int columns,
        bool isDarkBackdrop,
        string title,
        string subtitle,
        double gap = 32,
        double padX = 44,
        double padY = 36)
    {
        var backdropBrush = isDarkBackdrop
            ? new LinearGradientBrush(
                new GradientStopCollection
                {
                    new(MediaColor.FromRgb(0x0E, 0x13, 0x1D), 0.0),
                    new(MediaColor.FromRgb(0x16, 0x1F, 0x30), 0.55),
                    new(MediaColor.FromRgb(0x1E, 0x26, 0x3A), 1.0)
                },
                new MediaPoint(0, 0),
                new MediaPoint(1, 1))
            : new LinearGradientBrush(
                new GradientStopCollection
                {
                    new(MediaColor.FromRgb(0xF6, 0xF1, 0xE7), 0.0),
                    new(MediaColor.FromRgb(0xE8, 0xEE, 0xF0), 0.55),
                    new(MediaColor.FromRgb(0xED, 0xE5, 0xF0), 1.0)
                },
                new MediaPoint(0, 0),
                new MediaPoint(1, 1));

        var titleBrush = new SolidColorBrush(isDarkBackdrop ? MediaColor.FromRgb(0xF5, 0xF7, 0xFA) : MediaColor.FromRgb(0x28, 0x2A, 0x36));
        var subBrush = new SolidColorBrush(isDarkBackdrop ? MediaColor.FromRgb(0x9E, 0xAA, 0xBD) : MediaColor.FromRgb(0x5E, 0x62, 0x73));
        var captionBrush = new SolidColorBrush(isDarkBackdrop ? MediaColor.FromRgb(0xC2, 0xCB, 0xDA) : MediaColor.FromRgb(0x45, 0x48, 0x57));

        var outerStack = new StackPanel();

        // Title block
        outerStack.Children.Add(new TextBlock
        {
            Text = title,
            FontFamily = new MediaFontFamily("Segoe UI Variable Display, Segoe UI"),
            FontSize = 24,
            FontWeight = FontWeights.SemiBold,
            Foreground = titleBrush,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 5)
        });
        outerStack.Children.Add(new TextBlock
        {
            Text = subtitle,
            FontFamily = new MediaFontFamily("Segoe UI Variable Text, Segoe UI"),
            FontSize = 13.5,
            Foreground = subBrush,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 26)
        });

        // Rows of cards
        int rowsCount = (int)Math.Ceiling(cards.Count / (double)columns);
        for (int r = 0; r < rowsCount; r++)
        {
            var rowPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 0, 0, r < rowsCount - 1 ? gap : 0)
            };

            for (int c = 0; c < columns; c++)
            {
                int idx = r * columns + c;
                if (idx >= cards.Count) break;
                var card = cards[idx];

                var cardStack = new StackPanel
                {
                    Margin = new Thickness(c > 0 ? gap : 0, 0, 0, 0),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };

                var imgBorder = new Border
                {
                    Effect = new DropShadowEffect
                    {
                        BlurRadius = 28,
                        ShadowDepth = 10,
                        Opacity = isDarkBackdrop ? 0.55 : 0.24,
                        Color = MediaColors.Black
                    },
                    Child = new System.Windows.Controls.Image
                    {
                        Source = card.Bitmap,
                        Width = card.LogicalWidth,
                        Height = card.LogicalHeight,
                        Stretch = Stretch.Uniform
                    }
                };
                cardStack.Children.Add(imgBorder);

                if (!string.IsNullOrWhiteSpace(card.Caption))
                {
                    cardStack.Children.Add(new TextBlock
                    {
                        Text = card.Caption,
                        FontFamily = new MediaFontFamily("Segoe UI Variable Text, Segoe UI"),
                        FontSize = 12,
                        FontWeight = FontWeights.Medium,
                        Foreground = captionBrush,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        Margin = new Thickness(0, 12, 0, 0)
                    });
                }

                rowPanel.Children.Add(cardStack);
            }

            outerStack.Children.Add(rowPanel);
        }

        var root = new Border
        {
            Background = backdropBrush,
            Padding = new Thickness(padX, padY, padX, padY),
            Child = outerStack
        };
        TextOptions.SetTextRenderingMode(root, TextRenderingMode.Grayscale);
        TextOptions.SetTextFormattingMode(root, TextFormattingMode.Ideal);

        root.Measure(new MediaSize(double.PositiveInfinity, double.PositiveInfinity));
        root.Arrange(new Rect(0, 0, root.DesiredSize.Width, root.DesiredSize.Height));
        root.UpdateLayout();

        int pxW = Math.Max(1, (int)Math.Ceiling(root.DesiredSize.Width * Scale));
        int pxH = Math.Max(1, (int)Math.Ceiling(root.DesiredSize.Height * Scale));

        var rtb = new RenderTargetBitmap(pxW, pxH, Dpi, Dpi, PixelFormats.Pbgra32);
        rtb.Render(root);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(rtb));
        using var fs = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None);
        encoder.Save(fs);
    }

    private static void PumpLayout()
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher == null) return;
        dispatcher.Invoke(() => { }, DispatcherPriority.Render);
        dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
        dispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
    }
}
