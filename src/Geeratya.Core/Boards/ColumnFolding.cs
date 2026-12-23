using Geeratya.Jira.Search.Models;

namespace Geeratya.Core.Boards;

/// <summary>
/// Folds the sub-tasks of a column (#520, #1172): under a card that lists sub-tasks, those grouped under it (cards of
/// the source) and those that are no card of the source (listed from its stubs) show only while the card is expanded.
/// A sub-task in another column keeps its own card; other children (an epic's) are never folded. Pure.
/// </summary>
public static class ColumnFolding
{
    /// <summary>The hierarchy level of a sub-task, as Jira reports it.</summary>
    private const int SubtaskLevel = -1;

    /// <summary>
    /// <paramref name="group"/>, already grouped under the parents, with the sub-tasks of the cards not in
    /// <paramref name="expanded"/> left out. <paramref name="source"/> are the issues of the source.
    /// </summary>
    public static BoardColumnGroup Apply(
        BoardColumnGroup group,
        IReadOnlyList<string>? expanded,
        SourceKeys source)
    {
        if (!group.Rows.Any(static row => row.Subtasks.Count > 0))
        {
            return group;
        }

        var folds = Folds(group, expanded, source);

        return folds.Count == 0 ? group : Folded(group, folds);
    }

    /// <summary>The row an expanded parent shows for one of its sub-tasks, built from the stub.</summary>
    public static IssueSummary Listed(IssueSummary parent, IssueSubtask subtask)
    {
        return new IssueSummary(
            string.Empty,
            subtask.Key,
            subtask.Summary,
            subtask.Status,
            new IssueTypeSummary(string.Empty, subtask.TypeName, SubtaskLevel, true),
            null,
            subtask.Assignee,
            [],
            new IssueParent(parent.Key, parent.Summary),
            null,
            parent.ProjectKey)
        {
            IsListed = true,
            AssigneeLoaded = subtask.AssigneeKnown,
        };
    }

    private static Dictionary<string, ColumnFold> Folds(
        BoardColumnGroup group,
        IReadOnlyList<string>? expanded,
        SourceKeys source)
    {
        var cards = new Dictionary<string, List<IssueSummary>>(StringComparer.Ordinal);
        var folds = new Dictionary<string, ColumnFold>(StringComparer.Ordinal);

        for (var index = 0; index < group.Rows.Count; index++)
        {
            if (group.IsNested(index) && group.Rows[index] is { Parent: { } parent } child)
            {
                if (!cards.TryGetValue(parent.Key, out var list))
                {
                    cards[parent.Key] = list = [];
                }

                list.Add(child);
            }
        }

        foreach (var row in group.Rows.Where(static row => row.Subtasks.Count > 0))
        {
            var stubs = new HashSet<string>(row.Subtasks.Select(static stub => stub.Key), StringComparer.Ordinal);
            var subtasks = new List<IssueSummary>();

            if (cards.TryGetValue(row.Key, out var children))
            {
                subtasks.AddRange(children.Where(child => stubs.Contains(child.Key)));
            }

            subtasks.AddRange(
                row.Subtasks.Where(stub => !source.Contains(stub.Key)).Select(stub => Listed(row, stub)));

            if (subtasks.Count > 0)
            {
                folds[row.Key] = new ColumnFold(expanded?.Contains(row.Key) == true, subtasks);
            }
        }

        return folds;
    }

    private static BoardColumnGroup Folded(BoardColumnGroup group, Dictionary<string, ColumnFold> folds)
    {
        var hidden = new HashSet<string>(
            folds.Values.Where(static fold => !fold.Open).SelectMany(static fold => fold.Subtasks).Select(Key),
            StringComparer.Ordinal);

        var after = ListedAfter(group, folds);
        var rows = new List<IssueSummary>(group.Rows.Count);
        var nested = new List<bool>(group.Rows.Count);
        var folded = 0;

        for (var index = 0; index < group.Rows.Count; index++)
        {
            if (hidden.Contains(group.Rows[index].Key))
            {
                folded++;
            }
            else
            {
                rows.Add(group.Rows[index]);
                nested.Add(group.IsNested(index));
            }

            if (after.TryGetValue(index, out var listed))
            {
                rows.AddRange(listed);
                nested.AddRange(listed.Select(static _ => true));
            }
        }

        return new BoardColumnGroup(group.Name, rows, nested) { Folds = folds, FoldedCards = folded };
    }

    // The listed rows of each expanded card, by the row they follow: after the children already placed under it.
    private static Dictionary<int, List<IssueSummary>> ListedAfter(
        BoardColumnGroup group,
        Dictionary<string, ColumnFold> folds)
    {
        var after = new Dictionary<int, List<IssueSummary>>();

        for (var index = 0; index < group.Rows.Count; index++)
        {
            if (!folds.TryGetValue(group.Rows[index].Key, out var fold) || !fold.Open)
            {
                continue;
            }

            var listed = fold.Subtasks.Where(static row => row.IsListed).ToArray();

            if (listed.Length == 0)
            {
                continue;
            }

            var last = LastDescendant(group, index);

            if (!after.TryGetValue(last, out var rows))
            {
                after[last] = rows = [];
            }

            // A deeper parent comes later and its rows go first.
            rows.InsertRange(0, listed);
        }

        return after;
    }

    private static int LastDescendant(BoardColumnGroup group, int parent)
    {
        var family = new HashSet<string>(StringComparer.Ordinal) { group.Rows[parent].Key };
        var last = parent;

        while (group.IsNested(last + 1)
            && group.Rows[last + 1].Parent is { } owner
            && family.Contains(owner.Key))
        {
            last++;
            family.Add(group.Rows[last].Key);
        }

        return last;
    }

    private static string Key(IssueSummary row)
    {
        return row.Key;
    }
}
