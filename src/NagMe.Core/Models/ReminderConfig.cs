namespace NagMe.Core.Models;

public sealed class ReminderConfig
{
    private int _intervalMinutes = 10;

    public bool IsEnabled { get; set; }

    public ReminderMode Mode { get; set; } = ReminderMode.None;

    public TimeOnly? TimeOfDay { get; set; }

    public int IntervalMinutes
    {
        get => _intervalMinutes;
        set => _intervalMinutes = Math.Max(1, value);
    }

    public DateTime? NextTriggerUtc { get; set; }

    public DateTime? SnoozedUntilUtc { get; set; }

    public DateTime? LastTriggeredUtc { get; set; }

    public BuiltInSound? SoundOverride { get; set; }

    public string? CustomSoundPathOverride { get; set; }

    public string? ColorHex { get; set; }

    public ReminderConfig Clone(bool clearRuntimeState = false)
    {
        return new ReminderConfig
        {
            IsEnabled = IsEnabled,
            Mode = Mode,
            TimeOfDay = TimeOfDay,
            IntervalMinutes = IntervalMinutes,
            NextTriggerUtc = clearRuntimeState ? null : NextTriggerUtc,
            SnoozedUntilUtc = clearRuntimeState ? null : SnoozedUntilUtc,
            LastTriggeredUtc = clearRuntimeState ? null : LastTriggeredUtc,
            SoundOverride = SoundOverride,
            CustomSoundPathOverride = CustomSoundPathOverride,
            ColorHex = ColorHex
        };
    }

    public string GetShortSummary(bool? isRussian = null)
    {
        if (!IsEnabled || Mode == ReminderMode.None)
            return string.Empty;

        bool ru = isRussian ?? Services.LocalizationCore.IsRussian;
        return Mode switch
        {
            ReminderMode.AtTime when TimeOfDay.HasValue => $"{TimeOfDay.Value:HH\\:mm}",
            ReminderMode.Interval => ru ? $"каждые {IntervalMinutes} м" : $"every {IntervalMinutes}m",
            ReminderMode.AtTimeThenInterval when TimeOfDay.HasValue => ru
                ? $"{TimeOfDay.Value:HH\\:mm} · {IntervalMinutes} м"
                : $"{TimeOfDay.Value:HH\\:mm} · {IntervalMinutes}m",
            ReminderMode.AtTimeThenInterval => ru ? $"каждые {IntervalMinutes} м" : $"every {IntervalMinutes}m",
            _ => string.Empty
        };
    }
}
