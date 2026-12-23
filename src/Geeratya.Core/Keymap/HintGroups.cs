namespace Geeratya.Core.Keymap;

/// <summary>
/// The short heading an action sits under in the which-key popup when the popup has enough rows to group
/// (<see cref="WhichKeyBuilder.GroupFrom"/>). Keyed by action id, never by key, so a remapped key keeps its group.
/// An action with no entry is grouped by its id prefix instead.
/// </summary>
public static class HintGroups
{
    private static readonly Dictionary<string, string> _headings = new()
    {
        [ActionIds.IssueCreate] = "Create",
        [ActionIds.IssueCreateSubtask] = "Create",
        [ActionIds.IssueCreateChild] = "Create",
        [ActionIds.IssueTransition] = "Workflow",
        [ActionIds.IssueAssign] = "People",
        [ActionIds.IssueAssignMe] = "People",
        [ActionIds.IssueEdit] = "Edit",
        [ActionIds.IssueType] = "Edit",
        [ActionIds.IssueParent] = "Edit",
        [ActionIds.IssueLink] = "Links",
        [ActionIds.IssueUnlink] = "Links",
        [ActionIds.IssueDelete] = "Delete",
        [ActionIds.SprintSwitch] = "Manage",
        [ActionIds.SprintCreate] = "Manage",
        [ActionIds.SprintEdit] = "Manage",
        [ActionIds.SprintStart] = "Manage",
        [ActionIds.SprintComplete] = "Manage",
        [ActionIds.SprintGoal] = "Manage",
        [ActionIds.SprintMoveIssues] = "Move",
        [ActionIds.SprintMoveToBacklog] = "Move",
    };

    /// <summary>Every action id that has a heading (a test checks they are all in the catalog).</summary>
    public static IEnumerable<string> Ids => _headings.Keys;

    /// <summary>The heading of <paramref name="action"/>, or null when it has none.</summary>
    public static string? Of(string action)
    {
        return _headings.GetValueOrDefault(action);
    }
}
