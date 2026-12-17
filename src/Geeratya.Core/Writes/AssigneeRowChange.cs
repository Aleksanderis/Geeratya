using Geeratya.Jira.Issues.Models;
using Geeratya.Jira.Search.Models;

namespace Geeratya.Core.Writes;

/// <summary>
/// The assignee of a row changed from <paramref name="Before"/> to <paramref name="After"/>. A listed sub-task row
/// whose assignee was not read yet (<paramref name="BeforeLoaded"/> false) shows the new person at once and goes back
/// to "not read" when the write is refused (#1114).
/// </summary>
public sealed record AssigneeRowChange(string Key, IssueAssignee? Before, IssueAssignee? After, bool BeforeLoaded = false)
    : RowChange(Key)
{
    public override IssueSummary Patch(IssueSummary row)
    {
        return row with { Assignee = After, AssigneeLoaded = row.IsListed || row.AssigneeLoaded };
    }

    public override IssueDetail Patch(IssueDetail detail)
    {
        return detail with { Assignee = After };
    }

    public override IssueSummary Revert(IssueSummary row)
    {
        if (row.Assignee != After)
        {
            return row;
        }

        return row.IsListed ? row with { Assignee = Before, AssigneeLoaded = BeforeLoaded } : row with { Assignee = Before };
    }
}
