namespace Geeratya.Core.Keymap;

/// <summary>Every action a key can run, with its title.</summary>
public static class ActionCatalog
{
    private static readonly Dictionary<string, ActionScope> _scopes = new()
    {
        [ActionIds.NavigateDown] = ActionScope.Views,
        [ActionIds.NavigateUp] = ActionScope.Views,
        [ActionIds.NavigateTop] = ActionScope.Views,
        [ActionIds.NavigateBottom] = ActionScope.Views,
        [ActionIds.NavigatePageDown] = ActionScope.Views,
        [ActionIds.NavigatePageUp] = ActionScope.Views,
        [ActionIds.RowJump] = ActionScope.Views,
        [ActionIds.NavigateLeft] = ActionScope.Columns,
        [ActionIds.NavigateRight] = ActionScope.Columns,
        [ActionIds.NavigateFirstColumn] = ActionScope.Columns,
        [ActionIds.NavigateLastColumn] = ActionScope.Columns,
        [ActionIds.ItemOpen] = ActionScope.Views,
        [ActionIds.SectionNext] = ActionScope.Backlog | ActionScope.Columns,
        [ActionIds.SectionPrevious] = ActionScope.Backlog | ActionScope.Columns,
        [ActionIds.SectionToggle] = ActionScope.Backlog | ActionScope.Columns | ActionScope.Detail,
        [ActionIds.PaneFocusLeft] = ActionScope.Detail,
        [ActionIds.PaneFocusDown] = ActionScope.Detail,
        [ActionIds.PaneFocusUp] = ActionScope.Detail,
        [ActionIds.PaneFocusRight] = ActionScope.Detail,
        [ActionIds.PaneZoom] = ActionScope.Detail,
        [ActionIds.SprintCreate] = ActionScope.Lists,
        [ActionIds.SprintEdit] = ActionScope.Lists,
        [ActionIds.SprintStart] = ActionScope.Lists,
        [ActionIds.SprintComplete] = ActionScope.Lists,
        [ActionIds.ContextMenuOpen] = ActionScope.Views,
        [ActionIds.ViewLayoutToggle] = ActionScope.Lists,
        [ActionIds.ViewQuickFilter] = ActionScope.Columns | ActionScope.Backlog,
        [ActionIds.ViewSwimlane] = ActionScope.Columns,
        [ActionIds.ViewSwimlaneStack] = ActionScope.Columns,
        [ActionIds.LaneFold] = ActionScope.Columns,
        [ActionIds.LaneUnfold] = ActionScope.Columns,
        [ActionIds.ViewDoneCutoff] = ActionScope.Columns,
        [ActionIds.IssueOpenInBrowser] = ActionScope.Views,
        [ActionIds.IssueOpenParent] = ActionScope.Detail,
        [ActionIds.DetailEdit] = ActionScope.Detail,
        [ActionIds.DetailYank] = ActionScope.Views,
        [ActionIds.YankKey] = ActionScope.Views,
        [ActionIds.YankLink] = ActionScope.Views,
        [ActionIds.YankSummary] = ActionScope.Views,
        [ActionIds.IssueEdit] = ActionScope.Views,
        [ActionIds.IssueAssign] = ActionScope.Views,
        [ActionIds.IssueAssignMe] = ActionScope.Views,
        [ActionIds.IssueParent] = ActionScope.Views,
        [ActionIds.IssueType] = ActionScope.Views,
        [ActionIds.IssueSubtaskTransition] = ActionScope.Detail | ActionScope.Columns,
        [ActionIds.IssueSubtaskAssign] = ActionScope.Detail | ActionScope.Columns,
        [ActionIds.IssueSubtaskAssignMe] = ActionScope.Detail | ActionScope.Columns,
        [ActionIds.IssueTransition] = ActionScope.Views,
        [ActionIds.IssueTransitionNext] = ActionScope.Columns,
        [ActionIds.IssueTransitionPrevious] = ActionScope.Columns,
        [ActionIds.RankUp] = ActionScope.Lists,
        [ActionIds.RankDown] = ActionScope.Lists,
        [ActionIds.RankTop] = ActionScope.Lists,
        [ActionIds.RankBottom] = ActionScope.Lists,
        [ActionIds.RankTo] = ActionScope.Lists,
        [ActionIds.SprintSwitch] = ActionScope.Lists,
        [ActionIds.SprintGoal] = ActionScope.Lists,
        [ActionIds.SprintMoveIssues] = ActionScope.Lists,
        [ActionIds.SprintMoveToBacklog] = ActionScope.Lists,
        [ActionIds.SelectionVisual] = ActionScope.List | ActionScope.Backlog | ActionScope.Detail,
        [ActionIds.SelectionMark] = ActionScope.Lists,
        [ActionIds.IssueDelete] = ActionScope.Views,
        [ActionIds.IssueCreateSubtask] = ActionScope.Views,
        [ActionIds.IssueLink] = ActionScope.Views,
        [ActionIds.IssueUnlink] = ActionScope.Detail,
        [ActionIds.CommentAdd] = ActionScope.Detail,
        [ActionIds.CommentEdit] = ActionScope.Detail,
        [ActionIds.CommentReply] = ActionScope.Detail,
        [ActionIds.CommentDelete] = ActionScope.Detail,
        [ActionIds.CommentOrder] = ActionScope.Detail,
    };

