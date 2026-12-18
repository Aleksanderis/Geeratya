using System.Globalization;
using Geeratya.Jira.Boards.Models;

namespace Geeratya.Core.Boards;

/// <summary>
/// The board's query lanes and which lane each matched card is in (#1134). Immutable: the columns memo compares it by
/// reference. A card that matched no lane belongs to the default lane.
/// </summary>
public sealed class QueryAssignment
{
    /// <summary>The name of the leftover lane of a board whose lanes name no default one.</summary>
    public const string FallbackName = "Everything Else";

    /// <summary>The lanes in position order.</summary>
    public IReadOnlyList<QueryLane> Lanes { get; }

    private readonly IReadOnlyDictionary<string, long> _laneOfIssue;
    private readonly Dictionary<long, string> _laneKeys;
    private readonly string _defaultKey;

    public QueryAssignment(IReadOnlyList<QueryLane> lanes, IReadOnlyDictionary<string, long> laneOfIssue)
    {
        Lanes = lanes;
        _laneOfIssue = laneOfIssue;
        _laneKeys = lanes.ToDictionary(lane => lane.Id, lane => lane.Id.ToString(CultureInfo.InvariantCulture));

        var fallback = lanes.FirstOrDefault(lane => lane.IsDefault);
        _defaultKey = fallback is null ? Swimlanes.LeftoverKey : _laneKeys[fallback.Id];
    }

    /// <summary>The key of the lane the issue is in (<see cref="SwimlaneLane.Key"/>).</summary>
    public string LaneKeyOf(string issueKey)
    {
        return _laneOfIssue.TryGetValue(issueKey, out var id) && _laneKeys.TryGetValue(id, out var key)
            ? key
            : _defaultKey;
    }

    /// <summary>The key and name of every lane in position order, a fallback last when no lane is the default.</summary>
    public IEnumerable<(string Key, string Name)> Ordered()
    {
        foreach (var lane in Lanes)
        {
            yield return (_laneKeys[lane.Id], lane.Name);
        }

        if (_defaultKey == Swimlanes.LeftoverKey)
        {
            yield return (Swimlanes.LeftoverKey, FallbackName);
        }
    }

    /// <summary>Whether both put every issue in the same lane of the same lanes.</summary>
    public bool SameAs(QueryAssignment other)
    {
        return Lanes.SequenceEqual(other.Lanes)
            && _laneOfIssue.Count == other._laneOfIssue.Count
            && _laneOfIssue.All(
                entry => other._laneOfIssue.TryGetValue(entry.Key, out var lane) && lane == entry.Value);
    }
}
