using Geeratya.Core.Detail;
using Geeratya.Core.State;
using Geeratya.Core.Views;
using Geeratya.Core.Writes;
using Geeratya.Jira.Search.Models;

namespace Geeratya.Core.Forms;

/// <summary>
/// Status and assignee of the sub-task or child issue under the cursor: a row of the opened issue, or a sub-task listed
/// under an expanded board card (#1054). The issue keys come here when there is one (#1102). Pickers and the status
/// line name it by key and summary. Pure.
/// </summary>
public static class SubtaskWrites
{
    private static readonly IReadOnlyList<Effect> _noEffects = [];

    /// <summary><c>issue.transition</c>: the status picker of the sub-task; nothing without one.</summary>
    public static ReduceResult Transition(AppState state)
    {
        if (Find(state) is not { } found)
        {
            return new ReduceResult(state, _noEffects);
        }

        var target = new TransitionPickTarget(found.Key, [], null, [], found.Summary);

        return FormReducer.Reduce(state, new OpenFormRequested(found.Tab.Id, target));
    }

    /// <summary><c>issue.assign</c>: the people picker for the sub-task.</summary>
    public static ReduceResult Assign(AppState state)
    {
        if (Find(state) is not { } found)
        {
            return new ReduceResult(state, _noEffects);
        }

        var target = new AssignFormTarget(found.Key, found.Assignee, found.Summary);

        return FormReducer.OpenAssign(state, found.Tab.Id, target);
    }

    /// <summary><c>issue.assign-me</c>: assigns the sub-task to the account of the profile.</summary>
    public static ReduceResult AssignMe(AppState state, DateTimeOffset at)
    {
        if (Find(state) is not { } found)
        {
            return new ReduceResult(state, _noEffects);
        }

        return WriteReducer.Reduce(state, new AssignToMeRequested(found.Tab.Id, found.Key, at, found.Summary));
    }

    /// <summary>True when the cursor is on a sub-task, whose listed row carries no labels.</summary>
    public static bool LacksLabels(AppState state)
    {
        var tab = state.Session.Active is { } id ? ViewReducer.Find(state.Session.Tabs, id) : null;

        return tab?.Detail is [.., var shown]
            ? IssueTargets.RowUnderCursor(shown) is { IsListed: true }
            : Applies(state);
    }

    /// <summary>True when the cursor is on a sub-task or child issue row.</summary>
    public static bool Applies(AppState state)
    {
        return Find(state) is not null;
    }

    private static Found? Find(AppState state)
    {
        var tab = state.Session.Active is { } id ? ViewReducer.Find(state.Session.Tabs, id) : null;

        if (tab is null || state.Session.ProfileName is null)
        {
            return null;
        }

        if (tab.Detail is [.., var shown])
        {
            return IssueTargets.RowUnderCursor(shown) is { } row
                ? new Found(tab, row.Key, row.Summary, row.Assignee)
                : null;
        }

        // At the view root a sub-task listed under an expanded card of the columns layout is the target (#1054).
        if (tab.Definition.Layout == ViewLayout.Columns
            && ColumnsNavigation.SelectedIssue(tab) is { IsListed: true } listed)
        {
            return new Found(tab, listed.Key, listed.Summary, listed.Assignee);
        }

        return null;
    }

    private sealed record Found(TabState Tab, string Key, string Summary, IssueAssignee? Assignee);
}
