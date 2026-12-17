using Geeratya.Core.Text;
using Geeratya.Jira.Fields;
using Geeratya.Jira.Search;
using Geeratya.Jira.Search.Models;

namespace Geeratya.Core.Boards;

/// <summary>
/// Swimlanes of the columns layout (#192). The agile API does not expose the lanes a board defines in Jira, so the
/// lanes are Geeratya's own grouping of the loaded issues by assignee, epic, label, sub-task parent, component, fix
/// version or a custom select field (#1115); the layout shows one lane at a time (all its columns), and the lane can
/// be changed with <c>]]</c> and <c>[[</c>. Pure.
/// </summary>
public static class Swimlanes
{
    /// <summary>The name of the lane of issues under no epic.</summary>
    public const string NoEpicName = "No epic";

    /// <summary>The name of the lane of issues without a label.</summary>
    public const string NoLabelName = "No label";

    /// <summary>The name of the lane of issues that are neither a sub-task nor the parent of a loaded sub-task.</summary>
    public const string NoParentName = "No parent";

    /// <summary>The name of the lane of issues without a component.</summary>
    public const string NoComponentsName = "No components";

    /// <summary>The name of the lane of issues without a fix version.</summary>
    public const string NoFixVersionsName = "No fix versions";

    /// <summary>The lane key of the leftover lane (Unassigned, No epic, No label and so on).</summary>
    public const string LeftoverKey = "";

    private const string NoValueName = "No value";

    /// <summary>The next grouping in the cycle; a custom field is chosen with the picker and cycles to none.</summary>
    public static SwimlaneKind Next(SwimlaneKind kind)
    {
        return kind switch
        {
            SwimlaneKind.None => SwimlaneKind.Assignee,
            SwimlaneKind.Assignee => SwimlaneKind.Epic,
            SwimlaneKind.Epic => SwimlaneKind.Labels,
            SwimlaneKind.Labels => SwimlaneKind.Parent,
            SwimlaneKind.Parent => SwimlaneKind.Components,
            SwimlaneKind.Components => SwimlaneKind.FixVersions,
            _ => SwimlaneKind.None,
        };
    }

    /// <summary>The words for a grouping in the status line and header; a custom field is named by its field.</summary>
    public static string Label(SwimlaneKind kind, string? fieldName = null)
    {
        return kind switch
        {
            SwimlaneKind.Assignee => "assignee",
            SwimlaneKind.Epic => "epic",
            SwimlaneKind.Labels => "labels",
            SwimlaneKind.Parent => "sub-task parent",
            SwimlaneKind.Components => "components",
            SwimlaneKind.FixVersions => "fix versions",
            SwimlaneKind.Field => string.IsNullOrWhiteSpace(fieldName) ? "field" : fieldName,
            _ => "none",
        };
    }

    /// <summary>
    /// The field a grouping needs read onto the rows: <c>components</c>, <c>fixVersions</c> or the chosen custom field;
    /// null when the rows already carry what the grouping needs.
    /// </summary>
    public static string? FieldIdOf(SwimlaneKind kind, GroupField? field)
    {
        return kind switch
        {
            SwimlaneKind.Components => IssueFields.Components,
            SwimlaneKind.FixVersions => IssueFields.FixVersions,
            SwimlaneKind.Field => field?.Id,
            _ => null,
        };
    }

    /// <summary>
    /// The lanes of <paramref name="rows"/> in order of first appearance, the leftover lane last. Empty for no
    /// grouping or no rows. <paramref name="fieldName"/> names the custom field of <see cref="SwimlaneKind.Field"/>
    /// (the leftover lane reads <c>No &lt;field&gt;</c>).
    /// </summary>
    public static IReadOnlyList<SwimlaneLane> Lanes(
        SwimlaneKind kind,
        IReadOnlyList<IssueSummary> rows,
        string? fieldName = null)
    {
        if (kind == SwimlaneKind.None || rows.Count == 0)
        {
            return [];
        }

        var order = new List<string>();
        var names = new Dictionary<string, string>();
        var counts = new Dictionary<string, int>();
        var parents = ParentKeys(kind, rows);

        foreach (var row in rows)
        {
            if (IsMultiValued(kind))
            {
                CountValues(ValuesOf(kind, row), LeftoverName(kind, fieldName), order, names, counts);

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
        IReadOnlyList<IssueSummary> rows)
    {
        if (kind == SwimlaneKind.None)
        {
            return rows;
        }

        var current = Current(Lanes(kind, rows), laneKey);

        if (current is null)
        {
            return rows;
        }

        var parents = ParentKeys(kind, rows);

        return [.. rows.Where(row => InLane(kind, row, current.Key, parents))];
    }

    private static bool IsMultiValued(SwimlaneKind kind)
    {
        return kind is SwimlaneKind.Labels or SwimlaneKind.Components or SwimlaneKind.FixVersions or SwimlaneKind.Field;
    }

    private static IReadOnlyList<string> ValuesOf(SwimlaneKind kind, IssueSummary row)
    {
        return kind == SwimlaneKind.Labels ? row.Labels : row.GroupValues;
    }

    private static string LeftoverName(SwimlaneKind kind, string? fieldName)
    {
        return kind switch
        {
            SwimlaneKind.Labels => NoLabelName,
            SwimlaneKind.Components => NoComponentsName,
            SwimlaneKind.FixVersions => NoFixVersionsName,
            _ => string.IsNullOrWhiteSpace(fieldName) ? NoValueName : $"No {fieldName}",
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
