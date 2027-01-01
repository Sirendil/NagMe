using System.Windows;
using System.Windows.Media;
using NagMe.App.Services;
using NagMe.Core.Models;
using NagMe.Core.Services;
using MediaColor = System.Windows.Media.Color;

namespace NagMe.App.Views;

public partial class AlarmPopupWindow : Window
{
    public FiredReminder Reminder { get; }

    public event Action<Guid>? CompleteRequested;
    public event Action<Guid, int>? SnoozeRequested;
    public event Action<Guid>? DisableRequested;
    public event Action<AlarmPopupWindow>? Dismissed;

    private bool _handled;

    public AlarmPopupWindow(FiredReminder reminder, int stackIndex)
    {
        InitializeComponent();
        Reminder = reminder;

        TitleText.Text = reminder.Title;

        if (!string.IsNullOrWhiteSpace(reminder.ParentPath))
        {
            BreadcrumbText.Text = reminder.ParentPath;
            BreadcrumbText.Visibility = Visibility.Visible;
        }

        MetaText.Text = reminder.Mode switch
        {
            ReminderMode.Interval => LocalizationManager.Format("Str_Alarm_MetaInterval", reminder.IntervalMinutes),
            ReminderMode.AtTimeThenInterval => LocalizationManager.Format("Str_Alarm_MetaTimeInterval", reminder.IntervalMinutes),
            _ => LocalizationManager.Get("Str_Alarm_MetaOnce")
        };

        if (reminder.MissedCount > 1)
        {
            MissedText.Text = LocalizationManager.Format("Str_Alarm_Missed", reminder.MissedCount);
            MissedBadge.Visibility = Visibility.Visible;
        }

        if (!string.IsNullOrWhiteSpace(reminder.ColorHex))
        {
            var c = ThemeManager.ParseHexColor(reminder.ColorHex, MediaColor.FromRgb(0x00, 0x78, 0xD4));
            var mainBrush = new SolidColorBrush(c);
            mainBrush.Freeze();
            var subtleBrush = new SolidColorBrush(MediaColor.FromArgb(46, c.R, c.G, c.B));
            subtleBrush.Freeze();

            double lum = (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255.0;
            var fgBrush = new SolidColorBrush(lum > 0.62 ? MediaColor.FromRgb(0x12, 0x12, 0x14) : Colors.White);
            fgBrush.Freeze();

            PopupBorder.BorderBrush = mainBrush;
            BellBadge.Background = subtleBrush;
            BellIcon.Foreground = mainBrush;
            HeaderLabel.Foreground = mainBrush;
            CompleteBtn.Background = mainBrush;
            CompleteBtn.Foreground = fgBrush;
        }

        Loaded += (_, _) => PositionBottomRight(stackIndex);
        Closed += (_, _) =>
        {
            if (!_handled)
            {
                _handled = true;
                Dismissed?.Invoke(this);
            }
        };
    }

    public void PositionBottomRight(int stackIndex)
    {
        var work = SystemParameters.WorkArea;
        Left = work.Right - ActualWidth - 18;
        Top = Math.Max(work.Top + 18, work.Bottom - ActualHeight - 18 - stackIndex * 18);
    }

    private void Complete_Click(object sender, RoutedEventArgs e)
    {
        _handled = true;
        CompleteRequested?.Invoke(Reminder.TaskId);
        Dismissed?.Invoke(this);
        Close();
    }

    private void Snooze5_Click(object sender, RoutedEventArgs e) => DoSnooze(5);
    private void Snooze10_Click(object sender, RoutedEventArgs e) => DoSnooze(10);
    private void Snooze15_Click(object sender, RoutedEventArgs e) => DoSnooze(15);

    private void DoSnooze(int minutes)
    {
        _handled = true;
        SnoozeRequested?.Invoke(Reminder.TaskId, minutes);
        Dismissed?.Invoke(this);
        Close();
    }

    private void DisableAlarm_Click(object sender, RoutedEventArgs e)
    {
        _handled = true;
        DisableRequested?.Invoke(Reminder.TaskId);
        Dismissed?.Invoke(this);
        Close();
    }

    private void Dismiss_Click(object sender, RoutedEventArgs e)
    {
        _handled = true;
        Dismissed?.Invoke(this);
        Close();
    }
}
