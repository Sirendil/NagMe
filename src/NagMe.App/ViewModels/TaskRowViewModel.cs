using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using NagMe.App.Services;
using NagMe.Core.Models;
using NagMe.Core.Services;

namespace NagMe.App.ViewModels;

public sealed class TaskRowViewModel : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    private bool _isDetailExpanded;

    public bool IsDetailExpanded
    {
        get => _isDetailExpanded;
        set
        {
            if (_isDetailExpanded == value)
                return;

            _isDetailExpanded = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsDetailExpanded)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ShowExpandedNotes)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ShowExpandedFooter)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ShowCollapsedNoteBadge)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasAnyBadge)));
        }
    }

    public bool ShowExpandedNotes => IsDetailExpanded && HasNotes;

    public bool ShowExpandedFooter => IsDetailExpanded;

    public bool ShowCollapsedNoteBadge => HasNotes && !IsDetailExpanded;

    public bool CanEditDetail => Item.Status != TaskStatusKind.Archived;

    public required TaskItem Item { get; init; }

    public int Depth { get; init; }

    public bool IsRoot => Depth == 0;

    public bool CanAddSubtask => Depth < TaskTreeService.MaxSubtaskDepth;

    public bool HasSubtasks => Item.Subtasks.Count > 0;

    public bool IsExpanded => Item.IsExpanded;

    public string ExpandGlyph => Item.IsExpanded ? "\uE70D" : "\uE76C"; // ChevronDown / ChevronRight

    public double ExpandChevronAngle => Item.IsExpanded ? 90.0 : 0.0;

    public Thickness IndentMargin => new(Depth * 20, 0, 0, 0);

    public bool ShowTreeLine1 => Depth >= 1;

    public bool ShowTreeLine2 => Depth >= 2;

    public string Title => Item.Title;

    public string? Notes => Item.Notes;

    public bool HasNotes => !string.IsNullOrWhiteSpace(Item.Notes);

    public bool IsCompleted => Item.IsCompleted;

    public bool IsPriority => Item.IsPriority;

    public string? InheritedColorTag { get; init; }

    public string? EffectiveBaseColorHex =>
        !string.IsNullOrWhiteSpace(Item.ColorTag)
            ? Item.ColorTag
            : (Depth > 0 && !string.IsNullOrWhiteSpace(InheritedColorTag) ? InheritedColorTag : null);

    public bool HasColorTag => !string.IsNullOrWhiteSpace(EffectiveBaseColorHex);

    private static System.Windows.Media.Color DarkenColor(System.Windows.Media.Color c, double factor)
    {
        double mult = Math.Clamp(1.0 - factor, 0.0, 1.0);
        return System.Windows.Media.Color.FromArgb(
            c.A,
            (byte)Math.Clamp((int)Math.Round(c.R * mult), 0, 255),
            (byte)Math.Clamp((int)Math.Round(c.G * mult), 0, 255),
            (byte)Math.Clamp((int)Math.Round(c.B * mult), 0, 255));
    }

    private double StripDarkenFactor => Depth switch
    {
        0 => 0.0,
        1 => 0.25,
        _ => 0.40
    };

    public System.Windows.Media.Brush ColorTagBrush
    {
        get
        {
            if (string.IsNullOrWhiteSpace(EffectiveBaseColorHex))
                return System.Windows.Media.Brushes.Transparent;
            var c = ThemeManager.ParseHexColor(EffectiveBaseColorHex, Colors.Transparent);
            var b = new SolidColorBrush(DarkenColor(c, StripDarkenFactor));
            b.Freeze();
            return b;
        }
    }

    public System.Windows.Media.Brush TreeBranchBrush
    {
        get
        {
            if (!HasColorTag || string.IsNullOrWhiteSpace(EffectiveBaseColorHex))
                return (System.Windows.Media.Brush)System.Windows.Application.Current.FindResource("TreeLineBrush");
            var c = ThemeManager.ParseHexColor(EffectiveBaseColorHex, Colors.Gray);
            var b = new SolidColorBrush(System.Windows.Media.Color.FromArgb(130, c.R, c.G, c.B));
            b.Freeze();
            return b;
        }
    }

    public System.Windows.Media.Brush CardBackgroundBrush
    {
        get
        {
            var baseBrush = (System.Windows.Media.Brush)System.Windows.Application.Current.FindResource("CardBrush");
            if (Depth == 0 || baseBrush is not SolidColorBrush sb)
                return baseBrush;
            double lum = (0.299 * sb.Color.R + 0.587 * sb.Color.G + 0.114 * sb.Color.B) / 255.0;
            bool isLight = lum > 0.62;
            double factor = isLight
                ? (Depth == 1 ? 0.05 : 0.10)
                : (Depth == 1 ? 0.18 : 0.30);
            var b = new SolidColorBrush(DarkenColor(sb.Color, factor));
            b.Freeze();
            return b;
        }
    }

    public System.Windows.Media.Brush CardTintBrush
    {
        get
        {
            if (string.IsNullOrWhiteSpace(EffectiveBaseColorHex))
                return System.Windows.Media.Brushes.Transparent;
            var c = ThemeManager.ParseHexColor(EffectiveBaseColorHex, Colors.Transparent);
            double factor = Depth switch
            {
                0 => 0.0,
                1 => 0.30,
                _ => 0.45
            };
            byte alpha = Depth switch
            {
                0 => 28,
                1 => 44,
                _ => 58
            };
            var d = DarkenColor(c, factor);
            var b = new SolidColorBrush(System.Windows.Media.Color.FromArgb(alpha, d.R, d.G, d.B));
            b.Freeze();
            return b;
        }
    }

    public System.Windows.Media.Brush CardBorderBrush
    {
        get
        {
            if (string.IsNullOrWhiteSpace(EffectiveBaseColorHex))
                return (System.Windows.Media.Brush)System.Windows.Application.Current.FindResource("BorderSubtleBrush");
            var c = ThemeManager.ParseHexColor(EffectiveBaseColorHex, Colors.Transparent);
            double factor = Depth switch
            {
                0 => 0.0,
                1 => 0.28,
                _ => 0.42
            };
            byte alpha = Depth switch
            {
                0 => 95,
                1 => 110,
                _ => 120
            };
            var d = DarkenColor(c, factor);
            var b = new SolidColorBrush(System.Windows.Media.Color.FromArgb(alpha, d.R, d.G, d.B));
            b.Freeze();
            return b;
        }
    }

    public string? EffectiveReminderColorHex =>
        !string.IsNullOrWhiteSpace(Item.Reminder.ColorHex)
            ? Item.Reminder.ColorHex
            : !string.IsNullOrWhiteSpace(Item.ColorTag)
                ? Item.ColorTag
                : (Depth > 0 && !string.IsNullOrWhiteSpace(InheritedColorTag)
                    ? ReminderEngine.DarkenHex(InheritedColorTag, Depth == 1 ? 0.28 : 0.44)
                    : null);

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

    public string CarryoverText => LocalizationManager.Format("Str_Task_CarryoverFormat", CarryoverDays);

    public bool HasReminder => Item.Reminder.IsEnabled && Item.Reminder.Mode != ReminderMode.None && !Item.IsCompleted;

    public string ReminderText => Item.Reminder.GetShortSummary();

    public int SubtaskCompleted { get; init; }

    public int SubtaskTotal { get; init; }

    public bool HasProgress => SubtaskTotal > 0;

    public bool HasAnyBadge => HasProgress || HasReminder || HasCarryover || IsRecurring || ShowCollapsedNoteBadge;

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
            var titlePreview = Item.Title.Length > 120 ? Item.Title[..120].TrimEnd() + "…" : Item.Title;
            var parts = new List<string> { titlePreview };
            if (!string.IsNullOrWhiteSpace(Item.Notes))
            {
                var notes = Item.Notes.Trim();
                var notePreview = notes.Length > 140 ? notes[..140].TrimEnd() + "…" : notes;
                parts.Add(notePreview);
            }
            if (HasReminder)
                parts.Add(LocalizationManager.Format("Str_Task_TooltipReminder", ReminderText));
            if (HasCarryover)
                parts.Add(LocalizationManager.Format("Str_Task_TooltipCarryover", $"{Item.CreatedLogicalDate:dd.MM.yyyy}", CarryoverText));
            if (HasNotes || Item.Title.Length > 100)
                parts.Add(LocalizationManager.Get("Str_Task_TooltipExpandHint"));
            return string.Join("\n", parts);
        }
    }
}

public sealed class RecurrenceRuleRowViewModel
{
    public required RecurrenceRule Rule { get; init; }

    public string Title => Rule.Title;

    public string Summary => Rule.GetLocalizedSummary();

    public bool IsEnabled => Rule.IsEnabled;

    public bool HasReminder => Rule.ReminderTemplate.IsEnabled && Rule.ReminderTemplate.Mode != ReminderMode.None;

    public string ReminderText => Rule.ReminderTemplate.GetShortSummary();

    public int SubtaskCount => CountTemplates(Rule.Subtasks);

    public bool HasSubtasks => SubtaskCount > 0;

    public string SubtasksText => LocalizationManager.Format("Str_Rule_SubtasksCount", SubtaskCount);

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
