using Geeratya.Core.Detail;
using Geeratya.Core.Keymap;
using Geeratya.Core.Lists;
using Geeratya.Core.State;
using Geeratya.Core.Views;
using Geeratya.Jira.Search.Models;

namespace Geeratya.Core.Forms;

/// <summary>
/// The create part of the form reducer: opens the create form from the selection (project and parent come from the
/// issue shown or selected), runs the issue type picker and toggles "open after". The fields, the validation, the
/// submit and the write are the common ones of <see cref="FormReducer"/>. Pure.
/// </summary>
public static class CreateFormReducer
{
    private const string NoProfileText = "No profile is active.";
    private const string NoIssueText =
        "No issue selected: the project and the parent come from the selected or shown issue";
    private const string SubtaskOfSubtaskText = "A sub-task cannot have sub-tasks";
    private const string TeamManagedEpicText =
        "Team-managed projects have no sub-tasks under an epic: <space>in creates a child issue";
    private const string NoTypesText = "the project offers no issue types for this";

    /// <summary>
    /// <c>issue.create</c> and <c>issue.create-subtask</c>. A selected epic becomes the parent of the new issue when
    /// its type takes one; a sub-task needs a selected issue that can have sub-tasks.
    /// </summary>
    public static ReduceResult Open(AppState state, bool subtask)
    {
        var tab = FormReducer.ActiveTab(state);

        if (state.Session.ProfileName is null)
        {
            return FormReducer.Say(state, NoProfileText);
        }

        if (tab is null)
        {
            return FormReducer.Say(state, NoIssueText);
        }

        // The sub-task under the cursor is the one asked about, not the issue that lists it.
        if (subtask && IssueTargets.Of(state) is { IsSubtask: true })
        {
            return FormReducer.Say(state, SubtaskOfSubtaskText);
        }

        // A sub-task of the child under the cursor, not of the issue that lists it: that child opens first.
        return subtask ? IssueTargets.OnIssueRow(state, opened => OpenFor(opened, true)) : OpenFor(state, false);
    }

    /// <summary>
    /// <c>issue.create-child</c>: an issue one level below the epic under the cursor, else below the shown or
    /// selected one. Only sub-task types are never offered: a child issue and a sub-task are different things.
    /// </summary>
    public static ReduceResult OpenChild(AppState state)
    {
        var tab = FormReducer.ActiveTab(state);

        if (state.Session.ProfileName is null)
        {
            return FormReducer.Say(state, NoProfileText);
        }

        if (tab is null || ContextOf(tab) is not { } shown)
        {
            return FormReducer.Say(state, NoIssueText);
        }

        var row = tab.Detail is [.., var detail] ? IssueTargets.RowUnderCursor(detail) : null;
        var epic = row is { IssueType.HierarchyLevel: > 0 }
            ? new CreateContext(row.Key, row.ProjectKey, row.IssueType, row.TeamManaged)
            : shown;

        if (epic.Type.HierarchyLevel <= 0)
        {
            return FormReducer.Say(state, $"{epic.Key} is not an epic: child issues go under an epic");
        }

        var target = new CreateFormTarget(epic.ProjectKey, epic.Key, false, null)
        {
            ParentLevel = epic.Type.HierarchyLevel,
        };

        return FormReducer.Open(state, tab.Id, target);
    }

    private static ReduceResult OpenFor(AppState state, bool subtask)
    {
        var tab = FormReducer.ActiveTab(state)!;

        if (ContextOf(tab) is not { } context)
        {
            return FormReducer.Say(state, NoIssueText);
        }

        var level = context.Type.HierarchyLevel;

        if (subtask && (context.Type.IsSubtask || level < 0))
        {
            return FormReducer.Say(state, SubtaskOfSubtaskText);
        }

        // Jira accepts a sub-task directly under an epic only in company-managed projects, and nothing above the
        // epic level takes one. The create metadata does not say this (docs/internal/jira-layer.md, "Hierarchy").
        if (subtask && level > 0 && context.TeamManaged)
        {
            return FormReducer.Say(state, TeamManagedEpicText);
        }

        if (subtask && level > DetailPaging.ParentLevel)
        {
            return FormReducer.Say(state, $"{context.Key} takes no sub-tasks: <space>in creates a child issue");
        }

        var parent = subtask || level > 0 ? context.Key : null;
        var target = new CreateFormTarget(context.ProjectKey, parent, subtask, null)
        {
            ParentLevel = subtask && level > 0 ? level : null,
        };

        return FormReducer.Open(state, tab.Id, target);
    }

