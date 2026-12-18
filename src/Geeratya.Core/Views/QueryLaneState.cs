using Geeratya.Core.Boards;
using Geeratya.Jira.Boards.Models;
using Geeratya.Jira.Search.Models;

namespace Geeratya.Core.Views;

/// <summary>A tab's view of its board's query lanes: the definitions and which cards are in which lane (#1134).</summary>
public sealed record QueryLaneState(QueryLanePhase Phase)
{
    /// <summary>The lanes in position order; empty when the board has no query lanes or they are not read.</summary>
    public IReadOnlyList<QueryLane> Lanes { get; init; } = [];

    /// <summary>The lane of each card; null until the first match ended.</summary>
    public QueryAssignment? Assignment { get; init; }

    /// <summary>The rows the last match (or its failure) was for; other rows are matched again.</summary>
    public IReadOnlyList<IssueSummary>? MatchedRows { get; init; }

    /// <summary>The rows of the match in flight; null when none is.</summary>
    public IReadOnlyList<IssueSummary>? MatchingRows { get; init; }

    /// <summary>Set when the match in flight is already old, so its rows are matched once more after it.</summary>
    public bool Outdated { get; init; }

    /// <summary>Whether the board has query lanes to group by.</summary>
    public bool Offered => Lanes.Count > 0;

    /// <summary>The same state with its rows to be matched again, also when they have not changed.</summary>
    public QueryLaneState ToMatchAgain()
    {
        return this with { MatchedRows = null, Outdated = MatchingRows is not null };
    }
}
