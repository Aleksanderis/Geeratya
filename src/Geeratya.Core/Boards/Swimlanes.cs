using Geeratya.Core.Text;
using Geeratya.Jira.Search;
using Geeratya.Jira.Search.Models;

namespace Geeratya.Core.Boards;

/// <summary>
/// Swimlanes of the columns layout (#192): Geeratya's own grouping of the loaded issues by assignee, epic, label,
/// sub-task parent, component or fix version (#1115), or the board's own query lanes where it has them (#1134). The
/// layout shows one lane at a time (all its columns), and the lane can be changed with <c>]]</c> and <c>[[</c>. Pure.
/// </summary>
public static class Swimlanes
{
    /// <summary>The name of the lane of issues under no epic.</summary>
    public const string NoEpicName = "No epic";

    /// <summary>The name of the lane of issues without a label.</summary>
    public const string NoLabelName = "No label";

    /// <summary>The name of the lane of issues that are no sub-task and no parent of a loaded sub-task.</summary>
    public const string NoParentName = "No parent";

    /// <summary>The name of the lane of issues without a component.</summary>
    public const string NoComponentsName = "No components";

    /// <summary>The name of the lane of issues without a fix version.</summary>
    public const string NoFixVersionsName = "No fix versions";

    /// <summary>The lane key of the leftover lane (Unassigned, No epic, No label and so on).</summary>
    public const string LeftoverKey = "";

    /// <summary>The next grouping in the cycle; <c>queries</c> is in it only for a board with query lanes.</summary>
    public static SwimlaneKind Next(SwimlaneKind kind, bool hasQueryLanes = false)
    {
        return kind switch
        {
            SwimlaneKind.None => SwimlaneKind.Assignee,
            SwimlaneKind.Assignee => SwimlaneKind.Epic,
            SwimlaneKind.Epic => SwimlaneKind.Labels,
            SwimlaneKind.Labels => SwimlaneKind.Parent,
            SwimlaneKind.Parent => SwimlaneKind.Components,
            SwimlaneKind.Components => SwimlaneKind.FixVersions,
            SwimlaneKind.FixVersions when hasQueryLanes => SwimlaneKind.Queries,
            _ => SwimlaneKind.None,
        };
    }

    /// <summary>The words for a grouping in the status line and header.</summary>
    public static string Label(SwimlaneKind kind)
    {
        return kind switch
        {
            SwimlaneKind.Assignee => "assignee",
            SwimlaneKind.Epic => "epic",
            SwimlaneKind.Labels => "labels",
            SwimlaneKind.Parent => "sub-task parent",
            SwimlaneKind.Components => "components",
            SwimlaneKind.FixVersions => "fix versions",
            SwimlaneKind.Queries => "queries",
            _ => "none",
        };
    }

    /// <summary>
    /// The field a grouping needs read onto the rows: <c>components</c> or <c>fixVersions</c>; null when the rows
    /// already carry what the grouping needs.
    /// </summary>
    public static string? FieldIdOf(SwimlaneKind kind)
    {
        return kind switch
        {
            SwimlaneKind.Components => IssueFields.Components,
            SwimlaneKind.FixVersions => IssueFields.FixVersions,
            _ => null,
        };
    }

    /// <summary>
    /// The lanes of <paramref name="rows"/> in order of first appearance, the leftover lane last. Empty for no
    /// grouping or no rows. <see cref="SwimlaneKind.Queries"/> orders the lanes as the board does and has none until
    /// <paramref name="queries"/> is known.
    /// </summary>
    public static IReadOnlyList<SwimlaneLane> Lanes(
        SwimlaneKind kind,
        IReadOnlyList<IssueSummary> rows,
        QueryAssignment? queries = null)
    {
        if (kind == SwimlaneKind.None || rows.Count == 0)
        {
            return [];
        }

        if (kind == SwimlaneKind.Queries)
        {
            return queries is null ? [] : QueryLanesOf(queries, rows);
        }

        var order = new List<string>();
        var names = new Dictionary<string, string>();
        var counts = new Dictionary<string, int>();
        var parents = ParentKeys(kind, rows);

        foreach (var row in rows)
        {
            if (IsMultiValued(kind))
            {
                CountValues(ValuesOf(kind, row), LeftoverName(kind), order, names, counts);

                continue;
            }

            var key = KeyOf(kind, row, parents);

            Count(key, NameOf(kind, row, key), order, names, counts);
        }

        if (order.Remove(LeftoverKey))
        {
            order.Add(LeftoverKey);
        }

        return [.. order.Select(key => new SwimlaneLane(key, names[key], counts[key]))];
    }

