namespace Geeratya.Core.Detail;

/// <summary>The issue the <c>&lt;space&gt;i</c> keys act on: the one under the cursor.</summary>
/// <param name="Key">Its key.</param>
/// <param name="IsSubtask">It is a sub-task.</param>
/// <param name="OnLink">The cursor is on one of its link rows, so there is a link to remove.</param>
public sealed record IssueTarget(string Key, bool IsSubtask, bool OnLink = false)
{
    /// <summary>A child issue can be created: the target is an epic, or a row of a shown epic.</summary>
    public bool TakesChildren { get; init; }
}
