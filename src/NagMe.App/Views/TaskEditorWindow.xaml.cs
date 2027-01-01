using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using NagMe.App.Services;
using NagMe.Core.Models;
using NagMe.Core.Services;
using MediaColor = System.Windows.Media.Color;
using Button = System.Windows.Controls.Button;
using Panel = System.Windows.Controls.Panel;
using Forms = System.Windows.Forms;

namespace NagMe.App.Views;

public sealed class TaskEditorResult
{
    public bool IsRecurringRule { get; init; }
    public string Title { get; init; } = string.Empty;
    public string? Notes { get; init; }
    public bool IsPriority { get; init; }
    public string? ColorTag { get; init; }
    public DateOnly ScheduledDate { get; init; }
    public ReminderConfig Reminder { get; init; } = new();
    public RecurrenceRule? Rule { get; init; }
}

public partial class TaskEditorWindow : Window
{
    private static readonly string?[] ColorOptions =
    {
        null, "#E53935", "#FB8C00", "#FFEE58", "#00C853", "#00E5FF", "#2962FF", "#AA00FF", "#FF4081", "#8D6E63", "#CFD8DC"
    };

    private readonly DateOnly _today;
    private readonly bool _isSubtask;
    private readonly bool _editingRuleOnly;
    private readonly RecurrenceRule? _existingRule;
    private string? _selectedColor;
    private string? _selectedReminderColor;

    public TaskEditorResult? Result { get; private set; }

    public TaskEditorWindow(
        DateOnly today,
        TaskItem? existingTask = null,
        RecurrenceRule? existingRule = null,
        string? initialTitle = null,
        bool isSubtask = false,
        bool forceRecurring = false,
        DateOnly? initialDate = null,
        bool focusReminder = false)
    {
        InitializeComponent();
        Language = XmlLanguage.GetLanguage(LocalizationCore.CurrentLanguageTag);
        _today = today;
        _isSubtask = isSubtask;
        _existingRule = existingRule;
        _editingRuleOnly = existingRule != null || forceRecurring;

        for (int m = 1; m <= 12; m++)
        {
            YearMonthCombo.Items.Add(new ComboBoxItem { Content = RecurrenceRule.GetMonthNominative(m, LocalizationCore.IsRussian), Tag = m });
        }
        YearMonthCombo.SelectedIndex = today.Month - 1;
        YearDayBox.Text = today.Day.ToString();
        MonthDayBox.Text = today.Day.ToString();
        TargetDatePicker.SelectedDate = (initialDate ?? today).ToDateTime(TimeOnly.MinValue);

        if (existingRule != null)
        {
            HeaderTitle.Text = LocalizationManager.Get("Str_Editor_EditRecurring");
            TitleBox.Text = existingRule.Title;
            NotesBox.Text = existingRule.Notes ?? "";
            PriorityCheck.IsChecked = existingRule.IsPriority;
            _selectedColor = existingRule.ColorTag;

            SchedTodayRadio.Visibility = Visibility.Collapsed;
            SchedDateRadio.Visibility = Visibility.Collapsed;
            SchedRepeatRadio.IsChecked = true;
            LoadRecurrenceRule(existingRule);
            LoadReminder(existingRule.ReminderTemplate);
        }
        else if (existingTask != null)
        {
            HeaderTitle.Text = isSubtask
                ? LocalizationManager.Get("Str_Editor_EditSubtask")
                : LocalizationManager.Get("Str_Editor_EditTask");
            TitleBox.Text = existingTask.Title;
            NotesBox.Text = existingTask.Notes ?? "";
            PriorityCheck.IsChecked = existingTask.IsPriority;
            _selectedColor = existingTask.ColorTag;

            if (isSubtask)
            {
                ScheduleSection.Visibility = Visibility.Collapsed;
            }
            else if (existingTask.ScheduledDate > today)
            {
                SchedDateRadio.IsChecked = true;
                TargetDatePicker.SelectedDate = existingTask.ScheduledDate.ToDateTime(TimeOnly.MinValue);
            }
            else
            {
                SchedTodayRadio.IsChecked = true;
            }

            if (existingTask.RecurrenceRuleId.HasValue)
            {
                SchedRepeatRadio.IsEnabled = false;
            }

            LoadReminder(existingTask.Reminder);
        }
        else
        {
            HeaderTitle.Text = forceRecurring
                ? LocalizationManager.Get("Str_Editor_NewRecurring")
                : isSubtask
                    ? LocalizationManager.Get("Str_Editor_NewSubtask")
                    : LocalizationManager.Get("Str_Editor_NewTask");

            TitleBox.Text = initialTitle ?? "";

            if (isSubtask)
            {
                ScheduleSection.Visibility = Visibility.Collapsed;
            }
            else if (forceRecurring)
            {
                SchedTodayRadio.Visibility = Visibility.Collapsed;
                SchedDateRadio.Visibility = Visibility.Collapsed;
                SchedRepeatRadio.IsChecked = true;
                RecurrencePatternCombo.SelectedIndex = 0;
            }
            else if (initialDate.HasValue && initialDate.Value > today)
            {
                SchedDateRadio.IsChecked = true;
                TargetDatePicker.SelectedDate = initialDate.Value.ToDateTime(TimeOnly.MinValue);
            }
            else
            {
                SchedTodayRadio.IsChecked = true;
            }

            var defaultTime = TimeOnly.FromDateTime(DateTime.Now.AddMinutes(30));
            TimeHourBox.Text = $"{defaultTime.Hour:00}";
            TimeMinuteBox.Text = $"{defaultTime.Minute:00}";
            ReminderModeCombo.SelectedIndex = 0;
            SoundOverrideCombo.SelectedIndex = 0;

            if (focusReminder)
            {
                ReminderEnabledCheck.IsChecked = true;
            }
        }

        BuildColorSwatches();
        BuildReminderColorSwatches();
        UpdateTextCounters();
        UpdateSchedulePanels();
        UpdateReminderPanels();

        Loaded += (_, _) =>
        {
            TitleBox.Focus();
            TitleBox.CaretIndex = TitleBox.Text.Length;
        };
    }