    /// <summary>The lane <paramref name="laneKey"/> names, or the first lane when it is null or has vanished.</summary>
    public static SwimlaneLane? Current(IReadOnlyList<SwimlaneLane> lanes, string? laneKey)
    {
        if (lanes.Count == 0)
        {
            return null;
        }

        return lanes.FirstOrDefault(lane => lane.Key == laneKey) ?? lanes[0];
    }

    /// <summary>The lane <paramref name="direction"/> places away from the current one, wrapping around.</summary>
    public static SwimlaneLane? Step(IReadOnlyList<SwimlaneLane> lanes, string? laneKey, int direction)
    {
        if (Current(lanes, laneKey) is not { } current)
        {
            return null;
        }

        var index = IndexOfLane(lanes, current);

        return lanes[((index + direction) % lanes.Count + lanes.Count) % lanes.Count];
    }

    /// <summary>The rows of the current lane; every row when there is no grouping.</summary>
    public static IReadOnlyList<IssueSummary> Filter(
        SwimlaneKind kind,
        string? laneKey,
        IReadOnlyList<IssueSummary> rows,
        QueryAssignment? queries = null)
    {
        if (kind == SwimlaneKind.None)
        {
            return rows;
        }

        var current = Current(Lanes(kind, rows, queries), laneKey);

        if (current is null)
        {
            return rows;
        }

        if (queries is not null && kind == SwimlaneKind.Queries)
        {
            return [.. rows.Where(row => queries.LaneKeyOf(row.Key) == current.Key)];
        }

        var parents = ParentKeys(kind, rows);

        return [.. rows.Where(row => InLane(kind, row, current.Key, parents))];
    }

    /// <summary>
    /// The rows of every lane at once, keyed by lane, in row order: what <see cref="Filter"/> gives lane by lane, in one
    /// pass over the rows (stacked lanes build every lane's columns, #1138).
    /// </summary>
    public static IReadOnlyDictionary<string, List<IssueSummary>> Split(
        SwimlaneKind kind,
        IReadOnlyList<IssueSummary> rows,
        QueryAssignment? queries = null)
    {
        var split = new Dictionary<string, List<IssueSummary>>(StringComparer.Ordinal);
        var parents = ParentKeys(kind, rows);

        foreach (var row in rows)
        {
            if (kind == SwimlaneKind.Queries && queries is not null)
            {
                Add(split, queries.LaneKeyOf(row.Key), row);

                continue;
            }

            if (!IsMultiValued(kind))
            {
                Add(split, KeyOf(kind, row, parents), row);

                continue;
            }

            var values = ValuesOf(kind, row);
            var any = false;

            for (var index = 0; index < values.Count; index++)
            {
                if (IsValue(values[index]) && !IndexBefore(values, index, values[index]))
                {
                    any = true;
                    Add(split, values[index], row);
                }
            }

            if (!any)
            {
                Add(split, LeftoverKey, row);
            }
        }

        return split;
    }

    private static void Add(Dictionary<string, List<IssueSummary>> split, string key, IssueSummary row)
    {
        if (!split.TryGetValue(key, out var lane))
        {
            split[key] = lane = [];
        }

        lane.Add(row);
    }

    // The board's order; a lane without a loaded card is left out, as for every other grouping.
    private static IReadOnlyList<SwimlaneLane> QueryLanesOf(QueryAssignment queries, IReadOnlyList<IssueSummary> rows)
    {
        var counts = new Dictionary<string, int>();

        foreach (var row in rows)
        {
            var key = queries.LaneKeyOf(row.Key);
            counts[key] = counts.GetValueOrDefault(key) + 1;
        }

        return
        [
            .. queries.Ordered()
                .Where(lane => counts.ContainsKey(lane.Key))
                .Select(lane => new SwimlaneLane(lane.Key, lane.Name, counts[lane.Key])),
        ];
    }

    private static bool IsMultiValued(SwimlaneKind kind)
    {
        return kind is SwimlaneKind.Labels or SwimlaneKind.Components or SwimlaneKind.FixVersions;
    }

    private static IReadOnlyList<string> ValuesOf(SwimlaneKind kind, IssueSummary row)
    {
        return kind == SwimlaneKind.Labels ? row.Labels : row.GroupValues;
    }

