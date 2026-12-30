using System.Windows;
using System.Windows.Media;
using Napominalka.App.Services;
using Napominalka.Core.Models;
using Napominalka.Core.Services;

namespace Napominalka.App.ViewModels;

public sealed class TaskRowViewModel
{
    public required TaskItem Item { get; init; }

    public int Depth { get; init; }

    public bool IsRoot => Depth == 0;

    public bool CanAddSubtask => Depth < TaskTreeService.MaxSubtaskDepth;

    public bool HasSubtasks => Item.Subtasks.Count > 0;

    public bool IsExpanded => Item.IsExpanded;

    public string ExpandGlyph => Item.IsExpanded ? "\uE70D" : "\uE76C"; // ChevronDown / ChevronRight

    public Thickness IndentMargin => new(Depth * 20, 0, 0, 0);

    public bool ShowTreeLine1 => Depth >= 1;

    public bool ShowTreeLine2 => Depth >= 2;

    public string Title => Item.Title;

    public string? Notes => Item.Notes;

    public bool HasNotes => !string.IsNullOrWhiteSpace(Item.Notes);

    public bool IsCompleted => Item.IsCompleted;

    public bool IsPriority => Item.IsPriority;

    public bool HasColorTag => !string.IsNullOrWhiteSpace(Item.ColorTag);

    public System.Windows.Media.Brush ColorTagBrush
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Item.ColorTag))
                return System.Windows.Media.Brushes.Transparent;
            var c = ThemeManager.ParseHexColor(Item.ColorTag, Colors.Transparent);
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }
    }

    public System.Windows.Media.Brush CardTintBrush
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Item.ColorTag))
                return System.Windows.Media.Brushes.Transparent;
            var c = ThemeManager.ParseHexColor(Item.ColorTag, Colors.Transparent);
            var b = new SolidColorBrush(System.Windows.Media.Color.FromArgb(26, c.R, c.G, c.B));
            b.Freeze();
            return b;
        }
    }

    public System.Windows.Media.Brush CardBorderBrush
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Item.ColorTag))
                return (System.Windows.Media.Brush)System.Windows.Application.Current.FindResource("BorderSubtleBrush");
            var c = ThemeManager.ParseHexColor(Item.ColorTag, Colors.Transparent);
            var b = new SolidColorBrush(System.Windows.Media.Color.FromArgb(95, c.R, c.G, c.B));
            b.Freeze();
            return b;
        }
    }

    public string? EffectiveReminderColorHex =>
        !string.IsNullOrWhiteSpace(Item.Reminder.ColorHex) ? Item.Reminder.ColorHex : Item.ColorTag;

    public bool HasCustomReminderColor => !string.IsNullOrWhiteSpace(EffectiveReminderColorHex);

    public System.Windows.Media.Brush ReminderFgBrush
    {
        get
        {
            if (!HasCustomReminderColor)
                return (System.Windows.Media.Brush)System.Windows.Application.Current.FindResource("AccentBrush");
            var c = ThemeManager.ParseHexColor(EffectiveReminderColorHex, Colors.DodgerBlue);
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }
    }

    public System.Windows.Media.Brush ReminderBgBrush
    {
        get
        {
            if (!HasCustomReminderColor)
                return (System.Windows.Media.Brush)System.Windows.Application.Current.FindResource("AccentSubtleBrush");
            var c = ThemeManager.ParseHexColor(EffectiveReminderColorHex, Colors.DodgerBlue);
            var b = new SolidColorBrush(System.Windows.Media.Color.FromArgb(48, c.R, c.G, c.B));
            b.Freeze();
            return b;
        }
    }

    public bool IsRecurring => Item.RecurrenceRuleId.HasValue;

    public int CarryoverDays { get; init; }

    public bool HasCarryover => CarryoverDays > 0 && !Item.IsCompleted;

    public string CarryoverText => $"+{CarryoverDays} дн.";

    public bool HasReminder => Item.Reminder.IsEnabled && Item.Reminder.Mode != ReminderMode.None && !Item.IsCompleted;

    public string ReminderText => Item.Reminder.GetShortSummary();

    public int SubtaskCompleted { get; init; }

    public int SubtaskTotal { get; init; }

    public bool HasProgress => SubtaskTotal > 0;

    public string ProgressText => $"{SubtaskCompleted}/{SubtaskTotal}";

    public double ProgressFraction => SubtaskTotal > 0 ? (double)SubtaskCompleted / SubtaskTotal : 0;

    public string GroupHeader { get; init; } = string.Empty;

    public bool ShowGroupHeader => !string.IsNullOrEmpty(GroupHeader);

    public bool AllowDefer => IsRoot && Item.Status == TaskStatusKind.Active;

    public bool AllowRestoreToToday => IsRoot && Item.Status != TaskStatusKind.Active;

    public bool AllowScheduleToday => IsRoot && Item.Status == TaskStatusKind.Active && IsFutureScheduled;

    public bool IsFutureScheduled { get; init; }

    public string TooltipText
    {
        get
        {
            var parts = new List<string> { Item.Title };
            if (!string.IsNullOrWhiteSpace(Item.Notes))
                parts.Add(Item.Notes);
            if (HasReminder)
                parts.Add($"Напоминание: {ReminderText}");
            if (HasCarryover)
                parts.Add($"Перенесено с {Item.CreatedLogicalDate:dd.MM.yyyy} ({CarryoverText})");
            return string.Join("\n", parts);
        }
    }
}

public sealed class RecurrenceRuleRowViewModel
{
    public required RecurrenceRule Rule { get; init; }

    public string Title => Rule.Title;

    public string Summary => Rule.GetRussianSummary();

    public bool IsEnabled => Rule.IsEnabled;

    public bool HasReminder => Rule.ReminderTemplate.IsEnabled && Rule.ReminderTemplate.Mode != ReminderMode.None;

    public string ReminderText => Rule.ReminderTemplate.GetShortSummary();

    public int SubtaskCount => CountTemplates(Rule.Subtasks);

    public bool HasSubtasks => SubtaskCount > 0;

    public string SubtasksText => $"Подзадач: {SubtaskCount}";

    public bool HasColorTag => !string.IsNullOrWhiteSpace(Rule.ColorTag);

    public System.Windows.Media.Brush ColorTagBrush
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Rule.ColorTag))
                return System.Windows.Media.Brushes.Transparent;
            var c = ThemeManager.ParseHexColor(Rule.ColorTag, Colors.Transparent);
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }
    }

    private static int CountTemplates(List<SubtaskTemplate> list)
    {
        int count = 0;
        foreach (var item in list)
        {
            count += 1 + CountTemplates(item.Subtasks);
        }
        return count;
    }
}