    private void BuildColorSwatches()
    {
        BuildSwatchStrip(ColorSwatchesPanel, _selectedColor, hex =>
        {
            _selectedColor = hex;
            BuildColorSwatches();
        }, LocalizationManager.Get("Str_Editor_TaskColorDialog"));
    }

    private void BuildReminderColorSwatches()
    {
        BuildSwatchStrip(ReminderColorSwatchesPanel, _selectedReminderColor, hex =>
        {
            _selectedReminderColor = hex;
            BuildReminderColorSwatches();
        }, LocalizationManager.Get("Str_Editor_ReminderColorDialog"));
    }

    private void BuildSwatchStrip(Panel panel, string? currentHex, Action<string?> onSelected, string dialogTitle)
    {
        panel.Children.Clear();
        bool isCustomHex = !string.IsNullOrWhiteSpace(currentHex) &&
                           !ColorOptions.Any(o => string.Equals(o, currentHex, StringComparison.OrdinalIgnoreCase));

        foreach (var hex in ColorOptions)
        {
            bool isSelected = string.Equals(currentHex, hex, StringComparison.OrdinalIgnoreCase);
            panel.Children.Add(CreateSwatchButton(hex, isSelected, hex == null ? LocalizationManager.Get("Str_Common_Default") : hex, () => onSelected(hex)));
        }

        if (isCustomHex)
        {
            panel.Children.Add(CreateSwatchButton(currentHex, true, currentHex!, () => onSelected(currentHex)));
        }

        var customBtn = new Button
        {
            Width = 22,
            Height = 20,
            Margin = new Thickness(4, 0, 0, 0),
            Cursor = System.Windows.Input.Cursors.Hand,
            ToolTip = LocalizationManager.Format("Str_Editor_CustomColorTooltip", dialogTitle)
        };
        var customBorder = new Border
        {
            CornerRadius = new CornerRadius(10),
            BorderThickness = new Thickness(1),
            BorderBrush = (System.Windows.Media.Brush)FindResource("BorderStrongBrush"),
            Background = (System.Windows.Media.Brush)FindResource("PillBgBrush"),
            Child = new TextBlock
            {
                Text = "…",
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                Foreground = (System.Windows.Media.Brush)FindResource("TextPrimaryBrush"),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, -3, 0, 0)
            }
        };
        var customTemplate = new ControlTemplate(typeof(Button));
        customTemplate.VisualTree = new FrameworkElementFactory(typeof(ContentPresenter));
        customBtn.Template = customTemplate;
        customBtn.Content = customBorder;
        customBtn.Click += (_, _) =>
        {
            using var dlg = new Forms.ColorDialog { FullOpen = true };
            if (!string.IsNullOrWhiteSpace(currentHex))
            {
                var mc = ThemeManager.ParseHexColor(currentHex, Colors.DodgerBlue);
                dlg.Color = System.Drawing.Color.FromArgb(mc.R, mc.G, mc.B);
            }
            if (dlg.ShowDialog() == Forms.DialogResult.OK)
            {
                var picked = $"#{dlg.Color.R:X2}{dlg.Color.G:X2}{dlg.Color.B:X2}";
                onSelected(picked);
            }
        };
        panel.Children.Add(customBtn);
    }

    private Button CreateSwatchButton(string? hex, bool isSelected, string tooltip, Action onClick)
    {
        var btn = new Button
        {
            Width = 20,
            Height = 20,
            Margin = new Thickness(3, 0, 0, 0),
            Cursor = System.Windows.Input.Cursors.Hand,
            Tag = hex,
            ToolTip = tooltip
        };

        var border = new Border
        {
            CornerRadius = new CornerRadius(10),
            BorderThickness = new Thickness(isSelected ? 2 : 1),
            BorderBrush = isSelected
                ? (System.Windows.Media.Brush)FindResource("TextPrimaryBrush")
                : (System.Windows.Media.Brush)FindResource("BorderStrongBrush"),
            Background = hex == null
                ? System.Windows.Media.Brushes.Transparent
                : new SolidColorBrush(ThemeManager.ParseHexColor(hex, Colors.Gray))
        };

        if (hex == null)
        {
            border.Child = new TextBlock
            {
                Text = "×",
                FontSize = 11,
                Foreground = (System.Windows.Media.Brush)FindResource("TextMutedBrush"),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        var template = new ControlTemplate(typeof(Button));
        template.VisualTree = new FrameworkElementFactory(typeof(ContentPresenter));
        btn.Template = template;
        btn.Content = border;
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private void LoadRecurrenceRule(RecurrenceRule rule)
    {
        RecurrencePatternCombo.SelectedIndex = rule.Pattern switch
        {
            RecurrencePattern.Daily => 0,
            RecurrencePattern.Weekly => 1,
            RecurrencePattern.Monthly => 2,
            RecurrencePattern.Yearly => 3,
            _ => 0
        };

        DailyIntervalBox.Text = rule.Interval.ToString();
        DayMon.IsChecked = rule.DaysOfWeek.Contains(DayOfWeek.Monday);
        DayTue.IsChecked = rule.DaysOfWeek.Contains(DayOfWeek.Tuesday);
        DayWed.IsChecked = rule.DaysOfWeek.Contains(DayOfWeek.Wednesday);
        DayThu.IsChecked = rule.DaysOfWeek.Contains(DayOfWeek.Thursday);
        DayFri.IsChecked = rule.DaysOfWeek.Contains(DayOfWeek.Friday);
        DaySat.IsChecked = rule.DaysOfWeek.Contains(DayOfWeek.Saturday);
        DaySun.IsChecked = rule.DaysOfWeek.Contains(DayOfWeek.Sunday);
        MonthDayBox.Text = rule.DayOfMonth.ToString();
        YearDayBox.Text = rule.DayOfMonth.ToString();
        YearMonthCombo.SelectedIndex = Math.Clamp(rule.MonthOfYear - 1, 0, 11);

        var lines = new List<string>();
        foreach (var s in rule.Subtasks)
        {
            lines.Add(s.Title);
            foreach (var c in s.Subtasks)
            {
                lines.Add("  " + c.Title);
            }
        }
        TemplateSubtasksBox.Text = string.Join(Environment.NewLine, lines);
    }

    private void LoadReminder(ReminderConfig reminder)
    {
        ReminderEnabledCheck.IsChecked = reminder.IsEnabled && reminder.Mode != ReminderMode.None;
        ReminderModeCombo.SelectedIndex = reminder.Mode switch
        {
            ReminderMode.AtTime => 0,
            ReminderMode.Interval => 1,
            ReminderMode.AtTimeThenInterval => 2,
            _ => 0
        };

        var time = reminder.TimeOfDay ?? TimeOnly.FromDateTime(DateTime.Now.AddMinutes(30));
        TimeHourBox.Text = $"{time.Hour:00}";
        TimeMinuteBox.Text = $"{time.Minute:00}";
        IntervalBox.Text = Math.Max(1, reminder.IntervalMinutes).ToString();
        _selectedReminderColor = reminder.ColorHex;

        string soundTag = reminder.SoundOverride?.ToString() ?? "";
        SoundOverrideCombo.SelectedIndex = 0;
        for (int i = 0; i < SoundOverrideCombo.Items.Count; i++)
        {
            if (SoundOverrideCombo.Items[i] is ComboBoxItem item &&
                string.Equals(item.Tag as string, soundTag, StringComparison.OrdinalIgnoreCase))
            {
                SoundOverrideCombo.SelectedIndex = i;
                break;
            }
        }
    }

    private void ScheduleMode_Changed(object sender, RoutedEventArgs e) => UpdateSchedulePanels();

    private void RecurrencePattern_Changed(object sender, SelectionChangedEventArgs e) => UpdateRecurrencePanels();

    private void ReminderEnabled_Changed(object sender, RoutedEventArgs e) => UpdateReminderPanels();

    private void ReminderMode_Changed(object sender, SelectionChangedEventArgs e) => UpdateReminderPanels();

    private void UpdateSchedulePanels()
    {
        if (SpecificDatePanel == null || RecurrencePanel == null)
            return;

        SpecificDatePanel.Visibility = SchedDateRadio.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        RecurrencePanel.Visibility = SchedRepeatRadio.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        UpdateRecurrencePanels();
    }

    private void UpdateRecurrencePanels()
    {
        if (DailyPanel == null || WeeklyPanel == null || MonthlyPanel == null || YearlyPanel == null)
            return;

        var tag = (RecurrencePatternCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "Daily";
        DailyPanel.Visibility = tag == "Daily" ? Visibility.Visible : Visibility.Collapsed;
        WeeklyPanel.Visibility = tag == "Weekly" ? Visibility.Visible : Visibility.Collapsed;
        MonthlyPanel.Visibility = tag == "Monthly" ? Visibility.Visible : Visibility.Collapsed;
        YearlyPanel.Visibility = tag == "Yearly" ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateReminderPanels()
    {
        if (ReminderDetailsPanel == null || TimePanel == null || IntervalPanel == null)
            return;

        bool enabled = ReminderEnabledCheck.IsChecked == true;
        ReminderDetailsPanel.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
        if (!enabled)
            return;

        var tag = (ReminderModeCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "AtTime";
        TimePanel.Visibility = tag is "AtTime" or "AtTimeThenInterval" ? Visibility.Visible : Visibility.Collapsed;
        IntervalPanel.Visibility = tag is "Interval" or "AtTimeThenInterval" ? Visibility.Visible : Visibility.Collapsed;
    }

    private void PresetInterval_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string mins)
        {
            IntervalBox.Text = mins;
        }
    }

    private static bool IsValidBoundedNumberInput(
        string currentText,
        int selectionStart,
        int selectionLength,
        string incomingText,
        int maxLength,
        int maxValue)
    {
        if (string.IsNullOrEmpty(incomingText) || !incomingText.All(char.IsDigit))
            return false;

        int safeStart = Math.Clamp(selectionStart, 0, currentText.Length);
        int safeLen = Math.Clamp(selectionLength, 0, currentText.Length - safeStart);
        var candidate = currentText.Remove(safeStart, safeLen).Insert(safeStart, incomingText);

        return candidate.Length <= maxLength &&
               int.TryParse(candidate, out int value) &&
               value >= 0 &&
               value <= maxValue;
    }

    private static void ValidatePreviewText(System.Windows.Controls.TextBox box, TextCompositionEventArgs e, int maxLength, int maxValue)
    {
        e.Handled = !IsValidBoundedNumberInput(box.Text, box.SelectionStart, box.SelectionLength, e.Text, maxLength, maxValue);
    }

    private static void ValidatePaste(System.Windows.Controls.TextBox box, DataObjectPastingEventArgs e, int maxLength, int maxValue)
    {
        if (e.DataObject.GetDataPresent(System.Windows.DataFormats.Text))
        {
            var text = e.DataObject.GetData(System.Windows.DataFormats.Text) as string ?? string.Empty;
            if (!IsValidBoundedNumberInput(box.Text, box.SelectionStart, box.SelectionLength, text, maxLength, maxValue))
                e.CancelCommand();
        }
        else
        {
            e.CancelCommand();
        }
    }

    private void TimeHourBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
        => ValidatePreviewText(TimeHourBox, e, maxLength: 2, maxValue: 23);

    private void TimeMinuteBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
        => ValidatePreviewText(TimeMinuteBox, e, maxLength: 2, maxValue: 59);

    private void IntervalBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
        => ValidatePreviewText(IntervalBox, e, maxLength: 4, maxValue: 1440);

    private void TimeHourBox_Pasting(object sender, DataObjectPastingEventArgs e)
        => ValidatePaste(TimeHourBox, e, maxLength: 2, maxValue: 23);

    private void TimeMinuteBox_Pasting(object sender, DataObjectPastingEventArgs e)
        => ValidatePaste(TimeMinuteBox, e, maxLength: 2, maxValue: 59);

    private void IntervalBox_Pasting(object sender, DataObjectPastingEventArgs e)
        => ValidatePaste(IntervalBox, e, maxLength: 4, maxValue: 1440);

    private void DigitsOnly_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Space)
            e.Handled = true;
    }

    private void TimeBox_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Space)
        {
            e.Handled = true;
            return;
        }

        if (sender is not System.Windows.Controls.TextBox box)
            return;

        if (e.Key is not (Key.Up or Key.Down))
            return;

        int maxValue = ReferenceEquals(box, TimeHourBox) ? 23 : 59;
        int current = int.TryParse(box.Text.Trim(), out int parsed) ? Math.Clamp(parsed, 0, maxValue) : 0;
        int delta = e.Key == Key.Up ? 1 : -1;
        int next = (current + delta + (maxValue + 1)) % (maxValue + 1);
        box.Text = $"{next:00}";
        box.CaretIndex = box.Text.Length;
        e.Handled = true;
    }

    private void TimeHourBox_LostFocus(object sender, RoutedEventArgs e)
    {
        int val = int.TryParse(TimeHourBox.Text.Trim(), out int parsed) ? Math.Clamp(parsed, 0, 23) : 0;
        TimeHourBox.Text = $"{val:00}";
    }

    private void TimeMinuteBox_LostFocus(object sender, RoutedEventArgs e)
    {
        int val = int.TryParse(TimeMinuteBox.Text.Trim(), out int parsed) ? Math.Clamp(parsed, 0, 59) : 0;
        TimeMinuteBox.Text = $"{val:00}";
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
            DragMove();
    }

    private void TitleBox_TextChanged(object sender, TextChangedEventArgs e) => UpdateTextCounters();

    private void NotesBox_TextChanged(object sender, TextChangedEventArgs e) => UpdateTextCounters();

    private void UpdateTextCounters()
    {
        if (TitleCounterText != null && TitleBox != null)
            TitleCounterText.Text = $"{TitleBox.Text.Length} / {TaskItem.MaxTitleLength}";
        if (NotesCounterText != null && NotesBox != null)
            NotesCounterText.Text = $"{NotesBox.Text.Length} / {TaskItem.MaxNotesLength}";
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var title = TaskItem.ClampTitle(TitleBox.Text);
        if (string.IsNullOrEmpty(title))
        {
            System.Windows.MessageBox.Show(LocalizationManager.Get("Str_Editor_ErrEmptyTitle"), "NagMe", MessageBoxButton.OK, MessageBoxImage.Warning);
            TitleBox.Focus();
            return;
        }

        var reminder = BuildReminderConfig();
        if (reminder == null)
            return;

        var notes = TaskItem.ClampNotes(NotesBox.Text);
        bool isRule = !_isSubtask && (SchedRepeatRadio.IsChecked == true || _editingRuleOnly);
        if (isRule)
        {
            var rule = BuildRecurrenceRule(title, notes, reminder);
            if (rule == null)
                return;

            Result = new TaskEditorResult
            {
                IsRecurringRule = true,
                Title = title,
                Notes = notes,
                IsPriority = PriorityCheck.IsChecked == true,
                ColorTag = _selectedColor,
                ScheduledDate = _today,
                Reminder = reminder,
                Rule = rule
            };
        }
        else
        {
            DateOnly scheduled = _today;
            if (!_isSubtask && SchedDateRadio.IsChecked == true && TargetDatePicker.SelectedDate.HasValue)
            {
                scheduled = DateOnly.FromDateTime(TargetDatePicker.SelectedDate.Value);
            }

            Result = new TaskEditorResult
            {
                IsRecurringRule = false,
                Title = title,
                Notes = notes,
                IsPriority = PriorityCheck.IsChecked == true,
                ColorTag = _selectedColor,
                ScheduledDate = scheduled,
                Reminder = reminder
            };
        }

        DialogResult = true;
        Close();
    }

    private ReminderConfig? BuildReminderConfig()
    {
        if (ReminderEnabledCheck.IsChecked != true)
            return new ReminderConfig { IsEnabled = false, Mode = ReminderMode.None };

        var tag = (ReminderModeCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "AtTime";
        var mode = tag switch
        {
            "Interval" => ReminderMode.Interval,
            "AtTimeThenInterval" => ReminderMode.AtTimeThenInterval,
            _ => ReminderMode.AtTime
        };

        TimeOnly? timeOfDay = null;
        if (mode is ReminderMode.AtTime or ReminderMode.AtTimeThenInterval)
        {
            if (!int.TryParse(TimeHourBox.Text.Trim(), out int h) || h is < 0 or > 23 ||
                !int.TryParse(TimeMinuteBox.Text.Trim(), out int m) || m is < 0 or > 59)
            {
                System.Windows.MessageBox.Show(LocalizationManager.Get("Str_Editor_ErrInvalidTime"), "NagMe", MessageBoxButton.OK, MessageBoxImage.Warning);
                return null;
            }
            timeOfDay = new TimeOnly(h, m);
        }

        int interval = 10;
        if (mode is ReminderMode.Interval or ReminderMode.AtTimeThenInterval)
        {
            if (!int.TryParse(IntervalBox.Text.Trim(), out interval) || interval < 1 || interval > 1440)
            {
                System.Windows.MessageBox.Show(LocalizationManager.Get("Str_Editor_ErrInvalidInterval"), "NagMe", MessageBoxButton.OK, MessageBoxImage.Warning);
                return null;
            }
        }

        BuiltInSound? soundOverride = null;
        var soundTag = (SoundOverrideCombo.SelectedItem as ComboBoxItem)?.Tag as string;
        if (!string.IsNullOrEmpty(soundTag) && Enum.TryParse<BuiltInSound>(soundTag, out var parsedSound))
        {
            soundOverride = parsedSound;
        }

        return new ReminderConfig
        {
            IsEnabled = true,
            Mode = mode,
            TimeOfDay = timeOfDay,
            IntervalMinutes = interval,
            SoundOverride = soundOverride,
            ColorHex = _selectedReminderColor
        };
    }

    private RecurrenceRule? BuildRecurrenceRule(string title, string? notes, ReminderConfig reminder)
    {
        var tag = (RecurrencePatternCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "Daily";
        var pattern = Enum.TryParse<RecurrencePattern>(tag, out var p) ? p : RecurrencePattern.Daily;

        var rule = _existingRule != null ? new RecurrenceRule { Id = _existingRule.Id, StartDate = _existingRule.StartDate } : new RecurrenceRule { StartDate = _today };
        rule.Title = title;
        rule.Notes = notes;
        rule.ColorTag = _selectedColor;
        rule.IsPriority = PriorityCheck.IsChecked == true;
        rule.IsEnabled = _existingRule?.IsEnabled ?? true;
        rule.Pattern = pattern;
        rule.ReminderTemplate = reminder.Clone(clearRuntimeState: true);
        rule.LastGeneratedDate = null; // allow immediate evaluation if matches today

        switch (pattern)
        {
            case RecurrencePattern.Daily:
                if (!int.TryParse(DailyIntervalBox.Text.Trim(), out int di) || di < 1 || di > 365)
                {
                    System.Windows.MessageBox.Show(LocalizationManager.Get("Str_Editor_ErrDailyInterval"), "NagMe", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return null;
                }
                rule.Interval = di;
                break;

            case RecurrencePattern.Weekly:
                var days = new List<DayOfWeek>();
                if (DayMon.IsChecked == true) days.Add(DayOfWeek.Monday);
                if (DayTue.IsChecked == true) days.Add(DayOfWeek.Tuesday);
                if (DayWed.IsChecked == true) days.Add(DayOfWeek.Wednesday);
                if (DayThu.IsChecked == true) days.Add(DayOfWeek.Thursday);
                if (DayFri.IsChecked == true) days.Add(DayOfWeek.Friday);
                if (DaySat.IsChecked == true) days.Add(DayOfWeek.Saturday);
                if (DaySun.IsChecked == true) days.Add(DayOfWeek.Sunday);
                if (days.Count == 0)
                {
                    System.Windows.MessageBox.Show(LocalizationManager.Get("Str_Editor_ErrNoDays"), "NagMe", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return null;
                }
                rule.DaysOfWeek = days;
                break;

            case RecurrencePattern.Monthly:
                if (!int.TryParse(MonthDayBox.Text.Trim(), out int md) || md is < 1 or > 31)
                {
                    System.Windows.MessageBox.Show(LocalizationManager.Get("Str_Editor_ErrMonthDay"), "NagMe", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return null;
                }
                rule.DayOfMonth = md;
                break;

            case RecurrencePattern.Yearly:
                if (!int.TryParse(YearDayBox.Text.Trim(), out int yd) || yd is < 1 or > 31)
                {
                    System.Windows.MessageBox.Show(LocalizationManager.Get("Str_Editor_ErrYearDay"), "NagMe", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return null;
                }
                rule.DayOfMonth = yd;
                rule.MonthOfYear = YearMonthCombo.SelectedIndex + 1;
                break;
        }

        rule.Subtasks = ParseSubtaskTemplates(TemplateSubtasksBox.Text);
        return rule;
    }

    private static List<SubtaskTemplate> ParseSubtaskTemplates(string raw)
    {
        var roots = new List<SubtaskTemplate>();
        if (string.IsNullOrWhiteSpace(raw))
            return roots;

        SubtaskTemplate? lastRoot = null;
        foreach (var rawLine in raw.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None))
        {
            if (string.IsNullOrWhiteSpace(rawLine))
                continue;

            bool indented = rawLine.StartsWith("  ") || rawLine.StartsWith("\t");
            var clean = TaskItem.ClampTitle(rawLine);
            if (indented && lastRoot != null)
            {
                lastRoot.Subtasks.Add(new SubtaskTemplate { Title = clean });
            }
            else
            {
                lastRoot = new SubtaskTemplate { Title = clean };
                roots.Add(lastRoot);
            }
        }
        return roots;
    }

    private static string? NullIfEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
