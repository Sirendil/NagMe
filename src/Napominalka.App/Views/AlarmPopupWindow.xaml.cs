using System.Windows;
using Napominalka.Core.Models;
using Napominalka.Core.Services;

namespace Napominalka.App.Views;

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
            ReminderMode.Interval => $"Повтор каждые {reminder.IntervalMinutes} мин",
            ReminderMode.AtTimeThenInterval => $"По времени · далее каждые {reminder.IntervalMinutes} мин",
            _ => "Одноразовое напоминание"
        };

        if (reminder.MissedCount > 1)
        {
            MissedText.Text = $"Пропущено сигналов: {reminder.MissedCount} (объединены в один)";
            MissedBadge.Visibility = Visibility.Visible;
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
