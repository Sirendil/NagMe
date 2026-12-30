using Napominalka.Core.Models;

namespace Napominalka.Core.Services;

public sealed record FiredReminder(
    Guid TaskId,
    string Title,
    string ParentPath,
    DateTime DueUtc,
    int MissedCount,
    ReminderMode Mode,
    int IntervalMinutes,
    BuiltInSound? SoundOverride,
    string? CustomSoundPathOverride,
    string? ColorHex = null);

public static class ReminderEngine
{
    public static void ArmReminder(ReminderConfig reminder, DateOnly scheduledDate, DateTime localNow, DateTime utcNow)
    {
        reminder.SnoozedUntilUtc = null;

        if (!reminder.IsEnabled || reminder.Mode == ReminderMode.None)
        {
            reminder.NextTriggerUtc = null;
            return;
        }

        switch (reminder.Mode)
        {
            case ReminderMode.AtTime:
            {
                var targetTime = reminder.TimeOfDay ?? TimeOnly.FromDateTime(localNow.AddMinutes(5));
                var localTarget = scheduledDate.ToDateTime(targetTime);
                var utcTarget = LocalToUtc(localTarget, localNow, utcNow);
                reminder.NextTriggerUtc = utcTarget;
                break;
            }
            case ReminderMode.AtTimeThenInterval:
            {
                var targetTime = reminder.TimeOfDay ?? TimeOnly.FromDateTime(localNow);
                var localTarget = scheduledDate.ToDateTime(targetTime);
                var utcTarget = LocalToUtc(localTarget, localNow, utcNow);
                reminder.NextTriggerUtc = utcTarget;
                break;
            }
            case ReminderMode.Interval:
            {
                reminder.NextTriggerUtc = utcNow.AddMinutes(Math.Max(1, reminder.IntervalMinutes));
                break;
            }
            default:
                reminder.NextTriggerUtc = null;
                break;
        }
    }

    private static DateTime LocalToUtc(DateTime localTarget, DateTime localNow, DateTime utcNow)
    {
        var offset = localNow - utcNow;
        return DateTime.SpecifyKind(localTarget - offset, DateTimeKind.Utc);
    }

    public static bool IsQuietModeActive(AppSettings settings, DateTime utcNow)
    {
        if (settings.QuietModeUntilUtc.HasValue && settings.QuietModeUntilUtc.Value <= utcNow)
        {
            settings.QuietModeUntilUtc = null;
            settings.QuietModeEnabled = false;
            return false;
        }

        return settings.QuietModeEnabled ||
               (settings.QuietModeUntilUtc.HasValue && settings.QuietModeUntilUtc.Value > utcNow);
    }

    public static List<FiredReminder> EvaluateDueReminders(
        AppDataStore store,
        AppSettings settings,
        DateTime localNow,
        DateTime utcNow)
    {
        var fired = new List<FiredReminder>();

        // Auto-expire quiet mode even if no reminders are due
        if (IsQuietModeActive(settings, utcNow))
            return fired;

        var today = DayRolloverService.GetLogicalDate(localNow, settings.DayStartHour);

        foreach (var root in store.Tasks)
        {
            if (root.Status != TaskStatusKind.Active || root.ScheduledDate > today)
                continue;

            EvaluateNode(store.Tasks, root, root.ScheduledDate, localNow, utcNow, fired);
        }

        return fired;
    }

    private static void EvaluateNode(
        List<TaskItem> allRoots,
        TaskItem node,
        DateOnly rootScheduledDate,
        DateTime localNow,
        DateTime utcNow,
        List<FiredReminder> fired)
    {
        if (!node.IsCompleted && node.Reminder.IsEnabled && node.Reminder.Mode != ReminderMode.None)
        {
            var dueUtc = node.Reminder.SnoozedUntilUtc ?? node.Reminder.NextTriggerUtc;
            if (dueUtc.HasValue && dueUtc.Value <= utcNow)
            {
                int interval = Math.Max(1, node.Reminder.IntervalMinutes);
                int missedCount = 1;

                if (node.Reminder.Mode is ReminderMode.Interval or ReminderMode.AtTimeThenInterval)
                {
                    var overdueMinutes = (utcNow - dueUtc.Value).TotalMinutes;
                    if (overdueMinutes > 0)
                    {
                        missedCount = Math.Max(1, 1 + (int)(overdueMinutes / interval));
                    }
                }

                var parentPath = TaskTreeService.GetBreadcrumbPath(allRoots, node.Id);

                fired.Add(new FiredReminder(
                    node.Id,
                    node.Title,
                    parentPath,
                    dueUtc.Value,
                    missedCount,
                    node.Reminder.Mode,
                    interval,
                    node.Reminder.SoundOverride,
                    node.Reminder.CustomSoundPathOverride,
                    node.Reminder.ColorHex ?? node.ColorTag));

                node.Reminder.LastTriggeredUtc = utcNow;
                node.Reminder.SnoozedUntilUtc = null;

                if (node.Reminder.Mode == ReminderMode.AtTime)
                {
                    node.Reminder.IsEnabled = false;
                    node.Reminder.NextTriggerUtc = null;
                }
                else
                {
                    node.Reminder.NextTriggerUtc = utcNow.AddMinutes(interval);
                }
            }
        }

        foreach (var child in node.Subtasks)
        {
            EvaluateNode(allRoots, child, rootScheduledDate, localNow, utcNow, fired);
        }
    }

    public static void Snooze(TaskItem task, int minutes, DateTime utcNow)
    {
        var until = utcNow.AddMinutes(Math.Max(1, minutes));
        task.Reminder.IsEnabled = true;
        if (task.Reminder.Mode == ReminderMode.None)
            task.Reminder.Mode = ReminderMode.AtTime;
        task.Reminder.SnoozedUntilUtc = until;
        task.Reminder.NextTriggerUtc ??= until;
    }

    public static void DisableReminder(TaskItem task)
    {
        task.Reminder.IsEnabled = false;
        task.Reminder.NextTriggerUtc = null;
        task.Reminder.SnoozedUntilUtc = null;
    }
}
