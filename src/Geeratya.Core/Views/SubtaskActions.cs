using Geeratya.Core.Detail;
using Geeratya.Core.State;

namespace Geeratya.Core.Views;

/// <summary>
/// <c>section.toggle</c> (<c>z a</c>) in the columns layout: expands or collapses the sub-task list of the card
/// under the cursor (#520). On a sub-task shown under its parent it collapses the parent and moves the cursor to it.
/// </summary>
public static class SubtaskActions
{
    private const string NoSubtasksText = "This card has no sub-tasks.";
    private const string OwnCardsText = "Its sub-tasks have cards of their own.";

    private static readonly IReadOnlyList<Effect> _noEffects = [];

    /// <summary>The toggle; null when the active tab is not in the columns layout, so the caller goes on.</summary>
    public static ReduceResult? Toggle(AppState state)
    {
        var tab = state.Session.Active is { } id ? ViewReducer.Find(state.Session.Tabs, id) : null;

        if (tab is not { Definition.Layout: ViewLayout.Columns, Detail.Count: 0 }
            || ColumnsNavigation.SelectedIssue(tab) is not { } issue)
        {
            return null;
        }

        if (SubtaskFolds.CardOf(tab, issue) is not { } key)
        {
            var text = issue.Subtasks.Count == 0 ? NoSubtasksText : OwnCardsText;

            return new ReduceResult(state with { Message = text }, _noEffects);
        }

        var isOpen = tab.ExpandedSubtasks.Contains(key);
        var listed = ListedUnder(tab, key);
        var toggled = tab with { ExpandedSubtasks = Toggled(tab.ExpandedSubtasks, key, isOpen) };

        if (isOpen)
        {
            toggled = ColumnsNavigation.Select(Unmarked(toggled, key), key);
        }

        var next = ViewReducer.Replace(state, toggled);

        // Expanding asks once for the listed sub-tasks' assignees: the board payload's stubs have none (#911).
        if (isOpen || !listed)
        {
            return new ReduceResult(next, _noEffects);
        }

        return new ReduceResult(next, [new LoadSubtaskAssigneesEffect(tab.Id, key)]);
    }

    private static bool ListedUnder(TabState tab, string key)
    {
        return ColumnsNavigation.ColumnsOf(tab).Any(
            column => column.Folds.TryGetValue(key, out var fold) && fold.Subtasks.Any(static row => row.IsListed));
    }

    // A folded card cannot stay marked: a bulk write would change an issue that is not on screen.
    private static TabState Unmarked(TabState tab, string key)
    {
        var parent = tab.Rows.FirstOrDefault(row => row.Key == key);

        if (parent is null || tab.Marks.Count == 0)
        {
            return tab;
        }

        var folded = ColumnsNavigation.ColumnsOf(tab)
            .SelectMany(column => column.Folds.TryGetValue(key, out var fold) ? fold.Subtasks : [])
            .Select(static row => row.Key)
            .ToHashSet(StringComparer.Ordinal);

        return tab with { Marks = [.. tab.Marks.Where(mark => !folded.Contains(mark))] };
    }

    private static IReadOnlyList<string> Toggled(IReadOnlyList<string> expanded, string key, bool isOpen)
    {
        return isOpen ? [.. expanded.Where(each => each != key)] : [.. expanded, key];
    }
}