    /// <summary>The ids the scope table names (for the test that checks them against the catalog).</summary>
    public static IReadOnlyCollection<string> ScopedIds => _scopes.Keys;

    public static IReadOnlyList<ActionDefinition> All { get; } =
    [
        new(ActionIds.NavigateDown, "Move down"),
        new(ActionIds.NavigateUp, "Move up"),
        new(ActionIds.NavigateLeft, "Move left"),
        new(ActionIds.NavigateRight, "Move right"),
        new(ActionIds.NavigateTop, "Go to the top"),
        new(ActionIds.NavigateBottom, "Go to the bottom"),
        new(ActionIds.NavigatePageDown, "Page down"),
        new(ActionIds.NavigatePageUp, "Page up"),
        new(ActionIds.HelpToggle, "Show or hide help"),
        new(ActionIds.HelpClose, "Close help"),
        new(ActionIds.HelpFilter, "Filter the help by key, title or action id"),
        new(ActionIds.HelpPageNext, "Next help section"),
        new(ActionIds.HelpPagePrevious, "Previous help section"),
        new(ActionIds.HelpScrollDown, "Scroll help down a line"),
        new(ActionIds.HelpScrollUp, "Scroll help up a line"),
        new(ActionIds.HelpHalfPageDown, "Scroll help down half a page"),
        new(ActionIds.HelpHalfPageUp, "Scroll help up half a page"),
        new(ActionIds.HelpTop, "Scroll help to the top"),
        new(ActionIds.HelpBottom, "Scroll help to the bottom"),
        new(ActionIds.Quit, "Quit"),
        new(ActionIds.Cancel, "Cancel or close"),
        new(ActionIds.NavigateClose, "Quit at the main view, else close one level"),
        new(ActionIds.PaletteOpen, "Open the command palette"),
        new(ActionIds.ContextMenuOpen, "Open the actions menu of the selected issue"),
        new(ActionIds.ViewMenuOpen, "Open the actions menu of the tab and the view"),
        new(ActionIds.PaletteSubmit, "Run the typed command"),
        new(ActionIds.PaletteBackspace, "Delete the character before the caret"),
        new(ActionIds.ConfirmYes, "Confirm"),
        new(ActionIds.ConfirmNo, "Decline"),
        new(ActionIds.FormNext, "Accept the field and go to the next"),
        new(ActionIds.FormBackspace, "Delete the character before the caret"),
        new(ActionIds.ItemOpen, "Open the selected item"),
        new(ActionIds.NavigateFirstColumn, "Go to the first column"),
        new(ActionIds.NavigateLastColumn, "Go to the last column"),
        new(ActionIds.SectionNext, "Next section of the Scrum backlog, or next swimlane"),
        new(ActionIds.SectionPrevious, "Previous section of the Scrum backlog, or previous swimlane"),
        new(ActionIds.SectionToggle, "Expand or collapse sub-tasks of a card, a cut text or a backlog section"),
        new(ActionIds.PaneFocusLeft, "Focus the pane to the left (zoomed: the previous section)"),
        new(ActionIds.PaneFocusDown, "Focus the pane below"),
        new(ActionIds.PaneFocusUp, "Focus the pane above"),
        new(ActionIds.PaneFocusRight, "Focus the pane to the right (zoomed: the next section)"),
        new(ActionIds.PaneZoom, "Zoom the focused pane, or leave the zoom"),
        new(ActionIds.TabNext, "Next tab"),
        new(ActionIds.TabPrevious, "Previous tab"),
        new(ActionIds.TabLastActive, "Previously active tab"),
        new(ActionIds.TabGoTo1, "Go to tab 1"),
        new(ActionIds.TabGoTo2, "Go to tab 2"),
        new(ActionIds.TabGoTo3, "Go to tab 3"),
        new(ActionIds.TabGoTo4, "Go to tab 4"),
        new(ActionIds.TabGoTo5, "Go to tab 5"),
        new(ActionIds.TabGoTo6, "Go to tab 6"),
        new(ActionIds.TabGoTo7, "Go to tab 7"),
        new(ActionIds.TabGoTo8, "Go to tab 8"),
        new(ActionIds.TabGoTo9, "Go to tab 9"),
        new(ActionIds.TabNew, "Open the source picker for a new tab"),
        new(ActionIds.TabClose, "Close the tab"),
        new(ActionIds.TabList, "Show a list of open tabs"),
        new(ActionIds.TabRename, "Rename this tab (an empty name restores the source label)"),
        new(ActionIds.ViewRefresh, "Refresh the view (also retries after an error)"),
        new(ActionIds.ViewLayoutToggle, "Switch between list and columns"),
        new(ActionIds.ViewQuickFilter, "Cycle the quick filter of the board (off, then each filter in turn)"),
        new(ActionIds.ViewSwimlane, "Group the board columns into lanes (none, assignee, epic, labels)"),
        new(ActionIds.ViewSwimlaneStack, "Show lanes together under their own headers, or one lane"),
        new(ActionIds.LaneFold, "Fold the lane to its header row (stacked lanes)"),
        new(ActionIds.LaneUnfold, "Open the next folded lane (stacked lanes)"),
        new(
            ActionIds.ViewDoneCutoff,
            "Pick how long this Kanban board keeps Done issues (1 to 4 weeks, all, or follow Jira)"),
        new(ActionIds.ViewSearch, "Search issues by words or JQL (new tab; on a search tab, edit its query)"),
        new(ActionIds.ViewSavedOpen, "Open a saved view in a new tab"),
        new(ActionIds.ViewSavedSave, "Save this view under a name (opens :view save)"),
        new(ActionIds.ViewCycleCommandLevel, "Switch the command level for the session"),
        new(ActionIds.IssueOpenInBrowser, "Open the issue in the browser"),
        new(ActionIds.IssueOpenParent, "Open the parent issue"),
        new(ActionIds.DetailEdit, "Edit the title or the Description in place"),
        new(ActionIds.DetailYank, "Copy the selection or field under the cursor (in a list: the issue key)"),
        new(ActionIds.YankKey, "Copy the key of the issue under the cursor"),
        new(ActionIds.YankLink, "Copy the issue link"),
        new(ActionIds.YankSummary, "Copy the issue key and summary"),
        new(ActionIds.IssueEdit, "Edit the issue title in place (opens the detail from a list or board)"),
        new(ActionIds.IssueAssign, "Assign the issue: search people, or unassign"),
        new(ActionIds.IssueAssignMe, "Assign the issue to me"),
        new(ActionIds.IssueParent, "Move the issue to another parent or epic"),
        new(ActionIds.IssueType, "Change the issue type (asks first)"),
        new(ActionIds.IssueSubtaskTransition, "Change the status of the sub-task under the cursor"),
        new(ActionIds.IssueSubtaskAssign, "Assign the sub-task under the cursor: search people, or unassign"),
        new(ActionIds.IssueSubtaskAssignMe, "Assign the sub-task under the cursor to me"),
        new(ActionIds.IssueTransition, "Change the status of the issue"),
        new(ActionIds.IssueTransitionNext, "Move the card to the next column"),
        new(ActionIds.IssueTransitionPrevious, "Move the card to the previous column"),
        new(ActionIds.RankUp, "Rank the issue up (a count moves it that many places)"),
        new(ActionIds.RankDown, "Rank the issue down (a count moves it that many places)"),
        new(ActionIds.RankTop, "Rank the issue to the top of the list or column", CommandLevel.Advanced),
        new(ActionIds.RankBottom, "Rank the issue to the bottom of the list or column", CommandLevel.Advanced),
        new(ActionIds.RankTo, "Pick up the issue, then drop it at the issue under the cursor", CommandLevel.Advanced),
        new(ActionIds.SelectionVisual, "Start or end Visual mode (a range of rows, or of lines in an issue)"),
        new(ActionIds.SelectionMark, "Mark or unmark the selected row and move down"),
        new(ActionIds.IssueDelete, "Delete the issue (asks first; Jira cannot undo it)", CommandLevel.Advanced),
        new(ActionIds.IssueCreate, "Create an issue (type picker, then the form)"),
        new(ActionIds.IssueCreateSubtask, "Create a sub-task of the selected issue"),
        new(ActionIds.IssueLink, "Link the issue to another issue", CommandLevel.Advanced),
        new(
            ActionIds.IssueUnlink,
            "Remove the link under the cursor (asks first; Jira cannot undo it)",
            CommandLevel.Advanced),
        new(ActionIds.IssueJump, "Jump to an issue by key"),
        new(ActionIds.RowJump, "Jump to a visible row (type text, press the letter on the row)"),
        new(ActionIds.StatusHistory, "Show the message history"),
        new(ActionIds.StatusDismiss, "Dismiss the status message"),
        new(ActionIds.SettingsOpen, "Open or close the settings screen"),
        new(ActionIds.SettingsReset, "Reset the highlighted setting to its default (in the settings screen)"),
        new(ActionIds.ProfileAdd, "Add a profile (site, account and token in one form)"),
        new(ActionIds.ProfileEdit, "Edit the highlighted profile (the stored token is kept unless replaced)"),
        new(ActionIds.ProfileTest, "Test the connection of the profile form (nothing is saved)"),
        new(ActionIds.ProfileRemove, "Remove the highlighted profile (asks first; the stored token is deleted)"),
        new(ActionIds.PickerPrevious, "Previous row in the picker"),
        new(ActionIds.PickerNext, "Next row in the picker"),
        new(ActionIds.PickerOpenNewTab, "Open the highlighted sprint in a new tab"),
        new(ActionIds.SprintSwitch, "Switch the sprint shown (active, future, closed)"),
        new(ActionIds.SprintMoveIssues, "Move the selected issues to a sprint"),
        new(ActionIds.SprintMoveToBacklog, "Move the selected issues to the backlog"),
        new(ActionIds.SprintCreate, "Create a sprint (name, goal, dates)"),
        new(ActionIds.SprintEdit, "Edit the sprint (name, goal, dates)", CommandLevel.Advanced),
        new(ActionIds.SprintStart, "Start the sprint (confirms dates and issue count)"),
        new(ActionIds.SprintComplete, "Complete the sprint (confirms where the open issues go)"),
        new(ActionIds.SprintGoal, "Show the full goal of the sprint"),
        new(ActionIds.CommentAdd, "Add a comment to the issue"),
        new(ActionIds.CommentEdit, "Edit the comment under the cursor"),
        new(ActionIds.CommentReply, "Reply to the comment under the cursor"),
        new(ActionIds.CommentDelete, "Delete the comment under the cursor", CommandLevel.Advanced),
        new(ActionIds.CommentOrder, "Reverse the order of the comments: oldest first or newest first"),
        new(ActionIds.EditorLeft, "Move the cursor left"),
        new(ActionIds.EditorRight, "Move the cursor right"),
        new(ActionIds.EditorRowStart, "Move the cursor to the start of the row"),
        new(ActionIds.EditorRowEnd, "Move the cursor to the end of the row"),
        new(ActionIds.EditorDelete, "Delete the character under the cursor"),
        new(ActionIds.EditorPageUp, "Move the cursor up half a screen"),
        new(ActionIds.EditorPageDown, "Move the cursor down half a screen"),
        new(ActionIds.EditorWordLeft, "Move the cursor to the start of the word"),
        new(ActionIds.EditorWordRight, "Move the cursor to the end of the word"),
        new(ActionIds.EditorDeleteWordBefore, "Delete the word before the cursor"),
        new(ActionIds.EditorDeleteWordAfter, "Delete the word after the cursor"),
        new(ActionIds.EditorDeleteToStart, "Delete from the cursor to the start of the line"),
        new(ActionIds.EditorExternal, "Edit the comment in the outside editor ($VISUAL or $EDITOR)"),
        new(ActionIds.EditorSelectLeft, "Select one character to the left of the cursor"),
        new(ActionIds.EditorSelectRight, "Select one character to the right of the cursor"),
        new(ActionIds.EditorSelectUp, "Extend the selection one row up"),
        new(ActionIds.EditorSelectDown, "Extend the selection one row down"),
        new(ActionIds.EditorSelectRowStart, "Select to the start of the row"),
        new(ActionIds.EditorSelectRowEnd, "Select to the end of the row"),
        new(ActionIds.EditorSelectWordLeft, "Select to the start of the word"),
        new(ActionIds.EditorSelectWordRight, "Select to the end of the word"),
        new(ActionIds.EditorSelectAll, "Select all the text"),
        new(ActionIds.EditorCopy, "Copy the selected text to the clipboard"),
        new(ActionIds.EditorCut, "Cut the selected text to the clipboard"),
        new(ActionIds.EditorUndo, "Undo the last edit of the text"),
        new(ActionIds.EditorRedo, "Redo the edit that was undone"),
        new(ActionIds.FormFieldNext, "Next field of the form"),
        new(ActionIds.FormFieldPrevious, "Previous field of the form"),
        new(ActionIds.FormSubmit, "Save the form"),
        new(ActionIds.FormOpenAfter, "Open the new issue after it is created (on or off)"),
        new(ActionIds.FormMoreFields, "Show or fold the optional fields of the create form"),
        new(ActionIds.FormOpenBrowser, "Open the issue page in the browser from the form"),
    ];

