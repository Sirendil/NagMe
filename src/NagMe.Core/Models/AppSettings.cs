namespace NagMe.Core.Models;

public sealed class AppSettings
{
    private double _backgroundOpacity = 0.88;
    private double _backgroundImageOpacity = 0.40;
    private double _taskFontSize = 12.8;
    private double _ghostIdleOpacity = 0.14;
    private double _soundVolume = 0.75;
    private int _dayStartHour;
    private int _maxVisibleTasks = 10;

    public WidgetWindowMode WindowMode { get; set; } = WidgetWindowMode.DesktopPinned;

    public bool AlwaysOnTop { get; set; }

    public bool LockPosition { get; set; }

    public bool IsCompactMode { get; set; }

    public double? WindowLeft { get; set; }

    public double? WindowTop { get; set; }

    public double WindowWidth { get; set; } = 380;

    public double WindowHeight { get; set; } = 620;

    public ThemeMode Theme { get; set; } = ThemeMode.System;

    public AppLanguage Language { get; set; } = AppLanguage.Auto;

    public bool UseSystemAccentColor { get; set; } = true;

    public string AccentColorHex { get; set; } = "#0078D4";

    public string ActiveSkinId { get; set; } = "fluent-default";

    public string? BackgroundImagePath { get; set; }

    public double BackgroundImageOpacity
    {
        get => _backgroundImageOpacity;
        set => _backgroundImageOpacity = Math.Clamp(value, 0.05, 1.0);
    }

    public BackgroundStretchKind BackgroundImageStretch { get; set; } = BackgroundStretchKind.UniformToFill;

    public string? CustomFontFamily { get; set; }

    public double TaskFontSize
    {
        get => _taskFontSize;
        set => _taskFontSize = Math.Clamp(value, 10.0, 22.0);
    }

    public double BackgroundOpacity
    {
        get => _backgroundOpacity;
        set => _backgroundOpacity = Math.Clamp(value, 0.25, 1.0);
    }

    public bool DisableTransparency { get; set; }

    public bool GhostHoverMode { get; set; }

    public double GhostIdleOpacity
    {
        get => _ghostIdleOpacity;
        set => _ghostIdleOpacity = Math.Clamp(value, 0.0, 0.60);
    }

    public bool EnableGlassBlur { get; set; }

    public int MaxVisibleTasks
    {
        get => _maxVisibleTasks;
        set => _maxVisibleTasks = Math.Clamp(value, 1, 99);
    }

    public int DayStartHour
    {
        get => _dayStartHour;
        set => _dayStartHour = Math.Clamp(value, 0, 6);
    }

    public UncompletedRecurringPolicy RecurringRolloverPolicy { get; set; } =
        UncompletedRecurringPolicy.ReplaceWithoutDuplicate;

    public ReminderDisplayMode ReminderDisplay { get; set; } = ReminderDisplayMode.Both;

    public BuiltInSound DefaultSound { get; set; } = BuiltInSound.Chime;

    public string? CustomSoundPath { get; set; }

    public double SoundVolume
    {
        get => _soundVolume;
        set => _soundVolume = Math.Clamp(value, 0.0, 1.0);
    }

    public bool StartWithWindows { get; set; }

    public bool QuietModeEnabled { get; set; }

    public DateTime? QuietModeUntilUtc { get; set; }

    public bool GlobalHotkeyEnabled { get; set; } = true;

    public AppSettings Clone()
    {
        return new AppSettings
        {
            WindowMode = WindowMode,
            AlwaysOnTop = AlwaysOnTop,
            LockPosition = LockPosition,
            IsCompactMode = IsCompactMode,
            WindowLeft = WindowLeft,
            WindowTop = WindowTop,
            WindowWidth = WindowWidth,
            WindowHeight = WindowHeight,
            Theme = Theme,
            Language = Language,
            UseSystemAccentColor = UseSystemAccentColor,
            AccentColorHex = AccentColorHex,
            ActiveSkinId = ActiveSkinId,
            BackgroundImagePath = BackgroundImagePath,
            BackgroundImageOpacity = BackgroundImageOpacity,
            BackgroundImageStretch = BackgroundImageStretch,
            CustomFontFamily = CustomFontFamily,
            TaskFontSize = TaskFontSize,
            BackgroundOpacity = BackgroundOpacity,
            DisableTransparency = DisableTransparency,
            GhostHoverMode = GhostHoverMode,
            GhostIdleOpacity = GhostIdleOpacity,
            EnableGlassBlur = EnableGlassBlur,
            MaxVisibleTasks = MaxVisibleTasks,
            DayStartHour = DayStartHour,
            RecurringRolloverPolicy = RecurringRolloverPolicy,
            ReminderDisplay = ReminderDisplay,
            DefaultSound = DefaultSound,
            CustomSoundPath = CustomSoundPath,
            SoundVolume = SoundVolume,
            StartWithWindows = StartWithWindows,
            QuietModeEnabled = QuietModeEnabled,
            QuietModeUntilUtc = QuietModeUntilUtc,
            GlobalHotkeyEnabled = GlobalHotkeyEnabled
        };
    }
}
