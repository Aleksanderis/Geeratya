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
        [ActionIds.DetailFullScreen] = ActionScope.Detail,
        [ActionIds.SprintCreate] = ActionScope.Lists,
        [ActionIds.SprintEdit] = ActionScope.Lists,
        [ActionIds.SprintStart] = ActionScope.Lists,
        [ActionIds.SprintComplete] = ActionScope.Lists,
        [ActionIds.ContextMenuOpen] = ActionScope.Views,
        [ActionIds.ViewLayoutToggle] = ActionScope.Lists,
        [ActionIds.ViewQuickFilter] = ActionScope.Columns | ActionScope.Backlog,
        [ActionIds.ViewSwimlane] = ActionScope.Columns,
        [ActionIds.ViewSwimlaneField] = ActionScope.Columns,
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
        [ActionIds.IssueCreateChild] = ActionScope.Views,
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
        new(ActionIds.HelpToggle, "Toggle help"),
        new(ActionIds.HelpClose, "Close help"),
        new(ActionIds.HelpFilter, "Filter help"),
        new(ActionIds.HelpPageNext, "Next help section"),
        new(ActionIds.HelpPagePrevious, "Previous help section"),
        new(ActionIds.SidebarNext, "Next menu section"),
        new(ActionIds.SidebarPrevious, "Previous menu section"),
        new(ActionIds.HelpScrollDown, "Scroll down a line"),
        new(ActionIds.HelpScrollUp, "Scroll up a line"),
        new(ActionIds.HelpHalfPageDown, "Scroll down half a page"),
        new(ActionIds.HelpHalfPageUp, "Scroll up half a page"),
        new(ActionIds.HelpTop, "Scroll to the top"),
        new(ActionIds.HelpBottom, "Scroll to the bottom"),
        new(ActionIds.Quit, "Quit"),
        new(ActionIds.Cancel, "Cancel or close"),
        new(ActionIds.NavigateClose, "Close one level, or quit"),
        new(ActionIds.PaletteOpen, "Command palette"),
        new(ActionIds.ContextMenuOpen, "Issue actions menu"),
        new(ActionIds.ViewMenuOpen, "Tab and view menu"),
        new(ActionIds.PaletteSubmit, "Run the command"),
        new(ActionIds.PaletteBackspace, "Delete backwards"),
        new(ActionIds.ConfirmYes, "Confirm"),
        new(ActionIds.ConfirmNo, "Decline"),
        new(ActionIds.FormNext, "Accept field"),
        new(ActionIds.FormBackspace, "Delete backwards"),
        new(ActionIds.ItemOpen, "Open issue"),
        new(ActionIds.NavigateFirstColumn, "Go to the first column"),
        new(ActionIds.NavigateLastColumn, "Go to the last column"),
        new(ActionIds.SectionNext, "Next lane or section"),
        new(ActionIds.SectionPrevious, "Previous lane or section"),
        new(ActionIds.SectionToggle, "Expand or collapse sub-tasks"),
        new(ActionIds.PaneFocusLeft, "Focus left pane"),
        new(ActionIds.PaneFocusDown, "Focus lower pane"),
        new(ActionIds.PaneFocusUp, "Focus upper pane"),
        new(ActionIds.PaneFocusRight, "Focus right pane"),
        new(ActionIds.PaneZoom, "Zoom pane"),
        new(ActionIds.DetailFullScreen, "Toggle full screen"),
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
        new(ActionIds.TabNew, "New tab"),
        new(ActionIds.TabClose, "Close tab"),
        new(ActionIds.TabList, "List tabs"),
        new(ActionIds.TabRename, "Rename tab"),
        new(ActionIds.ViewRefresh, "Refresh"),
        new(ActionIds.ViewLayoutToggle, "Toggle list or columns"),
        new(ActionIds.ViewQuickFilter, "Cycle quick filter"),
        new(ActionIds.ViewSwimlane, "Group by lane"),
        new(ActionIds.ViewSwimlaneField, "Pick lane grouping"),
        new(ActionIds.ViewSwimlaneStack, "Stack lanes"),
        new(ActionIds.LaneFold, "Fold lane"),
        new(ActionIds.LaneUnfold, "Unfold next lane"),
        new(
            ActionIds.ViewDoneCutoff,
            "Done cutoff"),
        new(ActionIds.ViewSearch, "Search issues"),
        new(ActionIds.ViewSavedOpen, "Open saved view"),
        new(ActionIds.ViewSavedSave, "Save view"),
        new(ActionIds.ViewCycleCommandLevel, "Switch command level"),
        new(ActionIds.IssueOpenInBrowser, "Open in browser"),
        new(ActionIds.IssueOpenParent, "Open parent"),
        new(ActionIds.DetailEdit, "Edit in place"),
        new(ActionIds.DetailYank, "Copy selection"),
        new(ActionIds.YankKey, "Copy key"),
        new(ActionIds.YankLink, "Copy link"),
        new(ActionIds.YankSummary, "Copy key and summary"),
        new(ActionIds.IssueEdit, "Edit title"),
        new(ActionIds.IssueAssign, "Assign"),
        new(ActionIds.IssueAssignMe, "Assign to me"),
        new(ActionIds.IssueParent, "Change parent"),
        new(ActionIds.IssueType, "Change type"),
        new(ActionIds.IssueTransition, "Change status"),
        new(ActionIds.IssueTransitionNext, "Move to next column"),
        new(ActionIds.IssueTransitionPrevious, "Move to previous column"),
        new(ActionIds.RankUp, "Rank up"),
        new(ActionIds.RankDown, "Rank down"),
        new(ActionIds.RankTop, "Rank to top", CommandLevel.Advanced),
        new(ActionIds.RankBottom, "Rank to bottom", CommandLevel.Advanced),
        new(ActionIds.RankTo, "Rank: pick up and drop", CommandLevel.Advanced),
        new(ActionIds.SelectionVisual, "Visual mode"),
        new(ActionIds.SelectionMark, "Mark row"),
        new(ActionIds.IssueDelete, "Delete", CommandLevel.Advanced),
        new(ActionIds.IssueCreate, "Create issue"),
        new(ActionIds.IssueCreateChild, "Create child issue"),
        new(ActionIds.IssueCreateSubtask, "Create sub-task"),
        new(ActionIds.IssueLink, "Link issue", CommandLevel.Advanced),
        new(
            ActionIds.IssueUnlink,
            "Remove link",
            CommandLevel.Advanced),
        new(ActionIds.IssueJump, "Jump to issue"),
        new(ActionIds.RowJump, "Jump to row"),
        new(ActionIds.StatusHistory, "Message history"),
        new(ActionIds.StatusDismiss, "Dismiss message"),
        new(ActionIds.SettingsOpen, "Settings"),
        new(ActionIds.SettingsReset, "Reset to default"),
        new(ActionIds.ProfileAdd, "Add profile"),
        new(ActionIds.ProfileEdit, "Edit profile"),
        new(ActionIds.ProfileTest, "Test connection"),
        new(ActionIds.ProfileTokenFile, "Keep token in file"),
        new(ActionIds.ProfileRemove, "Remove profile"),
        new(ActionIds.PickerPrevious, "Previous row"),
        new(ActionIds.PickerNext, "Next row"),
        new(ActionIds.PickerOpenNewTab, "Open in new tab"),
        new(ActionIds.SprintSwitch, "Switch sprint"),
        new(ActionIds.SprintMoveIssues, "Move to sprint"),
        new(ActionIds.SprintMoveToBacklog, "Move to backlog"),
        new(ActionIds.SprintCreate, "Create sprint"),
        new(ActionIds.SprintEdit, "Edit sprint", CommandLevel.Advanced),
        new(ActionIds.SprintStart, "Start sprint"),
        new(ActionIds.SprintComplete, "Complete sprint"),
        new(ActionIds.SprintGoal, "Show goal"),
        new(ActionIds.CommentAdd, "Add comment"),
        new(ActionIds.CommentEdit, "Edit comment"),
        new(ActionIds.CommentReply, "Reply"),
        new(ActionIds.CommentDelete, "Delete comment", CommandLevel.Advanced),
        new(ActionIds.CommentOrder, "Reverse comment order"),
        new(ActionIds.EditorLeft, "Cursor left"),
        new(ActionIds.EditorRight, "Cursor right"),
        new(ActionIds.EditorRowStart, "Cursor to row start"),
        new(ActionIds.EditorRowEnd, "Cursor to row end"),
        new(ActionIds.EditorDelete, "Delete forwards"),
        new(ActionIds.EditorPageUp, "Half page up"),
        new(ActionIds.EditorPageDown, "Half page down"),
        new(ActionIds.EditorWordLeft, "Cursor to word start"),
        new(ActionIds.EditorWordRight, "Cursor to word end"),
        new(ActionIds.EditorDeleteWordBefore, "Delete word before"),
        new(ActionIds.EditorDeleteWordAfter, "Delete word after"),
        new(ActionIds.EditorDeleteToStart, "Delete to line start"),
        new(ActionIds.EditorExternal, "Edit in external editor"),
        new(ActionIds.EditorSelectLeft, "Select left"),
        new(ActionIds.EditorSelectRight, "Select right"),
        new(ActionIds.EditorSelectUp, "Select up"),
        new(ActionIds.EditorSelectDown, "Select down"),
        new(ActionIds.EditorSelectRowStart, "Select to row start"),
        new(ActionIds.EditorSelectRowEnd, "Select to row end"),
        new(ActionIds.EditorSelectWordLeft, "Select to word start"),
        new(ActionIds.EditorSelectWordRight, "Select to word end"),
        new(ActionIds.EditorSelectAll, "Select all"),
        new(ActionIds.EditorCopy, "Copy selection"),
        new(ActionIds.EditorCut, "Cut selection"),
        new(ActionIds.EditorPaste, "Paste"),
        new(ActionIds.EditorUndo, "Undo"),
        new(ActionIds.EditorRedo, "Redo"),
        new(ActionIds.FormFieldNext, "Next field"),
        new(ActionIds.FormFieldPrevious, "Previous field"),
        new(ActionIds.FormSubmit, "Save"),
        new(ActionIds.FormOpenAfter, "Open after create"),
        new(ActionIds.FormMoreFields, "Toggle optional fields"),
        new(ActionIds.FormOpenBrowser, "Open created issue in browser"),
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
        ActionIds.SidebarNext,
        ActionIds.SidebarPrevious,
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
        ActionIds.ProfileTokenFile,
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
        ActionIds.EditorPaste,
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