    /// <summary>The issue types arrived: the picker opens with those the form may offer.</summary>
    public static ReduceResult TypesLoaded(AppState state, FormTypesLoaded loaded)
    {
        var tab = ViewReducer.Find(state.Session.Tabs, loaded.Tab);

        if (tab?.Form is not { IsLoading: true, Target: CreateFormTarget { IssueType: null } target } form
            || form.RequestId != loaded.RequestId)
        {
            return FormReducer.Result(state);
        }

        var types = loaded.Types.Where(target.Offers).ToArray();

        if (types.Length == 0)
        {
            var empty = form with { IsLoading = false, TopError = $"{target.ProjectKey}: {NoTypesText}" };

            return FormReducer.Result(FormReducer.Replace(state, tab, empty));
        }

        var choosing = form with { IsLoading = false, TypeChoices = types, TypeCursor = 0 };

        return FormReducer.Result(FormReducer.Replace(state, tab, choosing));
    }

    /// <summary>A key while the type picker is open: move, choose or leave. Nothing else reaches the form.</summary>
    public static ReduceResult ChoosingType(AppState state, TabState tab, FormState form, string? action)
    {
        var count = form.TypeChoices?.Count ?? 0;

        return action switch
        {
            ActionIds.Cancel => FormReducer.Result(FormReducer.Closed(state, tab)),
            ActionIds.PickerNext => Moved(state, tab, form, form.TypePick.Moved(1, count)),
            ActionIds.PickerPrevious => Moved(state, tab, form, form.TypePick.Moved(-1, count)),
            ActionIds.FormNext => Chosen(state, tab, form),
            _ => FormReducer.Result(state),
        };
    }

    /// <summary><c>Ctrl-o</c> in a create form: open the new issue in the detail once it is created, or not.</summary>
    public static AppState ToggleOpenAfter(AppState state, TabState tab, FormState form)
    {
        if (form.Target is not CreateFormTarget create)
        {
            return state;
        }

        var toggled = form with { Target = create with { OpenAfter = !create.OpenAfter } };

        return FormReducer.Replace(state, tab, toggled);
    }

    private static ReduceResult Moved(AppState state, TabState tab, FormState form, PickList pick)
    {
        return FormReducer.Result(FormReducer.Replace(state, tab, form with { TypePick = pick }));
    }

    private static ReduceResult Chosen(AppState state, TabState tab, FormState form)
    {
        if (form is not { Target: CreateFormTarget create, TypeChoices: { Count: > 0 } types })
        {
            return FormReducer.Result(state);
        }

        var target = create with { IssueType = types[Math.Clamp(form.TypeCursor, 0, types.Count - 1)] };
        var requestId = state.Sequence + 1;
        var loading = FormState.Opened(target, requestId, form.BrowserUrl);
        var next = FormReducer.Replace(state, tab, loading) with { Sequence = requestId };

        return new ReduceResult(next, [new LoadFormMetadataEffect(tab.Id, requestId, target)]);
    }

    private static CreateContext? ContextOf(TabState tab)
    {
        if (tab.Detail.Count > 0)
        {
            var shown = tab.Detail[^1];

            if (shown.Issue is { } issue)
            {
                return new CreateContext(issue.Key, issue.ProjectKey, issue.IssueType, issue.TeamManaged);
            }

            return shown.Row is { } held
                ? new CreateContext(held.Key, held.ProjectKey, held.IssueType, held.TeamManaged)
                : null;
        }

        var row = SelectedRow(tab);

        return row is null ? null : new CreateContext(row.Key, row.ProjectKey, row.IssueType, row.TeamManaged);
    }

    private static IssueSummary? SelectedRow(TabState tab)
    {
        if (tab.Definition.Layout == ViewLayout.Columns)
        {
            return ColumnsNavigation.SelectedIssue(tab);
        }

        return tab.Selected >= 0 && tab.Selected < tab.Rows.Count ? tab.Rows[tab.Selected] : null;
    }

    private sealed record CreateContext(string Key, string ProjectKey, IssueTypeSummary Type, bool TeamManaged);
}
