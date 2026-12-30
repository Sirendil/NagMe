namespace Napominalka.Core.Models;

public sealed class AppDataStore
{
    public int SchemaVersion { get; set; } = 1;

    public DateOnly? LastProcessedLogicalDate { get; set; }

    public List<TaskItem> Tasks { get; set; } = new();

    public List<RecurrenceRule> RecurrenceRules { get; set; } = new();
}
