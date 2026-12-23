using Geeratya.Core.Selection;
using Geeratya.Core.State;
using Geeratya.Core.Views;
using Geeratya.Jira.Issues.Models;
using Geeratya.Jira.Search.Models;

namespace Geeratya.Core.Detail;

/// <summary>
/// Which issue the issue keys and commands act on: the sub-task or child issue under the cursor (a row of the opened
/// issue, or a sub-task listed under a board card), else the shown or selected issue (#1102). Pure.
/// </summary>
public static class IssueTargets
{
    /// <summary>The target of the active tab, null when no issue is shown or selected.</summary>
    public static IssueTarget? Of(AppState state)
    {
        var tab = ActiveTab(state);

        if (tab is null)
        {
            return null;
        }

        if (tab.Detail is [.., var shown])
        {
            return OfDetail(shown);
        }

        // With rows marked, the single-issue keys refuse: there is no one target.
        if (tab.FocusedSprintId is not null || RowSelection.HoldsASet(tab))
        {
            return null;
        }

        var row = SelectedRow(tab);

        return row is null
            ? null
            : new IssueTarget(row.Key, row.IssueType.IsSubtask) { TakesChildren = IsEpic(row.IssueType) };
    }

    /// <summary>
    /// The sub-task or child issue of the row under the cursor, null on any other line (a linked issue row is not
    /// one: its keys act on the shown issue and its link). A sub-task is marked as listed, its stub carries no
    /// labels; a child is the row its search returned.
    /// </summary>
    internal static IssueSummary? RowUnderCursor(DetailState shown)
    {
        if (shown.Issue is not { } issue || DetailReducer.IssueRowUnderCursor(shown) is not { } key)
        {
            return null;
        }

        var child = shown.Children?.FirstOrDefault(row => Same(row.Key, key));

        if (issue.Subtasks.FirstOrDefault(stub => Same(stub.Key, key)) is { } subtask)
        {
            return Row(issue, subtask) with { Assignee = child?.Assignee };
        }

        return child;
    }

    /// <summary>
    /// With the cursor on a sub-task or child issue row of the opened issue, that issue is opened first, so an action
    /// that edits in the issue view acts on it; on any other line the state is returned as it is.
    /// </summary>
    internal static ReduceResult OnIssueRow(AppState state, Func<AppState, ReduceResult> action)
    {
        if (ActiveTab(state) is not { Detail: [.., var shown] } tab
            || RowUnderCursor(shown) is not { } row)
        {
            return action(state);
        }

        var effects = new List<Effect>();
        var opened = DetailReducer.Open(state, tab.Id, row.Key, row, effects);

        if (opened == state)
        {
            return new ReduceResult(state with { Message = DetailReducer.TooDeepText }, []);
        }

        var result = action(opened);

        return new ReduceResult(result.State, [.. effects, .. result.Effects]);
    }

    private static IssueTarget OfDetail(DetailState shown)
    {
        var type = shown.Issue?.IssueType ?? shown.Row?.IssueType;

        if (RowUnderCursor(shown) is { } row)
        {
            return new IssueTarget(row.Key, row.IssueType.IsSubtask)
            {
                TakesChildren = IsEpic(row.IssueType) || IsEpic(type),
            };
        }

        var link = DetailReducer.TargetOf(shown)?.LinkId;
        var onLink = link is not null && shown.Issue?.Links.Any(candidate => candidate.Id == link) == true;

        return new IssueTarget(shown.Key, type is { IsSubtask: true }, onLink) { TakesChildren = IsEpic(type) };
    }

    private static bool IsEpic(IssueTypeSummary? type)
    {
        return type is { HierarchyLevel: >= DetailPaging.ParentLevel };
    }

    // The sub-task as a row, so the forms have its summary and parent before its own read arrives. Marked as listed:
    // the stub carries no labels.
    private static IssueSummary Row(IssueDetail parent, IssueStub subtask)
    {
        return new IssueSummary(
            string.Empty,
            subtask.Key,
            subtask.Summary,
            subtask.Status,
            subtask.IssueType,
            null,
            null,
            [],
            new IssueParent(parent.Key, parent.Summary),
            null,
            parent.ProjectKey)
        {
            IsListed = true,
            TeamManaged = parent.TeamManaged,
        };
    }

    private static bool Same(string left, string right)
    {
        return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
    }

    private static IssueSummary? SelectedRow(TabState tab)
    {
        if (tab.Definition.Layout == ViewLayout.Columns)
        {
            return ColumnsNavigation.SelectedIssue(tab);
        }

        return tab.Selected >= 0 && tab.Selected < tab.Rows.Count ? tab.Rows[tab.Selected] : null;
    }

    private static TabState? ActiveTab(AppState state)
    {
        return state.Session.Active is { } id ? ViewReducer.Find(state.Session.Tabs, id) : null;
    }
}