    private static string LeftoverName(SwimlaneKind kind)
    {
        return kind switch
        {
            SwimlaneKind.Labels => NoLabelName,
            SwimlaneKind.Components => NoComponentsName,
            _ => NoFixVersionsName,
        };
    }

    /// <summary>The keys of the parents of the loaded sub-tasks, for the parent grouping only.</summary>
    private static HashSet<string> ParentKeys(SwimlaneKind kind, IReadOnlyList<IssueSummary> rows)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);

        if (kind != SwimlaneKind.Parent)
        {
            return keys;
        }

        foreach (var row in rows)
        {
            if (row.Parent is { IsEpic: false } parent)
            {
                keys.Add(parent.Key);
            }
        }

        return keys;
    }

    private static void CountValues(
        IReadOnlyList<string> values,
        string leftoverName,
        List<string> order,
        Dictionary<string, string> names,
        Dictionary<string, int> counts)
    {
        var any = false;

        for (var index = 0; index < values.Count; index++)
        {
            var value = values[index];

            if (!IsValue(value) || IndexBefore(values, index, value))
            {
                continue;
            }

            any = true;
            Count(value, value, order, names, counts);
        }

        if (!any)
        {
            Count(LeftoverKey, leftoverName, order, names, counts);
        }
    }

    private static bool IndexBefore(IReadOnlyList<string> values, int index, string value)
    {
        for (var before = 0; before < index; before++)
        {
            if (values[before] == value)
            {
                return true;
            }
        }

        return false;
    }

    private static void Count(
        string key,
        string name,
        List<string> order,
        Dictionary<string, string> names,
        Dictionary<string, int> counts)
    {
        if (counts.TryGetValue(key, out var count))
        {
            counts[key] = count + 1;

            return;
        }

        counts[key] = 1;
        names[key] = name;
        order.Add(key);
    }

    private static bool InLane(SwimlaneKind kind, IssueSummary row, string laneKey, HashSet<string> parents)
    {
        if (!IsMultiValued(kind))
        {
            return KeyOf(kind, row, parents) == laneKey;
        }

        var values = ValuesOf(kind, row);

        if (laneKey == LeftoverKey)
        {
            return !values.Any(IsValue);
        }

        return values.Contains(laneKey);
    }

    private static string KeyOf(SwimlaneKind kind, IssueSummary row, HashSet<string> parents)
    {
        return kind switch
        {
            SwimlaneKind.Assignee => row.Assignee?.AccountId ?? LeftoverKey,
            SwimlaneKind.Parent => ParentLaneKey(row, parents),
            _ => row.Epic?.Key ?? LeftoverKey,
        };
    }

    // A sub-task is in the lane of its parent, and the parent's own card is in that lane too.
    private static string ParentLaneKey(IssueSummary row, HashSet<string> parents)
    {
        if (row.Parent is { IsEpic: false } parent)
        {
            return parent.Key;
        }

        return parents.Contains(row.Key) ? row.Key : LeftoverKey;
    }

    private static bool IsValue(string value)
    {
        return !string.IsNullOrWhiteSpace(value);
    }

    private static string NameOf(SwimlaneKind kind, IssueSummary row, string key)
    {
        if (kind == SwimlaneKind.Assignee)
        {
            return row.Assignee?.DisplayName ?? EmptyValues.Unassigned;
        }

        if (kind == SwimlaneKind.Parent)
        {
            return ParentName(row, key);
        }

        if (row.Epic is not { } epic)
        {
            return NoEpicName;
        }

        return string.IsNullOrWhiteSpace(epic.Summary) ? epic.Key : $"{epic.Key} {epic.Summary}";
    }

    private static string ParentName(IssueSummary row, string key)
    {
        if (key == LeftoverKey)
        {
            return NoParentName;
        }

        if (row.Parent is { IsEpic: false } parent)
        {
            return string.IsNullOrWhiteSpace(parent.Summary) ? parent.Key : $"{parent.Key} {parent.Summary}";
        }

        return string.IsNullOrWhiteSpace(row.Summary) ? row.Key : $"{row.Key} {row.Summary}";
    }

    private static int IndexOfLane(IReadOnlyList<SwimlaneLane> lanes, SwimlaneLane lane)
    {
        for (var index = 0; index < lanes.Count; index++)
        {
            if (lanes[index].Equals(lane))
            {
                return index;
            }
        }

        return -1;
    }
}
