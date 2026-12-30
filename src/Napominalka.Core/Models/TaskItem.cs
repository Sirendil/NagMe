namespace Napominalka.Core.Models;

public sealed class TaskItem
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Title { get; set; } = string.Empty;

    public string? Notes { get; set; }

    public bool IsCompleted { get; set; }

    public DateTime? CompletedAtUtc { get; set; }

    public TaskStatusKind Status { get; set; } = TaskStatusKind.Active;

    public DateOnly CreatedLogicalDate { get; set; }

    public DateOnly ScheduledDate { get; set; }

    public DateOnly? ArchivedLogicalDate { get; set; }

    public Guid? RecurrenceRuleId { get; set; }

    public DateOnly? RecurrenceOccurrenceDate { get; set; }

    public bool IsExpanded { get; set; } = true;

    public int SortOrder { get; set; }

    public string? ColorTag { get; set; }

    public bool IsPriority { get; set; }

    public ReminderConfig Reminder { get; set; } = new();

    public List<TaskItem> Subtasks { get; set; } = new();
}
