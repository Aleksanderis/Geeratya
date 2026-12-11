using Geeratya.Jira.Search.Models;

namespace Geeratya.Core.Writes;

/// <summary>
/// Turn the sub-task <paramref name="Key"/> into a standard issue type. It leaves its parent and Jira has no undo, so
/// it always asks. Not optimistic: the issue changes where it is listed, so it is read again once Jira confirmed.
/// </summary>
/// <param name="Key">The sub-task.</param>
/// <param name="TypeId">The standard type it becomes.</param>
/// <param name="TypeName">Its name, for the texts.</param>
/// <param name="ParentKey">The parent it leaves, when known.</param>
public sealed record ConvertSubtaskRequest(string Key, string TypeId, string TypeName, string? ParentKey) : WriteRequest
{
    public override OperationKind Kind => OperationKind.EditFields;

    public override IReadOnlyList<string> Keys => [Key];

    public override string BusyText => "converting";

    public override string StartedText => $"Converting {Key}";

    public override string DoneText => $"Converted {Key} to {TypeName}";

    public override string CheckingText => $"{Key}: not sure the conversion worked, checking";

    public override string NotAppliedText => $"{Key}: the conversion was not applied";

    public override string ActionText => $"convert {Key}";

    public override string AskText =>
        $"Convert {Key} to {TypeName}? It leaves its parent{ParentText}, and Jira may change its status or fields.";

    public override string AskLabel => "Convert";

    public override string AskHeading => $"Convert {Key}";

    private string ParentText => ParentKey is null ? string.Empty : $" {ParentKey}";

    public override RowChange? Plan(IssueSummary row)
    {
        return null;
    }

    public override bool IsShownBy(IssueSummary row)
    {
        return row.IssueType.Id == TypeId;
    }
}