    /// <summary>
    /// Actions bound ahead of their feature: the keys resolve but nothing happens yet (no detail screen yet).
    /// </summary>
    public static IReadOnlyCollection<string> Unimplemented { get; } =
    [
    ];

    /// <summary>
    /// Actions that exist only inside a modal mode (help, command, confirm); they are never bound in Normal mode.
    /// </summary>
    public static IReadOnlyCollection<string> ModalOnly { get; } =
    [
        ActionIds.HelpClose,
        ActionIds.HelpFilter,
        ActionIds.HelpPageNext,
        ActionIds.HelpPagePrevious,
        ActionIds.HelpScrollDown,
        ActionIds.HelpScrollUp,
        ActionIds.HelpHalfPageDown,
        ActionIds.HelpHalfPageUp,
        ActionIds.HelpTop,
        ActionIds.HelpBottom,
        ActionIds.PaletteSubmit,
        ActionIds.PaletteBackspace,
        ActionIds.ConfirmYes,
        ActionIds.ConfirmNo,
        ActionIds.FormNext,
        ActionIds.FormBackspace,
        ActionIds.PickerPrevious,
        ActionIds.PickerNext,
        ActionIds.PickerOpenNewTab,
        ActionIds.ProfileRemove,
        ActionIds.ProfileAdd,
        ActionIds.ProfileEdit,
        ActionIds.ProfileTest,
        ActionIds.EditorLeft,
        ActionIds.EditorRight,
        ActionIds.EditorRowStart,
        ActionIds.EditorRowEnd,
        ActionIds.EditorDelete,
        ActionIds.EditorPageUp,
        ActionIds.EditorPageDown,
        ActionIds.EditorWordLeft,
        ActionIds.EditorWordRight,
        ActionIds.EditorDeleteWordBefore,
        ActionIds.EditorDeleteWordAfter,
        ActionIds.EditorDeleteToStart,
        ActionIds.EditorExternal,
        ActionIds.EditorSelectLeft,
        ActionIds.EditorSelectRight,
        ActionIds.EditorSelectUp,
        ActionIds.EditorSelectDown,
        ActionIds.EditorSelectRowStart,
        ActionIds.EditorSelectRowEnd,
        ActionIds.EditorSelectWordLeft,
        ActionIds.EditorSelectWordRight,
        ActionIds.EditorSelectAll,
        ActionIds.EditorCopy,
        ActionIds.EditorCut,
        ActionIds.EditorUndo,
        ActionIds.EditorRedo,
        ActionIds.FormFieldNext,
        ActionIds.FormFieldPrevious,
        ActionIds.FormSubmit,
        ActionIds.FormOpenAfter,
        ActionIds.FormMoreFields,
        ActionIds.FormOpenBrowser,
    ];

