namespace NagMe.Core.Models;

public enum TaskStatusKind
{
    Active,
    Deferred,
    Archived
}

public enum ReminderMode
{
    None,
    AtTime,
    Interval,
    AtTimeThenInterval
}

public enum RecurrencePattern
{
    Daily,
    Weekly,
    Monthly,
    Yearly
}

public enum WidgetWindowMode
{
    DesktopPinned,
    Floating
}

public enum ThemeMode
{
    System,
    Dark,
    Light
}

public enum ReminderDisplayMode
{
    Both,
    PopupOnly,
    WindowsNotificationOnly
}

public enum UncompletedRecurringPolicy
{
    ReplaceWithoutDuplicate,
    KeepOverdueNoDuplicate
}

public enum BuiltInSound
{
    Chime,
    Bell,
    SoftPulse,
    DigitalAlarm,
    CustomFile,
    None
}

public enum AppLanguage
{
    Auto,
    English,
    Russian
}
