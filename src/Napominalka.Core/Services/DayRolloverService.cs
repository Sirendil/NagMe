using Napominalka.Core.Models;

namespace Napominalka.Core.Services;

public static class DayRolloverService
{
    public static DateOnly GetLogicalDate(DateTime localTime, int dayStartHour)
    {
        int hour = Math.Clamp(dayStartHour, 0, 6);
        var adjusted = localTime.Hour < hour ? localTime.AddDays(-1) : localTime;
        return DateOnly.FromDateTime(adjusted);
    }

    public static bool ProcessDayRollover(
        AppDataStore store,
        AppSettings settings,
        DateTime localNow,
        DateTime utcNow)
    {
        var today = GetLogicalDate(localNow, settings.DayStartHour);
        bool changed = false;

        bool isNewDay = !store.LastProcessedLogicalDate.HasValue || store.LastProcessedLogicalDate.Value < today;

        if (isNewDay)
        {
            // 1. Archive completed Active root tasks from previous logical days
            foreach (var task in store.Tasks)
            {
                if (task.Status != TaskStatusKind.Active || !task.IsCompleted)
                    continue;

                DateOnly completedLogicalDate = task.CompletedAtUtc.HasValue
                    ? GetLogicalDate(task.CompletedAtUtc.Value.ToLocalTime(), settings.DayStartHour)
                    : store.LastProcessedLogicalDate ?? today.AddDays(-1);

                if (completedLogicalDate < today)
                {
                    task.Status = TaskStatusKind.Archived;
                    task.ArchivedLogicalDate = completedLogicalDate;
                    TaskTreeService.DisableRemindersRecursive(task);
                    changed = true;
                }
            }

            // 2. Normal uncompleted tasks stay Active with CreatedLogicalDate preserved (for +N дн. badge).
            //    Subtask progress is preserved untouched.

            store.LastProcessedLogicalDate = today;
            changed = true;
        }

        // 3. Evaluate recurring rules matching today (handles both rollover and newly created rules for today)
        foreach (var rule in store.RecurrenceRules)
        {
            if (!rule.IsEnabled || rule.LastGeneratedDate == today || !rule.MatchesDate(today))
                continue;

            var existingUncompleted = store.Tasks.FirstOrDefault(t =>
                t.Status == TaskStatusKind.Active &&
                !t.IsCompleted &&
                t.RecurrenceRuleId == rule.Id);

            if (existingUncompleted != null)
            {
                if (existingUncompleted.RecurrenceOccurrenceDate == today)
                {
                    rule.LastGeneratedDate = today;
                    changed = true;
                    continue;
                }

                if (settings.RecurringRolloverPolicy == UncompletedRecurringPolicy.ReplaceWithoutDuplicate)
                {
                    int oldOrder = existingUncompleted.SortOrder;
                    store.Tasks.Remove(existingUncompleted);
                    var fresh = CreateTaskFromRule(rule, today, localNow, utcNow, oldOrder);
                    store.Tasks.Add(fresh);
                    changed = true;
                }
                // KeepOverdueNoDuplicate: keep the existing uncompleted task, do not add a duplicate
            }
            else
            {
                bool alreadyCompletedToday = store.Tasks.Any(t =>
                    t.RecurrenceRuleId == rule.Id &&
                    t.RecurrenceOccurrenceDate == today);

                if (!alreadyCompletedToday)
                {
                    int nextOrder = store.Tasks.Count > 0 ? store.Tasks.Max(t => t.SortOrder) + 1 : 0;
                    var fresh = CreateTaskFromRule(rule, today, localNow, utcNow, nextOrder);
                    store.Tasks.Add(fresh);
                    changed = true;
                }
            }

            rule.LastGeneratedDate = today;
            changed = true;
        }

        return changed;
    }

    public static TaskItem CreateTaskFromRule(
        RecurrenceRule rule,
        DateOnly logicalDate,
        DateTime localNow,
        DateTime utcNow,
        int sortOrder = 0)
    {
        var reminder = rule.ReminderTemplate.Clone(clearRuntimeState: true);
        if (reminder.IsEnabled && reminder.Mode != ReminderMode.None)
        {
            ReminderEngine.ArmReminder(reminder, logicalDate, localNow, utcNow);
        }

        var task = new TaskItem
        {
            Id = Guid.NewGuid(),
            Title = rule.Title,
            Notes = rule.Notes,
            ColorTag = rule.ColorTag,
            IsPriority = rule.IsPriority,
            IsCompleted = false,
            Status = TaskStatusKind.Active,
            CreatedLogicalDate = logicalDate,
            ScheduledDate = logicalDate,
            RecurrenceRuleId = rule.Id,
            RecurrenceOccurrenceDate = logicalDate,
            IsExpanded = true,
            SortOrder = sortOrder,
            Reminder = reminder,
            Subtasks = CloneSubtaskTemplates(rule.Subtasks, logicalDate, 1)
        };

        return task;
    }

    private static List<TaskItem> CloneSubtaskTemplates(
        List<SubtaskTemplate> templates,
        DateOnly logicalDate,
        int depth)
    {
        if (depth > TaskTreeService.MaxSubtaskDepth)
            return new List<TaskItem>();

        var result = new List<TaskItem>();
        for (int i = 0; i < templates.Count; i++)
        {
            var t = templates[i];
            result.Add(new TaskItem
            {
                Id = Guid.NewGuid(),
                Title = t.Title,
                IsCompleted = false,
                Status = TaskStatusKind.Active,
                CreatedLogicalDate = logicalDate,
                ScheduledDate = logicalDate,
                IsExpanded = true,
                SortOrder = i,
                Subtasks = CloneSubtaskTemplates(t.Subtasks, logicalDate, depth + 1)
            });
        }
        return result;
    }

    public static int GetCarryoverDays(TaskItem task, DateOnly today)
    {
        if (task.Status != TaskStatusKind.Active || task.ScheduledDate > today)
            return 0;

        int diff = today.DayNumber - task.CreatedLogicalDate.DayNumber;
        return Math.Max(0, diff);
    }
}
