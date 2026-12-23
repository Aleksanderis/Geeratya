using Geeratya.Jira.Search.Models;

namespace Geeratya.Core.Writes;

/// <summary>An issue this session created under a parent, kept while a read may not list it yet (#1170).</summary>
/// <param name="ParentKey">The parent it was created under.</param>
/// <param name="Row">The new issue as read back by key.</param>
/// <param name="At">When Jira confirmed the create.</param>
public sealed record CreatedChild(string ParentKey, IssueSummary Row, DateTimeOffset At);
