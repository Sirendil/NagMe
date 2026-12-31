using NagMe.Core.Models;

namespace NagMe.Core.Services;

public static class TaskTreeService
{
    public const int MaxSubtaskDepth = 2; // root=0, subtask=1, sub-subtask=2

    public static TaskItem? FindById(IEnumerable<TaskItem> roots, Guid id)
    {
        foreach (var node in roots)
        {
            if (node.Id == id)
                return node;

            var found = FindById(node.Subtasks, id);
            if (found != null)
                return found;
        }
        return null;
    }

    public static (TaskItem? Parent, TaskItem? Root, int Depth) FindParentAndDepth(
        IEnumerable<TaskItem> roots,
        Guid id)
    {
        foreach (var root in roots)
        {
            if (root.Id == id)
                return (null, root, 0);

            var found = FindParentAndDepthRecursive(root, root, id, 1);
            if (found.Depth >= 0)
                return found;
        }
        return (null, null, -1);
    }

    private static (TaskItem? Parent, TaskItem? Root, int Depth) FindParentAndDepthRecursive(
        TaskItem parent,
        TaskItem root,
        Guid id,
        int depth)
    {
        foreach (var child in parent.Subtasks)
        {
            if (child.Id == id)
                return (parent, root, depth);

            var found = FindParentAndDepthRecursive(child, root, id, depth + 1);
            if (found.Depth >= 0)
                return found;
        }
        return (null, null, -1);
    }

    public static int GetSubtreeHeight(TaskItem node)
    {
        if (node.Subtasks.Count == 0)
            return 0;

        int max = 0;
        foreach (var child in node.Subtasks)
        {
            max = Math.Max(max, 1 + GetSubtreeHeight(child));
        }
        return max;
    }

    public static bool CanAddSubtask(IEnumerable<TaskItem> roots, Guid parentId, TaskItem? child = null)
    {
        var (_, _, parentDepth) = FindParentAndDepth(roots, parentId);
        if (parentDepth < 0 || parentDepth >= MaxSubtaskDepth)
            return false;

        int childHeight = child != null ? GetSubtreeHeight(child) : 0;
        return parentDepth + 1 + childHeight <= MaxSubtaskDepth;
    }

    public static bool TryAddSubtask(List<TaskItem> roots, Guid parentId, TaskItem child)
    {
        var parent = FindById(roots, parentId);
        if (parent == null)
            return false;

        if (!CanAddSubtask(roots, parentId, child))
            return false;

        child.SortOrder = parent.Subtasks.Count > 0 ? parent.Subtasks.Max(s => s.SortOrder) + 1 : 0;
        parent.Subtasks.Add(child);
        parent.IsExpanded = true;

        // Adding an uncompleted child reopens a completed parent chain
        if (!child.IsCompleted)
        {
            UncompleteAncestors(roots, parentId);
        }

        return true;
    }

    public static void SetCompleted(List<TaskItem> roots, Guid taskId, bool isCompleted, DateTime utcNow)
    {
        var target = FindById(roots, taskId);
        if (target == null)
            return;

        SetCompletedDown(target, isCompleted, utcNow);
        ReconcileAncestors(roots, taskId, utcNow);
    }

    private static void SetCompletedDown(TaskItem node, bool isCompleted, DateTime utcNow)
    {
        node.IsCompleted = isCompleted;
        node.CompletedAtUtc = isCompleted ? utcNow : null;

        if (isCompleted)
        {
            node.Reminder.IsEnabled = false;
            node.Reminder.NextTriggerUtc = null;
            node.Reminder.SnoozedUntilUtc = null;
        }

        foreach (var child in node.Subtasks)
        {
            SetCompletedDown(child, isCompleted, utcNow);
        }
    }

    private static void UncompleteAncestors(List<TaskItem> roots, Guid startNodeId)
    {
        var currentId = startNodeId;
        while (true)
        {
            var node = FindById(roots, currentId);
            if (node != null && node.IsCompleted)
            {
                node.IsCompleted = false;
                node.CompletedAtUtc = null;
            }

            var (parent, _, _) = FindParentAndDepth(roots, currentId);
            if (parent == null)
                break;

            currentId = parent.Id;
        }
    }

    private static void ReconcileAncestors(List<TaskItem> roots, Guid childId, DateTime utcNow)
    {
        var (parent, _, _) = FindParentAndDepth(roots, childId);
        while (parent != null)
        {
            bool allDone = parent.Subtasks.Count > 0 && parent.Subtasks.All(s => s.IsCompleted);
            if (allDone && !parent.IsCompleted)
            {
                parent.IsCompleted = true;
                parent.CompletedAtUtc = utcNow;
                parent.Reminder.IsEnabled = false;
                parent.Reminder.NextTriggerUtc = null;
                parent.Reminder.SnoozedUntilUtc = null;
            }
            else if (!allDone && parent.IsCompleted)
            {
                parent.IsCompleted = false;
                parent.CompletedAtUtc = null;
            }

            var (nextParent, _, _) = FindParentAndDepth(roots, parent.Id);
            parent = nextParent;
        }
    }

    public static (int Completed, int Total) GetSubtaskProgress(TaskItem task)
    {
        int completed = 0;
        int total = 0;
        CountDescendants(task, ref completed, ref total);
        return (completed, total);
    }

    private static void CountDescendants(TaskItem node, ref int completed, ref int total)
    {
        foreach (var child in node.Subtasks)
        {
            total++;
            if (child.IsCompleted)
                completed++;
            CountDescendants(child, ref completed, ref total);
        }
    }

