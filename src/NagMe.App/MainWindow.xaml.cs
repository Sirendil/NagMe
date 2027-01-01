using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using NagMe.App.Interop;
using NagMe.App.Services;
using NagMe.App.ViewModels;
using NagMe.App.Views;
using NagMe.Core.Models;
using NagMe.Core.Services;
using MenuItem = System.Windows.Controls.MenuItem;
using ContextMenu = System.Windows.Controls.ContextMenu;
using Forms = System.Windows.Forms;

namespace NagMe.App;

public partial class MainWindow : Window
{
    private readonly StorageService _storage;
    private readonly SkinService _skinService;
    private readonly ThemeManager _themeManager;
    private readonly SoundPlayerService _soundPlayer;
    private readonly TrayIconService _trayService;
    private readonly bool _isSmokeTest;

    private AppSettings _settings;
    private AppDataStore _data;
    private readonly DispatcherTimer _tickTimer;
    private readonly DispatcherTimer _ghostLeaveTimer;
    private readonly DispatcherTimer _geometrySaveTimer;
    private readonly List<AlarmPopupWindow> _activePopups = new();
    private bool _isContextMenuOpen;
    private bool _isTreeAnimating;
    private Guid? _expandedTaskId;
    private TaskRowViewModel? _expandedTaskVm;
    private Guid? _inlineSubtaskParentId;
    private int _lastDoneCount;
    private int _lastTotalCount;

    private static readonly (string NameKey, string? Hex)[] QuickColorOptions =
    {
        ("Str_Color_None", null),
        ("Str_Color_Red", "#E53935"),
        ("Str_Color_Orange", "#FB8C00"),
        ("Str_Color_Yellow", "#FFEE58"),
        ("Str_Color_Green", "#00C853"),
        ("Str_Color_Cyan", "#00E5FF"),
        ("Str_Color_Blue", "#2962FF"),
        ("Str_Color_Purple", "#AA00FF"),
        ("Str_Color_Pink", "#FF4081"),
        ("Str_Color_Brown", "#8D6E63"),
        ("Str_Color_Silver", "#CFD8DC")
    };

    private static readonly string[] InlineQuickColors =
    {
        "#E53935", "#FB8C00", "#FFEE58", "#00C853", "#00E5FF",
        "#2962FF", "#AA00FF", "#FF4081", "#8D6E63", "#CFD8DC"
    };

    private bool _suppressHeaderCalendarEvent;

    private sealed class DragRowSnapshot
    {
        public required int Index { get; init; }
        public required TaskRowViewModel Vm { get; init; }
        public required Border Card { get; init; }
        public required TranslateTransform Transform { get; init; }
        public required double OriginalTop { get; init; }
        public required double Height { get; init; }
        public required System.Windows.Media.Brush OriginalBorderBrush { get; init; }
    }

    private double _expandedHeight = 620;
    private System.Windows.Point _dragStartPoint;
    private TaskRowViewModel? _dragSourceVm;
    private bool _isDragging;
    private bool _isSettlingDrag;
    private FrameworkElement? _dragCaptureElement;
    private Border? _dragSourceCard;
    private Border? _dragFloatingCard;
    private ScaleTransform? _dragFloatingScale;
    private Border? _dragNestHint;
    private double _dragGrabOffsetY;
    private double _dragCardLeft;
    private double _dragStartScrollOffset;
    private int _dragSourceIndex = -1;
    private double _dragSourceSlotHeight;
    private int _currentInsertSlot = -1;
    private int _currentNestTargetIndex = -1;
    private readonly List<DragRowSnapshot> _dragRows = new();
    private HwndSource? _hwndSource;
    private SettingsWindow? _settingsWindow;
    private bool _exiting;

    public MainWindow(
        StorageService storage,
        SkinService skinService,
        ThemeManager themeManager,
        SoundPlayerService soundPlayer,
        TrayIconService trayService,
        AppSettings settings,
        AppDataStore data,
        bool isSmokeTest = false)
    {
        InitializeComponent();

        _storage = storage;
        _skinService = skinService;
        _themeManager = themeManager;
        _soundPlayer = soundPlayer;
        _trayService = trayService;
        _settings = settings;
        _data = data;
        _isSmokeTest = isSmokeTest;

        _expandedHeight = Math.Max(320, _settings.WindowHeight);
        RestoreWindowGeometry();

        _themeManager.ThemeChanged += OnSystemThemeChanged;
        LocalizationManager.LanguageChanged += OnLanguageChanged;
        ApplyCurrentLanguageToWindow();

        _tickTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(15)
        };
        _tickTimer.Tick += (_, _) => OnHeartbeat();

