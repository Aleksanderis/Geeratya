namespace Geeratya.Jira.Search.Models;

/// <summary>The list-row view of an issue: what a view shows without opening the issue.</summary>
/// <param name="Id">The numeric id.</param>
/// <param name="Key">The key, such as GCM-12.</param>
/// <param name="Summary">The title.</param>
/// <param name="Status">The status with its category.</param>
/// <param name="IssueType">The issue type.</param>
/// <param name="Priority">The priority name; null where the project has no priority field.</param>
/// <param name="Assignee">The assignee; null when unassigned.</param>
/// <param name="Labels">The labels.</param>
/// <param name="Parent">The parent stub; null when the issue has none (the field is absent in the response).</param>
/// <param name="Updated">Last update; null when Jira sent no or an unreadable timestamp.</param>
/// <param name="ProjectKey">The key of the project the issue belongs to.</param>
public sealed record IssueSummary(
    string Id,
    string Key,
    string Summary,
    IssueStatus Status,
    IssueTypeSummary IssueType,
    string? Priority,
    IssueAssignee? Assignee,
    IReadOnlyList<string> Labels,
    IssueParent? Parent,
    DateTimeOffset? Updated,
    string ProjectKey)
{
    /// <summary>Whether the project is team-managed (its <c>simplified</c> flag); false when Jira did not say.</summary>
    public bool TeamManaged { get; init; }

    /// <summary>The sprints the Sprint field lists, oldest first; empty when none or not requested.</summary>
    public IReadOnlyList<IssueSprint> Sprints { get; init; } = [];

    /// <summary>
    /// The sub-tasks the parent lists (<c>subtasks</c> field); empty when none or not requested. Board sources ask.
    /// </summary>
    public IReadOnlyList<IssueSubtask> Subtasks { get; init; } = [];

    /// <summary>
    /// True for a row made from a parent's sub-task list rather than loaded as an issue of the source: the columns
    /// layout shows it under an expanded parent and does not count it as a loaded card.
    /// </summary>
    public bool IsListed { get; init; }

    /// <summary>
    /// Whether <see cref="Assignee"/> is known for a listed sub-task row (a null assignee then means unassigned, not
    /// "not loaded yet"); always false for other rows, which carry their assignee from the load.
    /// </summary>
    public bool AssigneeLoaded { get; init; }

    /// <summary>The estimate (story points); null when the issue has none or the field was not requested.</summary>
    public double? Estimate { get; init; }

    /// <summary>
    /// The values of the field a swimlane grouping asked for (components or fix versions); empty
    /// when the issue has none or the field was not requested.
    /// </summary>
    public IReadOnlyList<string> GroupValues { get; init; } = [];

    /// <summary>The epic of the issue: its parent when that is an epic, otherwise null.</summary>
    public IssueParent? Epic => Parent is { IsEpic: true } ? Parent : null;

    /// <summary>The sprint the issue is in now (active, else future, else last closed); null for none.</summary>
    public IssueSprint? CurrentSprint => IssueSprint.Current(Sprints);
}