    public static bool IsDescendantOf(TaskItem potentialAncestor, Guid targetId)
    {
        foreach (var child in potentialAncestor.Subtasks)
        {
            if (child.Id == targetId || IsDescendantOf(child, targetId))
                return true;
        }
        return false;
    }

    public static bool TryMoveTask(List<TaskItem> roots, Guid sourceId, Guid? targetParentId, int insertIndex)
    {
        if (targetParentId == sourceId)
            return false;

        var (oldParent, _, _) = FindParentAndDepth(roots, sourceId);
        var sourceNode = FindById(roots, sourceId);
        if (sourceNode == null)
            return false;

        if (targetParentId.HasValue)
        {
            if (IsDescendantOf(sourceNode, targetParentId.Value))
                return false;

            var (_, _, targetParentDepth) = FindParentAndDepth(roots, targetParentId.Value);
            if (targetParentDepth < 0)
                return false;

            int sourceHeight = GetSubtreeHeight(sourceNode);
            if (targetParentDepth + 1 + sourceHeight > MaxSubtaskDepth)
                return false;
        }

        var oldList = oldParent != null ? oldParent.Subtasks : roots;
        int oldIndex = oldList.IndexOf(sourceNode);
        if (oldIndex < 0)
            return false;

        var newParent = targetParentId.HasValue ? FindById(roots, targetParentId.Value) : null;
        var newList = newParent != null ? newParent.Subtasks : roots;

        oldList.RemoveAt(oldIndex);

        if (ReferenceEquals(oldList, newList) && insertIndex > oldIndex)
            insertIndex--;

        int clampedIndex = Math.Clamp(insertIndex, 0, newList.Count);
        newList.Insert(clampedIndex, sourceNode);

        NormalizeSortOrder(oldList);
        if (!ReferenceEquals(oldList, newList))
            NormalizeSortOrder(newList);

        if (newParent != null)
        {
            newParent.IsExpanded = true;
            SetScheduledDateRecursive(sourceNode, newParent.ScheduledDate);
        }

        if (newParent != null)
        {
            if (!sourceNode.IsCompleted)
            {
                UncompleteAncestors(roots, newParent.Id);
            }
            else if (newParent.Subtasks.All(s => s.IsCompleted))
            {
                ReconcileAncestors(roots, sourceNode.Id, DateTime.UtcNow);
            }
        }

        if (oldParent != null && oldParent.Subtasks.Count > 0 && oldParent.Subtasks.All(s => s.IsCompleted))
        {
            ReconcileAncestors(roots, oldParent.Subtasks[0].Id, DateTime.UtcNow);
        }

        return true;
    }

    private static void SetScheduledDateRecursive(TaskItem node, DateOnly scheduledDate)
    {
        node.ScheduledDate = scheduledDate;
        foreach (var child in node.Subtasks)
        {
            SetScheduledDateRecursive(child, scheduledDate);
        }
    }

    public static void NormalizeSortOrder(List<TaskItem> list)
    {
        for (int i = 0; i < list.Count; i++)
        {
            list[i].SortOrder = i;
        }
    }

    public static bool RemoveById(List<TaskItem> roots, Guid id)
    {
        for (int i = 0; i < roots.Count; i++)
        {
            if (roots[i].Id == id)
            {
                roots.RemoveAt(i);
                return true;
            }
            if (RemoveById(roots[i].Subtasks, id))
                return true;
        }
        return false;
    }

    public static string GetBreadcrumbPath(IEnumerable<TaskItem> roots, Guid id)
    {
        var path = new List<string>();
        foreach (var root in roots)
        {
            if (TryBuildPath(root, id, path))
            {
                if (path.Count > 1)
                    path.RemoveAt(path.Count - 1);
                return string.Join(" › ", path);
            }
        }
        return string.Empty;
    }

    private static bool TryBuildPath(TaskItem node, Guid id, List<string> path)
    {
        path.Add(node.Title);
        if (node.Id == id)
            return true;

        foreach (var child in node.Subtasks)
        {
            if (TryBuildPath(child, id, path))
                return true;
        }

        path.RemoveAt(path.Count - 1);
        return false;
    }

    public static void DisableRemindersRecursive(TaskItem node)
    {
        node.Reminder.IsEnabled = false;
        node.Reminder.NextTriggerUtc = null;
        node.Reminder.SnoozedUntilUtc = null;
        foreach (var child in node.Subtasks)
        {
            DisableRemindersRecursive(child);
        }
    }

    public static IEnumerable<TaskItem> EnumerateAll(IEnumerable<TaskItem> roots)
    {
        foreach (var node in roots)
        {
            yield return node;
            foreach (var desc in EnumerateAll(node.Subtasks))
            {
                yield return desc;
            }
        }
    }

    public static (int TotalRoots, int IncludedRowCount) ComputeVisibleRootWindow(
        IReadOnlyList<int> rowDepths,
        int maxVisibleRoots)
    {
        int limit = Math.Max(1, maxVisibleRoots);
        int totalRoots = 0;
        int includedRowCount = 0;

        for (int i = 0; i < rowDepths.Count; i++)
        {
            if (rowDepths[i] == 0)
            {
                totalRoots++;
            }

            if (totalRoots <= limit)
            {
                includedRowCount++;
            }
        }

        return (totalRoots, includedRowCount);
    }
}