        _ghostLeaveTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(220)
        };
        _ghostLeaveTimer.Tick += (_, _) =>
        {
            _ghostLeaveTimer.Stop();
            UpdateGhostOpacity();
        };

        _geometrySaveTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(600)
        };
        _geometrySaveTimer.Tick += (_, _) =>
        {
            _geometrySaveTimer.Stop();
            SaveSettings();
        };

        if (!_isSmokeTest)
        {
            Microsoft.Win32.SystemEvents.PowerModeChanged += OnPowerModeChanged;
        }

        WireTrayEvents();

        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
        Closing += OnClosing;
        LocationChanged += (_, _) => PersistWindowGeometry();
        SizeChanged += (_, _) => PersistWindowGeometry();
        HeaderBar.SizeChanged += (_, _) => UpdateDailyProgressBar(animate: false);
        TodayTasksPanel.SizeChanged += (_, _) =>
        {
            if (!_isTreeAnimating)
                ScheduleAutoFitHeight();
        };
        MouseEnter += (_, _) =>
        {
            _ghostLeaveTimer.Stop();
            UpdateGhostOpacity();
        };
        MouseLeave += (_, _) =>
        {
            if (_settings.GhostHoverMode)
            {
                _ghostLeaveTimer.Stop();
                _ghostLeaveTimer.Start();
            }
        };
        IsKeyboardFocusWithinChanged += (_, _) => UpdateGhostOpacity();
        PreviewMouseLeftButtonDown += MainWindow_PreviewMouseLeftButtonDown;
        Deactivated += (_, _) => CollapseExpandedTask();
        PreviewKeyDown += (_, ke) =>
        {
            if (ke.Key == Key.N && Keyboard.Modifiers == ModifierKeys.Control && !_settings.LockPosition && !_settings.IsCompactMode)
            {
                TabToday.IsChecked = true;
                QuickAddBox.Focus();
                QuickAddBox.CaretIndex = QuickAddBox.Text.Length;
                ke.Handled = true;
                return;
            }

            if (ke.Key == Key.Escape)
            {
                if (_isDragging)
                {
                    CancelVisualDrag();
                    ke.Handled = true;
                }
                else if (_inlineSubtaskParentId.HasValue)
                {
                    CloseInlineSubtaskBar();
                    ke.Handled = true;
                }
                else if (_expandedTaskVm != null)
                {
                    CollapseExpandedTask();
                    ke.Handled = true;
                }
            }
        };
        QuickColorPopup.Opened += (_, _) => UpdateGhostOpacity();
        QuickColorPopup.Closed += (_, _) =>
        {
            if (_settings.GhostHoverMode)
            {
                _ghostLeaveTimer.Stop();
                _ghostLeaveTimer.Start();
            }
        };
        HeaderCalendarPopup.Opened += (_, _) => UpdateGhostOpacity();
        HeaderCalendarPopup.Closed += (_, _) =>
        {
            if (_settings.GhostHoverMode)
            {
                _ghostLeaveTimer.Stop();
                _ghostLeaveTimer.Start();
            }
        };

        RefreshAllViews();
        UpdateHeaderControls();
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        DesktopWindowHelper.ApplyToolWindowAndRoundedCorners(this);
        DesktopWindowHelper.ApplyWindowMode(this, _settings.WindowMode, _settings.AlwaysOnTop);
        DesktopWindowHelper.ApplyBlurBehind(this, false, _themeManager.IsCurrentThemeDark);

        _hwndSource = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
        _hwndSource?.AddHook(WndProc);

        if (!_isSmokeTest && _settings.GlobalHotkeyEnabled)
        {
            GlobalHotkeyHelper.Register(this);
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (DesktopWindowHelper.IsWindowPosChangingMessage(msg))
        {
            bool keepBottom = _settings.WindowMode == WidgetWindowMode.DesktopPinned && !_settings.AlwaysOnTop;
            return DesktopWindowHelper.HandleWindowPosChanging(lParam, keepBottom);
        }

        if (msg == GlobalHotkeyHelper.WM_HOTKEY && wParam.ToInt32() == GlobalHotkeyHelper.HOTKEY_ID)
        {
            SummonWidget();
            handled = true;
        }

        return IntPtr.Zero;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ApplyCompactState(updateHeight: true);
        UpdateGhostOpacity(immediate: true);

        if (!_isSmokeTest)
        {
            OnHeartbeat();
            _tickTimer.Start();
        }
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!_exiting && !_isSmokeTest)
        {
            e.Cancel = true;
            Hide();
            return;
        }

        _tickTimer.Stop();
        _ghostLeaveTimer.Stop();
        _geometrySaveTimer.Stop();
        _isTreeAnimating = false;
        BeginAnimation(HeightProperty, null);
        CancelVisualDrag();
        CollapseExpandedTask(updateLayout: false);
        QuickColorPopup.IsOpen = false;
        HeaderCalendarPopup.IsOpen = false;
        if (!_isSmokeTest)
        {
            Microsoft.Win32.SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        }
        GlobalHotkeyHelper.Unregister(this);
        _themeManager.ThemeChanged -= OnSystemThemeChanged;
        LocalizationManager.LanguageChanged -= OnLanguageChanged;

        foreach (var popup in _activePopups.ToList())
        {
            popup.Close();
        }
        _settingsWindow?.Close();
    }

    public void PrepareExit()
    {
        _exiting = true;
        _geometrySaveTimer.Stop();
        _isTreeAnimating = false;
        BeginAnimation(HeightProperty, null);
        CancelVisualDrag();
        CollapseExpandedTask(updateLayout: false);
        QuickColorPopup.IsOpen = false;
        HeaderCalendarPopup.IsOpen = false;
        if (!_isSmokeTest)
        {
            Microsoft.Win32.SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        }
        try { SaveAll(); } catch { /* Ensure exit is never blocked by save error */ }
        _tickTimer.Stop();
        _ghostLeaveTimer.Stop();
        try { GlobalHotkeyHelper.Unregister(this); } catch { }
        foreach (var popup in _activePopups.ToList())
        {
            try { popup.Close(); } catch { }
        }
        try { _settingsWindow?.Close(); } catch { }
        try { Close(); } catch { }
        if (!_isSmokeTest)
        {
            System.Windows.Application.Current?.Shutdown(0);
        }
    }

    private void OnPowerModeChanged(object? sender, Microsoft.Win32.PowerModeChangedEventArgs e)
    {
        if (e.Mode == Microsoft.Win32.PowerModes.Resume)
        {
            Dispatcher.BeginInvoke(OnHeartbeat);
        }
    }

    private void OnSystemThemeChanged()
    {
        _trayService.UpdateAccentColor(_themeManager.CurrentAccentColor);
        DesktopWindowHelper.ApplyBlurBehind(this, false, _themeManager.IsCurrentThemeDark);
    }

    private void OnLanguageChanged()
    {
        ApplyCurrentLanguageToWindow();
        RefreshAllViews();
        UpdateHeaderControls();
    }

    private void ApplyCurrentLanguageToWindow()
    {
        var xmlLang = XmlLanguage.GetLanguage(LocalizationCore.CurrentLanguageTag);
        Language = xmlLang;
        if (HeaderCalendar != null)
            HeaderCalendar.Language = xmlLang;
    }

    private void WireTrayEvents()
    {
        _trayService.ShowOrFocusRequested += SummonWidget;
        _trayService.ToggleVisibilityRequested += () =>
        {
            if (IsVisible) Hide();
            else SummonWidget();
        };
        _trayService.ToggleCompactRequested += () => ToggleCompactMode();
        _trayService.ToggleGhostModeRequested += () => ToggleGhostMode();
        _trayService.WindowModeRequested += SetWindowMode;
        _trayService.ToggleTopmostRequested += () =>
        {
            ToggleAlwaysOnTop();
        };
        _trayService.ToggleLockPositionRequested += () => ToggleLockPosition();
        _trayService.SetQuietModeRequested += ApplyQuietMode;
        _trayService.OpenSettingsRequested += OpenSettings;
        _trayService.ExitRequested += () => Dispatcher.BeginInvoke(PrepareExit);
    }

    public void SummonWidget()
    {
        if (!IsVisible)
            Show();

        Activate();
        UpdateGhostOpacity();
    }

    private void RestoreWindowGeometry()
    {
        var work = SystemParameters.WorkArea;
        Width = Math.Clamp(_settings.WindowWidth, 310, Math.Max(360, work.Width));
        Height = _settings.IsCompactMode
            ? 240
            : Math.Clamp(_expandedHeight, 260, work.Height);

        if (!_settings.WindowLeft.HasValue || !_settings.WindowTop.HasValue)
        {
            Left = work.Right - Width - 20;
            Top = work.Top + 20;
        }
        else
        {
            Left = Math.Clamp(_settings.WindowLeft.Value, work.Left - Width + 80, work.Right - 80);
            Top = Math.Clamp(_settings.WindowTop.Value, work.Top, work.Bottom - 50);
        }
    }

    private void PersistWindowGeometry()
    {
        if (!IsLoaded)
            return;

        _settings.WindowLeft = Left;
        _settings.WindowTop = Top;
        _settings.WindowWidth = Width;
        if (!_settings.IsCompactMode && TabToday.IsChecked != true)
        {
            _expandedHeight = Height;
            _settings.WindowHeight = Height;
        }

        if (!_isSmokeTest)
        {
            _geometrySaveTimer.Stop();
            _geometrySaveTimer.Start();
        }
    }

    private DateOnly Today => DayRolloverService.GetLogicalDate(DateTime.Now, _settings.DayStartHour);

    private void OnHeartbeat()
    {
        var localNow = DateTime.Now;
        var utcNow = DateTime.UtcNow;

        bool rolled = DayRolloverService.ProcessDayRollover(_data, _settings, localNow, utcNow);
        bool wasQuiet = _settings.QuietModeEnabled || _settings.QuietModeUntilUtc.HasValue;
        var fired = ReminderEngine.EvaluateDueReminders(_data, _settings, localNow, utcNow);
        bool nowQuiet = ReminderEngine.IsQuietModeActive(_settings, utcNow);

        if (rolled || fired.Count > 0 || wasQuiet != nowQuiet)
        {
            SaveData();
            if (wasQuiet != nowQuiet)
                SaveSettings();

            RefreshAllViews();
            UpdateHeaderControls();
        }

        if (fired.Count > 0)
        {
            HandleFiredReminders(fired);
        }
    }

    private void HandleFiredReminders(List<FiredReminder> fired)
    {
        // Play sound once for the batch (uses first reminder override if present)
        var first = fired[0];
        _soundPlayer.PlayReminderSound(
            _storage.SoundsDirectory,
            _settings,
            first.SoundOverride,
            first.CustomSoundPathOverride);

        foreach (var r in fired)
        {
            if (_settings.ReminderDisplay is ReminderDisplayMode.Both or ReminderDisplayMode.WindowsNotificationOnly)
            {
                var subtitle = r.MissedCount > 1
                    ? LocalizationManager.Format("Str_Tray_MissedSuffix", r.Title, r.MissedCount)
                    : r.Title;
                _trayService.ShowNotification(LocalizationManager.Get("Str_Tray_DefaultAlertTitle"), subtitle);
            }

            if (_settings.ReminderDisplay is ReminderDisplayMode.Both or ReminderDisplayMode.PopupOnly)
            {
                var existingPopup = _activePopups.FirstOrDefault(p => p.Reminder.TaskId == r.TaskId);
                var effectiveReminder = r;
                if (existingPopup != null)
                {
                    effectiveReminder = r with { MissedCount = existingPopup.Reminder.MissedCount + r.MissedCount };
                    _activePopups.Remove(existingPopup);
                    existingPopup.Close();
                }

                var popup = new AlarmPopupWindow(effectiveReminder, _activePopups.Count);
                popup.CompleteRequested += taskId =>
                {
                    TaskTreeService.SetCompleted(_data.Tasks, taskId, true, DateTime.UtcNow);
                    SaveData();
                    RefreshAllViews();
                };
                popup.SnoozeRequested += (taskId, mins) =>
                {
                    var task = TaskTreeService.FindById(_data.Tasks, taskId);
                    if (task != null)
                    {
                        ReminderEngine.Snooze(task, mins, DateTime.UtcNow);
                        SaveData();
                        RefreshAllViews();
                    }
                };
                popup.DisableRequested += taskId =>
                {
                    var task = TaskTreeService.FindById(_data.Tasks, taskId);
                    if (task != null)
                    {
                        ReminderEngine.DisableReminder(task);
                        SaveData();
                        RefreshAllViews();
                    }
                };
                popup.Dismissed += p =>
                {
                    _activePopups.Remove(p);
                    for (int i = 0; i < _activePopups.Count; i++)
                    {
                        _activePopups[i].PositionBottomRight(i);
                    }
                };

                _activePopups.Add(popup);
                popup.Show();
            }
        }
    }

    private void RefreshAllViews(bool skipAutoFit = false)
    {
        var today = Today;

        // Date header
        var dt = today.ToDateTime(TimeOnly.MinValue);
        var culture = LocalizationCore.CurrentCulture;
        var datePattern = LocalizationCore.IsRussian ? "ddd, d MMM" : "ddd, MMM d";
        var formatted = dt.ToString(datePattern, culture);
        DateTitleText.Text = char.ToUpper(formatted[0], culture) + formatted[1..];

        // TODAY tasks (Active && ScheduledDate <= today)
        var todayRoots = _data.Tasks
            .Where(t => t.Status == TaskStatusKind.Active && t.ScheduledDate <= today)
            .OrderBy(t => t.SortOrder)
            .ThenBy(t => t.CreatedLogicalDate)
            .ToList();

        var flatToday = new List<TaskRowViewModel>();
        foreach (var root in todayRoots)
        {
            FlattenTask(root, 0, today, flatToday, isFuture: false);
        }
        TodayTasksList.ItemsSource = flatToday;
        TodayEmptyText.Visibility = flatToday.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        int doneCount = todayRoots.Count(t => t.IsCompleted);
        int totalCount = todayRoots.Count;
        int remainingCount = totalCount - doneCount;
        HeaderCountText.Text = $"{doneCount}/{totalCount}";
        TabTodayLabel.Text = remainingCount > 0
            ? LocalizationManager.Format("Str_Tab_TodayCount", remainingCount)
            : LocalizationManager.Get("Str_Tab_Today");
        ArchiveDoneBtn.Visibility = doneCount > 0 ? Visibility.Visible : Visibility.Collapsed;
        ArchiveDoneBtn.Content = LocalizationManager.Format("Str_ArchiveDone", doneCount);
        _lastDoneCount = doneCount;
        _lastTotalCount = totalCount;
        UpdateDailyProgressBar(animate: IsLoaded && !_isSmokeTest);

        // UPCOMING future tasks
        var upcomingRoots = _data.Tasks
            .Where(t => t.Status == TaskStatusKind.Active && t.ScheduledDate > today)
            .OrderBy(t => t.ScheduledDate)
            .ThenBy(t => t.SortOrder)
            .ToList();

        var upcomingVms = new List<TaskRowViewModel>();
        DateOnly? lastUpcomingDate = null;
        foreach (var task in upcomingRoots)
        {
            string header = "";
            if (lastUpcomingDate != task.ScheduledDate)
            {
                header = FormatDateHeading(task.ScheduledDate, today);
                lastUpcomingDate = task.ScheduledDate;
            }
            var (sc, st) = TaskTreeService.GetSubtaskProgress(task);
            upcomingVms.Add(new TaskRowViewModel
            {
                Item = task,
                Depth = 0,
                SubtaskCompleted = sc,
                SubtaskTotal = st,
                GroupHeader = header,
                IsFutureScheduled = true
            });
        }
        UpcomingList.ItemsSource = upcomingVms;
        UpcomingEmptyText.Visibility = upcomingVms.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        // RECURRING rules
        var ruleVms = _data.RecurrenceRules
            .OrderByDescending(r => r.IsEnabled)
            .ThenBy(r => r.Title)
            .Select(r => new RecurrenceRuleRowViewModel { Rule = r })
            .ToList();
        RulesList.ItemsSource = ruleVms;
        RulesEmptyText.Visibility = ruleVms.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        // DEFERRED tasks
        var deferredFilter = DeferredSearchBox.Text.Trim();
        var deferredAll = _data.Tasks
            .Where(t => t.Status == TaskStatusKind.Deferred)
            .OrderBy(t => t.Title)
            .ToList();

        TabDeferredLabel.Text = deferredAll.Count > 0
            ? LocalizationManager.Format("Str_Tab_DeferredShort", deferredAll.Count)
            : LocalizationManager.Get("Str_Tab_Deferred");

        var deferredFiltered = string.IsNullOrEmpty(deferredFilter)
            ? deferredAll
            : deferredAll.Where(t =>
                t.Title.Contains(deferredFilter, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrEmpty(t.Notes) && t.Notes.Contains(deferredFilter, StringComparison.OrdinalIgnoreCase))).ToList();

        var deferredVms = deferredFiltered.Select(t =>
        {
            var (sc, st) = TaskTreeService.GetSubtaskProgress(t);
            return new TaskRowViewModel
            {
                Item = t,
                Depth = 0,
                SubtaskCompleted = sc,
                SubtaskTotal = st
            };
        }).ToList();
        DeferredList.ItemsSource = deferredVms;
        DeferredEmptyText.Text = !string.IsNullOrEmpty(deferredFilter)
            ? LocalizationManager.Get("Str_Deferred_NoMatches")
            : LocalizationManager.Get("Str_Deferred_Empty");
        DeferredEmptyText.Visibility = deferredVms.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        // ARCHIVE tasks
        var archived = _data.Tasks
            .Where(t => t.Status == TaskStatusKind.Archived)
            .OrderByDescending(t => t.ArchivedLogicalDate ?? t.ScheduledDate)
            .ThenBy(t => t.Title)
            .ToList();

        var archiveVms = new List<TaskRowViewModel>();
        DateOnly? lastArchDate = null;
        foreach (var task in archived)
        {
            var archDate = task.ArchivedLogicalDate ?? task.ScheduledDate;
            string header = "";
            if (lastArchDate != archDate)
            {
                header = FormatDateHeading(archDate, today);
                lastArchDate = archDate;
            }
            archiveVms.Add(new TaskRowViewModel
            {
                Item = task,
                Depth = 0,
                GroupHeader = header
            });
        }
        ArchiveList.ItemsSource = archiveVms;
        ArchiveEmptyText.Visibility = archiveVms.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        // Re-sync expanded card state across refreshed view models
        if (_expandedTaskId.HasValue)
        {
            var found = flatToday.FirstOrDefault(vm => vm.Item.Id == _expandedTaskId.Value)
                        ?? upcomingVms.FirstOrDefault(vm => vm.Item.Id == _expandedTaskId.Value)
                        ?? deferredVms.FirstOrDefault(vm => vm.Item.Id == _expandedTaskId.Value)
                        ?? archiveVms.FirstOrDefault(vm => vm.Item.Id == _expandedTaskId.Value);
            if (found != null)
            {
                found.IsDetailExpanded = true;
                _expandedTaskVm = found;
            }
            else
            {
                _expandedTaskId = null;
                _expandedTaskVm = null;
            }
        }
        else
        {
            _expandedTaskVm = null;
        }

        if (!skipAutoFit)
        {
            ScheduleAutoFitHeight();
        }
    }

    private static void FlattenTask(
        TaskItem node,
        int depth,
        DateOnly today,
        List<TaskRowViewModel> output,
        bool isFuture,
        string? inheritedColorTag = null)
    {
        var (sc, st) = TaskTreeService.GetSubtaskProgress(node);
        output.Add(new TaskRowViewModel
        {
            Item = node,
            Depth = depth,
            InheritedColorTag = inheritedColorTag,
            CarryoverDays = depth == 0 ? DayRolloverService.GetCarryoverDays(node, today) : 0,
            SubtaskCompleted = sc,
            SubtaskTotal = st,
            IsFutureScheduled = isFuture
        });

        string? nextInherited = !string.IsNullOrWhiteSpace(node.ColorTag) ? node.ColorTag : inheritedColorTag;
        if (node.IsExpanded && depth < TaskTreeService.MaxSubtaskDepth)
        {
            foreach (var child in node.Subtasks.OrderBy(s => s.SortOrder))
            {
                FlattenTask(child, depth + 1, today, output, isFuture, nextInherited);
            }
        }
    }

    private static string FormatDateHeading(DateOnly date, DateOnly today)
    {
        if (date == today) return LocalizationManager.Get("Str_Common_Today");
        if (date == today.AddDays(1)) return LocalizationManager.Get("Str_Common_Tomorrow");
        if (date == today.AddDays(-1)) return LocalizationManager.Get("Str_Common_Yesterday");
        var fmt = LocalizationCore.IsRussian ? "d MMMM yyyy, ddd" : "ddd, MMM d, yyyy";
        return date.ToDateTime(TimeOnly.MinValue).ToString(fmt, LocalizationCore.CurrentCulture);
    }

    private void UpdateHeaderControls()
    {
        bool quietActive = ReminderEngine.IsQuietModeActive(_settings, DateTime.UtcNow);
        bool compact = _settings.IsCompactMode;

        var transparentBrush = System.Windows.Media.Brushes.Transparent;
        var accentSubtleBrush = (System.Windows.Media.Brush)FindResource("AccentSubtleBrush");
        var warningSubtleBrush = (System.Windows.Media.Brush)FindResource("WarningSubtleBrush");

        QuietBtn.Content = quietActive ? "\uE7ED" : "\uEA8F";
        QuietBtn.Foreground = (System.Windows.Media.Brush)FindResource(quietActive ? "WarningBrush" : "TextSecondaryBrush");
        QuietBtn.Background = quietActive ? warningSubtleBrush : transparentBrush;

        QuietBanner.Visibility = quietActive && !compact ? Visibility.Visible : Visibility.Collapsed;
        if (quietActive)
        {
            if (_settings.QuietModeUntilUtc.HasValue)
            {
                var left = _settings.QuietModeUntilUtc.Value - DateTime.UtcNow;
                int mins = Math.Max(1, (int)Math.Ceiling(left.TotalMinutes));
                QuietBannerText.Text = LocalizationManager.Format("Str_Main_QuietBannerMinutes", mins);
            }
            else
            {
                QuietBannerText.Text = LocalizationManager.Get("Str_Main_QuietBannerActive");
            }
        }

        bool isDesktop = _settings.WindowMode == WidgetWindowMode.DesktopPinned && !_settings.AlwaysOnTop;
        ModeBtn.Content = isDesktop ? "\uE7F4" : "\uE8A7";
        ModeBtn.ToolTip = LocalizationManager.Get(isDesktop ? "Str_Main_ModeDesktopTooltip" : "Str_Main_ModeFloatingTooltip");
        ModeBtn.Background = transparentBrush;

        PinTopBtn.Content = _settings.AlwaysOnTop ? "\uE840" : "\uE718";
        PinTopBtn.Foreground = (System.Windows.Media.Brush)FindResource(_settings.AlwaysOnTop ? "AccentBrush" : "TextSecondaryBrush");
        PinTopBtn.Background = _settings.AlwaysOnTop ? accentSubtleBrush : transparentBrush;
        PinTopBtn.ToolTip = LocalizationManager.Get(_settings.AlwaysOnTop ? "Str_Main_PinOnTooltip" : "Str_Main_PinOffTooltip");

        bool locked = _settings.LockPosition;
        LockBtn.Content = locked ? "\uE72E" : "\uE785";
        LockBtn.Foreground = (System.Windows.Media.Brush)FindResource(locked ? "AccentBrush" : "TextSecondaryBrush");
        LockBtn.Background = locked ? accentSubtleBrush : transparentBrush;
        LockBtn.ToolTip = LocalizationManager.Get(locked ? "Str_Main_LockOnTooltip" : "Str_Main_LockOffTooltip");
        HeaderBar.Cursor = locked ? System.Windows.Input.Cursors.Arrow : System.Windows.Input.Cursors.SizeAll;

        BodyPanel.IsHitTestVisible = !locked;
        if (locked)
        {
            QuickColorPopup.IsOpen = false;
            HeaderCalendarPopup.IsOpen = false;
            CloseInlineSubtaskBar(updateLayout: false);
            CollapseExpandedTask(updateLayout: false);
        }

        GhostBtn.Content = _settings.GhostHoverMode ? "\uED1A" : "\uE890";
        GhostBtn.Foreground = (System.Windows.Media.Brush)FindResource(_settings.GhostHoverMode ? "AccentBrush" : "TextSecondaryBrush");
        GhostBtn.Background = _settings.GhostHoverMode ? accentSubtleBrush : transparentBrush;
        GhostBtn.ToolTip = LocalizationManager.Get(_settings.GhostHoverMode ? "Str_Main_GhostOnTooltip" : "Str_Main_GhostOffTooltip");

        CompactBtn.Content = compact ? "\uE922" : "\uE921";
        CompactBtn.Foreground = (System.Windows.Media.Brush)FindResource(compact ? "AccentBrush" : "TextSecondaryBrush");
        CompactBtn.Background = compact ? accentSubtleBrush : transparentBrush;
        CompactBtn.ToolTip = LocalizationManager.Get(compact ? "Str_Main_CompactOnTooltip" : "Str_Main_CompactOffTooltip");

        // Keep all 7 top toolbar icons visible in both normal and compact modes
        QuietBtn.Visibility = Visibility.Visible;
        ModeBtn.Visibility = Visibility.Visible;
        PinTopBtn.Visibility = Visibility.Visible;
        LockBtn.Visibility = Visibility.Visible;
        GhostBtn.Visibility = Visibility.Visible;
        CompactBtn.Visibility = Visibility.Visible;
        SettingsBtn.Visibility = Visibility.Visible;

        double btnSize = compact ? 24 : 28;
        double btnFont = compact ? 11.5 : 13;
        foreach (var b in new[] { QuietBtn, ModeBtn, PinTopBtn, LockBtn, GhostBtn, CompactBtn, SettingsBtn })
        {
            b.Width = btnSize;
            b.Height = btnSize;
            b.FontSize = btnFont;
        }
        DateTitleText.FontSize = compact ? 12.5 : 14.5;
        HeaderBar.Padding = compact ? new Thickness(10, 6, 6, 4) : new Thickness(14, 10, 8, 10);

        bool isTodayActive = TabToday.IsChecked == true;
        bool canResize = !locked;
        ResizeRight.IsEnabled = canResize;
        ResizeRight.IsHitTestVisible = canResize;
        ResizeBottom.IsEnabled = canResize && !compact && !isTodayActive;
        ResizeBottom.IsHitTestVisible = ResizeBottom.IsEnabled;
        ResizeCorner.IsEnabled = canResize && !compact && !isTodayActive;
        ResizeCorner.IsHitTestVisible = ResizeCorner.IsEnabled;

        _trayService.UpdateState(_settings, quietActive);
        _settingsWindow?.SyncFromSettings();
    }

    private void ApplyCompactState(bool updateHeight)
    {
        bool compact = _settings.IsCompactMode;
        BodyPanel.Visibility = Visibility.Visible;
        NavTabsBorder.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        QuickAddBar.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        VisibleCountBar.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        TodayView.Margin = compact ? new Thickness(8, 2, 8, 6) : new Thickness(12, 0, 12, 8);
        TodayEmptyText.Margin = compact ? new Thickness(0, 10, 0, 10) : new Thickness(0, 22, 0, 14);

        if (compact)
        {
            CloseInlineSubtaskBar(updateLayout: false);
            if (updateHeight && Height >= 220 && TabToday.IsChecked != true)
            {
                _expandedHeight = Height;
                _settings.WindowHeight = Height;
            }

            TabToday.IsChecked = true;
            TodayView.Visibility = Visibility.Visible;
            ScheduleView.Visibility = Visibility.Collapsed;
            DeferredView.Visibility = Visibility.Collapsed;
            ArchiveView.Visibility = Visibility.Collapsed;
        }

        UpdateHeaderControls();
        UpdateVisibleCountControls();
        if (TabToday.IsChecked == true)
        {
            ScheduleAutoFitHeight();
        }
        else if (updateHeight)
        {
            MinHeight = 220;
            Height = Math.Clamp(_expandedHeight, 320, SystemParameters.WorkArea.Height);
        }
    }

    private bool _compactRetryPending;
    private bool _animateNextFit;

    private void ScheduleAutoFitHeight(bool animate = false)
    {
        if (!IsLoaded || TabToday.IsChecked != true || _isTreeAnimating)
            return;

        if (animate)
            _animateNextFit = true;

        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
        {
            bool shouldAnimate = _animateNextFit;
            _animateNextFit = false;
            FitHeightToContent(shouldAnimate);
        }));
    }

    private double ComputeFitHeight(out bool needsScroll, out bool missingContainers, ISet<Guid>? excludedIds = null)
    {
        HeaderBar.UpdateLayout();
        QuietBanner.UpdateLayout();
        NavTabsBorder.UpdateLayout();
        QuickAddBar.UpdateLayout();
        VisibleCountBar.UpdateLayout();
        TodayTasksPanel.UpdateLayout();
        TodayTasksList.UpdateLayout();

        double horizontalPad = TodayView.Margin.Left + TodayView.Margin.Right + 2;
        double availableWidth = Math.Max(120, Width - horizontalPad);

        double chromeH = HeaderBar.ActualHeight > 0 ? HeaderBar.ActualHeight : HeaderBar.DesiredSize.Height;

        if (QuietBanner.Visibility == Visibility.Visible)
        {
            chromeH += (QuietBanner.ActualHeight > 0 ? QuietBanner.ActualHeight : QuietBanner.DesiredSize.Height)
                       + QuietBanner.Margin.Top + QuietBanner.Margin.Bottom;
        }
        if (NavTabsBorder.Visibility == Visibility.Visible)
        {
            chromeH += (NavTabsBorder.ActualHeight > 0 ? NavTabsBorder.ActualHeight : NavTabsBorder.DesiredSize.Height)
                       + NavTabsBorder.Margin.Top + NavTabsBorder.Margin.Bottom;
        }
        if (QuickAddBar.Visibility == Visibility.Visible)
        {
            chromeH += (QuickAddBar.ActualHeight > 0 ? QuickAddBar.ActualHeight : QuickAddBar.DesiredSize.Height)
                       + QuickAddBar.Margin.Top + QuickAddBar.Margin.Bottom;
        }
        if (InlineSubtaskBar.Visibility == Visibility.Visible)
        {
            chromeH += (InlineSubtaskBar.ActualHeight > 0 ? InlineSubtaskBar.ActualHeight : InlineSubtaskBar.DesiredSize.Height)
                       + InlineSubtaskBar.Margin.Top + InlineSubtaskBar.Margin.Bottom;
        }
        if (VisibleCountBar.Visibility == Visibility.Visible)
        {
            chromeH += (VisibleCountBar.ActualHeight > 0 ? VisibleCountBar.ActualHeight : VisibleCountBar.DesiredSize.Height)
                       + VisibleCountBar.Margin.Top + VisibleCountBar.Margin.Bottom;
        }

        var work = SystemParameters.WorkArea;
        double availableBelowTop = Math.Max(220, work.Bottom - Top - 12);
        double maxScreenHeight = Math.Min(Math.Max(220, work.Height - 24), availableBelowTop);

        var activeRows = new List<(int ContainerIndex, int Depth)>();
        for (int i = 0; i < TodayTasksList.Items.Count; i++)
        {
            if (TodayTasksList.Items[i] is not TaskRowViewModel vm)
                continue;
            if (excludedIds != null && excludedIds.Contains(vm.Item.Id))
                continue;
            activeRows.Add((i, vm.Depth));
        }

        int limit = Math.Clamp(_settings.MaxVisibleTasks, 1, 99);
        var (totalRoots, includedCount) = TaskTreeService.ComputeVisibleRootWindow(
            activeRows.Select(r => r.Depth).ToList(),
            limit);

        bool scrollByRootLimit = totalRoots > limit;
        missingContainers = false;
        double contentH;

        double MeasureIncludedRows(double width, out bool anyMissing)
        {
            anyMissing = false;
            double sum = 0;
            for (int i = 0; i < includedCount; i++)
            {
                int containerIdx = activeRows[i].ContainerIndex;
                if (TodayTasksList.ItemContainerGenerator.ContainerFromIndex(containerIdx) is FrameworkElement container)
                {
                    container.Measure(new System.Windows.Size(width, double.PositiveInfinity));
                    double h = container.DesiredSize.Height > 0 ? container.DesiredSize.Height : container.ActualHeight;
                    sum += h;
                }
                else
                {
                    anyMissing = true;
                    break;
                }
            }
            return sum;
        }

        if (totalRoots == 0)
        {
            TodayTasksPanel.Measure(new System.Windows.Size(availableWidth, double.PositiveInfinity));
            contentH = TodayTasksPanel.DesiredSize.Height;
        }
        else
        {
            double itemWidth = scrollByRootLimit ? Math.Max(100, availableWidth - 16) : availableWidth;
            contentH = MeasureIncludedRows(itemWidth, out missingContainers);

            if (missingContainers || contentH <= 0)
            {
                TodayTasksPanel.Measure(new System.Windows.Size(availableWidth, double.PositiveInfinity));
                contentH = TodayTasksPanel.DesiredSize.Height;
            }
        }

        double desiredHeight = Math.Ceiling(chromeH + contentH + TodayView.Margin.Top + TodayView.Margin.Bottom + 4);
        needsScroll = scrollByRootLimit || desiredHeight > maxScreenHeight;

        // If screen height triggered scrolling, re-measure with scrollbar width reserved
        if (needsScroll && !scrollByRootLimit && totalRoots > 0 && !missingContainers)
        {
            double remeasured = MeasureIncludedRows(Math.Max(100, availableWidth - 16), out bool reMissing);
            if (!reMissing && remeasured > 0)
            {
                contentH = remeasured;
                desiredHeight = Math.Ceiling(chromeH + contentH + TodayView.Margin.Top + TodayView.Margin.Bottom + 4);
            }
        }

        return Math.Clamp(desiredHeight, 68, maxScreenHeight);
    }

    private void FitHeightToContent(bool animate = false)
    {
        if (!IsLoaded || TabToday.IsChecked != true || _isTreeAnimating)
            return;

        double targetHeight = ComputeFitHeight(out bool needsScroll, out bool missingContainers);

        if (missingContainers && !_compactRetryPending)
        {
            _compactRetryPending = true;
            Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() =>
            {
                _compactRetryPending = false;
                FitHeightToContent(animate);
            }));
        }

        TodayScrollViewer.VerticalScrollBarVisibility = needsScroll
            ? ScrollBarVisibility.Auto
            : ScrollBarVisibility.Hidden;
        TodayTasksPanel.Margin = needsScroll
            ? new Thickness(0, 0, 8, 0)
            : new Thickness(0);

        UpdateVisibleCountControls();

        MinHeight = 68;
        if (animate && !_isSmokeTest)
        {
            AnimateWindowHeight(targetHeight, 190);
        }
        else
        {
            BeginAnimation(HeightProperty, null);
            if (Math.Abs(Height - targetHeight) > 0.5)
            {
                Height = targetHeight;
            }
        }
    }

    private void AnimateWindowHeight(double targetHeight, double durationMs, Action? onCompleted = null)
    {
        if (_isSmokeTest || Math.Abs(Height - targetHeight) <= 0.5)
        {
            BeginAnimation(HeightProperty, null);
            Height = targetHeight;
            onCompleted?.Invoke();
            return;
        }

        var anim = new DoubleAnimation
        {
            From = Height,
            To = targetHeight,
            Duration = TimeSpan.FromMilliseconds(durationMs),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        anim.Completed += (_, _) =>
        {
            BeginAnimation(HeightProperty, null);
            Height = targetHeight;
            onCompleted?.Invoke();
        };
        BeginAnimation(HeightProperty, anim);
    }

    private void UpdateVisibleCountControls()
    {
        if (MaxVisibleBox == null || VisibleCountLabel == null || DecVisibleBtn == null || IncVisibleBtn == null)
            return;

        int limit = Math.Clamp(_settings.MaxVisibleTasks, 1, 99);
        int totalRoots = TodayTasksList.Items.OfType<TaskRowViewModel>().Count(vm => vm.Depth == 0);

        if (!MaxVisibleBox.IsKeyboardFocused)
        {
            MaxVisibleBox.Text = limit.ToString();
        }

        DecVisibleBtn.IsEnabled = limit > 1;
        IncVisibleBtn.IsEnabled = limit < 99;
        VisibleCountLabel.Text = totalRoots > limit
            ? LocalizationManager.Format("Str_Visible_LabelTotal", totalRoots)
            : LocalizationManager.Get("Str_Visible_Label");
    }

    private void SetMaxVisibleTasks(int value)
    {
        int clamped = Math.Clamp(value, 1, 99);
        _settings.MaxVisibleTasks = clamped;
        MaxVisibleBox.Text = clamped.ToString();
        SaveSettings();
        UpdateVisibleCountControls();
        ScheduleAutoFitHeight();
    }

    private void DecVisible_Click(object sender, RoutedEventArgs e) =>
        SetMaxVisibleTasks(_settings.MaxVisibleTasks - 1);

    private void IncVisible_Click(object sender, RoutedEventArgs e) =>
        SetMaxVisibleTasks(_settings.MaxVisibleTasks + 1);

    private void MaxVisibleBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        e.Handled = !e.Text.All(char.IsDigit);
    }

    private void MaxVisibleBox_Pasting(object sender, DataObjectPastingEventArgs e)
    {
        if (e.DataObject.GetDataPresent(System.Windows.DataFormats.Text))
        {
            var text = e.DataObject.GetData(System.Windows.DataFormats.Text) as string ?? "";
            if (string.IsNullOrEmpty(text) || !text.All(char.IsDigit))
                e.CancelCommand();
        }
        else
        {
            e.CancelCommand();
        }
    }

    private void MaxVisibleBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            CommitMaxVisibleFromBox();
            Keyboard.ClearFocus();
            e.Handled = true;
        }
        else if (e.Key == Key.Up)
        {
            SetMaxVisibleTasks(_settings.MaxVisibleTasks + 1);
            e.Handled = true;
        }
        else if (e.Key == Key.Down)
        {
            SetMaxVisibleTasks(_settings.MaxVisibleTasks - 1);
            e.Handled = true;
        }
    }

    private void MaxVisibleBox_LostFocus(object sender, RoutedEventArgs e)
    {
        CommitMaxVisibleFromBox();
    }

    private void CommitMaxVisibleFromBox()
    {
        if (int.TryParse(MaxVisibleBox.Text.Trim(), out int parsed))
        {
            SetMaxVisibleTasks(parsed);
        }
        else
        {
            MaxVisibleBox.Text = _settings.MaxVisibleTasks.ToString();
        }
    }

    private void ApplyWindowBehavior()
    {
        DesktopWindowHelper.ApplyWindowMode(this, _settings.WindowMode, _settings.AlwaysOnTop);
        DesktopWindowHelper.ApplyBlurBehind(this, false, _themeManager.IsCurrentThemeDark);

        if (!_isSmokeTest)
        {
            if (_settings.GlobalHotkeyEnabled)
                GlobalHotkeyHelper.Register(this);
            else
                GlobalHotkeyHelper.Unregister(this);
        }

        UpdateHeaderControls();
        UpdateGhostOpacity();
    }

    private void ToggleGhostMode()
    {
        _settings.GhostHoverMode = !_settings.GhostHoverMode;
        UpdateHeaderControls();
        UpdateGhostOpacity();
        SaveSettings();
    }

    private void UpdateGhostOpacity(bool immediate = false)
    {
        GhostHitShield.Visibility = _settings.GhostHoverMode ? Visibility.Visible : Visibility.Collapsed;

        bool keepVisible = !_settings.GhostHoverMode ||
                           IsMouseOver ||
                           IsKeyboardFocusWithin ||
                           QuickColorPopup.IsOpen ||
                           HeaderCalendarPopup.IsOpen ||
                           _expandedTaskVm != null ||
                           _isContextMenuOpen ||
                           _isDragging;

        double target = keepVisible ? 1.0 : Math.Clamp(_settings.GhostIdleOpacity, 0.0, 0.60);

        if (immediate || _isSmokeTest)
        {
            RootBorder.BeginAnimation(UIElement.OpacityProperty, null);
            RootBorder.Opacity = target;
            return;
        }

        if (Math.Abs(RootBorder.Opacity - target) < 0.005)
            return;

        var anim = new DoubleAnimation
        {
            To = target,
            Duration = TimeSpan.FromMilliseconds(target > RootBorder.Opacity ? 150 : 260),
            EasingFunction = new CubicEase
            {
                EasingMode = target > RootBorder.Opacity ? EasingMode.EaseOut : EasingMode.EaseInOut
            }
        };
        RootBorder.BeginAnimation(UIElement.OpacityProperty, anim);
    }

    private void SetWindowMode(WidgetWindowMode mode)
    {
        _settings.WindowMode = mode;
        if (mode == WidgetWindowMode.DesktopPinned)
        {
            _settings.AlwaysOnTop = false;
        }
        ApplyWindowBehavior();
        SaveSettings();
    }

    private void ToggleAlwaysOnTop()
    {
        _settings.AlwaysOnTop = !_settings.AlwaysOnTop;
        if (_settings.AlwaysOnTop)
        {
            _settings.WindowMode = WidgetWindowMode.Floating;
        }
        ApplyWindowBehavior();
        SaveSettings();
    }

    private void ToggleCompactMode()
    {
        _settings.IsCompactMode = !_settings.IsCompactMode;
        ApplyCompactState(updateHeight: true);
        SaveSettings();
    }

    private void ToggleLockPosition()
    {
        _settings.LockPosition = !_settings.LockPosition;
        UpdateHeaderControls();
        SaveSettings();
    }

    private void ApplyQuietMode(int? minutes)
    {
        if (minutes == null)
        {
            _settings.QuietModeEnabled = false;
            _settings.QuietModeUntilUtc = null;
        }
        else if (minutes < 0)
        {
            _settings.QuietModeEnabled = true;
            _settings.QuietModeUntilUtc = null;
        }
        else
        {
            _settings.QuietModeEnabled = true;
            _settings.QuietModeUntilUtc = DateTime.UtcNow.AddMinutes(minutes.Value);
        }

        SaveSettings();
        UpdateHeaderControls();
    }

    // Header actions
    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed && !_settings.LockPosition)
        {
            DragMove();
        }
    }

    private void QuietBtn_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu();
        menu.Items.Add(MakeQuietMenuItem(LocalizationManager.Get("Str_Quiet_TurnOff"), null));
        menu.Items.Add(new Separator());
        menu.Items.Add(MakeQuietMenuItem(LocalizationManager.Get("Str_Quiet_30m"), 30));
        menu.Items.Add(MakeQuietMenuItem(LocalizationManager.Get("Str_Quiet_1h"), 60));
        menu.Items.Add(MakeQuietMenuItem(LocalizationManager.Get("Str_Quiet_2h"), 120));
        menu.Items.Add(MakeQuietMenuItem(LocalizationManager.Get("Str_Quiet_UntilOff"), -1));
        menu.Opened += (_, _) => { _isContextMenuOpen = true; UpdateGhostOpacity(); };
        menu.Closed += (_, _) =>
        {
            _isContextMenuOpen = false;
            if (_settings.GhostHoverMode)
            {
                _ghostLeaveTimer.Stop();
                _ghostLeaveTimer.Start();
            }
        };
        menu.PlacementTarget = QuietBtn;
        menu.IsOpen = true;
    }

    private MenuItem MakeQuietMenuItem(string header, int? minutes)
    {
        var item = new MenuItem { Header = header };
        item.Click += (_, _) => ApplyQuietMode(minutes);
        return item;
    }

    private void DateCalendarBtn_Click(object sender, RoutedEventArgs e)
    {
        if (HeaderCalendarPopup.IsOpen)
        {
            HeaderCalendarPopup.IsOpen = false;
            return;
        }

        _suppressHeaderCalendarEvent = true;
        HeaderCalendar.SelectedDate = null;
        HeaderCalendar.DisplayDateStart = Today.ToDateTime(TimeOnly.MinValue);
        HeaderCalendar.DisplayDate = Today.ToDateTime(TimeOnly.MinValue);
        _suppressHeaderCalendarEvent = false;
        HeaderCalendarPopup.IsOpen = true;
    }

    private void HeaderCalendar_SelectedDatesChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_suppressHeaderCalendarEvent || !HeaderCalendar.SelectedDate.HasValue)
            return;

        var pickedDate = DateOnly.FromDateTime(HeaderCalendar.SelectedDate.Value);
        HeaderCalendarPopup.IsOpen = false;
        Mouse.Capture(null);

        Dispatcher.BeginInvoke(new Action(() =>
        {
            OpenCreateTaskDialog(initialDate: pickedDate, focusReminder: true);
        }));
    }

    private void DisableQuiet_Click(object sender, RoutedEventArgs e) => ApplyQuietMode(null);

    private void ModeBtn_Click(object sender, RoutedEventArgs e)
    {
        SetWindowMode(_settings.WindowMode == WidgetWindowMode.DesktopPinned
            ? WidgetWindowMode.Floating
            : WidgetWindowMode.DesktopPinned);
    }

    private void PinTopBtn_Click(object sender, RoutedEventArgs e) => ToggleAlwaysOnTop();

    private void LockBtn_Click(object sender, RoutedEventArgs e) => ToggleLockPosition();

    private void GhostBtn_Click(object sender, RoutedEventArgs e) => ToggleGhostMode();

    private void CompactBtn_Click(object sender, RoutedEventArgs e) => ToggleCompactMode();

    private void SettingsBtn_Click(object sender, RoutedEventArgs e) => OpenSettings();

    private void OpenSettings()
    {
        if (_settingsWindow != null)
        {
            _settingsWindow.Activate();
            return;
        }

        _settingsWindow = new SettingsWindow(
            _settings,
            _storage,
            _skinService,
            _themeManager,
            _soundPlayer,
            onSettingsChanged: () =>
            {
                _themeManager.Apply(_settings, _skinService.ResolveSkin(_settings.ActiveSkinId));
                _trayService.UpdateAccentColor(_themeManager.CurrentAccentColor);
                ApplyWindowBehavior();
                SaveSettings();
                RefreshAllViews();
            },
            onBackupImported: bundle =>
            {
                _settings = bundle.Settings;
                _data = bundle.Data;
                _themeManager.Apply(_settings, _skinService.ResolveSkin(_settings.ActiveSkinId));
                _trayService.UpdateAccentColor(_themeManager.CurrentAccentColor);
                ApplyWindowBehavior();
                RestoreWindowGeometry();
                UpdateVisibleCountControls();
                SaveAll();
                RefreshAllViews();
            });

        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
    }

    // Tabs
    private void Tab_Changed(object sender, RoutedEventArgs e)
    {
        if (TodayView == null || ScheduleView == null || DeferredView == null || ArchiveView == null)
            return;

        bool isToday = TabToday.IsChecked == true;
        CloseInlineSubtaskBar(updateLayout: false);
        CollapseExpandedTask(updateLayout: false);
        QuickColorPopup.IsOpen = false;
        TodayView.Visibility = isToday ? Visibility.Visible : Visibility.Collapsed;
        ScheduleView.Visibility = TabSchedule.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        DeferredView.Visibility = TabDeferred.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        ArchiveView.Visibility = TabArchive.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;

        UpdateHeaderControls();
        if (isToday)
        {
            ScheduleAutoFitHeight();
        }
        else if (IsLoaded)
        {
            MinHeight = 220;
            Height = Math.Clamp(_expandedHeight, 360, SystemParameters.WorkArea.Height - 32);
        }
    }

    // Quick Add
    private void QuickAddBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        QuickAddPlaceholder.Visibility = string.IsNullOrEmpty(QuickAddBox.Text) ? Visibility.Visible : Visibility.Collapsed;
    }

    private void QuickAddBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            AddQuickTask();
            e.Handled = true;
        }
    }

    private void QuickAdd_Click(object sender, RoutedEventArgs e) => AddQuickTask();

    private void AddQuickTask()
    {
        var title = TaskItem.ClampTitle(QuickAddBox.Text);
        if (string.IsNullOrEmpty(title))
            return;

        var today = Today;
        int nextOrder = _data.Tasks.Count > 0 ? _data.Tasks.Max(t => t.SortOrder) + 1 : 0;
        _data.Tasks.Add(new TaskItem
        {
            Title = title,
            Status = TaskStatusKind.Active,
            CreatedLogicalDate = today,
            ScheduledDate = today,
            SortOrder = nextOrder
        });

        QuickAddBox.Clear();
        SaveData();
        RefreshAllViews();
    }

    private void QuickAddWithReminder_Click(object sender, RoutedEventArgs e)
    {
        if (OpenCreateTaskDialog(initialTitle: QuickAddBox.Text.Trim(), focusReminder: true))
            QuickAddBox.Clear();
    }

    private void QuickAddScheduled_Click(object sender, RoutedEventArgs e)
    {
        if (OpenCreateTaskDialog(initialTitle: QuickAddBox.Text.Trim(), initialDate: Today.AddDays(1)))
            QuickAddBox.Clear();
    }

    private bool OpenCreateTaskDialog(
        string? initialTitle = null,
        DateOnly? initialDate = null,
        bool forceRecurring = false,
        bool focusReminder = false)
    {
        var dialog = new TaskEditorWindow(
            Today,
            initialTitle: initialTitle,
            forceRecurring: forceRecurring,
            initialDate: initialDate,
            focusReminder: focusReminder);

        if (dialog.ShowDialog() == true && dialog.Result != null)
        {
            ApplyEditorResult(null, null, dialog.Result);
            return true;
        }
        return false;
    }

    private void ApplyEditorResult(TaskItem? existingTask, RecurrenceRule? existingRule, TaskEditorResult result)
    {
        var localNow = DateTime.Now;
        var utcNow = DateTime.UtcNow;

        if (result.IsRecurringRule && result.Rule != null)
        {
            if (existingRule != null)
            {
                int idx = _data.RecurrenceRules.FindIndex(r => r.Id == existingRule.Id);
                if (idx >= 0) _data.RecurrenceRules[idx] = result.Rule;
                else _data.RecurrenceRules.Add(result.Rule);
            }
            else
            {
                _data.RecurrenceRules.Add(result.Rule);
            }

            DayRolloverService.ProcessDayRollover(_data, _settings, localNow, utcNow);
        }
        else if (existingTask != null)
        {
            var oldScheduledDate = existingTask.ScheduledDate;
            var oldReminder = existingTask.Reminder;

            existingTask.Title = TaskItem.ClampTitle(result.Title);
            existingTask.Notes = TaskItem.ClampNotes(result.Notes);
            existingTask.IsPriority = result.IsPriority;
            existingTask.ColorTag = result.ColorTag;

            if (TaskTreeService.FindParentAndDepth(_data.Tasks, existingTask.Id).Depth == 0)
            {
                existingTask.ScheduledDate = result.ScheduledDate;
                if (existingTask.Status == TaskStatusKind.Deferred && result.ScheduledDate > Today)
                {
                    existingTask.Status = TaskStatusKind.Active;
                }
            }

            if (oldScheduledDate == existingTask.ScheduledDate &&
                ReminderEngine.HasSameScheduleConfig(oldReminder, result.Reminder) &&
                oldReminder.NextTriggerUtc.HasValue)
            {
                result.Reminder.NextTriggerUtc = oldReminder.NextTriggerUtc;
                result.Reminder.SnoozedUntilUtc = oldReminder.SnoozedUntilUtc;
                result.Reminder.LastTriggeredUtc = oldReminder.LastTriggeredUtc;
                existingTask.Reminder = result.Reminder;
            }
            else
            {
                existingTask.Reminder = result.Reminder;
                ReminderEngine.ArmReminder(existingTask.Reminder, existingTask.ScheduledDate, localNow, utcNow);
            }
        }
        else
        {
            var newTask = new TaskItem
            {
                Title = TaskItem.ClampTitle(result.Title),
                Notes = TaskItem.ClampNotes(result.Notes),
                IsPriority = result.IsPriority,
                ColorTag = result.ColorTag,
                Status = TaskStatusKind.Active,
                CreatedLogicalDate = Today,
                ScheduledDate = result.ScheduledDate,
                SortOrder = _data.Tasks.Count > 0 ? _data.Tasks.Max(t => t.SortOrder) + 1 : 0,
                Reminder = result.Reminder
            };
            ReminderEngine.ArmReminder(newTask.Reminder, newTask.ScheduledDate, localNow, utcNow);
            _data.Tasks.Add(newTask);
        }

        SaveData();
        RefreshAllViews();
    }

    // Task Row Interactions
    private void TaskCheck_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement el && el.Tag is Guid id)
        {
            var task = TaskTreeService.FindById(_data.Tasks, id);
            if (task != null)
            {
                TaskTreeService.SetCompleted(_data.Tasks, id, !task.IsCompleted, DateTime.UtcNow);
                SaveData();
                RefreshAllViews();
            }
        }
    }

    private void ToggleExpand_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement el || el.Tag is not Guid id)
            return;

        e.Handled = true;
        ToggleTaskSubtasks(id);
    }

    private void ToggleTaskSubtasks(Guid id)
    {
        if (_isTreeAnimating || _isDragging || _isSettlingDrag)
            return;

        var task = TaskTreeService.FindById(_data.Tasks, id);
        if (task == null || task.Subtasks.Count == 0)
            return;

        CollapseExpandedTask(updateLayout: false);

        var descendantIds = new HashSet<Guid>();
        CollectVisibleDescendantIds(task, descendantIds);

        if (_isSmokeTest || descendantIds.Count == 0)
        {
            task.IsExpanded = !task.IsExpanded;
            SaveData();
            RefreshAllViews();
            return;
        }

        if (!task.IsExpanded)
        {
            // Expand smoothly
            task.IsExpanded = true;
            SaveData();

            double startHeight = Height;
            _isTreeAnimating = true;

            RefreshAllViews(skipAutoFit: true);
            TodayTasksList.UpdateLayout();

            double targetHeight = ComputeFitHeight(out bool needsScroll, out _);
            TodayScrollViewer.VerticalScrollBarVisibility = needsScroll
                ? ScrollBarVisibility.Auto
                : ScrollBarVisibility.Hidden;
            TodayTasksPanel.Margin = needsScroll
                ? new Thickness(0, 0, 8, 0)
                : new Thickness(0);
            UpdateVisibleCountControls();
            BeginAnimation(HeightProperty, null);
            Height = startHeight;

            AnimateChevronForTask(id, fromAngle: 0, toAngle: 90, durationMs: 200);

            var animatedCards = new List<(Border Card, ScaleTransform Scale)>();
            ScaleTransform? lastScale = null;
            for (int i = 0; i < TodayTasksList.Items.Count; i++)
            {
                if (TodayTasksList.Items[i] is not TaskRowViewModel vm || !descendantIds.Contains(vm.Item.Id))
                    continue;
                if (TodayTasksList.ItemContainerGenerator.ContainerFromIndex(i) is not DependencyObject container)
                    continue;
                var card = FindVisualChildByName<Border>(container, "RowCard");
                if (card == null)
                    continue;

                var st = new ScaleTransform(1, 0);
                card.LayoutTransform = st;
                card.Opacity = 0;
                animatedCards.Add((card, st));
                lastScale = st;

                var scaleAnim = new DoubleAnimation
                {
                    From = 0,
                    To = 1,
                    Duration = TimeSpan.FromMilliseconds(220),
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                };
                var fadeAnim = new DoubleAnimation
                {
                    From = 0,
                    To = 1,
                    Duration = TimeSpan.FromMilliseconds(190),
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                };
                st.BeginAnimation(ScaleTransform.ScaleYProperty, scaleAnim);
                card.BeginAnimation(UIElement.OpacityProperty, fadeAnim);
            }

            bool finished = false;
            void FinishExpand()
            {
                if (finished) return;
                finished = true;

                foreach (var (card, st) in animatedCards)
                {
                    st.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                    card.LayoutTransform = null;
                    card.BeginAnimation(UIElement.OpacityProperty, null);
                    card.Opacity = 1;
                }

                _isTreeAnimating = false;
                FitHeightToContent(animate: false);
            }

            if (Math.Abs(Height - targetHeight) > 0.5)
            {
                AnimateWindowHeight(targetHeight, 220, FinishExpand);
            }
            else if (lastScale != null)
            {
                var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(230) };
                timer.Tick += (_, _) =>
                {
                    timer.Stop();
                    FinishExpand();
                };
                timer.Start();
            }
            else
            {
                FinishExpand();
            }
        }
        else
        {
            // Collapse smoothly
            _isTreeAnimating = true;
            double targetHeight = ComputeFitHeight(out _, out _, excludedIds: descendantIds);

            AnimateChevronForTask(id, fromAngle: 90, toAngle: 0, durationMs: 180);

            var animatedCards = new List<(Border Card, ScaleTransform Scale)>();
            for (int i = 0; i < TodayTasksList.Items.Count; i++)
            {
                if (TodayTasksList.Items[i] is not TaskRowViewModel vm || !descendantIds.Contains(vm.Item.Id))
                    continue;
                if (TodayTasksList.ItemContainerGenerator.ContainerFromIndex(i) is not DependencyObject container)
                    continue;
                var card = FindVisualChildByName<Border>(container, "RowCard");
                if (card == null)
                    continue;

                var st = new ScaleTransform(1, 1);
                card.LayoutTransform = st;
                animatedCards.Add((card, st));

                var scaleAnim = new DoubleAnimation
                {
                    From = 1,
                    To = 0,
                    Duration = TimeSpan.FromMilliseconds(190),
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
                };
                var fadeAnim = new DoubleAnimation
                {
                    From = 1,
                    To = 0,
                    Duration = TimeSpan.FromMilliseconds(160),
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
                };
                st.BeginAnimation(ScaleTransform.ScaleYProperty, scaleAnim);
                card.BeginAnimation(UIElement.OpacityProperty, fadeAnim);
            }

            bool finished = false;
            void FinishCollapse()
            {
                if (finished) return;
                finished = true;

                foreach (var (card, st) in animatedCards)
                {
                    st.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                    card.LayoutTransform = null;
                    card.BeginAnimation(UIElement.OpacityProperty, null);
                    card.Opacity = 1;
                }

                task.IsExpanded = false;
                SaveData();
                _isTreeAnimating = false;
                RefreshAllViews();
            }

            if (Math.Abs(Height - targetHeight) > 0.5)
            {
                AnimateWindowHeight(targetHeight, 190, FinishCollapse);
            }
            else if (animatedCards.Count > 0)
            {
                var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
                timer.Tick += (_, _) =>
                {
                    timer.Stop();
                    FinishCollapse();
                };
                timer.Start();
            }
            else
            {
                FinishCollapse();
            }
        }
    }

    private static void CollectVisibleDescendantIds(TaskItem parent, HashSet<Guid> output)
    {
        foreach (var child in parent.Subtasks)
        {
            output.Add(child.Id);
            if (child.IsExpanded && child.Subtasks.Count > 0)
            {
                CollectVisibleDescendantIds(child, output);
            }
        }
    }

    private void AnimateChevronForTask(Guid taskId, double fromAngle, double toAngle, double durationMs)
    {
        for (int i = 0; i < TodayTasksList.Items.Count; i++)
        {
            if (TodayTasksList.Items[i] is not TaskRowViewModel vm || vm.Item.Id != taskId)
                continue;
            if (TodayTasksList.ItemContainerGenerator.ContainerFromIndex(i) is not DependencyObject container)
                break;
            var btn = FindVisualChildByName<System.Windows.Controls.Button>(container, "ExpandChevronBtn");
            if (btn?.RenderTransform is RotateTransform rt)
            {
                var anim = new DoubleAnimation
                {
                    From = fromAngle,
                    To = toAngle,
                    Duration = TimeSpan.FromMilliseconds(durationMs),
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                };
                rt.BeginAnimation(RotateTransform.AngleProperty, anim);
            }
            break;
        }
    }

    private void QuickColorBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button btn || btn.Tag is not Guid id)
            return;

        var task = TaskTreeService.FindById(_data.Tasks, id);
        if (task == null)
            return;

        QuickColorPopupPanel.Children.Clear();
        foreach (var hex in InlineQuickColors)
        {
            var c = ThemeManager.ParseHexColor(hex, Colors.Gray);
            var isSelected = string.Equals(task.ColorTag, hex, StringComparison.OrdinalIgnoreCase);
            var dotBtn = new System.Windows.Controls.Button
            {
                Width = 22,
                Height = 22,
                Margin = new Thickness(3),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = hex
            };
            var dot = new Border
            {
                Width = 18,
                Height = 18,
                CornerRadius = new CornerRadius(9),
                Background = new SolidColorBrush(c),
                BorderThickness = new Thickness(isSelected ? 2.2 : 1),
                BorderBrush = isSelected
                    ? (System.Windows.Media.Brush)FindResource("TextPrimaryBrush")
                    : (System.Windows.Media.Brush)FindResource("BorderSubtleBrush")
            };
            var tpl = new ControlTemplate(typeof(System.Windows.Controls.Button));
            tpl.VisualTree = new FrameworkElementFactory(typeof(ContentPresenter));
            dotBtn.Template = tpl;
            dotBtn.Content = dot;
            var captured = hex;
            dotBtn.Click += (_, _) =>
            {
                ApplyTaskColor(task, captured);
                QuickColorPopup.IsOpen = false;
            };
            QuickColorPopupPanel.Children.Add(dotBtn);
        }

        // Clear color circle
        var clearBtn = new System.Windows.Controls.Button
        {
            Width = 22,
            Height = 22,
            Margin = new Thickness(3),
            Cursor = System.Windows.Input.Cursors.Hand,
            ToolTip = LocalizationManager.Get("Str_Task_ClearColorTooltip")
        };
        var clearDot = new Border
        {
            Width = 18,
            Height = 18,
            CornerRadius = new CornerRadius(9),
            Background = System.Windows.Media.Brushes.Transparent,
            BorderThickness = new Thickness(1),
            BorderBrush = (System.Windows.Media.Brush)FindResource("BorderStrongBrush"),
            Child = new TextBlock
            {
                Text = "×",
                FontSize = 11,
                Foreground = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush"),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
        var clearTpl = new ControlTemplate(typeof(System.Windows.Controls.Button));
        clearTpl.VisualTree = new FrameworkElementFactory(typeof(ContentPresenter));
        clearBtn.Template = clearTpl;
        clearBtn.Content = clearDot;
        clearBtn.Click += (_, _) =>
        {
            ApplyTaskColor(task, null);
            QuickColorPopup.IsOpen = false;
        };
        QuickColorPopupPanel.Children.Add(clearBtn);

        QuickColorPopup.PlacementTarget = btn;
        QuickColorPopup.IsOpen = true;
    }

    private void UpdateDailyProgressBar(bool animate)
    {
        if (DailyProgressHost == null || DailyProgressFill == null)
            return;

        if (_lastTotalCount <= 0)
        {
            DailyProgressHost.Visibility = Visibility.Collapsed;
            return;
        }

        DailyProgressHost.Visibility = Visibility.Visible;
        double trackWidth = DailyProgressHost.ActualWidth;
        if (trackWidth <= 0)
        {
            trackWidth = Math.Max(0, Width - 30);
        }

        double fraction = Math.Clamp((double)_lastDoneCount / _lastTotalCount, 0.0, 1.0);
        double targetWidth = Math.Round(trackWidth * fraction, 1);
        DailyProgressFill.Background = (System.Windows.Media.Brush)FindResource(
            _lastDoneCount == _lastTotalCount ? "SuccessBrush" : "AccentBrush");

        if (!animate || _isSmokeTest)
        {
            DailyProgressFill.BeginAnimation(FrameworkElement.WidthProperty, null);
            DailyProgressFill.Width = targetWidth;
            return;
        }

        var anim = new DoubleAnimation
        {
            To = targetWidth,
            Duration = TimeSpan.FromMilliseconds(220),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        DailyProgressFill.BeginAnimation(FrameworkElement.WidthProperty, anim);
    }

    private void ArchiveCompletedToday_Click(object sender, RoutedEventArgs e)
    {
        var today = Today;
        bool changed = false;
        foreach (var task in _data.Tasks)
        {
            if (task.Status == TaskStatusKind.Active && task.IsCompleted && task.ScheduledDate <= today)
            {
                task.Status = TaskStatusKind.Archived;
                task.ArchivedLogicalDate = today;
                TaskTreeService.DisableRemindersRecursive(task);
                changed = true;
            }
        }

        if (changed)
        {
            CollapseExpandedTask(updateLayout: false);
            SaveData();
            RefreshAllViews();
        }
    }

    private void AddSubtask_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement el && el.Tag is Guid parentId)
        {
            OpenInlineSubtaskBar(parentId);
        }
    }

    private void OpenInlineSubtaskBar(Guid parentId)
    {
        if (!TaskTreeService.CanAddSubtask(_data.Tasks, parentId))
            return;

        var parent = TaskTreeService.FindById(_data.Tasks, parentId);
        if (parent == null)
            return;

        _inlineSubtaskParentId = parentId;
        var previewTitle = parent.Title.Length > 34 ? parent.Title[..34].TrimEnd() + "…" : parent.Title;
        InlineSubtaskTargetLabel.Text = LocalizationManager.Format("Str_InlineSub_Target", previewTitle);
        InlineSubtaskBox.Clear();
        InlineSubtaskBar.Visibility = Visibility.Visible;
        InlineSubtaskBox.Focus();
        ScheduleAutoFitHeight(animate: true);
    }

    private void CloseInlineSubtask_Click(object sender, RoutedEventArgs e) => CloseInlineSubtaskBar();

    private void CloseInlineSubtaskBar(bool updateLayout = true)
    {
        if (_inlineSubtaskParentId == null && InlineSubtaskBar.Visibility == Visibility.Collapsed)
            return;

        _inlineSubtaskParentId = null;
        InlineSubtaskBox.Clear();
        InlineSubtaskBar.Visibility = Visibility.Collapsed;
        if (updateLayout)
        {
            ScheduleAutoFitHeight(animate: true);
        }
    }

    private void InlineSubtaskBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            CommitInlineSubtask();
            e.Handled = true;
        }
    }

    private void ConfirmInlineSubtask_Click(object sender, RoutedEventArgs e) => CommitInlineSubtask();

    private void CommitInlineSubtask()
    {
        if (!_inlineSubtaskParentId.HasValue)
            return;

        var title = TaskItem.ClampTitle(InlineSubtaskBox.Text);
        if (string.IsNullOrEmpty(title))
            return;

        var parentId = _inlineSubtaskParentId.Value;
        var parent = TaskTreeService.FindById(_data.Tasks, parentId);
        if (parent == null || !TaskTreeService.CanAddSubtask(_data.Tasks, parentId))
        {
            CloseInlineSubtaskBar();
            return;
        }

        var child = new TaskItem
        {
            Title = title,
            Status = TaskStatusKind.Active,
            CreatedLogicalDate = Today,
            ScheduledDate = parent.ScheduledDate
        };
        TaskTreeService.TryAddSubtask(_data.Tasks, parentId, child);
        InlineSubtaskBox.Clear();
        SaveData();
        RefreshAllViews();
        InlineSubtaskBox.Focus();
    }

    private void InlineSubtaskFullDialog_Click(object sender, RoutedEventArgs e)
    {
        if (!_inlineSubtaskParentId.HasValue)
            return;

        var parentId = _inlineSubtaskParentId.Value;
        var initialTitle = TaskItem.ClampTitle(InlineSubtaskBox.Text);
        CloseInlineSubtaskBar(updateLayout: false);
        OpenAddSubtaskDialog(parentId, initialTitle);
    }

    private void OpenAddSubtaskDialog(Guid parentId, string? initialTitle = null)
    {
        if (!TaskTreeService.CanAddSubtask(_data.Tasks, parentId))
            return;

        var dialog = new TaskEditorWindow(Today, initialTitle: initialTitle, isSubtask: true, focusReminder: !string.IsNullOrEmpty(initialTitle));
        if (dialog.ShowDialog() == true && dialog.Result != null)
        {
            var parent = TaskTreeService.FindById(_data.Tasks, parentId);
            var child = new TaskItem
            {
                Title = dialog.Result.Title,
                Notes = dialog.Result.Notes,
                IsPriority = dialog.Result.IsPriority,
                ColorTag = dialog.Result.ColorTag,
                Status = TaskStatusKind.Active,
                CreatedLogicalDate = Today,
                ScheduledDate = parent?.ScheduledDate ?? Today,
                Reminder = dialog.Result.Reminder
            };
            ReminderEngine.ArmReminder(child.Reminder, child.ScheduledDate, DateTime.Now, DateTime.UtcNow);
            TaskTreeService.TryAddSubtask(_data.Tasks, parentId, child);
            SaveData();
            RefreshAllViews();
        }
    }

    private void EditReminder_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement el && el.Tag is Guid id)
        {
            OpenEditTaskDialog(id, focusReminder: true);
        }
    }

    private void EditTask_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement el && el.Tag is Guid id)
        {
            OpenEditTaskDialog(id, focusReminder: false);
        }
    }

    private void MainWindow_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_expandedTaskVm == null)
            return;

        var clickedCard = FindParentRowCard(e.OriginalSource as DependencyObject);
        if (clickedCard?.Tag is TaskRowViewModel clickedVm && ReferenceEquals(clickedVm, _expandedTaskVm))
            return;

        CollapseExpandedTask();
    }

    private void TaskRow_Click(object sender, MouseButtonEventArgs e)
    {
        if (_isDragging || _isSettlingDrag)
            return;

        if (e.OriginalSource is DependencyObject src && IsInteractiveRowChild(src))
            return;

        if (sender is FrameworkElement el && el.Tag is TaskRowViewModel vm)
        {
            if (TabToday.IsChecked == true && vm.HasSubtasks)
            {
                ToggleTaskSubtasks(vm.Item.Id);
                e.Handled = true;
                return;
            }

            if (ReferenceEquals(_expandedTaskVm, vm))
                return;

            ExpandTaskRow(vm, el);
            e.Handled = true;
        }
    }

    private static bool IsInteractiveRowChild(DependencyObject? d)
    {
        while (d != null)
        {
            if (d is System.Windows.Controls.Primitives.ButtonBase ||
                d is System.Windows.Controls.Primitives.TextBoxBase)
                return true;
            if (d is FrameworkElement fe && fe.Name == "DragHandle")
                return true;
            if (d is FrameworkElement card && card.Name == "RowCard")
                return false;
            d = VisualTreeHelper.GetParent(d);
        }
        return false;
    }

    private void ExpandTaskRow(TaskRowViewModel vm, FrameworkElement cardElement)
    {
        if (_expandedTaskVm != null && !ReferenceEquals(_expandedTaskVm, vm))
        {
            _expandedTaskVm.IsDetailExpanded = false;
        }

        _expandedTaskVm = vm;
        _expandedTaskId = vm.Item.Id;
        vm.IsDetailExpanded = true;
        UpdateGhostOpacity();
        ScheduleAutoFitHeight(animate: true);

        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
        {
            cardElement.BringIntoView();
        }));
    }

    private void CollapseExpandedTask(bool updateLayout = true)
    {
        if (_expandedTaskVm == null)
            return;

        _expandedTaskVm.IsDetailExpanded = false;
        _expandedTaskVm = null;
        _expandedTaskId = null;
        UpdateGhostOpacity();
        if (updateLayout)
        {
            ScheduleAutoFitHeight(animate: true);
        }
    }

    private void CollapseExpanded_Click(object sender, RoutedEventArgs e)
    {
        CollapseExpandedTask();
    }

    private void ExpandedCopy_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button btn || btn.Tag is not Guid id)
            return;

        var task = TaskTreeService.FindById(_data.Tasks, id);
        if (task == null)
            return;

        var text = string.IsNullOrWhiteSpace(task.Notes)
            ? task.Title
            : $"{task.Title}\n\n{task.Notes}";

        if (!string.IsNullOrWhiteSpace(text))
        {
            try
            {
                System.Windows.Clipboard.SetText(text);
                btn.Content = LocalizationManager.Get("Str_Common_Copied");
                var resetTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.2) };
                resetTimer.Tick += (_, _) =>
                {
                    resetTimer.Stop();
                    btn.Content = LocalizationManager.Get("Str_Common_Copy");
                };
                resetTimer.Start();
            }
            catch
            {
                // Ignore transient clipboard lock errors
            }
        }
    }

    private void OpenEditTaskDialog(Guid id, bool focusReminder)
    {
        var task = TaskTreeService.FindById(_data.Tasks, id);
        if (task == null) return;

        CollapseExpandedTask(updateLayout: false);
        var (_, _, depth) = TaskTreeService.FindParentAndDepth(_data.Tasks, id);
        var dialog = new TaskEditorWindow(Today, existingTask: task, isSubtask: depth > 0, focusReminder: focusReminder);
        if (dialog.ShowDialog() == true && dialog.Result != null)
        {
            ApplyEditorResult(task, null, dialog.Result);
        }
    }

    private void DeferTask_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement el && el.Tag is Guid id)
        {
            DeferTask(id);
        }
    }

    private void DeferTask(Guid id)
    {
        var task = TaskTreeService.FindById(_data.Tasks, id);
        if (task == null) return;

        task.Status = TaskStatusKind.Deferred;
        TaskTreeService.DisableRemindersRecursive(task);
        SaveData();
        RefreshAllViews();
    }

    private void MoveToToday_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement el && el.Tag is Guid id)
        {
            var task = TaskTreeService.FindById(_data.Tasks, id);
            if (task == null) return;

            task.Status = TaskStatusKind.Active;
            ReminderEngine.RearmTree(task, Today, DateTime.Now, DateTime.UtcNow);
            SaveData();
            RefreshAllViews();
        }
    }

    private void RestoreFromArchive_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement el && el.Tag is Guid id)
        {
            var task = TaskTreeService.FindById(_data.Tasks, id);
            if (task == null) return;

            task.Status = TaskStatusKind.Active;
            task.ScheduledDate = Today;
            task.ArchivedLogicalDate = null;
            TaskTreeService.SetCompleted(_data.Tasks, task.Id, false, DateTime.UtcNow);
            SaveData();
            RefreshAllViews();
        }
    }

    private void DeleteTask_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement el && el.Tag is Guid id)
        {
            TaskTreeService.RemoveById(_data.Tasks, id);
            SaveData();
            RefreshAllViews();
        }
    }

    // Context Menu on Task Rows
    private void TaskContextMenu_Opened(object sender, RoutedEventArgs e)
    {
        if (sender is not ContextMenu menu || menu.PlacementTarget is not FrameworkElement fe || fe.Tag is not TaskRowViewModel vm)
            return;

        _isContextMenuOpen = true;
        UpdateGhostOpacity();
        menu.Closed -= TaskContextMenu_Closed;
        menu.Closed += TaskContextMenu_Closed;

        foreach (var obj in menu.Items)
        {
            if (obj is not MenuItem item || item.Tag is not string tag)
                continue;

            if (tag == "ColorMenu")
            {
                item.Items.Clear();
                foreach (var (nameKey, hex) in QuickColorOptions)
                {
                    var colorItem = new MenuItem { Header = LocalizationManager.Get(nameKey) };
                    if (hex != null)
                    {
                        var mc = ThemeManager.ParseHexColor(hex, Colors.Gray);
                        colorItem.Icon = new Border
                        {
                            Width = 12,
                            Height = 12,
                            CornerRadius = new CornerRadius(6),
                            Background = new SolidColorBrush(mc)
                        };
                    }
                    var capturedHex = hex;
                    colorItem.Click += (_, _) => ApplyTaskColor(vm.Item, capturedHex);
                    item.Items.Add(colorItem);
                }
                item.Items.Add(new Separator());
                var customItem = new MenuItem { Header = LocalizationManager.Get("Str_Ctx_CustomColor") };
                customItem.Click += (_, _) => PickCustomTaskColor(vm.Item);
                item.Items.Add(customItem);
                continue;
            }

            item.IsEnabled = tag switch
            {
                "AddSubtask" => vm.CanAddSubtask,
                "Defer" => vm.IsRoot,
                "Tomorrow" => vm.IsRoot,
                _ => true
            };
        }
    }

    private void TaskContextMenu_Closed(object? sender, RoutedEventArgs e)
    {
        _isContextMenuOpen = false;
        if (_settings.GhostHoverMode)
        {
            _ghostLeaveTimer.Stop();
            _ghostLeaveTimer.Start();
        }
    }

    private void ApplyTaskColor(TaskItem task, string? hex)
    {
        task.ColorTag = hex;
        task.Reminder.ColorHex = hex;
        SaveData();
        RefreshAllViews();
    }

    private void PickCustomTaskColor(TaskItem task)
    {
        using var dlg = new Forms.ColorDialog { FullOpen = true };
        var existing = task.Reminder.ColorHex ?? task.ColorTag;
        if (!string.IsNullOrWhiteSpace(existing))
        {
            var mc = ThemeManager.ParseHexColor(existing, Colors.DodgerBlue);
            dlg.Color = System.Drawing.Color.FromArgb(mc.R, mc.G, mc.B);
        }
        if (dlg.ShowDialog() == Forms.DialogResult.OK)
        {
            ApplyTaskColor(task, $"#{dlg.Color.R:X2}{dlg.Color.G:X2}{dlg.Color.B:X2}");
        }
    }

    private void CtxMenuAction_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem item ||
            item.Tag is not string tag ||
            item.Parent is not ContextMenu menu ||
            menu.PlacementTarget is not FrameworkElement fe ||
            fe.Tag is not TaskRowViewModel vm)
            return;

        var id = vm.Item.Id;
        switch (tag)
        {
            case "AddSubtask":
                OpenInlineSubtaskBar(id);
                break;
            case "Reminder":
                OpenEditTaskDialog(id, focusReminder: true);
                break;
            case "Edit":
                OpenEditTaskDialog(id, focusReminder: false);
                break;
            case "Tomorrow":
                ReminderEngine.RearmTree(vm.Item, Today.AddDays(1), DateTime.Now, DateTime.UtcNow);
                SaveData();
                RefreshAllViews();
                break;
            case "Defer":
                DeferTask(id);
                break;
            case "Priority":
                vm.Item.IsPriority = !vm.Item.IsPriority;
                SaveData();
                RefreshAllViews();
                break;
            case "Delete":
                TaskTreeService.RemoveById(_data.Tasks, id);
                SaveData();
                RefreshAllViews();
                break;
        }
    }

    // Animated Drag & Drop Reorder / Nest (initiated strictly from the front grip handle)
    private void DragHandle_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_isSettlingDrag)
            return;

        _dragStartPoint = e.GetPosition(TodayScrollViewer);
        _dragSourceVm = (sender as FrameworkElement)?.Tag as TaskRowViewModel;
        _dragCaptureElement = sender as FrameworkElement;
        _dragSourceCard = FindParentRowCard(sender as DependencyObject);
        e.Handled = true;
    }

    private void DragHandle_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (_isSettlingDrag)
            return;

        if (!_isDragging)
        {
            if (e.LeftButton != MouseButtonState.Pressed || _dragSourceVm == null || _dragSourceCard == null || _dragCaptureElement == null)
                return;

            var current = e.GetPosition(TodayScrollViewer);
            if (Math.Abs(current.X - _dragStartPoint.X) < 5 && Math.Abs(current.Y - _dragStartPoint.Y) < 5)
                return;

            if (!BeginVisualDrag(current))
                return;
        }

        UpdateVisualDrag(e.GetPosition(TodayScrollViewer));
    }

    private void DragHandle_PreviewMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_isDragging)
        {
            CompleteVisualDrag();
            e.Handled = true;
            return;
        }

        _dragSourceVm = null;
        _dragCaptureElement = null;
        _dragSourceCard = null;
    }

    private void DragHandle_LostMouseCapture(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (_isDragging && !_isSettlingDrag)
        {
            CancelVisualDrag();
        }
    }

    private bool BeginVisualDrag(System.Windows.Point pointerInScroll)
    {
        if (_dragSourceVm == null || _dragSourceCard == null || _dragCaptureElement == null)
            return false;

        CollapseExpandedTask(updateLayout: false);
        QuickColorPopup.IsOpen = false;
        HeaderCalendarPopup.IsOpen = false;

        _dragRows.Clear();
        _dragSourceIndex = -1;
        _currentInsertSlot = -1;
        _currentNestTargetIndex = -1;
        _dragStartScrollOffset = TodayScrollViewer.VerticalOffset;

        for (int i = 0; i < TodayTasksList.Items.Count; i++)
        {
            if (TodayTasksList.Items[i] is not TaskRowViewModel vm)
                continue;

            if (TodayTasksList.ItemContainerGenerator.ContainerFromIndex(i) is not DependencyObject container)
                continue;

            var card = FindVisualChildByName<Border>(container, "RowCard");
            if (card == null)
                continue;

            var transform = new TranslateTransform(0, 0);
            card.RenderTransform = transform;

            var topLeft = card.TranslatePoint(new System.Windows.Point(0, 0), TodayScrollViewer);
            double slotH = card.ActualHeight + card.Margin.Top + card.Margin.Bottom;

            var snap = new DragRowSnapshot
            {
                Index = _dragRows.Count,
                Vm = vm,
                Card = card,
                Transform = transform,
                OriginalTop = topLeft.Y,
                Height = slotH,
                OriginalBorderBrush = card.BorderBrush
            };
            _dragRows.Add(snap);

            if (vm.Item.Id == _dragSourceVm.Item.Id)
            {
                _dragSourceIndex = snap.Index;
                _dragSourceSlotHeight = slotH;
                _dragSourceCard = card;
                _dragCardLeft = topLeft.X;
                _dragGrabOffsetY = pointerInScroll.Y - topLeft.Y;
            }
        }

        if (_dragSourceIndex < 0 || _dragRows.Count <= 1)
        {
            _dragRows.Clear();
            _dragSourceVm = null;
            return false;
        }

        // Capture visual snapshot of the dragged card and lift it forward
        var visualBrush = new VisualBrush(_dragSourceCard)
        {
            Stretch = Stretch.None,
            AlignmentX = AlignmentX.Left,
            AlignmentY = AlignmentY.Top
        };

        _dragNestHint = new Border
        {
            Background = (System.Windows.Media.Brush)FindResource("AccentBrush"),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(7, 2, 7, 2),
            HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, -10, 8, 0),
            Visibility = Visibility.Collapsed,
            Child = new TextBlock
            {
                Text = LocalizationManager.Get("Str_Task_NestHint"),
                FontFamily = (System.Windows.Media.FontFamily)FindResource("AppFont"),
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = (System.Windows.Media.Brush)FindResource("AccentTextBrush")
            }
        };

        _dragFloatingScale = new ScaleTransform(1.0, 1.0);
        _dragFloatingCard = new Border
        {
            Width = _dragSourceCard.ActualWidth,
            Height = _dragSourceCard.ActualHeight,
            CornerRadius = new CornerRadius(9),
            Background = visualBrush,
            BorderBrush = (System.Windows.Media.Brush)FindResource("AccentBrush"),
            BorderThickness = new Thickness(1.5),
            RenderTransformOrigin = new System.Windows.Point(0.5, 0.5),
            RenderTransform = _dragFloatingScale,
            Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = 22,
                ShadowDepth = 8,
                Opacity = 0.52,
                Color = Colors.Black
            },
            Child = _dragNestHint
        };

        double initialTop = _dragRows[_dragSourceIndex].OriginalTop;
        Canvas.SetLeft(_dragFloatingCard, _dragCardLeft);
        Canvas.SetTop(_dragFloatingCard, initialTop);
        DragOverlayCanvas.Children.Clear();
        DragOverlayCanvas.Children.Add(_dragFloatingCard);

        // Pop the dragged card forward smoothly
        var liftAnim = new DoubleAnimation
        {
            To = 1.035,
            Duration = TimeSpan.FromMilliseconds(130),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        _dragFloatingScale.BeginAnimation(ScaleTransform.ScaleXProperty, liftAnim);
        _dragFloatingScale.BeginAnimation(ScaleTransform.ScaleYProperty, liftAnim);

        // Dim original slot as placeholder
        _dragSourceCard.Opacity = 0.16;
        _isDragging = true;
        _currentInsertSlot = _dragSourceIndex;
        UpdateGhostOpacity();

        _dragCaptureElement.CaptureMouse();
        return true;
    }

    private void UpdateVisualDrag(System.Windows.Point pointerInScroll)
    {
        if (!_isDragging || _dragFloatingCard == null || _dragSourceVm == null)
            return;

        // Gentle auto-scroll near top/bottom edge
        if (TodayScrollViewer.ScrollableHeight > 0)
        {
            const double edge = 24;
            if (pointerInScroll.Y < edge)
                TodayScrollViewer.ScrollToVerticalOffset(Math.Max(0, TodayScrollViewer.VerticalOffset - 8));
            else if (pointerInScroll.Y > TodayScrollViewer.ActualHeight - edge)
                TodayScrollViewer.ScrollToVerticalOffset(Math.Min(TodayScrollViewer.ScrollableHeight, TodayScrollViewer.VerticalOffset + 8));
        }

        double maxTop = Math.Max(0, TodayScrollViewer.ActualHeight - _dragFloatingCard.Height + 12);
        double floatingTop = Math.Clamp(pointerInScroll.Y - _dragGrabOffsetY, -12, maxTop);
        Canvas.SetTop(_dragFloatingCard, floatingTop);

        double scrollDelta = TodayScrollViewer.VerticalOffset - _dragStartScrollOffset;
        double pointerY = pointerInScroll.Y + scrollDelta;

        // Check if hovering center of a valid parent row for nesting
        int nestIdx = -1;
        foreach (var row in _dragRows)
        {
            if (row.Index == _dragSourceIndex)
                continue;

            if (pointerY >= row.OriginalTop && pointerY <= row.OriginalTop + row.Height)
            {
                double ratio = (pointerY - row.OriginalTop) / Math.Max(1, row.Height);
                if (ratio is >= 0.30 and <= 0.70 && CanMoveTo(_dragSourceVm.Item.Id, row.Vm.Item.Id))
                {
                    nestIdx = row.Index;
                }
                break;
            }
        }

        if (nestIdx >= 0)
        {
            if (_currentNestTargetIndex != nestIdx)
            {
                ClearNestHighlights();
                _currentNestTargetIndex = nestIdx;
                _currentInsertSlot = -1;
                _dragRows[nestIdx].Card.BorderBrush = (System.Windows.Media.Brush)FindResource("AccentBrush");
                if (_dragNestHint != null) _dragNestHint.Visibility = Visibility.Visible;
                AnimateRowsForSlot(_dragSourceIndex);
            }
            return;
        }

        if (_currentNestTargetIndex >= 0)
        {
            ClearNestHighlights();
            _currentNestTargetIndex = -1;
            if (_dragNestHint != null) _dragNestHint.Visibility = Visibility.Collapsed;
        }

        // Compute reorder slot and part neighboring rows smoothly
        int slot = _dragSourceIndex;
        for (int i = 0; i < _dragRows.Count; i++)
        {
            var r = _dragRows[i];
            if (r.Index != _dragSourceIndex && TaskTreeService.IsDescendantOf(_dragSourceVm.Item, r.Vm.Item.Id))
                continue;

            slot = i;
            if (pointerY < r.OriginalTop + r.Height * 0.5)
            {
                break;
            }
        }

        if (slot != _currentInsertSlot)
        {
            _currentInsertSlot = slot;
            AnimateRowsForSlot(slot);
        }
    }

    private void AnimateRowsForSlot(int slot)
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var duration = TimeSpan.FromMilliseconds(160);

        foreach (var row in _dragRows)
        {
            if (row.Index == _dragSourceIndex)
                continue;

            double targetY = 0;
            if (slot > _dragSourceIndex && row.Index > _dragSourceIndex && row.Index <= slot)
                targetY = -_dragSourceSlotHeight;
            else if (slot < _dragSourceIndex && row.Index >= slot && row.Index < _dragSourceIndex)
                targetY = _dragSourceSlotHeight;

            var anim = new DoubleAnimation
            {
                To = targetY,
                Duration = duration,
                EasingFunction = ease
            };
            row.Transform.BeginAnimation(TranslateTransform.YProperty, anim);
        }
    }

    private void ClearNestHighlights()
    {
        foreach (var row in _dragRows)
        {
            row.Card.BorderBrush = row.OriginalBorderBrush;
        }
    }

    private void CompleteVisualDrag()
    {
        if (!_isDragging || _dragSourceVm == null || _dragFloatingCard == null || _dragFloatingScale == null)
        {
            CleanupVisualDrag();
            return;
        }

        _isSettlingDrag = true;
        _isDragging = false;
        _dragCaptureElement?.ReleaseMouseCapture();

        var sourceId = _dragSourceVm.Item.Id;
        int nestIdx = _currentNestTargetIndex;
        int slot = _currentInsertSlot;
        int sourceIdx = _dragSourceIndex;
        double scrollDelta = TodayScrollViewer.VerticalOffset - _dragStartScrollOffset;

        double landingTop;
        if (nestIdx >= 0 && nestIdx < _dragRows.Count)
        {
            landingTop = _dragRows[nestIdx].OriginalTop - scrollDelta;
        }
        else if (slot >= 0 && slot < _dragRows.Count)
        {
            var slotRow = _dragRows[slot];
            landingTop = (slot > sourceIdx
                ? slotRow.OriginalTop + slotRow.Height - _dragSourceSlotHeight
                : slotRow.OriginalTop) - scrollDelta;
        }
        else
        {
            landingTop = _dragRows[sourceIdx].OriginalTop - scrollDelta;
        }

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var duration = TimeSpan.FromMilliseconds(115);

        var scaleDown = new DoubleAnimation { To = 1.0, Duration = duration, EasingFunction = ease };
        var settleY = new DoubleAnimation { To = landingTop, Duration = duration, EasingFunction = ease };
        settleY.Completed += (_, _) =>
        {
            bool moved = false;
            if (nestIdx >= 0 && nestIdx < _dragRows.Count)
            {
                var target = _dragRows[nestIdx].Vm.Item;
                moved = TaskTreeService.TryMoveTask(_data.Tasks, sourceId, target.Id, target.Subtasks.Count);
            }
            else if (slot >= 0 && slot < _dragRows.Count && slot != sourceIdx)
            {
                var sourceNode = TaskTreeService.FindById(_data.Tasks, sourceId);
                var target = _dragRows[slot].Vm.Item;
                if (sourceNode != null && !TaskTreeService.IsDescendantOf(sourceNode, target.Id))
                {
                    var (parent, _, _) = TaskTreeService.FindParentAndDepth(_data.Tasks, target.Id);
                    var list = parent != null ? parent.Subtasks : _data.Tasks;
                    var ordered = list.OrderBy(t => t.SortOrder).ToList();
                    list.Clear();
                    list.AddRange(ordered);
                    TaskTreeService.NormalizeSortOrder(list);

                    int insertIdx = list.IndexOf(target);
                    if (insertIdx >= 0)
                    {
                        if (slot > sourceIdx) insertIdx++;
                        moved = TaskTreeService.TryMoveTask(_data.Tasks, sourceId, parent?.Id, insertIdx);
                    }
                }
            }

            CleanupVisualDrag();

            if (moved)
            {
                SaveData();
                RefreshAllViews();
            }
        };

        _dragFloatingScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleDown);
        _dragFloatingScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleDown);
        _dragFloatingCard.BeginAnimation(Canvas.TopProperty, settleY);
    }

    private void CancelVisualDrag()
    {
        if (!_isDragging && _dragFloatingCard == null)
            return;

        _isDragging = false;
        _dragCaptureElement?.ReleaseMouseCapture();
        CleanupVisualDrag();
    }

    private void CleanupVisualDrag()
    {
        foreach (var row in _dragRows)
        {
            row.Transform.BeginAnimation(TranslateTransform.YProperty, null);
            row.Card.RenderTransform = null;
            row.Card.Opacity = 1.0;
            row.Card.BorderBrush = row.OriginalBorderBrush;
        }

        _dragRows.Clear();
        DragOverlayCanvas.Children.Clear();
        _dragFloatingCard = null;
        _dragFloatingScale = null;
        _dragNestHint = null;
        _dragSourceCard = null;
        _dragSourceVm = null;
        _dragCaptureElement = null;
        _dragSourceIndex = -1;
        _currentInsertSlot = -1;
        _currentNestTargetIndex = -1;
        _isDragging = false;
        _isSettlingDrag = false;
        UpdateGhostOpacity();
    }

    private bool CanMoveTo(Guid sourceId, Guid? targetParentId)
    {
        if (targetParentId == sourceId)
            return false;

        var sourceNode = TaskTreeService.FindById(_data.Tasks, sourceId);
        if (sourceNode == null)
            return false;

        if (!targetParentId.HasValue)
            return true;

        if (TaskTreeService.IsDescendantOf(sourceNode, targetParentId.Value))
            return false;

        var (_, _, targetDepth) = TaskTreeService.FindParentAndDepth(_data.Tasks, targetParentId.Value);
        if (targetDepth < 0)
            return false;

        int sourceHeight = TaskTreeService.GetSubtreeHeight(sourceNode);
        return targetDepth + 1 + sourceHeight <= TaskTreeService.MaxSubtaskDepth;
    }

    private static Border? FindParentRowCard(DependencyObject? d)
    {
        while (d != null)
        {
            if (d is Border b && b.Name == "RowCard")
                return b;
            d = VisualTreeHelper.GetParent(d);
        }
        return null;
    }

    private static T? FindVisualChildByName<T>(DependencyObject parent, string name) where T : FrameworkElement
    {
        int count = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T typed && typed.Name == name)
                return typed;

            var nested = FindVisualChildByName<T>(child, name);
            if (nested != null)
                return nested;
        }
        return null;
    }

    // Schedule / Recurring handlers
    private void AddFutureTask_Click(object sender, RoutedEventArgs e) =>
        OpenCreateTaskDialog(initialDate: Today.AddDays(1));

    private void AddRecurrenceRule_Click(object sender, RoutedEventArgs e) =>
        OpenCreateTaskDialog(forceRecurring: true);

    private void ToggleRule_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement el && el.Tag is Guid ruleId)
        {
            var rule = _data.RecurrenceRules.FirstOrDefault(r => r.Id == ruleId);
            if (rule != null)
            {
                rule.IsEnabled = !rule.IsEnabled;
                if (rule.IsEnabled)
                    DayRolloverService.ProcessDayRollover(_data, _settings, DateTime.Now, DateTime.UtcNow);
                SaveData();
                RefreshAllViews();
            }
        }
    }

    private void EditRule_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement el && el.Tag is Guid ruleId)
        {
            var rule = _data.RecurrenceRules.FirstOrDefault(r => r.Id == ruleId);
            if (rule == null) return;

            var dialog = new TaskEditorWindow(Today, existingRule: rule);
            if (dialog.ShowDialog() == true && dialog.Result != null)
            {
                ApplyEditorResult(null, rule, dialog.Result);
            }
        }
    }

    private void DeleteRule_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement el && el.Tag is Guid ruleId)
        {
            _data.RecurrenceRules.RemoveAll(r => r.Id == ruleId);
            SaveData();
            RefreshAllViews();
        }
    }

    // Deferred search
    private void DeferredSearch_Changed(object sender, TextChangedEventArgs e)
    {
        DeferredSearchPlaceholder.Visibility = string.IsNullOrEmpty(DeferredSearchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
        RefreshAllViews();
    }

    // Archive clear
    private void ClearArchive_Click(object sender, RoutedEventArgs e)
    {
        if (!_data.Tasks.Any(t => t.Status == TaskStatusKind.Archived))
            return;

        var res = System.Windows.MessageBox.Show(
            LocalizationManager.Get("Str_Archive_ClearConfirm"),
            "NagMe",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (res == MessageBoxResult.Yes)
        {
            _data.Tasks.RemoveAll(t => t.Status == TaskStatusKind.Archived);
            SaveData();
            RefreshAllViews();
        }
    }

    // Resize thumbs
    private void ResizeRight_DragDelta(object sender, DragDeltaEventArgs e)
    {
        if (_settings.LockPosition) return;
        Width = Math.Max(MinWidth, Width + e.HorizontalChange);
        ScheduleAutoFitHeight();
    }

    private void ResizeBottom_DragDelta(object sender, DragDeltaEventArgs e)
    {
        if (_settings.LockPosition || _settings.IsCompactMode || TabToday.IsChecked == true) return;
        Height = Math.Max(220, Height + e.VerticalChange);
    }

    private void ResizeCorner_DragDelta(object sender, DragDeltaEventArgs e)
    {
        if (_settings.LockPosition || _settings.IsCompactMode || TabToday.IsChecked == true) return;
        Width = Math.Max(MinWidth, Width + e.HorizontalChange);
        Height = Math.Max(220, Height + e.VerticalChange);
    }

    // Persistence helpers
    private void SaveData()
    {
        if (_isSmokeTest) return;
        _storage.SaveData(_data);
    }

    private void SaveSettings()
    {
        if (_isSmokeTest) return;
        _storage.SaveSettings(_settings);
    }

    private void SaveAll()
    {
        if (_isSmokeTest) return;
        _storage.SaveData(_data);
        _storage.SaveSettings(_settings);
    }

    // Internal hooks for automated showcase screenshot generator
    internal void SelectTabForCapture(int index)
    {
        TabToday.IsChecked = index == 0;
        TabSchedule.IsChecked = index == 1;
        TabDeferred.IsChecked = index == 2;
        TabArchive.IsChecked = index == 3;
        RefreshAllViews(skipAutoFit: index != 0);
    }

    internal void SetCompactForCapture(bool compact)
    {
        _settings.IsCompactMode = compact;
        ApplyCompactState(updateHeight: true);
    }

    internal void ExpandTaskForCapture(Guid taskId)
    {
        if (TodayTasksList.ItemsSource is IEnumerable<TaskRowViewModel> rows)
        {
            var target = rows.FirstOrDefault(r => r.Item.Id == taskId);
            if (target != null)
            {
                if (_expandedTaskVm != null && !ReferenceEquals(_expandedTaskVm, target))
                    _expandedTaskVm.IsDetailExpanded = false;
                _expandedTaskVm = target;
                _expandedTaskId = target.Item.Id;
                target.IsDetailExpanded = true;
                UpdateGhostOpacity(immediate: true);
                FitHeightToContent(animate: false);
            }
        }
    }

    internal void CollapseExpandedForCapture() => CollapseExpandedTask(updateLayout: false);

    internal void OpenInlineSubtaskForCapture(Guid parentId)
    {
        OpenInlineSubtaskBar(parentId);
    }

    internal void CloseInlineSubtaskForCapture() => CloseInlineSubtaskBar(updateLayout: false);

    internal void RefreshForCapture()
    {
        ApplyCurrentLanguageToWindow();
        RefreshAllViews();
        UpdateHeaderControls();
    }

    internal void FitHeightNowForCapture() => FitHeightToContent(animate: false);

    internal System.Windows.Controls.Calendar HeaderCalendarForCapture => HeaderCalendar;

    internal static string GetQuickColorNameForCapture(string nameKey) => LocalizationManager.Get(nameKey);

    internal static (string NameKey, string? Hex)[] QuickColorOptionsForCapture => QuickColorOptions;

    internal static string[] InlineQuickColorsForCapture => InlineQuickColors;
}
