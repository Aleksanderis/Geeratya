using Geeratya.Jira.Boards.Models;
using Geeratya.Jira.Search.Models;

namespace Geeratya.Core.Views;

/// <summary>Which sub-tasks of a tab in the columns layout are folded, and unfolding them. Pure.</summary>
public static class SubtaskFolds
{
    /// <summary>
    /// The card that <c>z a</c> on <paramref name="issue"/> folds or unfolds: itself when it has sub-tasks to show, or
    /// the parent it is shown under; null when there is neither.
    /// </summary>
    public static string? CardOf(TabState tab, IssueSummary issue)
    {
        foreach (var column in ColumnsNavigation.ColumnsOf(tab))
        {
            if (column.Folds.ContainsKey(issue.Key))
            {
                return issue.Key;
            }

            if (issue.Parent is { } parent
                && column.Folds.TryGetValue(parent.Key, out var fold)
                && fold.Subtasks.Any(subtask => subtask.Key == issue.Key))
            {
                return parent.Key;
            }
        }

        return null;
    }

    /// <summary>Whether <paramref name="key"/> is a sub-task of an expanded card of the columns layout.</summary>
    public static bool IsListed(TabState tab, string? key)
    {
        return tab.Definition.Layout == ViewLayout.Columns
            && key is not null
            && tab.Rows.Any(
                row => tab.ExpandedSubtasks.Contains(row.Key) && row.Subtasks.Any(stub => stub.Key == key));
    }

    /// <summary>
    /// The tab with the card that folds <paramref name="key"/> away expanded; unchanged when that issue is not a
    /// folded sub-task. A sub-task whose parent is in another column has its own card and expands nothing.
    /// </summary>
    public static TabState Reveal(TabState tab, string key)
    {
        return Reveal(tab, new HashSet<string>(StringComparer.Ordinal) { key }, false);
    }

    /// <summary>
    /// The tab with the cards expanded that fold any of <paramref name="keys"/> away (see the one-key overload).
    /// </summary>
    public static TabState Reveal(TabState tab, IEnumerable<string> keys)
    {
        var wanted = keys.ToHashSet(StringComparer.Ordinal);

        return wanted.Count == 0 ? tab : Reveal(tab, wanted, false);
    }

    /// <summary>
    /// Before the selection of <paramref name="after"/> is settled on its new rows: the card under the cursor of
    /// <paramref name="before"/> and the marked cards stay in sight when those rows would fold them away.
    /// </summary>
    public static TabState Keep(TabState before, TabState after)
    {
        if (after.Definition.Layout != ViewLayout.Columns)
        {
            return after;
        }

        var kept = Reveal(after, after.Marks);

        // A card the source no longer returns is gone like any other: nothing is unfolded for it.
        if (ColumnsNavigation.SelectedIssue(before)?.Key is not { } selected
            || !after.Rows.Any(row => row.Key == selected))
        {
            return kept;
        }

        var revealed = Reveal(kept, selected);

        return ReferenceEquals(revealed, kept) ? kept : revealed with { SelectedKey = selected };
    }

    /// <summary>
    /// The tab after a load narrowed by quick filters, with every card expanded that folds a sub-task card the load
    /// brought: a sub-task card new in <paramref name="after"/>, or one whose parent is. What the filter found stays in
    /// sight, and a card the user folded stays folded.
    /// </summary>
    public static TabState RevealFound(TabState before, TabState after)
    {
        if (after.Definition.Layout != ViewLayout.Columns)
        {
            return after;
        }

        var old = new HashSet<string>(before.Rows.Select(static row => row.Key), StringComparer.Ordinal);
        var cards = new HashSet<string>(after.Rows.Select(static row => row.Key), StringComparer.Ordinal);
        var found = after.Rows
            .SelectMany(row => row.Subtasks.Where(
                stub => cards.Contains(stub.Key) && (!old.Contains(stub.Key) || !old.Contains(row.Key))))
            .Select(static stub => stub.Key)
            .ToHashSet(StringComparer.Ordinal);

        return found.Count == 0 ? after : Reveal(after, found, true);
    }

    /// <summary>
    /// After the rows were replaced: when the cursor is no longer on the selected issue (it moved to another column or
    /// lane, or is a folded sub-task), the selection goes to the card under the cursor. A write must act on the
    /// highlighted issue. In an emptied column the selection stays, unless it is a sub-task that left the screen.
    /// </summary>
    public static TabState Settle(TabState tab)
    {
        if (tab.Definition.Layout != ViewLayout.Columns || tab.SelectedKey is not { } selected)
        {
            return tab;
        }

        if (ColumnsNavigation.SelectedIssue(tab) is { } card)
        {
            if (card.Key == selected)
            {
                return tab;
            }

            var index = tab.Columns.IndexOfKey(tab, card.Key);

            return tab with { SelectedKey = card.Key, Selected = index < 0 ? tab.Selected : index };
        }

        var listed = tab.Columns.IndexOfKey(tab, selected) < 0 && IsListed(tab, selected);

        if (!listed && ReferenceEquals(Reveal(tab, selected), tab))
        {
            return tab;
        }

        // The cursor's column is empty: the first card on the board.
        var first = ColumnsNavigation.ColumnsOf(tab).FirstOrDefault(static column => column.Rows.Count > 0);

        return first is null ? tab : ColumnsNavigation.Select(tab, first.Rows[0].Key);
    }

    // One pass over the rows however many keys are asked for. With cardsOnly a listed stub expands nothing.
    private static TabState Reveal(TabState tab, HashSet<string> keys, bool cardsOnly)
    {
        var parents = tab.Rows
            .Where(row => row.Subtasks.Any(stub => keys.Contains(stub.Key)))
            .ToArray();

        if (parents.Length == 0)
        {
            return tab;
        }

        var cards = tab.Rows
            .Where(row => keys.Contains(row.Key))
            .ToDictionary(static row => row.Key, static row => row.Status, StringComparer.Ordinal);

        var opened = parents
            .Where(parent => !tab.ExpandedSubtasks.Contains(parent.Key))
            .Where(parent => parent.Subtasks.Any(stub => Folds(tab.Board, parent, stub.Key, keys, cards, cardsOnly)))
            .Select(static parent => parent.Key)
            .ToArray();

        return opened.Length == 0 ? tab : tab with { ExpandedSubtasks = [.. tab.ExpandedSubtasks, .. opened] };
    }

    private static bool Folds(
        BoardConfiguration? board,
        IssueSummary parent,
        string key,
        HashSet<string> keys,
        Dictionary<string, IssueStatus> cards,
        bool cardsOnly)
    {
        if (!keys.Contains(key))
        {
            return false;
        }

        if (!cards.TryGetValue(key, out var status))
        {
            return !cardsOnly;
        }

        return SameColumn(board, parent.Status, status);
    }

    private static bool SameColumn(BoardConfiguration? board, IssueStatus first, IssueStatus second)
    {
        return ColumnOf(board, first.Id) == ColumnOf(board, second.Id);
    }

    // The column a status is drawn in: -1 for Unmapped, 0 when there is no board yet and all rows share one column.
    private static int ColumnOf(BoardConfiguration? board, string statusId)
    {
        if (board is null)
        {
            return 0;
        }

        for (var index = 0; index < board.Columns.Count; index++)
        {
            if (board.Columns[index].StatusIds.Contains(statusId))
            {
                return index;
            }
        }

        return -1;
    }
}
