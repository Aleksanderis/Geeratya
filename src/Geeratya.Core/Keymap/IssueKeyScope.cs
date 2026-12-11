using Geeratya.Core.Detail;

namespace Geeratya.Core.Keymap;

/// <summary>
/// Narrows the which-key popup to the issue actions that can work on <paramref name="Target"/> (#1102): none of them
/// without an issue, no sub-task or type change on a sub-task, and removing a link only on a link row. Pure.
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
        ActionIds.IssueLink,
        ActionIds.IssueUnlink,
    ];

    public bool Allows(string action)
    {
        if (!_needIssue.Contains(action))
        {
            return true;
        }

        return action switch
        {
            _ when Target is null => false,
            ActionIds.IssueCreateSubtask or ActionIds.IssueType => !Target.IsSubtask,
            ActionIds.IssueUnlink => Target.OnLink,
            _ => true,
        };
    }
}