    public static bool IsModalOnly(string id)
    {
        return ModalOnly.Contains(id);
    }

    /// <summary>The palette's groups in display order; <see cref="GroupOf"/> names one of them.</summary>
    public static IReadOnlyList<string> Groups { get; } =
    [
        "Issue",
        "Comment",
        "Rank",
        "Selection",
        "View",
        "Tabs",
        "Navigate",
        "General",
    ];

    /// <summary>
    /// The palette group of an action (<c>docs/internal/ux.md</c>, "Command palette"), from the id's prefix so a new action
    /// of a known family needs no entry; null for an action in no group (a test fails when a bound action has none).
    /// </summary>
    public static string? GroupOf(string id)
    {
        if (id == ActionIds.ViewMenuOpen || id == ActionIds.SprintSwitch || id == ActionIds.SprintGoal || id.StartsWith("view.", StringComparison.Ordinal))
        {
            return "View";
        }

        if (id == ActionIds.SprintMoveIssues || id == ActionIds.SprintMoveToBacklog)
        {
            return "Issue";
        }

        if (id == ActionIds.ContextMenuOpen)
        {
            return "General";
        }

        var dot = id.IndexOf('.', StringComparison.Ordinal);

        return (dot < 0 ? id : id[..dot]) switch
        {
            "issue" or "yank" => "Issue",
            "comment" => "Comment",
            "rank" => "Rank",
            "selection" => "Selection",
            "tab" => "Tabs",
            "sprint" or "lane" => "View",
            "nav" or "item" or "detail" or "section" or "pane" => "Navigate",
            "help" or "app" or "palette" or "mode" or "status" or "settings" => "General",
            _ => null,
        };
    }

    /// <summary>
    /// The layouts an action applies to (<c>docs/internal/ux.md</c>, "Help"): the tag the help overlay sorts its layout pages
    /// by. An action not named in the table applies everywhere (<see cref="ActionScope.Global"/>); a test checks
    /// that the table names only catalog actions.
    /// </summary>
    public static ActionScope ScopeOf(string id)
    {
        return _scopes.GetValueOrDefault(id, ActionScope.Global);
    }

    /// <summary>
    /// The command level of an action; an id the catalog does not know counts as everyday, so a stray id is
    /// never hidden.
    /// </summary>
    public static CommandLevel LevelOf(string id)
    {
        foreach (var definition in All)
        {
            if (definition.Id == id)
            {
                return definition.Level;
            }
        }

        return CommandLevel.Everyday;
    }

    /// <summary>
    /// True when the lists of <paramref name="level"/> show the action (a level hides, it never disables).
    /// </summary>
    public static bool IsShownAt(string id, CommandLevel level)
    {
        return LevelOf(id) <= level;
    }

    public static string? FindTitle(string id)
    {
        foreach (var definition in All)
        {
            if (definition.Id == id)
            {
                return definition.Title;
            }
        }

        return null;
    }
}
