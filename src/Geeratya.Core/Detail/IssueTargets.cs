using Geeratya.Core.Selection;
using Geeratya.Core.State;
using Geeratya.Core.Views;
using Geeratya.Jira.Issues.Models;
using Geeratya.Jira.Search.Models;

namespace Geeratya.Core.Detail;

/// <summary>
/// Which issue the issue keys and commands act on: the sub-task under the cursor (a row of the opened issue, or one
/// listed under a board card), else the shown or selected issue (#1102). Pure.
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

        return row is null ? null : new IssueTarget(row.Key, row.IssueType.IsSubtask);
    }

    /// <summary>
    /// With the cursor on a sub-task row of the opened issue, that sub-task is opened first, so an action that edits
    /// in the issue view acts on it; on any other line the state is returned as it is.
    /// </summary>
    internal static ReduceResult OnSubtask(AppState state, Func<AppState, ReduceResult> action)
    {
        if (ActiveTab(state) is not { Detail: [.., var shown] } tab
            || DetailReducer.SubtaskUnderCursor(shown) is not { } subtask
            || shown.Issue is not { } parent)
        {
            return action(state);
        }

        var effects = new List<Effect>();
        var opened = DetailReducer.Open(state, tab.Id, subtask.Key, Row(parent, subtask), effects);

        if (opened == state)
        {
            return new ReduceResult(state with { Message = DetailReducer.TooDeepText }, []);
        }

        var result = action(opened);

        return new ReduceResult(result.State, [.. effects, .. result.Effects]);
    }

    private static IssueTarget OfDetail(DetailState shown)
    {
        if (DetailReducer.SubtaskUnderCursor(shown) is { } subtask)
        {
            return new IssueTarget(subtask.Key, true);
        }

        var type = shown.Issue?.IssueType ?? shown.Row?.IssueType;
        var link = DetailReducer.TargetOf(shown)?.LinkId;
        var onLink = link is not null && shown.Issue?.Links.Any(candidate => candidate.Id == link) == true;

        return new IssueTarget(shown.Key, type is { IsSubtask: true }, onLink);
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
        };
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
