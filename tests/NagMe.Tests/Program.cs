using NagMe.Core.Models;
using NagMe.Core.Services;

int passed = 0;
int failed = 0;

void Test(string name, Action body)
{
    try
    {
        body();
        Console.WriteLine($"[PASS] {name}");
        passed++;
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[FAIL] {name}: {ex.Message}");
        failed++;
    }
}

void Assert(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

// 1. Hierarchy depth limit (max 2 subtask levels below root)
Test("Hierarchy enforces max 2 subtask levels", () =>
{
    var roots = new List<TaskItem>();
    var root = new TaskItem { Title = "Root", CreatedLogicalDate = new(2026, 12, 30), ScheduledDate = new(2026, 12, 30) };
    roots.Add(root);

    var level1 = new TaskItem { Title = "L1" };
    var level2 = new TaskItem { Title = "L2" };
    var level3 = new TaskItem { Title = "L3" };

    Assert(TaskTreeService.TryAddSubtask(roots, root.Id, level1), "Level 1 should succeed");
    Assert(TaskTreeService.TryAddSubtask(roots, level1.Id, level2), "Level 2 should succeed");
    Assert(!TaskTreeService.TryAddSubtask(roots, level2.Id, level3), "Level 3 must be rejected");
    Assert(level2.Subtasks.Count == 0, "Level 2 subtasks must remain empty");

    // Reparenting a node with children that would exceed max depth must fail
    var otherRoot = new TaskItem { Title = "OtherRoot" };
    var otherChild = new TaskItem { Title = "OtherChild" };
    otherRoot.Subtasks.Add(otherChild);
    roots.Add(otherRoot);

    Assert(!TaskTreeService.TryMoveTask(roots, otherRoot.Id, level1.Id, 0),
        "Moving height-1 subtree under depth-1 parent must be rejected");
    Assert(roots.Any(r => r.Id == otherRoot.Id), "OtherRoot must remain at root");
});

// 2. Completion propagation & in-place persistence
Test("Completion propagates down/up and stays active during same day", () =>
{
    var now = new DateTime(2026, 12, 30, 12, 0, 0, DateTimeKind.Utc);
    var root = new TaskItem { Title = "Project", Status = TaskStatusKind.Active, CreatedLogicalDate = new(2026, 12, 30), ScheduledDate = new(2026, 12, 30) };
    var c1 = new TaskItem { Title = "Step 1", Reminder = new ReminderConfig { IsEnabled = true, Mode = ReminderMode.Interval, IntervalMinutes = 10 } };
    var c2 = new TaskItem { Title = "Step 2" };
    var roots = new List<TaskItem> { root };
    TaskTreeService.TryAddSubtask(roots, root.Id, c1);
    TaskTreeService.TryAddSubtask(roots, root.Id, c2);

    TaskTreeService.SetCompleted(roots, c1.Id, true, now);
    Assert(!root.IsCompleted, "Parent should stay uncompleted while c2 is pending");
    Assert(!c1.Reminder.IsEnabled, "Completing subtask must disable its reminder");
    Assert(TaskTreeService.GetSubtaskProgress(root) == (1, 2), "Progress should be 1/2");

    TaskTreeService.SetCompleted(roots, c2.Id, true, now);
    Assert(root.IsCompleted, "Parent should auto-complete when all subtasks complete");
    Assert(root.Status == TaskStatusKind.Active, "Completed task must remain Active (strikethrough in place)");

    TaskTreeService.SetCompleted(roots, c1.Id, false, now);
    Assert(!root.IsCompleted, "Unchecking a subtask must reopen parent");

    TaskTreeService.SetCompleted(roots, root.Id, true, now);
    Assert(c1.IsCompleted && c2.IsCompleted, "Completing parent must complete all subtasks");
});

// 3. Custom DayStartHour & Rollover
Test("Custom DayStartHour delays rollover until configured hour", () =>
{
    var settings = new AppSettings { DayStartHour = 4 };
    var store = new AppDataStore { LastProcessedLogicalDate = new(2026, 12, 30) };

    var completedTask = new TaskItem
    {
        Title = "Done yesterday",
        Status = TaskStatusKind.Active,
        IsCompleted = true,
        CompletedAtUtc = new DateTime(2026, 12, 30, 18, 0, 0, DateTimeKind.Utc),
        CreatedLogicalDate = new(2026, 12, 30),
        ScheduledDate = new(2026, 12, 30)
    };
    var pendingTask = new TaskItem
    {
        Title = "Carryover",
        Status = TaskStatusKind.Active,
        CreatedLogicalDate = new(2026, 12, 30),
        ScheduledDate = new(2026, 12, 30),
        Subtasks = new List<TaskItem>
        {
            new() { Title = "Sub A", IsCompleted = true },
            new() { Title = "Sub B", IsCompleted = false }
        }
    };
    store.Tasks.Add(completedTask);
    store.Tasks.Add(pendingTask);

    // 02:30 on Dec 31 with DayStartHour=4 is still logical Dec 30
    var beforeRolloverLocal = new DateTime(2026, 12, 31, 2, 30, 0, DateTimeKind.Local);
    Assert(DayRolloverService.GetLogicalDate(beforeRolloverLocal, 4) == new DateOnly(2026, 12, 30),
        "02:30 should still be Dec 30");
    bool changedBefore = DayRolloverService.ProcessDayRollover(store, settings, beforeRolloverLocal, beforeRolloverLocal.ToUniversalTime());
    Assert(!changedBefore, "No rollover should occur before 04:00");
    Assert(completedTask.Status == TaskStatusKind.Active, "Completed task must stay active before 04:00");

    // 04:01 on Dec 31 triggers rollover to Dec 31
    var afterRolloverLocal = new DateTime(2026, 12, 31, 4, 1, 0, DateTimeKind.Local);
    bool changedAfter = DayRolloverService.ProcessDayRollover(store, settings, afterRolloverLocal, afterRolloverLocal.ToUniversalTime());
    Assert(changedAfter, "Rollover must occur at 04:01");
    Assert(completedTask.Status == TaskStatusKind.Archived, "Completed task must move to Archived");
    Assert(completedTask.ArchivedLogicalDate == new DateOnly(2026, 12, 30), "Archived date should be Dec 30");
    Assert(pendingTask.Status == TaskStatusKind.Active, "Uncompleted normal task stays Active");
    Assert(DayRolloverService.GetCarryoverDays(pendingTask, new(2026, 12, 31)) == 1, "Carryover age should be 1 day");
    Assert(pendingTask.Subtasks[0].IsCompleted && !pendingTask.Subtasks[1].IsCompleted,
        "Subtask progress must be preserved on normal carryover tasks");
});

// 4. Recurrence patterns: Daily, Weekly, Monthly (clamp 31), Yearly (clamp Feb 29)
Test("Recurrence patterns match Daily, Weekly, Monthly, Yearly accurately", () =>
{
    var daily2 = new RecurrenceRule { Pattern = RecurrencePattern.Daily, Interval = 2, StartDate = new(2026, 1, 1) };
    Assert(daily2.MatchesDate(new(2026, 1, 1)), "Day 0 matches");
    Assert(!daily2.MatchesDate(new(2026, 1, 2)), "Day 1 skipped");
    Assert(daily2.MatchesDate(new(2026, 1, 3)), "Day 2 matches");

    var weekly = new RecurrenceRule
    {
        Pattern = RecurrencePattern.Weekly,
        StartDate = new(2026, 12, 1),
        DaysOfWeek = new() { DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday }
    };
    Assert(weekly.MatchesDate(new(2026, 12, 30)), "Wed Dec 30 matches");
    Assert(!weekly.MatchesDate(new(2026, 12, 31)), "Thu Dec 31 skipped");

    var monthly31 = new RecurrenceRule { Pattern = RecurrencePattern.Monthly, DayOfMonth = 31, StartDate = new(2026, 1, 1) };
    Assert(monthly31.MatchesDate(new(2026, 2, 28)), "Feb 2026 clamps 31 -> 28");
    Assert(monthly31.MatchesDate(new(2028, 2, 29)), "Feb 2028 leap year clamps 31 -> 29");
    Assert(!monthly31.MatchesDate(new(2026, 3, 28)), "Mar 28 does not match 31");
    Assert(monthly31.MatchesDate(new(2026, 3, 31)), "Mar 31 matches");

    var yearlyLeap = new RecurrenceRule { Pattern = RecurrencePattern.Yearly, MonthOfYear = 2, DayOfMonth = 29, StartDate = new(2024, 1, 1) };
    Assert(yearlyLeap.MatchesDate(new(2026, 2, 28)), "Non-leap year clamps Feb 29 -> Feb 28");
    Assert(yearlyLeap.MatchesDate(new(2028, 2, 29)), "Leap year matches Feb 29");
    Assert(!yearlyLeap.MatchesDate(new(2026, 3, 1)), "Mar 1 does not match");
});

// 5. No duplicate recurring instances under both rollover policies + subtask reset
Test("Recurring rollover avoids duplicates and resets subtasks on Replace", () =>
{
    var rule = new RecurrenceRule
    {
        Title = "Vitamins",
        Pattern = RecurrencePattern.Daily,
        StartDate = new(2026, 12, 1),
        Subtasks = new()
        {
            new SubtaskTemplate
            {
                Title = "Morning pack",
                Subtasks = new() { new SubtaskTemplate { Title = "Vitamin D" } }
            }
        }
    };

    // Policy A: ReplaceWithoutDuplicate
    var settingsReplace = new AppSettings { RecurringRolloverPolicy = UncompletedRecurringPolicy.ReplaceWithoutDuplicate };
    var storeA = new AppDataStore
    {
        LastProcessedLogicalDate = new(2026, 12, 29),
        RecurrenceRules = new() { rule }
    };
    var day1 = new DateTime(2026, 12, 30, 9, 0, 0, DateTimeKind.Local);
    DayRolloverService.ProcessDayRollover(storeA, settingsReplace, day1, day1.ToUniversalTime());
    Assert(storeA.Tasks.Count == 1, "Day 1 creates 1 recurring task");
    storeA.Tasks[0].Subtasks[0].IsCompleted = true;

    // Re-running on same day must not duplicate
    DayRolloverService.ProcessDayRollover(storeA, settingsReplace, day1.AddHours(2), day1.AddHours(2).ToUniversalTime());
    Assert(storeA.Tasks.Count == 1, "Re-running same day creates no duplicate");

    // Next day replaces uncompleted instance with fresh unchecked subtasks
    var day2 = new DateTime(2026, 12, 31, 9, 0, 0, DateTimeKind.Local);
    DayRolloverService.ProcessDayRollover(storeA, settingsReplace, day2, day2.ToUniversalTime());
    Assert(storeA.Tasks.Count == 1, "Replace policy keeps exactly 1 task");
    Assert(!storeA.Tasks[0].Subtasks[0].IsCompleted, "Subtasks must reset on fresh recurring instance");
    Assert(storeA.Tasks[0].Subtasks[0].Subtasks.Count == 1, "Nested level-2 subtask template must clone");

    // Policy B: KeepOverdueNoDuplicate
    var ruleB = new RecurrenceRule { Title = "Standup", Pattern = RecurrencePattern.Daily, StartDate = new(2026, 12, 1) };
    var settingsKeep = new AppSettings { RecurringRolloverPolicy = UncompletedRecurringPolicy.KeepOverdueNoDuplicate };
    var storeB = new AppDataStore
    {
        LastProcessedLogicalDate = new(2026, 12, 29),
        RecurrenceRules = new() { ruleB }
    };
    DayRolloverService.ProcessDayRollover(storeB, settingsKeep, day1, day1.ToUniversalTime());
    var originalId = storeB.Tasks[0].Id;
    DayRolloverService.ProcessDayRollover(storeB, settingsKeep, day2, day2.ToUniversalTime());
    Assert(storeB.Tasks.Count == 1, "KeepOverdue policy keeps exactly 1 task");
    Assert(storeB.Tasks[0].Id == originalId, "KeepOverdue policy preserves original uncompleted task");
});

// 6. Reminder engine: AtTime, Interval, AtTimeThenInterval, Coalescing, Snooze, Quiet Mode, Subtask breadcrumb
Test("Reminder engine handles AtTime, Interval, Coalescing, Snooze, QuietMode, and Subtasks", () =>
{
    var settings = new AppSettings();
    var localNow = new DateTime(2026, 12, 30, 10, 0, 0, DateTimeKind.Local);
    var utcNow = new DateTime(2026, 12, 30, 7, 0, 0, DateTimeKind.Utc);
    var today = DateOnly.FromDateTime(localNow);

    // AtTime fires once and disables
    var atTimeTask = new TaskItem
    {
        Title = "Call doctor",
        ScheduledDate = today,
        CreatedLogicalDate = today,
        Reminder = new ReminderConfig { IsEnabled = true, Mode = ReminderMode.AtTime, TimeOfDay = new(10, 0) }
    };
    ReminderEngine.ArmReminder(atTimeTask.Reminder, today, localNow, utcNow);

    // Interval overdue by 45 min with 10 min interval -> coalesced into 1 notification with MissedCount >= 4
    var intervalTask = new TaskItem
    {
        Title = "Drink water",
        ScheduledDate = today,
        CreatedLogicalDate = today,
        Reminder = new ReminderConfig { IsEnabled = true, Mode = ReminderMode.Interval, IntervalMinutes = 10, NextTriggerUtc = utcNow.AddMinutes(-45) }
    };

    // Subtask with AtTimeThenInterval
    var parent = new TaskItem
    {
        Title = "Deploy Release",
        ScheduledDate = today,
        CreatedLogicalDate = today,
        Subtasks = new()
        {
            new TaskItem
            {
                Title = "Run migrations",
                Reminder = new ReminderConfig { IsEnabled = true, Mode = ReminderMode.AtTimeThenInterval, TimeOfDay = new(10, 0), IntervalMinutes = 5 }
            }
        }
    };
    ReminderEngine.ArmReminder(parent.Subtasks[0].Reminder, today, localNow, utcNow);

    var store = new AppDataStore { Tasks = new() { atTimeTask, intervalTask, parent } };

    // Quiet mode blocks all reminders
    settings.QuietModeEnabled = true;
    settings.QuietModeUntilUtc = utcNow.AddMinutes(30);
    Assert(ReminderEngine.EvaluateDueReminders(store, settings, localNow, utcNow).Count == 0,
        "Quiet mode must suppress reminders");

    // Advance past quiet expiration
    settings.QuietModeUntilUtc = utcNow.AddMinutes(-1);
    var fired = ReminderEngine.EvaluateDueReminders(store, settings, localNow, utcNow);
    Assert(!settings.QuietModeEnabled, "Expired quiet mode must auto-clear");
    Assert(fired.Count == 3, $"Expected 3 fired reminders, got {fired.Count}");
    Assert(!atTimeTask.Reminder.IsEnabled, "AtTime reminder disables after firing");

    var waterAlert = fired.First(f => f.TaskId == intervalTask.Id);
    Assert(waterAlert.MissedCount >= 4, $"Expected MissedCount >= 4, got {waterAlert.MissedCount}");
    Assert(intervalTask.Reminder.NextTriggerUtc > utcNow, "Interval reminder must reschedule into future");

    var subAlert = fired.First(f => f.TaskId == parent.Subtasks[0].Id);
    Assert(subAlert.ParentPath == "Deploy Release", $"Expected breadcrumb 'Deploy Release', got '{subAlert.ParentPath}'");
    Assert(parent.Subtasks[0].Reminder.NextTriggerUtc == utcNow.AddMinutes(5), "AtTimeThenInterval must reschedule every 5m");

    // Snooze delays firing by 10m
    ReminderEngine.Snooze(parent.Subtasks[0], 10, utcNow);
    Assert(ReminderEngine.EvaluateDueReminders(store, settings, localNow.AddMinutes(6), utcNow.AddMinutes(6)).Count == 0,
        "Snoozed reminder must not fire early");
    var afterSnooze = ReminderEngine.EvaluateDueReminders(store, settings, localNow.AddMinutes(11), utcNow.AddMinutes(11));
    Assert(afterSnooze.Any(f => f.TaskId == parent.Subtasks[0].Id), "Snoozed reminder must fire after 10m");
});

// 7. Future-dated tasks & Storage & Backup & Directory Migration
Test("Storage saves/reloads atomically, migrates directory, and round-trips backup", () =>
{
    var rootTmp = Path.Combine(Path.GetTempPath(), $"NagMe-test-{Guid.NewGuid():N}");
    var dir1 = Path.Combine(rootTmp, "dir1");
    var dir2 = Path.Combine(rootTmp, "dir2");
    var bootstrap = Path.Combine(rootTmp, "bootstrap.json");
    var backupFile = Path.Combine(rootTmp, "backup.json");

    try
    {
        var storage = new StorageService(dir1, bootstrap);
        var data = new AppDataStore
        {
            LastProcessedLogicalDate = new(2026, 12, 30),
            Tasks = new()
            {
                new TaskItem
                {
                    Title = "Сохранить данные",
                    ColorTag = "#0078D4",
                    IsPriority = true,
                    ScheduledDate = new(2026, 12, 30),
                    CreatedLogicalDate = new(2026, 12, 28),
                    Subtasks = new() { new TaskItem { Title = "Подзадача 1" } }
                }
            },
            RecurrenceRules = new()
            {
                new RecurrenceRule { Title = "Ежемесячный отчёт", Pattern = RecurrencePattern.Monthly, DayOfMonth = 15 }
            }
        };
        var settings = new AppSettings { BackgroundOpacity = 0.65, DisableTransparency = true, GhostHoverMode = true, GhostIdleOpacity = -0.10, MaxVisibleTasks = 150, DayStartHour = 4, AccentColorHex = "#E74856" };
        Assert(Math.Abs(settings.GhostIdleOpacity - 0.0) < 0.001, "GhostIdleOpacity must clamp <0.0 to 0.0");
        settings.GhostIdleOpacity = 0.90;
        Assert(Math.Abs(settings.GhostIdleOpacity - 0.60) < 0.001, "GhostIdleOpacity must clamp >0.60 to 0.60");
        settings.GhostIdleOpacity = 0.12;
        Assert(settings.MaxVisibleTasks == 99, "MaxVisibleTasks must clamp >99 to 99");
        settings.MaxVisibleTasks = 0;
        Assert(settings.MaxVisibleTasks == 1, "MaxVisibleTasks must clamp <1 to 1");
        settings.MaxVisibleTasks = 12;
        Assert(settings.Clone().DisableTransparency, "DisableTransparency must clone");
        Assert(settings.Clone().GhostHoverMode, "GhostHoverMode must clone");
        Assert(Math.Abs(settings.Clone().GhostIdleOpacity - 0.12) < 0.001, "GhostIdleOpacity must clone");
        Assert(settings.Clone().MaxVisibleTasks == 12, "MaxVisibleTasks must clone");

        storage.SaveData(data);
        storage.SaveSettings(settings);

        var loadedData = storage.LoadData();
        var loadedSettings = storage.LoadSettings();
        Assert(loadedData.Tasks.Count == 1 && loadedData.Tasks[0].Subtasks.Count == 1, "Nested task persisted");
        Assert(loadedData.RecurrenceRules.Count == 1, "Recurrence rule persisted");
        Assert(Math.Abs(loadedSettings.BackgroundOpacity - 0.65) < 0.001, "Opacity persisted");
        Assert(loadedSettings.DisableTransparency, "DisableTransparency persisted");
        Assert(loadedSettings.GhostHoverMode, "GhostHoverMode persisted");
        Assert(Math.Abs(loadedSettings.GhostIdleOpacity - 0.12) < 0.001, "GhostIdleOpacity persisted");
        Assert(loadedSettings.MaxVisibleTasks == 12, "MaxVisibleTasks persisted");
        Assert(loadedSettings.DayStartHour == 4, "DayStartHour persisted");

        // Directory migration
        storage.ChangeDataDirectory(dir2, moveExistingData: true);
        Assert(File.Exists(Path.Combine(dir2, "tasks.json")), "tasks.json copied to new directory");
        var reopened = new StorageService(customBootstrapPath: bootstrap);
        Assert(string.Equals(reopened.DataDirectory, Path.GetFullPath(dir2), StringComparison.OrdinalIgnoreCase),
            "Bootstrap points to migrated directory");

        // Backup export/import
        reopened.ExportBackup(backupFile, loadedData, loadedSettings);
        var bundle = reopened.ImportBackup(backupFile);
        Assert(bundle.Data.Tasks[0].Title == "Сохранить данные", "Backup data round-tripped");
        Assert(bundle.Settings.AccentColorHex == "#E74856", "Backup settings round-tripped");
    }
    finally
    {
        if (Directory.Exists(rootTmp))
            Directory.Delete(rootTmp, recursive: true);
    }
});

// 8. Sound synthesizer creates valid RIFF/WAVE files
Test("SoundSynthesizer creates valid PCM WAV files for all built-in sounds", () =>
{
    var tmpSounds = Path.Combine(Path.GetTempPath(), $"NagMe-sounds-{Guid.NewGuid():N}");
    try
    {
        SoundSynthesizer.EnsureBuiltInSounds(tmpSounds);
        foreach (var sound in new[] { BuiltInSound.Chime, BuiltInSound.Bell, BuiltInSound.SoftPulse, BuiltInSound.DigitalAlarm })
        {
            var path = SoundSynthesizer.GetSoundFilePath(tmpSounds, sound);
            Assert(path != null && File.Exists(path), $"{sound} file should exist");
            var bytes = File.ReadAllBytes(path!);
            Assert(bytes.Length > 1000, $"{sound} WAV should be non-empty");
            Assert(bytes[0] == 'R' && bytes[1] == 'I' && bytes[2] == 'F' && bytes[3] == 'F', $"{sound} missing RIFF header");
            Assert(bytes[8] == 'W' && bytes[9] == 'A' && bytes[10] == 'V' && bytes[11] == 'E', $"{sound} missing WAVE header");
        }
    }
    finally
    {
        if (Directory.Exists(tmpSounds))
            Directory.Delete(tmpSounds, recursive: true);
    }
});

// 9. Reminder color override, fallback to task color, clone, and JSON round-trip
Test("Reminder color clones, overrides task color, falls back, and persists", () =>
{
    var settings = new AppSettings();
    var localNow = new DateTime(2026, 12, 30, 10, 0, 0, DateTimeKind.Local);
    var utcNow = new DateTime(2026, 12, 30, 7, 0, 0, DateTimeKind.Utc);
    var today = DateOnly.FromDateTime(localNow);

    var overrideTask = new TaskItem
    {
        Title = "Override color",
        ColorTag = "#0078D4",
        ScheduledDate = today,
        CreatedLogicalDate = today,
        Reminder = new ReminderConfig
        {
            IsEnabled = true,
            Mode = ReminderMode.AtTime,
            TimeOfDay = new(10, 0),
            ColorHex = "#E74856"
        }
    };
    var cloned = overrideTask.Reminder.Clone();
    Assert(cloned.ColorHex == "#E74856", "ReminderConfig.Clone must preserve ColorHex");
    ReminderEngine.ArmReminder(overrideTask.Reminder, today, localNow, utcNow);

    var fallbackTask = new TaskItem
    {
        Title = "Fallback color",
        ColorTag = "#00CC6A",
        ScheduledDate = today,
        CreatedLogicalDate = today,
        Reminder = new ReminderConfig
        {
            IsEnabled = true,
            Mode = ReminderMode.AtTime,
            TimeOfDay = new(10, 0)
        }
    };
    ReminderEngine.ArmReminder(fallbackTask.Reminder, today, localNow, utcNow);

    var store = new AppDataStore { Tasks = new() { overrideTask, fallbackTask } };
    var fired = ReminderEngine.EvaluateDueReminders(store, settings, localNow, utcNow);
    Assert(fired.First(f => f.TaskId == overrideTask.Id).ColorHex == "#E74856",
        "Reminder ColorHex must override TaskItem.ColorTag");
    Assert(fired.First(f => f.TaskId == fallbackTask.Id).ColorHex == "#00CC6A",
        "FiredReminder.ColorHex must fall back to TaskItem.ColorTag");

    var tmpDir = Path.Combine(Path.GetTempPath(), $"NagMe-color-{Guid.NewGuid():N}");
    try
    {
        var storage = new StorageService(tmpDir, Path.Combine(tmpDir, "bootstrap.json"));
        storage.SaveData(store);
        var loaded = storage.LoadData();
        Assert(loaded.Tasks.First(t => t.Id == overrideTask.Id).Reminder.ColorHex == "#E74856",
            "Reminder.ColorHex must persist through JSON round-trip");
        Assert(loaded.Tasks.First(t => t.Id == fallbackTask.Id).Reminder.ColorHex == null,
            "Null Reminder.ColorHex must persist as null");
    }
    finally
    {
        if (Directory.Exists(tmpDir))
            Directory.Delete(tmpDir, recursive: true);
    }
});

// 10. Subtask inherits darker shade of parent color in reminders
Test("Subtask reminder inherits darkened parent color when unset", () =>
{
    var settings = new AppSettings();
    var localNow = new DateTime(2026, 12, 30, 10, 0, 0, DateTimeKind.Local);
    var utcNow = new DateTime(2026, 12, 30, 7, 0, 0, DateTimeKind.Utc);
    var today = DateOnly.FromDateTime(localNow);

    Assert(ReminderEngine.DarkenHex("#646464", 0.5) == "#323232", "DarkenHex should scale RGB by (1-factor)");

    var root = new TaskItem
    {
        Title = "Parent",
        ColorTag = "#0080FF",
        ScheduledDate = today,
        CreatedLogicalDate = today,
        Subtasks = new()
        {
            new TaskItem
            {
                Title = "Child",
                Reminder = new ReminderConfig
                {
                    IsEnabled = true,
                    Mode = ReminderMode.AtTime,
                    TimeOfDay = new(10, 0)
                },
                Subtasks = new()
                {
                    new TaskItem
                    {
                        Title = "Grandchild",
                        Reminder = new ReminderConfig
                        {
                            IsEnabled = true,
                            Mode = ReminderMode.AtTime,
                            TimeOfDay = new(10, 0)
                        }
                    }
                }
            }
        }
    };
    ReminderEngine.ArmReminder(root.Subtasks[0].Reminder, today, localNow, utcNow);
    ReminderEngine.ArmReminder(root.Subtasks[0].Subtasks[0].Reminder, today, localNow, utcNow);

    var store = new AppDataStore { Tasks = new() { root } };
    var fired = ReminderEngine.EvaluateDueReminders(store, settings, localNow, utcNow);

    var childColor = fired.First(f => f.TaskId == root.Subtasks[0].Id).ColorHex;
    var grandColor = fired.First(f => f.TaskId == root.Subtasks[0].Subtasks[0].Id).ColorHex;
    Assert(childColor == ReminderEngine.DarkenHex("#0080FF", 0.28), $"Unexpected child color: {childColor}");
    Assert(grandColor == ReminderEngine.DarkenHex("#0080FF", 0.44), $"Unexpected grandchild color: {grandColor}");
});

// 11. Reorder up/down, nest into parent, and un-nest back to root
Test("TaskTreeService reorders up/down, nests, and promotes subtasks cleanly", () =>
{
    var a = new TaskItem { Title = "A", SortOrder = 0 };
    var b = new TaskItem { Title = "B", SortOrder = 1 };
    var c = new TaskItem { Title = "C", SortOrder = 2 };
    var roots = new List<TaskItem> { a, b, c };

    // Move A down to after B
    Assert(TaskTreeService.TryMoveTask(roots, a.Id, null, 2), "Move A after B");
    Assert(roots[0].Id == b.Id && roots[1].Id == a.Id && roots[2].Id == c.Id, "Order should be B, A, C");

    // Move C up to front
    Assert(TaskTreeService.TryMoveTask(roots, c.Id, null, 0), "Move C to front");
    Assert(roots[0].Id == c.Id && roots[1].Id == b.Id && roots[2].Id == a.Id, "Order should be C, B, A");

    // Nest A into C
    Assert(TaskTreeService.TryMoveTask(roots, a.Id, c.Id, 0), "Nest A into C");
    Assert(roots.Count == 2 && c.Subtasks.Count == 1 && c.Subtasks[0].Id == a.Id, "A should be child of C");

    // Promote A back to root at index 1
    Assert(TaskTreeService.TryMoveTask(roots, a.Id, null, 1), "Promote A to root");
    Assert(roots.Count == 3 && roots[1].Id == a.Id && c.Subtasks.Count == 0, "A should return to root between C and B");
});

// 12. TaskItem text limits and whitespace clamping
Test("TaskItem clamps title and notes to reasonable limits", () =>
{
    Assert(TaskItem.ClampTitle("   Привет   ") == "Привет", "ClampTitle trims whitespace");
    Assert(TaskItem.ClampTitle(new string('A', 300)).Length == TaskItem.MaxTitleLength,
        $"ClampTitle caps at {TaskItem.MaxTitleLength}");
    Assert(TaskItem.ClampNotes("   \t\r\n  ") == null, "Blank notes become null");
    Assert(TaskItem.ClampNotes(new string('B', 700))?.Length == TaskItem.MaxNotesLength,
        $"ClampNotes caps at {TaskItem.MaxNotesLength}");
});

// 13. ReminderEngine.RearmTree and HasSameScheduleConfig
Test("ReminderEngine.RearmTree reschedules root and subtasks; HasSameScheduleConfig works", () =>
{
    var localNow = new DateTime(2026, 12, 30, 10, 0, 0, DateTimeKind.Local);
    var utcNow = new DateTime(2026, 12, 30, 7, 0, 0, DateTimeKind.Utc);
    var today = DateOnly.FromDateTime(localNow);
    var tomorrow = today.AddDays(1);

    var r1 = new ReminderConfig { IsEnabled = true, Mode = ReminderMode.AtTime, TimeOfDay = new(14, 0), IntervalMinutes = 10 };
    var r2 = new ReminderConfig { IsEnabled = true, Mode = ReminderMode.AtTime, TimeOfDay = new(14, 0), IntervalMinutes = 10, ColorHex = "#E53935" };
    var r3 = new ReminderConfig { IsEnabled = true, Mode = ReminderMode.AtTime, TimeOfDay = new(15, 0), IntervalMinutes = 10 };
    Assert(ReminderEngine.HasSameScheduleConfig(r1, r2), "Color change must not count as schedule change");
    Assert(!ReminderEngine.HasSameScheduleConfig(r1, r3), "Time change must count as schedule change");

    var root = new TaskItem
    {
        Title = "Root",
        ScheduledDate = today,
        Reminder = r1,
        Subtasks = new()
        {
            new TaskItem
            {
                Title = "Sub",
                ScheduledDate = today,
                Reminder = new ReminderConfig { IsEnabled = true, Mode = ReminderMode.AtTime, TimeOfDay = new(16, 0) }
            }
        }
    };

    ReminderEngine.RearmTree(root, tomorrow, localNow, utcNow);
    Assert(root.ScheduledDate == tomorrow && root.Subtasks[0].ScheduledDate == tomorrow,
        "RearmTree must update scheduled dates recursively");
    Assert(root.Reminder.NextTriggerUtc is { } rootTrigger && rootTrigger > utcNow.AddHours(20),
        "Root reminder must move to tomorrow");
    Assert(root.Subtasks[0].Reminder.NextTriggerUtc is { } subTrigger && subTrigger > utcNow.AddHours(20),
        "Subtask reminder must move to tomorrow");
});

// 14. TryMoveTask reconciles parent completion and scheduled date
Test("TaskTreeService.TryMoveTask reconciles parent completion and scheduled date", () =>
{
    var today = new DateOnly(2026, 12, 30);
    var tomorrow = today.AddDays(1);
    var doneParent = new TaskItem
    {
        Title = "DoneParent",
        IsCompleted = true,
        ScheduledDate = tomorrow,
        Subtasks = new() { new TaskItem { Title = "DoneChild", IsCompleted = true, ScheduledDate = tomorrow } }
    };
    var openTask = new TaskItem { Title = "OpenTask", IsCompleted = false, ScheduledDate = today };
    var roots = new List<TaskItem> { doneParent, openTask };

    Assert(TaskTreeService.TryMoveTask(roots, openTask.Id, doneParent.Id, 1), "Move open task into completed parent");
    Assert(!doneParent.IsCompleted, "Parent must reopen when uncompleted task moves inside");
    Assert(openTask.ScheduledDate == tomorrow, "Moved subtask inherits parent scheduled date");

    // Move open task back out -> remaining child is completed, so parent auto-completes again
    Assert(TaskTreeService.TryMoveTask(roots, openTask.Id, null, 1), "Move open task back to root");
    Assert(doneParent.IsCompleted, "Parent must re-complete when only completed children remain");
});

// 15. Multi-day rollover stress test (3 days skipped)
Test("Multi-day rollover archives completed tasks, accumulates carryover, and avoids duplicate recurrences", () =>
{
    var settings = new AppSettings { DayStartHour = 0 };
    var store = new AppDataStore
    {
        LastProcessedLogicalDate = new(2026, 12, 27),
        Tasks = new()
        {
            new TaskItem
            {
                Title = "Done Dec 27",
                Status = TaskStatusKind.Active,
                IsCompleted = true,
                CompletedAtUtc = new DateTime(2026, 12, 27, 15, 0, 0, DateTimeKind.Utc),
                CreatedLogicalDate = new(2026, 12, 27),
                ScheduledDate = new(2026, 12, 27)
            },
            new TaskItem
            {
                Title = "Pending Dec 27",
                Status = TaskStatusKind.Active,
                CreatedLogicalDate = new(2026, 12, 27),
                ScheduledDate = new(2026, 12, 27)
            }
        },
        RecurrenceRules = new()
        {
            new RecurrenceRule { Title = "Daily check", Pattern = RecurrencePattern.Daily, StartDate = new(2026, 12, 20) }
        }
    };

    var dec30Local = new DateTime(2026, 12, 30, 10, 0, 0, DateTimeKind.Local);
    DayRolloverService.ProcessDayRollover(store, settings, dec30Local, dec30Local.ToUniversalTime());

    var archived = store.Tasks.Single(t => t.Title == "Done Dec 27");
    Assert(archived.Status == TaskStatusKind.Archived && archived.ArchivedLogicalDate == new DateOnly(2026, 12, 27),
        "Completed task must archive under its completed logical date");

    var pending = store.Tasks.Single(t => t.Title == "Pending Dec 27");
    Assert(DayRolloverService.GetCarryoverDays(pending, new DateOnly(2026, 12, 30)) == 3,
        "Uncompleted task must show +3 days carryover");

    var recurrences = store.Tasks.Where(t => t.Title == "Daily check").ToList();
    Assert(recurrences.Count == 1 && recurrences[0].RecurrenceOccurrenceDate == new DateOnly(2026, 12, 30),
        "Only 1 recurring instance for today must be created after skipping 3 days");
});

// 16. Default NagMe storage paths
Test("StorageService uses NagMe default AppData and LocalAppData paths", () =>
{
    Assert(StorageService.DefaultDataDirectory.EndsWith(Path.Combine("AppData", "Roaming", "NagMe"), StringComparison.OrdinalIgnoreCase)
           || Path.GetFileName(StorageService.DefaultDataDirectory).Equals("NagMe", StringComparison.OrdinalIgnoreCase),
        $"Unexpected DefaultDataDirectory: {StorageService.DefaultDataDirectory}");
    Assert(StorageService.DefaultBootstrapPath.EndsWith(Path.Combine("NagMe", "bootstrap.json"), StringComparison.OrdinalIgnoreCase),
        $"Unexpected DefaultBootstrapPath: {StorageService.DefaultBootstrapPath}");
});

// 17. Root-only visible task window counting
Test("ComputeVisibleRootWindow counts only root tasks and includes their subtasks", () =>
{
    // Root 1 with 3 children (one having 2 grandchildren), then Roots 2, 3, 4
    var depthsA = new[] { 0, 1, 2, 2, 1, 1, 0, 0, 0 };
    var (totalA, includedA) = TaskTreeService.ComputeVisibleRootWindow(depthsA, maxVisibleRoots: 4);
    Assert(totalA == 4 && includedA == 9, $"Expected (4, 9), got ({totalA}, {includedA})");

    // 5 roots where Root 1 and Root 2 have subtasks; limit = 2
    var depthsB = new[] { 0, 1, 2, 0, 1, 0, 0, 1, 0 };
    var (totalB, includedB) = TaskTreeService.ComputeVisibleRootWindow(depthsB, maxVisibleRoots: 2);
    Assert(totalB == 5 && includedB == 5, $"Expected (5, 5), got ({totalB}, {includedB})");

    // Empty list
    var (totalEmpty, includedEmpty) = TaskTreeService.ComputeVisibleRootWindow(Array.Empty<int>(), maxVisibleRoots: 4);
    Assert(totalEmpty == 0 && includedEmpty == 0, $"Expected (0, 0), got ({totalEmpty}, {includedEmpty})");
});

// 18. Built-in skins + custom skin save/export/import/delete lifecycle
Test("SkinService provides built-in skins and manages custom skin lifecycle safely", () =>
{
    var tmpRoot = Path.Combine(Path.GetTempPath(), $"NagMe-skins-{Guid.NewGuid():N}");
    var exportFile = Path.Combine(tmpRoot, "exported.json");
    try
    {
        var storage = new StorageService(tmpRoot, Path.Combine(tmpRoot, "bootstrap.json"));
        var skinService = new SkinService(storage);

        var builtIns = SkinService.GetBuiltInSkins();
        Assert(builtIns.Count == 6, $"Expected 6 built-in skins, got {builtIns.Count}");
        Assert(builtIns.Any(s => s.Id == SkinService.ParchmentCraftbookSkinId && s.BaseTheme == ThemeMode.Light && s.Pattern == SkinPatternKind.Leaves),
            "Parchment Craftbook light skin must be present");
        Assert(builtIns.Any(s => s.Id == SkinService.SakuraCraftbookSkinId && s.BaseTheme == ThemeMode.Light),
            "Sakura Craftbook variant must be present");
        Assert(builtIns.Any(s => s.Id == SkinService.MintCraftbookSkinId && s.BaseTheme == ThemeMode.Light),
            "Mint Breeze Craftbook variant must be present");
        Assert(builtIns.Any(s => s.Id == SkinService.LavenderCraftbookSkinId && s.BaseTheme == ThemeMode.Light),
            "Lavender Cloud Craftbook variant must be present");
        Assert(builtIns.Any(s => s.Id == SkinService.StarlightNightSkinId && s.BaseTheme == ThemeMode.Dark && s.Pattern == SkinPatternKind.Stars),
            "Starlight Night dark skin must be present");
        Assert(!skinService.DeleteCustomSkin(SkinService.ParchmentCraftbookSkinId),
            "Built-in skins must never be deletable");
        Assert(!skinService.DeleteCustomSkin(SkinService.SakuraCraftbookSkinId),
            "Built-in Sakura variant must never be deletable");

        var custom = new UiSkin
        {
            Name = "My Custom Cozy Skin",
            Description = "Warm test skin",
            UseCustomPalette = true,
            BaseTheme = ThemeMode.Light,
            WindowBgHex = "#F2EBD1",
            CardBgHex = "#FFFBE6",
            AccentHex = "#43BFB5",
            WindowCornerRadius = 99 // must clamp to 32
        };

        var saved = skinService.SaveCustomSkin(custom);
        Assert(!saved.IsBuiltIn, "Saved skin must be marked non-built-in");
        Assert(Math.Abs(saved.WindowCornerRadius - 32) < 0.001, "WindowCornerRadius must clamp to 32");
        Assert(skinService.GetAllSkins().Any(s => s.Id == saved.Id), "Saved skin must appear in GetAllSkins()");

        skinService.ExportSkinToFile(saved, exportFile);
        Assert(File.Exists(exportFile), "Exported skin JSON must exist");

        Assert(skinService.DeleteCustomSkin(saved.Id), "Custom skin must be deletable");
        Assert(!skinService.GetAllSkins().Any(s => s.Id == saved.Id), "Deleted skin must disappear from GetAllSkins()");

        var reimported = skinService.ImportSkinFromFile(exportFile);
        Assert(reimported.Name == "My Custom Cozy Skin" && reimported.AccentHex == "#43BFB5",
            "Imported skin must preserve name and colors");
    }
    finally
    {
        if (Directory.Exists(tmpRoot))
            Directory.Delete(tmpRoot, recursive: true);
    }
});

// 19. Skin JSON parsing (single + array) & AppSettings background image persistence
Test("SkinService parses single/array skin JSON and AppSettings persists background image", () =>
{
    const string singleJson = """
        {
          "name": "Sunset Test",
          "useCustomPalette": true,
          "baseTheme": "Dark",
          "accentHex": "#FF7F11",
          "backgroundOpacity": 0.1,
          "windowCornerRadius": -5
        }
        """;
    var single = SkinService.ParseAndValidateSkinJson(singleJson);
    Assert(single.Name == "Sunset Test", "Single JSON name parsed");
    Assert(single.BackgroundOpacity is { } bo && Math.Abs(bo - 0.25) < 0.001, "BackgroundOpacity clamps to 0.25");
    Assert(Math.Abs(single.WindowCornerRadius - 0) < 0.001, "WindowCornerRadius clamps to 0");

    const string packJson = """
        [
          { "name": "Pack One", "accentHex": "#43BFB5" },
          { "name": "Pack Two", "accentHex": "#5382DF" }
        ]
        """;
    var pack = SkinService.ParseSkinsJson(packJson);
    Assert(pack.Count == 2 && pack[0].Name == "Pack One" && pack[1].Name == "Pack Two",
        "Array JSON skin pack must parse both entries");

    bool threw = false;
    try { SkinService.ParseSkinsJson("[]"); } catch (InvalidDataException) { threw = true; }
    Assert(threw, "Empty skin array must throw InvalidDataException");

    var settings = new AppSettings
    {
        ActiveSkinId = SkinService.StarlightNightSkinId,
        BackgroundImagePath = @"C:\wallpapers\island.png",
        BackgroundImageOpacity = 2.0,
        BackgroundImageStretch = BackgroundStretchKind.Uniform,
        CustomFontFamily = "Georgia",
        TaskFontSize = 35.0
    };
    Assert(Math.Abs(settings.BackgroundImageOpacity - 1.0) < 0.001, "BackgroundImageOpacity clamps to 1.0");
    Assert(Math.Abs(settings.TaskFontSize - 22.0) < 0.001, "TaskFontSize clamps >22 to 22");
    settings.TaskFontSize = 5.0;
    Assert(Math.Abs(settings.TaskFontSize - 10.0) < 0.001, "TaskFontSize clamps <10 to 10");
    settings.TaskFontSize = 15.5;
    var cloned = settings.Clone();
    Assert(cloned.ActiveSkinId == SkinService.StarlightNightSkinId &&
           cloned.BackgroundImagePath == @"C:\wallpapers\island.png" &&
           cloned.BackgroundImageStretch == BackgroundStretchKind.Uniform &&
           cloned.CustomFontFamily == "Georgia" &&
           Math.Abs(cloned.TaskFontSize - 15.5) < 0.001,
        "AppSettings.Clone must copy skin, background image, and font properties");
});

// 20. Same-day manual archive moves only completed root tasks and disables reminders
Test("Manual archiving moves completed tasks and disables reminders recursively", () =>
{
    var today = new DateOnly(2027, 1, 1);
    var doneRoot = new TaskItem
    {
        Title = "Done today",
        Status = TaskStatusKind.Active,
        IsCompleted = true,
        ScheduledDate = today,
        Reminder = new ReminderConfig { IsEnabled = true, Mode = ReminderMode.Interval, IntervalMinutes = 10 },
        Subtasks = new()
        {
            new TaskItem
            {
                Title = "Done sub",
                IsCompleted = true,
                Reminder = new ReminderConfig { IsEnabled = true, Mode = ReminderMode.AtTime, TimeOfDay = new(12, 0) }
            }
        }
    };
    var openRoot = new TaskItem
    {
        Title = "Still open",
        Status = TaskStatusKind.Active,
        IsCompleted = false,
        ScheduledDate = today,
        Reminder = new ReminderConfig { IsEnabled = true, Mode = ReminderMode.Interval, IntervalMinutes = 15 }
    };
    var tasks = new List<TaskItem> { doneRoot, openRoot };

    foreach (var t in tasks)
    {
        if (t.Status == TaskStatusKind.Active && t.IsCompleted && t.ScheduledDate <= today)
        {
            t.Status = TaskStatusKind.Archived;
            t.ArchivedLogicalDate = today;
            TaskTreeService.DisableRemindersRecursive(t);
        }
    }

    Assert(doneRoot.Status == TaskStatusKind.Archived && doneRoot.ArchivedLogicalDate == today,
        "Completed task must move to Archived under today");
    Assert(!doneRoot.Reminder.IsEnabled && !doneRoot.Subtasks[0].Reminder.IsEnabled,
        "Archived task and subtasks must have reminders disabled");
    Assert(openRoot.Status == TaskStatusKind.Active && openRoot.Reminder.IsEnabled,
        "Uncompleted task and its reminder must stay active");
});

// 21. Language resolution (Auto defaults to English unless Russia) & AppSettings persistence
Test("LocalizationCore resolves Auto to English unless region is Russia and persists Language", () =>
{
    Assert(LocalizationCore.ResolveEffectiveLanguage(AppLanguage.Auto, isSystemRegionRussia: false) == AppLanguage.English,
        "Auto in non-Russia region must resolve to English");
    Assert(LocalizationCore.ResolveEffectiveLanguage(AppLanguage.Auto, isSystemRegionRussia: true) == AppLanguage.Russian,
        "Auto in Russia region must resolve to Russian");
    Assert(LocalizationCore.ResolveEffectiveLanguage(AppLanguage.English, isSystemRegionRussia: true) == AppLanguage.English,
        "Explicit English must override Russia region");
    Assert(LocalizationCore.ResolveEffectiveLanguage(AppLanguage.Russian, isSystemRegionRussia: false) == AppLanguage.Russian,
        "Explicit Russian must override non-Russia region");

    var settings = new AppSettings { Language = AppLanguage.Russian };
    Assert(settings.Clone().Language == AppLanguage.Russian, "AppSettings.Clone must copy Language");

    var tmpDir = Path.Combine(Path.GetTempPath(), $"NagMe-lang-{Guid.NewGuid():N}");
    try
    {
        var storage = new StorageService(tmpDir, Path.Combine(tmpDir, "bootstrap.json"));
        storage.SaveSettings(settings);
        var loaded = storage.LoadSettings();
        Assert(loaded.Language == AppLanguage.Russian, "Language must persist through JSON round-trip");
    }
    finally
    {
        if (Directory.Exists(tmpDir))
            Directory.Delete(tmpDir, recursive: true);
    }
});

// 22. Localized recurrence and reminder summaries in English and Russian
Test("RecurrenceRule and ReminderConfig format summaries cleanly in English and Russian", () =>
{
    var daily = new RecurrenceRule { Pattern = RecurrencePattern.Daily, Interval = 1 };
    Assert(daily.GetSummary(false) == "Every day", $"Unexpected EN daily: {daily.GetSummary(false)}");
    Assert(daily.GetSummary(true) == "Каждый день", $"Unexpected RU daily: {daily.GetSummary(true)}");

    var weekdays = new RecurrenceRule
    {
        Pattern = RecurrencePattern.Weekly,
        DaysOfWeek = new() { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday }
    };
    Assert(weekdays.GetSummary(false) == "Weekdays", $"Unexpected EN weekdays: {weekdays.GetSummary(false)}");
    Assert(weekdays.GetSummary(true) == "По будням", $"Unexpected RU weekdays: {weekdays.GetSummary(true)}");

    var monthly = new RecurrenceRule { Pattern = RecurrencePattern.Monthly, DayOfMonth = 15 };
    Assert(monthly.GetSummary(false) == "Monthly on day 15", $"Unexpected EN monthly: {monthly.GetSummary(false)}");

    var yearly = new RecurrenceRule { Pattern = RecurrencePattern.Yearly, MonthOfYear = 5, DayOfMonth = 1 };
    Assert(yearly.GetSummary(false) == "Yearly on May 1", $"Unexpected EN yearly: {yearly.GetSummary(false)}");

    var intervalRem = new ReminderConfig { IsEnabled = true, Mode = ReminderMode.Interval, IntervalMinutes = 15 };
    Assert(intervalRem.GetShortSummary(false) == "every 15m", $"Unexpected EN interval: {intervalRem.GetShortSummary(false)}");
    Assert(intervalRem.GetShortSummary(true) == "каждые 15 м", $"Unexpected RU interval: {intervalRem.GetShortSummary(true)}");

    var bothRem = new ReminderConfig { IsEnabled = true, Mode = ReminderMode.AtTimeThenInterval, TimeOfDay = new(9, 30), IntervalMinutes = 10 };
    Assert(bothRem.GetShortSummary(false) == "09:30 · 10m", $"Unexpected EN both: {bothRem.GetShortSummary(false)}");
    Assert(bothRem.GetShortSummary(true) == "09:30 · 10 м", $"Unexpected RU both: {bothRem.GetShortSummary(true)}");
});

Console.WriteLine();
Console.WriteLine($"Summary: {passed} passed, {failed} failed.");
return failed == 0 ? 0 : 1;
