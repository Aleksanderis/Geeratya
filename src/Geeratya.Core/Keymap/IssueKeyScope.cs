using Geeratya.Core.Detail;

namespace Geeratya.Core.Keymap;

/// <summary>
/// Narrows the which-key popup to the issue actions that can work on <paramref name="Target"/> (#1102): none of them
/// without an issue, no sub-task of a sub-task, a child issue only on an epic, and
/// removing a link only on a link row. Pure.
/// </summary>
public sealed record IssueKeyScope(IssueTarget? Target)
{
    private static readonly HashSet<string> _needIssue =
    [
        ActionIds.IssueTransition,
        ActionIds.IssueCreate,
        ActionIds.IssueEdit,
        ActionIds.IssueAssign,
        ActionIds.IssueAssignMe,
        ActionIds.IssueParent,
        ActionIds.IssueType,
        ActionIds.IssueDelete,
        ActionIds.IssueCreateSubtask,
        ActionIds.IssueCreateChild,
        ActionIds.IssueLink,
        ActionIds.IssueUnlink,
    ];

    /// <summary>Rows are marked: no one target, but an issue can still be created next to the cursor row.</summary>
    public bool RowsMarked { get; init; }

    public bool Allows(string action)
    {
        if (!_needIssue.Contains(action) || (RowsMarked && action == ActionIds.IssueCreate))
        {
            return true;
        }

        return action switch
        {
            _ when Target is null => false,
            ActionIds.IssueCreateSubtask => !Target.IsSubtask,
            ActionIds.IssueCreateChild => Target.TakesChildren,
            ActionIds.IssueUnlink => Target.OnLink,
            _ => true,
        };
    }
}
